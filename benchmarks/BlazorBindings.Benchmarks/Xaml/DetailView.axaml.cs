using Avalonia.Controls;
using BlazorBindings.Benchmarks.Harness;

namespace BlazorBindings.Benchmarks.Xaml;

public partial class DetailView : UserControl
{
    public DetailView()
    {
        InitializeComponent();
        for (var row = 0; row < 20; row++)
        {
            var value = new TextBlock { Text = $"Value {row * 7 % 13}" };
            Grid.SetColumn(value, 1);
            Rows.Children.Add(new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("120,*"),
                ColumnSpacing = 8,
                Children = { new TextBlock { Text = $"Field {row + 1}" }, value },
            });
        }

        Rows.Children.Add(new Button { Content = "Back" });
        LeakTracker.Track("xaml.detail.view", this);
    }
}
