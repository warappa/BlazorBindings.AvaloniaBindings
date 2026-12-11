namespace BlazorBindings.AvaloniaBindings;

public interface INavigation
{
    /// <summary>
    /// Snapshot of the modal pages of the active navigation page, bottom first. Pushed content that is not a page is
    /// shown in a <see cref="AC.ContentPage"/>. Empty if there is no active navigation page.
    /// </summary>
    public IReadOnlyList<AC.Page> ModalStack { get; }

    /// <summary>
    /// Snapshot of the navigation stack of the active navigation page, root first. Pushed content that is not a page is
    /// shown in a <see cref="AC.ContentPage"/>. Empty if there is no active navigation page.
    /// </summary>
    /// <remarks>
    /// Navigation applies to the innermost active <see cref="AC.NavigationPage"/>: the one the visible page belongs to
    /// (e.g. the navigation page of the selected tab of a tabbed page).
    /// </remarks>
    public IReadOnlyList<AC.Page> NavigationStack { get; }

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