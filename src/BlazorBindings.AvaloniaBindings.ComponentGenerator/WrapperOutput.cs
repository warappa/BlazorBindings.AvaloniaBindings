using BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

/// <summary>
/// One generated file (exactly one model set), or the error that prevented it. Equatable, so the incremental
/// generator re-renders a file only when its model changed.
/// </summary>
internal sealed record WrapperOutput(
    string HintName,
    ComponentFileModel? Component,
    AttachmentFileModel? Attachment,
    string? ErrorTypeName,
    string? ErrorMessage);
