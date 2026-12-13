using BlazorBindings.AvaloniaBindings.ComponentGenerator.Extensions;
using Microsoft.CodeAnalysis;
using System.Collections.Generic;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

/// <summary>
/// Native types that have a string form (as in XAML) and the library's union type a parameter of that type gets:
/// <c>Margin="8,4"</c> or <c>Margin="@(new Thickness(8, 4))"</c>. The unions live in the library
/// (<c>src/BlazorBindings.AvaloniaBindings/Values/</c>); a new entry needs a union there.
/// </summary>
internal static class ParameterValueTypes
{
    // Keys as SymbolExtensions.GetFullName writes them.
    private static readonly Dictionary<string, string> UnionTypes = new()
    {
        ["Avalonia.Thickness"] = "ThicknessValue",
        ["Avalonia.CornerRadius"] = "CornerRadiusValue",
        ["Avalonia.Controls.GridLength"] = "GridLengthValue",
        ["Avalonia.Media.Color"] = "ColorValue",
        ["Avalonia.Point"] = "PointValue",
        ["Avalonia.Size"] = "SizeValue",
        ["Avalonia.Rect"] = "RectValue",
        ["Avalonia.Vector"] = "VectorValue",
        ["Avalonia.RelativePoint"] = "RelativePointValue",
        ["Avalonia.RelativeRect"] = "RelativeRectValue",
        ["Avalonia.Media.BoxShadows"] = "BoxShadowsValue",
        ["Avalonia.Controls.ColumnDefinitions"] = "ColumnDefinitionsValue",
        ["Avalonia.Controls.RowDefinitions"] = "RowDefinitionsValue",
        ["Avalonia.Media.IBrush"] = "BrushValue",
        ["Avalonia.Media.Geometry"] = "GeometryValue",
        ["Avalonia.Media.ITransform"] = "TransformValue",
        ["Avalonia.Media.FontFamily"] = "FontFamilyValue",
        ["Avalonia.Input.Cursor"] = "CursorValue",
        ["Avalonia.Input.KeyGesture"] = "KeyGestureValue",
        ["Avalonia.Media.TextDecorationCollection"] = "TextDecorationsValue",
        ["Avalonia.Media.FontFeatureCollection"] = "FontFeaturesValue",
        ["Avalonia.Collections.AvaloniaList<System.Double>"] = "DoubleListValue",
        ["System.Collections.Generic.IList<Avalonia.Point>"] = "PointListValue",
    };

    /// <summary>The union type (with <c>global::</c>) for a native property type, or <see langword="null"/>.</summary>
    public static string? GetUnionTypeName(ITypeSymbol type)
    {
        return type is INamedTypeSymbol namedType && UnionTypes.TryGetValue(namedType.GetFullName(), out var union)
            ? "global::BlazorBindings.AvaloniaBindings." + union
            : null;
    }
}
