using System.Diagnostics;

namespace BlazorBindings.Benchmarks.Trace;

/// <summary>
/// "trace": runs the steady loop in a child process with the runtime's EventPipe switched on by environment variables
/// (no tool to install), then summarizes the trace. cpu: the sample profiler (managed stacks only: native drawing and
/// the GC show up at the calling managed frame). alloc: the GC's allocation ticks (about one per 100 KB) with stacks.
/// </summary>
public static class TraceCommand
{
    public static int Run(string kind, string action, string variant, double seconds, bool drawing, string artifacts)
    {
        Directory.CreateDirectory(artifacts);
        var trace = Path.GetFullPath(Path.Combine(artifacts, $"trace-{action}-{variant}-{kind}.nettrace"));
        File.Delete(trace);
        var config = kind switch
        {
            "cpu" => "Microsoft-DotNETCore-SampleProfiler:0:5,Microsoft-Windows-DotNETRuntime:0x14C14FCCBD:4",
            "alloc" => "Microsoft-Windows-DotNETRuntime:0x14C14FCCBD:5",
            _ => throw new ArgumentException("--kind is cpu or alloc"),
        };

        var start = new ProcessStartInfo(Environment.ProcessPath!, $"steady --action {action} --variant {variant} --seconds {seconds}{(drawing ? "" : " --no-drawing")}");
        start.Environment["DOTNET_EnableEventPipe"] = "1";
        start.Environment["DOTNET_EventPipeOutputPath"] = trace;
        start.Environment["DOTNET_EventPipeOutputStreaming"] = "1";
        start.Environment["DOTNET_EventPipeConfig"] = config;
        Console.WriteLine($"Tracing {action}/{variant} ({kind}) for {seconds} s ...");
        using (var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the traced process."))
        {
            process.WaitForExit();
            if (process.ExitCode != 0)
                return process.ExitCode;
        }

        var summary = TraceAnalyzer.Summarize(trace, kind);
        var summaryPath = Path.ChangeExtension(trace, ".txt");
        File.WriteAllText(summaryPath, summary);
        Console.WriteLine(summary);
        Console.WriteLine($"Trace: {trace}\nSummary: {summaryPath}");
        return 0;
    }
}
