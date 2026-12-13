using Avalonia;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// A <see cref="Thickness"/> parameter value: either the native value or its string form as in XAML (<c>"4"</c>, <c>"8,4"</c> or <c>"8,4,8,0"</c>).
/// </summary>
/// <remarks>
/// In Razor, a plain attribute value is the string form: <c>Attribute="..."</c>. The string form is compared by value, so
/// an unchanged string is not parsed or applied again on the next render. See <see cref="ParameterEquality"/>.
/// </remarks>
public union ThicknessValue(string?, Thickness?)
{
    /// <summary>The native value: the parsed string form, or the native value itself; <see langword="null"/> when the value is <see langword="null"/> (not set).</summary>
    /// <exception cref="FormatException">The string form is invalid.</exception>
    public Thickness? ToNative() => Value switch
    {
        string s => Thickness.Parse(s),
        Thickness value => value,
        _ => null,
    };
}
