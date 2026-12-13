using Avalonia.Controls;
using BlazorBindings.Benchmarks.ViewModels;
using BlazorBindings.Benchmarks.Xaml;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// The XAML twin, hosted like the Razor variant in its own window. Avalonia 11 has no pages: a page stack shown in a
/// transitioning content control without transition, like the library's navigation view with animated: false.
/// Switching a page creates its view anew, as the Razor shell does.
/// </summary>
public sealed class XamlVariant : IVariant
{
    private readonly ContentControl _host = new();
    private readonly TransitioningContentControl _presenter = new() { PageTransition = null };
    private readonly Stack<Control> _pages = new();

    public XamlVariant()
    {
        Window = new Window { Content = _presenter };
        _pages.Push(_host);
        _presenter.Content = _host;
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
        var page = new ContentControl { Tag = "detail-page", Content = new DetailView() };
        LeakTracker.Track("xaml.detail_page.page", page);
        _pages.Push(page);
        _presenter.Content = page;
    }

    public void PopDetail()
    {
        _pages.Pop();
        _presenter.Content = _pages.Peek();
    }
}
