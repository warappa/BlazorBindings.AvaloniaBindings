using System.Globalization;
using Avalonia;
using Avalonia.Collections;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>String forms Avalonia has no <c>Parse</c> method for, in the format XAML accepts.</summary>
internal static class ParameterValueParser
{
    private static readonly char[] Separators = [',', ' ', '\t', '\r', '\n'];

    /// <summary>Numbers separated by commas or whitespace, e.g. a dash array <c>"6,4"</c>.</summary>
    public static AvaloniaList<double> ParseDoubles(string s)
    {
        var parts = s.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        var list = new AvaloniaList<double>(parts.Length);
        foreach (var part in parts)
        {
            list.Add(double.Parse(part, NumberStyles.Float, CultureInfo.InvariantCulture));
        }

        return list;
    }

    /// <summary>Points as <c>x,y</c> pairs separated by whitespace, e.g. <c>"0,0 10,0 5,10"</c>.</summary>
    public static IList<Point> ParsePoints(string s)
    {
        var parts = s.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var points = new List<Point>(parts.Length);
        foreach (var part in parts)
        {
            points.Add(Point.Parse(part));
        }

        return points;
    }
}
