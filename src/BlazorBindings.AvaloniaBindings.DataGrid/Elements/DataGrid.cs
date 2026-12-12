namespace BlazorBindings.AvaloniaBindings.Elements;

// Columns inside <Columns> get T from the grid: <DataGrid T="Person"> needs no T on each column.
[CascadingTypeParameter(nameof(T))]
public partial class DataGrid<T>
{
    // Same two-way binding support as SelectingItemsControl: @bind-SelectedItem and @bind-SelectedIndex.
    [Parameter] public EventCallback<T?> SelectedItemChanged { get; set; }
    [Parameter] public EventCallback<int> SelectedIndexChanged { get; set; }

    protected override bool HandleAdditionalParameter(string name, object? value)
    {
        switch (name)
        {
            case nameof(SelectedItemChanged):
                void NativeControlSelectedItemChanged(object? sender, AC.SelectionChangedEventArgs e)
                {
                    var value = NativeControl.SelectedItem;
                    SelectedItem = value;
                    InvokeEventCallback(SelectedItemChanged, value is null ? default : (T)value);
                }

                // EventCallback is a struct: Blazor never passes null for it.
                SelectedItemChanged = (EventCallback<T?>)value!;
                NativeControl.SelectionChanged -= NativeControlSelectedItemChanged;
                NativeControl.SelectionChanged += NativeControlSelectedItemChanged;
                return true;

            case nameof(SelectedIndexChanged):
                void NativeControlSelectedIndexChanged(object? sender, AC.SelectionChangedEventArgs e)
                {
                    var value = NativeControl.SelectedIndex;
                    SelectedIndex = value;
                    InvokeEventCallback(SelectedIndexChanged, value);
                }

                SelectedIndexChanged = (EventCallback<int>)value!;
                NativeControl.SelectionChanged -= NativeControlSelectedIndexChanged;
                NativeControl.SelectionChanged += NativeControlSelectedIndexChanged;
                return true;
        }

        return base.HandleAdditionalParameter(name, value);
    }
}
