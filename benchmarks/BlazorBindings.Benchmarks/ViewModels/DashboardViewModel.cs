using Avalonia.Media;

namespace BlazorBindings.Benchmarks.ViewModels;

/// <summary>
/// The large page's view model. Seeded data, the same for Razor and XAML and for every run: 4 items, each with 2
/// scheduled entries in 2 time slots, 1 tracked entry with 2 slots, and 12 + 12 history entries (the research dataset).
/// </summary>
public sealed class DashboardViewModel : ObservableObject
{
    private static readonly Color[] Accents = [Colors.SteelBlue, Colors.SeaGreen, Colors.IndianRed, Colors.DarkOrange];

    private IReadOnlyList<ItemViewModel> _items;
    private string _filter = "";
    private string _status = "Ready";
    private int _reloads;

    public DashboardViewModel() => _items = CreateItems();

    public string Title => "Dashboard";

    public string Filter
    {
        get => _filter;
        set => Set(ref _filter, value);
    }

    /// <summary>One header TextBlock shows it: an unrelated property change for the rest of the page.</summary>
    public string Status
    {
        get => _status;
        set => Set(ref _status, value);
    }

    public IReadOnlyList<ItemViewModel> Items
    {
        get => _items;
        private set => Set(ref _items, value);
    }

    /// <summary>A data reload: new objects with the same content.</summary>
    public void Reload()
    {
        _reloads++;
        Items = CreateItems();
    }

    public int Reloads => _reloads;

    private static IReadOnlyList<ItemViewModel> CreateItems()
    {
        var items = new List<ItemViewModel>(4);
        for (var i = 0; i < 4; i++)
        {
            var scheduled = new List<SlotViewModel>();
            for (var entry = 0; entry < 2; entry++)
            {
                scheduled.Add(new SlotViewModel("08:00", $"Entry {entry + 1}, morning", $"Note {i}.{entry}.a", entry == 0));
                scheduled.Add(new SlotViewModel("18:00", $"Entry {entry + 1}, evening", $"Note {i}.{entry}.b", false));
            }

            var tracked = new List<SlotViewModel>
            {
                new("07:30", "Tracked, first", $"Tracked {i}.a", true),
                new("19:30", "Tracked, second", $"Tracked {i}.b", false),
            };

            items.Add(new ItemViewModel(
                $"Item {i + 1}",
                i % 2 == 0 ? "On track" : "Needs attention",
                Accents[i],
                scheduled,
                tracked,
                CreateHistory(i, "A"),
                CreateHistory(i, "B")));
        }

        return items;
    }

    private static List<HistoryEntryViewModel> CreateHistory(int item, string kind)
    {
        var history = new List<HistoryEntryViewModel>(12);
        for (var day = 0; day < 12; day++)
        {
            history.Add(new HistoryEntryViewModel($"Day {day + 1}", kind, $"{(item + 1) * (day + 3) % 17 + 1} units", (day * 7 + item * 13) % 100));
        }

        return history;
    }
}
