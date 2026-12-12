namespace BlazorBindings.AvaloniaBindings.Elements.Handlers;

/// <summary>
/// The root of a component rendered by a <see cref="BlazorHost"/>: puts the component's root elements into the host.
/// </summary>
internal sealed class BlazorHostHandler : IContainerElementHandler
{
    private readonly BlazorHost _host;

    public BlazorHostHandler(BlazorHost host)
    {
        _host = host;
    }

    /// <summary>
    /// <see langword="false"/> once the host has removed the component: late changes (e.g. from a pending async
    /// render) are ignored.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public object TargetElement => _host;

    public void AddChild(object? child, int physicalSiblingIndex)
    {
        if (!IsActive || child is null)
            return;

        var control = child as AC.Control
            ?? throw new InvalidOperationException($"{nameof(BlazorHost)} can only host controls, not '{child.GetType().FullName}'.");

        var children = _host.Children;
        children.Insert(Math.Min(physicalSiblingIndex, children.Count), control);
    }

    public void RemoveChild(object? child, int physicalSiblingIndex)
    {
        if (child is AC.Control control)
            _host.Children.Remove(control);
    }
}
