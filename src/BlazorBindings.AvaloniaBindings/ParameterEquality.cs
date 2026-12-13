using System.Runtime.CompilerServices;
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
/// </remarks>
public static class ParameterEquality
{
    /// <summary>Whether <paramref name="newValue"/> is equal to <paramref name="oldValue"/> as described in the remarks.</summary>
    public static bool AreEqual(object? oldValue, object? newValue)
    {
        if (oldValue is IUnion oldUnion)
            oldValue = oldUnion.Value;
        if (newValue is IUnion newUnion)
            newValue = newUnion.Value;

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
