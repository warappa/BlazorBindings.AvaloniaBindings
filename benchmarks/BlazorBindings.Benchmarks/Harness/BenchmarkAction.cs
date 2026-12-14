namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// One measured user action. Setup runs once per variant, Prepare before each sample (untimed), Run is the timed part;
/// the runner settles the UI after each step. Check, run once after the warm-up, says whether the action did its work.
/// </summary>
public sealed class BenchmarkAction
{
    public required string Name { get; init; }

    public required string Description { get; init; }

    /// <summary>Whether the action exists for both variants (then its Razor/XAML time ratio is gated).</summary>
    public bool Twin { get; init; } = true;

    /// <summary>
    /// Also measured warm (<c>&lt;name&gt;.warm</c>, after all actions): repeated until the JIT has finished tiering its
    /// code up, then timed. Only for cheap actions; the plain measurement keeps the JIT warm-up.
    /// </summary>
    public bool Warm { get; init; }

    public Action<IVariant>? Setup { get; init; }

    public Action<IVariant>? Prepare { get; init; }

    public required Action<IVariant> Run { get; init; }

    /// <summary>Returns an error when the action did not have its effect (e.g. a keystroke that did not arrive).</summary>
    public Func<IVariant, string?>? Check { get; init; }

    public bool Supports(IVariant variant) => Twin || variant.Name == "razor";
}
