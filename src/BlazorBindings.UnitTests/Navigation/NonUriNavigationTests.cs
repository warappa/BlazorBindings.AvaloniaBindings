using Avalonia.Threading;
using BlazorBindings.AvaloniaBindings;
using BlazorBindings.AvaloniaBindings.Navigation;
using static BlazorBindings.UnitTests.Navigation.NavigationTestHost;
using BlazorBindings.UnitTests.Components;
using BlazorBindings.UnitTests.TestUtils;

namespace BlazorBindings.UnitTests.Navigation;

public class NonUriNavigationTests
{
    private BlazorNavigation _navigationService = null!;
    private AC.NavigationPage _nativeNavigation = null!;
    private AC.Page _rootPage = null!;

    [SetUp]
    public async Task SetupAsync()
    {
        var app = (TestApplication)Avalonia.Application.Current!;
        var serviceProvider = app.ServiceProvider;

        _navigationService = (BlazorNavigation)serviceProvider.GetRequiredService<INavigation>();
        _nativeNavigation = await NavigationTestHost.CreateAsync();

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

        var navigatedPage = Unwrap(_nativeNavigation.NavigationStack.Last());
        PageContentWithParameters.ValidateContent(navigatedPage, par1, par2);
    }

    [AvaloniaTest]
    public async Task PushAsyncWithParameters_RenderFragment()
    {
        var par1 = "Test6543";
        var par2 = 3242342;
        var renderFragment = NavigationRenderFragments.PageWithParameters(par1, par2);

        await _navigationService.PushAsync(renderFragment, animated: false);

        var navigatedPage = Unwrap(_nativeNavigation.NavigationStack.Last());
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

        var navigatedPage = Unwrap(_nativeNavigation.ModalStack.Last());
        PageContentWithParameters.ValidateContent(navigatedPage, par1, par2);
    }

    [AvaloniaTest]
    public async Task PushModalAsyncWithParameters_RenderFragment()
    {
        var par1 = "Test6543";
        var par2 = 3242342;
        var renderFragment = NavigationRenderFragments.PageWithParameters(par1, par2);

        await _navigationService.PushModalAsync(renderFragment, animated: false);

        var navigatedPage = Unwrap(_nativeNavigation.ModalStack.Last());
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
        var nativePage = Unwrap(_nativeNavigation.NavigationStack.Last());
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
        var navigatedPage = Unwrap(_nativeNavigation.NavigationStack.Last());

        Tick();

        Assert.That(_nativeNavigation.NavigationStack.Count, Is.EqualTo(2));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page1"));

        var switchButton = (AC.Button)((AC.ContentControl)navigatedPage).Content!;
        switchButton.ClickTrigger();
        navigatedPage = Unwrap(_nativeNavigation.NavigationStack.Last());

        Assert.That(_nativeNavigation.NavigationStack.Count, Is.EqualTo(2));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page2"));

        switchButton = (AC.Button)((AC.ContentControl)navigatedPage).Content!;
        switchButton.ClickTrigger();
        navigatedPage = Unwrap(_nativeNavigation.NavigationStack.Last());

        Assert.That(_nativeNavigation.NavigationStack.Count, Is.EqualTo(2));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page1"));
    }

    [AvaloniaTest]
    public async Task NavigatedModalShouldBeAbleToReplacePage()
    {
        await _navigationService.PushModalAsync<SwitchablePages>(animated: false);
        var navigatedPage = Unwrap(_nativeNavigation.ModalStack.Last());

        Assert.That(_nativeNavigation.ModalStack.Count, Is.EqualTo(1));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page1"));

        var switchButton = (AC.Button)((AC.ContentControl)navigatedPage).Content!;
        switchButton.ClickTrigger();
        navigatedPage = Unwrap(_nativeNavigation.ModalStack.Last());

        Assert.That(_nativeNavigation.ModalStack.Count, Is.EqualTo(1));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page2"));

        switchButton = (AC.Button)((AC.ContentControl)navigatedPage).Content!;
        switchButton.ClickTrigger();
        navigatedPage = Unwrap(_nativeNavigation.ModalStack.Last());

        Assert.That(_nativeNavigation.ModalStack.Count, Is.EqualTo(1));
        Assert.That(navigatedPage.Tag, Is.EqualTo("Page1"));
    }

    [AvaloniaTest]
    public async Task PushPageWithRootWrapper()
    {
        _navigationService.SetWrapperComponentType(typeof(WrapperWithCascadingValue));

        await _navigationService.PushAsync<PageContentWithCascadingParameter>();
        var navigatedPage = Unwrap(_nativeNavigation.NavigationStack.Last());

        PageContentWithCascadingParameter.ValidateContent(navigatedPage, WrapperWithCascadingValue.Value);
    }

    [AvaloniaTest]
    public async Task PushModalWithRootWrapper()
    {
        _navigationService.SetWrapperComponentType(typeof(WrapperWithCascadingValue));

        await _navigationService.PushModalAsync<PageContentWithCascadingParameter>();
        var navigatedPage = Unwrap(_nativeNavigation.ModalStack.Last());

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
    public async Task RemovePage_DisposesOnlyRemovedPage()
    {
        var isMiddleDisposed = false;
        var isTopDisposed = false;
        await _navigationService.PushAsync<PageContentWithDispose>(animated: false);
        var middlePage = _nativeNavigation.NavigationStack.Last();
        ((PageContentWithDispose)Unwrap(middlePage).GetValue(TestProperties.ComponentProperty)!).OnDispose += () => isMiddleDisposed = true;
        await _navigationService.PushAsync<PageContentWithDispose>(animated: false);
        ((PageContentWithDispose)Unwrap(_nativeNavigation.NavigationStack.Last()).GetValue(TestProperties.ComponentProperty)!).OnDispose += () => isTopDisposed = true;

        Tick();

        _nativeNavigation.RemovePage(middlePage);

        Tick();

        Assert.That(isMiddleDisposed);
        Assert.That(isTopDisposed, Is.False);
    }

    [AvaloniaTest]
    public async Task PopModal_DisposesOnlyTopModal()
    {
        var isLowerDisposed = false;
        var isTopDisposed = false;
        await _navigationService.PushModalAsync<PageContentWithDispose>(animated: false);
        ((PageContentWithDispose)Unwrap(_nativeNavigation.ModalStack.Last()).GetValue(TestProperties.ComponentProperty)!).OnDispose += () => isLowerDisposed = true;
        await _navigationService.PushModalAsync<PageContentWithDispose>(animated: false);
        ((PageContentWithDispose)Unwrap(_nativeNavigation.ModalStack.Last()).GetValue(TestProperties.ComponentProperty)!).OnDispose += () => isTopDisposed = true;

        Tick();

        await _navigationService.PopModalAsync(animated: false);

        Tick();

        Assert.That(_nativeNavigation.ModalStack, Has.Count.EqualTo(1));
        Assert.That(isTopDisposed);
        Assert.That(isLowerDisposed, Is.False);
    }

    [AvaloniaTest]
    public async Task PopToRoot_DisposesAllPoppedPages()
    {
        var disposedCount = 0;
        for (var i = 0; i < 3; i++)
        {
            await _navigationService.PushAsync<PageContentWithDispose>(animated: false);
            ((PageContentWithDispose)Unwrap(_nativeNavigation.NavigationStack.Last()).GetValue(TestProperties.ComponentProperty)!).OnDispose += () => disposedCount++;
        }

        Tick();

        await _navigationService.PopToRootAsync(animated: false);

        Tick();

        Assert.That(disposedCount, Is.EqualTo(3));
    }

    [AvaloniaTest]
    public async Task PushedControlIsWrappedInContentPage()
    {
        await _navigationService.PushAsync<PageContent>(animated: false);

        var page = _nativeNavigation.NavigationStack.Last();

        Assert.That(page, Is.TypeOf<AC.ContentPage>());
        Assert.That(((AC.ContentPage)page).Content, Is.InstanceOf<AC.ContentControl>());
    }

    [AvaloniaTest]
    public async Task PushedPageIsNotWrapped()
    {
        await _navigationService.PushAsync(NavigationRenderFragments.ContentPageWithTag("Pushed"), animated: false);

        var page = _nativeNavigation.NavigationStack.Last();

        Assert.That(page.Tag, Is.EqualTo("Pushed"));
    }

    [AvaloniaTest]
    public async Task BackRequested_PopsPage()
    {
        var isDisposed = false;
        await _navigationService.PushAsync<PageContentWithDispose>(animated: false);
        var component = (PageContentWithDispose)Unwrap(_nativeNavigation.NavigationStack.Last()).GetValue(TestProperties.ComponentProperty)!;
        component.OnDispose += () => isDisposed = true;

        Tick();

        var handled = RaiseBackRequested();

        // Back navigation is animated: the page is removed (and disposed) once the transition finished.
        // The animation clock follows real time and is pulsed by the dispatcher, so yield to it while waiting.
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (!isDisposed && stopwatch.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(10);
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
        await WaitUntil(() => _nativeNavigation.ModalStack.Count == 1);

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

    [AvaloniaTest]
    public async Task NestedNavigationPages_NavigationTargetsSelectedTab()
    {
        var (tabbedPage, tab1, tab2) = await ShowTabsWithNavigationPages();

        await _navigationService.PushAsync<PageContent>(animated: false);

        Assert.That(tab1.NavigationStack, Has.Count.EqualTo(2));
        Assert.That(tab2.NavigationStack, Has.Count.EqualTo(1));
        Assert.That(_navigationService.NavigationStack, Is.EqualTo(tab1.NavigationStack));

        tabbedPage.SelectedIndex = 1;
        await _navigationService.PushAsync<PageContent>(animated: false);

        Assert.That(tab1.NavigationStack, Has.Count.EqualTo(2));
        Assert.That(tab2.NavigationStack, Has.Count.EqualTo(2));
    }

    [AvaloniaTest]
    public async Task NestedNavigationPages_BackPopsSelectedTab()
    {
        var (tabbedPage, tab1, tab2) = await ShowTabsWithNavigationPages();
        await _navigationService.PushAsync<PageContent>(animated: false);
        tabbedPage.SelectedIndex = 1;
        await _navigationService.PushAsync<PageContent>(animated: false);

        var handled = RaiseBackRequested();
        await WaitUntil(() => tab2.NavigationStack.Count == 1);

        Assert.That(handled);
        Assert.That(tab2.NavigationStack, Has.Count.EqualTo(1));
        Assert.That(tab1.NavigationStack, Has.Count.EqualTo(2));
    }

    [AvaloniaTest]
    public async Task NestedNavigationPages_ModalOfOuterNavigationPageCoversTabs()
    {
        // While a modal of the outer navigation page covers the tabs, the tabs' navigation pages are inactive:
        // navigation and back apply to the outer one.
        var outer = new AC.NavigationPage();
        var (tabbedPage, tab1, _) = CreateTabsWithNavigationPages();
        await tab1.PushAsync(new AC.ContentPage(), null);
        await outer.PushAsync(tabbedPage, null);
        Show(outer);
        await outer.PushModalAsync(new AC.ContentPage(), null);

        await _navigationService.PushAsync<PageContent>(animated: false);

        Assert.That(outer.NavigationStack, Has.Count.EqualTo(2));
        Assert.That(tab1.NavigationStack, Has.Count.EqualTo(1));

        var handled = RaiseBackRequested();
        await WaitUntil(() => outer.ModalStack.Count == 0);

        Assert.That(handled);
        Assert.That(outer.ModalStack, Is.Empty);
    }

    [AvaloniaTest]
    public async Task NestedNavigationPages_ModalIsPushedToInnermostNavigationPage()
    {
        var (_, tab1, _) = await ShowTabsWithNavigationPages();

        await _navigationService.PushModalAsync<PageContent>(animated: false);

        Assert.That(tab1.ModalStack, Has.Count.EqualTo(1));
    }

    [AvaloniaTest]
    public void PushWithoutNavigationPage_Throws()
    {
        var window = ((TestApplication)Avalonia.Application.Current!).Window!;
        window.Content = new AC.ContentControl();

        Assert.ThrowsAsync<InvalidOperationException>(() => _navigationService.PushAsync<PageContent>(animated: false));
        Assert.That(_navigationService.NavigationStack, Is.Empty);
    }

    private static async Task<(AC.TabbedPage TabbedPage, AC.NavigationPage Tab1, AC.NavigationPage Tab2)> ShowTabsWithNavigationPages()
    {
        var tabs = CreateTabsWithNavigationPages();
        await tabs.Tab1.PushAsync(new AC.ContentPage { Content = new AC.TextBlock { Text = "Tab 1" } }, null);
        await tabs.Tab2.PushAsync(new AC.ContentPage { Content = new AC.TextBlock { Text = "Tab 2" } }, null);
        Show(tabs.TabbedPage);
        return tabs;
    }

    private static (AC.TabbedPage TabbedPage, AC.NavigationPage Tab1, AC.NavigationPage Tab2) CreateTabsWithNavigationPages()
    {
        var tab1 = new AC.NavigationPage { Header = "Tab 1" };
        var tab2 = new AC.NavigationPage { Header = "Tab 2" };
        var tabbedPage = new AC.TabbedPage { Pages = new Avalonia.Collections.AvaloniaList<AC.Page> { tab1, tab2 } };
        return (tabbedPage, tab1, tab2);
    }

    private static async Task WaitUntil(Func<bool> condition)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && stopwatch.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(10);
        }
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
