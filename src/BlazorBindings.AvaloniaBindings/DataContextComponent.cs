using System.ComponentModel;
using BlazorBindings.Core.Diagnostics;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// A component with a typed <see cref="DataContext"/> (e.g. a view model), like an Avalonia view with
/// <c>x:DataType</c>: it re-renders when the data context raises <see cref="INotifyPropertyChanged.PropertyChanged"/>.
/// </summary>
/// <remarks>
/// <para>
/// A <see cref="BlazorHost"/> passes its (inherited) Avalonia <c>DataContext</c> into this parameter, also when it is
/// <see langword="null"/>. Inside Razor, pass it like any parameter: <c>&lt;SupplyRow DataContext="context" /&gt;</c>.
/// </para>
/// <para>
/// An event handler of the component (e.g. a <c>@bind</c> or <c>@onclick</c> lambda) renders once: property changes the
/// handler causes don't re-render on their own, the render after the handler shows them (default Blazor behavior would
/// render twice, once per property change and once after the handler).
/// </para>
/// <para>
/// The subscription to <see cref="INotifyPropertyChanged.PropertyChanged"/> is weak, like Avalonia's bindings: the
/// data context doesn't keep the component alive, so a component may implement <see cref="IDisposable"/> itself.
/// </para>
/// </remarks>
/// <typeparam name="TDataContext">The type of the data context.</typeparam>
public abstract class DataContextComponent<TDataContext> : ComponentBase, IHandleEvent, IDisposable
    where TDataContext : class
{
    private WeakPropertyChangedSubscription<DataContextComponent<TDataContext>>? _subscription;

    // True while the synchronous part of one of this component's event handlers runs (always on the renderer's
    // dispatcher). Property changes in that window are covered by the render that follows the handler.
    private bool _handlingEvent;

    /// <summary>The data context, e.g. a view model.</summary>
    // Not nullable for convenient use in views (@DataContext.Title). A BlazorHost passes its DataContext even if it
    // is null; a view that can be shown without one has to check for it.
    [Parameter, EditorRequired] public TDataContext DataContext { get; set; } = default!;

    public override Task SetParametersAsync(ParameterView parameters)
    {
        parameters.SetParameterProperties(this);
        Subscribe(DataContext as INotifyPropertyChanged);
        return base.SetParametersAsync(ParameterView.Empty);
    }

    private void Subscribe(INotifyPropertyChanged? dataContext)
    {
        if (ReferenceEquals(dataContext, _subscription?.Source))
            return;

        _subscription?.Dispose();
        _subscription = dataContext is null
            ? null
            : new(dataContext, this, static component => component.OnDataContextPropertyChanged());
    }

    // View models may raise PropertyChanged from any thread: InvokeAsync re-renders on the renderer's dispatcher.
    // After the component was removed, Blazor ignores the render request.
    private void OnDataContextPropertyChanged() => _ = InvokeAsync(RenderUnlessHandlingEvent);

    private void RenderUnlessHandlingEvent()
    {
        if (!_handlingEvent)
        {
            StateHasChanged();
            if (BlazorBindingsMetrics.IsSupported)
                CountRender("property_changed");
        }
        else if (BlazorBindingsMetrics.IsSupported)
        {
            BlazorBindingsMetrics.DataContextSuppressedRenders?.Add(1);
        }
    }

    private static void CountRender(string trigger) =>
        BlazorBindingsMetrics.DataContextRenderRequests?.Add(1, new KeyValuePair<string, object?>("trigger", trigger));

    // Same as ComponentBase's implementation (render after the handler, and again when an async handler completes),
    // plus the suppression window above.
    Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem callback, object? arg)
    {
        Task task;
        _handlingEvent = true;
        try
        {
            task = callback.InvokeAsync(arg);
        }
        finally
        {
            _handlingEvent = false;
        }

        var shouldAwaitTask = task.Status != TaskStatus.RanToCompletion && task.Status != TaskStatus.Canceled;
        StateHasChanged();
        if (BlazorBindingsMetrics.IsSupported)
            CountRender("event");
        return shouldAwaitTask ? RenderAfterAsyncHandler(task) : Task.CompletedTask;
    }

    private async Task RenderAfterAsyncHandler(Task task)
    {
        try
        {
            await task;
        }
        catch when (task.IsCanceled)
        {
            // Like ComponentBase: a canceled handler isn't an error, and there is nothing new to show.
            return;
        }

        StateHasChanged();
        if (BlazorBindingsMetrics.IsSupported)
            CountRender("async_event");
    }

    // Explicit, so a component's own @implements IDisposable doesn't hide it (it may replace it: the subscription is weak).
    void IDisposable.Dispose()
    {
        Subscribe(null);
    }
}
