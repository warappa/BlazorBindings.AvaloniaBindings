namespace BlazorBindings.AvaloniaBindings.Elements.Internal.DataTemplates;

/// <summary>
/// Renders the content of a template that builds one element (e.g. an items panel) and hands that element to its
/// <see cref="TemplateInstance"/>.
/// </summary>
internal class TemplateInstanceComponent : NativeControlComponentBase, IContainerElementHandler, INonPhysicalChild
{
    [Parameter, EditorRequired] public TemplateInstance Instance { get; set; } = default!;

    /// <summary>Called when the template renders a different element after the first one was built.</summary>
    [Parameter, EditorRequired] public Action<TemplateInstance> OnElementReplaced { get; set; } = default!;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected override RenderFragment? GetChildContent() => ChildContent;

    void IContainerElementHandler.AddChild(object? child, int physicalSiblingIndex) => SetElement(child);

    void IContainerElementHandler.ReplaceChild(int physicalSiblingIndex, object? oldChild, object? newChild) => SetElement(newChild);

    void IContainerElementHandler.RemoveChild(object? child, int physicalSiblingIndex)
    {
        // The built element stays in use by Avalonia; a replacement arrives through AddChild.
    }

    private void SetElement(object? child)
    {
        if (child is not AvaloniaControl control)
            throw new InvalidOperationException($"A template must render a single control, not {child?.GetType().Name ?? "null"}.");

        if (Instance.Element is null)
        {
            Instance.Element = control;
        }
        else if (!ReferenceEquals(Instance.Element, control))
        {
            Instance.Element = control;
            OnElementReplaced(Instance);
        }
    }

    object? IElementHandler.TargetElement => null;
    void INonPhysicalChild.SetParent(object? parentElement) { }
    void INonPhysicalChild.RemoveFromParent(object? parentElement) { }
}
