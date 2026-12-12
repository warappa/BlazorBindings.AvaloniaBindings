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

    public static readonly DiagnosticDescriptor WrappersNotVisibleToRazor = new(
        id: "BBAG002",
        title: "Generated components aren't usable in .razor files of this project",
        messageFormat: "Razor can't see components generated in its own project. To use them in .razor files of this project, set <BlazorBindingsWrappersBeforeCompile>true</BlazorBindingsWrappersBeforeCompile>. If only other projects use them, set it to false to silence this warning.",
        category: "BlazorBindings.AvaloniaBindings.ComponentGenerator",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}
