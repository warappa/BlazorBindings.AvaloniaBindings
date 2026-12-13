namespace BlazorBindings.Benchmarks.ViewModels;

/// <summary>How the list page renders its rows (Blazor's grid benchmark: the same content at different granularity).</summary>
public enum ListMode
{
    /// <summary>Rows written inline in the page's markup.</summary>
    Inline,

    /// <summary>One component per row.</summary>
    Components,

    /// <summary>Inline rows with <c>@key</c>.</summary>
    Keyed,
}
