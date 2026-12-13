using System.Globalization;
using System.Text.Json;
using BlazorBindings.Benchmarks.Harness;

namespace BlazorBindings.Benchmarks.Dashboard;

/// <summary>
/// Writes one self-contained HTML page (data embedded, no external references) from the committed history and
/// baseline and the local runs in the artifacts folder. Embedded because a page opened from <c>file://</c> may not
/// load other local files, and so that the verdicts come from the gate's own rules (<see cref="Comparer.JudgeAll"/>).
/// </summary>
public static class DashboardWriter
{
    private const string DataPlaceholder = "/*__BENCHMARK_DATA__*/null";

    public static int Write(string baselinePath, string historyPath, string artifacts, string output, int maxRuns)
    {
        var warnings = new List<string>();
        var baseline = File.Exists(baselinePath) ? TryLoad(baselinePath, warnings) : null;

        var runs = new List<DashboardRun>();
        if (Directory.Exists(artifacts))
        {
            foreach (var path in Directory.EnumerateFiles(artifacts, "*.json"))
            {
                var name = Path.GetFileName(path);
                var kind = name.StartsWith("run-", StringComparison.Ordinal) ? "run"
                    : name.StartsWith("ab-", StringComparison.Ordinal) && name.Contains("-base-", StringComparison.Ordinal) ? "ab-base"
                    : name.StartsWith("ab-", StringComparison.Ordinal) && name.Contains("-head-", StringComparison.Ordinal) ? "ab-head"
                    : null;
                if (kind is null || TryLoad(path, warnings) is not { } result)
                    continue;

                runs.Add(ToRun(name, kind, result, baseline));
            }
        }

        runs = [.. runs.OrderBy(r => r.Environment.Date, StringComparer.Ordinal).ThenBy(r => r.Id, StringComparer.Ordinal)];
        var omitted = Math.Max(0, runs.Count - maxRuns);

        var data = new DashboardData
        {
            Generated = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            Baseline = baseline is null ? null : ToRun(Path.GetFileName(baselinePath), "baseline", baseline, baseline: null),
            History = Comparer.ReadHistory(historyPath),
            Runs = runs[omitted..],
            OmittedRuns = omitted,
            Warnings = warnings,
            // Keyed like Metric.Gate in the JSON ("ratio", "bytes", ...).
            GateRules = Comparer.Rules.ToDictionary(rule => rule.Key.ToString().ToLowerInvariant(), rule => rule.Value),
            SlopeLimit = Comparer.SlopeLimit,
            MinimumT = Comparer.MinimumT,
        };

        // The default encoder escapes <, > and &, so the JSON can't end the <script> element it sits in.
        var json = JsonSerializer.Serialize(data, new JsonSerializerOptions(RunResult.JsonOptions) { WriteIndented = false });
        var page = Template().Replace(DataPlaceholder, json, StringComparison.Ordinal);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        File.WriteAllText(output, page);

        foreach (var warning in warnings)
            Console.WriteLine($"warning: {warning}");
        Console.WriteLine($"Dashboard: {Path.GetFullPath(output)} ({data.History.Count} baselines, {data.Runs.Count} runs{(omitted > 0 ? $", {omitted} older left out" : "")})");
        return 0;
    }

    private static DashboardRun ToRun(string id, string kind, RunResult result, RunResult? baseline) => new()
    {
        Id = id,
        Kind = kind,
        Environment = result.Environment,
        Metrics = result.Metrics,
        Details = result.Details,
        Warnings = result.Warnings,
        VsBaseline = baseline is null ? null
            : [.. Comparer.JudgeAll(baseline, result).Select(j => new DashboardJudgement(j.Now.Name, j.Now.Unit, j.Before?.Median, j.Verdict == Verdict.Missing ? null : j.Now.Median, j.Verdict))],
    };

    private static RunResult? TryLoad(string path, List<string> warnings)
    {
        try
        {
            return RunResult.Load(path);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or NotSupportedException)
        {
            warnings.Add($"{Path.GetFileName(path)} left out: {ex.Message}");
            return null;
        }
    }

    private static string Template()
    {
        using var stream = typeof(DashboardWriter).Assembly.GetManifestResourceStream("BlazorBindings.Benchmarks.Dashboard.dashboard.html")
            ?? throw new InvalidOperationException("The dashboard template is not embedded.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
