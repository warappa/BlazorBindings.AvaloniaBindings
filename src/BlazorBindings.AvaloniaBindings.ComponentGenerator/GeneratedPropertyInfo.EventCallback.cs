using BlazorBindings.AvaloniaBindings.ComponentGenerator.Extensions;
using Microsoft.CodeAnalysis;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

public partial class GeneratedPropertyInfo
{
    private INamedTypeSymbol? _eventHandlerType;

    /// <summary>
    /// The property whose value an event callback reports (enables <c>@bind-</c>), if any.
    /// </summary>
    private IPropertySymbol? _bindedProperty;

    /// <summary>
    /// For a <c>PropertyChanged</c>-based callback: the expression of the <c>AvaloniaProperty</c> to react to
    /// (e.g. <c>global::Avalonia.Controls.SplitView.IsPaneOpenProperty</c>).
    /// </summary>
    private string? _bindedAvaloniaProperty;

    /// <summary>
    /// The delegate type of the wrapped event. Only event callback infos have one.
    /// </summary>
    private INamedTypeSymbol EventHandlerType => _eventHandlerType
        ?? throw new InvalidOperationException($"'{ComponentPropertyName}' is not based on an event.");

    private bool IsPropertyChangedEvent => AvaloniaPropertyName == "PropertyChanged";
    private ITypeSymbol EventArgsType => GetEventArgType(EventHandlerType);

    public string GetHandleEventCallbackProperty()
    {
        /* 
            case nameof(OnClick):
                if (!Equals(OnClick, value))
                {
                    void Clicked(object sender, System.EventArgs e) => OnClick.InvokeAsync();

                    OnClick = (EventCallback)value;
                    NativeControl.Clicked -= Clicked;
                    NativeControl.Clicked += Clicked;
                }

                return true; */

        var eventName = AvaloniaPropertyName;

        var localFunctionName = $"NativeControl{eventName}";

        var localFunctionBody = GetLocalHandlerFunctionBody();

        return $@"                case nameof({ComponentPropertyName}):
                    if (!Equals({ComponentPropertyName}, value))
                    {{
                        void {localFunctionName}(object sender, {GetTypeNameAndAddNamespace(EventArgsType)} e){localFunctionBody}

                        {ComponentPropertyName} = ({ComponentType})value;
                        NativeControl.{eventName} -= {localFunctionName};
                        NativeControl.{eventName} += {localFunctionName};
                    }}
                    break;
";
    }

    private string GetLocalHandlerFunctionBody()
    {
        string argument;

        if (_bindedProperty is not null)
        {
            var componentPropertyTypeNullable = GetComponentPropertyTypeName(_bindedProperty, ContainingType, makeNullable: true);
            var componentPropertyType = GetComponentPropertyTypeName(_bindedProperty, ContainingType, makeNullable: false);
            var avaloniaPropertyType = GetTypeNameAndAddNamespace(_bindedProperty.Type);

            argument = componentPropertyTypeNullable == avaloniaPropertyType
                ? $"NativeControl.{_bindedProperty.Name}"
                : $"NativeControl.{_bindedProperty.Name} is {componentPropertyType} item ? item : default({componentPropertyTypeNullable})";
        }
        else
        {
            argument = GetEventArgType(EventHandlerType).Name != nameof(EventArgs) ? "e" : "";
        }

        if (_bindedProperty is not null && IsPropertyChangedEvent)
        {
            return $@"
                        {{
                            if ({GetPropertyChangedCondition()})
                            {{
                                var value = {argument};
                                {_bindedProperty.Name} = value;
                                InvokeEventCallback({ComponentPropertyName}, value);
                            }}
                        }}";
        }

        if (_bindedProperty is not null)
        {
            return $@"
                        {{
                            var value = {argument};
                            {_bindedProperty.Name} = value;
                            InvokeEventCallback({ComponentPropertyName}, value);
                        }}";
        }

        return string.IsNullOrEmpty(argument)
            ? $" => InvokeEventCallback({ComponentPropertyName});"
            : $" => InvokeEventCallback({ComponentPropertyName}, {argument});";
    }

    private string GetPropertyChangedCondition()
    {
        return _bindedAvaloniaProperty is not null
            ? $"e.Property == {_bindedAvaloniaProperty}"
            : $"e.Property.Name == nameof(NativeControl.{_bindedProperty!.Name})"; // only called when _bindedProperty is set
    }

    internal static GeneratedPropertyInfo[] GetEventCallbackProperties(GeneratedTypeInfo containingType)
    {
        var componentInfo = containingType.Settings;
        var componentType = componentInfo.TypeSymbol;

        // Properties whose XChanged callback comes from AvaloniaObject.PropertyChanged. An event that would otherwise
        // be inferred as the bind event of one of them (e.g. Expander.Expanded for IsExpanded) becomes a plain
        // On{Event} callback instead, so there is exactly one XChanged parameter.
        var propertyChangedEventProperties = componentInfo.PropertyChangedEvents.ToHashSet();

        var propertyChangedEvents = componentInfo.PropertyChangedEvents
            .Select(propertyForEvent =>
            {
                var propertyInfo = componentType.GetProperty(propertyForEvent, includeBaseTypes: true)
                    ?? throw new Exception($"Cannot find property {componentType.Name}.{propertyForEvent}.");

                var eventInfo = componentType.GetEvent("PropertyChanged", includeBaseTypes: true)
                    ?? throw new Exception($"Cannot find event {componentType.Name}.PropertyChanged.");

                var componentEventName = $"{propertyInfo.Name}Changed";

                var generatedPropertyInfo = new GeneratedPropertyInfo(
                    containingType,
                    "PropertyChanged",
                    containingType.GetTypeNameAndAddNamespace(componentType),
                    componentEventName,
                    GetEventCallbackType(containingType, null, propertyInfo),
                    GeneratedPropertyKind.EventCallback);

                generatedPropertyInfo._bindedProperty = propertyInfo;
                generatedPropertyInfo._eventHandlerType = (INamedTypeSymbol)eventInfo.Type;

                var avaloniaPropertyField = componentType.GetField($"{propertyInfo.Name}Property", includeBaseTypes: true);
                if (avaloniaPropertyField is { IsStatic: true, DeclaredAccessibility: Accessibility.Public })
                {
                    generatedPropertyInfo._bindedAvaloniaProperty =
                        $"{containingType.GetTypeNameAndAddNamespace(avaloniaPropertyField.ContainingType)}.{avaloniaPropertyField.Name}";
                }

                return generatedPropertyInfo;
            });

        var inferredEvents = GetMembers<IEventSymbol>(componentInfo.TypeSymbol, containingType.Settings.Include)
            .Where(e => !componentInfo.Exclude.Contains(e.Name))
            .Where(e => e.DeclaredAccessibility == Accessibility.Public && IsBrowsable(e) && !IsObsolete(e))
            .Where(e => IsSenderArgsEventHandler(e.Type))
            .Select(GeneratedPropertyInfo? (eventInfo) =>
            {
                var bindedProperty = IsBindEvent(eventInfo, out var property) && !propertyChangedEventProperties.Contains(property.Name)
                    ? property
                    : null;

                if (bindedProperty is not null && IsRenderFragmentPropertySymbol(containingType, bindedProperty))
                    return null;

                var eventCallbackName = bindedProperty is not null ? $"{bindedProperty.Name}Changed" : GetEventCallbackName(eventInfo);

                var generatedPropertyInfo = new GeneratedPropertyInfo(
                    containingType,
                    eventInfo.Name,
                    containingType.GetTypeNameAndAddNamespace(componentType),
                    eventCallbackName,
                    GetEventCallbackType(containingType, eventInfo, bindedProperty),
                    GeneratedPropertyKind.EventCallback);

                generatedPropertyInfo._bindedProperty = bindedProperty;
                generatedPropertyInfo._eventHandlerType = (INamedTypeSymbol)eventInfo.Type;
                return generatedPropertyInfo;
            })
            .OfType<GeneratedPropertyInfo>();

        return propertyChangedEvents.Concat(inferredEvents).ToArray();
    }

    private static string GetEventCallbackType(GeneratedTypeInfo containingType, IEventSymbol? eventInfo, IPropertySymbol? bindedProperty)
    {
        if (bindedProperty is not null)
        {
            var typeName = GetComponentPropertyTypeName(bindedProperty, containingType, makeNullable: true);
            return $"EventCallback<{typeName}>";
        }

        if (eventInfo is null)
            throw new ArgumentNullException(nameof(eventInfo), "Either an event or a bound property is required.");

        var eventArgType = GetEventArgType(eventInfo.Type);
        if (eventArgType.Name != nameof(EventArgs))
        {
            return $"EventCallback<{containingType.GetTypeNameAndAddNamespace(eventArgType)}>";
        }
        else
        {
            return "EventCallback";
        }
    }

    private static string GetEventCallbackName(IEventSymbol eventSymbol)
    {
        return eventSymbol.Name switch
        {
            "Clicked" => "OnClick",
            "Pressed" => "OnPress",
            "Released" => "OnRelease",
            _ => $"On{eventSymbol.Name}"
        };
    }

    private static bool IsBindEvent(IEventSymbol eventSymbol, [NotNullWhen(true)] out IPropertySymbol? property)
    {
        var properties = eventSymbol.ContainingType.GetMembers().OfType<IPropertySymbol>()
            .Where(p => IsPublicProperty(p) && HasPublicSetter(p));

        property = properties.FirstOrDefault(p =>
            eventSymbol.Name == $"{p.Name}Changed"  // e.g. Value - ValueChanged
            || eventSymbol.Name == $"{p.Name}Selected"  // e.g. Date - DateSelected
            || eventSymbol.Name == $"Is{p.Name}Changed"  // e.g. Selected - IsSelectedChanged
            || $"Is{eventSymbol.Name}" == $"{p.Name}Changed"  // e.g. IsSelected - SelectedChanged
            || $"Is{eventSymbol.Name}" == $"{p.Name}");  // e.g. IsToggled - Toggled

        return property is not null;
    }

    /// <summary>
    /// Only <c>void (object? sender, TEventArgs e)</c> delegates can be mapped to an <c>EventCallback</c>; other events
    /// (e.g. async <c>Func&lt;TArgs, Task&gt;</c> events like <c>Page.Navigating</c>) are skipped.
    /// </summary>
    private static bool IsSenderArgsEventHandler(ITypeSymbol eventHandlerType)
    {
        return eventHandlerType.GetMethod("Invoke") is { ReturnsVoid: true, Parameters.Length: 2 };
    }

    private static ITypeSymbol GetEventArgType(ITypeSymbol eventHandlerType)
    {
        var invoke = eventHandlerType.GetMethod("Invoke")
            ?? throw new InvalidOperationException($"'{eventHandlerType.Name}' is not a delegate type.");
        return invoke.Parameters[1].Type;
    }
}
