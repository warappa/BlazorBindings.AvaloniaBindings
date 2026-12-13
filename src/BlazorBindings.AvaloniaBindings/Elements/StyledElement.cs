using Avalonia.Controls;

namespace BlazorBindings.AvaloniaBindings.Elements;

public partial class StyledElement
{
    // The class attribute last applied: a parent's re-render passes it again even when it is unchanged.
    private string? _appliedClass;

    protected override bool HandleAdditionalParameter(string name, object? value)
    {
        if (name == "class")
        {
            var classes = (string?)value ?? string.Empty;
            if (classes != _appliedClass)
            {
                _appliedClass = classes;
                ApplyClasses(NativeControl.Classes, Classes.Parse(classes));
            }

            return true;
        }

        return base.HandleAdditionalParameter(name, value);
    }

    // Applies only the difference. Classes.Replace removes every class before adding them back: the style system
    // reacts to each step, so the control briefly loses its class styles and a style-set transition (e.g. a
    // BrushTransition on Background) animates through the unstyled value - a visible flash. Adding before removing
    // also keeps a changed class set from passing through an empty state. Pseudo-classes (":pointerover") belong to
    // the control and are kept.
    private static void ApplyClasses(global::Avalonia.Controls.Classes target, IList<string> wanted)
    {
        List<string>? toAdd = null;
        foreach (var name in wanted)
        {
            if (!target.Contains(name))
                (toAdd ??= []).Add(name);
        }

        if (toAdd is not null)
            target.AddRange(toAdd);

        List<string>? toRemove = null;
        foreach (var name in target)
        {
            if (!name.StartsWith(':') && !wanted.Contains(name))
                (toRemove ??= []).Add(name);
        }

        if (toRemove is not null)
            target.RemoveAll(toRemove);
    }
}
