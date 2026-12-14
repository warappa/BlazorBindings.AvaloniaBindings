namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;

/// <summary>
/// A value parameter, set on the native control in <c>HandleParameter</c>.
/// </summary>
// ConvertedValue: The expression assigned to the native property (e.g. <c>Width ?? default</c>).
// EqualityMethod: The ParameterEquality method that compares it without boxing the stored value: AreEqualUnion
//     (union parameters), AreEqualValue (other value types) or AreEqual (reference and generic types).
public sealed record ValueParameterModel(string Name, string Type, string AvaloniaName, string ConvertedValue, string EqualityMethod);
