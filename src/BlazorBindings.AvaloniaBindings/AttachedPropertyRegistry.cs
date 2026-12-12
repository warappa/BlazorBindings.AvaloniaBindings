// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using System.Globalization;

namespace BlazorBindings.AvaloniaBindings;

/// <remarks>Experimental API, subject to change.</remarks>
[RequiresPreviewFeatures]
public static class AttachedPropertyRegistry
{
    internal static readonly Dictionary<string, Action<AvaloniaBindableObject, object?>> AttachedPropertyHandlers = new();

    public static void RegisterAttachedPropertyHandler(string propertyName, Action<AvaloniaBindableObject, object?> handler)
    {
        AttachedPropertyHandlers[propertyName] = handler;
    }

    /// <summary>
    /// Converts a value given for an attached property (e.g. <c>DockPanel.Dock="Left"</c> or
    /// <c>Attached="@((Button b) =&gt; b.ToolTip_Tip(control))"</c>) to the attached property's type.
    /// </summary>
    /// <remarks>
    /// A value of the target type (including subtypes and interface implementations) is used as is. Strings are
    /// parsed with the invariant culture, like in XAML; enum names are case-insensitive.
    /// </remarks>
    /// <exception cref="InvalidCastException">The value can't be converted, e.g. null for a non-nullable value type.</exception>
    public static T ConvertValue<T>(object? value)
    {
        if (value is T typedValue)
            return typedValue;

        if (value is null && default(T) is null)
            return default!; // null for reference types and Nullable<T>

        var targetType = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        if (value is string text && targetType.IsEnum)
            return (T)Enum.Parse(targetType, text, ignoreCase: true);

        // Not null: value is not null here (null was handled above, or ChangeType throws for a value type).
        return (T)Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture)!;
    }
}
