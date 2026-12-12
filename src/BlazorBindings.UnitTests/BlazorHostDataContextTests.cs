using Avalonia;
using Avalonia.Controls;
using BlazorBindings.AvaloniaBindings;
using BlazorBindings.UnitTests.Components.Hosted;

namespace BlazorBindings.UnitTests;

public class BlazorHostDataContextTests
{
    private TestApplication _application = null!;
    private Window _window = null!;

    [SetUp]
    public void Setup()
    {
        _application = (TestApplication)Application.Current!;
        Avalonia.Threading.Dispatcher.UIThread.VerifyAccess();
        _window = new Window { Width = 100, Height = 100 };
        _application.Window = _window;
        _window.Show();
    }

    [TearDown]
    public void TearDown()
    {
        _window.Close();
    }

    private static string? HostedText(BlazorHost host) => ((TextBlock?)host.Children.SingleOrDefault())?.Text;

    [AvaloniaTest]
    public void InheritedDataContextIsPassed()
    {
        var viewModel = new TestViewModel("a");
        var host = new BlazorHost { ComponentType = typeof(HostedViewModelView) };

        // As with a ViewLocator: the ContentControl sets the view model as DataContext of the view it shows.
        _window.Content = new ContentControl { DataContext = viewModel, Content = host };

        Assert.That(HostedText(host), Is.EqualTo("a"));
    }

    [AvaloniaTest]
    public void PropertyChangedReRenders()
    {
        var viewModel = new TestViewModel("a");
        var host = new BlazorHost { ComponentType = typeof(HostedViewModelView), DataContext = viewModel };
        _window.Content = host;

        viewModel.Title = "b";

        Assert.That(HostedText(host), Is.EqualTo("b"));
    }

    [AvaloniaTest]
    public void NewDataContextUpdatesComponentAndResubscribes()
    {
        var first = new TestViewModel("a");
        var second = new TestViewModel("b");
        var host = new BlazorHost { ComponentType = typeof(HostedViewModelView), DataContext = first };
        _window.Content = host;
        var component = (HostedViewModelView)host.Component!;

        host.DataContext = second;

        Assert.That(host.Component, Is.SameAs(component));
        Assert.That(component.InitializedCount, Is.EqualTo(1));
        Assert.That(HostedText(host), Is.EqualTo("b"));
        Assert.That(first.HasSubscribers, Is.False);
        Assert.That(second.HasSubscribers, Is.True);
    }

    [AvaloniaTest]
    public void RendersWithNullDataContext()
    {
        var host = new BlazorHost { ComponentType = typeof(HostedViewModelView) };
        _window.Content = host;

        Assert.That(HostedText(host), Is.EqualTo("(none)"));
        var component = host.Component;

        host.DataContext = new TestViewModel("a");
        Assert.That(HostedText(host), Is.EqualTo("a"));

        host.DataContext = null;
        Assert.That(HostedText(host), Is.EqualTo("(none)"));
        Assert.That(host.Component, Is.SameAs(component));
    }

    [AvaloniaTest]
    public void DetachingUnsubscribes()
    {
        var viewModel = new TestViewModel("a");
        var host = new BlazorHost { ComponentType = typeof(HostedViewModelView), DataContext = viewModel };
        _window.Content = host;
        Assert.That(viewModel.HasSubscribers, Is.True);

        _window.Content = null;

        Assert.That(viewModel.HasSubscribers, Is.False);
    }

    [AvaloniaTest]
    public void DataContextInParametersTakesPrecedence()
    {
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedViewModelView),
            DataContext = new TestViewModel("inherited"),
            Parameters = new Dictionary<string, object?> { ["DataContext"] = new TestViewModel("explicit") },
        };
        _window.Content = host;

        host.DataContext = new TestViewModel("changed");

        Assert.That(HostedText(host), Is.EqualTo("explicit"));
    }

    [AvaloniaTest]
    public void ComponentWithoutDataContextParameterIgnoresDataContext()
    {
        var host = new BlazorHost { ComponentType = typeof(HostedCounter), DataContext = new TestViewModel("a") };
        _window.Content = host;

        Assert.That(HostedText(host), Is.EqualTo(":0"));
    }

    [AvaloniaTest]
    public void DataContextOfWrongTypeIsReported()
    {
        var renderer = (TestBlazorBindingsRenderer)TestBlazorBindingsRenderer.Get(_application);
        renderer.ThrowExceptions = false;
        renderer.Exceptions.Clear();
        try
        {
            _window.Content = new BlazorHost { ComponentType = typeof(HostedOtherDataContextView), DataContext = new TestViewModel("a") };

            Assert.That(renderer.Exceptions, Has.Count.EqualTo(1));
            Assert.That(renderer.Exceptions[0].ToString(), Does.Contain("DataContext").And.Contain(nameof(TestViewModel)));
        }
        finally
        {
            renderer.ThrowExceptions = true;
            renderer.Exceptions.Clear();
        }
    }

    [AvaloniaTest]
    public void ComponentWithOwnDisposeIgnoresEventsAfterRemoval()
    {
        var viewModel = new TestViewModel("a");
        var disposed = false;
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedDisposingView),
            DataContext = viewModel,
            Parameters = new Dictionary<string, object?> { ["Disposed"] = (Action)(() => disposed = true) },
        };
        _window.Content = host;
        _window.Content = null;
        Assert.That(disposed, Is.True);

        // The component's own Dispose replaced the base class's, so the (weak) subscription is still there:
        // an event must not fail.
        Assert.DoesNotThrow(() => viewModel.Title = "b");
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.That(host.Children, Is.Empty);
    }
}
