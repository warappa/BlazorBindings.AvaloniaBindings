using System.Text.Json;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// The gate. A metric is worse only if all of the rule's conditions hold (like the .NET performance bot: a relative
/// threshold, a minimum absolute change and, for times, statistical significance); everything else is "same" or
/// "noise". Absolute times are never gated against a stored baseline: they drift between sessions. Time is gated as
/// the Razor/XAML ratio measured in the same run, and only on the machine the baseline was recorded on.
/// </summary>
public static class Comparer
{
    /// <summary>The thresholds of the gates that compare with the baseline (see <see cref="Gate"/>).</summary>
    internal static readonly IReadOnlyDictionary<Gate, GateRule> Rules = new Dictionary<Gate, GateRule>
    {
        [Gate.Ratio] = new(0.05, 0.02),
        [Gate.Count] = new(0.01, 1),
        [Gate.Bytes] = new(0.03, 4096),
        [Gate.Heap] = new(0.05, 512 * 1024),
    };

    /// <summary>Heap growth per round trip above which <see cref="Gate.Slope"/> is worse (bytes).</summary>
    internal const double SlopeLimit = 8 * 1024;

    /// <summary>Welch's t a time ratio change needs to count as significant.</summary>
    internal const double MinimumT = 2;

    public static int Compare(string baselinePath, string currentPath, string? updateBaseline, string? history)
    {
        var current = RunResult.Load(currentPath);
        RunResult? baseline = File.Exists(baselinePath) ? RunResult.Load(baselinePath) : null;
        var failures = 0;

        if (baseline is null)
        {
            Console.WriteLine($"No baseline at {baselinePath}: nothing to compare.");
        }
        else
        {
            var sameMachine = baseline.Environment.Fingerprint == current.Environment.Fingerprint;
            Console.WriteLine($"Baseline {Short(baseline.Environment.Commit)} ({baseline.Environment.Date}) -> current {Short(current.Environment.Commit)}{(current.Environment.Dirty ? " (dirty)" : "")}");
            if (!sameMachine)
                Console.WriteLine("warning: the baseline was recorded on another machine or setup (fingerprint differs): time ratios are not gated.");

            Console.WriteLine();
            Console.WriteLine($"{"metric",-64}{"baseline",14}{"current",14}{"change",9}  verdict");
            var failingActions = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var (now, before, verdict) in JudgeAll(baseline, current))
            {
                if (verdict == Verdict.Worse)
                {
                    failures++;
                    failingActions.Add(now.Name.Split('/')[0]);
                }

                if (verdict is Verdict.Same or Verdict.Noise)
                    continue;

                Print(now, before, verdict);
            }

            var unchanged = current.Metrics.Count(m => m.Gate != Gate.None) - failures;
            Console.WriteLine($"\n{failures} worse, {unchanged} same, better or not judged (only changes are listed).");
            foreach (var action in failingActions.Where(a => a != "leak"))
                Console.WriteLine($"  next step: benchmarks/gate.sh --trace alloc {action}   (or cpu)");
            if (failingActions.Contains("leak"))
                Console.WriteLine("  next step: see artifacts/benchmarks/leak-*.json; a dotnet-gcdump of the leak run shows what holds the objects.");
        }

        if (updateBaseline is not null)
        {
            current.Save(updateBaseline);
            if (history is not null)
                AppendHistory(current, history);
            Console.WriteLine($"Baseline updated: {updateBaseline}{(history is null ? "" : $", appended to {history}")}");
            return 0;
        }

        return failures == 0 ? 0 : 1;
    }

    /// <summary>
    /// Every gated metric of <paramref name="current"/> judged against <paramref name="baseline"/>, then the gated
    /// metrics of the baseline that the current run lacks (a count that is gone dropped to 0: better).
    /// </summary>
    internal static IEnumerable<(Metric Now, Metric? Before, Verdict Verdict)> JudgeAll(RunResult baseline, RunResult current)
    {
        var sameMachine = baseline.Environment.Fingerprint == current.Environment.Fingerprint;
        var baselineMetrics = baseline.Metrics.ToDictionary(m => m.Name);
        var currentNames = current.Metrics.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var metric in current.Metrics.Where(m => m.Gate != Gate.None))
        {
            baselineMetrics.TryGetValue(metric.Name, out var before);
            yield return (metric, before, Judge(before, metric, sameMachine));
        }

        foreach (var missing in baseline.Metrics.Where(m => m.Gate != Gate.None && !currentNames.Contains(m.Name)))
        {
            // Counts are recorded only when not zero: a count of an action that ran and has other results is 0 now.
            var countAt = missing.Name.IndexOf("/count.", StringComparison.Ordinal);
            var ran = countAt > 0 && current.Metrics.Any(c => c.Name.StartsWith(missing.Name[..countAt] + "/", StringComparison.Ordinal));
            yield return missing.Gate == Gate.Count && ran
                ? (missing with { Values = [0] }, missing, Verdict.Better)
                : (missing, missing, Verdict.Missing);
        }
    }

    internal static Verdict Judge(Metric? before, Metric now, bool sameMachine)
    {
        if (now.Gate == Gate.Zero)
            return now.Median == 0 ? Verdict.Same : Verdict.Worse;

        if (now.Gate == Gate.Slope)
            return now.Median > SlopeLimit ? Verdict.Worse : Verdict.Same;

        if (before is null)
            return Verdict.New;

        var a = before.Median;
        var b = now.Median;
        var relative = a == 0 ? (b == 0 ? 0 : double.PositiveInfinity) : (b - a) / Math.Abs(a);
        var absolute = b - a;
        switch (now.Gate)
        {
            case Gate.Ratio:
                if (!sameMachine)
                    return Verdict.Skipped;
                var t = Statistics.WelchT(before.Values, now.Values);
                if (Within(Rules[Gate.Ratio]))
                    return Verdict.Same;
                if (Math.Abs(t) < MinimumT)
                    return Verdict.Noise;
                return relative > 0 ? Verdict.Worse : Verdict.Better;
            case Gate.Count or Gate.Bytes or Gate.Heap:
                return Within(Rules[now.Gate]) ? Verdict.Same : relative > 0 ? Verdict.Worse : Verdict.Better;
            default:
                return Verdict.Same;
        }

        bool Within(GateRule rule) => Math.Abs(relative) <= rule.Relative || Math.Abs(absolute) <= rule.Absolute;
    }

    /// <summary>
    /// A/B of two builds alternated in one session (gate.sh --ab): all metrics, absolute times included, with a
    /// bootstrap confidence interval of the median difference. Worse: the interval excludes 0 and the change passes
    /// the thresholds (3 % and 0.2 ms for times).
    /// </summary>
    public static int CompareAb(IReadOnlyList<string> basePaths, IReadOnlyList<string> headPaths)
    {
        var baseMetrics = Merge(basePaths.Select(RunResult.Load));
        var headMetrics = Merge(headPaths.Select(RunResult.Load));
        var worse = 0;
        Console.WriteLine($"{"metric",-60}{"base",12}{"head",12}{"change",9}{"95% CI of difference",28}  verdict");
        foreach (var (name, head) in headMetrics)
        {
            if (!baseMetrics.TryGetValue(name, out var @base) || name.StartsWith("twin/", StringComparison.Ordinal))
                continue;

            var isTime = head.Unit == "ms";
            if (head.Gate == Gate.None && !(isTime && name.EndsWith("/time.total", StringComparison.Ordinal)))
                continue;

            var a = @base.Median;
            var b = head.Median;
            var relative = a == 0 ? (b == 0 ? 0 : double.PositiveInfinity) : (b - a) / Math.Abs(a);
            var (low, high) = Statistics.BootstrapMedianDifference(@base.Values, head.Values);
            var significant = low > 0 || high < 0;
            var (threshold, floor) = head.Unit switch
            {
                "ms" => (0.03, 0.2),
                "x" => (0.03, 0.02),
                "B" => (0.03, 4096.0),
                _ => (0.01, 1.0),
            };
            var verdict = head.Gate == Gate.Zero ? (b == 0 ? Verdict.Same : Verdict.Worse)
                : !significant || Math.Abs(relative) <= threshold || Math.Abs(b - a) <= floor ? Verdict.Same
                : relative > 0 ? Verdict.Worse : Verdict.Better;
            if (verdict == Verdict.Worse)
                worse++;

            if (verdict != Verdict.Same || name.EndsWith("/time.total", StringComparison.Ordinal))
                Console.WriteLine($"{name,-60}{Report.Format(a, head.Unit),12}{Report.Format(b, head.Unit),12}{relative,9:P1}{$"[{Report.Format(low, head.Unit)}, {Report.Format(high, head.Unit)}]",28}  {verdict}");
        }

        Console.WriteLine($"\n{worse} worse (base: {basePaths.Count} runs, head: {headPaths.Count} runs).");
        return worse == 0 ? 0 : 1;
    }

    /// <summary>Medians of selected metrics over the recorded baselines (benchmarks/history.jsonl).</summary>
    public static int PrintHistory(string history, string filter)
    {
        if (!File.Exists(history))
        {
            Console.WriteLine($"No history at {history}.");
            return 0;
        }

        var entries = ReadHistory(history);
        var names = entries.SelectMany(e => e.Medians.Keys).Distinct().Where(n => n.Contains(filter, StringComparison.Ordinal)).Order().ToList();
        Console.WriteLine($"{"metric",-56}{string.Join("", entries.Select(e => $"{Short(e.Environment.Commit),14}"))}");
        foreach (var name in names)
        {
            var unit = entries.Select(e => e.Units.GetValueOrDefault(name)).FirstOrDefault(u => u is not null) ?? "";
            Console.WriteLine($"{name,-56}{string.Join("", entries.Select(e => e.Medians.TryGetValue(name, out var v) ? $"{Report.Format(v, unit),14}" : $"{"-",14}"))}");
        }

        return 0;
    }

    /// <summary>The accepted baselines in benchmarks/history.jsonl, oldest first; empty if there is no file.</summary>
    internal static List<HistoryEntry> ReadHistory(string history) =>
        !File.Exists(history) ? []
        : [.. File.ReadLines(history)
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => JsonSerializer.Deserialize<HistoryEntry>(l, RunResult.JsonOptions)
                ?? throw new InvalidDataException($"{history}: a line is not a history entry."))];

    private static void AppendHistory(RunResult result, string history)
    {
        var entry = new HistoryEntry
        {
            Environment = result.Environment,
            Medians = result.Metrics.Where(m => m.Gate != Gate.None || m.Name.EndsWith("/time.total", StringComparison.Ordinal))
                .ToDictionary(m => m.Name, m => Math.Round(m.Median, 4)),
            Units = result.Metrics.Where(m => m.Gate != Gate.None || m.Name.EndsWith("/time.total", StringComparison.Ordinal))
                .ToDictionary(m => m.Name, m => m.Unit),
        };
        var options = new JsonSerializerOptions(RunResult.JsonOptions) { WriteIndented = false };
        File.AppendAllText(history, JsonSerializer.Serialize(entry, options) + "\n");
    }

    private static Dictionary<string, Metric> Merge(IEnumerable<RunResult> results) =>
        results.SelectMany(r => r.Metrics)
            .GroupBy(m => m.Name)
            .ToDictionary(g => g.Key, g => g.First() with { Values = g.SelectMany(m => m.Values).ToArray() });

    private static void Print(Metric metric, Metric? before, Verdict verdict)
    {
        var a = before?.Median ?? double.NaN;
        var b = metric.Median;
        var change = before is null || a == 0 ? "" : $"{(b - a) / Math.Abs(a),9:P1}";
        Console.WriteLine($"{metric.Name,-64}{Report.Format(a, metric.Unit),14}{Report.Format(b, metric.Unit),14}{change,9}  {(verdict == Verdict.Worse ? "WORSE" : verdict.ToString().ToLowerInvariant())}");
    }

    private static string Short(string commit) => commit[..Math.Min(10, commit.Length)];
}
