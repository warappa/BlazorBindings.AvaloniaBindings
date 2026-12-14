using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using BlazorBindings.Benchmarks.ViewModels;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// The "run" command: both variants side by side, every action timed with alternating variants, then counted with
/// the probe; the leak check runs in a fresh process per variant (its own heap).
/// </summary>
public static class Runner
{
    private static readonly Phase[] ReportedPhases = [Phase.Blazor, Phase.Apply, Phase.Measure, Phase.Arrange, Phase.Render, Phase.Input, Phase.Other];

    public static int Run(RunOptions options)
    {
        var environment = RunEnvironment.Capture(options.Drawing, options.Samples);
        if (!RunEnvironment.IsRelease && !options.AllowDebug)
        {
            Console.Error.WriteLine("Refusing to time a Debug build (use -c Release, or --allow-debug for a trial run).");
            return 2;
        }

        var result = new RunResult { Environment = environment };
        var (app, lifetime) = AvaloniaSetup.Start(options.Drawing);
        IVariant[] variants = [new RazorVariant(app, lifetime), new XamlVariant()];
        using var meters = new PhaseMeters();

        if (!TwinCheck(variants, options, result))
            return 2;

        var actions = Actions.All.Where(a => options.Actions is null || options.Actions.Contains(a.Name)).ToList();
        foreach (var action in actions)
            RunAction(action, variants, options, meters, result);

        // After every plain action, so their numbers keep the JIT warm-up of a fresh process.
        if (options.Warm)
        {
            foreach (var action in actions.Where(a => a.Warm))
                WarmAction(action, variants, options, meters, result);
        }

        foreach (var expected in PhaseMeters.ExpectedDurations.Where(e => !meters.SeenInstruments.Contains(e)))
            result.Warnings.Add($"No data from {expected}: its phase counts as Other (a library without metrics, or no such work).");

        if (options.Leak)
        {
            foreach (var variant in variants)
                result.Metrics.AddRange(LeakCheck.RunInChildProcess(variant.Name, options, result.Warnings));

            AddRatio(result, "leak/razor/steady_heap", "leak/xaml/steady_heap", "leak/ratio.steady_heap", Gate.None);
        }

        var output = options.Output ?? Path.Combine(options.ArtifactsDirectory, $"run-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");
        result.Save(output);
        Report.Print(result);
        Console.WriteLine($"\nResult: {output}");
        return 0;
    }

    private static void RunAction(BenchmarkAction action, IVariant[] variants, RunOptions options, PhaseMeters meters, RunResult result)
    {
        var supported = variants.Where(action.Supports).ToArray();
        Console.Write($"{action.Name,-28}");
        var clock = Stopwatch.StartNew();

        foreach (var variant in supported)
        {
            action.Setup?.Invoke(variant);
            Ui.Settle();
        }

        for (var i = 0; i < options.Warmup; i++)
        {
            foreach (var variant in supported)
                RunOnce(action, variant);
        }

        foreach (var variant in supported)
            VerifyFinished(action, variant, meters, result);

        var samples = TimeAlternating(action, action.Name, supported, options, meters, result);

        // The probe subscribes to every Avalonia property: only while counting, never during timed samples.
        using (var probe = new CountingProbe())
        {
            foreach (var variant in supported)
                Count(action, variant, options, meters, probe, result);
        }

        Console.WriteLine($"{clock.Elapsed.TotalSeconds,6:F1} s  {Summary(action, samples)}");
    }

    /// <summary>Timed samples with alternating variants, their metrics and (for twins) the ratios, under <paramref name="name"/>.</summary>
    private static Dictionary<string, List<Sample>> TimeAlternating(BenchmarkAction action, string name, IVariant[] supported,
        RunOptions options, PhaseMeters meters, RunResult result)
    {
        var samples = supported.ToDictionary(v => v.Name, _ => new List<Sample>());
        for (var i = 0; i < options.Samples; i++)
        {
            // Alternate which variant goes first, so neither always runs right after the other's work.
            foreach (var variant in i % 2 == 0 ? supported : supported.Reverse())
            {
                action.Prepare?.Invoke(variant);
                Ui.Settle();
                Ui.CollectBeforeSample();
                samples[variant.Name].Add(meters.Measure(() =>
                {
                    action.Run(variant);
                    Ui.Settle();
                }));
            }
        }

        foreach (var (variant, list) in samples)
            AddTimedMetrics(result, $"{name}/{variant}", list);

        if (supported.Length == 2)
        {
            var razor = samples["razor"];
            var xaml = samples["xaml"];
            result.Metrics.Add(new($"{name}/ratio.time", "x", Gate.Ratio,
                razor.Zip(xaml, (r, x) => r.TotalMs / x.TotalMs).ToArray()));
            result.Metrics.Add(new($"{name}/ratio.alloc", "x", Gate.None,
                razor.Zip(xaml, (r, x) => x.AllocatedBytes == 0 ? double.NaN : (double)r.AllocatedBytes / x.AllocatedBytes).ToArray()));
        }

        return samples;
    }

    private const int WarmMinimum = 300, WarmBatch = 100, WarmQuietMethods = 30, WarmMaximum = 1000;

    /// <summary>
    /// <c>&lt;action&gt;.warm</c>: the action repeated (both variants in turn) until the JIT is done with it, then timed
    /// like a plain action. Done = a batch of <see cref="WarmBatch"/> repetitions compiled at most
    /// <see cref="WarmQuietMethods"/> methods, after at least <see cref="WarmMinimum"/> (quiet alone is not enough: while
    /// the runtime counts calls before the next tier, nothing compiles). Not zero: the large page's keystroke keeps
    /// rebuilding a reflection invoke stub (~18 per 100, from Blazor's <c>EventCallbackWorkItem.InvokeAsync(object)</c>,
    /// which calls the typed <c>@bind</c> setter through reflection), which is no warm-up and never stops. A large real page needed ~1,000 keystrokes
    /// (README, "Traps"). The warm-up length is recorded: a change that slows tiering shows there even when the warm
    /// time does not.
    /// </summary>
    private static void WarmAction(BenchmarkAction action, IVariant[] variants, RunOptions options, PhaseMeters meters, RunResult result)
    {
        var name = $"{action.Name}.warm";
        var supported = variants.Where(action.Supports).ToArray();
        Console.Write($"{name,-28}");
        var clock = Stopwatch.StartNew();

        foreach (var variant in supported)
        {
            action.Setup?.Invoke(variant);
            Ui.Settle();
        }

        var repetitions = 0;
        long lastBatch;
        do
        {
            var before = System.Runtime.JitInfo.GetCompiledMethodCount();
            for (var i = 0; i < WarmBatch; i++)
            {
                foreach (var variant in supported)
                    RunOnce(action, variant);
            }

            repetitions += WarmBatch;
            lastBatch = System.Runtime.JitInfo.GetCompiledMethodCount() - before;
        }
        while ((repetitions < WarmMinimum || lastBatch > WarmQuietMethods) && repetitions < WarmMaximum);

        if (lastBatch > WarmQuietMethods)
            result.Warnings.Add($"{name}: the JIT was still busy after {repetitions} repetitions ({lastBatch} methods in the last {WarmBatch}).");

        var samples = TimeAlternating(action, name, supported, options, meters, result);
        result.Metrics.Add(new($"{name}/warmup.repetitions", "{count}", Gate.None, [repetitions]));
        Console.WriteLine($"{clock.Elapsed.TotalSeconds,6:F1} s  {Summary(action, samples)}  (warm after {repetitions})");
    }

    private static void RunOnce(BenchmarkAction action, IVariant variant)
    {
        action.Prepare?.Invoke(variant);
        Ui.Settle();
        action.Run(variant);
        Ui.Settle();
    }

    /// <summary>"Did the action finish?" (research checklist): another settle round must find no Blazor batch or layout pass.</summary>
    private static void VerifyFinished(BenchmarkAction action, IVariant variant, PhaseMeters meters, RunResult result)
    {
        action.Prepare?.Invoke(variant);
        Ui.Settle();
        action.Run(variant);
        Ui.Settle();
        var extra = meters.Measure(Ui.Settle);
        var leftover = extra.PhaseMs.Where(p => p.Key is not Phase.Other && p.Value > 0.05).Select(p => $"{p.Key} {p.Value:F2} ms").ToList();
        if (leftover.Count > 0)
            result.Warnings.Add($"{action.Name}/{variant.Name}: work left after settling ({string.Join(", ", leftover)}): samples miss part of the action.");

        var error = action.Check?.Invoke(variant);
        if (error is not null)
            throw new InvalidOperationException($"{action.Name}/{variant.Name}: {error}.");
    }

    private static void AddTimedMetrics(RunResult result, string prefix, List<Sample> samples)
    {
        result.Metrics.Add(new($"{prefix}/time.total", "ms", Gate.None, samples.Select(s => s.TotalMs).ToArray()));
        foreach (var phase in ReportedPhases)
        {
            var values = samples.Select(s => s.PhaseMs.GetValueOrDefault(phase)).ToArray();
            if (values.Any(v => v > 0))
                result.Metrics.Add(new($"{prefix}/time.{phase.ToString().ToLowerInvariant()}", "ms", Gate.None, values));
        }

        result.Metrics.Add(new($"{prefix}/alloc", "B", Gate.Bytes, samples.Select(s => (double)s.AllocatedBytes).ToArray()));
        result.Metrics.Add(new($"{prefix}/gc.gen0", "{gc}", Gate.None, samples.Select(s => (double)s.Gen0).ToArray()));
    }

    /// <summary>Counting runs: the probe's counters (gated for Razor; XAML's only change with Avalonia) and the "on what" tables.</summary>
    private static void Count(BenchmarkAction action, IVariant variant, RunOptions options, PhaseMeters meters, CountingProbe probe, RunResult result)
    {
        var prefix = $"{action.Name}/{variant.Name}";
        var gate = variant.Name == "razor" ? Gate.Count : Gate.None;
        var counts = new Dictionary<string, List<double>>();
        CountingProbe? last = null;

        for (var i = 0; i < options.CountingSamples; i++)
        {
            action.Prepare?.Invoke(variant);
            Ui.Settle();
            probe.Begin();
            var sample = meters.Measure(() =>
            {
                action.Run(variant);
                Ui.Settle();
            });
            probe.End();
            last = probe;

            Add(counts, "count.property_changes", probe.PropertyChanges);
            Add(counts, "count.theme_variant_changes", probe.ThemeVariantChanges);
            Add(counts, "count.components_rendered", sample.Counters.GetValueOrDefault("aspnetcore.components.render_diff.size"));
            Add(counts, "count.edits", sample.Counters.GetValueOrDefault("blazorbindings.apply_batch.edits"));
            // Not judged: fewer can be worse (echo filtering broken: then render requests and property changes rise).
            Add(counts, "count.dropped_echoes", sample.Counters.GetValueOrDefault("blazorbindings.bind.dropped_echoes"));
            foreach (var trigger in new[] { "property_changed", "event", "async_event" })
                Add(counts, $"count.render_requests.{trigger}", sample.Counters.GetValueOrDefault($"blazorbindings.data_context.render_requests.{trigger}"));
            foreach (var activity in new[] { "AttachingStyle", "EvaluatingStyle", "FindingResource" })
                Add(counts, $"count.{activity}", probe.Activities.GetValueOrDefault(activity).Count);
            Add(counts, "count.visuals", Ui.CountVisuals(variant.Window));
        }

        foreach (var (name, values) in counts)
        {
            if (values.Any(v => v != 0))
                result.Metrics.Add(new($"{prefix}/{name}", "{count}", name is "count.visuals" or "count.dropped_echoes" ? Gate.None : gate, values.ToArray()));
        }

        if (last is not null)
        {
            result.Details[$"{prefix}/components"] = Top(last.ComponentParameterUpdates, byTime: true);
            result.Details[$"{prefix}/properties"] = Top(last.Properties, byTime: false);
            result.Details[$"{prefix}/activities"] = Top(last.Activities, byTime: true);
        }

        static void Add(Dictionary<string, List<double>> counts, string name, double value)
        {
            if (!counts.TryGetValue(name, out var list))
                counts[name] = list = [];
            list.Add(value);
        }
    }

    private static List<DetailRow> Top(Dictionary<string, (double Count, double Ms)> table, bool byTime) =>
        table.OrderByDescending(e => byTime ? e.Value.Ms : e.Value.Count)
            .Take(15)
            .Select(e => new DetailRow(e.Key, e.Value.Count, Math.Round(e.Value.Ms, 3)))
            .ToList();

    private static string Summary(BenchmarkAction action, Dictionary<string, List<Sample>> samples) =>
        string.Join("  ", samples.Select(s => $"{s.Key} {Statistics.Median(s.Value.Select(x => x.TotalMs).ToArray()),8:F2} ms {Statistics.Median(s.Value.Select(x => (double)x.AllocatedBytes).ToArray()) / 1024,9:F1} KB"));

    /// <summary>
    /// The twin must stay a twin: on the large page, Razor and XAML must have the same visuals by type, apart from the
    /// ContentControl root and ContentPresenter the library adds per data-template item (else the comparison is broken
    /// and the run fails; within 5 %). Their pictures are compared and saved for a look.
    /// </summary>
    private static bool TwinCheck(IVariant[] variants, RunOptions options, RunResult result)
    {
        var byType = new Dictionary<string, Dictionary<string, int>>();
        var frames = new Dictionary<string, WriteableBitmap?>();
        foreach (var variant in variants)
        {
            variant.ShowPage(ShellPage.Dashboard);
            Ui.Settle();
            var root = Ui.Get<ScrollViewer>(variant.Window, "dashboard");
            byType[variant.Name] = root.GetVisualDescendants().Prepend(root).GroupBy(v => v.GetType().Name).ToDictionary(g => g.Key, g => g.Count());
            frames[variant.Name] = options.Drawing ? Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(variant.Window) : null;
            result.Metrics.Add(new($"twin/{variant.Name}/visuals", "{visual}", Gate.None, [byType[variant.Name].Values.Sum()]));
        }

        var razor = byType["razor"];
        var xaml = byType["xaml"];
        var differences = razor.Keys.Union(xaml.Keys)
            .Select(type => (Type: type, Difference: razor.GetValueOrDefault(type) - xaml.GetValueOrDefault(type)))
            .Where(d => d.Difference != 0)
            .OrderByDescending(d => Math.Abs(d.Difference))
            .ToList();
        var wrappers = new[] { "ContentControl", "ContentPresenter" };
        var core = (Razor: razor.Where(e => !wrappers.Contains(e.Key)).Sum(e => e.Value), Xaml: xaml.Where(e => !wrappers.Contains(e.Key)).Sum(e => e.Value));
        Console.WriteLine($"Twin check: dashboard visuals razor {razor.Values.Sum()}, xaml {xaml.Values.Sum()}; by type: {(differences.Count == 0 ? "same" : string.Join(", ", differences.Select(d => $"{d.Difference:+0;-0} {d.Type}")))}");
        result.Details["twin/visual_differences"] = differences.Select(d => new DetailRow(d.Type, d.Difference, 0)).ToList();

        if (frames["razor"] is { } razorFrame && frames["xaml"] is { } xamlFrame)
        {
            Directory.CreateDirectory(options.ArtifactsDirectory);
            razorFrame.Save(Path.Combine(options.ArtifactsDirectory, "twin-razor.png"), new PngBitmapEncoderOptions());
            xamlFrame.Save(Path.Combine(options.ArtifactsDirectory, "twin-xaml.png"), new PngBitmapEncoderOptions());
            var difference = PixelDifference(razorFrame, xamlFrame);
            result.Metrics.Add(new("twin/pixel_difference", "fraction", Gate.None, [difference]));
            Console.WriteLine($"Twin check: {difference:P2} of the pixels differ (pictures in {options.ArtifactsDirectory}/twin-*.png)");
        }

        var ratio = (double)core.Razor / core.Xaml;
        if (ratio is < 0.95 or > 1.05)
        {
            Console.Error.WriteLine($"Apart from template wrappers, the Razor and XAML dashboards differ by {ratio - 1:P0} in visuals: fix the twin before measuring.");
            return false;
        }

        return true;
    }

    private static double PixelDifference(WriteableBitmap a, WriteableBitmap b)
    {
        using var lockA = a.Lock();
        using var lockB = b.Lock();
        if (lockA.Size != lockB.Size || lockA.Format != lockB.Format)
            return 1;

        var rowBytes = lockA.Size.Width * 4;
        var bufferA = new byte[rowBytes];
        var bufferB = new byte[rowBytes];
        long different = 0;
        for (var y = 0; y < lockA.Size.Height; y++)
        {
            System.Runtime.InteropServices.Marshal.Copy(lockA.Address + y * lockA.RowBytes, bufferA, 0, rowBytes);
            System.Runtime.InteropServices.Marshal.Copy(lockB.Address + y * lockB.RowBytes, bufferB, 0, rowBytes);
            for (var x = 0; x < rowBytes; x += 4)
            {
                if (Math.Abs(bufferA[x] - bufferB[x]) > 16 || Math.Abs(bufferA[x + 1] - bufferB[x + 1]) > 16 || Math.Abs(bufferA[x + 2] - bufferB[x + 2]) > 16)
                    different++;
            }
        }

        return (double)different / ((long)lockA.Size.Width * lockA.Size.Height);
    }

    internal static void AddRatio(RunResult result, string numerator, string denominator, string name, Gate gate)
    {
        var a = result.Metrics.FirstOrDefault(m => m.Name == numerator);
        var b = result.Metrics.FirstOrDefault(m => m.Name == denominator);
        if (a is not null && b is not null && b.Median != 0)
            result.Metrics.Add(new(name, "x", gate, [a.Median / b.Median]));
    }
}
