using Microsoft.CodeAnalysis;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

internal static class DiagnosticDescriptors
{
    public static readonly DiagnosticDescriptor WrapperGenerationFailed = new(
        id: "BBAG001",
        title: "Component wrapper generation failed",
        messageFormat: "Generating the Blazor component for '{0}' failed: {1}",
        category: "BlazorBindings.AvaloniaBindings.ComponentGenerator",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);
}
