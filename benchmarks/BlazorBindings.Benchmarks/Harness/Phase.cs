namespace BlazorBindings.Benchmarks.Harness;

/// <summary>Where a sample's time went. Times are exclusive: a phase that runs inside another is not counted twice.</summary>
public enum Phase
{
    /// <summary>Blazor: rendering components and diffing render trees (Blazor's render_diff minus the apply step).</summary>
    Blazor,

    /// <summary>This library: applying a render batch to the native controls.</summary>
    Apply,

    /// <summary>Avalonia: layout measure pass.</summary>
    Measure,

    /// <summary>Avalonia: layout arrange pass.</summary>
    Arrange,

    /// <summary>Avalonia: recording the render of the UI thread and the compositor update and render (Skia drawing).</summary>
    Render,

    /// <summary>Avalonia: input processing.</summary>
    Input,

    /// <summary>The rest: dispatcher, bindings, event handlers outside Blazor's batches, the action itself.</summary>
    Other,
}
