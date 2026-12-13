using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>A run: environment, flat metrics (compared by the gate) and "on what" tables (shown, never compared).</summary>
public sealed record RunResult
{
    public int Schema { get; init; } = 1;

    public required RunEnvironment Environment { get; init; }

    public List<Metric> Metrics { get; init; } = [];

    public SortedDictionary<string, List<DetailRow>> Details { get; init; } = new(StringComparer.Ordinal);

    public List<string> Warnings { get; init; } = [];

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
    }

    public static RunResult Load(string path) =>
        JsonSerializer.Deserialize<RunResult>(File.ReadAllText(path), JsonOptions)
        ?? throw new InvalidDataException($"{path} is not a benchmark result.");
}
