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
}
