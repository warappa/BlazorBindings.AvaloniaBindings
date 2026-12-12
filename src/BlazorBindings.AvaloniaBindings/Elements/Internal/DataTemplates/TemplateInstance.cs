namespace BlazorBindings.AvaloniaBindings.Elements.Internal.DataTemplates;

/// <summary>
/// One control built from a template: the root of an applied control template, or the element a panel or
/// control template rendered.
/// </summary>
internal sealed class TemplateInstance
{
    public AvaloniaControl? Element { get; set; }
}
