// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace BlazorBindings.AvaloniaBindings.Elements.DataTemplates;

#pragma warning disable CA1812 // Avoid uninstantiated internal classes. Class is used as generic parameter.
internal class DataTemplateItemsComponent<TControl, TItem> : NativeControlComponentBase, IContainerElementHandler, INonPhysicalChild
#pragma warning restore CA1812 // Avoid uninstantiated internal classes
{
    protected override RenderFragment GetChildContent() => builder =>
    {
        foreach (var itemRoot in _itemRoots)
        {
            builder.OpenComponent<InitializedContentView>(1);
            // Roots are removed from the middle of the list when Avalonia discards them.
            // The key makes sure Blazor removes exactly that root's components instead of
            // shifting all following components onto other roots.
            builder.SetKey(itemRoot);

            builder.AddAttribute(2, nameof(InitializedContentView.NativeControl), itemRoot);
            builder.AddAttribute(3, "ChildContent", (RenderFragment)(builder =>
            {
                builder.OpenComponent<DataTemplateItemComponent<TItem>>(4);
                builder.AddAttribute(5, nameof(DataTemplateItemComponent<TItem>.ContentView), itemRoot);
                builder.AddAttribute(6, nameof(DataTemplateItemComponent<TItem>.Template), Template);
                builder.AddAttribute(7, nameof(DataTemplateItemComponent<TItem>.ParentRenderVersion), _parentRenderVersion);
                builder.AddAttribute(8, nameof(DataTemplateItemComponent<TItem>.InitialItem), _initialItems.GetValueOrDefault(itemRoot));
                builder.CloseComponent();
            }));

            builder.CloseComponent();
        }
    };

    [Parameter] public Action<TControl, AvaloniaDataTemplate> SetDataTemplateAction { get; set; } = default!;

    [Parameter] public RenderFragment<TItem> Template { get; set; } = default!;

    // Incremented whenever the parent passes parameters, i.e. whenever the parent re-rendered.
    // Item components re-render on a new version (the template may capture changed state even if the
    // delegate instance is the same), but not when this component only re-renders to add or release roots.
    private int _parentRenderVersion;

    protected override void OnParametersSet()
    {
        _parentRenderVersion++;
        base.OnParametersSet();
    }

    private readonly List<AvaloniaContentView> _itemRoots = [];
    // Roots that have had a parent at least once. Only those can become orphaned;
    // a fresh root has no parent until Avalonia attaches it to its presenter.
    private readonly HashSet<AvaloniaContentView> _attachedRoots = [];
    private bool _releaseScheduled;

    // The item Avalonia built each root for. The root inherits it as DataContext only once it is attached, so this is
    // what the content is rendered for before that.
    private readonly Dictionary<AvaloniaContentView, object?> _initialItems = [];

    /// <summary>
    /// Creates the root of one item and renders the item's content into it before returning, so Avalonia attaches a
    /// complete item to the tree, as with a XAML data template, instead of an empty root that is filled once it is live
    /// (each control of the item attached to the live tree on its own, and a second layout pass).
    /// </summary>
    public AvaloniaContentView AddTemplateRoot(object? item)
    {
        var templateRoot = new AvaloniaContentView();
        templateRoot.PropertyChanged += OnTemplateRootPropertyChanged;
        _itemRoots.Add(templateRoot);
        _initialItems[templateRoot] = item;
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
            // The data template is not recycling: once a presenter drops a root, Avalonia never
            // uses it again. Release it after the current pass, in case it is only being re-parented.
            _releaseScheduled = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(ReleaseOrphanedRoots, Avalonia.Threading.DispatcherPriority.Background);
        }
    }

    private void ReleaseOrphanedRoots()
    {
        _releaseScheduled = false;

        var removed = _itemRoots.RemoveAll(root =>
        {
            if (root.Parent is not null || !_attachedRoots.Contains(root))
                return false;

            root.PropertyChanged -= OnTemplateRootPropertyChanged;
            _attachedRoots.Remove(root);
            _initialItems.Remove(root);
            return true;
        });

        if (removed > 0)
            StateHasChanged();
    }

    void INonPhysicalChild.SetParent(object? parentElement)
    {
        if (parentElement is not TControl parent)
            throw new InvalidOperationException($"{GetType().Name} requires a parent element of type {typeof(TControl).Name}.");

        var dataTemplate = new AC.Templates.FuncDataTemplate(typeof(TItem),
            (item, namescope) => (AC.Control)AddTemplateRoot(item));
        SetDataTemplateAction(parent, dataTemplate);
    }

    void INonPhysicalChild.RemoveFromParent(object? parentElement) { }
    object? IElementHandler.TargetElement => null;
    void IContainerElementHandler.AddChild(object? child, int physicalSiblingIndex) { }
    void IContainerElementHandler.RemoveChild(object? child, int physicalSiblingIndex) { }
}
