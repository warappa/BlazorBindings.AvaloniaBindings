namespace BlazorBindings.AvaloniaBindings;

public interface INavigation
{
    /// <summary>
    /// Snapshot of the native pages currently shown as modals, bottom first.
    /// </summary>
    public IReadOnlyList<AC.Control> ModalStack { get; }

    /// <summary>
    /// Snapshot of the native pages on the navigation stack, root first.
    /// </summary>
    public IReadOnlyList<AC.Control> NavigationStack { get; }

    /// <summary>
    /// Performs URI-based Shell navigation. This method is only available for Shell-based applications.
    /// </summary>
    /// <param name="uri">URI to navigate to.</param>
    /// <param name="parameters">Additional parameters to set for component.</param>
    /// <param name="animated">Whether to animate the navigation.</param>
    Task NavigateToAsync(string uri, Dictionary<string, object?>? parameters = null, bool animated = true);

    Task PopAsync(bool animated = true);
    
    Task PopToRootAsync(bool animated = true);

    Task PopModalAsync(bool animated = true);

    /// <summary>
    /// Push page component from the <paramref name="renderFragment"/> to the Navigation Stack.
    /// </summary>
    /// <remarks>Experimental API, subject to change.</remarks>
    Task PushAsync(RenderFragment renderFragment, bool animated = true);

    /// <summary>
    /// Push page component <typeparamref name="T"/> to the Navigation Stack.
    /// </summary>
    Task PushAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(Dictionary<string, object?>? arguments = null, bool animated = true) where T : IComponent;

    /// <summary>
    /// Push page component from the <paramref name="renderFragment"/> to the Modal Stack.
    /// </summary>
    /// <remarks>Experimental API, subject to change.</remarks>
    Task PushModalAsync(RenderFragment renderFragment, bool animated = true);

    /// <summary>
    /// Push page component <typeparamref name="T"/> to the Modal Stack.
    /// </summary>
    Task PushModalAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(Dictionary<string, object?>? arguments = null, bool animated = true) where T : IComponent;
}