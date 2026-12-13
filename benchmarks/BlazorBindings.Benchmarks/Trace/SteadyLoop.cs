using System.Diagnostics;
using System.Runtime.CompilerServices;
using BlazorBindings.Benchmarks.Harness;

namespace BlazorBindings.Benchmarks.Trace;

/// <summary>
/// The traced process: one action of one variant in a loop for a fixed time, then exit (Avalonia's profiling mode:
/// the process ends on its own, so the EventPipe rundown that names the methods is written in full).
/// The timed part runs in <see cref="TimedAction"/>, so the analyzer keeps only samples taken inside it.
/// </summary>
public static class SteadyLoop
{
    public const string TimedFrame = nameof(SteadyLoop) + "." + nameof(TimedAction);

    public static int Run(string actionName, string variantName, double seconds, bool drawing)
    {
        var action = Actions.All.FirstOrDefault(a => a.Name == actionName)
            ?? throw new ArgumentException($"Unknown action '{actionName}'. Actions: {string.Join(", ", Actions.All.Select(a => a.Name))}");
        var (app, lifetime) = AvaloniaSetup.Start(drawing, razorRoot: variantName == "razor");
        IVariant variant = variantName == "razor" ? new RazorVariant(app, lifetime) : new XamlVariant();
        if (!action.Supports(variant))
            throw new ArgumentException($"{actionName} has no {variantName} variant.");

        action.Setup?.Invoke(variant);
        Ui.Settle();
        for (var i = 0; i < 10; i++)
            Once(action, variant);

        var clock = Stopwatch.StartNew();
        var count = 0;
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            Once(action, variant);
            count++;
        }

        Console.WriteLine($"{count} runs of {actionName}/{variantName} in {clock.Elapsed.TotalSeconds:F1} s");
        return 0;
    }

    private static void Once(BenchmarkAction action, IVariant variant)
    {
        action.Prepare?.Invoke(variant);
        Ui.Settle();
        TimedAction(action, variant);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TimedAction(BenchmarkAction action, IVariant variant)
    {
        action.Run(variant);
        Ui.Settle();
    }
}
