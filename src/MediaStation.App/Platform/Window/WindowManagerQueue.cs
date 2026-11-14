using System;
using System.Collections.Concurrent;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Platform.Window;

/// <summary>One request of the keyboard window's visibility, with the moment it was queued (for <c>queuedMs</c> of the entry).</summary>
internal readonly record struct OskVisibilityRequest(bool Show, long Hwnd, long ShowId, long EnqueuedAt);

/// <summary>One item of <see cref="WindowManagerQueue"/>: exactly one of <see cref="Command"/> and <see cref="Osk"/> is set.</summary>
internal readonly record struct WindowManagerWork(WindowCommand? Command, OskVisibilityRequest? Osk);

/// <summary>
/// The one FIFO of the WindowManager (AD-15; ticket 8.8, DW-231): window commands and keyboard visibility requests wait in the order they were queued, so the
/// <c>window-manager</c> thread executes them in that order. Two queues, the commands drained first, would put a <c>HideOsk</c> asked for before a <c>ShowShell</c>
/// after it. Thread-safe: any thread queues, the <c>window-manager</c> thread drains.
/// </summary>
internal sealed class WindowManagerQueue
{
    private readonly ConcurrentQueue<WindowManagerWork> _items = new();

    /// <summary>Number of queued items of both kinds.</summary>
    public int Count => _items.Count;

    /// <summary>Queued window commands and keyboard visibility requests, counted apart (a snapshot, for the shutdown entry).</summary>
    public (int Commands, int OskRequests) CountByKind()
    {
        int commands = 0, osk = 0;
        foreach (var work in _items)
        {
            if (work.Command is not null)
            {
                commands++;
            }
            else
            {
                osk++;
            }
        }

        return (commands, osk);
    }

    public void Enqueue(WindowCommand command) => _items.Enqueue(new WindowManagerWork(command, null));

    public void Enqueue(OskVisibilityRequest request) => _items.Enqueue(new WindowManagerWork(null, request));

    /// <summary>Takes every queued item in the order it was queued, also what is queued while it runs; each goes to the callback of its kind.</summary>
    public void Drain(Action<WindowCommand> command, Action<OskVisibilityRequest> osk)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(osk);

        while (_items.TryDequeue(out var work))
        {
            Run(work, command, osk);
        }
    }

    /// <summary>Takes every queued item to fail it (a thread that ended with work left); a callback that throws costs only its item and goes to <paramref name="failed"/>.</summary>
    public void Fail(Action<WindowCommand> command, Action<OskVisibilityRequest> osk, Action<Exception> failed)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(osk);
        ArgumentNullException.ThrowIfNull(failed);

        while (_items.TryDequeue(out var work))
        {
            try
            {
                Run(work, command, osk);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                failed(ex);
            }
        }
    }

    private static void Run(WindowManagerWork work, Action<WindowCommand> command, Action<OskVisibilityRequest> osk)
    {
        if (work.Command is { } window)
        {
            command(window);
        }
        else if (work.Osk is { } request)
        {
            osk(request);
        }
    }
}
