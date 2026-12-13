using Avalonia.Collections;
using BlazorBindings.AvaloniaBindings.Extensions;
using System.Collections;
using System.Diagnostics;

namespace BlazorBindings.AvaloniaBindings.Elements.Internal;

internal class ListContentPropertyComponent<TControl, TItem> : NativeControlComponentBase, IContainerElementHandler, INonPhysicalChild
    where TItem : class
{
    private TControl? _parent;
    private IList? _propertyItems;

    [Parameter] public Func<TControl, IList> ListPropertyAccessor { get; set; } = default!;
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private IList PropertyItems => _propertyItems ?? throw new InvalidOperationException($"{GetType().Name} is not attached to a parent element.");

    protected override RenderFragment? GetChildContent() => ChildContent;

    public void SetParent(object? parentElement)
    {
        var parent = parentElement.Cast<TControl>()
            ?? throw new InvalidOperationException($"{GetType().Name} requires a parent element of type {typeof(TControl).Name}.");
        _parent = parent;
        _propertyItems = ListPropertyAccessor(parent);
    }

    public void RemoveFromParent(object? parentElement)
    {
        // Because this Handler is used internally only, this method is no-op.
    }

    object? IElementHandler.TargetElement => _parent;

    void IContainerElementHandler.AddChild(object? child, int physicalSiblingIndex)
    {
        PropertyItems.Insert(physicalSiblingIndex, child.Cast<TItem>());
    }

    void IContainerElementHandler.RemoveChild(object? child, int physicalSiblingIndex)
    {
        Debug.Assert(PropertyItems[physicalSiblingIndex] == child);
        PropertyItems.Remove(child.Cast<TItem>());
    }

    void IContainerElementHandler.MoveChild(object? child, int oldPhysicalSiblingIndex, int newPhysicalSiblingIndex)
    {
        Debug.Assert(PropertyItems[oldPhysicalSiblingIndex] == child);

        // Avalonia's lists move in place; a panel then reorders its visual children without detaching the control.
        if (PropertyItems is AvaloniaList<TItem> list)
        {
            list.Move(oldPhysicalSiblingIndex, newPhysicalSiblingIndex);
        }
        else
        {
            PropertyItems.RemoveAt(oldPhysicalSiblingIndex);
            PropertyItems.Insert(newPhysicalSiblingIndex, child.Cast<TItem>());
        }
    }

    void IContainerElementHandler.ReplaceChild(int physicalSiblingIndex, object? oldChild, object? newChild)
    {
        Debug.Assert(PropertyItems[physicalSiblingIndex] == oldChild);
        PropertyItems[physicalSiblingIndex] = newChild.Cast<TItem>();
    }
}
