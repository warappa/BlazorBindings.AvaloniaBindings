using Avalonia.Controls;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// A <see cref="GridLength"/> parameter value: either the native value or its string form as in XAML (<c>"Auto"</c>, <c>"*"</c>, <c>"2*"</c> or <c>"48"</c>).
/// </summary>
/// <remarks>
/// In Razor, a plain attribute value is the string form: <c>Attribute="..."</c>. The string form is compared by value, so
/// an unchanged string is not parsed or applied again on the next render. See <see cref="ParameterEquality"/>.
/// </remarks>
public union GridLengthValue(string?, GridLength?)
{
    /// <summary>The native value: the parsed string form, or the native value itself; <see langword="null"/> when the value is <see langword="null"/> (not set).</summary>
    /// <exception cref="FormatException">The string form is invalid.</exception>
    public GridLength? ToNative() => Value switch
    {
        string s => GridLength.Parse(s),
        GridLength value => value,
        _ => null,
    };
}
