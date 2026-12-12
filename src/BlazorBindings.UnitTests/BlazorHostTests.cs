using Avalonia;
using Avalonia.Controls;
using BlazorBindings.AvaloniaBindings;
using BlazorBindings.UnitTests.Components.Hosted;

namespace BlazorBindings.UnitTests;

public class BlazorHostTests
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

    [AvaloniaTest]
    public void RendersComponentWhenAttached()
    {
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedCounter),
            Parameters = new Dictionary<string, object?> { ["Label"] = "a" },
        };

        Assert.That(host.Component, Is.Null, "nothing is rendered before the host is attached");
        Assert.That(host.Children, Is.Empty);

        // Inside an existing control tree, as in a XAML view.
        _window.Content = new StackPanel { Children = { new TextBlock(), host } };

        Assert.That(host.Component, Is.TypeOf<HostedCounter>());
        Assert.That(host.Children.Single(), Is.TypeOf<TextBlock>().With.Property(nameof(TextBlock.Text)).EqualTo("a:0"));
    }

    [AvaloniaTest]
    public void ComponentReRendersItself()
    {
        var host = new BlazorHost { ComponentType = typeof(HostedCounter) };
        _window.Content = host;

        ((HostedCounter)host.Component!).Increment();

        Assert.That(((TextBlock)host.Children.Single()).Text, Is.EqualTo(":1"));
    }

    [AvaloniaTest]
    public void NewParametersKeepComponentState()
    {
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedCounter),
            Parameters = new Dictionary<string, object?> { ["Label"] = "a" },
        };
        _window.Content = host;
        var component = (HostedCounter)host.Component!;
        component.Increment();

        host.Parameters = new Dictionary<string, object?> { ["Label"] = "b" };

        Assert.That(host.Component, Is.SameAs(component));
        Assert.That(component.InitializedCount, Is.EqualTo(1));
        Assert.That(((TextBlock)host.Children.Single()).Text, Is.EqualTo("b:1"));
    }

    [AvaloniaTest]
    public void NewComponentTypeReplacesComponent()
    {
        var disposed = false;
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedCounter),
            Parameters = new Dictionary<string, object?> { ["Disposed"] = (Action)(() => disposed = true) },
        };
        _window.Content = host;

        host.SetComponent(typeof(HostedSwitch), null);

        Assert.That(disposed, Is.True);
        Assert.That(host.Component, Is.TypeOf<HostedSwitch>());
        Assert.That(host.Children.Single(), Is.TypeOf<TextBlock>().With.Property(nameof(TextBlock.Text)).EqualTo("text"));
    }

    [AvaloniaTest]
    public void NewComponentTypeGetsCurrentParameters()
    {
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedCounter),
            Parameters = new Dictionary<string, object?> { ["Label"] = "a" },
        };
        _window.Content = host;
        var first = host.Component;

        host.ComponentType = typeof(HostedCounter2);

        Assert.That(host.Component, Is.TypeOf<HostedCounter2>().And.Not.SameAs(first));
        Assert.That(((TextBlock)host.Children.Single()).Text, Is.EqualTo("a:0"));
    }

    [AvaloniaTest]
    public void ChangedRootElementReplacesChild()
    {
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedSwitch),
            Parameters = new Dictionary<string, object?> { ["ShowButton"] = false },
        };
        _window.Content = host;

        host.Parameters = new Dictionary<string, object?> { ["ShowButton"] = true };

        Assert.That(host.Children.Single(), Is.TypeOf<Button>());
    }

    [AvaloniaTest]
    public void DetachingRemovesComponentAndReattachingRendersNewOne()
    {
        var disposeCount = 0;
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedCounter),
            Parameters = new Dictionary<string, object?> { ["Disposed"] = (Action)(() => disposeCount++) },
        };
        _window.Content = host;
        var first = host.Component;

        _window.Content = null;

        Assert.That(disposeCount, Is.EqualTo(1));
        Assert.That(host.Component, Is.Null);
        Assert.That(host.Children, Is.Empty);

        _window.Content = host;

        Assert.That(host.Component, Is.TypeOf<HostedCounter>().And.Not.SameAs(first));
        Assert.That(host.Children, Has.Count.EqualTo(1));
    }

    [AvaloniaTest]
    public void AsyncComponentRendersWhenInitialized()
    {
        var gate = new TaskCompletionSource();
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedAsync),
            Parameters = new Dictionary<string, object?> { ["Gate"] = gate.Task },
        };
        _window.Content = host;

        Assert.That(host.Children, Is.Empty);

        gate.SetResult();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.That(host.Component, Is.TypeOf<HostedAsync>());
        Assert.That(host.Children.Single(), Is.TypeOf<TextBlock>().With.Property(nameof(TextBlock.Text)).EqualTo("loaded"));
    }

    [AvaloniaTest]
    public void DetachingWhileInitializingRemovesComponentWhenInitialized()
    {
        var gate = new TaskCompletionSource();
        var disposed = false;
        var host = new BlazorHost
        {
            ComponentType = typeof(HostedAsync),
            Parameters = new Dictionary<string, object?>
            {
                ["Gate"] = gate.Task,
                ["Disposed"] = (Action)(() => disposed = true),
            },
        };
        _window.Content = host;
        _window.Content = null;

        gate.SetResult();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.That(disposed, Is.True);
        Assert.That(host.Component, Is.Null);
        Assert.That(host.Children, Is.Empty);
    }

    [AvaloniaTest]
    public void RenderErrorIsReportedToRenderer()
    {
        var renderer = (TestBlazorBindingsRenderer)TestBlazorBindingsRenderer.Get(_application);
        renderer.ThrowExceptions = false;
        renderer.Exceptions.Clear();
        try
        {
            var host = new BlazorHost
            {
                ComponentType = typeof(HostedCounter),
                Parameters = new Dictionary<string, object?> { ["NoSuchParameter"] = 1 },
            };
            _window.Content = host;

            Assert.That(renderer.Exceptions, Has.Count.EqualTo(1));
            Assert.That(renderer.Exceptions[0].Message, Does.Contain("NoSuchParameter"));
        }
        finally
        {
            renderer.ThrowExceptions = true;
            renderer.Exceptions.Clear();
        }
    }
}
