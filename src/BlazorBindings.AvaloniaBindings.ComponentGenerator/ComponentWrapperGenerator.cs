// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using BlazorBindings.AvaloniaBindings.ComponentGenerator.Extensions;
using BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;
using BlazorBindings.AvaloniaBindings.ComponentGenerator.XmlDocs;
using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

public partial class ComponentWrapperGenerator
{
    const string AvaloniaComponentsNamespace = "BlazorBindings.AvaloniaBindings.Elements";

    internal static ComponentFileModel BuildComponentModel(Compilation compilation, GenerateComponentSettings generatedInfo, XmlDocProvider xmlDocs)
    {
        var typeToGenerate = generatedInfo.TypeSymbol;
        var componentName = generatedInfo.TypeAlias ?? typeToGenerate.Name;
        var componentNamespace = GetComponentNamespace(typeToGenerate);

        var baseType = GetBaseTypeOfInterest(typeToGenerate);
        var componentBaseName = generatedInfo.BaseTypeInfo?.TypeAlias ?? baseType.Name;

        if (componentNamespace != GetComponentNamespace(baseType))
            componentBaseName = $"{GetComponentNamespace(baseType)}.{componentBaseName}";

        // Type names are resolved through generatedType, which records the usings they need: compute every name
        // before reading the usings.
        var usings = GetDefaultUsings(typeToGenerate, componentNamespace);
        var generatedType = new GeneratedTypeInfo(compilation, generatedInfo, componentName, componentBaseName, typeToGenerate, usings, xmlDocs);

        var avaloniaTypeName = generatedType.GetTypeNameAndAddNamespace(typeToGenerate);

        var valueProperties = GeneratedPropertyInfo.GetValueProperties(generatedType);
        var contentProperties = GeneratedPropertyInfo.GetContentProperties(generatedType);
        var eventCallbackProperties = GeneratedPropertyInfo.GetEventCallbackProperties(generatedType);
        // Not rendered here, but resolving their names can add usings. Kept so the output doesn't change.
        _ = GeneratedFieldInfo.GetAttachedProperties(generatedType);

        var parameters = valueProperties.Concat(contentProperties).Concat(eventCallbackProperties)
            .Select(prop => prop.ToParameterModel())
            .OfType<ParameterModel>()
            .ToEquatableArray();
        var valueParameters = valueProperties.Select(prop => prop.ToValueParameterModel()).ToEquatableArray();
        var contentParameters = contentProperties.Select(prop => prop.ToContentParameterModel()).ToEquatableArray();
        var eventCallbacks = eventCallbackProperties.Select(prop => prop.ToEventCallbackModel()).ToEquatableArray();

        var isComponentAbstract = typeToGenerate.IsAbstract || !typeToGenerate.Constructors.Any(c => c.DeclaredAccessibility == Accessibility.Public && c.Parameters.Length == 0);

        var renderTreeBuilderType = contentParameters.IsEmpty
            ? null
            : generatedType.GetTypeNameAndAddNamespace("Microsoft.AspNetCore.Components.Rendering", "RenderTreeBuilder");

        return new ComponentFileModel(
            Header: generatedInfo.FileHeader,
            Usings: GetUsingLines(usings, componentNamespace, aliases: false),
            AliasUsings: GetUsingLines(usings, componentNamespace, aliases: true),
            Namespace: componentNamespace,
            XmlDoc: generatedType.GetXmlDoc(typeToGenerate),
            IsAbstract: isComponentAbstract,
            Name: componentName,
            GenericModifier: generatedInfo.IsGeneric ? "<T>" : "",
            BaseName: componentBaseName,
            BaseGenericModifier: generatedInfo.IsBaseTypeGeneric ? "<T>" : "",
            AvaloniaTypeName: avaloniaTypeName,
            Parameters: parameters,
            ValueParameters: valueParameters,
            ContentParameters: contentParameters,
            EventCallbacks: eventCallbacks,
            RenderTreeBuilderType: renderTreeBuilderType);
    }

    /// <returns><see langword="null"/> if the type has no attached properties.</returns>
    internal static AttachmentFileModel? BuildAttachmentModel(Compilation compilation, GenerateComponentSettings generatedInfo, XmlDocProvider xmlDocs)
    {
        var typeToGenerate = generatedInfo.TypeSymbol;
        var componentName = generatedInfo.TypeAlias ?? typeToGenerate.Name;
        var componentNamespace = GetComponentNamespace(typeToGenerate);

        var baseType = GetBaseTypeOfInterest(typeToGenerate);
        var componentBaseName = generatedInfo.BaseTypeInfo?.TypeAlias ?? baseType.Name;

        if (componentNamespace != GetComponentNamespace(baseType))
            componentBaseName = $"{GetComponentNamespace(baseType)}.{componentBaseName}";

        var usings = GetDefaultUsings(typeToGenerate, componentNamespace);
        var generatedType = new GeneratedTypeInfo(compilation, generatedInfo, componentName, componentBaseName, typeToGenerate, usings, xmlDocs);

        _ = generatedType.GetTypeNameAndAddNamespace(typeToGenerate);

        var attachedProperties = GeneratedFieldInfo.GetAttachedProperties(generatedType);
        if (attachedProperties.Length == 0)
            return null;

        // Unlike component files, the usings are taken before the property models resolve their type names.
        // Those use global:: names or namespaces covered by the library's global usings.
        var usingLines = GetUsingLines(usings, componentNamespace, aliases: false);
        var aliasUsingLines = GetUsingLines(usings, componentNamespace, aliases: true);

        return new AttachmentFileModel(
            Header: generatedInfo.FileHeader,
            Usings: usingLines,
            AliasUsings: aliasUsingLines,
            Name: typeToGenerate.Name,
            AvaloniaType: typeToGenerate.GetGlobalFullName(),
            ParentType: attachedProperties[0].HostType.GetGlobalFullName(),
            GenerateExtensionMethods: generatedInfo.AttachedPropertyGeneration.HasFlag(AttachedPropertyGeneration.ExtensionMethods),
            GenerateElements: generatedInfo.AttachedPropertyGeneration.HasFlag(AttachedPropertyGeneration.Elements),
            Properties: attachedProperties.Select(prop => prop.ToAttachedPropertyModel()).ToEquatableArray());
    }

    /// <summary>
    /// Namespaces the templates use by simple name (<c>HashSet</c>, <c>AvaloniaProperty.UnsetValue</c>) that must not
    /// take part in type name resolution: with <c>Avalonia</c> there, <c>Avalonia.Application</c> would be written as
    /// <c>Application</c>, which is the Blazor wrapper.
    /// </summary>
    private static readonly string[] EmitOnlyNamespaces = ["Avalonia", "System.Collections.Generic"];

    // Generated files are self-contained: they declare every using they need, so the project generating them needs no
    // global usings.
    private static EquatableArray<string> GetUsingLines(IEnumerable<UsingStatement> usings, string componentNamespace, bool aliases)
    {
        var used = usings
            .Where(u => (u.Alias is not null) == aliases)
            .Where(u => u.Alias is not null || u.Namespace != componentNamespace)
            .Where(u => u.IsUsed);

        if (!aliases)
            used = used.Concat(EmitOnlyNamespaces.Select(ns => new UsingStatement { Namespace = ns, IsUsed = true }));

        return used
            .OrderBy(u => u.ComparableString, StringComparer.Ordinal)
            .Select(u => u.UsingText)
            .Distinct() // e.g. the assembly alias AC for Avalonia.Controls.Documents is also the default AC
            .ToEquatableArray();
    }

    private static List<UsingStatement> GetDefaultUsings(INamedTypeSymbol typeToGenerate, string componentNamespace)
    {
        // Also used to resolve type names (GeneratedTypeInfo.GetTypeNameAndAddNamespace): a type in one of these
        // namespaces is written by its simple name. See EmitOnlyNamespaces for the rest of what the templates need.
        var usings = new List<UsingStatement>
            {
                new UsingStatement { Namespace = "System", IsUsed = true },
                new UsingStatement { Namespace = "Microsoft.AspNetCore.Components", IsUsed = true },
                new UsingStatement { Namespace = "BlazorBindings.Core", IsUsed = true },
                new UsingStatement { Namespace = "System.Threading.Tasks", IsUsed = true },
                new UsingStatement { Namespace = "Avalonia.Controls", Alias = "AC", IsUsed = true },
            };

        var typeNamespace = typeToGenerate.ContainingNamespace.GetFullName();
        if (typeNamespace != "Avalonia.Controls")
        {
            var typeNamespaceAlias = GetNamespaceAlias(typeNamespace);
            usings.Add(new UsingStatement { Namespace = typeNamespace, Alias = typeNamespaceAlias, IsUsed = true });
        }

        if (componentNamespace != AvaloniaComponentsNamespace)
        {
            usings.Add(new UsingStatement { Namespace = AvaloniaComponentsNamespace, IsUsed = true });
        }

        var assemblyName = typeToGenerate.ContainingAssembly.Name;
        if (assemblyName.Contains(".") && typeNamespace != assemblyName && typeNamespace.StartsWith(assemblyName))
        {
            usings.Add(new UsingStatement { Namespace = assemblyName, IsUsed = true, Alias = GetNamespaceAlias(assemblyName) });
        }

        return usings;
    }

    /// <summary>
    /// The summary and value of an XML doc comment, or <see langword="null"/> if it has neither.
    /// </summary>
    internal static XmlDocModel? ParseXmlDoc(string? xmlDocString)
    {
        if (xmlDocString is null or "")
        {
            return null;
        }

        var xmlDoc = new XmlDocument();

        if (xmlDocString.StartsWith("<member ", StringComparison.Ordinal))
        {
            xmlDoc.LoadXml(xmlDocString);
        }
        else
        {
            // Returned XML doc string has no root element, which does not allow to parse it.
            xmlDoc.LoadXml($"<member>{xmlDocString}</member>");
        }

        // Format of XML docs we're looking for in a given property:
        // <member name="P:Avalonia.Controls.ContentControl.Content">
        //     <summary>Gets or sets the content to display.</summary>
        //     <value>...</value>
        // </member>
        var xmlDocNode = xmlDoc.FirstChild;
        var summaryText = GetXmlDocText(xmlDocNode?["summary"]);
        var valueText = GetXmlDocText(xmlDocNode?["value"]);

        return summaryText is null && valueText is null ? null : new XmlDocModel(summaryText, valueText);

        static string? GetXmlDocText(XmlElement? xmlDocElement)
        {
            var allText = xmlDocElement?.InnerXml;
            allText = allText?.Replace("To be added.", "").Replace("This is a bindable property.", "");
            allText = allText is null ? null : Regex.Replace(allText, @"\s+", " ");
            return allText is null || string.IsNullOrWhiteSpace(allText) ? null : allText.Trim();
        }
    }

    /// <summary>
    /// Finds the next non-generic base type of the specified type. This matches the Mobile Blazor Bindings
    /// model where there is no need to represent the intermediate generic base classes because they are
    /// generally only containers and have no API functionality that needs to be generated.
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    private static INamedTypeSymbol GetBaseTypeOfInterest(INamedTypeSymbol type)
    {
        var baseType = type.BaseType;
        while (baseType is { IsGenericType: true })
            baseType = baseType.BaseType;

        return baseType ?? throw new InvalidOperationException($"'{type.Name}' has no non-generic base type.");
    }

    public static string GetIdentifierName(string possibleIdentifier)
    {
        return ReservedKeywords.Contains(possibleIdentifier, StringComparer.Ordinal)
            ? $"@{possibleIdentifier}"
            : possibleIdentifier;
    }

    private static readonly List<string> ReservedKeywords = new List<string>
        { "class", };

    internal static string GetComponentGroup(INamespaceOrTypeSymbol typeToGenerate)
    {
        var nsName = typeToGenerate.ContainingNamespace.GetFullName();
        var parts = nsName.Split('.')
            .Except(["Avalonia", "Controls", "Views", "UI", "Microsoft"], StringComparer.OrdinalIgnoreCase);

        return string.Join(".", parts);
    }

    internal static string GetComponentNamespace(INamespaceOrTypeSymbol typeToGenerate)
    {
        var group = GetComponentGroup(typeToGenerate);
        return string.IsNullOrEmpty(group) ? "BlazorBindings.AvaloniaBindings.Elements" : $"BlazorBindings.AvaloniaBindings.Elements.{group}";
    }

    private static string GetNamespaceAlias(string @namespace)
    {
        return new string(@namespace.Split('.').Where(part => part != "Microsoft").Select(part => part[0]).ToArray());
    }
}