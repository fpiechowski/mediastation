namespace MediaStation.App.Platform.Window;

/// <summary>
/// Visibility of the on-screen keyboard window as the WindowManager sees it (AD-9, AD-15): the one thing that shows and hides it. The keyboard port
/// asks, and the <c>window-manager</c> thread executes through <see cref="OskWindowExecutor"/>. The requests share one FIFO with the window commands
/// (<see cref="WindowManagerQueue"/>), so a hide the port asked for before a <c>ShowShell</c> is executed before it (ticket 8.8, DW-231).
/// </summary>
internal interface IOskWindowVisibility
{
    /// <summary>
    /// The WindowManager did not show the window of the show <see cref="ShowOsk"/> asked for (<c>WindowNotFound</c>, <c>Unexpected</c>, <c>notVisible</c>, or a
    /// port that is dead or not started). Raised on the <c>window-manager</c> thread, or on the caller's when the port is dead; a handler must not block
    /// and must not throw (ticket 8.8, DW-233). It may be raised synchronously on the caller's thread inside <see cref="ShowOsk"/> (a dead port), and the keyboard
    /// port's handler may then run under its own lock, so an implementation must not call back into the port while holding locks.
    /// </summary>
    event global::System.Action<long>? OskShowFailed;

    /// <summary>Queues showing the window <paramref name="hwnd"/> for the show <paramref name="showId"/>: no activation, on top, asynchronous.</summary>
    void ShowOsk(long hwnd, long showId);

    /// <summary>Queues hiding the window <paramref name="hwnd"/> of the show <paramref name="showId"/>.</summary>
    void HideOsk(long hwnd, long showId);
}
