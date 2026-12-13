namespace BlazorBindings.Benchmarks.Harness;

/// <summary>One timed run of an action: wall time, exclusive phase times, allocations, collections, counters.</summary>
public sealed class Sample
{
    public double TotalMs { get; set; }

    public Dictionary<Phase, double> PhaseMs { get; } = [];

    public long AllocatedBytes { get; set; }

    public int Gen0 { get; set; }

    public int Gen1 { get; set; }

    public int Gen2 { get; set; }

    /// <summary>Counter sums by instrument (and tag), e.g. render requests by trigger.</summary>
    public Dictionary<string, double> Counters { get; } = [];

    public int Intervals { get; set; }
}
