using System.ComponentModel;
using System.Runtime.CompilerServices;
using BlazorBindings.Core.Diagnostics;
using Avalonia.Collections;
using Avalonia.Media;
using Avalonia.Media.Transformation;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// Decides whether a parameter value differs from the one a component applied last, so that an unchanged value is
/// not applied to the native control again.
/// </summary>
/// <remarks>
/// <para>
/// Blazor passes all parameters of a component again whenever its parent renders and a parameter "may have changed"
/// (any non-primitive type, and every <see cref="RenderFragment"/>). Views and view-model getters often create a new,
/// equal object on each render: <c>new ColumnDefinitions("*,Auto")</c>, <c>TransformOperations.Parse(...)</c>, a
/// <c>new SolidColorBrush(...)</c>. Compared by reference, each render would replace the native value (and, for grid
/// definitions, re-attach them and re-measure the grid). Apps should not have to cache such values for performance.
/// </para>
/// <para>
/// Values are equal when they are the same object, when <see cref="object.Equals(object, object)"/> says so (strings,
/// structs, records), or when both are one of the types below with the same content. A union (C# 15) is compared by
/// its contained value. When an equal new object arrives, the native control keeps the object it already has: the
/// types below are compared by value only because their identity doesn't matter to Avalonia.
/// </para>
/// <list type="bullet">
/// <item><see cref="AC.ColumnDefinitions"/> / <see cref="AC.RowDefinitions"/>: same size, minimum, maximum and shared size group per definition.</item>
/// <item>Number and point lists (<see cref="AvaloniaList{T}"/> of <see cref="double"/> such as <c>StrokeDashArray</c>, <see cref="Avalonia.Points"/>): same items.</item>
/// <item>Solid color brushes without a transform: same color and opacity.</item>
/// <item><see cref="TransformOperations"/>: same operations.</item>
/// </list>
/// <para>Other reference types (flyouts, transitions, geometries, templates, commands, ...) are compared by reference.</para>
/// <para>
/// Generated components call the typed overloads for value-type and union parameters (<see cref="AreEqualValue"/>,
/// <see cref="AreEqualUnion"/>): they take the stored value as it is typed, so a comparison boxes nothing. Passing a
/// nullable struct as <see cref="object"/> boxes it, on every parameter of every render.
/// </para>
/// </remarks>
public static class ParameterEquality
{
    /// <summary>
    /// For generated two-way bindings: whether the value a native control reports is the one the component applied
    /// itself from a parameter (an echo, not a change by the user), compared with <see cref="AreEqual"/>. Counts an
    /// echo in the metric <c>blazorbindings.bind.dropped_echoes</c> when metrics are on.
    /// </summary>
    /// <param name="applied">The value of the component's bound parameter.</param>
    /// <param name="reported">The value the native control reports.</param>
    /// <param name="property">The bound property as <c>Component.Property</c>, the metric's tag.</param>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static bool IsBindEcho(object? applied, object? reported, string property)
    {
        if (!AreEqual(applied, reported))
            return false;

        if (BlazorBindingsMetrics.IsSupported)
            BlazorBindingsMetrics.BindDroppedEchoes?.Add(1, new KeyValuePair<string, object?>("property", property));
        return true;
    }

    /// <summary>Whether <paramref name="newValue"/> is equal to <paramref name="oldValue"/> as described in the remarks.</summary>
    public static bool AreEqual(object? oldValue, object? newValue)
    {
        if (oldValue is IUnion oldUnion)
            oldValue = oldUnion.Value;
        if (newValue is IUnion newUnion)
            newValue = newUnion.Value;

        return AreEqualContents(oldValue, newValue);
    }

    /// <summary>
    /// <see cref="AreEqual"/> for a union parameter (C# 15, e.g. <see cref="BrushValue"/>), without boxing the stored
    /// value: compares the contained values.
    /// </summary>
    /// <param name="oldValue">The value the component applied last.</param>
    /// <param name="newValue">The new parameter value: the union boxed, or <see langword="null"/>.</param>
    public static bool AreEqualUnion<T>(T? oldValue, object? newValue)
        where T : struct, IUnion
    {
        // Constrained calls on T: reading the union's Value boxes nothing (it holds its case as an object already).
        var oldContents = oldValue.HasValue ? oldValue.GetValueOrDefault().Value : null;
        var newContents = newValue is T newUnion ? newUnion.Value : newValue;
        return AreEqualContents(oldContents, newContents);
    }

    /// <summary>
    /// <see cref="AreEqual"/> for a value-type parameter (numbers, enums, Avalonia structs), without boxing the stored
    /// value: <see cref="EqualityComparer{T}.Default"/>, as <see cref="object.Equals(object)"/> would compare it.
    /// </summary>
    /// <param name="oldValue">The value the component applied last.</param>
    /// <param name="newValue">The new parameter value: the value boxed, or <see langword="null"/>.</param>
    public static bool AreEqualValue<T>(T? oldValue, object? newValue)
        where T : struct
    {
        if (newValue is T value)
            return oldValue.HasValue && EqualityComparer<T>.Default.Equals(oldValue.GetValueOrDefault(), value);

        // null, or (not expected from generated code) a value of another type.
        return newValue is null ? !oldValue.HasValue : AreEqual(oldValue, newValue);
    }

    private static bool AreEqualContents(object? oldValue, object? newValue)
    {
        if (ReferenceEquals(oldValue, newValue))
            return true;
        if (oldValue is null || newValue is null)
            return false;
        if (oldValue.Equals(newValue))
            return true;

        return (oldValue, newValue) switch
        {
            (AC.ColumnDefinitions a, AC.ColumnDefinitions b) => SameItems(a, b, static (x, y) =>
                x.Width == y.Width && x.MinWidth.Equals(y.MinWidth) && x.MaxWidth.Equals(y.MaxWidth) && x.SharedSizeGroup == y.SharedSizeGroup),
            (AC.RowDefinitions a, AC.RowDefinitions b) => SameItems(a, b, static (x, y) =>
                x.Height == y.Height && x.MinHeight.Equals(y.MinHeight) && x.MaxHeight.Equals(y.MaxHeight) && x.SharedSizeGroup == y.SharedSizeGroup),
            (AvaloniaList<double> a, AvaloniaList<double> b) => a.GetType() == b.GetType() && SameItems(a, b, static (x, y) => x.Equals(y)),
            (Avalonia.Points a, Avalonia.Points b) => SameItems(a, b, static (x, y) => x == y),
            (ISolidColorBrush a, ISolidColorBrush b) => a.GetType() == b.GetType()
                && a.Transform is null && b.Transform is null
                && a.Color == b.Color && a.Opacity.Equals(b.Opacity) && a.TransformOrigin == b.TransformOrigin,
            (TransformOperations a, TransformOperations b) => SameItems(a.Operations, b.Operations, static (x, y) =>
                x.Type == y.Type && x.Matrix == y.Matrix),
            _ => false,
        };
    }

    private static bool SameItems<T>(IReadOnlyList<T> a, IReadOnlyList<T> b, Func<T, T, bool> equal)
    {
        if (a.Count != b.Count)
            return false;

        for (var i = 0; i < a.Count; i++)
        {
            if (!equal(a[i], b[i]))
                return false;
        }

        return true;
    }
}
