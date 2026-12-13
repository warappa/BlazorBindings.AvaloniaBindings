using Avalonia.Controls;
using BlazorBindings.Benchmarks.ViewModels;

namespace BlazorBindings.Benchmarks.Harness;

/// <summary>One implementation of the pages: Razor (this library) or XAML (the twin), each in its own window.</summary>
public interface IVariant
{
    string Name { get; }

    ShellViewModel Shell { get; }

    Window Window { get; }

    bool Supports(ShellPage page);

    /// <summary>Shows the page, built anew unless it is already shown; the caller settles.</summary>
    void ShowPage(ShellPage page);

    /// <summary>Pushes the detail page onto the navigation page, without animation, and waits for it.</summary>
    void PushDetail();

    void PopDetail();
}
