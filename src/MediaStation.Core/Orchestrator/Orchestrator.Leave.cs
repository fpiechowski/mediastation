using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Orchestrator;

public sealed partial class Orchestrator
{
    private const string PauseTimerOwner = "pause";

    private readonly TimeSpan _pauseConfirm;

    // Opuszczenia aplikacji `web` czekające na wynik `pause` albo termin (AD-5, AD-14). Niepusta mapa blokuje ocenę foreground, bo okno opuszczanej aplikacji jeszcze nie zeszło.
    private readonly Dictionary<string, PendingLeave> _leaves = new(StringComparer.Ordinal);

    /// <summary>
    /// Początek opuszczenia <c>web</c>: komendy, które idą od razu (<see cref="SendPagePause"/>, gdy sesja jest gotowa, i termin <c>pauseConfirmMs</c>).
    /// <c>mute</c> i <c>minimize</c> powstają tutaj, ale wychodzą dopiero po wyniku albo terminie. Stan i routing wołający zmienia od razu, więc strona nigdy nie opóźnia shella.
    /// </summary>
    /// <param name="sendPause"><c>false</c> przy wybudzeniu i adopcji: <c>pause</c> pójdzie po <see cref="PageSessionReady"/>.</param>
    private List<Command> BeginLeave(AppState app, bool sendPause)
    {
        var commands = new List<Command>();
        long? pauseCmdId = null;
        if (sendPause)
        {
            // While the adoption waits for the page, a pause that finds no page is expected (DW-189).
            var pause = new SendPagePause(NextCmdId(), app.AppId, app.AdoptionPending);
            pauseCmdId = pause.CmdId;
            commands.Add(pause);
        }

        var timerId = ++_timerId;
        commands.Add(new ScheduleTimer(NextCmdId(), timerId, PauseTimerOwner, _time.GetUtcNow() + _pauseConfirm));
        _leaves[app.AppId] = new PendingLeave(app.AppId, pauseCmdId, timerId, HideCommands(app), app.AdoptionPending);
        return commands;
    }

    /// <summary>Wyciszenie i minimalizacja schodzącej aplikacji; bez znanego <c>hwnd</c> samo wyciszenie (DW-42).</summary>
    private List<Command> HideCommands(AppState app)
    {
        var commands = new List<Command> { new MuteProcessTree(NextCmdId(), app.RootPid) };
        if (app.Hwnd is { } hwnd)
        {
            AddMinimize(commands, hwnd, app.OtherHwnds);
        }

        return commands;
    }

    /// <summary>
    /// One <see cref="MinimizeWindow"/> for each window of an app (AD-31): all of its windows go with it. The other windows go first and
    /// the current one last, so the window on top is minimized last and the next <see cref="ShowShell"/> waits for its handoff.
    /// </summary>
    private void AddMinimize(List<Command> commands, long hwnd, IReadOnlyList<long>? others)
    {
        foreach (var other in others ?? [])
        {
            commands.Add(new MinimizeWindow(NextCmdId(), other));
        }

        commands.Add(new MinimizeWindow(NextCmdId(), hwnd));
    }

    /// <summary>
    /// Nowa decyzja kończy czekanie, zanim sama wyda komendy: dzięki temu powrót tej samej aplikacji daje <c>mute</c>, <c>minimize</c>, <c>ActivateWindow</c>,
    /// <c>unmute</c>, czyli właściwy stan końcowy, bo wykonawca okien czeka z aktywacją na wysłaną minimalizację. Awaria dotyczy tylko swojej aplikacji, a <see cref="ProcessExited"/> kasuje resztę, bo nie ma już czego chować.
    /// Późny wynik <c>pause</c> daje potem <see cref="PauseOutcome.StaleAnswer"/>.
    /// </summary>
    private List<Command> EndLeavesBeforeDecision(IOrchestratorMessage message)
    {
        var commands = new List<Command>();
        if (_leaves.Count == 0)
        {
            return commands;
        }

        switch (message)
        {
            case ActionMessage { Kind: ActionKind.Home, Phase: ActionPhase.Press } or LaunchApp or LaunchGame or OpenMoonlight or CloseApp or RestartApp or SystemResumed:
                foreach (var app in _apps)
                {
                    EndLeave(app.AppId, commands);
                }

                break;
            case CdpLost lost:
                EndLeave(lost.AppId, commands);
                break;
            case PageVersionRejected rejected:
                EndLeave(rejected.AppId, commands);
                break;
            case ProcessExited exited when _leaves.Remove(exited.AppId, out var leave):
                commands.Add(new CancelTimer(NextCmdId(), leave.TimerId));
                break;
        }

        return commands;
    }

    /// <summary>Kończy czekanie aplikacji, jeśli trwa: anuluje termin i wypuszcza resztę.</summary>
    private void EndLeave(string appId, List<Command> commands)
    {
        if (_leaves.Remove(appId, out var leave))
        {
            commands.Add(new CancelTimer(NextCmdId(), leave.TimerId));
            commands.AddRange(leave.Tail);
        }
    }

    /// <summary>
    /// Odpowiedź strony (AD-7): tylko <c>cmdId</c> czekającego opuszczenia daje resztę, a inne to stara odpowiedź, tylko ślad w logu.
    /// <c>Position</c> to pozycja treści. <c>null</c> znaczy brak <c>&lt;video&gt;</c> albo stronę poza adresem odtwarzania usługi z <c>holdsPause</c>, np. podgląd na <c>/browse</c>, także w spóźnionej odpowiedzi: nic nie jest wstrzymane, więc tytuł znika.
    /// </summary>
    private OrchestratorResult OnPauseAnswered(PagePauseAnswered answered)
    {
        var result = ResolveWaiting(answered.AppId, answered.CmdId, answered.Paused ? PauseOutcome.Paused : PauseOutcome.NotPaused, null);
        return answered.Position is null && ForgetContentTitle(answered.AppId) ? result with { Snapshot = Snapshot() } : result;
    }

    /// <summary><c>pause</c> nie dotarło do strony: odpowiedź już nie przyjdzie, więc reszta nie czeka na termin. Przerwę CDP domyka potem <see cref="PageSessionReady"/>.</summary>
    private OrchestratorResult OnPauseDropped(PagePauseDropped dropped) =>
        ResolveWaiting(dropped.AppId, dropped.CmdId, PauseOutcome.Dropped, dropped.Reason);

    private OrchestratorResult ResolveWaiting(string appId, long cmdId, PauseOutcome outcome, string? reason)
    {
        if (!_leaves.TryGetValue(appId, out var leave) || leave.PauseCmdId != cmdId)
        {
            return OrchestratorResult.None with { PauseResolved = new PauseResolved(appId, cmdId, PauseOutcome.StaleAnswer, reason) };
        }

        var commands = new List<Command>();
        EndLeave(appId, commands);
        return new OrchestratorResult(commands, null) { PauseResolved = new PauseResolved(appId, cmdId, outcome, reason) };
    }

    /// <summary>Żywy termin wypuszcza resztę, bo zawieszona strona nie może trzymać dźwięku i okna. Sam termin nie ma czego anulować.</summary>
    private OrchestratorResult? OnPauseDeadline(long timerId)
    {
        foreach (var leave in _leaves.Values)
        {
            if (leave.TimerId != timerId)
            {
                continue;
            }

            _leaves.Remove(leave.AppId);
            var outcome = leave.PauseCmdId is null ? PauseOutcome.SessionPending : PauseOutcome.Timeout;
            // A deadline that ran out for a pause sent while the adoption waited for the page was expected (AD-14); PageSessionReady takes the correlation over with `false`.
            var reason = outcome == PauseOutcome.Timeout && leave.AdoptionPending ? PageDropReasons.AdoptionPending : null;
            return new OrchestratorResult(leave.Tail, null) { PauseResolved = new PauseResolved(leave.AppId, leave.PauseCmdId, outcome, reason) };
        }

        return null;
    }

    /// <summary>
    /// Gotowa sesja (AD-10, AD-14): jedna reguła dla adopcji, wybudzenia i powrotu CDP, bez rozróżniania wyzwalacza. <c>Background</c> dostaje
    /// <see cref="SendPagePause"/>, inne stany nic. Czekające opuszczenie przyjmuje najnowszy <c>cmdId</c>, bo wcześniejsze <c>pause</c> mogło trafić w dokument sprzed przerwy.
    /// Nowa sesja kasuje tytuł treści w każdym stanie: strona nie wysyła faktu przy wyjściu z <c>/watch</c> na nowy dokument, a następny fakt przywróci tytuł.
    /// It also ends the adoption's wait for the page in any state (<c>AdoptionPending</c>, ticket 12.12). A <c>web</c> app in <c>Foreground</c> with the keyboard
    /// open over it gets <see cref="SendPageOsk"/> with <c>active: true</c> once more (ticket 8.8, DW-112); the keyboard itself stays open.
    /// </summary>
    private OrchestratorResult OnPageSessionReady(PageSessionReady ready)
    {
        // The window ends with the flag, so its deadline goes in the same result (DW-190).
        var cancelWindow = _appsById.TryGetValue(ready.AppId, out var readyApp) ? LowerAdoptionWindow(readyApp) : null;
        var result = OnPageSessionReadyCore(ready);
        return cancelWindow is null ? result : result with { Commands = [.. result.Commands, cancelWindow] };
    }

    private OrchestratorResult OnPageSessionReadyCore(PageSessionReady ready)
    {
        ForgetTextFocusOfSession(ready.AppId);
        var titleForgotten = ForgetContentTitle(ready.AppId);
        // The host reported a ready page session (an accepted hello, an answer to the adoption question or a reconnect to the same
        // document): from now on an unreachable page is a failure again, in any state (ticket 12.12). The flag is already down
        // (`OnPageSessionReady`), together with its deadline.
        _appsById.TryGetValue(ready.AppId, out var app);

        if (app is { State: AppLifecycleState.Foreground, Type: AppType.Web } && _osk is { } osk && _mode == InputMode.Osk
            && string.Equals(osk.AppId, app.AppId, StringComparison.Ordinal))
        {
            // A new document starts without the suspended ring (AD-7, AD-9; ticket 8.8, DW-112): the keyboard still open over this app tells it again, with the
            // adoption flag set explicitly after the flag was lifted above.
            return new OrchestratorResult([new SendPageOsk(NextCmdId(), app.AppId, Active: true, app.AdoptionPending)], titleForgotten ? Snapshot() : null);
        }

        // Only a web page takes a pause: a website tile has no PageRuntime (AD-31).
        if (app is not { Type: AppType.Web, State: AppLifecycleState.Background })
        {
            return titleForgotten ? new OrchestratorResult([], Snapshot()) : OrchestratorResult.None;
        }

        var pause = new SendPagePause(NextCmdId(), app.AppId, AdoptionPending: false);
        if (_leaves.TryGetValue(app.AppId, out var leave))
        {
            // The new pause carries `false`, so a deadline of the taken-over wait is a `warn` again (DW-192).
            _leaves[app.AppId] = leave with { PauseCmdId = pause.CmdId, AdoptionPending = false };
        }

        return new OrchestratorResult([pause], titleForgotten ? Snapshot() : null);
    }

    /// <summary>
    /// Opuszczenie <c>web</c> czekające na stronę: <see cref="PauseCmdId"/> koreluje wynik (<c>null</c>, dopóki <c>pause</c> nie poszło), <see cref="TimerId"/> to termin,
    /// a <see cref="Tail"/> to komendy gotowe w chwili decyzji, które wychodzą po wyniku. <see cref="AdoptionPending"/> is the flag of the pause that waits
    /// (<c>false</c> once <see cref="PageSessionReady"/> sent a new one): a deadline then ends with <c>reason: adoptionPending</c> (AD-14).
    /// </summary>
    private sealed record PendingLeave(string AppId, long? PauseCmdId, long TimerId, IReadOnlyList<Command> Tail, bool AdoptionPending);
}
