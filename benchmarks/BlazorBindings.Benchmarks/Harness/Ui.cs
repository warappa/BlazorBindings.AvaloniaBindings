using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>Drives the headless UI thread synchronously: the harness runs on it, outside the dispatcher loop.</summary>
public static class Ui
{
    /// <summary>
    /// Runs everything an action caused: queued jobs (Razor renders in a dispatcher job, TextBox raises TextChanged
    /// from a posted job), then render timer ticks, which lay out, record and draw the frame (Skia, unless drawing is
    /// off), and the jobs those queue. The runner checks once per action that one more round finds nothing left.
    /// </summary>
    public static void Settle()
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Runs the UI until <paramref name="task"/> completes (navigation, adding the root component).</summary>
    public static void Pump(Task task)
    {
        var timeout = Stopwatch.StartNew();
        while (!task.IsCompleted)
        {
            if (timeout.Elapsed > TimeSpan.FromSeconds(30))
                throw new TimeoutException("A UI task did not complete within 30 s.");

            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        task.GetAwaiter().GetResult();
    }

    public static T Pump<T>(Task<T> task)
    {
        Pump((Task)task);
        return task.Result;
    }

    public static void ShowWindow(Window window)
    {
        window.Width = 1280;
        window.Height = 900;
        window.Show();
        Settle();
    }

    /// <summary>The first control with this tag (the pages tag their roots and a few inputs).</summary>
    public static T? Find<T>(Visual root, string tag) where T : Control =>
        root.GetVisualDescendants().OfType<T>().FirstOrDefault(c => Equals(c.Tag, tag))
        ?? (root as ILogical)?.GetLogicalDescendants().OfType<T>().FirstOrDefault(c => Equals(c.Tag, tag));

    public static T Get<T>(Visual root, string tag) where T : Control =>
        Find<T>(root, tag) ?? throw new InvalidOperationException($"No {typeof(T).Name} tagged '{tag}' is shown.");

    public static int CountVisuals(Visual root) => 1 + root.GetVisualDescendants().Count();

    /// <summary>
    /// A full collection before each timed sample (untimed, like BenchmarkDotNet's default): a sample pays for a
    /// collection only if its own allocations trigger one. Otherwise the collections that earlier samples' garbage
    /// makes due land on whichever sample crosses the threshold; with alternating variants that locks in phase and
    /// charges one variant for both.
    /// </summary>
    public static void CollectBeforeSample()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    /// <summary>Forced, blocking, compacting full collections until finalizers are done: only this proves a leak or its absence.</summary>
    public static long FullCollect()
    {
        for (var i = 0; i < 3; i++)
        {
            GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            Dispatcher.UIThread.RunJobs();
        }

        return GC.GetTotalMemory(forceFullCollection: true);
    }
}
