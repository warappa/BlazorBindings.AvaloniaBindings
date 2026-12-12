namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;

/// <summary>
/// A value parameter, set on the native control in <c>HandleParameter</c>.
/// </summary>
// ConvertedValue: The expression assigned to the native property (e.g. <c>Width ?? default</c>).
public sealed record ValueParameterModel(string Name, string Type, string AvaloniaName, string ConvertedValue);
