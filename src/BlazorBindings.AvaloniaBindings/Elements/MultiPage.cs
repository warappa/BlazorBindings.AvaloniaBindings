using Avalonia.Collections;
using Microsoft.AspNetCore.Components.Rendering;
using System.Collections;

namespace BlazorBindings.AvaloniaBindings.Elements;

public abstract partial class MultiPage
{
    /// <summary>
    /// The pages (e.g. tabs). Content that is not a page is shown in a <see cref="ContentPage"/>.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected override bool HandleAdditionalParameter(string name, object? value)
    {
        if (name == nameof(ChildContent))
        {
            ChildContent = (RenderFragment?)value;
            return true;
        }

        return base.HandleAdditionalParameter(name, value);
    }

    protected override void RenderAdditionalPartialElementContent(RenderTreeBuilder builder, ref int sequence)
    {
        base.RenderAdditionalPartialElementContent(builder, ref sequence);

        RenderChildContent(builder, sequence++, ChildContent);
    }

    private protected virtual void RenderChildContent(RenderTreeBuilder builder, int sequence, RenderFragment? childContent)
    {
        RenderTreeBuilderHelper.AddListContentProperty<AC.MultiPage, object>(builder, sequence, childContent,
            nativeControl => new PageList(GetOrCreatePages(nativeControl)));
    }

    private static AvaloniaList<AC.Page> GetOrCreatePages(AC.MultiPage nativeControl)
    {
        if (nativeControl.Pages is AvaloniaList<AC.Page> pages)
        {
            return pages;
        }

        pages = new AvaloniaList<AC.Page>();
        nativeControl.Pages = pages;
        return pages;
    }

    /// <summary>
    /// Maps rendered children to pages, wrapping non-page content in a <see cref="AC.ContentPage"/>.
    /// </summary>
    private sealed class PageList(AvaloniaList<AC.Page> pages) : IList
    {
        public object? this[int index]
        {
            // Unwrapped, so that callers find the child they inserted.
            get => Navigation.PageWrapping.Unwrap(pages[index]);
            set => pages[index] = Navigation.PageWrapping.AsPage(value);
        }

        public int Count => pages.Count;

        public void Insert(int index, object? value) => pages.Insert(index, Navigation.PageWrapping.AsPage(value));

        public void Remove(object? value)
        {
            var index = IndexOf(value);
            if (index >= 0)
            {
                pages.RemoveAt(index);
            }
        }

        public int IndexOf(object? value)
        {
            for (var i = 0; i < pages.Count; i++)
            {
                if (ReferenceEquals(pages[i], value) || ReferenceEquals(Navigation.PageWrapping.Unwrap(pages[i]), value))
                {
                    return i;
                }
            }

            return -1;
        }

        public bool Contains(object? value) => IndexOf(value) >= 0;
        public int Add(object? value) { Insert(Count, value); return Count - 1; }
        public void Clear() => pages.Clear();
        public void RemoveAt(int index) => pages.RemoveAt(index);
        public bool IsFixedSize => false;
        public bool IsReadOnly => false;
        public bool IsSynchronized => false;
        public object SyncRoot => this;
        public void CopyTo(Array array, int index) => ((ICollection)pages).CopyTo(array, index);
        public IEnumerator GetEnumerator() => pages.GetEnumerator();
    }
}
