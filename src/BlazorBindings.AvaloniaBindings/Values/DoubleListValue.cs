using Avalonia.Collections;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// A <see cref="AvaloniaList{T}"/> of <see cref="double"/> parameter value: either the native value or its string form as in XAML (<c>"6,4"</c> or <c>"6 4"</c>).
/// </summary>
/// <remarks>
/// In Razor, a plain attribute value is the string form: <c>Attribute="..."</c>. The string form is compared by value, so
/// an unchanged string is not parsed or applied again on the next render. See <see cref="ParameterEquality"/>.
/// </remarks>
public union DoubleListValue(string?, AvaloniaList<double>?)
{
    /// <summary>The native value: the parsed string form, or the native value itself; <see langword="null"/> when the value is <see langword="null"/> (not set).</summary>
    /// <exception cref="FormatException">The string form is invalid.</exception>
    public AvaloniaList<double>? ToNative() => Value switch
    {
        string s => ParameterValueParser.ParseDoubles(s),
        AvaloniaList<double> value => value,
        _ => null,
    };
}
