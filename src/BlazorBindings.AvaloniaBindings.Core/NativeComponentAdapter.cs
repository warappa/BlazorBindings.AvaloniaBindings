// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Microsoft.AspNetCore.Components.RenderTree;
using System.Diagnostics;

namespace BlazorBindings.Core;

/// <summary>
/// Represents a "shadow" item that Blazor uses to map changes into the live native UI tree.
/// </summary>
[DebuggerDisplay("{DebugName}")]
internal sealed class NativeComponentAdapter : IDisposable
{
    public NativeComponentAdapter(NativeComponentRenderer renderer, NativeComponentAdapter? closestPhysicalParent, IElementHandler? knownTargetElement = null)
    {
        Renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _closestPhysicalParent = closestPhysicalParent;
        _targetElement = knownTargetElement;
    }


    /// <summary>
    /// Used for debugging purposes.
    /// </summary>
    /// <remarks>Built when read, not for every adapter: building a tree creates one adapter per component.</remarks>
    public string? Name
    {
        get => _name ??= _componentType is not null ? $"For: '{_componentType.FullName}'" : _nameWithoutComponent;
        internal set => _name = value;
    }

    private string? _name;
    private Type? _componentType;
    private string? _nameWithoutComponent;

    // Core is renderer-agnostic, so it only knows the native element as object. ToString() keeps this
    // debugger-only helper free of reflection/'dynamic' (trim- and NativeAOT-safe).
    private string? Text => _targetElement?.TargetElement?.ToString();

    private string DebugName => $"[\"{Text}\" {Name}";

    public int DeepLevel { get; init; }

    /// <summary>
    /// The adapter this one was created for. Only the root adapter has none.
    /// </summary>
    public NativeComponentAdapter? Parent { get; private set; }

    /// <summary>
    /// Child adapters by sibling index. Text and markup frames have no adapter but occupy a position, so they are <c>null</c>.
    /// </summary>
    public List<NativeComponentAdapter?> Children { get; } = new();

    private readonly NativeComponentAdapter? _closestPhysicalParent;
    private IElementHandler? _targetElement;

    /// <summary>
    /// The closest adapter (this one or an ancestor) that has a native element. The root adapter always has one.
    /// </summary>
    private NativeComponentAdapter PhysicalTarget => _targetElement is not null
        ? this
        : _closestPhysicalParent ?? throw new InvalidOperationException($"Adapter '{Name}' has neither a native element nor a physical parent.");

    /// <summary>
    /// The native element of an adapter that is known to be physical (see <see cref="PhysicalTarget"/>).
    /// </summary>
    private IElementHandler PhysicalElement => _targetElement ?? throw new InvalidOperationException($"Adapter '{Name}' has no native element.");

    public NativeComponentRenderer Renderer { get; }

    private List<PendingEdit>? _pendingEdits;

    internal void ApplyEdits(
        int componentId,
        ArrayBuilderSegment<RenderTreeEdit> edits,
        RenderBatch batch,
        HashSet<NativeComponentAdapter> adaptersWithPendingEdits)
    {
        var referenceFrames = batch.ReferenceFrames.Array;

        foreach (var edit in edits)
        {
            switch (edit.Type)
            {
                case RenderTreeEditType.PrependFrame:
                    ApplyPrependFrame(batch, componentId, edit.SiblingIndex, referenceFrames, edit.ReferenceFrameIndex, adaptersWithPendingEdits);
                    break;
                case RenderTreeEditType.RemoveFrame:
                    ApplyRemoveFrame(edit.SiblingIndex, adaptersWithPendingEdits);
                    break;
                case RenderTreeEditType.UpdateText:
                    {
                        var frame = referenceFrames[edit.ReferenceFrameIndex];
                        if (_targetElement is IHandleChildContentText handleChildContentText)
                        {
                            handleChildContentText.HandleText(false, edit.SiblingIndex, frame.TextContent);
                        }
                        else if (!string.IsNullOrWhiteSpace(frame.TextContent))
                        {
                            throw new Exception("Cannot set text content on child that doesn't handle inner text content.");
                        }
                        break;
                    }
                case RenderTreeEditType.StepIn:
                case RenderTreeEditType.StepOut:
                    {
                        // TODO: Need to implement this. For now it seems safe to ignore.
                        break;
                    }
                case RenderTreeEditType.UpdateMarkup:
                    {
                        var frame = referenceFrames[edit.ReferenceFrameIndex];
                        if (_targetElement is IHandleChildContentText handleChildContentText)
                        {
                            handleChildContentText.HandleText(false, edit.SiblingIndex, frame.MarkupContent);
                        }
                        else if (!string.IsNullOrWhiteSpace(frame.MarkupContent))
                            throw new NotImplementedException($"Not supported edit type: {edit.Type}");

                        break;
                    }
                case RenderTreeEditType.PermutationListEntry:
                    (_pendingPermutation ??= new()).Add((edit.SiblingIndex, edit.MoveToSiblingIndex));
                    break;
                case RenderTreeEditType.PermutationListEnd:
                    if (_pendingPermutation is { } permutation)
                    {
                        ApplyPermutation(permutation, adaptersWithPendingEdits);
                        permutation.Clear();
                    }
                    break;
                default:
                    throw new NotImplementedException($"Not supported edit type: {edit.Type}");
            }
        }
    }

    private List<(int From, int To)>? _pendingPermutation;

    /// <summary>
    /// Blazor emits a permutation when keyed children change their order. All entries refer to positions
    /// before the permutation, and the set of source positions equals the set of target positions.
    /// </summary>
    /// <remarks>
    /// Blazor lists every child whose position changes: rotating 100 rows by one lists all 100. Only the children
    /// outside the longest run that is already in target order are moved (rotating: one). Native controls are moved
    /// with the container's move (<see cref="IContainerElementHandler.MoveChild"/>), not removed and added again:
    /// for a panel the control then stays in the visual tree, so Avalonia doesn't apply its styles and inherited
    /// values again.
    /// </remarks>
    private void ApplyPermutation(List<(int From, int To)> moves, HashSet<NativeComponentAdapter> adaptersWithPendingEdits)
    {
        var moved = MinimalMoves(moves).Select(m => (m.From, m.To, Adapter: Children[m.From])).ToList();
        if (moved.Count == 0)
            return;

        var physicalTarget = PhysicalTarget;
        if (physicalTarget._targetElement is INonPhysicalChild { ShouldAddChildrenToParent: true })
        {
            // The native elements are in two containers: take them out and add them again.
            ReorderChildren(moved, adaptersWithPendingEdits);
            return;
        }

        // The native elements of the children in the span are contiguous in the physical parent.
        var first = moved.Min(m => Math.Min(m.From, m.To));
        var last = moved.Max(m => Math.Max(m.From, m.To));
        var before = PhysicalAdapters(first, last);
        ReorderChildren(moved, adaptersWithPendingEdits: null);
        if (before.Count == 0)
            return;

        var after = PhysicalAdapters(first, last);
        var baseIndex = physicalTarget.GetChildPhysicalIndex(after[0]);

        // A keyed child can have several native elements (or none), so the native moves are worked out again, on the
        // native order: each element outside the longest ordered run goes right after its final predecessor, in
        // ascending target order. An element placed after its predecessor stays there, so the end result is final.
        var targetIndex = new Dictionary<NativeComponentAdapter, int>(after.Count);
        for (var i = 0; i < after.Count; i++)
            targetIndex[after[i]] = i;

        var nativeMoves = new List<(int From, int To)>();
        for (var i = 0; i < before.Count; i++)
        {
            var to = targetIndex[before[i]];
            if (to != i)
                nativeMoves.Add((i, to));
        }

        var current = new List<NativeComponentAdapter>(before);
        foreach (var (_, to) in MinimalMoves(nativeMoves).OrderBy(m => m.To))
        {
            var element = after[to];
            var oldIndex = current.IndexOf(element);
            current.RemoveAt(oldIndex);
            var newIndex = to == 0 ? 0 : current.IndexOf(after[to - 1]) + 1;
            current.Insert(newIndex, element);

            physicalTarget.AddPendingMove(element, baseIndex + oldIndex, baseIndex + newIndex, adaptersWithPendingEdits);
        }

        Debug.Assert(current.SequenceEqual(after));
    }

    /// <summary>
    /// Moves children to their targets: all out (from the back, so indexes stay valid), then in, in ascending target
    /// order (every position before a target is final by then). With <paramref name="adaptersWithPendingEdits"/>, their
    /// native elements are removed and added again too.
    /// </summary>
    private void ReorderChildren(List<(int From, int To, NativeComponentAdapter? Adapter)> moved, HashSet<NativeComponentAdapter>? adaptersWithPendingEdits)
    {
        foreach (var (from, _, adapter) in moved.OrderByDescending(m => m.From))
        {
            if (adaptersWithPendingEdits is not null)
            {
                foreach (var physical in GetTopmostPhysicalAdapters(adapter).Reverse())
                    PhysicalTarget.AddPendingRemoval(physical, PhysicalTarget.GetChildPhysicalIndex(physical), adaptersWithPendingEdits);
            }

            Children.RemoveAt(from);
        }

        foreach (var (_, to, adapter) in moved.OrderBy(m => m.To))
        {
            Children.Insert(to, adapter);

            if (adaptersWithPendingEdits is not null)
            {
                foreach (var physical in GetTopmostPhysicalAdapters(adapter))
                    physical.Parent!.AddElementAsChildElement(physical, adaptersWithPendingEdits);
            }
        }
    }

    /// <summary>The adapters of the native elements of <see cref="Children"/> <paramref name="first"/> to <paramref name="last"/>, in order.</summary>
    private List<NativeComponentAdapter> PhysicalAdapters(int first, int last)
    {
        var result = new List<NativeComponentAdapter>();
        for (var i = first; i <= last; i++)
            result.AddRange(GetTopmostPhysicalAdapters(Children[i]));
        return result;
    }

    /// <summary>
    /// The moves that put the children in target order with the fewest children moved: every child of the span the
    /// permutation covers (children outside it keep their position) that is not part of a longest subsequence whose
    /// target positions already increase. The others stay where they are; their relative order is already final.
    /// </summary>
    internal static List<(int From, int To)> MinimalMoves(List<(int From, int To)> moves)
    {
        if (moves.Count == 0)
            return moves;

        var first = int.MaxValue;
        var last = int.MinValue;
        foreach (var (from, _) in moves)
        {
            first = Math.Min(first, from);
            last = Math.Max(last, from);
        }

        // Target position of every child in the span, by current position (children not listed stay).
        var targets = new int[last - first + 1];
        for (var i = 0; i < targets.Length; i++)
            targets[i] = first + i;
        foreach (var (from, to) in moves)
            targets[from - first] = to;

        // Longest increasing subsequence of the targets (patience sorting, O(n log n)).
        var tails = new List<int>();          // tails[k]: span index ending the best subsequence of length k + 1
        var previous = new int[targets.Length]; // predecessor in that subsequence, -1 for none
        for (var i = 0; i < targets.Length; i++)
        {
            int low = 0, high = tails.Count;
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (targets[tails[middle]] < targets[i])
                    low = middle + 1;
                else
                    high = middle;
            }

            previous[i] = low > 0 ? tails[low - 1] : -1;
            if (low == tails.Count)
                tails.Add(i);
            else
                tails[low] = i;
        }

        var stays = new bool[targets.Length];
        for (var i = tails.Count > 0 ? tails[^1] : -1; i >= 0; i = previous[i])
            stays[i] = true;

        var result = new List<(int From, int To)>(targets.Length - tails.Count);
        for (var i = 0; i < targets.Length; i++)
        {
            if (!stays[i])
                result.Add((first + i, targets[i]));
        }

        return result;
    }

    /// <summary>
    /// The adapters whose native elements are added to the closest physical parent of <paramref name="adapter"/>.
    /// </summary>
    private static IEnumerable<NativeComponentAdapter> GetTopmostPhysicalAdapters(NativeComponentAdapter? adapter)
    {
        if (adapter is null)
            yield break;

        if (adapter._targetElement is INonPhysicalChild)
            yield break; // Not part of the parent's element list, its position doesn't matter.

        if (adapter._targetElement is not null)
        {
            yield return adapter;
            yield break;
        }

        foreach (var child in adapter.Children)
            foreach (var physical in GetTopmostPhysicalAdapters(child))
                yield return physical;
    }

    // a) We want to add child element from the deepest element to the top one, so that elements are added to parents with all the required changes.
    // b) If elements are replaced, we want to have a single edit instead of two separate ones (remove+add) - it's more efficient, and 
    // the only way in some cases (when elements don't support empty content).
    // Therefore we store all add/remove actions, and apply them (rearranged) after other edits.
    public void ApplyPendingEdits()
    {
        if (_pendingEdits is null)
            return;

        for (var i = 0; i < _pendingEdits.Count; i++)
        {
            var edit = _pendingEdits[i];
            var nextEdit = _pendingEdits.ElementAtOrDefault(i + 1);

            // If we have two consequent edits (Add -> Remove or Remove -> Add) for the same index,
            // and non of them are INonPhysicalChild elements,
            // we try to replace them instead of adding and removing separately.
            if (nextEdit.Index == edit.Index
                && edit is { Type: EditType.Remove, Element._targetElement: not INonPhysicalChild }
                && nextEdit is { Type: EditType.Add, Element._targetElement: not INonPhysicalChild })
            {
                Renderer.ElementManager.ReplaceChildElement(PhysicalElement, edit.Element.PhysicalElement, nextEdit.Element.PhysicalElement, edit.Index);
                i++;
            }
            else if (edit.Type == EditType.Remove)
            {
                Renderer.ElementManager.RemoveChildElement(PhysicalElement, edit.Element.PhysicalElement, edit.Index);
            }
            else if (edit.Type == EditType.Add)
            {
                Renderer.ElementManager.AddChildElement(PhysicalElement, edit.Element.PhysicalElement, edit.Index);
            }
            else if (edit.Type == EditType.Move)
            {
                Renderer.ElementManager.MoveChildElement(PhysicalElement, edit.Element.PhysicalElement, edit.Index, edit.NewIndex);
            }
        }

        _pendingEdits.Clear();
    }

    private void AddPendingRemoval(NativeComponentAdapter childToRemove, int index, HashSet<NativeComponentAdapter> adaptersWithPendingEdits)
    {
        var targetEdits = PhysicalTarget._pendingEdits ??= new();
        adaptersWithPendingEdits.Add(PhysicalTarget);

        if (targetEdits.Count == 0)
        {
            targetEdits.Add(new(EditType.Remove, index, childToRemove));
            return;
        }

        // If elements are added and removed, we want to put removal closer before the corresponding addition,
        // to allow replacing instead.
        // But because the order of operations changes, we need to adjust indexes.
        int i;
        for (i = targetEdits.Count; i > 0; i--)
        {
            var previousEdit = targetEdits[i - 1];

            // A move is a barrier: removals are not reordered across it (indexes before and after it differ).
            if (previousEdit.Type is EditType.Remove or EditType.Move)
                break;

            if (previousEdit.Index < index - 1)
                break;

            // Generally we try to put Remove edit before an Add edit.
            // But if there's already a Remove edit before that Add edit, with a matching index, 
            // we don't need to put another Remove there.
            if (i >= 2
                && previousEdit.Type == EditType.Add
                && targetEdits[i - 2] is { Type: EditType.Remove } previousRemoval
                && previousRemoval.Index == previousEdit.Index)
            {
                break;
            }

            if (previousEdit.Index <= index)
                index--;

            if (previousEdit.Index > index)
                targetEdits[i - 1] = previousEdit with { Index = previousEdit.Index - 1 };
        }

        targetEdits.Insert(i, new(EditType.Remove, index, childToRemove));
    }

    /// <summary>Moves a native element: <paramref name="newIndex"/> counts without the element (remove, then insert).</summary>
    private void AddPendingMove(NativeComponentAdapter childToMove, int oldIndex, int newIndex, HashSet<NativeComponentAdapter> adaptersWithPendingEdits)
    {
        if (oldIndex == newIndex)
            return;

        (_pendingEdits ??= new()).Add(new(EditType.Move, oldIndex, childToMove, newIndex));
        adaptersWithPendingEdits.Add(this);
    }

    private void AddPendingAddition(NativeComponentAdapter childToAdd, int index, HashSet<NativeComponentAdapter> adaptersWithPendingEdits)
    {
        var targetEdits = PhysicalTarget._pendingEdits ??= new();
        targetEdits.Add(new(EditType.Add, index, childToAdd));
        adaptersWithPendingEdits.Add(PhysicalTarget);
    }

    private void ApplyRemoveFrame(int siblingIndex, HashSet<NativeComponentAdapter> adaptersWithPendingEdits)
    {
        var childToRemove = Children[siblingIndex];
        RemoveChildElementAndDescendants(childToRemove, adaptersWithPendingEdits);
        Children.RemoveAt(siblingIndex);

        if (_targetElement is IHandleChildContentText handleChildContentText)
        {
            handleChildContentText.HandleText(false, siblingIndex, null);
        }
    }

    private void RemoveChildElementAndDescendants(NativeComponentAdapter? childToRemove, HashSet<NativeComponentAdapter> adaptersWithPendingEdits)
    {
        if (childToRemove?._targetElement is not null)
        {
            // This adapter represents a physical element, so by removing it, we implicitly
            // remove all descendants.
            var index = PhysicalTarget.GetChildPhysicalIndex(childToRemove);
            PhysicalTarget.AddPendingRemoval(childToRemove, index, adaptersWithPendingEdits);

            if (PhysicalTarget._targetElement is INonPhysicalChild { ShouldAddChildrenToParent: true })
            {
                // Since element was added to parent previously, we have to remove it from there.
                PhysicalTarget.Parent!.RemoveChildElementAndDescendants(childToRemove, adaptersWithPendingEdits);
            }
        }
        else if (childToRemove is not null)
        {
            // This adapter is just a container for other adapters.
            // ApplyRemoveFrame removes the child from the list, so go from the back.
            for (int i = childToRemove.Children.Count - 1; i >= 0; i--)
                childToRemove.ApplyRemoveFrame(i, adaptersWithPendingEdits);
        }
    }

    private int ApplyPrependFrame(
        RenderBatch batch,
        int componentId,
        int siblingIndex,
        RenderTreeFrame[] frames,
        int frameIndex,
        HashSet<NativeComponentAdapter> adaptersWithPendingEdits)
    {
        ref var frame = ref frames[frameIndex];
        switch (frame.FrameType)
        {
            case RenderTreeFrameType.Component:
                {
                    var childAdapter = AddChildAdapter(siblingIndex, frame);

                    if (childAdapter._targetElement is not null)
                        AddElementAsChildElement(childAdapter, adaptersWithPendingEdits);

                    return 1;
                }
            case RenderTreeFrameType.Region:
                {
                    return InsertFrameRange(batch, componentId, siblingIndex, frames, frameIndex + 1, frameIndex + frame.RegionSubtreeLength, adaptersWithPendingEdits);
                }
            case RenderTreeFrameType.Markup:
                {
                    if (_targetElement is IHandleChildContentText handleChildContentText)
                    {
                        handleChildContentText.HandleText(true, siblingIndex, frame.MarkupContent);
                    }
                    else if (!string.IsNullOrWhiteSpace(frame.MarkupContent))
                    {
                        throw new NotImplementedException($"Not supported frame type: {frame.FrameType}");
                    }
                    // We don't need any adapter for Markup frames, but we care about frame position, therefore we simply insert null here.
                    Children.Insert(siblingIndex, null);
                    return 1;
                }
            case RenderTreeFrameType.Text:
                {
                    if (_targetElement is IHandleChildContentText handleChildContentText)
                    {
                        handleChildContentText.HandleText(true, siblingIndex, frame.TextContent);
                    }
                    else if (!string.IsNullOrWhiteSpace(frame.TextContent))
                    {
                        var typeName = _targetElement?.TargetElement?.GetType()?.Name;
                        throw new NotImplementedException($"Element {typeName} does not support text content: " + frame.MarkupContent);
                    }
                    // We don't need any adapter for Text frames, but we care about frame position, therefore we simply insert null here.
                    Children.Insert(siblingIndex, null);
                    return 1;
                }
            default:
                throw new NotImplementedException($"Not supported frame type: {frame.FrameType}");
        }
    }

    /// <summary>
    /// Add element as a child element for closest physical parent.
    /// </summary>
    private void AddElementAsChildElement(NativeComponentAdapter childAdapter, HashSet<NativeComponentAdapter> adaptersWithPendingEdits)
    {
        if (childAdapter is null)
            return;

        var elementIndex = PhysicalTarget.GetChildPhysicalIndex(childAdapter);

        // For most elements we should add element as child after all properties to have them fully initialized before rendering.
        // However, INonPhysicalChild elements are not real elements, but apply to parent instead, therefore should be added as child before any properties are set.
        if (childAdapter._targetElement is INonPhysicalChild)
        {
            Renderer.ElementManager.AddChildElement(PhysicalTarget.PhysicalElement, childAdapter._targetElement, elementIndex);
        }
        else
        {
            AddPendingAddition(childAdapter, elementIndex, adaptersWithPendingEdits);
        }

        if (PhysicalTarget._targetElement is INonPhysicalChild { ShouldAddChildrenToParent: true })
        {
            PhysicalTarget.Parent!.AddElementAsChildElement(childAdapter, adaptersWithPendingEdits);
        }
    }

    /// <summary>
    /// Finds the sibling index to insert this adapter's element into.
    /// <code>
    /// * Adapter0
    /// * Adapter1
    /// * Adapter2
    /// * Adapter3 (native)
    ///     * Adapter3.0 (searchOrder=2)
    ///         * Adapter3.0.0 (searchOrder=3)
    ///         * Adapter3.0.1 (native)  (searchOrder=4) &lt;-- This is the nearest earlier sibling that has a physical element)
    ///         * Adapter3.0.2
    ///     * Adapter3.1 (searchOrder=1)
    ///         * Adapter3.1.0 (searchOrder=0)
    ///         * Adapter3.1.1 (native) &lt;-- Current adapter
    ///         * Adapter3.1.2
    ///     * Adapter3.2
    /// * Adapter4
    /// </code>
    /// </summary>
    private int GetChildPhysicalIndex(NativeComponentAdapter childAdapter)
    {
        var index = 0;
        return FindChildPhysicalIndexRecursive(this, childAdapter, ref index) ? index : -1;

        static bool FindChildPhysicalIndexRecursive(NativeComponentAdapter parent, NativeComponentAdapter targetChild, ref int index)
        {
            foreach (var child in parent.Children)
            {
                if (child is null)
                    continue;

                if (child == targetChild)
                    return true;

                if (child._targetElement is not null && child._targetElement is not INonPhysicalChild)
                {
                    index++;
                }

                if (child._targetElement is null || child._targetElement is INonPhysicalChild { ShouldAddChildrenToParent: true })
                {
                    if (FindChildPhysicalIndexRecursive(child, targetChild, ref index))
                        return true;
                }
            }

            return false;
        }
    }

    private int InsertFrameRange(
        RenderBatch batch,
        int componentId,
        int childIndex,
        RenderTreeFrame[] frames,
        int startIndex,
        int endIndexExcl,
        HashSet<NativeComponentAdapter> adaptersWithPendingEdits)
    {
        var origChildIndex = childIndex;
        for (var frameIndex = startIndex; frameIndex < endIndexExcl; frameIndex++)
        {
            ref var frame = ref batch.ReferenceFrames.Array[frameIndex];
            var numChildrenInserted = ApplyPrependFrame(batch, componentId, childIndex, frames, frameIndex, adaptersWithPendingEdits);
            childIndex += numChildrenInserted;

            // Skip over any descendants, since they are already dealt with recursively
            frameIndex += CountDescendantFrames(frame);
        }

        return (childIndex - origChildIndex); // Total number of children inserted     
    }

    private static int CountDescendantFrames(RenderTreeFrame frame)
    {
        return frame.FrameType switch
        {
            // The following frame types have a subtree length. Other frames may use that memory slot
            // to mean something else, so we must not read it. We should consider having nominal subtypes
            // of RenderTreeFramePointer that prevent access to non-applicable fields.
            RenderTreeFrameType.Component => frame.ComponentSubtreeLength - 1,
            RenderTreeFrameType.Element => frame.ElementSubtreeLength - 1,
            RenderTreeFrameType.Region => frame.RegionSubtreeLength - 1,
            _ => 0,
        };
        ;
    }

    private NativeComponentAdapter AddChildAdapter(int siblingIndex, RenderTreeFrame frame)
    {
        var childAdapter = new NativeComponentAdapter(Renderer, PhysicalTarget)
        {
            Parent = this,
            DeepLevel = DeepLevel + 1
        };

        if (frame.FrameType is RenderTreeFrameType.Component)
            childAdapter._componentType = frame.Component.GetType();
        else
            childAdapter._nameWithoutComponent = $"{frame.FrameType}, sib#={siblingIndex}";

        if (frame.FrameType is RenderTreeFrameType.Component)
        {
            Renderer.RegisterComponentAdapter(childAdapter, frame.ComponentId);

            if (frame.Component is IElementHandler targetHandler)
            {
                childAdapter._targetElement = targetHandler;
            }
        }

        Children.Insert(siblingIndex, childAdapter);

        return childAdapter;
    }

    public void Dispose()
    {
        if (_targetElement is IDisposable disposableTargetElement)
        {
            disposableTargetElement.Dispose();
        }
    }

    // NewIndex: for a move, the index after it.
    record struct PendingEdit(EditType Type, int Index, NativeComponentAdapter Element, int NewIndex = -1);
    enum EditType { Add, Remove, Move }
}
