using BlazorBindings.AvaloniaBindings.ComponentGenerator.Extensions;
using BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

public partial class GeneratedPropertyInfo
{
    private static readonly (string TypeName, bool AllowDescendantTypes)[] ContentTypes =
    [
        //("Microsoft.Avalonia.IView", false),
        //("Microsoft.Avalonia.Controls.VisualElement", true),
        //("Microsoft.Avalonia.Controls.BaseMenuItem", true),
        //("Microsoft.Avalonia.Controls.Brush", true),
        //("Microsoft.Avalonia.Controls.Shadow", false),
        //("Microsoft.Avalonia.Controls.ControlTemplate", false),
        //("Microsoft.Avalonia.Controls.DataTemplate", false),
        //("Microsoft.Avalonia.Controls.Shapes.Shape", true),
        //("Microsoft.Avalonia.Graphics.IShape", false)
    ];

    public bool IsRenderFragmentProperty => Kind == GeneratedPropertyKind.RenderFragment;

    public bool IsPanelTemplate =>
        PropertyInfo.Type.GetFullName().StartsWith("Avalonia.Controls.ITemplate<Avalonia.Controls.Panel>");

    public bool IsControlTemplate => 
        //PropertyInfo.Type.GetFullName() == "Avalonia.Markup.Xaml.ControlTemplate" ||
        PropertyInfo.Type.GetFullName() == "Avalonia.Controls.Templates.IControlTemplate" ||
        PropertyInfo.Type.GetFullName().StartsWith("Avalonia.Controls.ITemplate<");
    public bool IsDataTemplate => 
        PropertyInfo.Type.GetFullName() == "Avalonia.Markup.Xaml.DataTemplate" ||
        PropertyInfo.Type.GetFullName() == "Avalonia.Controls.Templates.IDataTemplate";
    public bool ForceContent => ContainingType.Settings.ContentProperties.Contains(PropertyInfo.Name);

    public ContentParameterModel ToContentParameterModel()
    {
        var type = (INamedTypeSymbol)PropertyInfo.Type;

        var (kind, typeArguments, contentCastType) = this switch
        {
            { IsPanelTemplate: true } => (ContentKind.ControlTemplate, $"{AvaloniaContainingTypeName}, AC.ITemplate<AC.Panel>", null),
            { IsControlTemplate: true } => (ContentKind.ControlTemplate, $"{AvaloniaContainingTypeName}, {type.GetFullName()}", null),
            { IsDataTemplate: true, IsGeneric: false } => (ContentKind.DataTemplate, AvaloniaContainingTypeName, null),
            { IsDataTemplate: true, IsGeneric: true } => (ContentKind.DataTemplate,
                $"{AvaloniaContainingTypeName}, {(GenericTypeArgument is null ? "T" : GetTypeNameAndAddNamespace(GenericTypeArgument))}", null),
            _ when IsIListGeneric(type, out var itemType) => (ContentKind.List, $"{AvaloniaContainingTypeName}, {GetTypeNameAndAddNamespace(itemType)}", null),
            _ when IsIList(type) => (ContentKind.List, $"{AvaloniaContainingTypeName}, object", null),
            _ => (ContentKind.Content, AvaloniaContainingTypeName, (string?)GetTypeNameAndAddNamespace(type)),
        };

        return new ContentParameterModel(ComponentPropertyName, ComponentType, kind, typeArguments, PropertyInfo.Name, contentCastType);
    }

    internal static GeneratedPropertyInfo[] GetContentProperties(GeneratedTypeInfo containingType)
    {
        var componentInfo = containingType.Settings;
        var propInfos = GetMembers<IPropertySymbol>(componentInfo.TypeSymbol, containingType.Settings.Include)
            .Where(e => !componentInfo.Exclude.Contains(e.Name))
            .Where(IsPublicProperty)
            .Where(prop => !IsReferenceProperty(containingType, prop))
            .Where(prop => IsRenderFragmentPropertySymbol(containingType, prop))
            .OrderBy(prop => prop.Name, StringComparer.OrdinalIgnoreCase);

        return propInfos.Select(prop => new GeneratedPropertyInfo(containingType, prop, GeneratedPropertyKind.RenderFragment)).ToArray();
    }

    /// <summary>
    /// A single-value content property that is the control's <c>[Content]</c> property (e.g. <c>ContentControl.Content</c>).
    /// Its markup goes into <c>ChildContent</c>, so its own name is free for a value parameter as well: then
    /// <c>&lt;Button Content="@value" /&gt;</c> works like <c>&lt;Button&gt;@value&lt;/Button&gt;</c>, as in XAML.
    /// Templates and lists are excluded: their value is not a plain object.
    /// </summary>
    private static bool IsChildContentValueProperty(GeneratedTypeInfo containingType, IPropertySymbol prop)
    {
        if (!containingType.Settings.ContentProperties.Contains(prop.Name)
            || containingType.Settings.Aliases.ContainsKey(prop.Name)
            || !prop.GetAttributes().Any(a => a.AttributeClass?.Name == "ContentAttribute"))
        {
            return false;
        }

        var typeName = prop.Type.GetFullName();
        var isTemplate = typeName is "Avalonia.Markup.Xaml.DataTemplate"
                or "Avalonia.Controls.Templates.IDataTemplate"
                or "Avalonia.Controls.Templates.IControlTemplate"
            || typeName.StartsWith("Avalonia.Controls.ITemplate<");

        return !isTemplate && !IsIListGeneric(prop.Type, out _) && !IsIList(prop.Type);
    }

    private static bool IsReferenceProperty(GeneratedTypeInfo containingType, IPropertySymbol prop)
    {
        if (containingType.Settings.ContentProperties.Contains(prop.Name))
            return false;

        // RenderFragment property makes sense when we're creating a new element.
        // However, some properties expect not a new element, but a reference to an existing one.
        // E.g. VisibleViews, SelectedItem, CurrentItem, etc.
        // As for now we exclude such properties.
        var referenceNames = new[] { "Visible", "Selected", "Current" };
        return referenceNames.Any(n => prop.Name.Contains(n));
    }

    private static bool IsRenderFragmentPropertySymbol(GeneratedTypeInfo containingType, IPropertySymbol prop)
    {
        if (containingType.Settings.ContentProperties.Contains(prop.Name))
            return true;

        var type = prop.Type;
        if (IsContent(type) && HasPublicSetter(prop))
            return true;

        if (IsIListGeneric(type, out var itemType) && IsContent(itemType))
        {
            return true;
        }

        return false;

        bool IsContent(ITypeSymbol type) => ContentTypes.Any(t =>
        {
            var compilation = containingType.Compilation;
            var contentTypeSymbol = compilation.GetTypeByMetadataName(t.TypeName);
            if (contentTypeSymbol is null)
                return false; // e.g. an optional Avalonia assembly that isn't referenced

            var conversion = compilation.ClassifyConversion(type, contentTypeSymbol);
            return conversion is { IsIdentity: true }
                || t.AllowDescendantTypes && conversion is { IsReference: true, IsImplicit: true };
        });
    }

    private static bool IsIListGeneric(ITypeSymbol type, [NotNullWhen(true)] out ITypeSymbol? itemType)
    {
        if (TypeEqualsIList(type, out itemType))
            return true;

        foreach (var @interface in type.AllInterfaces)
        {
            if (IsIListGeneric(@interface, out itemType))
                return true;
        }

        itemType = null;
        return false;

        static bool TypeEqualsIList(ITypeSymbol type, [NotNullWhen(true)] out ITypeSymbol? itemType)
        {
            if (type is INamedTypeSymbol namedType
                && namedType.IsGenericType
                && namedType.ConstructedFrom.SpecialType == SpecialType.System_Collections_Generic_IList_T)
            {
                itemType = namedType.TypeArguments[0];
                return true;
            }
            else
            {
                itemType = null;
                return false;
            }
        }
    }

    private static bool IsIList(ITypeSymbol type)
    {
        var isList = TypeEqualsIList(type) || type.AllInterfaces.Any(i => IsIList(i));
        return isList;

        static bool TypeEqualsIList(ITypeSymbol type)
        {
            if ((type is INamedTypeSymbol namedType2 &&
                !namedType2.IsGenericType &&
                namedType2.AllInterfaces.Any(x => x.GetFullName() == "System.Collections.IList")))
            {
                var objectTypeSymbol = GetObjectTypeSymbol(type);
                return true;
            }
            else
            {
                return false;
            }
        }
    }

    private static ITypeSymbol GetObjectTypeSymbol(ITypeSymbol type)
    {
        while(type.BaseType is not null)
        {
            type = type.BaseType;
        }

        return type;
    }
}
