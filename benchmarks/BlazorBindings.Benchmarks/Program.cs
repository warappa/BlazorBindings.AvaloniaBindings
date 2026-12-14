using BlazorBindings.Benchmarks.Dashboard;
using BlazorBindings.Benchmarks.Harness;
using BlazorBindings.Benchmarks.Trace;

namespace BlazorBindings.Benchmarks;

/// <summary>
/// Commands (benchmarks/gate.sh wraps them, see benchmarks/README.md):
///   run      [--samples 30] [--warmup 10] [--actions a,b] [--trips 60] [--no-leak] [--no-warm] [--no-drawing] [--out file] [--allow-debug]
///   compare  baseline.json current.json [--update-baseline baseline.json] [--history history.jsonl]
///   ab       --base a.json,b.json --head c.json,d.json
///   history  history.jsonl [--filter text]
///   dashboard [--baseline file] [--history file] [--out artifacts/benchmarks/dashboard.html] [--runs 30]
///   trace    --kind cpu|alloc --action name [--variant razor] [--seconds 15] [--no-drawing]
///   list     the actions
///   leak, steady: internal (child processes of run and trace)
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            var command = args.Length > 0 && !args[0].StartsWith("--", StringComparison.Ordinal) ? args[0] : "run";
            var options = new Arguments(args.SkipWhile(a => a == command).ToArray());
            var artifacts = options.Get("artifacts") ?? "artifacts/benchmarks";
            return command switch
            {
                "run" => Runner.Run(new RunOptions
                {
                    Samples = options.GetInt("samples", 30),
                    Warmup = options.GetInt("warmup", 10),
                    Trips = options.GetInt("trips", 60),
                    Leak = !options.Has("no-leak"),
                    Warm = !options.Has("no-warm"),
                    Drawing = !options.Has("no-drawing"),
                    AllowDebug = options.Has("allow-debug"),
                    Actions = options.Get("actions")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(),
                    Output = options.Get("out"),
                    ArtifactsDirectory = artifacts,
                }),
                "leak" => LeakCheck.Run(options.Require("variant"), options.GetInt("trips", 60), !options.Has("no-drawing"), options.Require("out")),
                "steady" => SteadyLoop.Run(options.Require("action"), options.Get("variant") ?? "razor", options.GetDouble("seconds", 15), !options.Has("no-drawing")),
                "trace" => TraceCommand.Run(options.Require("kind"), options.Require("action"), options.Get("variant") ?? "razor",
                    options.GetDouble("seconds", 15), !options.Has("no-drawing"), artifacts),
                "compare" => Comparer.Compare(options.Positional(0), options.Positional(1), options.Get("update-baseline"), options.Get("history")),
                "ab" => Comparer.CompareAb(options.Require("base").Split(','), options.Require("head").Split(',')),
                "history" => Comparer.PrintHistory(options.Positional(0), options.Get("filter") ?? "razor/alloc"),
                "dashboard" => DashboardWriter.Write(options.Get("baseline") ?? "benchmarks/baseline.json", options.Get("history") ?? "benchmarks/history.jsonl",
                    artifacts, options.Get("out") ?? Path.Combine(artifacts, "dashboard.html"), options.GetInt("runs", 30)),
                "list" => ListActions(),
                _ => throw new ArgumentException($"Unknown command '{command}'."),
            };
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
    }

    private static int ListActions()
    {
        foreach (var action in Actions.All)
            Console.WriteLine($"{action.Name,-28}{(action.Twin ? "razor+xaml" : "razor     ")}  {action.Description}");
        return 0;
    }
}
