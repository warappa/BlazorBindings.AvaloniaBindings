using Avalonia.Controls;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BlazorBindings.AvaloniaBindings.Navigation;

public class AvaloniaNavigation : INotifyPropertyChanged
{
    private Control? _currentPage;
    private readonly NavigationView navigationView;
    private bool _shouldAnimate;
    private bool _reverseAnimate;

    public ObservableStack<Control> ModalStack { get; internal set; } = new ObservableStack<Control>();
    public ObservableStack<Control> NavigationStack { get; internal set; } = new ObservableStack<Control>();

    public event PropertyChangedEventHandler? PropertyChanged;

    public AvaloniaNavigation(NavigationView navigationView)
    {
        this.navigationView = navigationView;
        this.navigationView.DataContext = this;
    }

    public Control? CurrentPage { get => _currentPage; private set => Raise(ref _currentPage, value); }

    public bool ShouldAnimate { get => _shouldAnimate; private set => Raise(ref _shouldAnimate, value); }

    public bool ReverseAnimate { get => _reverseAnimate; private set => Raise(ref _reverseAnimate, value); }

    private void Raise<T>(ref T target, T value, [CallerMemberName] string? propertyName = null)
    {
        if (target?.Equals(value) != true)
        {
            target = value;

            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public async Task PopAsync(bool animated)
    {
        NavigationStack.Pop();

        UpdateCurrentPage(animated, true);
    }

    public async Task PopModalAsync(bool animated)
    {
        ModalStack.TryPop(out _);
    }

    /// <summary>
    /// Goes back one step: closes the topmost modal page, otherwise pops the current page.
    /// </summary>
    /// <returns><c>false</c> if there is nothing to go back to (no modal and only the root page).</returns>
    public bool TryGoBack(bool animated)
    {
        if (ModalStack.Count > 0)
        {
            _ = PopModalAsync(animated);
            return true;
        }

        if (NavigationStack.Count > 1)
        {
            _ = PopAsync(animated);
            return true;
        }

        return false;
    }

    public async Task PopToRootAsync(bool animated)
    {
        while (NavigationStack.Count > 1)
        {
            NavigationStack.Pop();
        }

        UpdateCurrentPage(animated, true);
    }

    public async Task PushAsync(AvaloniaPage child, bool animated)
    {
        NavigationStack.Push(child);

        UpdateCurrentPage(animated, false);
    }

    public async Task PushModalAsync(AvaloniaPage child, bool animated)
    {
        ModalStack.Push(child);
    }

    public void RemovePage(AvaloniaPage child)
    {
        // Remove in place: popping and re-pushing the pages above would detach them from the
        // visual tree, which NavigationHandler treats as "page closed" and disposes them.
        if (!NavigationStack.Remove(child))
        {
            ModalStack.Remove(child);
        }

        UpdateCurrentPage(false, true);
    }

    private void UpdateCurrentPage(bool animated, bool reverse)
    {
        ShouldAnimate = animated;
        ReverseAnimate = reverse;

        NavigationStack.TryPeek(out var current);

        CurrentPage = current;
    }
}