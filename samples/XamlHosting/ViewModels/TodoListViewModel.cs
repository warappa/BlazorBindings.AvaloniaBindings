using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace XamlHosting.ViewModels;

public class TodoListViewModel : PageViewModel
{
    private string _newTitle = "";

    public TodoListViewModel()
    {
        AddCommand = new RelayCommand(Add, () => !string.IsNullOrWhiteSpace(NewTitle));
        ClearDoneCommand = new RelayCommand(ClearDone);
        Items.CollectionChanged += OnItemsChanged;

        Items.Add(new TodoItemViewModel("Try BlazorHost"));
        Items.Add(new TodoItemViewModel("Port one view to Razor") { IsDone = true });
        Items.Add(new TodoItemViewModel("Keep the view models"));
    }

    public override string Title => "Todos (Blazor)";

    public ObservableCollection<TodoItemViewModel> Items { get; } = [];

    public int OpenCount => Items.Count(item => !item.IsDone);

    public string NewTitle
    {
        get => _newTitle;
        set
        {
            if (SetProperty(ref _newTitle, value))
                AddCommand.RaiseCanExecuteChanged();
        }
    }

    public RelayCommand AddCommand { get; }

    public RelayCommand ClearDoneCommand { get; }

    private void Add()
    {
        Items.Add(new TodoItemViewModel(NewTitle.Trim()));
        NewTitle = "";
    }

    private void ClearDone()
    {
        foreach (var item in Items.Where(item => item.IsDone).ToList())
            Items.Remove(item);
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (TodoItemViewModel item in e.OldItems ?? Array.Empty<TodoItemViewModel>())
            item.PropertyChanged -= OnItemPropertyChanged;
        foreach (TodoItemViewModel item in e.NewItems ?? Array.Empty<TodoItemViewModel>())
            item.PropertyChanged += OnItemPropertyChanged;

        OnPropertyChanged(nameof(OpenCount));
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TodoItemViewModel.IsDone))
            OnPropertyChanged(nameof(OpenCount));
    }
}
