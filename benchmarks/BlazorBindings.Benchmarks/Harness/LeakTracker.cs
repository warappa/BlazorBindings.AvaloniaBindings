namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// Weak references to pages, components and controls that must be collectable once they are gone from the screen.
/// Only the leak check turns it on. Like Avalonia's leak tests, the verdict needs a Release build: Debug code keeps
/// locals alive until the end of their method.
/// </summary>
public static class LeakTracker
{
    private static readonly List<(string Kind, WeakReference Reference)> s_references = [];

    public static bool Enabled { get; set; }

    public static void Track(string kind, object instance)
    {
        if (Enabled)
            s_references.Add((kind, new WeakReference(instance)));
    }

    public static SortedDictionary<string, (int Tracked, int Alive)> Count()
    {
        var counts = new SortedDictionary<string, (int Tracked, int Alive)>(StringComparer.Ordinal);
        foreach (var (kind, reference) in s_references)
        {
            var (tracked, alive) = counts.GetValueOrDefault(kind);
            counts[kind] = (tracked + 1, alive + (reference.IsAlive ? 1 : 0));
        }

        return counts;
    }
}
