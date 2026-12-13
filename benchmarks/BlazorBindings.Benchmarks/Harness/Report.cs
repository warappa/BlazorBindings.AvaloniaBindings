namespace BlazorBindings.Benchmarks.Harness;

/// <summary>Human-readable summary of a run: per action time with phases, allocations, counts; leak verdicts.</summary>
public static class Report
{
    private static readonly string[] Phases = ["blazor", "apply", "measure", "arrange", "render", "input", "other"];

    public static void Print(RunResult result)
    {
        var metrics = result.Metrics.ToDictionary(m => m.Name);
        var env = result.Environment;
        Console.WriteLine();
        Console.WriteLine($"Commit {env.Commit[..Math.Min(10, env.Commit.Length)]}{(env.Dirty ? " (dirty)" : "")}, {env.Configuration}, {env.Runtime}, Avalonia {env.Avalonia}, {env.Cpu} ({env.Cores}), drawing {(env.Drawing ? "on" : "off")}, n={env.Samples}");
        Console.WriteLine();
        Console.WriteLine($"{"action/variant",-34}{"total ms",10}  {string.Join("", Phases.Select(p => $"{p,9}"))}{"alloc KB",11}{"props",8}{"comps",7}");

        foreach (var action in result.Metrics.Select(m => m.Name.Split('/')[0]).Where(a => a is not "twin" and not "leak").Distinct())
        {
            foreach (var variant in new[] { "razor", "xaml" })
            {
                var prefix = $"{action}/{variant}";
                if (!metrics.TryGetValue($"{prefix}/time.total", out var total))
                    continue;

                var phases = string.Join("", Phases.Select(p => metrics.TryGetValue($"{prefix}/time.{p}", out var m) ? $"{m.Median,9:F2}" : $"{"-",9}"));
                Console.WriteLine($"{prefix,-34}{total.Median,10:F2}  {phases}{Median(metrics, $"{prefix}/alloc") / 1024,11:F1}{Median(metrics, $"{prefix}/count.property_changes"),8:F0}{Median(metrics, $"{prefix}/count.components_rendered"),7:F0}");
            }

            if (metrics.TryGetValue($"{action}/ratio.time", out var ratio))
                Console.WriteLine($"{action + "/ratio",-34}{ratio.Median,10:F2}x time, {Median(metrics, $"{action}/ratio.alloc"):F2}x alloc");
        }

        var leaks = result.Metrics.Where(m => m.Name.StartsWith("leak/", StringComparison.Ordinal) && !m.Name.EndsWith("/heap", StringComparison.Ordinal)).ToList();
        if (leaks.Count > 0)
        {
            Console.WriteLine();
            foreach (var metric in leaks)
                Console.WriteLine($"{metric.Name,-60}{Format(metric.Median, metric.Unit),16}{(metric.Gate == Gate.None ? "  (not judged)" : "")}");
        }

        foreach (var warning in result.Warnings)
            Console.WriteLine($"warning: {warning}");
    }

    internal static string Format(double value, string unit) => unit switch
    {
        "B" when Math.Abs(value) >= 1024 * 1024 => $"{value / (1024 * 1024):F2} MB",
        "B" => $"{value / 1024:F1} KB",
        "B/trip" => $"{value / 1024:F2} KB/trip",
        "ms" => $"{value:F2} ms",
        "x" => $"{value:F3}x",
        _ => $"{value:G6}",
    };

    private static double Median(Dictionary<string, Metric> metrics, string name) =>
        metrics.TryGetValue(name, out var metric) ? metric.Median : double.NaN;
}
