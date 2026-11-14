using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Executes the keyboard window's visibility on the WindowManager thread (AD-9, AD-15) over <see cref="IWindowApi"/>: <c>SetWindowPos(HWND_TOPMOST,
/// ... SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_ASYNCWINDOWPOS)</c> to show and <c>ShowWindowAsync(SW_HIDE)</c> to hide, never <c>SW_SHOW</c>, <c>SetForegroundWindow</c> or
/// <c>SetActiveWindow</c>. Each leaves one entry (<c>oskWindowShown</c> with the timings, <c>oskWindowHidden</c>) with no text. Does not throw (AD-4).
/// </summary>
internal sealed class OskWindowExecutor
{
    /// <summary>Upper bound on the polls (tests inject an empty delay, so the clock alone would not end the loop); the 200 ms limit is the wall clock below.</summary>
    private const int VisiblePolls = 40;

    private static readonly TimeSpan VisibleLimit = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan VisiblePollInterval = TimeSpan.FromMilliseconds(5);

    private readonly IWindowApi _api;
    private readonly ILog _log;
    private readonly Action<TimeSpan> _delay;

    public OskWindowExecutor(IWindowApi api, ILog log, Action<TimeSpan>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(log);

        _api = api;
        _log = log;
        _delay = delay ?? Thread.Sleep;
    }

    /// <summary>
    /// Shows the window and polls until the system reports it visible (at most 200 ms), so the entry carries <c>visibleMs</c>: the time from the request
    /// (<paramref name="queuedMs"/> of it spent in the queue) to a visible window. Returns <c>true</c> when the window was shown.
    /// </summary>
    public bool Show(long hwnd, long showId, long queuedMs)
    {
        var data = Entry(hwnd, showId);
        data["queuedMs"] = queuedMs;
        try
        {
            if (!_api.IsWindow(hwnd))
            {
                data["result"] = ErrorCode.WindowNotFound.ToString();
                _log.Warn(OskWindowLog.Src, "oskWindowShown", data);
                return false;
            }

            var started = Stopwatch.GetTimestamp();
            if (!_api.ShowOskWindow(hwnd))
            {
                data["result"] = ErrorCode.Unexpected.ToString();
                _log.Warn(OskWindowLog.Src, "oskWindowShown", data);
                return false;
            }

            // Bounded by the clock as well as by the count: Thread.Sleep(5) sleeps a whole timer tick (~15 ms) on Windows, so 40 polls alone
            // could keep the WindowManager thread for over half a second (DW-231).
            for (var i = 0; i < VisiblePolls && Stopwatch.GetElapsedTime(started) < VisibleLimit && !_api.IsVisible(hwnd); i++)
            {
                _delay(VisiblePollInterval);
            }

            var visible = _api.IsVisible(hwnd);
            data["result"] = visible ? "completed" : "notVisible";
            data["visibleMs"] = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            if (visible)
            {
                _log.Info(OskWindowLog.Src, "oskWindowShown", data);
            }
            else
            {
                _log.Warn(OskWindowLog.Src, "oskWindowShown", data);
            }

            return visible;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(OskWindowLog.Src, "oskWindowShowFailed", ex, data);
            return false;
        }
    }

    /// <summary>Hides the window (<c>ShowWindowAsync(SW_HIDE)</c>); returns <c>true</c> when the system took the command.</summary>
    public bool Hide(long hwnd, long showId)
    {
        var data = Entry(hwnd, showId);
        try
        {
            if (!_api.IsWindow(hwnd))
            {
                data["result"] = ErrorCode.WindowNotFound.ToString();
                _log.Warn(OskWindowLog.Src, "oskWindowHidden", data);
                return false;
            }

            var ok = _api.ShowAsync(hwnd, WindowShow.HideOsk);
            data["result"] = ok ? "completed" : ErrorCode.Unexpected.ToString();
            if (ok)
            {
                _log.Info(OskWindowLog.Src, "oskWindowHidden", data);
            }
            else
            {
                _log.Warn(OskWindowLog.Src, "oskWindowHidden", data);
            }

            return ok;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(OskWindowLog.Src, "oskWindowHideFailed", ex, data);
            return false;
        }
    }

    private static Dictionary<string, object?> Entry(long hwnd, long showId) => new()
    {
        ["showId"] = showId,
        ["hwnd"] = hwnd,
    };
}

/// <summary>Source of the keyboard window's log entries: the WindowManager's own, <c>window</c>.</summary>
internal static class OskWindowLog
{
    public const string Src = WindowCommandExecutor.Src;
}
