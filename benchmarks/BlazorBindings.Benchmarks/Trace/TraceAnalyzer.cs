using System.Text;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Etlx;
using Microsoft.Diagnostics.Tracing.Parsers.Clr;

namespace BlazorBindings.Benchmarks.Trace;

/// <summary>
/// Summarizes a trace of the steady loop: only stacks inside the timed action. Each CPU sample or allocation is
/// attributed to the innermost frame that is not the .NET base library (so a List.Add counts for whoever called it),
/// grouped by component: Blazor, this library, Avalonia, Skia/HarfBuzz, the benchmark's own pages.
/// </summary>
public static class TraceAnalyzer
{
    public static string Summarize(string nettrace, string kind)
    {
        var etlx = TraceLog.CreateFromEventPipeDataFile(nettrace, null, new TraceLogOptions { ContinueOnError = true });
        using var log = new TraceLog(etlx);
        var source = log.Events.GetSource();

        var groups = new Dictionary<string, double>();
        var methods = new Dictionary<string, double>();
        var types = new Dictionary<string, double>();
        double total = 0;

        void Attribute(TraceEvent data, double weight, string? typeName)
        {
            var stack = data.CallStack();
            if (stack is null || !Contains(stack, SteadyLoop.TimedFrame))
                return;

            var (group, method) = Attribution(stack);
            total += weight;
            groups[group] = groups.GetValueOrDefault(group) + weight;
            methods[method] = methods.GetValueOrDefault(method) + weight;
            if (typeName is not null)
                types[typeName] = types.GetValueOrDefault(typeName) + weight;
        }

        if (kind == "cpu")
        {
            source.AllEvents += data =>
            {
                if (data.ProviderName == "Microsoft-DotNETCore-SampleProfiler")
                    Attribute(data, 1, null);
            };
        }
        else
        {
            source.Clr.GCAllocationTick += data => Attribute(data, data.AllocationAmount64, data.TypeName);
        }

        try
        {
            source.Process();
        }
        catch (FormatException)
        {
            // A streamed trace cut at the end of the process: the events before are intact.
        }

        var unit = kind == "cpu" ? "samples" : "bytes (sampled)";
        var text = new StringBuilder();
        text.AppendLine($"{kind}: {total:N0} {unit} inside the timed action");
        Table(text, "By component (innermost non-BCL frame)", groups, total);
        Table(text, "By method", methods, total, 25);
        if (types.Count > 0)
            Table(text, "By allocated type", types, total, 20);

        return text.ToString();
    }

    private static bool Contains(TraceCallStack? stack, string frame)
    {
        for (; stack is not null; stack = stack.Caller)
        {
            if (stack.CodeAddress.FullMethodName.Contains(frame, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static (string Group, string Method) Attribution(TraceCallStack? stack)
    {
        string? firstMethod = null;
        for (; stack is not null; stack = stack.Caller)
        {
            var method = stack.CodeAddress.FullMethodName;
            if (method.Contains(SteadyLoop.TimedFrame, StringComparison.Ordinal))
                break;

            firstMethod ??= method;
            var group = Group(stack.CodeAddress.ModuleName);
            if (group != "BCL")
                return (group, Shorten(method));
        }

        return ("BCL", Shorten(firstMethod ?? "?"));
    }

    private static string Group(string? module) => module switch
    {
        null or "" => "BCL",
        _ when module.StartsWith("BlazorBindings.Benchmarks", StringComparison.OrdinalIgnoreCase) => "pages (compiled Razor markup)",
        _ when module.StartsWith("BlazorBindings", StringComparison.OrdinalIgnoreCase) => "BlazorBindings (library)",
        _ when module.StartsWith("Microsoft.AspNetCore.Components", StringComparison.OrdinalIgnoreCase) => "Blazor",
        _ when module.StartsWith("Avalonia.Skia", StringComparison.OrdinalIgnoreCase) || module.StartsWith("SkiaSharp", StringComparison.OrdinalIgnoreCase)
            || module.Contains("HarfBuzz", StringComparison.OrdinalIgnoreCase) => "Skia / HarfBuzz",
        _ when module.StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase) => "Avalonia",
        _ => "BCL",
    };

    private static string Shorten(string method) => method.Length > 110 ? method[..110] + "…" : method;

    private static void Table(StringBuilder text, string title, Dictionary<string, double> table, double total, int top = int.MaxValue)
    {
        text.AppendLine().AppendLine(title);
        foreach (var (name, value) in table.OrderByDescending(e => e.Value).Take(top))
            text.AppendLine($"  {(total == 0 ? 0 : value / total),7:P1}  {name}");
    }
}
