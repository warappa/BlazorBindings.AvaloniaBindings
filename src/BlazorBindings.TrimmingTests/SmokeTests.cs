using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Threading;
using BlazorBindings.AvaloniaBindings;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorBindings.TrimmingTests;

internal static class SmokeTests
{
    private static int _failures;

    public static async Task<int> RunAsync(SmokeApplication app, IClassicDesktopStyleApplicationLifetime lifetime)
    {
        var renderer = app.ServiceProvider.GetRequiredService<AvaloniaBlazorBindingsRenderer>();

        await ControlsAsync(app, lifetime, renderer);
        await NavigationAsync(app, lifetime, renderer);
        await HostAsync(lifetime);

        Console.WriteLine(_failures == 0 ? "PASS" : $"FAIL ({_failures} check(s) failed)");
        return _failures == 0 ? 0 : 1;
    }

    private static async Task ControlsAsync(SmokeApplication app, IClassicDesktopStyleApplicationLifetime lifetime, AvaloniaBlazorBindingsRenderer renderer)
    {
        await renderer.AddComponent<ControlsRoot>(app);
        var window = ShowMainWindow(lifetime);
        var root = window?.Content as Control;
        Check(root is StackPanel, "ControlsRoot renders a StackPanel");
        if (root is null)
            return;

        Check(Text(root, "clicks") == "Clicks: 0", "initial parameter value");
        root.GetLogicalDescendants().OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Settle();
        Check(Text(root, "clicks") == "Clicks: 1", "OnClick event callback re-renders");

        var items = root.GetLogicalDescendants().OfType<ItemsControl>().Single();
        items.UpdateLayout();
        var itemTexts = items.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        Check(itemTexts.SequenceEqual(["Item A", "Item B", "Item C"]), $"ItemTemplate renders items (got: {string.Join(", ", itemTexts)})");
        Check(items.ItemsPanelRoot is WrapPanel, $"ItemsPanel template builds the panel (got: {items.ItemsPanelRoot?.GetType().Name ?? "nothing"})");

        // Control template content lives in the visual tree only, and must follow the owner's re-renders.
        var templated = Find<ContentControl>(root, "templated-owner")!;
        templated.UpdateLayout();
        var templatedText = templated.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(t => Equals(t.Tag, "templated"))?.Text;
        Check(templatedText == "Templated 1", $"control Template renders and re-renders with its owner (got: {templatedText ?? "nothing"})");

        var attached = Find<TextBlock>(root, "attached");
        Check(attached is not null && Canvas.GetLeft(attached) == 22, "Attached sets an attached property");

        var docked = Find<TextBlock>(root, "docked");
        Check(docked is not null && DockPanel.GetDock(docked) == Dock.Right, "attached property attribute converts a string to an enum");

        // Parsed by Avalonia at runtime: a named color, for one, is looked up in Avalonia's KnownColors.
        var stringForms = Find<Grid>(root, "string-forms");
        var background = (stringForms?.Background as ISolidColorBrush)?.Color;
        Check(stringForms is not null
            && stringForms.Margin == new Avalonia.Thickness(8, 4)
            && background == Colors.CornflowerBlue
            && stringForms.ColumnDefinitions.Count == 3
            && stringForms.RenderTransform is not null
            && stringForms.Cursor is not null,
            $"string forms of value parameters are parsed (background: {background?.ToString() ?? "nothing"})");

        var textBox = root.GetLogicalDescendants().OfType<TextBox>().Single();
        Check(textBox.Text == "initial", "@bind-Text writes to the control");
        textBox.Text = "typed";
        await Settle();
        Check(Text(root, "bound") == "Bound: typed", "@bind-Text reads back from the control");
    }

    private static async Task NavigationAsync(SmokeApplication app, IClassicDesktopStyleApplicationLifetime lifetime, AvaloniaBlazorBindingsRenderer renderer)
    {
        await renderer.AddComponent<NavigationRoot>(app);
        await Settle();
        var navigation = app.ServiceProvider.GetRequiredService<BlazorBindings.AvaloniaBindings.INavigation>();

        await navigation.NavigateToAsync("/details/42", animated: false);
        await Settle();

        ShowMainWindow(lifetime);
        var page = app.Navigation.NavigationStack.LastOrDefault();
        // The page is the component's root control: here the TextBlock itself.
        var details = page is TextBlock { Tag: "details" } self ? self : page is null ? null : Find<TextBlock>(page, "details");
        Check(details?.Text == "Details 42", $"URI navigation finds a route-only page and parses its parameter (got: {details?.Text ?? "nothing"})");
    }

    private static async Task HostAsync(IClassicDesktopStyleApplicationLifetime lifetime)
    {
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedRoot),
            Parameters = new Dictionary<string, object?> { [nameof(HostedRoot.Value)] = 7 },
        };
        var window = ShowMainWindow(lifetime);
        if (window is null)
            return;

        window.Content = new StackPanel { Children = { host } };
        await Settle();

        var hosted = host.Children.OfType<TextBlock>().FirstOrDefault();
        Check(hosted?.Text == "Hosted 7", $"BlazorHost renders a component with parameters inside native controls (got: {hosted?.Text ?? "nothing"})");

        var viewModel = new HostedViewModel();
        var viewModelHost = new BlazorHost { ComponentType = typeof(HostedViewModelView) };
        window.Content = new ContentControl { DataContext = viewModel, Content = viewModelHost };
        await Settle();
        viewModel.Title = "changed";
        await Settle();

        var title = viewModelHost.Children.OfType<TextBlock>().FirstOrDefault();
        Check(title?.Text == "changed", $"BlazorHost passes its DataContext, DataContextComponent re-renders on PropertyChanged (got: {title?.Text ?? "nothing"})");
    }

    /// <summary>The window the renderer put the root component into; shown so templates materialize.</summary>
    private static Window? ShowMainWindow(IClassicDesktopStyleApplicationLifetime lifetime)
    {
        var window = lifetime.MainWindow;
        Check(window is not null, "the root component is rendered into the main window");
        window?.Show();
        window?.UpdateLayout();
        return window;
    }

    private static T? Find<T>(Control root, string tag) where T : Control =>
        root.GetLogicalDescendants().OfType<T>().FirstOrDefault(c => Equals(c.Tag, tag));

    private static string? Text(Control root, string tag) => Find<TextBlock>(root, tag)?.Text;

    /// <summary>Lets queued renders and bindings run.</summary>
    private static async Task Settle()
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
    }

    private static void Check(bool condition, string description)
    {
        Console.WriteLine($"{(condition ? "ok  " : "FAIL")} {description}");
        if (!condition)
            _failures++;
    }
}
