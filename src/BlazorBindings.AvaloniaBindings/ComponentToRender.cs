namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// The root component <see cref="BlazorBindingsApplication"/> renders, see
/// <see cref="BlazorBindingsApplication.GetComponentToRender"/>.
/// </summary>
/// <remarks>
/// A struct instead of a tuple so the component type carries its trimming annotation: the trimmer must keep
/// the component's members (parameters, injected services), which it cannot know for an unannotated <see cref="Type"/>.
/// </remarks>
public readonly struct ComponentToRender
{
    public ComponentToRender(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type? componentType,
        Dictionary<string, object?>? parameters)
    {
        ComponentType = componentType;
        Parameters = parameters;
    }

    /// <summary>The component type to render, or <c>null</c> to render nothing.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type? ComponentType { get; }

    /// <summary>The parameters to pass to the component.</summary>
    public Dictionary<string, object?>? Parameters { get; }

    public void Deconstruct(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] out Type? componentType,
        out Dictionary<string, object?>? parameters)
    {
        componentType = ComponentType;
        parameters = Parameters;
    }
}
