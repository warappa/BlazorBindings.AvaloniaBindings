using Avalonia.Controls.Documents;
using BlazorBindings.AvaloniaBindings.Extensions;

namespace BlazorBindings.AvaloniaBindings.Elements.Internal;

/// <summary>
/// Child content of a text element (e.g. <c>TextBlock</c>, <c>Span</c>): inline elements go to its
/// <see cref="InlineCollection"/>, plain text goes to the text setter.
/// </summary>
/// <remarks>
/// Text and inline elements can't be mixed in one parent: the renderer reports text by frame position and
/// elements by physical position, so their order can't be restored. Wrap the text in a <c>Run</c> instead.
/// </remarks>
internal class InlineContentComponent<TControl> : NativeControlComponentBase, IContainerElementHandler, INonPhysicalChild, IHandleChildContentText
    where TControl : class
{
    private TControl? _parent;
    private TextSpanContainer? _textSpanContainer;
    private string _text = "";
    private int _elementCount;

    [Parameter] public Func<TControl, InlineCollection> InlinesAccessor { get; set; } = default!;
    [Parameter] public Action<TControl, string?> SetTextAction { get; set; } = default!;
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private TControl Parent => _parent ?? throw new InvalidOperationException($"{GetType().Name} is not attached to a parent element.");

    protected override RenderFragment? GetChildContent() => ChildContent;

    public void SetParent(object? parentElement)
    {
        _parent = parentElement.Cast<TControl>()
            ?? throw new InvalidOperationException($"{GetType().Name} requires a parent element of type {typeof(TControl).Name}.");
    }

    public void RemoveFromParent(object? parentElement)
    {
        // Because this Handler is used internally only, this method is no-op.
    }

    object? IElementHandler.TargetElement => _parent;

    void IContainerElementHandler.AddChild(object? child, int physicalSiblingIndex)
    {
        _elementCount++;
        ThrowIfMixed();
        InlinesAccessor(Parent).Insert(physicalSiblingIndex, ToInline(child));
    }

    void IContainerElementHandler.RemoveChild(object? child, int physicalSiblingIndex)
    {
        _elementCount--;
        InlinesAccessor(Parent).Remove(ToInline(child));
    }

    void IContainerElementHandler.ReplaceChild(int physicalSiblingIndex, object? oldChild, object? newChild)
    {
        InlinesAccessor(Parent)[physicalSiblingIndex] = ToInline(newChild);
    }

    public void HandleText(bool isAdd, int index, string? text)
    {
        var content = (_textSpanContainer ??= new()).GetUpdatedText(isAdd, index, text);

        // Whitespace between inline elements (or an empty expression) is no content.
        if (content == _text)
        {
            return;
        }

        _text = content;
        ThrowIfMixed();
        SetTextAction(Parent, content);
    }

    private void ThrowIfMixed()
    {
        if (_elementCount > 0 && _text.Length > 0)
        {
            throw new NotSupportedException(
                $"{typeof(TControl).Name} can't mix text and inline elements in its child content. Wrap the text in a <Run>: \"{_text}\"");
        }
    }

    private static Inline ToInline(object? child)
    {
        return child as Inline
            ?? throw new NotSupportedException($"Only inline elements (Run, Span, Bold, LineBreak, InlineUIContainer, ...) are allowed here, not {child?.GetType().Name ?? "null"}.");
    }
}
