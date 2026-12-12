using BlazorBindings.AvaloniaBindings.ComponentGenerator.Extensions;
using BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;
using BlazorBindings.AvaloniaBindings.ComponentGenerator.XmlDocs;
using Microsoft.CodeAnalysis;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

public class GeneratedTypeInfo
{
    internal GeneratedTypeInfo(Compilation compilation, GenerateComponentSettings settings, string typeName, string baseTypeName, ITypeSymbol avaloniaType, IList<UsingStatement> usings, XmlDocProvider xmlDocs)
    {
        TypeName = typeName;
        BaseTypeName = baseTypeName;
        IsGeneric = settings.IsGeneric;
        AvaloniaType = avaloniaType;
        Usings = usings;
        Compilation = compilation;
        Settings = settings;
        XmlDocs = xmlDocs;
    }

    public string TypeName { get; }
    public string BaseTypeName { get; }
    public bool IsGeneric { get; }
    public Compilation Compilation { get; }
    public GenerateComponentSettings Settings { get; }
    public ITypeSymbol AvaloniaType { get; }
    public IList<UsingStatement> Usings { get; }
    internal XmlDocProvider XmlDocs { get; }

    /// <summary>
    /// The doc comment of a wrapped member, copied to the generated parameter.
    /// </summary>
    public XmlDocModel? GetXmlDoc(ISymbol symbol) => ComponentWrapperGenerator.ParseXmlDoc(XmlDocs.GetXml(symbol));

    public string GetTypeNameAndAddNamespace(string @namespace, string typeName)
    {
        // Adding random usings might cause conflicts with global usings.
        // Therefore, we only add usings for commonly used namespaces.

        var @using = Usings.FirstOrDefault(u => u.Namespace == @namespace);
        if (@using is null && (@namespace.StartsWith("System.") || @namespace.StartsWith("Microsoft.")))
        {
            @using = new UsingStatement { Namespace = @namespace, IsUsed = true };
            Usings.Add(@using);
        }

        if (@using is not null)
        {
            @using.IsUsed = true;
            return @using.Alias is null ? typeName : $"{@using.Alias}.{typeName}";
        }

        var partialAliasUsing = Usings.FirstOrDefault(u => u.Alias is not null && @namespace.StartsWith(u.Namespace + "."));
        if (partialAliasUsing is not null)
        {
            partialAliasUsing.IsUsed = true;
            var aliasedNs = @namespace.Replace(partialAliasUsing.Namespace, partialAliasUsing.Alias);
            return $"{aliasedNs}.{typeName}";
        }

        return $"global::{@namespace}.{typeName}";
    }

    public string GetTypeNameAndAddNamespace(ITypeSymbol type)
    {
        var typeName = type.GetCSharpTypeName();
        if (typeName is not null)
        {
            return typeName;
        }

        if (type is not INamedTypeSymbol namedType)
            return type.Name;

        if (type.ContainingType is not null)
        {
            return $"{GetTypeNameAndAddNamespace(type.ContainingType)}.{FormatTypeName(namedType)}";
        }

        var nsName = type.ContainingNamespace.GetFullName();

        return GetTypeNameAndAddNamespace(nsName, FormatTypeName(namedType));
    }

    private string FormatTypeName(INamedTypeSymbol namedType)
    {
        if (!namedType.IsGenericType)
        {
            return namedType.Name;
        }
        var typeNameBuilder = new StringBuilder();
        typeNameBuilder.Append(namedType.Name);
        typeNameBuilder.Append('<');
        var genericArgs = namedType.TypeArguments;
        for (var i = 0; i < genericArgs.Length; i++)
        {
            if (i > 0)
            {
                typeNameBuilder.Append(", ");
            }
            typeNameBuilder.Append(GetTypeNameAndAddNamespace(genericArgs[i]));

        }
        typeNameBuilder.Append('>');
        return typeNameBuilder.ToString();
    }
}
