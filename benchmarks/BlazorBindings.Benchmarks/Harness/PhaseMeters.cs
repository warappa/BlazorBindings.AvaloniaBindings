using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// Listens to the meters of Blazor (render_diff), this library (apply_batch) and Avalonia (layout, render) during a
/// sample. Durations arrive when a phase ends; start = arrival - duration. Nesting is resolved per sample, so a Blazor
/// render inside a layout pass (a data template building its item during measure) counts as Blazor, not as layout.
/// </summary>
public sealed class PhaseMeters : IDisposable
{
    public const string BlazorLifecycleMeter = "Microsoft.AspNetCore.Components.Lifecycle";
    public const string BlazorMeter = "Microsoft.AspNetCore.Components";
    public const string LibraryMeter = "BlazorBindings.AvaloniaBindings";
    public const string AvaloniaMeter = "Avalonia.Diagnostic.Meter";

    private static readonly Dictionary<string, (Phase Phase, double ToMs)> Durations = new()
    {
        ["aspnetcore.components.render_diff.duration"] = (Phase.Blazor, 1000),
        ["blazorbindings.apply_batch.duration"] = (Phase.Apply, 1000),
        ["avalonia.ui.measure.time"] = (Phase.Measure, 1),
        ["avalonia.ui.arrange.time"] = (Phase.Arrange, 1),
        ["avalonia.ui.render.time"] = (Phase.Render, 1),
        ["avalonia.comp.update.time"] = (Phase.Render, 1),
        ["avalonia.comp.render.time"] = (Phase.Render, 1),
        ["avalonia.ui.input.time"] = (Phase.Input, 1),
    };

    private static readonly HashSet<string> Counters =
    [
        "aspnetcore.components.render_diff.size",
        "blazorbindings.apply_batch.edits",
        "blazorbindings.data_context.render_requests",
        "blazorbindings.data_context.suppressed_renders",
        "blazorbindings.bind.dropped_echoes",
    ];

    private readonly MeterListener _listener = new();
    private readonly List<(Phase Phase, long Start, long End)> _intervals = [];
    private readonly Dictionary<string, double> _counters = [];
    private readonly Dictionary<string, double> _observed = [];
    private bool _recording;

    public PhaseMeters()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (Durations.ContainsKey(instrument.Name) || Counters.Contains(instrument.Name) || instrument.IsObservable)
            {
                if (instrument.Meter.Name is BlazorLifecycleMeter or LibraryMeter or AvaloniaMeter)
                    listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<double>(OnMeasurement);
        _listener.SetMeasurementEventCallback<int>((i, v, t, s) => OnMeasurement(i, v, t, s));
        _listener.SetMeasurementEventCallback<long>((i, v, t, s) => OnMeasurement(i, v, t, s));
        _listener.Start();
    }

    /// <summary>Instruments seen so far, for the run's environment record (a missing one means a phase is not measured).</summary>
    public static IReadOnlyCollection<string> ExpectedDurations => Durations.Keys;

    public HashSet<string> SeenInstruments { get; } = [];

    public Sample Measure(Action action)
    {
        _intervals.Clear();
        _counters.Clear();

        var gen0 = GC.CollectionCount(0);
        var gen1 = GC.CollectionCount(1);
        var gen2 = GC.CollectionCount(2);
        // The UI thread's allocations (all rendering, layout and binding work runs on it). Precise, and unlike the
        // process-wide total it doesn't count a fresh allocation context handed out after the collection before the sample.
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        _recording = true;
        var start = Stopwatch.GetTimestamp();

        action();

        var end = Stopwatch.GetTimestamp();
        _recording = false;
        var sample = new Sample
        {
            AllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocated,
            Gen0 = GC.CollectionCount(0) - gen0,
            Gen1 = GC.CollectionCount(1) - gen1,
            Gen2 = GC.CollectionCount(2) - gen2,
            TotalMs = Stopwatch.GetElapsedTime(start, end).TotalMilliseconds,
            Intervals = _intervals.Count,
        };

        foreach (var (phase, ms) in ExclusiveTimes(_intervals))
            sample.PhaseMs[phase] = ms;

        sample.PhaseMs[Phase.Other] = Math.Max(0, sample.TotalMs - sample.PhaseMs.Values.Sum());
        foreach (var (name, value) in _counters)
            sample.Counters[name] = value;

        return sample;
    }

    /// <summary>Current values of the observable instruments (visual, handler, timer, live component counts).</summary>
    public IReadOnlyDictionary<string, double> Observe()
    {
        _observed.Clear();
        _listener.RecordObservableInstruments();
        return new Dictionary<string, double>(_observed);
    }

    private void OnMeasurement(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
    {
        SeenInstruments.Add(instrument.Name);
        if (instrument.IsObservable)
        {
            _observed[instrument.Name] = value;
            return;
        }

        if (!_recording)
            return;

        if (Durations.TryGetValue(instrument.Name, out var duration))
        {
            var end = Stopwatch.GetTimestamp();
            var start = end - (long)(value * duration.ToMs / 1000 * Stopwatch.Frequency);
            _intervals.Add((duration.Phase, start, end));
            return;
        }

        var name = instrument.Name;
        foreach (var tag in tags)
        {
            if (tag.Key == "trigger")
                name += "." + tag.Value;
        }

        _counters[name] = _counters.GetValueOrDefault(name) + value;
    }

    /// <summary>Each interval's duration minus the intervals directly nested in it, summed per phase.</summary>
    internal static Dictionary<Phase, double> ExclusiveTimes(IReadOnlyList<(Phase Phase, long Start, long End)> intervals)
    {
        var sorted = intervals.OrderBy(i => i.Start).ThenByDescending(i => i.End).ToArray();
        var nested = new double[sorted.Length];
        var stack = new Stack<int>();
        for (var i = 0; i < sorted.Length; i++)
        {
            while (stack.Count > 0 && sorted[stack.Peek()].End <= sorted[i].Start)
                stack.Pop();

            if (stack.Count > 0 && sorted[i].End <= sorted[stack.Peek()].End)
                nested[stack.Peek()] += sorted[i].End - sorted[i].Start;

            stack.Push(i);
        }

        var result = new Dictionary<Phase, double>();
        for (var i = 0; i < sorted.Length; i++)
        {
            var exclusive = Math.Max(0, sorted[i].End - sorted[i].Start - nested[i]);
            result[sorted[i].Phase] = result.GetValueOrDefault(sorted[i].Phase) + exclusive * 1000.0 / Stopwatch.Frequency;
        }

        return result;
    }

    public void Dispose() => _listener.Dispose();
}
