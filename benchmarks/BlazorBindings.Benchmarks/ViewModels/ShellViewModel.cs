namespace BlazorBindings.Benchmarks.ViewModels;

/// <summary>The shell of one variant (Razor or XAML). Each variant has its own view models: no notifications cross over.</summary>
public sealed class ShellViewModel : ObservableObject
{
    private ShellPage _page = ShellPage.Detail;

    public DashboardViewModel Dashboard { get; } = new();
    public FormViewModel Form { get; } = new();
    public ListViewModel List { get; } = new();

    public ShellPage Page
    {
        get => _page;
        set => Set(ref _page, value);
    }
}
