using BlazorBindings.AvaloniaBindings.ComponentGenerator.Extensions;
using BlazorBindings.AvaloniaBindings.ComponentGenerator.Model;
using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

public partial class GeneratedFieldInfo
{
    private readonly IFieldSymbol _fieldInfo;
    private readonly GeneratedTypeInfo _typeInfo;
    private Lazy<string> _componentFieldNameLazy;
    //private Lazy<string> _componentTypeLazy;

    public GeneratedTypeInfo ContainingType { get; set; }
    public GeneratedFieldKind Kind { get; }
    public string AvaloniaFieldName { get; set; }
    public string AvaloniaContainingTypeName { get; }
    public ITypeSymbol HostType { get; }
    public string ComponentName { get; }
    public Compilation Compilation { get; }
    public bool IsGeneric { get; }
    public INamedTypeSymbol? GenericTypeArgument { get; }
    public string ComponentFieldName
    {
        get => _componentFieldNameLazy.Value;
        set => _componentFieldNameLazy = new Lazy<string>(() => value);
    }

    public bool IsRenderFragmentProperty => Kind == GeneratedFieldKind.RenderFragment;


    //public string ComponentType
    //{
    //    get => _componentTypeLazy.Value;
    //    set => _componentTypeLazy = new Lazy<string>(() => value);
    //}

    private GeneratedFieldInfo(GeneratedTypeInfo typeInfo, IFieldSymbol fieldInfo, GeneratedFieldKind kind)
    {

        _fieldInfo = fieldInfo;
        _typeInfo = typeInfo;
        Kind = kind;
        if (typeInfo.TypeName.StartsWith("ToolTip"))
        {

        }


        ContainingType = typeInfo;
        Compilation = typeInfo.Compilation;
        ComponentName = typeInfo.TypeName;
        AvaloniaFieldName = ComponentWrapperGenerator.GetIdentifierName(fieldInfo.Name);
        IsGeneric = typeInfo.Settings.GenericProperties.TryGetValue(fieldInfo.Name, out var genericTypeArgument);
        GenericTypeArgument = genericTypeArgument;
        AvaloniaContainingTypeName = GetTypeNameAndAddNamespace(fieldInfo.ContainingType);

        HostType = fieldInfo.ContainingType.GetMethod("Get" + fieldInfo.Name[..^8])?.Parameters[0].Type
            ?? throw new InvalidOperationException($"Attached property {fieldInfo.ContainingType.Name}.{fieldInfo.Name} has no static Get accessor.");

        ComponentName = ComponentWrapperGenerator.GetIdentifierName(_fieldInfo.ContainingType.Name);
        _componentFieldNameLazy = new Lazy<string>(GetComponentFieldName);
        //_componentTypeLazy = new Lazy<string>(() => GetComponentFieldTypeName(_fieldInfo, typeInfo, makeNullable: true));

        string GetComponentFieldName()
        {
            if (ContainingType.Settings.Aliases.TryGetValue(AvaloniaFieldName, out var aliasName))
                return aliasName;

            if (IsRenderFragmentProperty &&
                ((INamedTypeSymbol)fieldInfo.Type).TypeArguments[0].Name == "Object")
            {
                return "ChildContent";
            }

            return ComponentWrapperGenerator.GetIdentifierName(_fieldInfo.Name[..^8]);
        }
    }

    public string GetAttachedPropertyType()
    {
        return GetAttachedPropertyTypeName(_fieldInfo, ContainingType, IsRenderFragmentProperty, makeNullable: false);
    }

    public string GetOriginalAttachedPropertyType()
    {
        return GetOriginalAttachedPropertyTypeName(_fieldInfo, ContainingType, IsRenderFragmentProperty, makeNullable: false);
    }

    public string GetAttachedPropertyNameWithoutSuffix()
    {
        return _fieldInfo.Name[..^8];
    }

    public AttachedPropertyModel ToAttachedPropertyModel()
    {
        // razor compiler doesn't allow 'new' properties, it considers them as duplicates.
        var isHidden = _fieldInfo.IsHidingMember();

        var originalType = GetOriginalAttachedPropertyType();

        // The extension method extends the component that wraps the host type. The attachment file sits in the root
        // components namespace, so a component from a sub-namespace (e.g. Elements.Input) needs qualifying.
        // An interface host (e.g. IInputElement) has no component: extend the root component instead.
        var hostComponentNamespace = ComponentWrapperGenerator.GetComponentNamespace(HostType);
        var extensionHostType = HostType.TypeKind == TypeKind.Interface ? "AvaloniaObject"
            : hostComponentNamespace == "BlazorBindings.AvaloniaBindings.Elements" ? HostType.Name
            : $"global::{hostComponentNamespace}.{HostType.Name}";

        var hostType = HostType.GetGlobalFullName();

        var hasContentValue = HasContentValueParameter();

        return new AttachedPropertyModel(
            IsHidden: isHidden,
            XmlDoc: isHidden ? null : ContainingType.GetXmlDoc(_fieldInfo),
            OwnerName: ComponentName,
            Name: ComponentFieldName,
            Type: GetAttachedPropertyType(),
            IsRenderFragment: IsRenderFragmentProperty,
            AvaloniaField: $"{AvaloniaContainingTypeName}.{AvaloniaFieldName}",
            AvaloniaName: AvaloniaFieldName[..^8],
            HostType: hostType,
            ClearValueHostType: HostType.TypeKind == TypeKind.Interface ? "global::Avalonia.AvaloniaObject" : hostType,
            ExtensionHostType: extensionHostType,
            // A content property's markup goes to the attachment component; attributes and extension methods set
            // its value, so they use the attached property's own name and type (ToolTip.Tip, not ToolTip.ChildContent).
            RegistryName: IsRenderFragmentProperty ? AvaloniaFieldName[..^8] : ComponentFieldName,
            ValueType: IsRenderFragmentProperty ? originalType : GetAttachedPropertyType(),
            ConvertedValue: $"AttachedPropertyRegistry.ConvertValue<{originalType}>(value)",
            ContentValueName: hasContentValue ? AvaloniaFieldName[..^8] : null,
            ContentValueType: hasContentValue ? originalType : null);
    }

    /// <summary>
    /// An object-typed content property (e.g. <c>ToolTip.Tip</c>): its markup goes into <c>ChildContent</c>, so its own
    /// name is free for a value parameter as well. Then <c>&lt;ToolTip_Attachment Tip="@value" /&gt;</c> works like
    /// <c>&lt;ToolTip_Attachment&gt;@value&lt;/ToolTip_Attachment&gt;</c>, like the <c>[Content]</c> value parameter of elements.
    /// </summary>
    private bool HasContentValueParameter()
    {
        return IsRenderFragmentProperty
            && !IsGeneric
            && !_fieldInfo.IsHidingMember()
            && ComponentFieldName == "ChildContent"
            && !ContainingType.Settings.Aliases.ContainsKey(AvaloniaFieldName);
    }

    internal static GeneratedFieldInfo[] GetValueProperties(GeneratedTypeInfo generatedType)
    {
        var componentInfo = generatedType.Settings;

        var props = GetMembers<IFieldSymbol>(componentInfo.TypeSymbol, generatedType.Settings.Include)
            .Where(p => !componentInfo.Exclude.Contains(p.Name))
            .Where(p => !componentInfo.ContentProperties.Contains(p.Name))
            .Where(IsPublicField)
            .Where(prop => IsExplicitlyAllowed(prop, generatedType) || !DisallowedComponentTypes.Contains(prop.Type.GetFullName()))
            .Where(prop => prop.Type.GetFullName() == "Avalonia.Media.Brush")
            .OrderBy(prop => prop.Name, StringComparer.OrdinalIgnoreCase);

        return props.Select(GeneratedFieldInfo? (prop) =>
            {
                if (prop.Type.GetFullName() == "Avalonia.Media.Brush")
                {
                    var propName = prop.Name.Replace("Brush", "") + "Color";

                    if (prop.ContainingType.GetProperty(propName, includeBaseTypes: true) is not null)
                    {
                        return null;
                    }

                    return new GeneratedFieldInfo(generatedType, prop, GeneratedFieldKind.AttachedProperty)
                    {
                        ComponentFieldName = propName,
                        //ComponentType = generatedType.GetTypeNameAndAddNamespace("Avalonia.Media", "Color")
                    };
                }
                else
                {
                    return new GeneratedFieldInfo(generatedType, prop, GeneratedFieldKind.AttachedProperty);
                }
            })
            .OfType<GeneratedFieldInfo>()
            .ToArray();
    }

    internal static GeneratedFieldInfo[] GetAttachedProperties(GeneratedTypeInfo generatedType)
    {
        if (generatedType.TypeName == "ToolTip")
        {

        }
        var componentInfo = generatedType.Settings;

        var props = GetMembers<IFieldSymbol>(componentInfo.TypeSymbol, generatedType.Settings.Include)
            .Where(p => !componentInfo.Exclude.Contains(p.Name))
            //.Where(p => !componentInfo.ContentProperties.Contains(p.Name))
            .Where(p => p.DeclaredAccessibility == Accessibility.Public)
            .Where(p => componentInfo.TypeSymbol.GetMethod("Set" + p.Name[..^8])?.DeclaredAccessibility == Accessibility.Public)
            .Where(prop => IsExplicitlyAllowed(prop, generatedType) || !DisallowedComponentTypes.Contains(prop.Type.GetFullName()))
            //.Where(prop => prop.Type.GetFullName() == "Avalonia.Media.Brush")
            .Where(prop => prop.Type.GetFullName().StartsWith("Avalonia.AttachedProperty"))
            .OrderBy(prop => prop.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return props.Select(GeneratedFieldInfo? (prop) =>
        {

            if (prop.Type.GetFullName() == "Avalonia.Media.Brush")
            {
                var propName = prop.Name.Replace("Brush", "") + "Color";

                if (prop.ContainingType.GetField(propName, includeBaseTypes: true) is not null)
                {
                    return null;
                }

                return new GeneratedFieldInfo(generatedType, prop, GeneratedFieldKind.AttachedProperty)
                {
                    ComponentFieldName = propName,
                    //ComponentType = generatedType.GetTypeNameAndAddNamespace("Avalonia.Media", "Color")
                };
            }
            else
            {
                var isContent = componentInfo.ContentProperties.Any(x => x == prop.Name);
                return new GeneratedFieldInfo(generatedType, prop, isContent ? GeneratedFieldKind.RenderFragment : GeneratedFieldKind.AttachedProperty);
            }
        })
            .OfType<GeneratedFieldInfo>()
            .ToArray();
    }


    private static string GetAttachedPropertyTypeName(IFieldSymbol fieldSymbol, GeneratedTypeInfo containingType, bool isRenderFragmentProperty = false, bool makeNullable = false)
    {
        var typeSymbol = ((INamedTypeSymbol)fieldSymbol.Type).TypeArguments[0];
        var isGeneric = containingType.Settings.GenericProperties.TryGetValue(fieldSymbol.Name, out var typeArgument);
        var typeArgumentName = typeArgument is null ? "T" : containingType.GetTypeNameAndAddNamespace(typeArgument);

        if (typeSymbol is not INamedTypeSymbol namedTypeSymbol)
        {
            return containingType.GetTypeNameAndAddNamespace(typeSymbol);
        }
        else if (namedTypeSymbol.IsGenericType
            && namedTypeSymbol.ConstructedFrom.SpecialType == SpecialType.System_Collections_Generic_IList_T
            && namedTypeSymbol.TypeArguments[0].SpecialType == SpecialType.System_String)
        {
            // Lists of strings are special-cased because they are handled specially by the handlers as a comma-separated list
            return "string";
        }
        else if (isRenderFragmentProperty)
        {
            return isGeneric ? $"RenderFragment<{typeArgumentName}>" : "RenderFragment";
        }
        else if (makeNullable && namedTypeSymbol.IsValueType && !namedTypeSymbol.IsNullableStruct())
        {
            return containingType.GetTypeNameAndAddNamespace(typeSymbol) + "?";
        }
        else if (namedTypeSymbol.SpecialType == SpecialType.System_Collections_IEnumerable && isGeneric)
        {
            return containingType.GetTypeNameAndAddNamespace("System.Collections.Generic", $"IEnumerable<{typeArgumentName}>");
        }
        else if (namedTypeSymbol.GetFullName() == "System.Collections.IList" && isGeneric)
        {
            return containingType.GetTypeNameAndAddNamespace("System.Collections.Generic", $"IList<{typeArgumentName}>");
        }
        else if (namedTypeSymbol.GetFullName() == "Avalonia.Data.BindingBase" && isGeneric)
        {
            return "Func<T, string>";
        }
        else if (namedTypeSymbol.SpecialType == SpecialType.System_Object && isGeneric)
        {
            return typeArgumentName;
        }
        else
        {
            return containingType.GetTypeNameAndAddNamespace(namedTypeSymbol);
        }
    }

    private static string GetOriginalAttachedPropertyTypeName(IFieldSymbol fieldSymbol, GeneratedTypeInfo containingType, bool isRenderFragmentProperty = false, bool makeNullable = false)
    {
        var typeSymbol = ((INamedTypeSymbol)fieldSymbol.Type).TypeArguments[0];
        var isGeneric = containingType.Settings.GenericProperties.TryGetValue(fieldSymbol.Name, out var typeArgument);
        var typeArgumentName = typeArgument is null ? "T" : containingType.GetTypeNameAndAddNamespace(typeArgument);

        if (typeSymbol is not INamedTypeSymbol namedTypeSymbol)
        {
            return containingType.GetTypeNameAndAddNamespace(typeSymbol);
        }
        else if (namedTypeSymbol.IsGenericType
            && namedTypeSymbol.ConstructedFrom.SpecialType == SpecialType.System_Collections_Generic_IList_T
            && namedTypeSymbol.TypeArguments[0].SpecialType == SpecialType.System_String)
        {
            // Lists of strings are special-cased because they are handled specially by the handlers as a comma-separated list
            return "string";
        }
        else if (makeNullable && namedTypeSymbol.IsValueType && !namedTypeSymbol.IsNullableStruct())
        {
            return containingType.GetTypeNameAndAddNamespace(typeSymbol) + "?";
        }
        else if (namedTypeSymbol.SpecialType == SpecialType.System_Collections_IEnumerable && isGeneric)
        {
            return containingType.GetTypeNameAndAddNamespace("System.Collections.Generic", $"IEnumerable<{typeArgumentName}>");
        }
        else if (namedTypeSymbol.GetFullName() == "System.Collections.IList" && isGeneric)
        {
            return containingType.GetTypeNameAndAddNamespace("System.Collections.Generic", $"IList<{typeArgumentName}>");
        }
        else if (namedTypeSymbol.SpecialType == SpecialType.System_Object && isGeneric)
        {
            return typeArgumentName;
        }
        else
        {
            return containingType.GetTypeNameAndAddNamespace(namedTypeSymbol);
        }
    }

    private static bool IsExplicitlyAllowed(IFieldSymbol fieldInfo, GeneratedTypeInfo generatedType)
    {
        return generatedType.Settings.Include.Contains(fieldInfo.Name)
            || fieldInfo.Type.SpecialType == SpecialType.System_Object && generatedType.Settings.GenericProperties.ContainsKey(fieldInfo.Name);
    }

    private static bool IsPublicField(IFieldSymbol fieldInfo)
    {
        return fieldInfo.DeclaredAccessibility == Accessibility.Public
            && IsBrowsable(fieldInfo)
            && !IsObsolete(fieldInfo);
    }

    private static bool IsBrowsable(ISymbol propInfo)
    {
        // [EditorBrowsable(EditorBrowsableState.Never)]
        return !propInfo.GetAttributes().Any(a => a.AttributeClass?.Name == nameof(EditorBrowsableAttribute)
            && a.ConstructorArguments.FirstOrDefault().Value?.Equals((int)EditorBrowsableState.Never) == true);
    }

    private static bool IsObsolete(ISymbol symbol)
    {
        return symbol.GetAttributes().Any(a => a.AttributeClass?.Name == nameof(ObsoleteAttribute));
    }

    private static readonly List<string> DisallowedComponentTypes = new()
    {
        //"Microsoft.Avalonia.Controls.Button.ButtonContentLayout", // TODO: This is temporary; should be possible to add support later
        //"Microsoft.Avalonia.Controls.ColumnDefinitionCollection",
        //"Microsoft.Avalonia.Controls.PointCollection",
        //"Microsoft.Avalonia.Controls.DoubleCollection",
        //"Microsoft.Avalonia.Controls.ControlTemplate",
        //"Microsoft.Avalonia.Controls.DataTemplate",
        //"Microsoft.Avalonia.Controls.Element",
        //"Microsoft.Avalonia.Font", // TODO: This is temporary; should be possible to add support later
        //"Microsoft.Avalonia.Graphics.Font", // TODO: This is temporary; should be possible to add support later
        //"Microsoft.Avalonia.Controls.FormattedString",
        //"Microsoft.Avalonia.Controls.Shapes.Geometry",
        //"Microsoft.Avalonia.Controls.GradientStopCollection",
        //"System.Windows.Input.ICommand",
        //"System.Object",
        //"Microsoft.Avalonia.Controls.Page",
        //"Microsoft.Avalonia.Controls.RowDefinitionCollection",
        //"Microsoft.Avalonia.Controls.Shadow",
        //"Microsoft.Avalonia.Controls.ShellContent",
        //"Microsoft.Avalonia.Controls.ShellItem",
        //"Microsoft.Avalonia.Controls.ShellSection",
        //"Microsoft.Avalonia.Controls.IVisual",
        //"Microsoft.Avalonia.Controls.View",
        //"Microsoft.Avalonia.Graphics.IShape",
        //"Microsoft.Avalonia.IView",
        //"Microsoft.Avalonia.IViewHandler"
    };

    private string GetTypeNameAndAddNamespace(ITypeSymbol type)
    {
        return ContainingType.GetTypeNameAndAddNamespace(type);
    }

    private string GetTypeNameAndAddNamespace(string @namespace, string typeName)
    {
        return ContainingType.GetTypeNameAndAddNamespace(@namespace, typeName);
    }

    private static IEnumerable<T> GetMembers<T>(ITypeSymbol typeSymbol, IEnumerable<string> includeBaseMemberNames) where T : ISymbol
    {
        var baseMembers = includeBaseMemberNames
            .Select(member => typeSymbol.GetMember(member, true))
            .Where(member => member is not null);

        return typeSymbol.GetMembers().Union(baseMembers, SymbolEqualityComparer.Default).OfType<T>();
    }
}
