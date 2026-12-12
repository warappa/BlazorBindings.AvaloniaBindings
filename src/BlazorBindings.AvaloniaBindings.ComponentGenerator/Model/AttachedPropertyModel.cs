namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;

/// <summary>
/// An Avalonia attached property (e.g. <c>Canvas.Left</c>) as used by Templates/AttachmentFile.cshtml.
/// </summary>
// IsHidden: Hides an attached property of a base type: no handler, extension method or parameter declaration.
// OwnerName: The owner's name as used in <c>"Owner.Property"</c> keys (e.g. <c>Canvas</c>).
// Name: The component parameter name (e.g. <c>Left</c>, or <c>ChildContent</c>).
// Type: The component parameter type.
// AvaloniaField: The <c>AvaloniaProperty</c> field, qualified (e.g. <c>AC.Canvas.LeftProperty</c>).
// AvaloniaName: The attached property name without the <c>Property</c> suffix, used for <c>Set&lt;Name&gt;</c>.
// HostType: The type the attached property can be set on, fully qualified.
// ClearValueHostType: The type to cast to for <c>ClearValue</c> (<c>AvaloniaObject</c> for interface hosts).
// ExtensionHostType: The component type the extension method extends.
// RegistryName: The property name in registry keys, attributes (<c>ToolTip.Tip="..."</c>) and extension methods
//     (<c>ToolTip_Tip(...)</c>): the attached property's name, also for content properties.
// ValueType: The value type of the extension method: the attached property's type, also for content properties.
// ConvertedValue: Converts the registry's <c>object value</c> to the attached property's type.
// ContentValueName: For a content property rendered from <c>ChildContent</c>: the name of the additional value
//     parameter (the attached property's name, e.g. <c>Tip</c>), so <c>Tip="@value"</c> works like child content.
// ContentValueType: The type of that value parameter (the attached property's type).
public sealed record AttachedPropertyModel(
    bool IsHidden,
    XmlDocModel? XmlDoc,
    string OwnerName,
    string Name,
    string Type,
    bool IsRenderFragment,
    string AvaloniaField,
    string AvaloniaName,
    string HostType,
    string ClearValueHostType,
    string ExtensionHostType,
    string RegistryName,
    string ValueType,
    string ConvertedValue,
    string? ContentValueName,
    string? ContentValueType);
