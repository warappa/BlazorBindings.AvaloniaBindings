using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using BlazorBindings.AvaloniaBindings;

namespace BlazorBindings.Benchmarks;

/// <summary>The Fluent theme plus the two classes the pages use, for both variants.</summary>
public sealed class BenchmarkApplication : BlazorBindingsApplication
{
    public BenchmarkApplication()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new Style(x => x.OfType<Border>().Class("card"))
        {
            Setters = { new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(0xF7, 0xF7, 0xF9))) },
        });
        Styles.Add(new Style(x => x.OfType<TextBlock>().Class("section"))
        {
            Setters = { new Setter(TextBlock.FontWeightProperty, FontWeight.Bold), new Setter(Avalonia.Visual.OpacityProperty, 0.8) },
        });
    }
}
