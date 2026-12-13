using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Media;
using BlazorBindings.AvaloniaBindings;
using BlazorBindings.Benchmarks.Razor;
using BlazorBindings.Benchmarks.ViewModels;
using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorBindings.Benchmarks.Harness;

public static class AvaloniaSetup
{
    /// <summary>
    /// Headless Avalonia with Skia (drawing to a bitmap is part of every sample, as for a real window) or without
    /// drawing, the Inter font for both variants on every machine, and Blazor's own metrics.
    /// With <paramref name="razorRoot"/> the application gets <see cref="RazorRoot"/> as its root component (rendered at
    /// startup, with its <see cref="ShellViewModel"/> from the services): on Avalonia 11 only a root component puts the
    /// library's navigation view into the main window. Without it (the XAML variant's own process) nothing is rendered.
    /// </summary>
    public static (BenchmarkApplication App, IClassicDesktopStyleApplicationLifetime Lifetime) Start(bool drawing, bool razorRoot = false)
    {
        var lifetime = new ClassicDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        AppBuilder.Configure<BenchmarkApplication>()
            .UseSkia()
            .WithInterFont()
            .With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" })
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = !drawing })
            .UseAvaloniaBlazorBindings(services =>
            {
                ComponentsMetricsServiceCollectionExtensions.AddComponentsMetrics(services);
                if (razorRoot)
                    services.AddSingleton(new ShellViewModel());
            })
            // Runs before OnFrameworkInitializationCompleted, which renders the root component.
            .AfterSetup(b =>
            {
                if (razorRoot)
                    ((BenchmarkApplication)b.Instance!).ComponentType = typeof(RazorRoot);
            })
            .SetupWithLifetime(lifetime);

        return ((BenchmarkApplication)Application.Current!, lifetime);
    }
}
