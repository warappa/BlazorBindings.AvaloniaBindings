namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;

public enum ContentKind
{
    /// <summary><c>RenderTreeBuilderHelper.AddControlTemplateProperty</c>: a control or panel template.</summary>
    ControlTemplate,
    /// <summary><c>RenderTreeBuilderHelper.AddDataTemplateProperty</c>: a data template.</summary>
    DataTemplate,
    /// <summary><c>RenderTreeBuilderHelper.AddListContentProperty</c>: children added to a list property.</summary>
    List,
    /// <summary><c>RenderTreeBuilderHelper.AddContentProperty</c>: a single content value.</summary>
    Content,
}
