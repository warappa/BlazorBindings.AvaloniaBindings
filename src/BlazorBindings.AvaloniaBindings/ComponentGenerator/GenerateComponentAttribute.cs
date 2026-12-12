namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public class GenerateComponentAttribute : Attribute
{
    public GenerateComponentAttribute(Type typeToGenerate)
    {
    }

    /// <summary>
    /// Exclude members from generation.
    /// </summary>
    public string[]? Exclude { get; set; }

    /// <summary>
    /// Include members to generation which would usually be excluded.
    /// </summary>
    public string[]? Include { get; set; }

    /// <summary>
    /// Properties that get an <c>XChanged</c> EventCallback (enabling <c>@bind-X</c>) raised from
    /// <c>AvaloniaObject.PropertyChanged</c>. Use it for properties that have no CLR change event of their own,
    /// or whose inferred change event misses some changes.
    /// </summary>
    public string[]? PropertyChangedEvents { get; set; }

    /// <summary>
    /// Generates generic component with generic properties.
    /// </summary>
    public string[]? GenericProperties { get; set; }

    /// <summary>
    /// Generates property as RenderFragment.
    /// </summary>
    public string[]? ContentProperties { get; set; }

    /// <summary>
    /// Generate parameters with different name. Format: "{AvaloniaName}:{GeneratedName}".
    /// </summary>
    public string[]? Aliases { get; set; }

    /// <summary>
    /// Generate generic component type.
    /// </summary>
    public bool IsGeneric { get; set; }
}