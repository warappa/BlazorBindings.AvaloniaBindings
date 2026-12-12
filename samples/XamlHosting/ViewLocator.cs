using Avalonia.Controls;
using Avalonia.Controls.Templates;
using BlazorBindings.AvaloniaBindings;
using XamlHosting.ViewModels;
using XamlHosting.Views;

namespace XamlHosting;

/// <summary>
/// Picks the view for a page view model, as in any Avalonia MVVM app. A Blazor view is a <see cref="BlazorHost"/>
/// rendering the component; the ContentControl showing the page sets the host's DataContext to the view model, and
/// the host passes it on to the component.
/// </summary>
public class ViewLocator : IDataTemplate
{
    // An explicit mapping instead of finding views by name via reflection: stays trim- and NativeAOT-safe.
    public Control? Build(object? data) => data switch
    {
        TodoListViewModel => new BlazorHost { ComponentType = typeof(TodoListView) },
        AboutViewModel => new AboutView(),
        _ => new TextBlock { Text = $"No view for {data?.GetType().Name}" },
    };

    public bool Match(object? data) => data is PageViewModel;
}
