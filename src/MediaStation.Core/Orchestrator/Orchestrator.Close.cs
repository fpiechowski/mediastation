using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

public sealed partial class Orchestrator
{
    private const string CloseTimerOwner = "close";

    /// <summary>Tyle strona ma na przejście przed <see cref="StopApp"/> (AD-7), jak odpowiedź na Back w <see cref="BackPolicy.PageAnswerTimeout"/>: stała protokołu, a nie ustawienie.</summary>
    private static readonly TimeSpan PrepareCloseTimeout = TimeSpan.FromSeconds(3);

    // Zatrzymania aplikacji `web` czekające na wynik `prepareClose` albo termin (AD-7, AD-14). `_pendingStops` zna już ich stop, więc jedyny nowy stan to ta mapa.
    private readonly Dictionary<string, PendingClose> _closes = new(StringComparer.Ordinal);

    /// <summary>
    /// Początek zamknięcia <c>web</c>: komendy, które idą od razu (<see cref="SendPagePrepareClose"/> i termin 3 s).
    /// <paramref name="stop"/> powstał w <see cref="OnStop"/> i wychodzi dopiero po wyniku albo terminie. Stan zmienia wołający, więc strona nigdy nie opóźnia shella.
    /// <paramref name="appFailed"/> (the close started in <c>Failed</c>) rides in the command and in the resolutions of this pending close
    /// (<c>ready</c>, <c>dropped</c>, <c>timeout</c>); a <c>staleAnswer</c> has no pending close and carries <c>false</c>.
    /// <paramref name="adoptionPending"/> (the close started while the adoption waited for the page) rides in the command, where the host
    /// then reports an unreachable page with <c>reason: adoptionPending</c>, and in the pending close, whose deadline ends with the same reason (ticket 12.12, DW-192).
    /// The loop takes the level from that reason.
    /// </summary>
    private List<Command> BeginClose(AppState app, StopApp stop, bool appFailed, bool adoptionPending)
    {
        var prepare = new SendPagePrepareClose(NextCmdId(), app.AppId, appFailed, adoptionPending);
        var timerId = ++_timerId;
        _closes[app.AppId] = new PendingClose(app.AppId, prepare.CmdId, timerId, stop, appFailed, adoptionPending);
        return [prepare, new ScheduleTimer(NextCmdId(), timerId, CloseTimerOwner, _time.GetUtcNow() + PrepareCloseTimeout)];
    }

    /// <summary>Odpowiedź strony (AD-7): tylko <c>cmdId</c> czekającego zamknięcia wypuszcza stop, a inne to stara odpowiedź, tylko ślad w logu.</summary>
    private OrchestratorResult OnCloseReady(PageCloseReady ready) =>
        ResolveClose(ready.AppId, ready.CmdId, CloseOutcome.Ready, null);

    /// <summary><c>prepareClose</c> nie dotarło do strony: odpowiedź już nie przyjdzie, więc stop nie czeka na termin.</summary>
    private OrchestratorResult OnPrepareCloseDropped(PagePrepareCloseDropped dropped) =>
        ResolveClose(dropped.AppId, dropped.CmdId, CloseOutcome.Dropped, dropped.Reason);

    private OrchestratorResult ResolveClose(string appId, long cmdId, CloseOutcome outcome, string? reason)
    {
        if (!_closes.TryGetValue(appId, out var close) || close.PrepareCmdId != cmdId)
        {
            return OrchestratorResult.None with { CloseResolved = new CloseResolved(appId, cmdId, CloseOutcome.StaleAnswer, reason, AppFailed: false) };
        }

        return ReleaseClose(close, outcome, reason);
    }

    /// <summary>Wypuszcza stop czekającego zamknięcia i anuluje termin; stan zostaje <c>Stopping</c>, więc bez snapshotu.</summary>
    private OrchestratorResult ReleaseClose(PendingClose close, CloseOutcome outcome, string? reason)
    {
        _closes.Remove(close.AppId);
        return new OrchestratorResult([close.Stop, new CancelTimer(NextCmdId(), close.TimerId)], null)
        {
            CloseResolved = new CloseResolved(close.AppId, close.PrepareCmdId, outcome, reason, close.AppFailed),
        };
    }

    /// <summary>Żywy termin wypuszcza stop, bo zawieszona strona nie może trzymać ekranu planu. Sam termin nie ma czego anulować.</summary>
    private OrchestratorResult? OnPrepareCloseDeadline(long timerId)
    {
        foreach (var close in _closes.Values)
        {
            if (close.TimerId != timerId)
            {
                continue;
            }

            _closes.Remove(close.AppId);
            return new OrchestratorResult([close.Stop], null)
            {
                CloseResolved = new CloseResolved(close.AppId, close.PrepareCmdId, CloseOutcome.Timeout, close.AdoptionPending ? PageDropReasons.AdoptionPending : null, close.AppFailed),
            };
        }

        return null;
    }

    /// <summary>Kasuje czekanie bez wypuszczania stopu, gdy nie ma już czego zatrzymywać (<see cref="ProcessExited"/>) albo stop przepadł (<c>Failed</c>); <c>null</c> bez czekania.</summary>
    private CancelTimer? DropClose(string appId) =>
        _closes.Remove(appId, out var close) ? new CancelTimer(NextCmdId(), close.TimerId) : null;

    /// <summary>
    /// Zamknięcie <c>web</c> czekające na stronę: <see cref="PrepareCmdId"/> koreluje wynik, <see cref="TimerId"/> to termin, a <see cref="Stop"/> to
    /// komenda gotowa w chwili decyzji, której <c>cmdId</c> jest już w korelacji stopu. <see cref="AppFailed"/>: the close started in <c>Failed</c>.
    /// </summary>
    private sealed record PendingClose(string AppId, long PrepareCmdId, long TimerId, StopApp Stop, bool AppFailed, bool AdoptionPending);
}
