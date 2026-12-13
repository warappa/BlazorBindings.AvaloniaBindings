using Avalonia;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// A <see cref="CornerRadius"/> parameter value: either the native value or its string form as in XAML (<c>"8"</c> or <c>"8,8,0,0"</c>).
/// </summary>
/// <remarks>
/// In Razor, a plain attribute value is the string form: <c>Attribute="..."</c>. The string form is compared by value, so
/// an unchanged string is not parsed or applied again on the next render. See <see cref="ParameterEquality"/>.
/// </remarks>
public union CornerRadiusValue(string?, CornerRadius?)
{
    /// <summary>The native value: the parsed string form, or the native value itself; <see langword="null"/> when the value is <see langword="null"/> (not set).</summary>
    /// <exception cref="FormatException">The string form is invalid.</exception>
    public CornerRadius? ToNative() => Value switch
    {
        string s => CornerRadius.Parse(s),
        CornerRadius value => value,
        _ => null,
    };
}
