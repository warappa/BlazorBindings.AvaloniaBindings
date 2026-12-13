using Avalonia.Media;

namespace BlazorBindings.Benchmarks.ViewModels;

/// <summary>One card of the dashboard: scheduled and tracked slots, two history lists.</summary>
public sealed class ItemViewModel(
    string name,
    string status,
    Color accent,
    IReadOnlyList<SlotViewModel> scheduled,
    IReadOnlyList<SlotViewModel> tracked,
    IReadOnlyList<HistoryEntryViewModel> historyA,
    IReadOnlyList<HistoryEntryViewModel> historyB) : ObservableObject
{
    public string Name { get; } = name;
    public string Status { get; } = status;
    public IReadOnlyList<SlotViewModel> Scheduled { get; } = scheduled;
    public IReadOnlyList<SlotViewModel> Tracked { get; } = tracked;
    public IReadOnlyList<HistoryEntryViewModel> HistoryA { get; } = historyA;
    public IReadOnlyList<HistoryEntryViewModel> HistoryB { get; } = historyB;

    /// <summary>
    /// A new brush per call, as view models often do. A XAML binding calls this getter only when PropertyChanged
    /// fires, a Razor render every time: the library has to absorb that (value comparison of parameters).
    /// </summary>
    public IBrush AccentBrush => new SolidColorBrush(accent);
}
