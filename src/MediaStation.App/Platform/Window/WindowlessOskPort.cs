using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// The keyboard port of an App whose keyboard window could not be created (AD-9, ticket 11.16, DW-235; the cause is the <c>oskWindowCreateFailed</c> entry of the
/// start). It has no window and no WindowManager call, but it never leaves the <c>osk</c> mode open: the Orchestrator holds the show and the <c>osk</c> routing
/// after <see cref="Show"/>, Back and "Done" only come from the panel, and without a panel the remote would swallow every key until Home. So every show is closed
/// the way <see cref="WindowOskPort"/> closes one the WindowManager could not show: one <c>oskShowFailed</c> (<c>warn</c>, <c>showId</c> and <c>closed: false</c>) and one
/// <see cref="OskCloseRequested"/> with <see cref="OskCloseKey.Back"/>, posted to the Orchestrator. The other commands change nothing. No text reaches any sink.
/// </summary>
internal sealed class WindowlessOskPort : IOskPort, IDisposable
{
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private volatile bool _disposed;

    /// <param name="post">The Orchestrator loop (<c>loop.Post</c>): receives <see cref="OskCloseRequested"/>.</param>
    /// <param name="log">The App log; the entry has the same source as the entries of <see cref="WindowOskPort"/>.</param>
    public WindowlessOskPort(Action<IOrchestratorMessage> post, ILog log)
    {
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);

        _post = post;
        _log = log;
    }

    /// <inheritdoc />
    public void Show(ShowOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (_disposed)
        {
            return;
        }

        try
        {
            _log.Warn(WindowOskPort.Src, "oskShowFailed", new Dictionary<string, object?>
            {
                ["showId"] = command.ShowId,
                ["closed"] = false,
            });
            _post(new OskCloseRequested(command.ShowId, OskCloseKey.Back));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // AD-4: no exception crosses the port. The post of a loop that is already gone is the only way here.
            _log.Error(WindowOskPort.Src, "oskWindowlessCloseFailed", ex, new Dictionary<string, object?> { ["showId"] = command.ShowId });
        }
    }

    /// <inheritdoc />
    public void Hide(HideOsk command)
    {
    }

    /// <inheritdoc />
    public void SetTarget(SetOskTarget command)
    {
    }

    /// <inheritdoc />
    public void Deliver(SendOskAction command)
    {
    }

    /// <inheritdoc />
    public void FocusDone(FocusOskDone command)
    {
    }

    /// <inheritdoc />
    public void SetLanguage(SetLanguage command)
    {
    }

    /// <inheritdoc />
    public void Dispose() => _disposed = true;
}
