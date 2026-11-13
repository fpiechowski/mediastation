namespace MediaStation.App.Platform.Window;

/// <summary>
/// Visibility of the on-screen keyboard window as the WindowManager sees it (AD-9, AD-15): the one thing that shows and hides it. The keyboard port
/// asks, and the <c>window-manager</c> thread executes through <see cref="OskWindowExecutor"/>.
/// </summary>
internal interface IOskWindowVisibility
{
    /// <summary>Queues showing the window <paramref name="hwnd"/> for the show <paramref name="showId"/>: no activation, on top, asynchronous.</summary>
    void ShowOsk(long hwnd, long showId);

    /// <summary>Queues hiding the window <paramref name="hwnd"/> of the show <paramref name="showId"/>.</summary>
    void HideOsk(long hwnd, long showId);
}
