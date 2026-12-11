using BlazorBindings.AvaloniaBindings.Navigation;

namespace BlazorBindings.UnitTests.Navigation;

internal static class NavigationTestHost
{
    /// <summary>
    /// Shows a fresh navigation page with a root page in the test window, hosted like an application's root page.
    /// </summary>
    public static async Task<AC.NavigationPage> CreateAsync()
    {
        var navigationPage = new AC.NavigationPage();
        await navigationPage.PushAsync(new AC.ContentPage { Content = new AC.ContentControl() }, null);
        Show(navigationPage);
        return navigationPage;
    }

    public static void Show(AC.Page rootPage)
    {
        var window = ((TestApplication)Avalonia.Application.Current!).Window!;
        window.Content = new AC.PageNavigationHost { Page = rootPage };
        window.UpdateLayout();
    }

    /// <summary>
    /// The control rendered by a navigated component (pushed controls are shown in a wrapper <see cref="AC.ContentPage"/>).
    /// </summary>
    public static AC.Control Unwrap(AC.Page page) => (AC.Control)PageWrapping.Unwrap(page)!;
}
