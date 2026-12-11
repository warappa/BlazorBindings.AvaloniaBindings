using Avalonia.Themes.Fluent;
using BlazorBindings.AvaloniaBindings;

namespace BlazorBindings.TrimmingTests;

/// <summary>Headless application with a classic desktop lifetime: components render into its main window.</summary>
public sealed class SmokeApplication : BlazorBindingsApplication
{
    public SmokeApplication()
    {
        Styles.Add(new FluentTheme());
    }
}
