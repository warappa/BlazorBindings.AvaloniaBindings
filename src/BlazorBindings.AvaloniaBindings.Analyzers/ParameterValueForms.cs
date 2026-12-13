using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace BlazorBindings.AvaloniaBindings.Analyzers;

/// <summary>
/// Compile-time checks of the string forms that the library's union parameters (<c>ThicknessValue</c>, ...) parse at
/// runtime. They follow Avalonia's parsers (as in XAML) closely enough to catch mistakes; Avalonia stays the authority.
/// </summary>
/// <remarks>The analyzer can't reference Avalonia, so the formats are repeated here.</remarks>
internal static class ParameterValueForms
{
    private static readonly char[] ListSeparators = [',', ' ', '\t', '\r', '\n'];

    // C# that used to be valid here, before these parameters took strings: new(...), new Thickness(...),
    // Brushes.Red, TextDecorations.Underline.
    private static readonly Regex CSharpLike = new(
        @"^\s*(new\s*\(|new\s+[A-Za-z_]|[A-Za-z_]\w*(\s*\.\s*[A-Za-z_]\w*)+\s*(\(.*\))?\s*$)",
        RegexOptions.CultureInvariant);

    // A method call such as nameof(...) or GetMargin(): C# too, except for types whose string form has functions.
    private static readonly Regex Call = new(@"^\s*[A-Za-z_]\w*\s*\(.*\)\s*$", RegexOptions.CultureInvariant);

    private static readonly Regex ColorFunction = new(@"^\s*(rgba?|hsla?|hsva?)\s*\(.*\)\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex HexColor = new(@"^\s*#([0-9a-fA-F]{3,4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})\s*$", RegexOptions.CultureInvariant);
    private static readonly Regex PathData = new(@"^\s*(F[01]\s*)?[Mm]", RegexOptions.CultureInvariant);
    private static readonly Regex TransformFunction = new(@"^\s*(none|([A-Za-z]+\s*\([^)]*\)\s*)+)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    // A bare word must be a name Avalonia knows: otherwise it is most likely a C# field or property written
    // without @ (Background="AccentBrush"), which used to be an expression.
    // Avalonia.Media.Colors (Avalonia 12.2.1).
    private static readonly HashSet<string> ColorNames = new(System.StringComparer.OrdinalIgnoreCase)
    {
        "AliceBlue", "AntiqueWhite", "Aqua", "Aquamarine", "Azure", "Beige", "Bisque", "Black",
        "BlanchedAlmond", "Blue", "BlueViolet", "Brown", "BurlyWood", "CadetBlue", "Chartreuse", "Chocolate",
        "Coral", "CornflowerBlue", "Cornsilk", "Crimson", "Cyan", "DarkBlue", "DarkCyan", "DarkGoldenrod",
        "DarkGray", "DarkGreen", "DarkKhaki", "DarkMagenta", "DarkOliveGreen", "DarkOrange", "DarkOrchid", "DarkRed",
        "DarkSalmon", "DarkSeaGreen", "DarkSlateBlue", "DarkSlateGray", "DarkTurquoise", "DarkViolet", "DeepPink", "DeepSkyBlue",
        "DimGray", "DodgerBlue", "Firebrick", "FloralWhite", "ForestGreen", "Fuchsia", "Gainsboro", "GhostWhite",
        "Gold", "Goldenrod", "Gray", "Green", "GreenYellow", "Honeydew", "HotPink", "IndianRed",
        "Indigo", "Ivory", "Khaki", "Lavender", "LavenderBlush", "LawnGreen", "LemonChiffon", "LightBlue",
        "LightCoral", "LightCyan", "LightGoldenrodYellow", "LightGray", "LightGreen", "LightPink", "LightSalmon", "LightSeaGreen",
        "LightSkyBlue", "LightSlateGray", "LightSteelBlue", "LightYellow", "Lime", "LimeGreen", "Linen", "Magenta",
        "Maroon", "MediumAquamarine", "MediumBlue", "MediumOrchid", "MediumPurple", "MediumSeaGreen", "MediumSlateBlue", "MediumSpringGreen",
        "MediumTurquoise", "MediumVioletRed", "MidnightBlue", "MintCream", "MistyRose", "Moccasin", "NavajoWhite", "Navy",
        "OldLace", "Olive", "OliveDrab", "Orange", "OrangeRed", "Orchid", "PaleGoldenrod", "PaleGreen",
        "PaleTurquoise", "PaleVioletRed", "PapayaWhip", "PeachPuff", "Peru", "Pink", "Plum", "PowderBlue",
        "Purple", "Red", "RosyBrown", "RoyalBlue", "SaddleBrown", "Salmon", "SandyBrown", "SeaGreen",
        "SeaShell", "Sienna", "Silver", "SkyBlue", "SlateBlue", "SlateGray", "Snow", "SpringGreen",
        "SteelBlue", "Tan", "Teal", "Thistle", "Tomato", "Transparent", "Turquoise", "Violet",
        "Wheat", "White", "WhiteSmoke", "Yellow", "YellowGreen",
    };

    // Avalonia.Input.StandardCursorType (Avalonia 12.2.1).
    private static readonly HashSet<string> CursorNames = new(System.StringComparer.OrdinalIgnoreCase)
    {
        "Arrow", "Ibeam", "Wait", "Cross", "UpArrow", "SizeWestEast", "SizeNorthSouth", "SizeAll",
        "No", "Hand", "AppStarting", "Help", "TopSide", "BottomSide", "LeftSide", "RightSide",
        "TopLeftCorner", "TopRightCorner", "BottomLeftCorner", "BottomRightCorner", "DragMove", "DragCopy", "DragLink", "None",
    };

    // Avalonia.Media.TextDecorations (Avalonia 12.2.1).
    private static readonly HashSet<string> TextDecorationNames = new(System.StringComparer.OrdinalIgnoreCase)
    {
        "Underline", "Strikethrough", "Overline", "Baseline",
    };
    private static readonly Regex GridLength = new(@"^\s*(auto|\*|\d*\.?\d+\s*\*|\d*\.?\d+)\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>Whether <paramref name="value"/> looks like C# rather than the string form of <paramref name="unionName"/>.</summary>
    public static bool LooksLikeCSharp(string unionName, string value)
    {
        if (CSharpLike.IsMatch(value))
            return true;

        // rotate(-90deg), rgb(...), shadows with rgb(...) colors.
        var hasFunctions = unionName is "TransformValue" or "ColorValue" or "BrushValue" or "BoxShadowsValue";
        return !hasFunctions && Call.IsMatch(value);
    }

    /// <summary>Whether <paramref name="value"/> is a valid string form for the union type <paramref name="unionName"/>.</summary>
    public static bool IsValid(string unionName, string value)
    {
        if (LooksLikeCSharp(unionName, value))
            return false;

        return unionName switch
        {
            "ThicknessValue" => NumberCount(value) is 1 or 2 or 4,
            "CornerRadiusValue" => NumberCount(value) is 1 or 4,
            "PointValue" or "SizeValue" or "VectorValue" => NumberCount(value) == 2,
            "RectValue" => NumberCount(value) == 4,
            "DoubleListValue" => NumberCount(value) >= 1,
            "PointListValue" => IsPointList(value),
            "GridLengthValue" => GridLength.IsMatch(value),
            "ColumnDefinitionsValue" or "RowDefinitionsValue" => IsGridLengthList(value),
            "ColorValue" or "BrushValue" => HexColor.IsMatch(value) || ColorNames.Contains(value.Trim()) || ColorFunction.IsMatch(value),
            "GeometryValue" => PathData.IsMatch(value),
            "TransformValue" => TransformFunction.IsMatch(value),
            "CursorValue" => CursorNames.Contains(value.Trim()),
            "TextDecorationsValue" => AllIn(value, TextDecorationNames),
            "RelativePointValue" => RelativeNumberCount(value) == 2,
            "RelativeRectValue" => RelativeNumberCount(value) == 4,
            // Font families, key gestures, font features, shadows: the C# check above only.
            _ => value.Trim().Length > 0,
        };
    }

    private static bool AllIn(string value, HashSet<string> names)
    {
        var parts = value.Split(ListSeparators, System.StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            if (!names.Contains(part))
                return false;
        }

        return parts.Length > 0;
    }

    /// <summary>The number of numbers, or -1 when a part isn't one.</summary>
    private static int NumberCount(string value)
    {
        var parts = value.Split(ListSeparators, System.StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                return -1;
        }

        return parts.Length;
    }

    private static int RelativeNumberCount(string value)
    {
        var parts = value.Split(ListSeparators, System.StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            var number = part.EndsWith("%", System.StringComparison.Ordinal) ? part.Substring(0, part.Length - 1) : part;
            if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                return -1;
        }

        return parts.Length;
    }

    private static bool IsGridLengthList(string value)
    {
        var parts = value.Split(',');
        foreach (var part in parts)
        {
            if (!GridLength.IsMatch(part))
                return false;
        }

        return parts.Length > 0;
    }

    private static bool IsPointList(string value)
    {
        var points = value.Split([' ', '\t', '\r', '\n'], System.StringSplitOptions.RemoveEmptyEntries);
        foreach (var point in points)
        {
            if (NumberCount(point.Replace(',', ' ')) != 2)
                return false;
        }

        return points.Length > 0;
    }
}
