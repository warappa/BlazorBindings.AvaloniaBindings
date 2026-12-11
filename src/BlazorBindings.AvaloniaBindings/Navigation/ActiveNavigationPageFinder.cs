using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.VisualTree;

namespace BlazorBindings.AvaloniaBindings.Navigation;

/// <summary>
/// Finds the navigation page that navigation applies to.
/// </summary>
/// <remarks>
/// It follows the same chain Avalonia uses to route the system back button
/// (<see cref="AC.PageNavigationHost"/>): starting at the application's root page, a navigation page continues with its
/// topmost modal, otherwise with its current page, and every other page (e.g. a tabbed page) with its current page.
/// The last navigation page on that chain is the innermost active one: the one the visible page belongs to.
/// </remarks>
internal static class ActiveNavigationPageFinder
{
    public static AC.NavigationPage? Find()
    {
        var root = GetRootContent();
        if (root is AC.PageNavigationHost host)
        {
            // The page can be given as Page or as Content (the host's default content template presents both).
            root = host.Page ?? host.Content;
        }

        // A root that is no page (e.g. a layout containing a navigation page) is searched for the outermost page.
        var page = root as AC.Page
            ?? (root as Avalonia.Visual)?.GetVisualDescendants().OfType<AC.Page>().FirstOrDefault();

        return FindInnermost(page);
    }

    internal static AC.NavigationPage? FindInnermost(AC.Page? page)
    {
        AC.NavigationPage? navigationPage = null;

        while (page is not null)
        {
            AC.Page? next;
            if (page is AC.NavigationPage currentNavigationPage)
            {
                navigationPage = currentNavigationPage;
                next = currentNavigationPage.ModalStack.Count > 0
                    ? currentNavigationPage.ModalStack[^1]
                    : currentNavigationPage.CurrentPage;
            }
            else
            {
                next = page.CurrentPage;
            }

            page = ReferenceEquals(next, page) ? null : next;
        }

        return navigationPage;
    }

    private static object? GetRootContent()
    {
        var application = Avalonia.Application.Current;

        return application?.ApplicationLifetime switch
        {
            IClassicDesktopStyleApplicationLifetime classic => classic.MainWindow?.Content,
            ISingleViewApplicationLifetime single => single.MainView,
            _ => (application as ITestApplication)?.Window?.Content
        };
    }
}
