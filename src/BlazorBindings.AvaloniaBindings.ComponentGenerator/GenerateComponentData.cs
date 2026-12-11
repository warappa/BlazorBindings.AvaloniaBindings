using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Linq;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

public class GenerateComponentSettings
{
    private bool _isForcedGeneric;

    public required string FileHeader { get; set; }
    public string? TypeAlias { get; set; }
    public required INamedTypeSymbol TypeSymbol { get; set; }
    public HashSet<string> Exclude { get; set; } = new();
    public HashSet<string> Include { get; set; } = new();
    public HashSet<string> ContentProperties { get; set; } = new();
    public string[] PropertyChangedEvents { get; set; } = Array.Empty<string>();
    /// <summary>
    /// Generic property name to its fixed generic argument type, or <c>null</c> if the component gets a type parameter for it.
    /// </summary>
    public Dictionary<string, INamedTypeSymbol?> GenericProperties { get; set; } = new();
    public Dictionary<string, string> Aliases { get; set; } = new();
    public GenerateComponentSettings? BaseTypeInfo { get; set; }
    public bool IsBaseTypeGeneric => BaseTypeInfo?.IsGeneric ?? false;

    public bool IsGeneric
    {
        get => _isForcedGeneric || GenericProperties.Any(p => p.Value == null) || IsBaseTypeGeneric;
        set => _isForcedGeneric = value;
    }

    public AttachedPropertyGeneration AttachedPropertyGeneration { get; set; } = AttachedPropertyGeneration.ExtensionMethods | AttachedPropertyGeneration.Elements;
}
