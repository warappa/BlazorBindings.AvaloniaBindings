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
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    private Type? _componentType;
    private IReadOnlyDictionary<string, object?>? _parameters;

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

            _componentType = value;
            RemoveComponent();
            RenderComponent();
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
            UpdateParameters();
        }
    }

    /// <summary>
    /// Replaces the rendered component with a component of <paramref name="componentType"/> and these parameters.
    /// </summary>
    public void SetComponent([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type? componentType, IReadOnlyDictionary<string, object?>? parameters)
    {
        RemoveComponent();
        _componentType = componentType;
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

    private Dictionary<string, object?>? GetParameterDictionary() => _parameters is null ? null : new(_parameters);

    private async void RenderComponent()
    {
        if (!_isAttached || _componentType is null || _handler is not null)
            return;

        var handler = new BlazorHostHandler(this);
        _handler = handler;
        var parameters = _parameters;

        // The task completes after the first render, including async initialization; the component's elements
        // are added to the host while it renders.
        var component = await GetRenderer().AddComponent(_componentType, handler, GetParameterDictionary());

        if (component is null)
            return; // Rendering failed and the renderer's exception handling didn't rethrow.

        if (_handler != handler)
        {
            // Removed (detached or replaced) while rendering.
            GetRenderer().RemoveRootComponent(component);
            return;
        }

        _component = component;

        if (!ReferenceEquals(parameters, _parameters))
            UpdateParameters();
    }

    private async void UpdateParameters()
    {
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
