using System;
using System.Collections.Generic;
using System.Threading;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Window command executor (AD-15) over <see cref="IWindowApi"/>: schedules the calls, takes the foreground
/// (handoff, else direct, then <c>AttachThreadInput</c>, Alt last), answers <see cref="CommandCompleted"/> or
/// <see cref="CommandFailed"/> and leaves a <c>windowCommand {type, cmdId, hwnd, result}</c> entry, with <c>unlock</c>
/// (<c>handoff</c>, <c>direct</c>, <c>attach</c>, <c>alt</c>) once the foreground was taken and <c>show</c>
/// (<c>minimize</c>, <c>minimizeNoActivate</c>) for a <see cref="MinimizeWindow"/>. Does not throw (AD-4).
/// A minimized Chromium kiosk window comes back without activation (<c>SW_SHOWNOACTIVATE</c>, 14.11), so the restore does not
/// activate it from the Edge thread; only the unlock chain takes the foreground. Other windows keep <c>SW_RESTORE</c>.
/// Knows neither threads nor Win32: called from the WindowManager thread.
/// </summary>
internal sealed class WindowCommandExecutor
{
    /// <summary>Źródło wpisów logu WindowManagera.</summary>
    public const string Src = "window";

    /// <summary>Wartość <c>result</c> dla sukcesu.</summary>
    public const string CompletedResult = "completed";

    private const string UnlockDirect = "direct";
    private const string UnlockAttach = "attach";
    private const string UnlockAlt = "alt";
    private const string UnlockHandoff = "handoff";
    private const string ShowMinimize = "minimize";
    private const string ShowMinimizeNoActivate = "minimizeNoActivate";

    private const int RestorePolls = 10;
    private static readonly TimeSpan RestorePollInterval = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(30);

    private readonly IWindowApi _api;
    private readonly ILog _log;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly Func<long?> _shellHwnd;
    private readonly Action<TimeSpan> _delay;
    private long? _minimizePosted;
    private string? _unlock;
    private string? _show;
    private long? _handoffFrom;

    public WindowCommandExecutor(
        IWindowApi api,
        ILog log,
        Action<IOrchestratorMessage> post,
        Func<long?> shellHwnd,
        Action<TimeSpan>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(shellHwnd);

        _api = api;
        _log = log;
        _post = post;
        _shellHwnd = shellHwnd;
        _delay = delay ?? Thread.Sleep;
    }

    /// <summary>Wykonuje komendę, loguje wynik i wkłada <see cref="CommandCompleted"/>/<see cref="CommandFailed"/> do kolejki; nie rzuca.</summary>
    public void Execute(WindowCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        // Uchwyt z samej komendy, żeby wpis logu niósł go także po wyjątku; ShowShell dopisuje własny w `Run`.
        long? hwnd = command switch
        {
            MinimizeWindow minimize => minimize.Hwnd,
            ActivateWindow activate => activate.Hwnd,
            _ => ShellHwndOrNull(),
        };
        ErrorCode? error;
        _unlock = null;
        _show = null;

        // A handoff from a minimized foreground window is consumed by the next command, whatever it is: only a ShowShell
        // that follows the minimize directly waits for it, so a stale one never delays a later Home.
        var handoffFrom = _handoffFrom;
        _handoffFrom = null;
        try
        {
            (hwnd, error) = Run(command, hwnd, handoffFrom);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            error = ErrorCode.Unexpected;
            _log.Error(Src, "windowCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        }

        try
        {
            Report(command, hwnd, error);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Raport nie może przepuścić wyjątku przez granicę portu (AD-4).
            _log.Error(Src, "windowCommandReportFailed", ex);
        }
    }

    private long? ShellHwndOrNull()
    {
        try
        {
            return _shellHwnd();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private (long? Hwnd, ErrorCode? Error) Run(WindowCommand command, long? hwnd, long? handoffFrom) => command switch
    {
        MinimizeWindow minimize => (minimize.Hwnd, Minimize(minimize.Hwnd)),
        ActivateWindow activate => (activate.Hwnd, Activate(activate.Hwnd)),
        ShowShell => ShowShellWindow(handoffFrom),
        ReportForeground => ReportForegroundWindow(),
        _ => (hwnd, ErrorCode.Unexpected),
    };

    /// <summary>Świeża obserwacja okna na wierzchu: <see cref="ForegroundChanged"/> idzie przed <see cref="CommandCompleted"/>.</summary>
    private (long? Hwnd, ErrorCode? Error) ReportForegroundWindow()
    {
        var window = _api.GetForeground();
        _post(new ForegroundChanged(window.Hwnd, window.Pid));
        return (window.Hwnd, null);
    }

    private ErrorCode? Minimize(long hwnd)
    {
        if (!_api.IsWindow(hwnd))
        {
            return ErrorCode.WindowNotFound;
        }

        // The window on top is minimized with SW_MINIMIZE: its own thread then passes the foreground to the next window in the Z-order
        // (the shell below it) with no input event, so Home sends no key to the app it leaves (DW-306). Any other window keeps
        // SW_SHOWMINNOACTIVE, so minimizing never steals the window the user picked.
        var onTop = _api.GetForeground().Hwnd == hwnd;
        _show = onTop ? ShowMinimize : ShowMinimizeNoActivate;
        if (!_api.ShowAsync(hwnd, onTop ? WindowShow.Minimize : WindowShow.MinimizeNoActivate))
        {
            return ErrorCode.Unexpected;
        }

        _minimizePosted = hwnd;
        if (onTop)
        {
            _handoffFrom = hwnd;
        }

        return null;
    }

    /// <summary>
    /// <see cref="IWindowApi.ShowAsync"/> tylko wysyła minimalizację do wątku okna. Tuż po niej okno nie jest jeszcze <c>iconic</c>, więc aktywacja pominęłaby Restore,
    /// a minimalizacja wylądowałaby po niej i okno zostałoby schowane (20 na 20 prób, ran on UM760). Tak idą reszta opuszczenia i powrót tej samej aplikacji, w jednej partii komend.
    /// </summary>
    private void WaitForPostedMinimize(long hwnd)
    {
        if (_minimizePosted != hwnd)
        {
            return;
        }

        _minimizePosted = null;
        for (var i = 0; i < RestorePolls && !_api.IsIconic(hwnd); i++)
        {
            _delay(RestorePollInterval);
        }
    }

    private ErrorCode? Activate(long hwnd)
    {
        if (!_api.IsWindow(hwnd))
        {
            return ErrorCode.WindowNotFound;
        }

        WaitForPostedMinimize(hwnd);
        bool? kiosk = null;
        if (_api.IsIconic(hwnd))
        {
            // The kiosk window comes back without activation (14.11): SW_RESTORE activates it from the Edge thread, Windows denies that
            // (the foreground is the shell) and flashes the taskbar button, which uncovers the taskbar. The first entry sends no show
            // command, so the re-entry now differs from it only by this one step. Other windows keep SW_RESTORE.
            kiosk = _api.IsChromiumKiosk(hwnd);
            if (!_api.ShowAsync(hwnd, kiosk.Value ? WindowShow.RestoreNoActivate : WindowShow.Restore))
            {
                return ErrorCode.Unexpected;
            }

            // Restore jest asynchroniczny: krótkie czekanie, żeby foreground nie trafił w jeszcze zminimalizowane okno.
            for (var i = 0; i < RestorePolls && _api.IsIconic(hwnd); i++)
            {
                _delay(RestorePollInterval);
            }

            if (_api.IsIconic(hwnd))
            {
                // Okno nie wróciło z minimalizacji: foreground nie byłby widoczną aktywacją.
                return ErrorCode.Unexpected;
            }
        }

        var foregroundError = TakeForeground(hwnd);
        if (foregroundError is not null)
        {
            return foregroundError;
        }

        // Chromium kiosk musi zostać wyniesiony nad taskbar dopiero po udanym foreground.
        // Inne okna nie są globalnie TOPMOST ani podnoszone przez tę ścieżkę.
        return (kiosk ?? _api.IsChromiumKiosk(hwnd)) && !_api.RaiseAsync(hwnd)
            ? ErrorCode.Unexpected
            : null;
    }

    private (long? Hwnd, ErrorCode? Error) ShowShellWindow(long? handoffFrom)
    {
        var shell = _shellHwnd();
        if (shell is not { } handle || !_api.IsWindow(handle))
        {
            return (shell, ErrorCode.WindowNotFound);
        }

        if (handoffFrom is { } left)
        {
            // The minimize of the window on top is asynchronous: wait (at most 10 x 50 ms) until it is iconic and no longer on top,
            // so its thread has passed the foreground on before the shell is shown and raised.
            for (var i = 0; i < RestorePolls && !(_api.IsIconic(left) && _api.GetForeground().Hwnd != left); i++)
            {
                _delay(RestorePollInterval);
            }
        }

        var show = _api.IsIconic(handle) ? WindowShow.Restore : WindowShow.Show;
        if (!_api.ShowAsync(handle, show) || !_api.RaiseAsync(handle))
        {
            return (handle, ErrorCode.Unexpected);
        }

        if (_api.GetForeground().Hwnd == handle)
        {
            // The shell is already on top (handed over, or Home in shell mode): nothing to unlock, no key to any window.
            _unlock = UnlockHandoff;
            return (handle, null);
        }

        return (handle, TakeForeground(handle));
    }

    /// <summary>
    /// Unlock order when the target is not already on top (see <see cref="ShowShellWindow"/> for the handoff): direct, <c>AttachThreadInput</c>, then Alt
    /// and a retry last. Alt goes to the window that still has the focus, which on Home is the app being left (with Moonlight it reaches the host
    /// desktop through the stream), so it is the last resort (DW-306). The way the foreground was taken stays in <see cref="_unlock"/> for the log entry.
    /// </summary>
    private ErrorCode? TakeForeground(long hwnd)
    {
        if (_api.SetForeground(hwnd))
        {
            _unlock = UnlockDirect;
            return null;
        }

        if (_api.SetForegroundAttached(hwnd))
        {
            _unlock = UnlockAttach;
            return null;
        }

        if (_api.SimulateAlt())
        {
            _delay(RetryDelay);
            if (_api.SetForeground(hwnd))
            {
                _unlock = UnlockAlt;
                return null;
            }
        }

        return ErrorCode.ForegroundDenied;
    }

    private void Report(WindowCommand command, long? hwnd, ErrorCode? error)
    {
        var data = new Dictionary<string, object?>
        {
            ["type"] = command.GetType().Name,
            ["cmdId"] = command.CmdId,
        };

        if (hwnd is { } value)
        {
            data["hwnd"] = value;
        }

        data["result"] = error?.ToString() ?? CompletedResult;
        if (_unlock is { } unlock)
        {
            data["unlock"] = unlock;
        }

        if (_show is { } show)
        {
            data["show"] = show;
        }

        if (error is { } code)
        {
            _log.Warn(Src, "windowCommand", data);
            _post(new CommandFailed(command.CmdId, code));
        }
        else
        {
            _log.Info(Src, "windowCommand", data);
            _post(new CommandCompleted(command.CmdId));
        }
    }
}
