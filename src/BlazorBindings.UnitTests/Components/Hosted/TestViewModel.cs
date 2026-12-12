using System.ComponentModel;

namespace BlazorBindings.UnitTests.Components.Hosted;

public class TestViewModel : INotifyPropertyChanged
{
    private string _title;

    public TestViewModel(string title)
    {
        _title = title;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool HasSubscribers => PropertyChanged is not null;

    public string Title
    {
        get => _title;
        set
        {
            _title = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
        }
    }
}
