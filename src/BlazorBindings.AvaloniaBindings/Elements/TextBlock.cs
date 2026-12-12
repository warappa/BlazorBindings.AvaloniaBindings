#pragma warning disable CA2252

using Microsoft.AspNetCore.Components.Rendering;

namespace BlazorBindings.AvaloniaBindings.Elements
{
    /// <summary>
    /// A control that displays a block of text.
    /// </summary>
    public partial class TextBlock
    {
        [Parameter] public RenderFragment? ChildContent { get; set; }

        // ChildContent is rendered only by the inline content component (RenderAdditionalPartialElementContent).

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

            // Like XAML: inline elements (<Run>, <Bold>, ...) go to Inlines, plain text to Text.
            RenderTreeBuilderHelper.AddInlineContentProperty<AC.TextBlock>(builder, sequence++, ChildContent,
                nativeControl => nativeControl.Inlines ??= new(),
                (nativeControl, text) => nativeControl.Text = text);
        }

        protected override void RenderAdditionalElementContent(RenderTreeBuilder builder, ref int sequence)
        {
            base.RenderAdditionalElementContent(builder, ref sequence);


        }
    }
}
