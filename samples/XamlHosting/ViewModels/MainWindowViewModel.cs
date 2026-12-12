using System.ComponentModel;

namespace XamlHosting.ViewModels;

public class MainWindowViewModel : ViewModelBase
{
    private PageViewModel _currentPage;

    public MainWindowViewModel()
    {
        Pages = [Todos, new AboutViewModel()];
        _currentPage = Todos;
        Todos.PropertyChanged += OnTodosPropertyChanged;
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

    public string StatusText => $"{CurrentPage.Title} · {Todos.OpenCount} open todo(s)";

    private void OnTodosPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TodoListViewModel.OpenCount))
            OnPropertyChanged(nameof(StatusText));
    }
}
