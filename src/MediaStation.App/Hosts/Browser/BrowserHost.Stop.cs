using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    private static readonly TimeSpan GracefulCloseTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan KillExitTimeout = TimeSpan.FromSeconds(5);

    private void WatchExit(Session session, IHostProcess process)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);

                // DW-3: wyjście zgłasza ten, kto pierwszy zaznaczy zamykanie; Stop po nim nie wysyła drugiego faktu.
                // Zajęcie, wyrejestrowanie i ProcessExited w jednej sekcji pod `_gate` hosta: Stop, który widzi zgłoszone
                // wyjście (wpis albo flagę sesji, oba czytane pod `_gate` hosta), wysyła swój wynik zawsze po tym fakcie.
                // `_post` tylko wkłada do kolejki pętli, więc nie blokuje pod zamkiem.
                CdpSession? cdp;
                lock (_gate)
                {
                    if (!session.TryMarkExited(out cdp))
                    {
                        return;
                    }

                    if (_sessions.TryGetValue(session.AppId, out var current) && ReferenceEquals(current, session))
                    {
                        _sessions.Remove(session.AppId);
                        _exitsReported.Add(session.AppId);
                    }

                    _log.Info(Src, "processExited", new Dictionary<string, object?>
                    {
                        ["appId"] = session.AppId,
                        ["exitCode"] = process.ExitCode,
                    });
                    _post(new ProcessExited(session.AppId));
                }

                // Po ProcessExited: zamknięte CDP i anulowane łączenie albo reconnect odpowiedzą dopiero teraz.
                cdp?.Dispose();
                ReleaseWindows(session);
                session.CancelStart();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _log.Error(Src, "browserWatchFailed", ex, new Dictionary<string, object?> { ["appId"] = session.AppId });
            }
        });
    }

    private async Task StopCoreAsync(StopApp command)
    {
        try
        {
            Session? session;
            bool exitReported;
            lock (_gate)
            {
                _sessions.Remove(command.AppId, out session);
                exitReported = _exitsReported.Remove(command.AppId);
            }

            if (session is not null)
            {
                await StopSessionAsync(session).ConfigureAwait(false);

                // Flaga pod `_gate` hosta: watcher ustawia ją i wysyła ProcessExited w jednej sekcji, więc widziana flaga
                // znaczy, że fakt już jest w kolejce przed CommandCompleted tego stopu.
                lock (_gate)
                {
                    exitReported |= session.ExitReported;
                }
            }

            // DW-3: watcher zgłosił już wyjście tego procesu; drugi ProcessExited zamknąłby kolejny start aplikacji.
            if (exitReported)
            {
                _log.Info(Src, "exitAlreadyReported", new Dictionary<string, object?>
                {
                    ["appId"] = command.AppId,
                    ["cmdId"] = command.CmdId,
                });
            }
            else
            {
                _post(new ProcessExited(command.AppId));
            }

            _post(new CommandCompleted(command.CmdId));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    /// <summary>
    /// Zamknięcie CDP, łagodne zamknięcie okna głównego (do 3 s), potem zabicie całego drzewa procesów i czekanie do 5 s
    /// na wyjście korzenia, żeby kontrola profilu i portu ponownego startu nie widziała starej przeglądarki.
    /// A website tile with more than one window gets <c>WM_CLOSE</c> on each of them instead (AD-31).
    /// </summary>
    private async Task StopSessionAsync(Session session)
    {
        session.StopRequested = true;
        var cdp = session.MarkStopping();
        session.CancelStart();
        cdp?.Dispose();
        ReleaseWindows(session);
        if (session.Process is not { } process)
        {
            return;
        }

        if (session.Website && ReadWindows(process.Id) is { Count: > 1 } windows)
        {
            foreach (var hwnd in windows)
            {
                _closeWindow(hwnd);
            }
        }
        else
        {
            process.CloseMainWindow();
        }

        using (var grace = new CancellationTokenSource(GracefulCloseTimeout, _time))
        {
            try
            {
                await process.WaitForExitAsync(grace.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Okno nie zamknęło się w 3 s: zostaje zabicie drzewa.
            }
        }

        process.KillTree();
        using var killed = new CancellationTokenSource(KillExitTimeout, _time);
        try
        {
            await process.WaitForExitAsync(killed.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Korzeń nie zakończył się w 5 s po zabiciu drzewa: stop i tak się kończy, a ślad zostaje w logu.
            _log.Warn(Src, "processKillTimedOut", new Dictionary<string, object?>
            {
                ["appId"] = session.AppId,
                ["pid"] = process.Id,
                ["timeoutSeconds"] = KillExitTimeout.TotalSeconds,
            });
        }
    }
}
