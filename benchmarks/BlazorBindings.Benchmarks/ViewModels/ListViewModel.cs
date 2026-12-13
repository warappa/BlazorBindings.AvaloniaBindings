namespace BlazorBindings.Benchmarks.ViewModels;

/// <summary>The scaling list (Blazor's render-list benchmark: 10, 100, 1000 rows).</summary>
public sealed class ListViewModel : ObservableObject
{
    private IReadOnlyList<ListRow> _rows = [];
    private ListMode _mode;

    public IReadOnlyList<ListRow> Rows
    {
        get => _rows;
        set => Set(ref _rows, value);
    }

    public ListMode Mode
    {
        get => _mode;
        set => Set(ref _mode, value);
    }

    public static IReadOnlyList<ListRow> CreateRows(int count) =>
        Enumerable.Range(0, count).Select(i => new ListRow(i, $"Row {i}", $"{i * 37 % 1000}")).ToArray();

    /// <summary>The same rows, rotated by one: every row moves.</summary>
    public void Rotate() => Rows = [.. Rows.Skip(1), Rows[0]];

    /// <summary>The same rows in reverse order (a sort toggle): almost every row moves.</summary>
    public void Reverse() => Rows = [.. Rows.Reverse()];
}
