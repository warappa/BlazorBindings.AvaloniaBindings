using Window = Avalonia.Controls.Window;
using Avalonia.Controls.ApplicationLifetimes;
using BlazorBindings.AvaloniaBindings;
using BlazorBindings.Benchmarks.Razor;
using BlazorBindings.Benchmarks.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// The library's way on Avalonia 11: the application's root component (<see cref="RazorRoot"/>, rendered at startup,
/// see <see cref="AvaloniaSetup.Start"/>) fills the main window, which the library hosts in its own navigation view.
/// </summary>
public sealed class RazorVariant : IVariant
{
    private readonly INavigation _navigation;

    public RazorVariant(BenchmarkApplication app, IClassicDesktopStyleApplicationLifetime lifetime)
    {
        Shell = app.ServiceProvider.GetService<ShellViewModel>()
            ?? throw new InvalidOperationException("The application was started without the Razor root (AvaloniaSetup.Start(drawing, razorRoot: true)).");
        Window = lifetime.MainWindow ?? throw new InvalidOperationException("The root component did not create the main window.");
        Ui.ShowWindow(Window);
        _navigation = app.ServiceProvider.GetRequiredService<INavigation>();
    }

    public string Name => "razor";

    public ShellViewModel Shell { get; }

    public Window Window { get; }

    public bool Supports(ShellPage page) => true;

    public void ShowPage(ShellPage page) => Shell.Page = page;

    public void PushDetail() => Ui.Pump(_navigation.PushAsync<DetailPage>(animated: false));

    public void PopDetail() => Ui.Pump(_navigation.PopAsync(animated: false));
}
