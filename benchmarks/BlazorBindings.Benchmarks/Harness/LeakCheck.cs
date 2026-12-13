using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using BlazorBindings.Benchmarks.ViewModels;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// Navigation round trips in a fresh process (its own heap): build the large page, push and pop the detail page,
/// many times. Three verdicts: tracked pages, components and controls are collectable afterwards (weak references,
/// Release only, like Avalonia's leak tests); Avalonia's and the library's live counters return to their value; the
/// heap after forced full collections does not grow per trip. Plus the steady heap, for Razor against XAML.
/// </summary>
public static class LeakCheck
{
    private const int WarmupTrips = 5;

    public static IEnumerable<Metric> RunInChildProcess(string variant, RunOptions options, List<string> warnings)
    {
        var output = Path.Combine(options.ArtifactsDirectory, $"leak-{variant}.json");
        var arguments = $"leak --variant {variant} --trips {options.Trips} --out \"{output}\"{(options.Drawing ? "" : " --no-drawing")}";
        Console.Write($"{"leak " + variant,-28}");
        var clock = Stopwatch.StartNew();
        using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, arguments)) ?? throw new InvalidOperationException("Could not start the leak check.");
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"The leak check for {variant} failed (exit code {process.ExitCode}).");

        var result = RunResult.Load(output);
        warnings.AddRange(result.Warnings);
        var slope = result.Metrics.First(m => m.Name.EndsWith("/slope", StringComparison.Ordinal)).Median;
        var alive = result.Metrics.Where(m => m.Name.Contains("/alive.", StringComparison.Ordinal)).Sum(m => m.Median);
        Console.WriteLine($"{clock.Elapsed.TotalSeconds,6:F1} s  alive {alive}, heap slope {slope / 1024:F2} KB/trip");
        return result.Metrics;
    }

    public static int Run(string variantName, int trips, bool drawing, string output)
    {
        LeakTracker.Enabled = true;
        var (app, lifetime) = AvaloniaSetup.Start(drawing, razorRoot: variantName == "razor");
        IVariant variant = variantName == "razor" ? new RazorVariant(app, lifetime) : new XamlVariant();
        using var meters = new PhaseMeters();
        var result = new RunResult { Environment = RunEnvironment.Capture(drawing, trips) };
        var prefix = $"leak/{variantName}";

        for (var i = 0; i < WarmupTrips; i++)
            Trip(variant);

        var before = meters.Observe();
        var trip = new List<double>();
        var heap = new List<double>();
        for (var i = 1; i <= trips; i++)
        {
            Trip(variant);
            if (i % 10 == 0)
            {
                trip.Add(i);
                heap.Add(Ui.FullCollect());
            }
        }

        var after = meters.Observe();
        var steadyHeap = Ui.FullCollect();

        // Leave the large page, so no tracked object is legitimately on screen. Then let the shell render twice more on
        // untracked pages: a Blazor component keeps its previous render tree for the next diff, so the shell still
        // references the page component it removed last until it renders again (bounded at one, not a leak).
        variant.ShowPage(ShellPage.Form);
        Ui.Settle();
        if (variant.Supports(ShellPage.List))
        {
            variant.ShowPage(ShellPage.List);
            Ui.Settle();
            variant.ShowPage(ShellPage.Form);
            Ui.Settle();
        }

        Ui.FullCollect();

        // Only the library's variant is judged: the XAML twin is the reference, its numbers change with Avalonia.
        var judged = variantName == "razor";
        var gate = RunEnvironment.IsRelease && judged ? Gate.Zero : Gate.None;
        if (!RunEnvironment.IsRelease)
            result.Warnings.Add("Leak check in a Debug build: live objects are not judged (Debug keeps locals alive).");

        foreach (var (kind, (tracked, alive)) in LeakTracker.Count())
        {
            result.Metrics.Add(new($"{prefix}/alive.{kind}", "{object}", gate, [alive]));
            if (tracked == 0)
                result.Warnings.Add($"{prefix}: nothing of kind {kind} was tracked.");
        }

        // Avalonia's event handler count only goes down when a handler is removed, not when its control is collected:
        // it grows with every page built (XAML too), so it is shown, not judged.
        foreach (var (name, value) in after)
        {
            if (before.TryGetValue(name, out var start))
                result.Metrics.Add(new($"{prefix}/drift.{name}", "{count}", name == "avalonia.ui.event.handler.count" || !judged ? Gate.None : Gate.Zero, [value - start]));
        }

        // Skip the first point: what the first trips allocate once (caches, JIT) is not growth.
        result.Metrics.Add(new($"{prefix}/slope", "B/trip", judged ? Gate.Slope : Gate.None, [Statistics.Slope(trip[1..], heap[1..])]));
        result.Metrics.Add(new($"{prefix}/steady_heap", "B", judged ? Gate.Heap : Gate.None, [steadyHeap]));
        result.Metrics.Add(new($"{prefix}/heap", "B", Gate.None, heap.ToArray()));
        result.Save(output);
        return 0;
    }

    private static void Trip(IVariant variant)
    {
        variant.ShowPage(ShellPage.Detail);
        Ui.Settle();
        variant.ShowPage(ShellPage.Dashboard);
        Ui.Settle();
        TrackShown(variant, "dashboard", "dashboard.control");
        variant.PushDetail();
        Ui.Settle();
        TrackShown(variant, "detail-page", "detail_page.control");
        variant.PopDetail();
        Ui.Settle();
    }

    // Not inlined: no local of the long-running loop may hold a control.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TrackShown(IVariant variant, string tag, string kind) =>
        LeakTracker.Track($"{variant.Name}.{kind}", Ui.Get<Control>(variant.Window, tag));
}
