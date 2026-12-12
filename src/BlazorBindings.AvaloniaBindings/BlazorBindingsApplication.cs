using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using BlazorBindings.AvaloniaBindings.Navigation;
using Microsoft.AspNetCore.Components.RenderTree;
using System.Threading.Tasks;

namespace BlazorBindings.AvaloniaBindings;

public class BlazorBindingsApplication : Application, IAvaloniaBlazorApplication
{
    private IServiceProvider? _serviceProvider;
    private NavigationView? _navigationView;
    private AvaloniaNavigation? _avaloniaNavigation;

    public BlazorBindingsApplication()
    {
    }

    /// <exception cref="InvalidOperationException">The application has not been initialized yet.</exception>
    public IServiceProvider ServiceProvider => _serviceProvider ?? throw NotInitialized();

    /// <exception cref="InvalidOperationException">The application has not been initialized yet.</exception>
    public AvaloniaNavigation Navigation => _avaloniaNavigation ?? throw NotInitialized();

    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type? ComponentType { get; set; }

    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type? WrapperComponentType { get; set; }

    private static InvalidOperationException NotInitialized() => new(
        $"The application is not initialized yet. Call {nameof(AvaloniaAppBuilderExtensions.UseAvaloniaBlazorBindings)}() on the AppBuilder.");

    public virtual void Initialize(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider ?? (new ServiceCollection().BuildServiceProvider());

        Configure();

        _navigationView = new NavigationView();
        _avaloniaNavigation = new AvaloniaNavigation(_navigationView);

        //var renderer = serviceProvider.GetRequiredService<AvaloniaBlazorBindingsRenderer>();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        InitializeNavigation();

        base.OnFrameworkInitializationCompleted();
    }

    internal void InitializeNavigation()
    {
        if (WrapperComponentType is not null)
        {
            var navigation = ServiceProvider.GetService<INavigation>();
            (navigation as BlazorNavigation)?.SetWrapperComponentType(WrapperComponentType);
        }

        RenderComponent(false);


        Task? pushTask = null;
        var navigationView = _navigationView ?? throw NotInitialized();
        var currentApplication = Avalonia.Application.Current
            ?? throw new InvalidOperationException("There is no current Avalonia application.");

        // Without a root component the main window stays plain XAML (components only appear where a BlazorHost is):
        // moving its content into the NavigationView would replace the content's inherited DataContext (the window's
        // view model) with the AvaloniaNavigation.
        if (ComponentType is null
            && currentApplication.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime or ISingleViewApplicationLifetime)
        {
            return;
        }

        if (currentApplication.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime classic)
        {
            if (classic.MainWindow is null)
            {
                classic.MainWindow = new Window();
            }

            if(classic.MainWindow.Content is not null)
            {
                pushTask = Navigation.PushAsync((Control)classic.MainWindow.Content, false);
            }

            classic.MainWindow.Content = navigationView;
        }
        else if (currentApplication.ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            if (single.MainView is null)
            {
                single.MainView = new ContentControl();
            }

            if (single.MainView is not null)
            {
                pushTask = Navigation.PushAsync(single.MainView, false);
            }

            single.MainView = navigationView;
        }
        else if (currentApplication is ITestApplication testApplication)
        {
            if (testApplication.Window is null)
            {
                testApplication.Window = new Window();
                testApplication.Window.Show();
            }

            if (testApplication.Window.Content is not null)
            {
                pushTask = Navigation.PushAsync((Control)testApplication.Window.Content, false);
            }

            testApplication.Window.Content = navigationView;
        }
        else
        {
            throw new NotSupportedException($"Unsupported application lifetime '{currentApplication.ApplicationLifetime?.GetType().FullName ?? "<none>"}'");
        }

        if (pushTask is not null)
        {
            AwaitVoid(pushTask);
        }
    }

    static async void AwaitVoid(Task task) => await task;

    public void RenderComponent(bool addToRoot)
    {
        var (componentType, parameters) = GetComponentToRender();

        if (componentType is not null)
        {
            var renderer = ServiceProvider.GetRequiredService<AvaloniaBlazorBindingsRenderer>();

            var task = renderer.AddComponent(componentType, this, parameters);
            AwaitVoid(task);

            //if (addToRoot)
            //{
            //    var renderedComponent = task.Result;
            //    AC.Control nativeControl = null;

            //    if (renderedComponent is Elements.Control)
            //    {
            //        nativeControl = ((Elements.Control)task.Result).NativeControl;
            //    }
            //    else if(renderedComponent is ComponentBase componentBase)
            //    {
            //        nativeControl = ((Elements.Control)task.Result).NativeControl;
            //    }


            //    if (Avalonia.Application.Current.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime classic)
            //    {
            //        classic.MainWindow.Content = nativeControl;
            //    }
            //    else if (Avalonia.Application.Current.ApplicationLifetime is ISingleViewApplicationLifetime single)
            //    {
            //        single.MainView = nativeControl;
            //    }
            //    else if (Avalonia.Application.Current is ITestApplication testApplication)
            //    {
            //        testApplication.Window.Content = nativeControl;
            //    }
            //    else
            //    {
            //        throw new NotSupportedException($"Unsupported application lifetime '{Avalonia.Application.Current.ApplicationLifetime.GetType().FullName}'");
            //    }
            //}
        }
    }

    /// <summary>
    /// This method is executed before the rendering. It can be used to set resources, for example.
    /// </summary>
    protected virtual void Configure() { }

    protected virtual ComponentToRender GetComponentToRender()
    {
        if (WrapperComponentType is null)
        {
            return new ComponentToRender(ComponentType, null);
        }
        else
        {
            if (ComponentType is null)
                throw new InvalidOperationException($"{nameof(WrapperComponentType)} is set, but {nameof(ComponentType)} is not.");

            var parameters = new Dictionary<string, object?>
            {
                ["ChildContent"] = RenderFragments.FromComponentType(ComponentType)
            };
            return new ComponentToRender(WrapperComponentType, parameters);
        }
    }
}

public class BlazorBindingsApplication<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T> : BlazorBindingsApplication
    where T : IComponent
{
    public override void Initialize(IServiceProvider serviceProvider)
    {
        ComponentType = typeof(T);

        base.Initialize(serviceProvider);
    }
}
