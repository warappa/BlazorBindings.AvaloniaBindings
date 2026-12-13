using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>What a number depends on: recorded with every run (the research's checklist).</summary>
public sealed record RunEnvironment
{
    public required string Commit { get; init; }
    public required bool Dirty { get; init; }
    public required string Date { get; init; }
    public required string Configuration { get; init; }
    public required string Runtime { get; init; }
    public required string Os { get; init; }
    public required string Cpu { get; init; }
    public required int Cores { get; init; }
    public required string Avalonia { get; init; }
    public required string Components { get; init; }
    public required string Gc { get; init; }
    public required bool Drawing { get; init; }
    public required int Samples { get; init; }

    /// <summary>
    /// Hash of what makes times comparable between runs (CPU, cores, OS family, runtime major.minor, drawing): no host
    /// name, the baseline is committed. Kernel and runtime patch versions are recorded but not part of it.
    /// </summary>
    public required string Fingerprint { get; init; }

    public static RunEnvironment Capture(bool drawing, int samples)
    {
        var (commit, dirty) = GitState();
        var cpu = CpuModel();
        var runtime = Environment.Version;
        var fingerprintSource = $"{cpu}|{Environment.ProcessorCount}|{RuntimeInformation.OSArchitecture}|{OsFamily()}|{runtime.Major}.{runtime.Minor}|{drawing}";
        return new RunEnvironment
        {
            Commit = commit,
            Dirty = dirty,
            Date = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            Configuration = IsRelease ? "Release" : "Debug",
            Runtime = RuntimeInformation.FrameworkDescription,
            Os = RuntimeInformation.OSDescription,
            Cpu = cpu,
            Cores = Environment.ProcessorCount,
            Avalonia = Version(typeof(Avalonia.AvaloniaObject)),
            Components = Version(typeof(Microsoft.AspNetCore.Components.ComponentBase)),
            Gc = $"{(GCSettings.IsServerGC ? "server" : "workstation")}, {GCSettings.LatencyMode}",
            Drawing = drawing,
            Samples = samples,
            Fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprintSource)))[..12],
        };
    }

    /// <summary>Whether this build is optimized (Release): only then are times and the leak verdict meaningful.</summary>
    public static bool IsRelease { get; } =
        typeof(RunEnvironment).Assembly.GetCustomAttributes(typeof(System.Diagnostics.DebuggableAttribute), false)
            .OfType<System.Diagnostics.DebuggableAttribute>().All(a => !a.IsJITOptimizerDisabled);

    private static string Version(Type type) =>
        type.Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0]
        ?? type.Assembly.GetName().Version?.ToString() ?? "?";

    private static string OsFamily() =>
        OperatingSystem.IsLinux() ? "linux" : OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "other";

    private static string CpuModel()
    {
        try
        {
            if (File.Exists("/proc/cpuinfo"))
            {
                var line = File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name", StringComparison.Ordinal));
                if (line is not null)
                    return line[(line.IndexOf(':') + 1)..].Trim();
            }
        }
        catch (IOException)
        {
        }

        return Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? RuntimeInformation.ProcessArchitecture.ToString();
    }

    /// <summary>The commit of the working tree the benchmark was built from (found from the executable's folder).</summary>
    private static (string Commit, bool Dirty) GitState()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Path.Exists(Path.Combine(directory.FullName, ".git")))
            directory = directory.Parent;

        if (directory is null)
            return ("unknown", false);

        var commit = Git(directory.FullName, "rev-parse HEAD") ?? "unknown";
        var status = Git(directory.FullName, "status --porcelain --untracked-files=no");
        return (commit.Trim(), !string.IsNullOrWhiteSpace(status));
    }

    private static string? Git(string directory, string arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("git", $"-C \"{directory}\" {arguments}")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });
            if (process is null)
                return null;

            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0 ? output : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
