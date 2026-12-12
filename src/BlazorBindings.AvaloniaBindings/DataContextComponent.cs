using System.ComponentModel;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// A component with a typed <see cref="DataContext"/> (e.g. a view model), like an Avalonia view with
/// <c>x:DataType</c>: it re-renders when the data context raises <see cref="INotifyPropertyChanged.PropertyChanged"/>.
/// </summary>
/// <remarks>
/// <para>
/// A <see cref="BlazorHost"/> passes its (inherited) Avalonia <c>DataContext</c> into this parameter. Inside Razor,
/// pass it like any parameter: <c>&lt;SupplyRow DataContext="context" /&gt;</c>.
/// </para>
/// <para>
/// To release resources, override <see cref="Dispose(bool)"/> and call the base method; don't re-implement
/// <see cref="IDisposable"/> (<c>@implements IDisposable</c>), which would skip unsubscribing.
/// </para>
/// </remarks>
/// <typeparam name="TDataContext">The type of the data context.</typeparam>
public abstract class DataContextComponent<TDataContext> : ComponentBase, IDisposable
    where TDataContext : class
{
    private INotifyPropertyChanged? _subscribed;

    /// <summary>The data context, e.g. a view model.</summary>
    // Required: a BlazorHost only renders the component once it has a data context, and Razor reports a missing
    // EditorRequired parameter.
    [Parameter, EditorRequired] public TDataContext DataContext { get; set; } = default!;

    public override Task SetParametersAsync(ParameterView parameters)
    {
        parameters.SetParameterProperties(this);
        Subscribe(DataContext as INotifyPropertyChanged);
        return base.SetParametersAsync(ParameterView.Empty);
    }

    private void Subscribe(INotifyPropertyChanged? dataContext)
    {
        if (ReferenceEquals(dataContext, _subscribed))
            return;

        if (_subscribed is not null)
            _subscribed.PropertyChanged -= OnDataContextPropertyChanged;

        _subscribed = dataContext;

        if (_subscribed is not null)
            _subscribed.PropertyChanged += OnDataContextPropertyChanged;
    }

    // View models may raise PropertyChanged from any thread: InvokeAsync re-renders on the renderer's dispatcher.
    private void OnDataContextPropertyChanged(object? sender, PropertyChangedEventArgs e) => _ = InvokeAsync(StateHasChanged);

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Unsubscribes from the data context. Override to release resources of your own.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
            Subscribe(null);
    }
}
