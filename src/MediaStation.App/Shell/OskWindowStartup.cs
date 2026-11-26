using System;
using System.Collections.Generic;
using MediaStation.Core.Logging;

namespace MediaStation.App.Shell;

/// <summary>
/// The guard around the creation of the keyboard window at the start of App (AD-9, ticket 11.16, DW-235). A window that cannot be built, get its handle or be shown
/// must not stop the start: the shell is already on the screen, and without the Orchestrator loop it would have no apps and no input. The failure is logged once
/// as <c>oskWindowCreateFailed</c> (<c>error</c>, source <c>osk</c>, the exception and the <c>stage</c> that failed) and the caller starts with a port that has no
/// window. No Win32 and no WPF here, so the three stages are tested with fakes.
/// </summary>
internal static class OskWindowStartup
{
    /// <summary>Source of the keyboard log entries; the same as <c>WindowOskPort.Src</c> (a test pins the two together).</summary>
    public const string Src = "osk";

    /// <summary>The stage names of the <c>stage</c> field of the entry.</summary>
    public const string StageCreate = "create";

    /// <inheritdoc cref="StageCreate"/>
    public const string StageHandle = "handle";

    /// <inheritdoc cref="StageCreate"/>
    public const string StageShow = "show";

    /// <summary>
    /// Builds the window with <paramref name="create"/>, takes its handle with <paramref name="createHandle"/> and shows it with <paramref name="show"/>, in this
    /// order. When one of them throws (but not <see cref="OutOfMemoryException"/>), the entry is logged, the window that already exists goes to
    /// <paramref name="discard"/> (best effort: its own exception is swallowed) and the result is <c>(null, 0)</c>. A window that was created is returned with its
    /// handle only after all three stages succeeded.
    /// </summary>
    public static (TWindow? Window, long Hwnd) Create<TWindow>(
        Func<TWindow> create,
        Func<TWindow, long> createHandle,
        Action<TWindow> show,
        Action<TWindow> discard,
        ILog log)
        where TWindow : class
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(createHandle);
        ArgumentNullException.ThrowIfNull(show);
        ArgumentNullException.ThrowIfNull(discard);
        ArgumentNullException.ThrowIfNull(log);

        TWindow? window = null;
        var stage = StageCreate;
        try
        {
            window = create();
            stage = StageHandle;
            var hwnd = createHandle(window);
            stage = StageShow;
            show(window);
            return (window, hwnd);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Error(Src, "oskWindowCreateFailed", ex, new Dictionary<string, object?> { ["stage"] = stage });
            if (window is not null)
            {
                try
                {
                    discard(window);
                }
                catch (Exception closeError) when (closeError is not OutOfMemoryException)
                {
                    // Best effort: the window is already lost, and its Close must not hide the entry above or stop the start. The entry says a window may still
                    // exist (Review 11.16).
                    log.Warn(Src, "oskWindowDiscardFailed", new Dictionary<string, object?> { ["stage"] = stage }, closeError);
                }
            }

            return (null, 0);
        }
    }
}
