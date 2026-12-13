namespace BlazorBindings.Benchmarks.Harness;

/// <summary>One accepted baseline in benchmarks/history.jsonl: the trend over commits.</summary>
public sealed record HistoryEntry
{
    public required RunEnvironment Environment { get; init; }

    public Dictionary<string, double> Medians { get; init; } = [];

    public Dictionary<string, string> Units { get; init; } = [];
}
