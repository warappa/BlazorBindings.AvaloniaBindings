using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.AspNetCore.Components.RenderTree;
using System.Threading.Tasks;

namespace BlazorBindings.AvaloniaBindings;

public class BlazorBindingsApplication : Application, IAvaloniaBlazorApplication
{
    private IServiceProvider? _serviceProvider;

    public BlazorBindingsApplication()
    {
    }

    /// <exception cref="InvalidOperationException">The application has not been initialized yet.</exception>
    public IServiceProvider ServiceProvider => _serviceProvider ?? throw NotInitialized();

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
    }

    public override void OnFrameworkInitializationCompleted()
    {
        InitializeRoot();

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Renders the root component (<see cref="ComponentType"/>) into the main window / main view.
    /// </summary>
    /// <remarks>
    /// Navigation needs a <c>NavigationPage</c> in the rendered component tree, e.g. as the root component.
    /// </remarks>
    internal void InitializeRoot()
    {
        if (WrapperComponentType is not null)
        {
            var navigation = ServiceProvider.GetService<INavigation>();
            (navigation as BlazorNavigation)?.SetWrapperComponentType(WrapperComponentType);
        }

        if (this is ITestApplication { Window: null } testApplication)
        {
            testApplication.Window = new Window();
            testApplication.Window.Show();
        }

        RenderComponent(false);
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
