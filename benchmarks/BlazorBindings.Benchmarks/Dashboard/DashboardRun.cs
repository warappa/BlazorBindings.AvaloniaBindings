using BlazorBindings.Benchmarks.Harness;

namespace BlazorBindings.Benchmarks.Dashboard;

/// <summary>A run result as the page sees it: the run itself plus its judgement against the baseline.</summary>
public sealed record DashboardRun
{
    /// <summary>The file name, unique among the runs.</summary>
    public required string Id { get; init; }

    /// <summary><c>run</c>, <c>baseline</c>, <c>ab-base</c> or <c>ab-head</c>.</summary>
    public required string Kind { get; init; }

    public required RunEnvironment Environment { get; init; }

    public required List<Metric> Metrics { get; init; }

    public required SortedDictionary<string, List<DetailRow>> Details { get; init; }

    public required List<string> Warnings { get; init; }

    /// <summary>Gated metrics judged against the committed baseline; <c>null</c> without a baseline.</summary>
    public List<DashboardJudgement>? VsBaseline { get; init; }
}
