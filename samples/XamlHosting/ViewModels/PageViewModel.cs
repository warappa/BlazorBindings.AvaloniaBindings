namespace XamlHosting.ViewModels;

/// <summary>A page of the main window; the <see cref="ViewLocator"/> finds its view.</summary>
public abstract class PageViewModel : ViewModelBase
{
    public abstract string Title { get; }
}
