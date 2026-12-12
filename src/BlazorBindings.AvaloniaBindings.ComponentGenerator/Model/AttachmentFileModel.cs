namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;

/// <summary>
/// A generated <c>&lt;Name&gt;.generated.attachment.cs</c>: registers attached property handlers and, optionally,
/// extension methods and a <c>&lt;Name&gt;_Attachment</c> component.
/// </summary>
// AvaloniaType: The type declaring the attached properties, fully qualified.
// ParentType: The type of the element an attachment is attached to (the first property's host type).
public sealed record AttachmentFileModel(
    string Header,
    EquatableArray<string> Usings,
    EquatableArray<string> AliasUsings,
    string Name,
    string AvaloniaType,
    string ParentType,
    bool GenerateExtensionMethods,
    bool GenerateElements,
    EquatableArray<AttachedPropertyModel> Properties);
