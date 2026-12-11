using System.Diagnostics.CodeAnalysis;

namespace BlazorBindings.AvaloniaBindings.Extensions;

public static class ObjectExtensions
{
    /// <summary>
    /// Casts <paramref name="obj"/> to <typeparamref name="T"/>; <c>null</c> stays <c>null</c> for reference types.
    /// </summary>
    [return: NotNullIfNotNull(nameof(obj))]
    public static T? Cast<T>(this object? obj)
    {
        if (obj is null && !typeof(T).IsValueType)
            return default;

        if (obj is T tObj)
            return tObj;

        throw new InvalidCastException($"{typeof(T).FullName} instance expected, but {obj?.GetType().FullName ?? "null"} found.");
    }
}
