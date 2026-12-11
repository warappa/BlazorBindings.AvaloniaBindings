using Avalonia.Controls;
using Avalonia.Interactivity;

namespace BlazorBindings.AvaloniaBindings.Navigation;

public partial class NavigationView : Panel
{
    private TopLevel? _topLevel;

    public NavigationView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null)
            _topLevel.BackRequested += OnBackRequested;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_topLevel is not null)
            _topLevel.BackRequested -= OnBackRequested;
        _topLevel = null;

        base.OnDetachedFromVisualTree(e);
    }

    // Raised by the platform, e.g. the Android back button. When there is nothing to go back to, the
    // event stays unhandled, so the platform's default applies (e.g. Android leaves the app).
    private void OnBackRequested(object? sender, RoutedEventArgs e)
    {
        if (e.Handled || DataContext is not AvaloniaNavigation navigation)
            return;

        e.Handled = navigation.TryGoBack(animated: true);
    }
}
