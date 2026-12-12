using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using BlazorBindings.AvaloniaBindings;
using XamlHosting.ViewModels;
using XamlHosting.Views;

namespace XamlHosting;

// A BlazorBindingsApplication without a ComponentType renders no root component: the main window is plain XAML, and
// Blazor components appear only where a BlazorHost is.
public partial class App : BlazorBindingsApplication
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow { DataContext = new MainWindowViewModel() };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
