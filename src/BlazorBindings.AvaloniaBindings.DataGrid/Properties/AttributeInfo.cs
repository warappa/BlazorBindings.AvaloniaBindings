using Avalonia.Controls;
using BlazorBindings.AvaloniaBindings.ComponentGenerator;

[assembly: GenerateComponent(typeof(DataGrid),
    ContentProperties = new[]
    {
        nameof(DataGrid.Columns),
        nameof(DataGrid.DropLocationIndicatorTemplate),
        nameof(DataGrid.RowDetailsTemplate)
    },
    GenericProperties = new[]
    {
        nameof(DataGrid.ItemsSource),
        nameof(DataGrid.RowDetailsTemplate)
    })]

// Columns are generic in the row type T: <DataGrid T="..."> passes T on to them (CascadingTypeParameter, see DataGrid.cs).
[assembly: GenerateComponent(typeof(DataGridColumn), IsGeneric = true,
    ContentProperties = new[] { nameof(DataGridColumn.HeaderTemplate) })]
[assembly: GenerateComponent(typeof(DataGridBoundColumn))]
[assembly: GenerateComponent(typeof(DataGridTextColumn))]
[assembly: GenerateComponent(typeof(DataGridCheckBoxColumn))]
[assembly: GenerateComponent(typeof(DataGridTemplateColumn),
    ContentProperties = new[]
    {
        nameof(DataGridTemplateColumn.CellTemplate),
        nameof(DataGridTemplateColumn.CellEditingTemplate)
    },
    GenericProperties = new[]
    {
        nameof(DataGridTemplateColumn.CellTemplate),
        nameof(DataGridTemplateColumn.CellEditingTemplate)
    })]
