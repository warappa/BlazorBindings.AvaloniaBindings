using BlazorBindings.Benchmarks.Harness;

namespace BlazorBindings.Benchmarks.Dashboard;

/// <summary>Everything the dashboard page shows, embedded into it as JSON.</summary>
public sealed record DashboardData
{
    public required string Generated { get; init; }

    public DashboardRun? Baseline { get; init; }

    public required List<HistoryEntry> History { get; init; }

    /// <summary>Local runs, oldest first.</summary>
    public required List<DashboardRun> Runs { get; init; }

    /// <summary>Older local runs left out (see the <c>--runs</c> option).</summary>
    public int OmittedRuns { get; init; }

    public required List<string> Warnings { get; init; }

    /// <summary>The gate's thresholds by gate name (ratio, count, bytes, heap), for the size grades.</summary>
    public required Dictionary<string, GateRule> GateRules { get; init; }

    /// <summary>See <see cref="Comparer.SlopeLimit"/>.</summary>
    public double SlopeLimit { get; init; }

    /// <summary>See <see cref="Comparer.MinimumT"/>.</summary>
    public double MinimumT { get; init; }
}
