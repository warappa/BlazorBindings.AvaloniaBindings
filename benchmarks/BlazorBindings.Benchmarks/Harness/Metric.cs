namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// One named measurement with all its values (samples), so a later comparison can test significance. Names are
/// "action/variant/what" (e.g. "keystroke-dashboard/razor/alloc"); the comparer knows nothing about actions.
/// </summary>
public sealed record Metric(string Name, string Unit, Gate Gate, double[] Values)
{
    public double Median => Statistics.Median(Values);
}
