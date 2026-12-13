using Avalonia.Controls;
using BlazorBindings.Benchmarks.ViewModels;
using BlazorBindings.Benchmarks.Xaml;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// The XAML twin, hosted like the Razor variant (a navigation page in a page navigation host) in its own window.
/// Switching a page creates its view anew, as the Razor shell does.
/// </summary>
public sealed class XamlVariant : IVariant
{
    private readonly ContentControl _host = new();
    private readonly NavigationPage _navigationPage;

    public XamlVariant()
    {
        var rootPage = new ContentPage { Content = _host };
        NavigationPage.SetHasNavigationBar(rootPage, false);
        _navigationPage = new NavigationPage();
        Window = new Window { Content = new PageNavigationHost { Page = _navigationPage } };
        Ui.Pump(_navigationPage.PushAsync(rootPage, null));
        ShowPage(Shell.Page);
        Ui.ShowWindow(Window);
    }

    public string Name => "xaml";

    public ShellViewModel Shell { get; } = new();

    public Window Window { get; }

    public bool Supports(ShellPage page) => page != ShellPage.List;

    // Like the Razor shell: showing the page that is already shown changes nothing.
    public void ShowPage(ShellPage page)
    {
        if (Shell.Page == page && _host.Content is not null)
            return;

        Shell.Page = page;
        _host.Content = page switch
        {
            ShellPage.Dashboard => new DashboardView { DataContext = Shell.Dashboard },
            ShellPage.Detail => new DetailView(),
            ShellPage.Form => new SmallFormView { DataContext = Shell.Form },
            _ => throw new NotSupportedException($"The XAML variant has no {page} page."),
        };
    }

    public void PushDetail()
    {
        var page = new ContentPage { Tag = "detail-page", Content = new DetailView() };
        LeakTracker.Track("xaml.detail_page.page", page);
        Ui.Pump(_navigationPage.PushAsync(page, null));
    }

    public void PopDetail() => Ui.Pump(_navigationPage.PopAsync(null));
}
