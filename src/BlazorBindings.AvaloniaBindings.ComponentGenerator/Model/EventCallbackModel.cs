namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;

/// <summary>
/// An <c>EventCallback</c> parameter, subscribed to a native event in <c>HandleParameter</c>.
/// </summary>
// Argument: The value passed to the callback; empty for a parameterless callback.
// BoundPropertyName: For bind callbacks: the component property updated from the native control.
// Condition: For <see cref="EventCallbackKind.PropertyChangedBind"/>: which property change to react to.
public sealed record EventCallbackModel(
    string Name,
    string Type,
    string EventName,
    string EventArgsType,
    EventCallbackKind Kind,
    string Argument,
    string? BoundPropertyName,
    string? Condition);
