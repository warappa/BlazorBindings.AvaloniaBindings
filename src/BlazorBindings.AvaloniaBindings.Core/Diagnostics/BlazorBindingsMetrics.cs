using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;

namespace BlazorBindings.Core.Diagnostics;

/// <summary>
/// Metrics of the renderer (meter <see cref="MeterName"/>), for benchmarks and <c>dotnet-counters</c>. Experimental:
/// names and meanings may change.
/// </summary>
/// <remarks>
/// <para>
/// Off unless the app sets the runtime switch <see cref="SwitchName"/>, e.g. in its project file:
/// <c>&lt;RuntimeHostConfigurationOption Include="BlazorBindings.AvaloniaBindings.Metrics.IsSupported" Value="true" Trim="true" /&gt;</c>.
/// </para>
/// <para>
/// Free when off: <see cref="IsSupported"/> is read once into a static, which the JIT treats as a constant in
/// optimized code, and a feature switch, so trimming removes the instrumented code from trimmed and Native AOT apps.
/// When on, a site only reads the clock while a listener subscribes to its instrument (<see cref="Instrument.Enabled"/>).
/// Blazor's own metrics (<c>Microsoft.AspNetCore.Components.Lifecycle</c>, e.g. <c>aspnetcore.components.render_diff.duration</c>)
/// complement these: register them with <c>AddComponentsMetrics()</c>.
/// </para>
/// </remarks>
internal static class BlazorBindingsMetrics
{
    public const string MeterName = "BlazorBindings.AvaloniaBindings";
    public const string SwitchName = "BlazorBindings.AvaloniaBindings.Metrics.IsSupported";

    [FeatureSwitchDefinition(SwitchName)]
    public static bool IsSupported { get; } = AppContext.TryGetSwitch(SwitchName, out var isEnabled) && isEnabled;

    private static long s_liveComponents;

    private static readonly Meter? s_meter = IsSupported ? new Meter(MeterName) : null;

    /// <summary>Time to apply one render batch to the native controls (part of Blazor's <c>render_diff.duration</c>).</summary>
    public static readonly Histogram<double>? ApplyBatchDuration = s_meter?.CreateHistogram<double>(
        "blazorbindings.apply_batch.duration", "s", "Duration of applying a render batch to the native controls.");

    /// <summary>Render tree edits applied per batch.</summary>
    public static readonly Histogram<int>? ApplyBatchEdits = s_meter?.CreateHistogram<int>(
        "blazorbindings.apply_batch.edits", "{edit}", "Number of render tree edits applied in a render batch.");

    /// <summary>
    /// Renders a <c>DataContextComponent</c> requested (<c>StateHasChanged</c>; Blazor merges a request into a render
    /// that is already queued), tagged with their trigger.
    /// </summary>
    public static readonly Counter<long>? DataContextRenderRequests = s_meter?.CreateCounter<long>(
        "blazorbindings.data_context.render_requests", "{render}", "Render requests of data context components, tagged with their trigger (property_changed, event, async_event).");

    /// <summary>PropertyChanged notifications that did not render because an event handler of the component was running.</summary>
    public static readonly Counter<long>? DataContextSuppressedRenders = s_meter?.CreateCounter<long>(
        "blazorbindings.data_context.suppressed_renders", "{render}", "PropertyChanged notifications covered by the render after the running event handler.");

    /// <summary>
    /// Two-way binding notifications of a native control that reported the value the component had applied itself
    /// (an echo of a parameter), dropped instead of calling the app's change callback. Tagged with the property.
    /// </summary>
    public static readonly Counter<long>? BindDroppedEchoes = s_meter?.CreateCounter<long>(
        "blazorbindings.bind.dropped_echoes", "{notification}", "Two-way binding notifications that only echoed the value the component applied, tagged with the property (Component.Property).");

    // A field, not a static constructor: keeps the class beforefieldinit, so optimized code reads IsSupported as a constant.
    private static readonly ObservableUpDownCounter<long>? s_liveComponentsCounter = s_meter?.CreateObservableUpDownCounter(
        "blazorbindings.components.live", () => Interlocked.Read(ref s_liveComponents), "{component}",
        "Components the renderer currently knows (created and not yet disposed), counted while the metrics are supported.");

    /// <summary>Starts timing a measurement; 0 when the instrument has no listener.</summary>
    public static long StartTimestamp(Instrument? instrument) =>
        instrument is { Enabled: true } ? Stopwatch.GetTimestamp() : 0;

    public static void RecordDuration(Histogram<double>? histogram, long startTimestamp)
    {
        if (startTimestamp != 0)
            histogram?.Record(Stopwatch.GetElapsedTime(startTimestamp).TotalSeconds);
    }

    public static void ComponentCreated() => Interlocked.Increment(ref s_liveComponents);

    public static void ComponentDisposed() => Interlocked.Decrement(ref s_liveComponents);
}
