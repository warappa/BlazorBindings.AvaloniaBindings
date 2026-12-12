using System.ComponentModel;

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
/// The subscription to <see cref="INotifyPropertyChanged.PropertyChanged"/> is weak, like Avalonia's bindings: the
/// data context doesn't keep the component alive, so a component may implement <see cref="IDisposable"/> itself.
/// </para>
/// </remarks>
/// <typeparam name="TDataContext">The type of the data context.</typeparam>
public abstract class DataContextComponent<TDataContext> : ComponentBase, IDisposable
    where TDataContext : class
{
    private WeakPropertyChangedSubscription<DataContextComponent<TDataContext>>? _subscription;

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
    private void OnDataContextPropertyChanged() => _ = InvokeAsync(StateHasChanged);

    // Explicit, so a component's own @implements IDisposable doesn't hide it (it may replace it: the subscription is weak).
    void IDisposable.Dispose()
    {
        Subscribe(null);
    }
}
