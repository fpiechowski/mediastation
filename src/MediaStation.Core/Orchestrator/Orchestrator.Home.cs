using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Orchestrator;

public sealed partial class Orchestrator
{
    /// <summary>VK_LWIN: the key a held Home injects (AD-8, "Długi Home = klawisz Windows").</summary>
    private const int WindowsKeyVk = 0x5B;

    /// <summary>
    /// Action z InputHub: Home <c>press</c> jest obsługiwany jak dotąd (<see cref="OnHome"/>) i zawsze trafia też do Shell,
    /// także gdy nic nie zmienił. Home <c>long</c> daje tylko jedną <see cref="SendKey"/> z <see cref="WindowsKeyVk"/> (AD-8). Pozostałe Actions Shell dostaje tylko w trybie <c>shell</c> (AD-8): strzałki
    /// (<c>press</c>/<c>repeat</c>), Ok (<c>press</c>/<c>long</c>) i Back (<c>press</c>). W trybie <c>app</c>/<c>osk</c>
    /// wejście należy do aplikacji, więc <see cref="OrchestratorResult.Actions"/> zostaje puste (w <c>osk</c> do panelu, nie do Shell). W trybie <c>app</c> z
    /// aplikacją <c>web</c> na pierwszym planie strzałki (<c>press</c>/<c>repeat</c>) i Ok (<c>press</c>) idą do strony jako
    /// <see cref="SendPageAction"/> (AD-7), bez snapshotu; <c>Back</c> (<c>press</c>) idzie według <see cref="OnBackPress"/> (over <c>moonlight</c>/<c>native</c> by the <c>back</c> field of the entry), a <c>Keyboard</c> do strony nie idzie.
    /// <c>Keyboard</c> (<c>press</c>) opens the keyboard through <see cref="OnKeyboardInApp"/> over the app and over the home screen in <c>shell</c> (AD-8 "Klawiatura bez pola");
    /// in the <c>osk</c> mode <see cref="OnOskAction"/> handles every Action.
    /// </summary>
    private OrchestratorResult OnAction(ActionMessage action)
    {
        // Before everything: the trial of the learning takes Back, Home and Keyboard (AD-28).
        if (OnLearningAction(action) is { } learning)
        {
            return learning;
        }

        // A held Home is the Windows key (AD-8, "Skutek `long`"): one SendKey and nothing else, in every mode and state. No transitionId,
        // snapshot, routing, HideOsk or Action to the Shell, so the mode, the app state and an open keyboard stay as they are.
        if (action is { Kind: ActionKind.Home, Phase: ActionPhase.Long })
        {
            return new OrchestratorResult([new SendKey(NextCmdId(), WindowsKeyVk)], null);
        }

        if (_osk is { } osk && _mode == InputMode.Osk)
        {
            return OnOskAction(action, osk);
        }

        if (action is { Kind: ActionKind.Keyboard, Phase: ActionPhase.Press })
        {
            if (_mode == InputMode.App && _apps.Find(candidate => candidate.State == AppLifecycleState.Foreground) is { } keyboardApp)
            {
                return OnKeyboardInApp(keyboardApp);
            }

            if (_mode == InputMode.Shell)
            {
                return OpenOsk(null, OskTarget.None, OskReasons.Keyboard);
            }
        }

        if (action is { Kind: ActionKind.Back, Phase: ActionPhase.Press }
            && _mode == InputMode.App
            && _apps.Find(candidate => candidate.State == AppLifecycleState.Foreground) is { } foreground)
        {
            return OnBackPress(action, foreground);
        }

        if (_mode == InputMode.App
            && PageKeyOf(action) is { } key
            && _apps.Find(candidate => candidate.State == AppLifecycleState.Foreground) is { Type: AppType.Web } app)
        {
            return new OrchestratorResult([new SendPageAction(NextCmdId(), app.AppId, key, action.Phase == ActionPhase.Repeat, app.AdoptionPending)], null);
        }

        var forwarded = WithFromApp(action);
        var result = OnHome(action);
        var forward = action is { Kind: ActionKind.Home, Phase: ActionPhase.Press } || (_mode == InputMode.Shell && IsShellAction(action));
        return forward ? result with { Actions = [forwarded] } : result;
    }

    // The Home that the Shell gets says which app it took from the foreground (AD-26); read before the step changes the state.
    private ActionMessage WithFromApp(ActionMessage action) =>
        action is { Kind: ActionKind.Home, Phase: ActionPhase.Press }
            ? action with { FromAppId = _apps.Find(candidate => candidate.State == AppLifecycleState.Foreground) is { } app ? ReturnIdOf(app) : null }
            : action;

    private static bool IsShellAction(ActionMessage action) => action.Kind switch
    {
        ActionKind.Up or ActionKind.Down or ActionKind.Left or ActionKind.Right =>
            action.Phase is ActionPhase.Press or ActionPhase.Repeat,
        ActionKind.Ok => action.Phase is ActionPhase.Press or ActionPhase.Long,
        ActionKind.Back => action.Phase == ActionPhase.Press,
        _ => false,
    };

    /// <summary>Klawisz strony dla Action albo <c>null</c>, gdy ta Action nie idzie do strony (AD-8).</summary>
    private static PageActionKey? PageKeyOf(ActionMessage action) => (action.Kind, action.Phase) switch
    {
        (ActionKind.Up, ActionPhase.Press or ActionPhase.Repeat) => PageActionKey.Up,
        (ActionKind.Down, ActionPhase.Press or ActionPhase.Repeat) => PageActionKey.Down,
        (ActionKind.Left, ActionPhase.Press or ActionPhase.Repeat) => PageActionKey.Left,
        (ActionKind.Right, ActionPhase.Press or ActionPhase.Repeat) => PageActionKey.Right,
        (ActionKind.Ok, ActionPhase.Press) => PageActionKey.Ok,
        _ => null,
    };

    /// <summary>
    /// Back in the <c>app</c> mode with an app in the foreground (AD-7, AD-8). <c>web</c>: the page gets <see cref="SendPageBack"/> and the Orchestrator does not wait,
    /// it schedules the deadline <see cref="BackPolicy.PageAnswerTimeout"/>; no snapshot and no Actions, and a Back while one is waiting changes nothing,
    /// so a hung page cannot postpone the exit. <c>website</c>: the same with <see cref="NavigateBack"/> (AD-31). <c>moonlight</c>/<c>native</c> (Back swallowed by the hook): the <c>back</c> field of the entry decides,
    /// <c>home</c> leaves like Home (<see cref="LeaveByBack"/>), <c>key:&lt;name&gt;</c> gives one <see cref="SendKey"/> with no snapshot, routing,
    /// Actions or state change (the key carries the marker, so the hook does not turn it into an Action).
    /// </summary>
    private OrchestratorResult OnBackPress(ActionMessage press, AppState app)
    {
        switch (BackPolicy.OnPress(app.Type, app.Back, _back?.CmdId))
        {
            case BackDecision.SendToPage:
                // The flag changes the host's level of a drop (DW-189) and, remembered in the pending Back, the level of its deadline (DW-192); the deadline stays 500 ms.
                // A website tile has no PageRuntime, so its Back is a move in the history of its browser (AD-31).
                Command send = app.Type == AppType.Website
                    ? new NavigateBack(NextCmdId(), app.AppId)
                    : new SendPageBack(NextCmdId(), app.AppId, app.AdoptionPending);
                var timerId = ++_timerId;
                _back = new PendingBack(send.CmdId, app.AppId, timerId, _transitionId, press, send is SendPageBack { AdoptionPending: true });
                return new OrchestratorResult([send, new ScheduleTimer(NextCmdId(), timerId, BackTimerOwner, _time.GetUtcNow() + BackPolicy.PageAnswerTimeout)], null);
            case BackDecision.ExitToHome:
                return LeaveByBack(app, press, cancelDeadline: null) with { BackApplied = new BackApplied(app.AppId, app.Back!, null) };
            case BackDecision.SendKey:
                var key = new SendKey(NextCmdId(), app.Back!.Vk!.Value);
                return new OrchestratorResult([key], null) { BackApplied = new BackApplied(app.AppId, app.Back, key.CmdId) };
            default:
                return OrchestratorResult.None;
        }
    }

    /// <summary>
    /// Odpowiedź strony na Back (AD-7): <c>cmdId</c> albo <c>appId</c> inne niż czekające to stara odpowiedź, tylko ślad w logu.
    /// <c>handled:true</c> kończy czekanie bez zmiany stanu, a <c>handled:false</c> wychodzi na ekran główny.
    /// </summary>
    private OrchestratorResult OnBackAnswered(PageBackAnswered answered)
    {
        var pending = _back is { } current && current.AppId == answered.AppId ? current : null;
        switch (BackPolicy.OnAnswer(pending?.CmdId, answered.CmdId, answered.Handled))
        {
            case BackDecision.Stay:
                _back = null;
                return new OrchestratorResult([new CancelTimer(NextCmdId(), pending!.TimerId)], null)
                {
                    BackResolved = new BackResolved(pending.AppId, pending.CmdId, BackOutcome.Handled),
                };
            case BackDecision.ExitToHome:
                return ExitBackToHome(pending!, BackOutcome.NotHandled, cancelDeadline: true);
            default:
                return OrchestratorResult.None with { BackResolved = new BackResolved(answered.AppId, answered.CmdId, BackOutcome.StaleAnswer) };
        }
    }

    /// <summary>Back exit after the page's answer or the deadline (AD-7): <see cref="LeaveByBack"/> and the <c>backResolved</c> trace. A deadline that caused the exit has nothing to cancel.</summary>
    private OrchestratorResult ExitBackToHome(PendingBack pending, BackOutcome outcome, bool cancelDeadline)
    {
        _back = null;
        Command? cancel = cancelDeadline ? new CancelTimer(NextCmdId(), pending.TimerId) : null;
        // A removed tile has no window to leave (AD-25).
        if (!_appsById.TryGetValue(pending.AppId, out var app))
        {
            return OrchestratorResult.None;
        }

        return LeaveByBack(app, pending.Press, cancel)
            with { BackResolved = new BackResolved(pending.AppId, pending.CmdId, outcome, outcome == BackOutcome.Timeout && pending.AdoptionPending ? PageDropReasons.AdoptionPending : null) };
    }

    /// <summary>
    /// Back exit: the same code as Home from the foreground (<see cref="LeaveForeground"/>), and the Shell gets the Action <c>home</c>
    /// (with the phase, source and timestamp of the Back press), so an open AppMenu closes (AD-8). Shared by <c>web</c> and the <c>home</c> policy of <c>moonlight</c>/<c>native</c>.
    /// </summary>
    private OrchestratorResult LeaveByBack(AppState app, ActionMessage press, Command? cancelDeadline)
    {
        NextTransitionId();
        var left = LeaveForeground(app);
        IReadOnlyList<Command> commands = cancelDeadline is null ? left.Commands : [cancelDeadline, .. left.Commands];
        return left with
        {
            Commands = commands,
            Actions = [press with { Kind = ActionKind.Home, FromAppId = ReturnIdOf(app) }],
        };
    }

    /// <summary>
    /// Domknięcie czekania (AD-7): każda inna decyzja o pierwszym planie albo opuszczenie aplikacji (Home, crash, <see cref="CdpLost"/>,
    /// wybudzenie, przełączenie z zewnątrz) anuluje termin, bez drugiego Home. Dzięki temu te ścieżki nie muszą wiedzieć o Back,
    /// a późna odpowiedź i spóźniony timer nic nie robią.
    /// </summary>
    private OrchestratorResult CloseAbandonedBack(OrchestratorResult result)
    {
        if (_back is not { } pending
            || (_transitionId == pending.TransitionId && _mode == InputMode.App && _appsById.GetValueOrDefault(pending.AppId)?.State == AppLifecycleState.Foreground))
        {
            return result;
        }

        _back = null;
        return result with { Commands = [.. result.Commands, new CancelTimer(NextCmdId(), pending.TimerId)] };
    }

    /// <summary>
    /// Home z pierwszego planu: aplikacja schodzi do <c>Background</c>, shell wraca na wierzch, a InputHub
    /// dostaje tryb <c>shell</c>. Kolejność komend jest istotna (AD-5/AD-15) i należy do <see cref="LeaveForeground"/>.
    /// Fokusu nie zmieniamy — UI sam wraca na ostatni kafelek.
    /// Home w trakcie <c>Starting</c> pokazuje od razu tylko shell: aplikacja zostaje <c>Starting</c> bez fokusu,
    /// bez routingu i bez anulowania timeoutu, a okno, które pojawi się później, dostanie kompensację w
    /// <see cref="OnAppWindowAttached"/>. Home jest decyzją o pierwszym planie także wtedy, gdy nie ma czego chować
    /// (np. aplikacja w <c>Stopping</c>), więc zawsze podbija <c>transitionId</c>: restart podjęty wcześniej
    /// nie wróci na wierzch po potwierdzonym stopie. Gdy nic nie jest <c>Foreground</c> ani <c>Starting</c>,
    /// Home w trybie shell ponownie potwierdza shell: <see cref="MinimizeWindow"/> dla okien <c>Background</c>
    /// ze znanym <c>hwnd</c> i <see cref="ShowShell"/>, bez zmiany stanu aplikacji i bez routingu.
    /// </summary>
    private OrchestratorResult OnHome(ActionMessage action)
    {
        if (action is not { Kind: ActionKind.Home, Phase: ActionPhase.Press })
        {
            return OrchestratorResult.None;
        }

        NextTransitionId();

        var app = _apps.Find(candidate => candidate.State == AppLifecycleState.Foreground);
        if (app is not null)
        {
            return LeaveForeground(app);
        }

        if (_apps.Exists(candidate => candidate.State == AppLifecycleState.Starting))
        {
            return new OrchestratorResult([new ShowShell(NextCmdId())], Snapshot());
        }

        // Shell jest już trybem, ale okno aplikacji mogło wrócić na wierzch poza MediaStation (Alt+Tab, skrypt):
        // Home potwierdza shell na wierzchu i chowa znane okna Background, bez zmiany stanu aplikacji (DW-41).
        var commands = new List<Command>();
        foreach (var background in _apps.Where(candidate => candidate.State == AppLifecycleState.Background))
        {
            if (background.Hwnd is { } backgroundHwnd)
            {
                AddMinimize(commands, backgroundHwnd, background.OtherHwnds);
            }
        }

        commands.Add(new ShowShell(NextCmdId()));
        return new OrchestratorResult(commands, Snapshot());
    }

    /// <summary>
    /// Aplikacja z pierwszego planu schodzi do <c>Background</c>, a shell wraca na wierzch. Wspólne dla Home i wyjścia Back; <c>transitionId</c> podbija wołający.
    /// Aplikacja <c>web</c> dostaje od razu <c>pause</c>, termin, <see cref="ShowShell"/> i routing <c>shell</c>, a wyciszenie i minimalizacja czekają na wynik (<see cref="BeginLeave"/>).
    /// Pozostałe typy: wyciszenie, minimalizacja, <see cref="ShowShell"/>, routing. Bez znanego <c>hwnd</c> nie ma tylko minimalizacji (DW-42).
    /// </summary>
    private OrchestratorResult LeaveForeground(AppState app)
    {
        app.State = AppLifecycleState.Background;
        var commands = app.Type == AppType.Web ? BeginLeave(app, sendPause: true) : HideCommands(app);
        commands.Add(new ShowShell(NextCmdId()));
        commands.Add(Route(InputMode.Shell, null, PointerPolicy.Blocked));
        return new OrchestratorResult(commands, Snapshot());
    }
}
