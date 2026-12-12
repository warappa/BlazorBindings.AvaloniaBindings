using Avalonia.Controls;

namespace BlazorBindings.AvaloniaBindings.Elements;

public partial class StyledElement
{
    protected override bool HandleAdditionalParameter(string name, object? value)
    {
        if (name == "class")
        {
            ApplyClasses(NativeControl.Classes, Classes.Parse((string?)value ?? string.Empty));
            return true;
        }

        return base.HandleAdditionalParameter(name, value);
    }

    // Applies only the difference. A parent's re-render passes `class` again even when it is unchanged, and
    // Classes.Replace removes every class before adding them back: the style system reacts to each step, so the
    // control briefly loses its class styles and a style-set transition (e.g. a BrushTransition on Background)
    // animates through the unstyled value - a visible flash. Adding before removing also keeps a changed class
    // set from passing through an empty state.
    private static void ApplyClasses(global::Avalonia.Controls.Classes target, IList<string> wanted)
    {
        var current = target.Where(c => !c.StartsWith(':')).ToList();

        var toAdd = wanted.Except(current).ToList();
        if (toAdd.Count > 0)
            target.AddRange(toAdd);

        var toRemove = current.Except(wanted).ToList();
        if (toRemove.Count > 0)
            target.RemoveAll(toRemove);
    }
}
