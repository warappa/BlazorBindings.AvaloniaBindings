namespace BlazorBindings.AvaloniaBindings.Navigation;

internal static class PageWrapping
{
    /// <summary>
    /// Avalonia's page containers (<see cref="AC.NavigationPage"/>, <see cref="AC.MultiPage"/>) only accept pages:
    /// returns <paramref name="content"/> itself if it is a page, otherwise a <see cref="AC.ContentPage"/> showing it.
    /// </summary>
    public static AC.Page AsPage(object? content)
    {
        return content as AC.Page ?? new AC.ContentPage { Content = content, Tag = WrapperTag };
    }

    /// <summary>
    /// Returns the content that was given to <see cref="AsPage"/>: the wrapped content for a wrapper page, otherwise
    /// the page itself.
    /// </summary>
    public static object? Unwrap(AC.Page page)
    {
        return page is AC.ContentPage { Tag: WrapperTag } contentPage ? contentPage.Content : page;
    }

    private const string WrapperTag = "BlazorBindings.PageWrapper";
}
