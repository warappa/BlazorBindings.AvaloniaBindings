using Avalonia.Controls;
using BlazorBindings.Benchmarks.Harness;

namespace BlazorBindings.Benchmarks.Xaml;

public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
        LeakTracker.Track("xaml.dashboard.view", this);
    }
}
