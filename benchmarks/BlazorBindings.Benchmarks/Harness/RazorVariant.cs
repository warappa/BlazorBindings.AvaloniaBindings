using Window = Avalonia.Controls.Window;
using Avalonia.Controls.ApplicationLifetimes;
using BlazorBindings.AvaloniaBindings;
using BlazorBindings.Benchmarks.Razor;
using BlazorBindings.Benchmarks.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>The library's way: the root component renders into the application's main window.</summary>
public sealed class RazorVariant : IVariant
{
    private readonly INavigation _navigation;

    public RazorVariant(BenchmarkApplication app, IClassicDesktopStyleApplicationLifetime lifetime)
    {
        var renderer = app.ServiceProvider.GetRequiredService<AvaloniaBlazorBindingsRenderer>();
        Ui.Pump(renderer.AddComponent<RazorRoot>(app, new() { [nameof(RazorRoot.Shell)] = Shell }));
        Window = lifetime.MainWindow ?? throw new InvalidOperationException("The root component did not create the main window.");
        Ui.ShowWindow(Window);
        _navigation = app.ServiceProvider.GetRequiredService<INavigation>();
    }

    public string Name => "razor";

    public ShellViewModel Shell { get; } = new();

    public Window Window { get; }

    public bool Supports(ShellPage page) => true;

    public void ShowPage(ShellPage page) => Shell.Page = page;

    public void PushDetail() => Ui.Pump(_navigation.PushAsync<DetailPage>(animated: false));

    public void PopDetail() => Ui.Pump(_navigation.PopAsync(animated: false));
}
