#pragma warning disable CA2252

using Microsoft.AspNetCore.Components.Rendering;

namespace BlazorBindings.AvaloniaBindings.Elements
{
    /// <summary>
    /// A control that displays a block of text.
    /// </summary>
    public partial class TextBlock : IHandleChildContentText
    {
        private TextSpanContainer? _textSpanContainer;

        [Parameter] public RenderFragment? ChildContent { get; set; }

        protected override RenderFragment? GetChildContent()
        {
            return ChildContent;
        }

        protected override bool HandleAdditionalParameter(string name, object? value)
        {
            if (name == "ChildContent")
            {
                ChildContent = (RenderFragment?)value;
                return true;
            }

            return base.HandleAdditionalParameter(name, value);
        }

        protected override void RenderAdditionalPartialElementContent(RenderTreeBuilder builder, ref int sequence)
        {
            base.RenderAdditionalPartialElementContent(builder, ref sequence);

            RenderTreeBuilderHelper.AddContentProperty<AC.TextBlock>(builder, sequence++, ChildContent,
                (nativeControl, value) =>
                {
                    if (nativeControl is not null)
                        nativeControl.Text = (string?)value;
                });
        }

        protected override void RenderAdditionalElementContent(RenderTreeBuilder builder, ref int sequence)
        {
            base.RenderAdditionalElementContent(builder, ref sequence);


        }

        public void HandleText(bool isAdd, int index, string? text)
        {
            NativeControl.Text = (_textSpanContainer ??= new()).GetUpdatedText(isAdd, index, text);
        }
    }
}
