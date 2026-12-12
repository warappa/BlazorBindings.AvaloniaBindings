// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using BlazorBindings.AvaloniaBindings.Elements.DataTemplates;
using Avalonia.VisualTree;
using Microsoft.AspNetCore.Components.Rendering;

namespace BlazorBindings.AvaloniaBindings.Elements.Internal.DataTemplates;

/// <summary>
/// Renders a template property that Avalonia builds into controls: a control template (<see cref="IControlTemplate"/>),
/// a panel template (<see cref="ITemplate{Panel}"/>, e.g. <c>ItemsControl.ItemsPanel</c>) or a control template
/// returning one control (<see cref="ITemplate{Control}"/>, e.g. <c>GridSplitter.PreviewContent</c>).
/// </summary>
/// <remarks>
/// Every time Avalonia builds the template, a new instance of the content is rendered as a child of this component,
/// so it takes part in the owner's render tree: it re-renders with the owner and receives its cascading values.
/// A control template's content is rendered into a new root (a <see cref="AvaloniaContentView"/>), which is an
/// additional element in the templated control's visual tree. The other templates return the rendered control itself.
/// Instances Avalonia no longer uses are released.
/// </remarks>
internal class ControlTemplateItemsComponent<TControl, TTemplate> : NativeControlComponentBase, IContainerElementHandler, INonPhysicalChild
    where TControl : TemplatedControl
{
    // Plain flags rather than an enum: an enum nested in this generic class would itself be generic,
    // which NativeAOT can't support without dynamic code (Enum.GetValues).
    private static readonly bool IsControlTemplate = typeof(FuncControlTemplate).IsAssignableTo(typeof(TTemplate));
    // Checked before panels: an ITemplate<Control> property must not be limited to panels.
    private static readonly bool IsControlFactory = !IsControlTemplate && typeof(FuncTemplate<AvaloniaControl>).IsAssignableTo(typeof(TTemplate));
    private static readonly bool IsPanelFactory = !IsControlTemplate && !IsControlFactory && typeof(FuncTemplate<AC.Panel>).IsAssignableTo(typeof(TTemplate));

    private readonly List<TemplateInstance> _instances = [];
    // Instances whose element has been in the visual tree. Only those can become orphaned;
    // a fresh element has no visual parent until Avalonia adds it.
    private readonly HashSet<TemplateInstance> _attachedInstances = [];
    private bool _releaseScheduled;

    [Parameter] public Action<TControl, TTemplate> SetControlTemplateAction { get; set; } = default!;

    [Parameter] public RenderFragment? Template { get; set; }

    private TControl? _parent;

    private TControl Parent => _parent ?? throw new InvalidOperationException($"{GetType().Name} requires a parent element of type {typeof(TControl).Name}.");

    protected override RenderFragment? GetChildContent() => RenderInstances;

    private void RenderInstances(RenderTreeBuilder builder)
    {
        foreach (var instance in _instances)
        {
            if (IsControlTemplate)
            {
                builder.OpenComponent<InitializedContentView>(0);
                // Instances are released from the middle of the list: the key makes sure Blazor removes exactly
                // that instance's components instead of shifting the following components onto other instances.
                builder.SetKey(instance);
                builder.AddAttribute(1, nameof(InitializedContentView.NativeControl), instance.Element);
                builder.AddAttribute(2, "ChildContent", Template);
                builder.CloseComponent();
            }
            else
            {
                builder.OpenComponent<TemplateInstanceComponent>(3);
                builder.SetKey(instance);
                builder.AddAttribute(4, nameof(TemplateInstanceComponent.Instance), instance);
                builder.AddAttribute(5, nameof(TemplateInstanceComponent.OnElementReplaced), (Action<TemplateInstance>)OnElementReplaced);
                builder.AddAttribute(6, nameof(TemplateInstanceComponent.ChildContent), Template);
                builder.CloseComponent();
            }
        }
    }

    private TTemplate CreateTemplate()
    {
        if (IsControlTemplate)
            return (TTemplate)(object)new FuncControlTemplate((templatedParent, nameScope) => BuildControlTemplateRoot());

        if (IsControlFactory)
            return (TTemplate)(object)new FuncTemplate<AvaloniaControl>(BuildElement);

        if (IsPanelFactory)
            return (TTemplate)(object)new FuncTemplate<AC.Panel>(() => BuildElement() as AC.Panel
                ?? throw new InvalidOperationException($"The {typeof(TTemplate).Name} of {typeof(TControl).Name} must render a panel."));

        throw new NotSupportedException($"{typeof(TTemplate).Name} is not yet supported");
    }

    private AvaloniaContentView BuildControlTemplateRoot()
    {
        var root = new AvaloniaContentView();
        AddInstance(new TemplateInstance { Element = root });

        // Outside of a render batch (Avalonia applies templates during layout) this renders synchronously,
        // so the template's content is there when Avalonia adds the root to the templated control.
        StateHasChanged();
        return root;
    }

    private AvaloniaControl BuildElement()
    {
        var instance = new TemplateInstance();
        _instances.Add(instance);

        // Renders synchronously outside of a render batch, which is when Avalonia builds templates (during layout).
        StateHasChanged();

        if (instance.Element is not { } element)
        {
            _instances.Remove(instance);
            StateHasChanged();
            throw new InvalidOperationException(
                $"The {typeof(TTemplate).Name} of {typeof(TControl).Name} must render a single control, and it can only be built outside of a render batch.");
        }

        element.PropertyChanged += OnElementPropertyChanged;
        return element;
    }

    private void AddInstance(TemplateInstance instance)
    {
        instance.Element!.PropertyChanged += OnElementPropertyChanged;
        _instances.Add(instance);
    }

    private void OnElementReplaced(TemplateInstance instance)
    {
        // Avalonia already uses the element this instance built: drop the instance and let Avalonia
        // build the template again, which renders the new element.
        RemoveInstance(instance);
        SetControlTemplateAction(Parent, CreateTemplate());
        StateHasChanged();
    }

    private void RemoveInstance(TemplateInstance instance)
    {
        _instances.Remove(instance);
        _attachedInstances.Remove(instance);
        if (instance.Element is not null)
            instance.Element.PropertyChanged -= OnElementPropertyChanged;
    }

    private void OnElementPropertyChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != Avalonia.Visual.VisualParentProperty)
            return;

        var instance = _instances.Find(i => ReferenceEquals(i.Element, sender));
        if (instance is null)
            return;

        if (e.NewValue is not null)
        {
            _attachedInstances.Add(instance);
        }
        else if (!_releaseScheduled)
        {
            // Avalonia drops a built control when it builds the template again (or, for GridSplitter's
            // preview, when dragging ends); it is never used again. Release it after the current pass.
            _releaseScheduled = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(ReleaseOrphanedInstances, Avalonia.Threading.DispatcherPriority.Background);
        }
    }

    private void ReleaseOrphanedInstances()
    {
        _releaseScheduled = false;

        var orphaned = _instances
            .Where(i => _attachedInstances.Contains(i) && i.Element?.GetVisualParent() is null)
            .ToList();

        foreach (var instance in orphaned)
            RemoveInstance(instance);

        if (orphaned.Count > 0)
            StateHasChanged();
    }

    void INonPhysicalChild.SetParent(object? parentElement)
    {
        _parent = parentElement as TControl;

        if (_parent is not null)
            SetControlTemplateAction(_parent, CreateTemplate());
    }

    void INonPhysicalChild.RemoveFromParent(object? parentElement) { }
    void IContainerElementHandler.AddChild(object? child, int physicalSiblingIndex) { }
    void IContainerElementHandler.RemoveChild(object? child, int physicalSiblingIndex) { }
    object? IElementHandler.TargetElement => null;
}
