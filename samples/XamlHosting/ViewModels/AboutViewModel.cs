namespace XamlHosting.ViewModels;

public class AboutViewModel : PageViewModel
{
    public override string Title => "About (XAML)";

    public string Text =>
        "This page is a plain XAML view. The Todos page is a Blazor component rendered by a BlazorHost, and so is " +
        "the status bar at the bottom of the window. All of them bind to ordinary view models.";
}
