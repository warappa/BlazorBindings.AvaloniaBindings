using BlazorBindings.Benchmarks.Harness;

namespace BlazorBindings.Benchmarks.Dashboard;

/// <summary>
/// A gated metric of a run judged against the baseline, as <c>compare</c> judges it. <see cref="Now"/> is <c>null</c>
/// for a metric the run doesn't have (<see cref="Verdict.Missing"/>, e.g. an action left out with --actions).
/// </summary>
public sealed record DashboardJudgement(string Name, string Unit, double? Before, double? Now, Verdict Verdict);
