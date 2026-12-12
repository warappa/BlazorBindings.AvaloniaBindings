using System.Runtime.CompilerServices;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// Tracks which attachment component (e.g. <c>&lt;ToolTip_Attachment&gt;</c>) last set an attached property on a
/// control, so that removing an attachment clears only what it still owns. Used by generated attachment components.
/// </summary>
/// <remarks>
/// <para>
/// Needed because Blazor may add a new attachment before it removes the old one, e.g. when attachments change
/// position (an <c>@if</c>/<c>else</c>, or hot reload): the old one must not clear what the new one has just set.
/// </para>
/// <para>Experimental API, subject to change.</para>
/// </remarks>
[RequiresPreviewFeatures]
public static class AttachedPropertyOwners
{
    private static readonly ConditionalWeakTable<AvaloniaBindableObject, Dictionary<AvaloniaProperty, object>> Owners = new();

    /// <summary>Records <paramref name="owner"/> as the one that set <paramref name="property"/> on <paramref name="target"/>.</summary>
    public static void Claim(AvaloniaBindableObject target, AvaloniaProperty property, object owner)
    {
        Owners.GetOrCreateValue(target)[property] = owner;
    }

    /// <summary>
    /// Releases <paramref name="property"/> on <paramref name="target"/> if <paramref name="owner"/> owns it.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> if <paramref name="owner"/> owned the property (the caller clears it), or nobody did;
    /// <see langword="false"/> if another attachment set it since.
    /// </returns>
    public static bool Release(AvaloniaBindableObject target, AvaloniaProperty property, object owner)
    {
        if (!Owners.TryGetValue(target, out var owners) || !owners.TryGetValue(property, out var current))
            return true;

        if (!ReferenceEquals(current, owner))
            return false;

        owners.Remove(property);
        return true;
    }
}
