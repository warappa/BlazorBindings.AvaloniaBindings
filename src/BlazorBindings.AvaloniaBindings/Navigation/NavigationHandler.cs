using BlazorBindings.AvaloniaBindings.Navigation;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// Container of a navigated (pushed) root component: puts its rendered control on the stack of an Avalonia
/// <see cref="AC.NavigationPage"/> and reports when the page left the stack again.
/// </summary>
internal class NavigationHandler : IContainerElementHandler
{
    private readonly NavigationTarget _target;
    private readonly AC.NavigationPage _navigationPage;
    private readonly bool _animated;
    private Task? _firstPush;
    private AC.Page? _currentPage;
    private bool _firstAdd = true;
    private bool _closed;

    public NavigationHandler(AC.NavigationPage navigationPage, NavigationTarget target, bool animated)
    {
        _target = target;
        _navigationPage = navigationPage;
        _animated = animated;
    }

    /// <summary>
    /// Completes when the first page of the component was pushed (with its transition); completed if there is none yet.
    /// </summary>
    public Task WaitForPushIfStarted() => _firstPush ?? Task.CompletedTask;

    /// <summary>
    /// The page was popped or removed from the navigation page, so the root component can be disposed.
    /// </summary>
    public event Action? PageClosed;

    public Task AddChildAsync(object child)
    {
        var page = PageWrapping.AsPage(child);
        _currentPage = page;
        var transition = _firstAdd && _animated;

        StartTracking();

        var push = _target == NavigationTarget.Modal
            ? (transition ? _navigationPage.PushModalAsync(page) : _navigationPage.PushModalAsync(page, null))
            : (transition ? _navigationPage.PushAsync(page) : _navigationPage.PushAsync(page, null));

        if (_firstAdd)
        {
            _firstPush = push;
            _firstAdd = false;
        }

        return push;
    }

    public async Task RemoveChildAsync()
    {
        var page = _currentPage;
        if (page is null)
        {
            return;
        }

        // The component replaced (or removed) its page itself: this is no "page closed".
        StopTracking();
        _currentPage = null;

        if (_target == NavigationTarget.Modal)
        {
            if (_navigationPage.ModalStack.Count > 0 && _navigationPage.ModalStack[^1] == page)
            {
                await _navigationPage.PopModalAsync(null);
            }
        }
        else if (_navigationPage.NavigationStack.Contains(page))
        {
            _navigationPage.RemovePage(page);
        }
    }

    private void StartTracking()
    {
        _navigationPage.Popped += OnStackChanged;
        _navigationPage.PoppedToRoot += OnStackChanged;
        _navigationPage.PageRemoved += OnStackChanged;
        _navigationPage.ModalPopped += OnStackChanged;
    }

    private void StopTracking()
    {
        _navigationPage.Popped -= OnStackChanged;
        _navigationPage.PoppedToRoot -= OnStackChanged;
        _navigationPage.PageRemoved -= OnStackChanged;
        _navigationPage.ModalPopped -= OnStackChanged;
    }

    private void OnStackChanged(object? sender, EventArgs e)
    {
        var page = _currentPage;
        if (_closed || page is null || _navigationPage.NavigationStack.Contains(page) || _navigationPage.ModalStack.Contains(page))
        {
            return;
        }

        _closed = true;
        StopTracking();

        // Notify that the page is closed so that the root component can be removed from the Blazor tree.
        PageClosed?.Invoke();
    }

    public async void RemoveChild(object? child, int physicalSiblingIndex)
    {
        await RemoveChildAsync();
    }

    public async void AddChild(object? child, int physicalSiblingIndex)
    {
        await AddChildAsync(child ?? throw new ArgumentNullException(nameof(child)));
    }

    public object? TargetElement => null;
}
