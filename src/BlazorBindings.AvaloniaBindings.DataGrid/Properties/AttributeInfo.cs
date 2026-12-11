using Avalonia.Controls;
using BlazorBindings.AvaloniaBindings.ComponentGenerator;

[assembly: GenerateComponent(typeof(DataGrid),
    ContentProperties = new[]
    {
        nameof(DataGrid.DropLocationIndicatorTemplate),
        nameof(DataGrid.RowDetailsTemplate)
    },
    GenericProperties = new[]
    {
        nameof(DataGrid.ItemsSource),
        nameof(DataGrid.RowDetailsTemplate)
    })]
