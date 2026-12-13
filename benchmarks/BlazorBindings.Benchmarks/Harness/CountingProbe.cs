using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text.RegularExpressions;
using Avalonia;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>
/// The "on what" of an action, in separate counting runs (never in timed samples: it slows everything down):
/// every native property change (all registered Avalonia properties), theme-variant notifications, Avalonia's style
/// and resource activities, and Blazor's parameter updates per component type.
/// </summary>
public sealed partial class CountingProbe : IDisposable
{
    private readonly List<IDisposable> _subscriptions = [];
    private readonly ActivityListener _activities;
    private readonly MeterListener _meters = new();
    private bool _recording;

    public CountingProbe()
    {
        var observer = new PropertyChangeObserver(this);
        var properties = new HashSet<AvaloniaProperty>();
        foreach (var type in AppDomain.CurrentDomain.GetAssemblies()
                     .Where(a => !a.IsDynamic)
                     .SelectMany(SafeTypes)
                     .Where(t => typeof(AvaloniaObject).IsAssignableFrom(t)))
        {
            properties.UnionWith(AvaloniaPropertyRegistry.Instance.GetRegistered(type));
            properties.UnionWith(AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(type));
            properties.UnionWith(AvaloniaPropertyRegistry.Instance.GetRegisteredDirect(type));
        }

        foreach (var property in properties)
            _subscriptions.Add(property.Changed.Subscribe(observer));

        _activities = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Avalonia.Diagnostic.Source",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (_recording)
                    Add(Activities, activity.OperationName.Replace("Avalonia.", ""), activity.Duration.TotalMilliseconds);
            },
        };
        ActivitySource.AddActivityListener(_activities);

        _meters.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Name is "aspnetcore.components.update_parameters.duration")
                listener.EnableMeasurementEvents(instrument);
        };
        _meters.SetMeasurementEventCallback<double>((_, seconds, tags, _) =>
        {
            if (!_recording)
                return;

            foreach (var tag in tags)
            {
                if (tag.Key == "aspnetcore.components.type")
                    Add(ComponentParameterUpdates, ShortTypeName(tag.Value as string), seconds * 1000);
            }
        });
        _meters.Start();
    }

    public int PropertyChanges { get; private set; }

    public int ThemeVariantChanges { get; private set; }

    /// <summary>Property changes by owner and property name.</summary>
    public Dictionary<string, (double Count, double Ms)> Properties { get; } = [];

    /// <summary>Avalonia activities (style attach and evaluation, resource lookups, layout of single controls): count, inclusive ms.</summary>
    public Dictionary<string, (double Count, double Ms)> Activities { get; } = [];

    /// <summary>Blazor's SetParametersAsync per component type: count, inclusive ms (nested components count again).</summary>
    public Dictionary<string, (double Count, double Ms)> ComponentParameterUpdates { get; } = [];

    public void Begin()
    {
        PropertyChanges = 0;
        ThemeVariantChanges = 0;
        Properties.Clear();
        Activities.Clear();
        ComponentParameterUpdates.Clear();
        _recording = true;
    }

    public void End() => _recording = false;

    public void Dispose()
    {
        foreach (var subscription in _subscriptions)
            subscription.Dispose();

        _activities.Dispose();
        _meters.Dispose();
    }

    private void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        if (!_recording)
            return;

        PropertyChanges++;
        if (change.Property.Name == "ActualThemeVariant")
            ThemeVariantChanges++;

        Add(Properties, $"{change.Sender.GetType().Name}.{change.Property.Name}", 0);
    }

    private static void Add(Dictionary<string, (double Count, double Ms)> table, string key, double ms)
    {
        var (count, total) = table.GetValueOrDefault(key);
        table[key] = (count + 1, total + ms);
    }

    /// <summary>
    /// <c>Namespace.Name`1[[Namespace.Argument, Assembly, Version=…]]</c> as <c>Name&lt;Argument&gt;</c>: without
    /// namespaces and assembly qualifiers (whose version numbers contain dots too).
    /// </summary>
    internal static string ShortTypeName(string? fullName)
    {
        if (fullName is null)
            return "?";

        var name = AssemblyQualifier().Replace(fullName, "");
        // The arity marker sits on the declaring type of a nested type (Outer`2+Inner[[A],[B]]): drop it everywhere.
        name = GenericArity().Replace(name, "")
            .Replace("[[", "<", StringComparison.Ordinal).Replace("],[", ", ", StringComparison.Ordinal).Replace("]]", ">", StringComparison.Ordinal);
        return Namespace().Replace(name, "").Replace('+', '.');
    }

    [GeneratedRegex(@", [^,\[\]]+, Version=[^,\]]+, Culture=[^,\]]+, PublicKeyToken=[^\]]+")]
    private static partial Regex AssemblyQualifier();

    [GeneratedRegex(@"`\d+")]
    private static partial Regex GenericArity();

    [GeneratedRegex(@"(?:[A-Za-z_]\w*\.)+(?=[A-Za-z_])")]
    private static partial Regex Namespace();

    private static IEnumerable<Type> SafeTypes(System.Reflection.Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (System.Reflection.ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
    }

    private sealed class PropertyChangeObserver(CountingProbe probe) : IObserver<AvaloniaPropertyChangedEventArgs>
    {
        public void OnNext(AvaloniaPropertyChangedEventArgs value) => probe.OnPropertyChanged(value);

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }
    }
}
