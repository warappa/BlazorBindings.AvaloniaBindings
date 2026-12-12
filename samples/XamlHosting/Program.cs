using Avalonia;
using BlazorBindings.AvaloniaBindings;

namespace XamlHosting;

public static class Program
{
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace()
            // Needed for BlazorHost: sets up the Blazor renderer.
            .UseAvaloniaBlazorBindings(_ => { });
}
