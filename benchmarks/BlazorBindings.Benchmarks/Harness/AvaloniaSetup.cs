using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Media;
using BlazorBindings.AvaloniaBindings;
using Microsoft.AspNetCore.Components.Infrastructure;

namespace BlazorBindings.Benchmarks.Harness;

public static class AvaloniaSetup
{
    /// <summary>
    /// Headless Avalonia with Skia (drawing to a bitmap is part of every sample, as for a real window) or without
    /// drawing, the Inter font for both variants on every machine, and Blazor's own metrics.
    /// </summary>
    public static (BenchmarkApplication App, IClassicDesktopStyleApplicationLifetime Lifetime) Start(bool drawing)
    {
        var lifetime = new ClassicDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        AppBuilder.Configure<BenchmarkApplication>()
            .UseSkia()
            .UseHarfBuzz()
            .WithInterFont()
            .With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" })
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = !drawing })
            .UseAvaloniaBlazorBindings(services => ComponentsMetricsServiceCollectionExtensions.AddComponentsMetrics(services))
            .SetupWithLifetime(lifetime);

        return ((BenchmarkApplication)Application.Current!, lifetime);
    }
}
