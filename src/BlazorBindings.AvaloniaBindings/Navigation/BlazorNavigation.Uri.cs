using Microsoft.AspNetCore.Components.Routing;
using System.Globalization;
using System.Reflection;

namespace BlazorBindings.AvaloniaBindings;

public partial class BlazorNavigation
{
    private bool _isRouterRendered;
    private TaskCompletionSource<RouteData?>? _waitForRouteSource;

    /// <summary>
    /// Performs URI-based navigation.
    /// </summary>
    /// <param name="uri">URI to navigate to.</param>
    /// <param name="parameters">Additional parameters to set for component.</param>
    /// <param name="animated">Whether to animate the navigation.</param>
    public async Task NavigateToAsync(string uri, Dictionary<string, object?>? parameters = null, bool animated = true)
    {
        ArgumentNullException.ThrowIfNull(uri);

        // I cannot use Blazor's route discovery directly as it is internal.
        // Instead, I render Router internally with callbacks to get navigated page and parameters.
        if (!_isRouterRendered)
        {
            await RenderRouter();
            _isRouterRendered = true;
        }

        var routeTask = WaitForRoute();
        _navigationManager.NavigateTo(uri);
        var route = await routeTask;

        if (route is not null)
        {
            var pars = GetParameters(route, parameters);
            await Navigate(route.PageType, pars, NavigationTarget.Navigation, animated);
        }
        else
        {
            throw new InvalidOperationException($"The route '{uri}' is not registered. Register page routes using the '@page' directive in the page.");
        }
    }

    private Dictionary<string, object?>? GetParameters(RouteData routeData, Dictionary<string, object?>? additionalParameters)
    {
        if (routeData.RouteValues?.Count is not > 0 && additionalParameters?.Count is not > 0)
            return null;

        var result = new Dictionary<string, object?>();

        if (routeData.RouteValues is not null)
        {
            foreach (var (key, value) in ConvertParameters(routeData.PageType, routeData.RouteValues))
            {
                result.Add(key, value);
            }
        }

        if (additionalParameters is not null)
        {
            foreach (var (key, value) in additionalParameters)
            {
                if (value is not null)
                    result.Add(key, value);
            }
        }

        return result;
    }

    // This method is only needed for backward-compatibility - to allow assigning non-string parameters without 
    // specifying Route constraints. It should probably be removed in future versions.
    private static Dictionary<string, object?> ConvertParameters([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type componentType, IReadOnlyDictionary<string, object?> parameters)
    {
        var convertedParameters = new Dictionary<string, object?>();

        foreach (var keyValue in parameters)
        {
            var value = keyValue.Value;

            if (value is string stringValue)
            {
                var propertyType = componentType.GetProperty(keyValue.Key)?.PropertyType ?? typeof(string);
                if (!StringConverter.TryParse(propertyType, stringValue, CultureInfo.InvariantCulture, out var parsedValue))
                {
                    throw new InvalidOperationException($"The value {keyValue.Value} can not be converted to a {propertyType.Name}");
                }

                convertedParameters[keyValue.Key] = parsedValue;
            }
            else
            {
                convertedParameters[keyValue.Key] = value;
            }

        }

        return convertedParameters;
    }

    // Router's parameters are set through the renderer (reflection). The only annotated one, NotFoundPage, always
    // gets NotFoundMarker, which the DynamicDependency keeps, so the requirement of its setter (IL2111, analyzer)
    // and backing field (IL2110, ILLink) is met.
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(NotFoundMarker))]
    [UnconditionalSuppressMessage("Trimming", "IL2111", Justification = "Router.NotFoundPage is always NotFoundMarker, which is preserved via DynamicDependency.")]
    [UnconditionalSuppressMessage("Trimming", "IL2110", Justification = "Router.NotFoundPage is always NotFoundMarker, which is preserved via DynamicDependency.")]
    private async Task<Router> RenderRouter()
    {
        // An unmatched route renders Found with the NotFoundPage type: map it back to "not found".
        RenderFragment<RouteData> found = data => _ => _waitForRouteSource?.TrySetResult(
            data.PageType == typeof(NotFoundMarker) ? null : data);

        (var router, _) = await _renderer.AddRootComponent<Router>(new()
        {
            [nameof(Router.AppAssembly)] = GetDefaultAssembly(),
            [nameof(Router.NotFoundPage)] = typeof(NotFoundMarker),
            [nameof(Router.Found)] = found
        });

        return router;
    }

    private async Task<RouteData?> WaitForRoute()
    {
        var waitForRouteSource = new TaskCompletionSource<RouteData?>();
        _waitForRouteSource = waitForRouteSource;
        var routeData = await waitForRouteSource.Task;
        _waitForRouteSource = null;
        return routeData;
    }

    /// <summary>
    /// Marks an unmatched route. Router requires the NotFoundPage type to have a route; it lives in this
    /// library's assembly, which is not part of the app's route table, so it can never be navigated to.
    /// It is never rendered either: the Found callback only reports it.
    /// </summary>
    [Route("/__blazorbindings/not-found")]
    private sealed class NotFoundMarker : IComponent
    {
        public void Attach(RenderHandle renderHandle) { }
        public Task SetParametersAsync(ParameterView parameters) => Task.CompletedTask;
    }

    private static Assembly GetDefaultAssembly()
    {
        var appType = (global::Avalonia.Application.Current ?? throw new InvalidOperationException("There is no current Avalonia application.")).GetType();
        var assembly = appType.IsGenericType && appType.GetGenericTypeDefinition() == typeof(BlazorBindingsApplication<>)
            ? appType.GenericTypeArguments[0].Assembly
            : appType.Assembly;
        return assembly;
    }

}
