// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace BlazorBindings.Core;

/// <remarks>
/// Children are the <see cref="IElementHandler.TargetElement"/> of the child handlers, which may be <c>null</c>
/// (e.g. a <c>null</c> item of an items source).
/// </remarks>
public interface IContainerElementHandler : IElementHandler
{
    void AddChild(object? child, int physicalSiblingIndex);
    void RemoveChild(object? child, int physicalSiblingIndex);

    void ReplaceChild(int physicalSiblingIndex, object? oldChild, object? newChild)
    {
        RemoveChild(oldChild, physicalSiblingIndex);
        AddChild(newChild, physicalSiblingIndex);
    }

    /// <summary>
    /// Moves a child: like removing it at <paramref name="oldPhysicalSiblingIndex"/> and inserting it at
    /// <paramref name="newPhysicalSiblingIndex"/> (an index without the child). The default does exactly that; a
    /// container whose native list can move items (e.g. <c>AvaloniaList.Move</c>) overrides it, so the child is not
    /// detached and attached again.
    /// </summary>
    void MoveChild(object? child, int oldPhysicalSiblingIndex, int newPhysicalSiblingIndex)
    {
        RemoveChild(child, oldPhysicalSiblingIndex);
        AddChild(child, newPhysicalSiblingIndex);
    }
}
