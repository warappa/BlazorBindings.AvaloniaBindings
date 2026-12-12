#pragma warning disable CA2252

using Microsoft.AspNetCore.Components.Rendering;
using ACD = Avalonia.Controls.Documents;

namespace BlazorBindings.AvaloniaBindings.Elements.Documents;

public partial class Run
{
    /// <summary>
    /// The text of the run, as an alternative to <see cref="Text"/>: <c>&lt;Run&gt;Hello&lt;/Run&gt;</c>.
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

        RenderTreeBuilderHelper.AddContentProperty<ACD.Run>(builder, sequence++, ChildContent,
            (nativeControl, value) =>
            {
                if (nativeControl is not null)
                    nativeControl.Text = (string?)value;
            });
    }
}
