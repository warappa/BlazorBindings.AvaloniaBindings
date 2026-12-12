using System.ComponentModel;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// Subscribes to <see cref="INotifyPropertyChanged.PropertyChanged"/> without the source keeping the target alive
/// (like Avalonia's bindings do): the source references only this small subscription object, which references the
/// target weakly. If the target is collected without disposing the subscription, the next event unsubscribes it.
/// </summary>
/// <typeparam name="TTarget">The type of the object that is notified.</typeparam>
internal sealed class WeakPropertyChangedSubscription<TTarget> : IDisposable
    where TTarget : class
{
    private readonly INotifyPropertyChanged _source;
    private readonly WeakReference<TTarget> _target;
    private readonly Action<TTarget> _onChanged;

    /// <param name="source">The object whose <see cref="INotifyPropertyChanged.PropertyChanged"/> is observed.</param>
    /// <param name="target">The object to notify, referenced weakly.</param>
    /// <param name="onChanged">
    /// Called with the target on each event. Must not capture the target (use a <see langword="static"/> lambda),
    /// or the source would keep it alive after all.
    /// </param>
    public WeakPropertyChangedSubscription(INotifyPropertyChanged source, TTarget target, Action<TTarget> onChanged)
    {
        _source = source;
        _target = new WeakReference<TTarget>(target);
        _onChanged = onChanged;
        _source.PropertyChanged += OnPropertyChanged;
    }

    public INotifyPropertyChanged Source => _source;

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_target.TryGetTarget(out var target))
            _onChanged(target);
        else
            Dispose();
    }

    public void Dispose() => _source.PropertyChanged -= OnPropertyChanged;
}
