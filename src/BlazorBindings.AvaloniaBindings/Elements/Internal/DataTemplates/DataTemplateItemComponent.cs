// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Microsoft.AspNetCore.Components.Rendering;

namespace BlazorBindings.AvaloniaBindings.Elements.DataTemplates;

#pragma warning disable CA1812 // Avoid uninstantiated internal classes. Class is used as generic parameter.
internal class DataTemplateItemComponent<TItem> : ComponentBase, IDisposable
#pragma warning restore CA1812 // Avoid uninstantiated internal classes
{
    private object? _item;
    private bool _shouldRender = true;

    [Parameter] public RenderFragment<TItem> Template { get; set; } = default!;

    [Parameter] public AvaloniaContentView? ContentView { get; set; }

    [Parameter] public int ParentRenderVersion { get; set; }

    // The item the template root was built for, rendered until the root inherits its DataContext (see
    // DataTemplateItemsComponent.AddTemplateRoot).
    [Parameter] public object? InitialItem { get; set; }

    public override Task SetParametersAsync(ParameterView parameters)
    {
        foreach (var parValue in parameters)
        {
            switch (parValue.Name)
            {
                case nameof(Template):
                    Template = (RenderFragment<TItem>)parValue.Value;
                    break;

                case nameof(ParentRenderVersion):
                    var version = (int)parValue.Value;
                    if (version != ParentRenderVersion)
                    {
                        ParentRenderVersion = version;
                        _shouldRender = true;
                    }
                    break;

                case nameof(InitialItem):
                    InitialItem = parValue.Value;
                    _item ??= InitialItem;
                    break;

                case nameof(ContentView):
                    if (ContentView is null)
                    {
                        var contentView = (AvaloniaContentView)parValue.Value;
                        ContentView = contentView;
                        _item = contentView.DataContext ?? _item;
                        contentView.DataContextChanged += OnDataContextChanged;
                    }
                    else if (ContentView != parValue.Value)
                    {
                        throw new NotSupportedException("Cannot re-assign ContentView after being originally set.");
                    }
                    break;
            }
        }

        return base.SetParametersAsync(ParameterView.Empty);
    }

    // The items component re-renders all item components whenever a template root is added or released.
    // Only re-render when this item's data changed or the owner of the template re-rendered.
    protected override bool ShouldRender() => _shouldRender;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        _shouldRender = false;

        if (_item is not null)
        {
            // Keyed by the item: if this root is reused for another item, the template's components
            // are recreated instead of keeping state (fields, view models) from the previous item.
            builder.OpenComponent<TemplateContent>(0);
            builder.SetKey(_item);
            builder.AddAttribute(1, nameof(TemplateContent.ChildContent), Template.Invoke((TItem)_item));
            builder.CloseComponent();
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        var newItem = ContentView?.DataContext;

        // A detached root loses its inherited DataContext; keep showing the last item.
        if (newItem is not null && !Equals(newItem, _item))
        {
            _item = newItem;
            _shouldRender = true;
            StateHasChanged();
        }
    }

    public void Dispose()
    {
        if (ContentView is not null)
            ContentView.DataContextChanged -= OnDataContextChanged;
    }

    private sealed class TemplateContent : ComponentBase
    {
        [Parameter] public RenderFragment? ChildContent { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
    }
}
