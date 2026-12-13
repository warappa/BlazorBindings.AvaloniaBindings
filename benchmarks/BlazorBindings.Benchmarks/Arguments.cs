using System.Globalization;

namespace BlazorBindings.Benchmarks;

/// <summary>Minimal "--name value" / "--flag" / positional parsing.</summary>
public sealed class Arguments
{
    private readonly Dictionary<string, string?> _named = [];
    private readonly List<string> _positional = [];

    public Arguments(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                var name = args[i][2..];
                var hasValue = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal);
                _named[name] = hasValue ? args[++i] : null;
            }
            else
            {
                _positional.Add(args[i]);
            }
        }
    }

    public bool Has(string name) => _named.ContainsKey(name);

    public string? Get(string name) => _named.GetValueOrDefault(name);

    public string Require(string name) => Get(name) ?? throw new ArgumentException($"--{name} is required.");

    public int GetInt(string name, int fallback) => Get(name) is { } value ? int.Parse(value, CultureInfo.InvariantCulture) : fallback;

    public double GetDouble(string name, double fallback) => Get(name) is { } value ? double.Parse(value, CultureInfo.InvariantCulture) : fallback;

    public string Positional(int index) =>
        index < _positional.Count ? _positional[index] : throw new ArgumentException($"Argument {index + 1} is missing.");
}
