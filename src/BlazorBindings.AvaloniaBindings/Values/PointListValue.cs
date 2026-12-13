using Avalonia;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// A list of <see cref="Point"/> parameter value: either the native value or its string form as in XAML (<c>"0,0 10,0 5,10"</c>).
/// </summary>
/// <remarks>
/// In Razor, a plain attribute value is the string form: <c>Attribute="..."</c>. The string form is compared by value, so
/// an unchanged string is not parsed or applied again on the next render. See <see cref="ParameterEquality"/>.
/// </remarks>
public union PointListValue(string?, IList<Point>?)
{
    /// <summary>The native value: the parsed string form, or the native value itself; <see langword="null"/> when the value is <see langword="null"/> (not set).</summary>
    /// <exception cref="FormatException">The string form is invalid.</exception>
    public IList<Point>? ToNative() => Value switch
    {
        string s => ParameterValueParser.ParsePoints(s),
        IList<Point> value => value,
        _ => null,
    };
}
