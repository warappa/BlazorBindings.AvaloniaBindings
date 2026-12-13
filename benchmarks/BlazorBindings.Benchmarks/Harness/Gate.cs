namespace BlazorBindings.Benchmarks.Harness;

/// <summary>How the gate judges a metric against the baseline (see benchmarks/README.md).</summary>
public enum Gate
{
    /// <summary>Shown, not judged (absolute times: they drift between sessions).</summary>
    None,

    /// <summary>Razor/XAML time ratio of the same run: worse by more than 5 %, 0.02 and significantly (Welch).</summary>
    Ratio,

    /// <summary>A count (native property changes, renders, ...): worse by more than 1 % and more than 1.</summary>
    Count,

    /// <summary>Allocated bytes: worse by more than 3 % and 4 KB.</summary>
    Bytes,

    /// <summary>Must be 0, whatever the baseline says (live objects after a leak run, counter drift).</summary>
    Zero,

    /// <summary>Heap growth per navigation round trip: more than 8 KB per trip.</summary>
    Slope,

    /// <summary>Steady heap after a full collection: worse by more than 5 % and 512 KB.</summary>
    Heap,
}
