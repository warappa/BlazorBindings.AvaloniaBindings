#pragma warning disable CA2252

using Microsoft.AspNetCore.Components.Rendering;
using ACD = Avalonia.Controls.Documents;

namespace BlazorBindings.AvaloniaBindings.Elements.Documents;

public partial class Span
{
    /// <summary>
    /// The inlines of the span (<c>&lt;Run&gt;</c>, <c>&lt;Bold&gt;</c>, ...), or plain text:
    /// <c>&lt;Bold&gt;Hello&lt;/Bold&gt;</c>. Text and inline elements can't be mixed; wrap the text in a <c>&lt;Run&gt;</c>.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected override bool HandleAdditionalParameter(string name, object? value)
    {
        if (name == nameof(ChildContent))
        {
            ChildContent = (RenderFragment?)value;
            return true;
        }

        return base.HandleAdditionalParameter(name, value);
    }

    protected override void RenderAdditionalElementContent(RenderTreeBuilder builder, ref int sequence)
    {
        base.RenderAdditionalElementContent(builder, ref sequence);

        RenderTreeBuilderHelper.AddInlineContentProperty<ACD.Span>(builder, sequence++, ChildContent,
            nativeControl => nativeControl.Inlines,
            (nativeControl, text) =>
            {
                nativeControl.Inlines.Clear();
                if (!string.IsNullOrEmpty(text))
                {
                    nativeControl.Inlines.Add(new ACD.Run(text));
                }
            });
    }
}
