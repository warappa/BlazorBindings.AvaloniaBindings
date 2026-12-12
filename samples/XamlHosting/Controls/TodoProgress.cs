using Avalonia;
using Avalonia.Controls.Primitives;

namespace XamlHosting.Controls;

/// <summary>
/// The app's own control, a plain Avalonia control: a progress bar with a "2 of 4 done" caption. Its look is a
/// ControlTheme in App.axaml. Razor views use it through a generated wrapper (Properties/BlazorWrappers.cs).
/// </summary>
public class TodoProgress : TemplatedControl
{
    public static readonly StyledProperty<int> DoneProperty =
        AvaloniaProperty.Register<TodoProgress, int>(nameof(Done));

    public static readonly StyledProperty<int> TotalProperty =
        AvaloniaProperty.Register<TodoProgress, int>(nameof(Total));

    public static readonly DirectProperty<TodoProgress, string> CaptionProperty =
        AvaloniaProperty.RegisterDirect<TodoProgress, string>(nameof(Caption), o => o.Caption);

    public static readonly DirectProperty<TodoProgress, double> FractionProperty =
        AvaloniaProperty.RegisterDirect<TodoProgress, double>(nameof(Fraction), o => o.Fraction);

    private string _caption = "0 of 0 done";
    private double _fraction;

    /// <summary>The number of finished items.</summary>
    public int Done
    {
        get => GetValue(DoneProperty);
        set => SetValue(DoneProperty, value);
    }

    /// <summary>The number of all items.</summary>
    public int Total
    {
        get => GetValue(TotalProperty);
        set => SetValue(TotalProperty, value);
    }

    /// <summary>The text under the bar, e.g. "2 of 4 done".</summary>
    public string Caption
    {
        get => _caption;
        private set => SetAndRaise(CaptionProperty, ref _caption, value);
    }

    /// <summary>Done / Total from 0 to 1; 0 without items (a 0..0 progress bar would show as full).</summary>
    public double Fraction
    {
        get => _fraction;
        private set => SetAndRaise(FractionProperty, ref _fraction, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == DoneProperty || change.Property == TotalProperty)
        {
            Caption = $"{Done} of {Total} done";
            Fraction = Total > 0 ? Math.Clamp((double)Done / Total, 0, 1) : 0;
        }
    }
}
