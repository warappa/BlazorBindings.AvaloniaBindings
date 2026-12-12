namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;

// Plain data for the templates (Templates/*.cshtml). All type names are already resolved to C# code (with aliases or
// global:: prefixes), so the template only arranges them. No Roslyn symbols: the models stay comparable and cacheable.

/// <summary>
/// A generated <c>&lt;Name&gt;.generated.cs</c>: the Blazor component that wraps an Avalonia control.
/// </summary>
// GenericModifier: The component's type parameter list (<c>&lt;T&gt;</c>) or empty.
// RenderTreeBuilderType: The resolved <c>RenderTreeBuilder</c> type name; <see langword="null"/> without content parameters.
public sealed record ComponentFileModel(
    string Header,
    EquatableArray<string> Usings,
    EquatableArray<string> AliasUsings,
    string Namespace,
    XmlDocModel? XmlDoc,
    bool IsAbstract,
    string Name,
    string GenericModifier,
    string BaseName,
    string BaseGenericModifier,
    string AvaloniaTypeName,
    EquatableArray<ParameterModel> Parameters,
    EquatableArray<ValueParameterModel> ValueParameters,
    EquatableArray<ContentParameterModel> ContentParameters,
    EquatableArray<EventCallbackModel> EventCallbacks,
    string? RenderTreeBuilderType)
{
    public bool HasHandledParameters => !ValueParameters.IsEmpty || !ContentParameters.IsEmpty || !EventCallbacks.IsEmpty;
}
