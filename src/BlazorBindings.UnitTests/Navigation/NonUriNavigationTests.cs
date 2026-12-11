using Avalonia.Threading;
using BlazorBindings.AvaloniaBindings;
using BlazorBindings.AvaloniaBindings.Navigation;
using BlazorBindings.UnitTests.Components;
using BlazorBindings.UnitTests.TestUtils;

namespace BlazorBindings.UnitTests.Navigation;

public class NonUriNavigationTests
{
    private BlazorNavigation _navigationService = null!;
    private AvaloniaNavigation _nativeNavigation = null!;
    private AC.Control _rootPage = null!;

    [SetUp]
    public async Task SetupAsync()
    {
        var app = (TestApplication)Avalonia.Application.Current!;
        var serviceProvider = app.ServiceProvider;

        _navigationService = (BlazorNavigation)serviceProvider.GetRequiredService<INavigation>();
        _nativeNavigation = app.Navigation;

        await _nativeNavigation.PushAsync(new AC.ContentControl(), false);

        _rootPage = _nativeNavigation.NavigationStack[0];
    }

    [AvaloniaTest]
    public async Task PushAsyncWithParameters()
    {
        var par1 = "Test6543";
        var par2 = 3242342;

        await _navigationService.PushAsync<PageContentWithParameters>(new()
        {
            [nameof(PageContentWithParameters.Par1)] = par1,
            [nameof(PageContentWithParameters.Par2)] = par2
        }, animated: false);

        var navigatedPage = _nativeNavigation.NavigationStack.Last();
        PageContentWithParameters.ValidateContent(navigatedPage, par1, par2);
    }

    [AvaloniaTest]
    public async Task PushAsyncWithParameters_RenderFragment()
    {
        var par1 = "Test6543";
        var par2 = 3242342;
        var renderFragment = NavigationRenderFragments.PageWithParameters(par1, par2);

        await _navigationService.PushAsync(renderFragment, animated: false);

        var navigatedPage = _nativeNavigation.NavigationStack.Last();
        PageContentWithParameters.ValidateContent(navigatedPage, par1, par2);
    }

    [AvaloniaTest]
    public async Task PushModalAsyncWithParameters()
    {
        var par1 = "Test6543";
        var par2 = 3242342;

        await _navigationService.PushModalAsync<PageContentWithParameters>(new()
        {
            [nameof(PageContentWithParameters.Par1)] = par1,
            [nameof(PageContentWithParameters.Par2)] = par2
        }, animated: false);

        var navigatedPage = _nativeNavigation.ModalStack.Last();
        PageContentWithParameters.ValidateContent(navigatedPage, par1, par2);
    }

    [AvaloniaTest]
    public async Task PushModalAsyncWithParameters_RenderFragment()
    {
        var par1 = "Test6543";
        var par2 = 3242342;
        var renderFragment = NavigationRenderFragments.PageWithParameters(par1, par2);

        await _navigationService.PushModalAsync(renderFragment, animated: false);

        var navigatedPage = _nativeNavigation.ModalStack.Last();
        PageContentWithParameters.ValidateContent(navigatedPage, par1, par2);
    }

    [AvaloniaTest]
    public async Task PopAsync()
    {
        await _navigationService.PushAsync<PageContent>(animated: false);

        Assert.That(_nativeNavigation.NavigationStack, Has.Count.EqualTo(2));

        await _navigationService.PopAsync(animated: false);

        Assert.That(_nativeNavigation.NavigationStack, Has.Count.EqualTo(1));
        Assert.That(_nativeNavigation.NavigationStack[0], Is.EqualTo(_rootPage));
    }

    [AvaloniaTest]
    public async Task PopToRootAsync()
    {
        await _navigationService.PushAsync<PageContent>(animated: false);
        await _navigationService.PushAsync<PageContentWithParameters>(animated: false);

        Assert.That(_nativeNavigation.NavigationStack, Has.Count.EqualTo(3));

        await _navigationService.PopToRootAsync(animated: false);

        Assert.That(_nativeNavigation.NavigationStack, Has.Count.EqualTo(1));
        Assert.That(_nativeNavigation.NavigationStack[0], Is.EqualTo(_rootPage));
    }

    [AvaloniaTest]
    public async Task PopModalAsync()
    {
        await _navigationService.PushModalAsync<PageContent>(animated: false);

        Assert.That(_nativeNavigation.ModalStack, Has.Count.EqualTo(1));

        await _navigationService.PopModalAsync(animated: false);

        Assert.That(_nativeNavigation.ModalStack, Has.Count.EqualTo(0));
    }

    [AvaloniaTest]
    public async Task ComponentShouldBeDisposedOnPopAsync()
    {
        var isDisposed = false;
        await _navigationService.PushAsync<PageContentWithDispose>(animated: false);
        var nativePage = _nativeNavigation.NavigationStack.Last();
        var component = (PageContentWithDispose)nativePage.GetValue(TestProperties.ComponentProperty)!;
        component.OnDispose += () => isDisposed = true;

        Tick();

        await _navigationService.PopAsync(animated: false);

        Tick();

        Assert.That(isDisposed);
    }

    [AvaloniaTest]
    public async Task NavigatedComponentShouldBeAbleToReplacePage()
    {
        await _navigationService.PushAsync<SwitchablePages>(animated: false);
        var navigatedPage = _nativeNavigation.NavigationStack.Last();

        Tick();

        Assert.That(_nativeNavigation.NavigationStack.Count, Is.EqualTo(2));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page1"));

        var switchButton = (AC.Button)((AC.ContentControl)navigatedPage).Content!;
        switchButton.ClickTrigger();
        navigatedPage = _nativeNavigation.NavigationStack.Last();

        Assert.That(_nativeNavigation.NavigationStack.Count, Is.EqualTo(2));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page2"));

        switchButton = (AC.Button)((AC.ContentControl)navigatedPage).Content!;
        switchButton.ClickTrigger();
        navigatedPage = _nativeNavigation.NavigationStack.Last();

        Assert.That(_nativeNavigation.NavigationStack.Count, Is.EqualTo(2));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page1"));
    }

    [AvaloniaTest]
    public async Task NavigatedModalShouldBeAbleToReplacePage()
    {
        await _navigationService.PushModalAsync<SwitchablePages>(animated: false);
        var navigatedPage = _nativeNavigation.ModalStack.Last();

        Assert.That(_nativeNavigation.ModalStack.Count, Is.EqualTo(1));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page1"));

        var switchButton = (AC.Button)((AC.ContentControl)navigatedPage).Content!;
        switchButton.ClickTrigger();
        navigatedPage = _nativeNavigation.ModalStack.Last();

        Assert.That(_nativeNavigation.ModalStack.Count, Is.EqualTo(1));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page2"));

        switchButton = (AC.Button)((AC.ContentControl)navigatedPage).Content!;
        switchButton.ClickTrigger();
        navigatedPage = _nativeNavigation.ModalStack.Last();

        Assert.That(_nativeNavigation.ModalStack.Count, Is.EqualTo(1));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page1"));
    }

    [AvaloniaTest]
    public async Task PushPageWithRootWrapper()
    {
        _navigationService.SetWrapperComponentType(typeof(WrapperWithCascadingValue));

        await _navigationService.PushAsync<PageContentWithCascadingParameter>();
        var navigatedPage = _nativeNavigation.NavigationStack.Last();

        PageContentWithCascadingParameter.ValidateContent(navigatedPage, WrapperWithCascadingValue.Value);
    }

    [AvaloniaTest]
    public async Task PushModalWithRootWrapper()
    {
        _navigationService.SetWrapperComponentType(typeof(WrapperWithCascadingValue));

        await _navigationService.PushModalAsync<PageContentWithCascadingParameter>();
        var navigatedPage = _nativeNavigation.ModalStack.Last();

        PageContentWithCascadingParameter.ValidateContent(navigatedPage, WrapperWithCascadingValue.Value);
    }

    [AvaloniaTest]
    public async Task StacksExposeNativePages()
    {
        await _navigationService.PushAsync<PageContent>(animated: false);
        await _navigationService.PushModalAsync<PageContentWithParameters>(animated: false);

        Assert.That(_navigationService.NavigationStack, Is.EqualTo(_nativeNavigation.NavigationStack));
        Assert.That(_navigationService.NavigationStack, Has.Count.EqualTo(2));
        Assert.That(_navigationService.ModalStack, Is.EqualTo(_nativeNavigation.ModalStack));
        Assert.That(_navigationService.ModalStack, Has.Count.EqualTo(1));
    }

    [AvaloniaTest]
    public async Task RemovePage_BelowTop_KeepsPagesAbove()
    {
        await _navigationService.PushAsync<PageContent>(animated: false);
        var middlePage = _nativeNavigation.NavigationStack.Last();
        await _navigationService.PushAsync<PageContentWithParameters>(animated: false);
        var topPage = _nativeNavigation.NavigationStack.Last();

        _nativeNavigation.RemovePage(middlePage);

        Assert.That(_nativeNavigation.NavigationStack, Is.EqualTo(new[] { _rootPage, topPage }));
        Assert.That(_nativeNavigation.CurrentPage, Is.EqualTo(topPage));
    }

    [AvaloniaTest]
    public async Task RemovePage_BelowTopModal_DoesNotDisposeModalsAbove()
    {
        var isTopDisposed = false;
        await _navigationService.PushModalAsync<PageContent>(animated: false);
        var lowerModal = _nativeNavigation.ModalStack.Last();
        await _navigationService.PushModalAsync<PageContentWithDispose>(animated: false);
        var topModal = _nativeNavigation.ModalStack.Last();
        var topComponent = (PageContentWithDispose)topModal.GetValue(TestProperties.ComponentProperty)!;
        topComponent.OnDispose += () => isTopDisposed = true;

        Tick();

        _nativeNavigation.RemovePage(lowerModal);

        Tick();

        Assert.That(_nativeNavigation.ModalStack, Is.EqualTo(new[] { topModal }));
        Assert.That(isTopDisposed, Is.False);
    }

    [AvaloniaTest]
    public async Task BackRequested_PopsPage()
    {
        var isDisposed = false;
        await _navigationService.PushAsync<PageContentWithDispose>(animated: false);
        var component = (PageContentWithDispose)_nativeNavigation.NavigationStack.Last().GetValue(TestProperties.ComponentProperty)!;
        component.OnDispose += () => isDisposed = true;

        Tick();

        var handled = RaiseBackRequested();

        // Back navigation is animated: the page is detached (and disposed) once the 1 s transition finished.
        // The headless animation clock follows real time, so wait for it (layout starts the transition).
        var window = ((TestApplication)Avalonia.Application.Current!).Window!;
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (!isDisposed && stopwatch.Elapsed < TimeSpan.FromSeconds(5))
        {
            window.UpdateLayout();
            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Tick();
            System.Threading.Thread.Sleep(10);
        }

        Assert.That(handled);
        Assert.That(_nativeNavigation.NavigationStack, Is.EqualTo(new[] { _rootPage }));
        Assert.That(_nativeNavigation.CurrentPage, Is.EqualTo(_rootPage));
        Assert.That(isDisposed);
    }

    [AvaloniaTest]
    public async Task BackRequested_ClosesTopModalFirst()
    {
        await _navigationService.PushAsync<PageContent>(animated: false);
        await _navigationService.PushModalAsync<PageContent>(animated: false);
        var lowerModal = _nativeNavigation.ModalStack.Last();
        await _navigationService.PushModalAsync<PageContentWithParameters>(animated: false);

        var handled = RaiseBackRequested();

        Assert.That(handled);
        Assert.That(_nativeNavigation.ModalStack, Is.EqualTo(new[] { lowerModal }));
        Assert.That(_nativeNavigation.NavigationStack, Has.Count.EqualTo(2));
    }

    [AvaloniaTest]
    public void BackRequested_AtRoot_IsNotHandled()
    {
        var handled = RaiseBackRequested();

        Assert.That(handled, Is.False);
        Assert.That(_nativeNavigation.NavigationStack, Is.EqualTo(new[] { _rootPage }));
    }

    private static bool RaiseBackRequested()
    {
        var window = ((TestApplication)Avalonia.Application.Current!).Window!;
        var args = new Avalonia.Interactivity.RoutedEventArgs(AC.TopLevel.BackRequestedEvent);
        window.RaiseEvent(args);
        return args.Handled;
    }

    private void Tick()
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs(DispatcherPriority.SystemIdle);
    }
}
