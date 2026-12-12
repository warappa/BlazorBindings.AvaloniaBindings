// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using BlazorBindings.AvaloniaBindings.Elements.DataTemplates;
using BlazorBindings.AvaloniaBindings.Elements.Internal;
using BlazorBindings.AvaloniaBindings.Elements.Internal.DataTemplates;
using Microsoft.AspNetCore.Components.Rendering;
using System.Collections;

namespace BlazorBindings.AvaloniaBindings;

/// <remarks>Experimental API, subject to change.</remarks>
[RequiresPreviewFeatures]
public static class RenderTreeBuilderHelper
{
    public static void AddContentProperty<TNativeControl>(
        RenderTreeBuilder builder,
        int sequence,
        RenderFragment? content,
        Action<TNativeControl?, object?> setPropertyAction)
    {
        if (content is not null)
        {
            builder.OpenRegion(sequence);

            builder.OpenComponent<ContentPropertyComponent<TNativeControl>>(0);
            builder.AddAttribute(1, nameof(ContentPropertyComponent<TNativeControl>.ChildContent), content);
            builder.AddAttribute(2, nameof(ContentPropertyComponent<TNativeControl>.SetPropertyAction), setPropertyAction);
            builder.CloseComponent();

            builder.CloseRegion();
        }
    }

    internal static void AddInlineContentProperty<TControl>(
        RenderTreeBuilder builder,
        int sequence,
        RenderFragment? content,
        Func<TControl, Avalonia.Controls.Documents.InlineCollection> inlinesAccessor,
        Action<TControl, string?> setTextAction)
        where TControl : class
    {
        if (content is not null)
        {
            builder.OpenRegion(sequence);

            builder.OpenComponent<InlineContentComponent<TControl>>(0);
            builder.AddAttribute(1, nameof(InlineContentComponent<TControl>.ChildContent), content);
            builder.AddAttribute(2, nameof(InlineContentComponent<TControl>.InlinesAccessor), inlinesAccessor);
            builder.AddAttribute(3, nameof(InlineContentComponent<TControl>.SetTextAction), setTextAction);
            builder.CloseComponent();

            builder.CloseRegion();
        }
    }

    public static void AddListContentProperty<TControl, TItem>(
        RenderTreeBuilder builder,
        int sequence,
        RenderFragment? content,
        Func<TControl, IList> listPropertyAccessor)
        where TItem : class
    {
        if (content is not null)
        {
            builder.OpenRegion(sequence);

            builder.OpenComponent<ListContentPropertyComponent<TControl, TItem>>(0);
            builder.AddAttribute(1, nameof(ListContentPropertyComponent<TControl, TItem>.ChildContent), content);
            builder.AddAttribute(2, nameof(ListContentPropertyComponent<TControl, TItem>.ListPropertyAccessor), listPropertyAccessor);
            builder.CloseComponent();

            builder.CloseRegion();
        }
    }

    public static void AddDataTemplateProperty<TControl, TItem>(
        RenderTreeBuilder builder,
        int sequence,
        RenderFragment<TItem>? template,
        Action<TControl, Avalonia.Controls.Templates.IDataTemplate> setDataTemplateAction)
    {
        if (template is not null)
        {
            builder.OpenRegion(sequence);

            builder.OpenComponent<DataTemplateItemsComponent<TControl, TItem>>(0);
            builder.AddAttribute(1, nameof(DataTemplateItemsComponent<TControl, TItem>.SetDataTemplateAction), setDataTemplateAction);
            builder.AddAttribute(2, nameof(DataTemplateItemsComponent<TControl, TItem>.Template), template);
            builder.CloseComponent();

            builder.CloseRegion();
        }
    }

    public static void AddDataTemplateProperty<T>(
        RenderTreeBuilder builder,
        int sequence,
        RenderFragment? template,
        Action<T, AvaloniaDataTemplate> setDataTemplateAction)
        // AvaloniaObject, not Control: templates also live on non-control objects, e.g. DataGridColumn.HeaderTemplate.
        where T : AvaloniaObject
    {
        if (template is not null)
        {
            builder.OpenRegion(sequence);

            // These templates (ContentTemplate, HeaderTemplate, ...) don't get the item, but the items
            // component works with item templates: wrap the fragment into one that ignores the item.
            builder.OpenComponent<DataTemplateItemsComponent<T, object>>(0);
            builder.AddAttribute(1, nameof(DataTemplateItemsComponent<T, object>.SetDataTemplateAction), setDataTemplateAction);
            builder.AddAttribute(2, nameof(DataTemplateItemsComponent<T, object>.Template), (RenderFragment<object>)(_ => template));
            builder.CloseComponent();

            builder.CloseRegion();
        }
    }

    public static void AddControlTemplateProperty<TNativeControl, TNativeTemplate>(
        RenderTreeBuilder builder,
        int sequence,
        RenderFragment? template,
        //Action<T, Avalonia.Controls.ITemplate<T>> setControlTemplateAction)
        Action<TNativeControl, TNativeTemplate> setControlTemplateAction)
        where TNativeControl : TemplatedControl //AvaloniaBindableObject
    {
        if (template is not null)
        {
            builder.OpenRegion(sequence);

            builder.OpenComponent<ControlTemplateItemsComponent<TNativeControl, TNativeTemplate>>(0);
            builder.AddAttribute(1, nameof(ControlTemplateItemsComponent<TNativeControl, TNativeTemplate>.SetControlTemplateAction), setControlTemplateAction);
            builder.AddAttribute(2, nameof(ControlTemplateItemsComponent<TNativeControl, TNativeTemplate>.Template), template);
            builder.AddComponentReferenceCapture(3, reference => { });
            builder.CloseComponent();

            builder.CloseRegion();
        }
    }

    internal static void AddItemsSourceProperty<TControl, TItem>(
        RenderTreeBuilder builder,
        int sequence,
        IEnumerable<TItem>? items,
        Func<TItem, object>? keySelector,
        Action<TControl, ICollection<TItem>> collectionSetter)
    {
        if (items is null)
            return;

        builder.OpenRegion(sequence);

        builder.OpenComponent<ItemsSourceComponent<TControl, TItem>>(0);
        builder.AddAttribute(1, nameof(ItemsSourceComponent<TControl, TItem>.Items), items);
        builder.AddAttribute(2, nameof(ItemsSourceComponent<TControl, TItem>.CollectionSetter), collectionSetter);

        if (keySelector is not null)
            builder.AddAttribute(3, nameof(ItemsSourceComponent<TControl, TItem>.KeySelector), keySelector);

        builder.CloseComponent();

        builder.CloseRegion();
    }
}
