namespace BlazorBindings.Benchmarks.Harness;

public sealed record RunOptions
{
    public int Samples { get; init; } = 30;
    public int Warmup { get; init; } = 10;
    public int CountingSamples { get; init; } = 3;
    public int Trips { get; init; } = 60;
    public bool Drawing { get; init; } = true;
    public bool Leak { get; init; } = true;
    public bool Warm { get; init; } = true;
    public bool AllowDebug { get; init; }
    public IReadOnlySet<string>? Actions { get; init; }
    public string? Output { get; init; }
    public string ArtifactsDirectory { get; init; } = "artifacts/benchmarks";
}
