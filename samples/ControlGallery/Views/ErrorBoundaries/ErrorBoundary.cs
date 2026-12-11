using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace ControlGallery.Views.ErrorBoundaries;

public class ErrorBoundary : ErrorBoundaryBase
{
    protected override Task OnErrorAsync(Exception exception)
    {
        // Log the exception somewhere.
        return Task.CompletedTask;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (CurrentException is not null)
        {
            ErrorContent?.Invoke(CurrentException).Invoke(builder);
        }
        else
        {
            ChildContent?.Invoke(builder);
        }
    }
}
