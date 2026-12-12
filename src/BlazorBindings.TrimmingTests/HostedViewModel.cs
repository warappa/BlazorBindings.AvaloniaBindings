using System.ComponentModel;

namespace BlazorBindings.TrimmingTests;

public class HostedViewModel : INotifyPropertyChanged
{
    private string _title = "initial";

    public event PropertyChangedEventHandler? PropertyChanged;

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
