// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace BlazorBindings.Core;

/// <summary>
/// Represents a container for native element.
/// </summary>
public interface IElementHandler
{
    /// <summary>
    /// The native element represented by this handler. This is often a native UI component, but can be any type
    /// of component used by the native system. It is <c>null</c> for handlers without a native element,
    /// such as fake root containers or non-physical children.
    /// </summary>
    object? TargetElement { get; }
}
