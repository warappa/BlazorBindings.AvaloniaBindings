// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Avalonia.Media;

namespace BlazorBindings.AvaloniaBindings.Elements;

public static partial class AttributeHelper
{
    /// <summary>
    /// Helper method to deserialize <see cref="Color" /> objects.
    /// A string can be hex (<c>#RGB</c>, <c>#ARGB</c>, <c>#RRGGBB</c>, <c>#AARRGGBB</c>; the <c>#</c> is optional),
    /// a named color (<c>Red</c>) or <c>rgb()</c>/<c>hsl()</c>/<c>hsv()</c>, like in XAML; anything else is <c>default</c>.
    /// </summary>
    public static Color GetColor(object obj)
    {
        return obj switch
        {
            null => default(Color),
            Color color => color,
            string colorAsString => ParseColor(colorAsString),
            _ => throw new ArgumentException("Cannot convert parameter to Color.", nameof(obj))
        };
    }

    private static Color ParseColor(string value)
    {
        var trimmed = value.Trim();

        // Hex first, with an optional '#' (what ColorToHexConverter from Avalonia.Controls.ColorPicker accepted,
        // which this used before: the core library should not depend on the ColorPicker package).
        if (trimmed.Length > 0 && trimmed[0] != '#' && Color.TryParse("#" + trimmed, out var hexColor))
            return hexColor;

        return Color.TryParse(trimmed, out var color) ? color : default;
    }
}
