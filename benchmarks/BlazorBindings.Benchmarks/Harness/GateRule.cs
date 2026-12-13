namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// Thresholds of a gate: a change counts only beyond both, the relative one (0.03 = 3 %) and the absolute one (in the
/// metric's unit). The dashboard gets them too, so its size grades use the gate's own numbers.
/// </summary>
public sealed record GateRule(double Relative, double Absolute);
