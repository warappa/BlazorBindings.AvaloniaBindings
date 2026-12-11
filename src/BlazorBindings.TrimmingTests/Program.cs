using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using BlazorBindings.AvaloniaBindings;

namespace BlazorBindings.TrimmingTests;

public static class Program
{
    public static int Main()
    {
        // The lifetime a desktop app uses, driven by hand: the dispatcher loop below runs the checks, then exits.
        var lifetime = new ClassicDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        AppBuilder.Configure<SmokeApplication>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .UseAvaloniaBlazorBindings(_ => { })
            .SetupWithLifetime(lifetime);

        var exitCode = 1;
        using var done = new CancellationTokenSource(TimeSpan.FromMinutes(1));

        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                exitCode = await SmokeTests.RunAsync((SmokeApplication)Application.Current!, lifetime);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"FAIL (unhandled): {ex}");
            }
            finally
            {
                done.Cancel();
            }
        });

        Dispatcher.UIThread.MainLoop(done.Token);
        return exitCode;
    }
}
