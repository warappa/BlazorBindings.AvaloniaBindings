namespace XamlHosting.ViewModels;

public class TodoItemViewModel(string title) : ViewModelBase
{
    private bool _isDone;

    public string Title { get; } = title;

    public bool IsDone
    {
        get => _isDone;
        set => SetProperty(ref _isDone, value);
    }
}
