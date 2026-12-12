using Avalonia;
using Avalonia.Controls;

namespace XamlHosting.Controls;

/// <summary>
/// Shown instead of an empty list. A XAML control (EmptyState.axaml) of the app; Razor views use it through a
/// generated wrapper, like the code-only <see cref="TodoProgress"/>.
/// </summary>
public partial class EmptyState : UserControl
{
    public static readonly StyledProperty<string?> MessageProperty =
        AvaloniaProperty.Register<EmptyState, string?>(nameof(Message));

    public static readonly StyledProperty<string?> HintProperty =
        AvaloniaProperty.Register<EmptyState, string?>(nameof(Hint));

    public EmptyState()
    {
        InitializeComponent();
    }

    /// <summary>The main line, e.g. "All done".</summary>
    public string? Message
    {
        get => GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    /// <summary>A smaller second line.</summary>
    public string? Hint
    {
        get => GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }
}
