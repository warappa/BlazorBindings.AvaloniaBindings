using System.ComponentModel;
using Avalonia;
using Avalonia.Styling;

namespace XamlHosting.ViewModels;

public class MainWindowViewModel : ViewModelBase
{
    private PageViewModel _currentPage;

    public MainWindowViewModel()
    {
        Pages = [Todos, new AboutViewModel()];
        _currentPage = Todos;
        Todos.PropertyChanged += OnTodosPropertyChanged;

        // Also when the theme changes elsewhere, e.g. the OS theme while it is followed (RequestedThemeVariant="Default").
        if (Application.Current is { } app)
            app.ActualThemeVariantChanged += (_, _) => OnPropertyChanged(nameof(IsDarkTheme));
    }

    public TodoListViewModel Todos { get; } = new();

    public IReadOnlyList<PageViewModel> Pages { get; }

    public PageViewModel CurrentPage
    {
        get => _currentPage;
        set
        {
            if (SetProperty(ref _currentPage, value))
                OnPropertyChanged(nameof(StatusText));
        }
    }

    /// <summary>The app's theme variant; a real app would keep this in a settings or theme service.</summary>
    public bool IsDarkTheme
    {
        get => Application.Current?.ActualThemeVariant == ThemeVariant.Dark;
        set
        {
            if (Application.Current is not { } app || value == IsDarkTheme)
                return;

            app.RequestedThemeVariant = value ? ThemeVariant.Dark : ThemeVariant.Light;
        }
    }

    public string StatusText => $"{CurrentPage.Title} · {Todos.OpenCount} open todo(s)";

    private void OnTodosPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TodoListViewModel.OpenCount))
            OnPropertyChanged(nameof(StatusText));
    }
}
