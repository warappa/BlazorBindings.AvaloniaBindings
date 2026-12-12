using System.Reflection;
using BlazorBindings.AvaloniaBindings.Elements.Handlers;

namespace BlazorBindings.AvaloniaBindings;

/// <summary>
/// An Avalonia control that renders a Blazor component, so components can be used inside XAML views or
/// code-created control trees (e.g. to migrate an app screen by screen):
/// <code>
/// &lt;bb:BlazorHost ComponentType="{x:Type views:SuppliesView}" /&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>
/// The component is rendered while the host is attached to the logical tree, and removed (disposed) when it is
/// detached. Attaching it again renders a new component instance.
/// </para>
/// <para>
/// If the component has a <c>DataContext</c> parameter (e.g. it derives from <see cref="DataContextComponent{TDataContext}"/>),
/// the host passes its own, usually inherited, Avalonia <c>DataContext</c> into it, as a view gets its view model in
/// Avalonia. Then the component is rendered only while the data context is not <see langword="null"/>, and gets the
/// new value when it changes. A <c>DataContext</c> in <see cref="Parameters"/> takes precedence.
/// </para>
/// <para>
/// The application must be set up with <c>UseAvaloniaBlazorBindings</c> and implement
/// <see cref="IAvaloniaBlazorApplication"/> (e.g. derive from <see cref="BlazorBindingsApplication"/>, which renders
/// no root component of its own if <see cref="BlazorBindingsApplication.ComponentType"/> is not set).
/// </para>
/// <para>
/// The component's root elements become the host's <see cref="AC.Panel.Children"/>, which the host manages: don't
/// add children yourself.
/// </para>
/// </remarks>
public class BlazorHost : AC.Panel
{
    private const string DataContextParameterName = "DataContext";

    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    private Type? _componentType;
    private IReadOnlyDictionary<string, object?>? _parameters;
    private bool _hasDataContextParameter;

    private BlazorHostHandler? _handler;
    private IComponent? _component;
    private bool _isAttached;

    /// <summary>
    /// The type of the component to render. Changing it replaces the rendered component, which gets the current
    /// <see cref="Parameters"/>: to change both while the host is attached, use <see cref="SetComponent"/>.
    /// </summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type? ComponentType
    {
        get => _componentType;
        set
        {
            if (_componentType == value)
                return;

            SetComponent(value, _parameters);
        }
    }

    /// <summary>
    /// The component's parameters, by name. Assigning a new dictionary passes its values to the rendered component,
    /// which keeps its state; parameters that are no longer in it keep their last values (like Blazor parameters
    /// that are no longer supplied). Changing the dictionary itself is not tracked: assign a new one.
    /// </summary>
    public IReadOnlyDictionary<string, object?>? Parameters
    {
        get => _parameters;
        set
        {
            if (ReferenceEquals(_parameters, value))
                return;

            _parameters = value;
            Update();
        }
    }

    /// <summary>
    /// Replaces the rendered component with a component of <paramref name="componentType"/> and these parameters.
    /// </summary>
    public void SetComponent([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type? componentType, IReadOnlyDictionary<string, object?>? parameters)
    {
        RemoveComponent();
        _componentType = componentType;
        _hasDataContextParameter = HasDataContextParameter(componentType);
        _parameters = parameters;
        RenderComponent();
    }

    /// <summary>The rendered component, or <see langword="null"/> while none is rendered.</summary>
    public IComponent? Component => _component;

    protected override void OnAttachedToLogicalTree(global::Avalonia.LogicalTree.LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        _isAttached = true;
        RenderComponent();
    }

    protected override void OnDetachedFromLogicalTree(global::Avalonia.LogicalTree.LogicalTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        RemoveComponent();
        base.OnDetachedFromLogicalTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (UsesOwnDataContext)
            Update();
    }

    private static bool HasDataContextParameter([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type? componentType)
    {
        // GetProperties rather than GetProperty: a component may hide an inherited DataContext with 'new'.
        return componentType?.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Any(p => p.Name == DataContextParameterName && p.IsDefined(typeof(ParameterAttribute))) == true;
    }

    /// <summary>Whether the component gets the host's DataContext (not one given in <see cref="Parameters"/>).</summary>
    private bool UsesOwnDataContext => _hasDataContextParameter && _parameters?.ContainsKey(DataContextParameterName) != true;

    private bool CanRender => _isAttached && _componentType is not null && !(UsesOwnDataContext && DataContext is null);

    private static AvaloniaBlazorBindingsRenderer GetRenderer()
    {
        if (global::Avalonia.Application.Current is not IAvaloniaBlazorApplication application)
        {
            throw new InvalidOperationException(
                $"{nameof(BlazorHost)} needs an application that implements {nameof(IAvaloniaBlazorApplication)} " +
                $"(e.g. derives from {nameof(BlazorBindingsApplication)}) and is set up with " +
                $"{nameof(AvaloniaAppBuilderExtensions.UseAvaloniaBlazorBindings)}().");
        }

        return application.ServiceProvider.GetRequiredService<AvaloniaBlazorBindingsRenderer>();
    }

    private Dictionary<string, object?>? GetParameterDictionary()
    {
        var parameters = _parameters is null ? null : new Dictionary<string, object?>(_parameters);

        if (UsesOwnDataContext)
        {
            parameters ??= new();
            parameters[DataContextParameterName] = DataContext;
        }

        return parameters;
    }

    /// <summary>Brings the rendered component in line with the parameters and the data context.</summary>
    private void Update()
    {
        if (!CanRender)
            RemoveComponent();
        else if (_handler is null)
            RenderComponent();
        else
            UpdateParameters();
    }

    private async void RenderComponent()
    {
        if (!CanRender || _handler is not null)
            return;

        var handler = new BlazorHostHandler(this);
        _handler = handler;
        var parameters = _parameters;
        var dataContext = DataContext;

        // The task completes after the first render, including async initialization; the component's elements
        // are added to the host while it renders.
        var component = await GetRenderer().AddComponent(_componentType!, handler, GetParameterDictionary());

        if (component is null)
            return; // Rendering failed and the renderer's exception handling didn't rethrow.

        if (_handler != handler)
        {
            // Removed (detached or replaced) while rendering.
            GetRenderer().RemoveRootComponent(component);
            return;
        }

        _component = component;

        // Parameters or data context changed while rendering.
        if (!ReferenceEquals(parameters, _parameters) || (UsesOwnDataContext && !ReferenceEquals(dataContext, DataContext)))
            UpdateParameters();
    }

    private async void UpdateParameters()
    {
        // While the first render is pending, RenderComponent applies changes when it completes.
        if (_component is not null)
            await GetRenderer().SetRootComponentParametersAsync(_component, GetParameterDictionary());
    }

    private void RemoveComponent()
    {
        if (_handler is null)
            return;

        _handler.IsActive = false;
        _handler = null;

        // A component that is still rendering is removed when its first render completes (see RenderComponent).
        if (_component is not null)
        {
            var component = _component;
            _component = null;
            GetRenderer().RemoveRootComponent(component);
        }

        Children.Clear();
    }
}
