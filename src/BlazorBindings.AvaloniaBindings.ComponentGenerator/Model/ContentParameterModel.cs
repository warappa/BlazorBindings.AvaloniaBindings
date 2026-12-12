namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;

/// <summary>
/// A <c>RenderFragment</c> parameter, rendered into a native property in <c>RenderAdditionalElementContent</c>.
/// </summary>
// TypeArguments: Type arguments of the <c>RenderTreeBuilderHelper</c> method.
// AvaloniaName: The native property that receives the rendered content.
// ContentCastType: For <see cref="ContentKind.Content"/>: the native property's type.
public sealed record ContentParameterModel(
    string Name,
    string Type,
    ContentKind Kind,
    string TypeArguments,
    string AvaloniaName,
    string? ContentCastType);
