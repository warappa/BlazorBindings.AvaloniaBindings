using BlazorBindings.AvaloniaBindings.ComponentGenerator.Extensions;
using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Linq;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

/// <summary>
/// Reads the assembly attributes <c>[GenerateComponent]</c> and <c>[GenerateComponentsFromAssembly]</c> of a compilation.
/// </summary>
internal static class ComponentSettingsReader
{
    public const string GenerateComponentAttributeName = "BlazorBindings.AvaloniaBindings.ComponentGenerator.GenerateComponentAttribute";
    public const string GenerateComponentsFromAssemblyAttributeName = "BlazorBindings.AvaloniaBindings.ComponentGenerator.GenerateComponentsFromAssemblyAttribute";

    public static GenerateComponentSettings[] Read(Compilation compilation, string fileHeader)
    {
        var attributes = compilation.Assembly.GetAttributes();
        if (!attributes.Any(a => a.AttributeClass?.ToDisplayString() is GenerateComponentAttributeName or GenerateComponentsFromAssemblyAttributeName))
            return [];

        var elementType = compilation.GetTypeByMetadataName("Avalonia.Visual")
            ?? throw new InvalidOperationException("Avalonia.Visual not found - does the project reference Avalonia?");

        var typesToGenerate = attributes
            .Where(a => a.AttributeClass?.ToDisplayString() == GenerateComponentAttributeName)
            .Select(a =>
            {
                if (a.ConstructorArguments.FirstOrDefault().Value is not INamedTypeSymbol typeSymbol)
                    return null;

                var propertiesAliases = GetNamedArgumentValues(a, "Aliases")
                    .Select(v => v.Split(':'))
                    .ToDictionary(v => v[0], v => v[1]);

                // Type alias has type name as a key.
                propertiesAliases.TryGetValue(typeSymbol.Name, out var typeAlias);
                propertiesAliases.Remove(typeSymbol.Name);

                return new GenerateComponentSettings
                {
                    FileHeader = fileHeader,
                    TypeAlias = typeAlias,
                    TypeSymbol = typeSymbol,
                    Exclude = new HashSet<string>(GetNamedArgumentValues(a, "Exclude")),
                    Include = new HashSet<string>(GetNamedArgumentValues(a, "Include")),
                    ContentProperties = new HashSet<string>(GetNamedArgumentValues(a, "ContentProperties")),
                    PropertyChangedEvents = GetNamedArgumentValues(a, "PropertyChangedEvents"),
                    GenericProperties = GetNamedArgumentValues(a, "GenericProperties").Select(v => v.Split(':')).ToDictionary(v => v[0],
                        INamedTypeSymbol? (v) => v.ElementAtOrDefault(1) is string genericArgName ? compilation.GetTypeByMetadataName(genericArgName) : null),
                    Aliases = propertiesAliases,
                    IsGeneric = (a.NamedArguments.FirstOrDefault(a => a.Key == "IsGeneric").Value.Value as bool?) ?? false
                };
            })
            .OfType<GenerateComponentSettings>()
            .ToList();

        var typesByAssembly = attributes
            .Where(a => a.AttributeClass?.ToDisplayString() == GenerateComponentsFromAssemblyAttributeName)
            .SelectMany(a =>
            {
                if (a.ConstructorArguments.FirstOrDefault().Value is not INamedTypeSymbol containingTypeSymbol)
                    return [];

                var typeNamePrefix = a.NamedArguments.FirstOrDefault(a => a.Key == "TypeNamePrefix").Value.Value as string;

                var typesInAssembly = containingTypeSymbol.ContainingAssembly
                    .GlobalNamespace.GetAllTypes()
                    .Where(t => t.DeclaredAccessibility == Accessibility.Public)
                    .Where(t => !(t.IsGenericType && t.IsDefinition))
                    .Where(t => compilation.ClassifyCommonConversion(t, elementType) is { IsReference: true, IsImplicit: true });

                return typesInAssembly
                    .Where(typeSymbol => !typesToGenerate.Any(t => SymbolEqualityComparer.Default.Equals(t.TypeSymbol, typeSymbol)))
                    .Select(typeSymbol => new GenerateComponentSettings
                    {
                        FileHeader = fileHeader,
                        TypeSymbol = typeSymbol,
                        TypeAlias = typeNamePrefix is null ? null : typeNamePrefix + typeSymbol.Name
                    });
            });

        // Lazy on purpose: a type listed by two [GenerateComponentsFromAssembly] attributes is only added once.
        typesToGenerate.AddRange(typesByAssembly);

        foreach (var info in typesToGenerate)
        {
            var baseTypeInfo = typesToGenerate.FirstOrDefault(t => SymbolEqualityComparer.Default.Equals(t.TypeSymbol, info.TypeSymbol.BaseType));
            info.BaseTypeInfo = baseTypeInfo;

            // The base wrapper is not generated here: it may come from a referenced assembly (the library or
            // another wrapper project), generic or not.
            if (baseTypeInfo is null && info.TypeSymbol.BaseType is { } baseType)
            {
                var baseComponentName = $"{ComponentWrapperGenerator.GetComponentNamespace(baseType)}.{baseType.Name}`1";
                info.IsReferencedBaseTypeGeneric = compilation.GetTypeByMetadataName(baseComponentName) is not null;
            }
        }

        return typesToGenerate.ToArray();
    }

    private static string[] GetNamedArgumentValues(AttributeData attribute, string name)
    {
        var argumentConstant = attribute.NamedArguments.FirstOrDefault(a => a.Key == name).Value;

        if (argumentConstant.Kind != TypedConstantKind.Array)
            return [];

        var values = argumentConstant.Values;

        if (values.IsDefaultOrEmpty)
            return [];

        return values.Select(a => a.Value as string).OfType<string>().ToArray();
    }
}
