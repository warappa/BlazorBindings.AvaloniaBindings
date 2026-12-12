// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Templates;
using BlazorBindings.AvaloniaBindings.Elements.DataTemplates;
using Microsoft.AspNetCore.Components.Rendering;

namespace BlazorBindings.AvaloniaBindings.Elements.Internal.DataTemplates;

/// <summary>
/// Renders a control template (<see cref="IControlTemplate"/>) or a panel template.
/// </summary>
/// <remarks>
/// Every time Avalonia applies a control template, the template's content is rendered into a new root
/// (a <see cref="AvaloniaContentView"/>), which is therefore an additional element in the templated control's
/// visual tree. The roots are rendered as children of this component, so the template content takes part in
/// the owner's render tree: it re-renders with the owner and receives its cascading values.
/// </remarks>
internal class ControlTemplateItemsComponent<TControl, TTemplate> : NativeControlComponentBase, IContainerElementHandler, INonPhysicalChild
    where TControl : TemplatedControl
{
    private static readonly bool IsControlTemplate = typeof(TTemplate).IsAssignableTo(typeof(IControlTemplate));

    private readonly List<AvaloniaContentView> _templateRoots = [];
    // Roots that have had a parent at least once. Only those can become orphaned;
    // a fresh root has no parent until Avalonia adds it to the templated control.
    private readonly HashSet<AvaloniaContentView> _attachedRoots = [];
    private bool _releaseScheduled;

    [Parameter] public Action<TControl, TTemplate> SetControlTemplateAction { get; set; } = default!;

    [Parameter] public RenderFragment? Template { get; set; }

    private TControl? _parent;

    private TControl Parent => _parent ?? throw new InvalidOperationException($"{GetType().Name} requires a parent element of type {typeof(TControl).Name}.");

    protected override RenderFragment? GetChildContent() => IsControlTemplate ? RenderTemplateRoots : null;

    private void RenderTemplateRoots(RenderTreeBuilder builder)
    {
        foreach (var templateRoot in _templateRoots)
        {
            builder.OpenComponent<InitializedContentView>(0);
            // Roots are released from the middle of the list: the key makes sure Blazor removes exactly
            // that root's components instead of shifting the following components onto other roots.
            builder.SetKey(templateRoot);
            builder.AddAttribute(1, nameof(InitializedContentView.NativeControl), templateRoot);
            builder.AddAttribute(2, "ChildContent", Template);
            builder.CloseComponent();
        }
    }

    protected override void RenderAdditionalElementContent(RenderTreeBuilder builder, ref int sequence)
    {
        base.RenderAdditionalElementContent(builder, ref sequence);

        if (IsControlTemplate || SetControlTemplateAction is null)
        {
            return;
        }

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
        else
        {
            throw new NotSupportedException($"{typeof(TTemplate).Name} is not yet supported");
        }
    }

    private AvaloniaContentView AddTemplateRoot()
    {
        var templateRoot = new AvaloniaContentView();
        templateRoot.PropertyChanged += OnTemplateRootPropertyChanged;
        _templateRoots.Add(templateRoot);

        // Outside of a render batch (Avalonia applies templates during layout) this renders synchronously,
        // so the template's content is there when Avalonia adds the root to the templated control.
        StateHasChanged();
        return templateRoot;
    }

    private void OnTemplateRootPropertyChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != Avalonia.StyledElement.ParentProperty || sender is not AvaloniaContentView root)
            return;

        if (e.NewValue is not null)
        {
            _attachedRoots.Add(root);
        }
        else if (!_releaseScheduled)
        {
            // A templated control drops its template root when it applies a template again;
            // that root is never used again. Release it after the current pass.
            _releaseScheduled = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(ReleaseOrphanedRoots, Avalonia.Threading.DispatcherPriority.Background);
        }
    }

    private void ReleaseOrphanedRoots()
    {
        _releaseScheduled = false;

        var removed = _templateRoots.RemoveAll(root =>
        {
            if (root.Parent is not null || !_attachedRoots.Contains(root))
                return false;

            root.PropertyChanged -= OnTemplateRootPropertyChanged;
            _attachedRoots.Remove(root);
            return true;
        });

        if (removed > 0)
            StateHasChanged();
    }

    void INonPhysicalChild.SetParent(object? parentElement)
    {
        _parent = parentElement as TControl;

        if (IsControlTemplate && _parent is not null)
        {
            var controlTemplate = new FuncControlTemplate((templatedParent, nameScope) => AddTemplateRoot());
            SetControlTemplateAction(_parent, (TTemplate)(object)controlTemplate);
        }
    }

    void INonPhysicalChild.RemoveFromParent(object? parentElement) { }
    void IContainerElementHandler.AddChild(object? child, int physicalSiblingIndex) { }
    void IContainerElementHandler.RemoveChild(object? child, int physicalSiblingIndex) { }
    object? IElementHandler.TargetElement => null;
}
