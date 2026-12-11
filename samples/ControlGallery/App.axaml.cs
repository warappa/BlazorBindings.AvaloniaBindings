using Avalonia;
using Avalonia.Markup.Xaml;

namespace ControlGallery;

public class App : ControlGalleryApplication
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();

#if DEBUG
        // Connects to the external AvaloniaUI Developer Tools (F12); the package is referenced in Debug only.
        this.AttachDeveloperTools();
#endif
    }
}
