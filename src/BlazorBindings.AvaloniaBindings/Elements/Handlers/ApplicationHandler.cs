using Avalonia.Controls.ApplicationLifetimes;

namespace BlazorBindings.AvaloniaBindings.Elements.Handlers;

internal class ApplicationHandler : IContainerElementHandler
{
    private readonly global::Avalonia.Application _application;

    public ApplicationHandler(global::Avalonia.Application application)
    {
        _application = application;
    }

    public void AddChild(object? child, int physicalSiblingIndex)
    {
        // A root page is hosted like Avalonia does it: the host forwards the system back button into the page tree
        // (e.g. to the innermost active NavigationPage) and applies safe-area insets.
        if (child is AC.Page page)
        {
            child = new AC.PageNavigationHost { Page = page };
        }

        if (_application.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime classic)
        {
            if (child is AC.Window w)
            {
                classic.MainWindow = w;
            }
            else
            {
                classic.MainWindow ??= new AC.Window();
                classic.MainWindow.Content = child;
            }
        }
        else if (_application.ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            single.MainView = child.Cast<AC.Control>();
        }
        else if (_application is ITestApplication testApplication)
        {
            var window = testApplication.Window ?? throw new InvalidOperationException("The test application has no window.");
            window.Content = child;
        }
        else
        {
            throw new NotSupportedException($"Application lifetime '{_application.ApplicationLifetime?.GetType().FullName}' is not supported");
        }
    }

    public void RemoveChild(object? child, int physicalSiblingIndex)
    {
        // It is not allowed to have no MainPage.
    }

    public object TargetElement => _application;
}
