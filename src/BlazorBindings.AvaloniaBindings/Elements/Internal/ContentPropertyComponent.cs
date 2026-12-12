using BlazorBindings.AvaloniaBindings.Extensions;

namespace BlazorBindings.AvaloniaBindings.Elements.Internal;

internal class ContentPropertyComponent<TControl> : NativeControlComponentBase, IContainerElementHandler, INonPhysicalChild, IHandleChildContentText
{
    private TControl? _parent;
    private TextSpanContainer? _textSpanContainer;
    private string? _text;

    /// <summary>
    /// Sets the content on the parent element. The parent is <c>null</c> when this component sits below a
    /// non-physical element (e.g. a control template), whose action then captures its own target.
    /// </summary>
    [Parameter] public Action<TControl?, object?> SetPropertyAction { get; set; } = default!;
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected override RenderFragment? GetChildContent() => ChildContent;

    public void SetParent(object? parentElement)
    {
        _parent = parentElement.Cast<TControl>();
    }

    public void RemoveFromParent(object? parentElement)
    {
        // Because this Handler is used internally only, this method is no-op.
    }

    void IContainerElementHandler.AddChild(object? child, int physicalSiblingIndex)
    {
        SetPropertyAction(_parent, child);
    }

    void IContainerElementHandler.RemoveChild(object? child, int physicalSiblingIndex)
    {
        SetPropertyAction(_parent, null);
    }

    void IContainerElementHandler.ReplaceChild(int physicalSiblingIndex, object? oldChild, object? newChild)
    {
        SetPropertyAction(_parent, newChild);
    }

    public void HandleText(bool isAdd, int index, string? text)
    {
        var content = (_textSpanContainer ??= new()).GetUpdatedText(isAdd, index, text);

        // Whitespace between child elements (e.g. attached properties) or an empty expression is no content: it must
        // not replace content that was set otherwise, e.g. by <Button Content="..."> with attachments as child
        // content. Text that was set here and is removed again leaves an empty string.
        if (content == (_text ?? ""))
        {
            return;
        }

        // The text goes to the property this component stands for (e.g. ToolTip.Tip of an attachment), like a
        // child element would, not to the Content of the parent element.
        try
        {
            SetPropertyAction(_parent, content);
        }
        catch (InvalidCastException e)
        {
            throw new NotSupportedException(
                $"This content property of {typeof(TControl).Name} does not accept text, only elements: \"{content}\"", e);
        }

        _text = content;
    }

    object? IElementHandler.TargetElement => _parent;
}
