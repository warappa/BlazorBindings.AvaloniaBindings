#pragma warning disable CA2252

namespace BlazorBindings.AvaloniaBindings.Elements.Shapes
{
    public static class EllipseExtensions
    {
        public static Ellipse ToolTip_Tip(this Ellipse self, string text)
        {
            self.AttachedProperties["ToolTip.Tip"] = text;

            return self;
        }
    }
}
