namespace BlazorBindings.Benchmarks.ViewModels;

/// <summary>A row with an editable note: one TextBox per row, as on the dashboard of the research app.</summary>
public sealed class SlotViewModel(string time, string label, string note, bool? done) : ObservableObject
{
    private string _note = note;
    private bool? _done = done;

    public string Time { get; } = time;
    public string Label { get; } = label;

    public string Note
    {
        get => _note;
        set => Set(ref _note, value);
    }

    public bool? Done
    {
        get => _done;
        set => Set(ref _done, value);
    }
}
