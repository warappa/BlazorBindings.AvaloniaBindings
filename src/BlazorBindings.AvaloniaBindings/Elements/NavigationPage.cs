using Microsoft.AspNetCore.Components.Rendering;

namespace BlazorBindings.AvaloniaBindings.Elements;

public partial class NavigationPage
{
    /// <summary>
    /// The child content is the root page of the navigation stack. Content that is not a page is shown in a
    /// <see cref="ContentPage"/>.
    /// </summary>
    private protected override void RenderChildContent(RenderTreeBuilder builder, int sequence, RenderFragment? childContent)
    {
        RenderTreeBuilderHelper.AddContentProperty<AC.NavigationPage>(builder, sequence, childContent, SetRootPage);
    }

    private static void SetRootPage(AC.NavigationPage? navigationPage, object? content)
    {
        if (navigationPage is null || content is null)
        {
            // A navigation stack cannot be empty, so the last root page stays until a new one is rendered.
            return;
        }

        var stack = navigationPage.NavigationStack;
        if (stack.Count > 0 && ReferenceEquals(Navigation.PageWrapping.Unwrap(stack[0]), content))
        {
            return;
        }

        var page = Navigation.PageWrapping.AsPage(content);
        if (stack.Count == 0)
        {
            _ = navigationPage.PushAsync(page, null);
        }
        else
        {
            var oldRoot = stack[0];
            navigationPage.InsertPage(page, oldRoot);
            navigationPage.RemovePage(oldRoot);
        }
    }
}
