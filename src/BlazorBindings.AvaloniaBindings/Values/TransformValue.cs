using Avalonia.Media;
using Avalonia.Media.Transformation;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// A <see cref="ITransform"/> parameter value: either the native value or its string form as in XAML (<c>"rotate(-90deg)"</c> or <c>"scale(2) translate(4px,0)"</c>).
/// </summary>
/// <remarks>
/// In Razor, a plain attribute value is the string form: <c>Attribute="..."</c>. The string form is compared by value, so
/// an unchanged string is not parsed or applied again on the next render. See <see cref="ParameterEquality"/>.
/// </remarks>
public union TransformValue(string?, ITransform?)
{
    /// <summary>The native value: the parsed string form, or the native value itself; <see langword="null"/> when the value is <see langword="null"/> (not set).</summary>
    /// <exception cref="FormatException">The string form is invalid.</exception>
    public ITransform? ToNative() => Value switch
    {
        string s => TransformOperations.Parse(s),
        ITransform value => value,
        _ => null,
    };
}
