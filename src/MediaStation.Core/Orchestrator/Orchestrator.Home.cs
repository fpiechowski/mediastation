using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Orchestrator;

public sealed partial class Orchestrator
{
    /// <summary>
    /// Action z InputHub: Home jest obsługiwany jak dotąd (<see cref="OnHome"/>) i zawsze trafia też do Shell,
    /// także gdy nic nie zmienił. Pozostałe Actions Shell dostaje tylko w trybie <c>shell</c> (AD-8): strzałki
    /// (<c>press</c>/<c>repeat</c>), Ok (<c>press</c>/<c>long</c>) i Back (<c>press</c>). W trybie <c>app</c>/<c>osk</c>
    /// wejście należy do aplikacji, więc <see cref="OrchestratorResult.Actions"/> zostaje puste (w <c>osk</c> do panelu, nie do Shell). W trybie <c>app</c> z
    /// aplikacją <c>web</c> na pierwszym planie strzałki (<c>press</c>/<c>repeat</c>) i Ok (<c>press</c>) idą do strony jako
    /// <see cref="SendPageAction"/> (AD-7), bez snapshotu; <c>Back</c> (<c>press</c>) idzie według <see cref="OnBackPress"/>, a <c>Keyboard</c> do strony nie idzie.
    /// <c>Keyboard</c> (<c>press</c>) opens the keyboard through <see cref="OnKeyboardInApp"/> over the app and over the home screen in <c>shell</c> (AD-8 "Klawiatura bez pola");
    /// in the <c>osk</c> mode <see cref="OnOskAction"/> handles every Action.
    /// </summary>
    private OrchestratorResult OnAction(ActionMessage action)
    {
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
            return new OrchestratorResult([new SendPageAction(NextCmdId(), app.AppId, key, app.AdoptionPending)], null);
        }

        var result = OnHome(action);
        var forward = action.Kind == ActionKind.Home || (_mode == InputMode.Shell && IsShellAction(action));
        return forward ? result with { Actions = [action] } : result;
    }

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
    /// Back w trybie <c>app</c> (AD-7): strona dostaje <see cref="SendPageBack"/>, a Orchestrator nie czeka, tylko planuje termin
    /// <see cref="BackPolicy.PageAnswerTimeout"/>. Bez snapshotu i Actions. Back w trakcie czekania niczego nie zmienia, więc zawieszona
    /// strona nie odsunie wyjścia.
    /// </summary>
    private OrchestratorResult OnBackPress(ActionMessage press, AppState app)
    {
        if (BackPolicy.OnPress(app.Type, _back?.CmdId) != BackDecision.SendToPage)
        {
            return OrchestratorResult.None;
        }

        // The flag only changes the host's level of a drop (DW-189); the deadline below and its backTimeout stay as they are.
        var send = new SendPageBack(NextCmdId(), app.AppId, app.AdoptionPending);
        var timerId = ++_timerId;
        _back = new PendingBack(send.CmdId, app.AppId, timerId, _transitionId, press);
        return new OrchestratorResult([send, new ScheduleTimer(NextCmdId(), timerId, BackTimerOwner, _time.GetUtcNow() + BackPolicy.PageAnswerTimeout)], null);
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

    /// <summary>
    /// Wyjście Back: ten sam kod co Home z pierwszego planu (<see cref="LeaveForeground"/>), a Shell dostaje Action <c>home</c>,
    /// więc otwarte AppMenu się zamyka (AD-8). Termin, który sam wywołał wyjście, nie ma czego anulować.
    /// </summary>
    private OrchestratorResult ExitBackToHome(PendingBack pending, BackOutcome outcome, bool cancelDeadline)
    {
        _back = null;
        var commands = new List<Command>();
        if (cancelDeadline)
        {
            commands.Add(new CancelTimer(NextCmdId(), pending.TimerId));
        }

        NextTransitionId();
        var left = LeaveForeground(_appsById[pending.AppId]);
        commands.AddRange(left.Commands);
        return left with
        {
            Commands = commands,
            Actions = [pending.Press with { Kind = ActionKind.Home }],
            BackResolved = new BackResolved(pending.AppId, pending.CmdId, outcome),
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
            || (_transitionId == pending.TransitionId && _mode == InputMode.App && _appsById[pending.AppId].State == AppLifecycleState.Foreground))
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
        if (action.Kind != ActionKind.Home)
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
                commands.Add(new MinimizeWindow(NextCmdId(), backgroundHwnd));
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
