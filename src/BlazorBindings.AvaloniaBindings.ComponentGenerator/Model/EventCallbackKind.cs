namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;

public enum EventCallbackKind
{
    /// <summary>Invokes the callback (with the event args, if any).</summary>
    Event,
    /// <summary>Updates the bound property from the native control, then invokes the callback (enables <c>@bind-</c>).</summary>
    Bind,
    /// <summary>Like <see cref="Bind"/>, but from <c>AvaloniaObject.PropertyChanged</c>, filtered by <see cref="EventCallbackModel.Condition"/>.</summary>
    PropertyChangedBind,
}
