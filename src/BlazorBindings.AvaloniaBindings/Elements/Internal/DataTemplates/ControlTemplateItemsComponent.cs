// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Templates;
using Microsoft.AspNetCore.Components.Rendering;

namespace BlazorBindings.AvaloniaBindings.Elements.Internal.DataTemplates;

/// <summary>
/// This ControlTemplate implementation wraps the content in an additional View, therefore it is not suitable in cases when non-View content
/// is expected from template.
/// </summary>
internal class ControlTemplateItemsComponent<TControl, TTemplate> : NativeControlComponentBase, IContainerElementHandler, INonPhysicalChild
    where TControl : TemplatedControl
{
    protected override void RenderAdditionalElementContent(RenderTreeBuilder builder, ref int sequence)
    {
        base.RenderAdditionalElementContent(builder, ref sequence);

        if (SetControlTemplateAction is not null)
        {
            if (typeof(ITemplate<AC.Panel>).IsAssignableFrom(typeof(TTemplate)))
            {
                RenderTreeBuilderHelper.AddContentProperty<TControl>(builder, sequence++, Template, (x, value) =>
                {
                    var control = (AvaloniaControl?)value;
                    var controlTemplate = new ItemsPanelTemplate()
                    {
                        Content = (Func<IServiceProvider, object?>)((serviceProvider) =>
                            control is null ? null : new TemplateResult<AvaloniaControl>(control, new NameScope()))
                    };

                    SetControlTemplateAction(Parent, (TTemplate)(object)controlTemplate);
                });
            }
            else if (typeof(TTemplate).IsAssignableTo(typeof(IControlTemplate)))
            {
                RenderTreeBuilderHelper.AddContentProperty<TControl>(builder, sequence++, Template, (x, value) =>
                {
                    var controlTemplate = new ControlTemplate
                    {
                        Content = (Func<IServiceProvider, object>)((serviceProvider) =>
                        {
                            var application = Avalonia.Application.Current as IAvaloniaBlazorApplication
                                ?? throw new InvalidOperationException($"The current Avalonia application must implement {nameof(IAvaloniaBlazorApplication)}.");
                            var renderer = application.ServiceProvider.GetRequiredService<AvaloniaBlazorBindingsRenderer>();
                            var elementTask = renderer.GetElementFromRenderedComponent(typeof(RootContainerComponent), new Dictionary<string, object?>
                            {
                                [nameof(RootContainerComponent.ChildContent)] = Template,
                                //[nameof(RootContainerComponent.OnElementAdded)] = EventCallback.Factory.Create<object>(this, OnElementAdded)
                            });

                            AwaitVoid(elementTask);

                            return new TemplateResult<AvaloniaControl>((AvaloniaControl)elementTask.Result.Element, new NameScope());
                        })
                    };

                    SetControlTemplateAction(Parent, (TTemplate)(object)controlTemplate);

                });
            }

            else
            {
                throw new NotSupportedException($"{typeof(TTemplate).Name} is not yet supported");
            }

        }
    }

    static async void AwaitVoid(Task task) => await task;

    [Parameter] public Action<TControl, TTemplate> SetControlTemplateAction { get; set; } = default!;

    [Parameter] public RenderFragment? Template { get; set; }

    private TControl? _parent;

    private TControl Parent => _parent ?? throw new InvalidOperationException($"{GetType().Name} requires a parent element of type {typeof(TControl).Name}.");

    void INonPhysicalChild.SetParent(object? parentElement)
    {
        _parent = parentElement as TControl;
    }

    void INonPhysicalChild.RemoveFromParent(object? parentElement) { }
    void IContainerElementHandler.AddChild(object? child, int physicalSiblingIndex) { }
    void IContainerElementHandler.RemoveChild(object? child, int physicalSiblingIndex) { }
    object? IElementHandler.TargetElement => null;
}