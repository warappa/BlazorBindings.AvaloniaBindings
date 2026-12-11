using BlazorBindings.AvaloniaBindings.Navigation;
using Microsoft.AspNetCore.Components.Rendering;
using IComponent = Microsoft.AspNetCore.Components.IComponent;

namespace BlazorBindings.AvaloniaBindings;

public partial class BlazorNavigation : INavigation
{
    private readonly AvaloniaBlazorBindingsRenderer _renderer;
    private readonly NavigationManager _navigationManager;
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    private Type? _wrapperComponentType;

    internal BlazorNavigation(IServiceProvider serviceProvider)
    {
        _renderer = serviceProvider.GetRequiredService<AvaloniaBlazorBindingsRenderer>();
        _navigationManager = serviceProvider.GetRequiredService<NavigationManager>();
    }

    internal void SetWrapperComponentType([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type wrapperComponentType)
    {
        _wrapperComponentType = wrapperComponentType;
    }

    /// <summary>
    /// The navigation page that navigation applies to: the innermost active <see cref="AC.NavigationPage"/>, see
    /// <see cref="ActiveNavigationPageFinder"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The application contains no active navigation page.</exception>
    protected AC.NavigationPage NavigationPage => ActiveNavigationPageFinder.Find()
        ?? throw new InvalidOperationException(
            "There is no active NavigationPage to navigate in. Place a <NavigationPage> in your application, e.g. as its root component.");

    public IReadOnlyList<AC.Page> ModalStack => ActiveNavigationPageFinder.Find()?.ModalStack.ToList().AsReadOnly() ?? EmptyStack;

    public IReadOnlyList<AC.Page> NavigationStack => ActiveNavigationPageFinder.Find()?.NavigationStack.ToList().AsReadOnly() ?? EmptyStack;

    private static readonly IReadOnlyList<AC.Page> EmptyStack = Array.Empty<AC.Page>();

    /// <summary>
    /// Push page component <typeparamref name="T"/> to the Navigation Stack.
    /// </summary>
    public Task PushAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(Dictionary<string, object?>? arguments = null, bool animated = true) where T : IComponent
    {
        return Navigate(typeof(T), arguments, NavigationTarget.Navigation, animated);
    }

    /// <summary>
    /// Push page component <typeparamref name="T"/> to the Modal Stack.
    /// </summary>
    public Task PushModalAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(Dictionary<string, object?>? arguments = null, bool animated = true) where T : IComponent
    {
        return Navigate(typeof(T), arguments, NavigationTarget.Modal, animated);
    }

    /// <summary>
    /// Push page component from the <paramref name="renderFragment"/> to the Modal Stack.
    /// </summary>
    public Task PushModalAsync(RenderFragment renderFragment, bool animated = true)
    {
        return Navigate(renderFragment, NavigationTarget.Modal, animated);
    }

    /// <summary>
    /// Push page component from the <paramref name="renderFragment"/> to the Navigation Stack.
    /// </summary>
    public Task PushAsync(RenderFragment renderFragment, bool animated = true)
    {
        return Navigate(renderFragment, NavigationTarget.Navigation, animated);
    }

    public async Task PopModalAsync(bool animated = true)
    {
        var navigationPage = NavigationPage;
        await NavigationAction(() => animated ? navigationPage.PopModalAsync() : navigationPage.PopModalAsync(null));
    }

    public async Task PopAsync(bool animated = true)
    {
        var navigationPage = NavigationPage;
        await NavigationAction(() => animated ? navigationPage.PopAsync() : navigationPage.PopAsync(null));
    }

    public async Task PopToRootAsync(bool animated = true)
    {
        var navigationPage = NavigationPage;
        await NavigationAction(() => animated ? navigationPage.PopToRootAsync() : navigationPage.PopToRootAsync(null));
    }

    /// <summary>
    /// Returns rendered Avalonia element from component <typeparamref name="T"/>.
    /// This method is exposed for extensibility purposes, and shouldn't be used directly.
    /// </summary>
    /// <remarks>Experimental API, subject to change.</remarks>
    [RequiresPreviewFeatures]
    public async Task<T> BuildElement<T>([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type componentType, Dictionary<string, object?>? arguments)
        where T : AvaloniaControl
    {
        var (bindableObject, componentTask) = await _renderer.GetElementFromRenderedComponent(componentType, arguments);
        var element = (AvaloniaControl)bindableObject;
        element.DetachedFromLogicalTree += DisposeScopeWhenParentRemoved;
        
        return element as T
            ?? throw new InvalidOperationException($"The target component of a navigation must derive from the {typeof(T).Name} component.");

        async void DisposeScopeWhenParentRemoved(object? _, EventArgs __)
        {
            if (element.Parent is null)
            {
                element.DetachedFromLogicalTree -= DisposeScopeWhenParentRemoved;

                var component = await componentTask;
                if (component is not null)
                    _renderer.RemoveRootComponent(component);
            }
        }
    }

    private Task Navigate(RenderFragment renderFragment, NavigationTarget target, bool animated)
    {
        return Navigate(typeof(RenderFragmentComponent), new()
        {
            [nameof(RenderFragmentComponent.RenderFragment)] = renderFragment
        }, target, animated);
    }

    private async Task Navigate([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type componentType, Dictionary<string, object?>? arguments, NavigationTarget target, bool animated)
    {
        if (_wrapperComponentType is not null)
        {
            arguments = new()
            {
                ["ChildContent"] = RenderFragments.FromComponentType(componentType, arguments)
            };
            componentType = _wrapperComponentType;
        }

        var navigationPage = NavigationPage;
        await NavigationAction(() =>
        {
            var navigationHandler = new NavigationHandler(navigationPage, target, animated);
            var renderTask = _renderer.AddComponent(componentType, navigationHandler, arguments);

            navigationHandler.PageClosed += async () =>
            {
                var component = await renderTask;
                if (component is not null)
                    _renderer.RemoveRootComponent(component);
            };

            return WaitForRenderAndPush(renderTask, navigationHandler);
        });
    }

    private static async Task WaitForRenderAndPush(Task renderTask, NavigationHandler navigationHandler)
    {
        // Wait for the push (including its transition), not only for the rendering: NavigationPage ignores
        // navigation requests while a transition is running. A component that renders nothing pushes nothing.
        await renderTask;
        await navigationHandler.WaitForPushIfStarted();
    }

    static bool _navigationInProgress;
    static async Task NavigationAction(Func<Task> action)
    {
        // Do not allow multiple navigations at the same time.
        if (_navigationInProgress)
            return;

        try
        {
            _navigationInProgress = true;
            await action();
        }
        finally
        {
            // Small delay for animation.
            await Task.Yield();
            _navigationInProgress = false;
        }
    }

    private class RenderFragmentComponent : ComponentBase
    {
        [Parameter] public RenderFragment RenderFragment { get; set; } = default!;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            RenderFragment(builder);
        }
    }
}
