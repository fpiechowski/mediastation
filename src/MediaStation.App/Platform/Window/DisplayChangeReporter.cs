using System;
using System.Collections.Generic;
using System.Threading;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// The answer of App to a change of the screen (DW-40). On <see cref="IDisplayChangeSource.Changed"/> it first calls <c>onChanged</c> (the keyboard port, which puts
/// an open keyboard again on the monitor of the shell through its own queue), then asks the window's thread to read <see cref="DisplayLayout"/> and write one
/// <c>displayChanged</c> entry, so the acceptance on the target machine can see from the log whether the shell and the window in front cover the new screen. A turn of
/// the TV raises several changes, so there is one entry per change and the last one of a series is the one that counts. Nothing here changes a window or the session
/// (AD-3, AD-4): no throw reaches the source, and a failed read leaves the entry with <c>null</c> fields and <c>error</c>.
/// </summary>
internal sealed class DisplayChangeReporter : IDisposable
{
    /// <summary>Source of the entry.</summary>
    public const string Src = "window";

    private readonly IDisplayChangeSource _source;
    private readonly Func<DisplayLayout> _read;
    private readonly global::System.Action? _onChanged;
    private readonly global::System.Action<global::System.Action> _runOnWindowThread;
    private readonly ILog _log;
    private long _seq;
    private volatile bool _disposed;

    /// <param name="source">The signal; the reporter subscribes in the constructor, and the caller starts it.</param>
    /// <param name="read">Reads the layout; runs on the window's thread. It may throw.</param>
    /// <param name="onChanged">Called at once, on the thread of the signal; <c>null</c> when there is no keyboard window.</param>
    /// <param name="runOnWindowThread">Runs the delegate on the window's thread, after the caller returns.</param>
    public DisplayChangeReporter(IDisplayChangeSource source, Func<DisplayLayout> read, global::System.Action? onChanged, global::System.Action<global::System.Action> runOnWindowThread, ILog log)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(runOnWindowThread);
        ArgumentNullException.ThrowIfNull(log);

        _source = source;
        _read = read;
        _onChanged = onChanged;
        _runOnWindowThread = runOnWindowThread;
        _log = log;
        _source.Changed += OnChanged;
    }

    /// <summary>Unsubscribes and releases the source.</summary>
    public void Dispose()
    {
        _disposed = true;
        _source.Changed -= OnChanged;
        _source.Dispose();
    }

    private void OnChanged()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _onChanged?.Invoke();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Warn("displayChangeKeyboardFailed", ex);
        }

        try
        {
            _runOnWindowThread(ReadAndLog);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The window thread is gone (shutdown): there is nobody to read for, and the entry says why none was written.
            Warn("displayChangeReportFailed", ex);
        }
    }

    /// <summary>On the window's thread: one entry for one change.</summary>
    private void ReadAndLog()
    {
        if (_disposed)
        {
            return;
        }

        var seq = Interlocked.Increment(ref _seq);
        try
        {
            DisplayLayout layout;
            Dictionary<string, object?> data;
            try
            {
                layout = _read();
                data = new Dictionary<string, object?>(layout.Data(seq));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                layout = new DisplayLayout(null, null, null, null);
                data = new Dictionary<string, object?>(layout.Data(seq)) { ["error"] = ex.GetType().Name };
            }

            _log.Info(Src, "displayChanged", data);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Warn("displayChangeReportFailed", ex);
        }
    }

    private void Warn(string msg, Exception ex) =>
        _log.Warn(Src, msg, new Dictionary<string, object?> { ["error"] = ex.GetType().Name });
}
