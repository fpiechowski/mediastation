using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Orchestrator;

/// <summary>What happened to the on-screen keyboard in one step: the kind of the <c>oskOpened</c>, <c>oskClosed</c>, <c>oskIgnored</c> and <c>oskFieldGained</c> log entries.</summary>
public enum OskTraceKind
{
    Opened,
    Closed,
    Ignored,

    /// <summary>The page reported a field after the keyboard had opened without one (<see cref="SetOskTarget"/>; AD-8 "Klawiatura bez pola").</summary>
    FieldGained,
}

/// <summary>
/// What closed the keyboard, for the <c>action</c> field of the <c>oskClosed</c> entry (ticket 8.21, DW-285). A closed list: <c>reason=exit</c> alone
/// does not tell a Home from the app leaving; <c>back</c>, <c>done</c> and <c>keyboard</c> repeat their <see cref="OskReasons"/>. It never carries a
/// character, so it is not a key of the panel (AD-13). The log writes the member's name in lower case; <c>OrchestratorLoopTests</c> pins all four strings.
/// <c>textFocusLost</c> and <c>targetLost</c> (ticket 11.7, DW-250) have no member here: no Action caused them, so their entries have no <c>action</c>.
/// </summary>
public enum OskCloseAction
{
    /// <summary>
    /// <see cref="OskCloseRequested"/> with <see cref="OskCloseKey.Back"/>: the Back Action that reached the panel, and also the request the keyboard
    /// port makes on its own when a show or hide fails (<c>WindowOskPort</c>, "as Back would"), so <c>back</c> does not always mean a key was pressed.
    /// </summary>
    Back,

    /// <summary>The <c>Home</c> Action in the <c>osk</c> mode.</summary>
    Home,

    /// <summary>The <c>Keyboard</c> Action in the <c>osk</c> mode.</summary>
    Keyboard,

    /// <summary>The panel asked to close with <see cref="OskCloseKey.Done"/> ("Gotowe").</summary>
    Done,
}

/// <summary>
/// Trace of one on-screen keyboard decision for the log (AD-9). <see cref="ShowId"/> is the show it concerns (for a stale close, the one the panel
/// named), <see cref="AppId"/> the app the keyboard is over, <see cref="Reason"/> one of <see cref="OskReasons"/>. There is no field for text.
/// </summary>
public sealed record OskTrace(OskTraceKind Kind, long? ShowId, string? AppId, string Reason)
{
    /// <summary>
    /// What closed the keyboard, set only by a close that an Action or the panel's request caused; <c>null</c> for an opening, an ignored request and
    /// the closes no Action caused (<c>textFocusLost</c>, <c>targetLost</c>, which the port asks for on its own, the safety net after an exit). An <c>init</c> property, not a positional field, so a
    /// trace without it is the same value as before ticket 8.21.
    /// </summary>
    public OskCloseAction? Action { get; init; }

    /// <summary>
    /// For an opening: whether the keyboard has a target to type into (<c>false</c> is the keyboard without a field, ticket 8.25); <c>null</c> for the
    /// other kinds. An <c>init</c> property for the same reason as <see cref="Action"/>.
    /// </summary>
    public bool? Field { get; init; }

    /// <summary>For the opening over a field of the Shell: which field; <c>null</c> for every other keyboard.</summary>
    public OskTextField? TextField { get; init; }
}

/// <summary>Reasons of an <see cref="OskTrace"/>; the log carries them as they are.</summary>
public static class OskReasons
{
    /// <summary>Opened or closed by the <c>Keyboard</c> Action.</summary>
    public const string Keyboard = "keyboard";

    /// <summary>Opened by <c>textFocus{active:true}</c> of the active <c>web</c> app.</summary>
    public const string TextFocus = "textFocus";

    /// <summary>Closed by <see cref="OskCloseRequested"/> with <see cref="OskCloseKey.Back"/>.</summary>
    public const string Back = "back";

    /// <summary>Closed by <see cref="OskCloseRequested"/> with <see cref="OskCloseKey.Done"/>.</summary>
    public const string Done = "done";

    /// <summary>Closed because the app left the foreground or the mode left <c>osk</c> (Home, <see cref="CdpLost"/>, <see cref="ProcessExited"/>, a switch from outside).</summary>
    public const string Exit = "exit";

    /// <summary><see cref="OskCloseRequested"/> of another show than the current one, or of a closed keyboard.</summary>
    public const string StaleShowId = "staleShowId";

    /// <summary>Closed by <c>textFocus{active:false}</c> of the app the keyboard is over (AD-8, "Utrata pola"; ticket 8.8, DW-227).</summary>
    public const string TextFocusLost = "textFocusLost";

    /// <summary>Closed by <see cref="OskCloseRequested"/> with <see cref="OskCloseKey.TargetLost"/>: the window of a <c>foreground</c> target is no longer the one in front (AD-9, DW-250).</summary>
    public const string TargetLost = "targetLost";

    /// <summary>Opened over a text field of the Shell (<c>openTextField</c>, AD-27).</summary>
    public const string TextField = "textField";

    /// <summary>"Gotowe" over a field whose value already waits for <c>commitText</c> or for its write.</summary>
    public const string TextPending = "textPending";

    /// <summary>Closed because <c>commitText</c> did not come in time after <c>textFinish</c>.</summary>
    public const string FinishTimeout = "finishTimeout";

    /// <summary>Closed because the Shell does not edit the field any more (<c>cancelText</c>).</summary>
    public const string CancelText = "cancelText";
}

public sealed partial class Orchestrator
{
    // Show of the on-screen keyboard (AD-9). `null` means closed; when set, the mode is `osk` until the step ends (CloseOskAfterExit).
    private OskSession? _osk;
    private long _showId;

    /// <summary>
    /// The keyboard is open over <see cref="AppId"/> with the show <see cref="ShowId"/> and types into <see cref="Target"/>. <see cref="AppId"/> is <c>null</c>
    /// over the home screen (AD-8 "Klawiatura bez pola", ticket 8.25); <see cref="Target"/> is <see cref="OskTargetKind.None"/> while the page reports
    /// no field. The mode before it is not stored: the keyboard opens over the app in <c>Foreground</c> in the <c>app</c> mode or over the shell in the
    /// <c>shell</c> mode, so the way back is that app or the shell (<see cref="RouteBeforeOsk"/>).
    /// </summary>
    private sealed record OskSession(long ShowId, string? AppId, OskTarget Target)
    {
        /// <summary>The field of the Shell the keyboard types into (AD-27), or <c>null</c> for the other targets.</summary>
        public TextSession? Text { get; init; }
    }

    /// <summary>The app the keyboard is over, or <c>null</c> over the home screen.</summary>
    private AppState? OskApp(OskSession osk) => osk.AppId is { } appId ? _appsById[appId] : null;

    /// <summary>
    /// The page of a <c>web</c> app learns about the keyboard (AD-7, AD-9; ticket 8.4, DW-112): <see cref="SendPageOsk"/> with the app's own adoption flag,
    /// set explicitly like for every <c>SendPage*</c>. A <c>moonlight</c> or <c>native</c> app has no page, so it gets none.
    /// </summary>
    private SendPageOsk? PageOsk(AppState app, bool active) =>
        app.Type == AppType.Web ? new SendPageOsk(NextCmdId(), app.AppId, active, app.AdoptionPending) : null;

    /// <summary>
    /// <c>Keyboard</c> (<c>press</c>) in the <c>app</c> mode (AD-8 "Klawiatura bez pola", AD-9) always opens the keyboard: over a <c>web</c> app with the
    /// page's <c>textFocus</c> it types into the page, over <c>moonlight</c> and <c>native</c> apps with a known window it types into that window, and
    /// otherwise it opens without a target (<see cref="OskTarget.None"/>, with the hint of the panel).
    /// </summary>
    private OrchestratorResult OnKeyboardInApp(AppState app)
    {
        if (app.Type == AppType.Web)
        {
            return OpenOsk(app, HasTextFocus(app.AppId) ? OskTarget.Web(app.AppId) : OskTarget.None, OskReasons.Keyboard);
        }

        return OpenOsk(app, app.Hwnd is { } hwnd and not 0 ? OskTarget.Foreground(hwnd) : OskTarget.None, OskReasons.Keyboard);
    }

    /// <summary>
    /// Shows the keyboard over <paramref name="app"/> (<c>null</c>: over the home screen, in the <c>shell</c> mode): <see cref="ShowOsk"/> with a new
    /// <c>showId</c>, then routing <c>osk</c> with the app's type (<c>null</c> without an app) and a visible pointer (AD-8). It changes no <c>transitionId</c>
    /// or app state, and no snapshot over an app; over the home screen the snapshot carries <c>shellOsk</c> (AD-8 "Klawiatura bez pola"). The routing carries
    /// <c>clipHwnd</c>, the handle of the keyboard window, so InputHub confines the cursor to it (AD-8, ticket 8.6); an unknown handle (<c>0</c>) leaves
    /// <c>clipHwnd</c> <c>null</c>, which is no confinement.
    /// </summary>
    private OrchestratorResult OpenOsk(AppState? app, OskTarget target, string reason)
    {
        var showId = ++_showId;
        _osk = new OskSession(showId, app?.AppId, target);
        var commands = new List<Command> { new ShowOsk(NextCmdId(), target, showId) };
        if (app is not null && PageOsk(app, active: true) is { } page)
        {
            commands.Add(page);
        }

        long? clipHwnd = _foreground is { OskHwnd: not 0 and var oskHwnd } ? oskHwnd : null;
        commands.Add(Route(InputMode.Osk, app?.Type, PointerPolicy.Allowed, clipHwnd));
        return new OrchestratorResult(commands, app is null ? Snapshot() : null)
        {
            Osk = new OskTrace(OskTraceKind.Opened, showId, app?.AppId, reason) { Field = target.Kind != OskTargetKind.None },
        };
    }

    /// <summary>
    /// The page of the app the keyboard is over reported a field after the keyboard had opened without one (AD-8 "Klawiatura bez pola"): the open show gets
    /// a <c>web</c> target with <see cref="SetOskTarget"/>, with no new <c>showId</c>, routing or <see cref="SendPageOsk"/>. Only from <see cref="OskTargetKind.None"/>
    /// and only for the app the keyboard is over.
    /// </summary>
    private OrchestratorResult GainOskField(AppState app, OskSession osk)
    {
        var target = OskTarget.Web(app.AppId);
        _osk = osk with { Target = target };
        return new OrchestratorResult([new SetOskTarget(NextCmdId(), osk.ShowId, target)], null)
        {
            Osk = new OskTrace(OskTraceKind.FieldGained, osk.ShowId, app.AppId, OskReasons.TextFocus),
        };
    }

    /// <summary>
    /// An Action in the <c>osk</c> mode (AD-8): Home hides the keyboard and then goes the usual way, without a second routing; <c>Keyboard</c> (<c>press</c>)
    /// closes it; the navigation Actions and OK <c>repeat</c> go to the keyboard only (<see cref="SendOskAction"/>); everything else is dropped. The Shell and the page get nothing,
    /// except the Home that the Shell always gets.
    /// </summary>
    private OrchestratorResult OnOskAction(ActionMessage action, OskSession osk)
    {
        if (action is { Kind: ActionKind.Home, Phase: ActionPhase.Press })
        {
            // Over an app, LeaveForeground routes on its own; over the home screen nothing does, so the keyboard puts the shell routing back first.
            var hidden = CloseOsk(OskReasons.Exit, restoreRouting: osk.AppId is null, OskCloseAction.Home, withSnapshot: false);
            var home = OnHome(action);
            return home with { Commands = [.. hidden.Commands, .. home.Commands], Actions = [action], Osk = hidden.Osk };
        }

        if (action is { Kind: ActionKind.Keyboard, Phase: ActionPhase.Press })
        {
            return CloseOsk(OskReasons.Keyboard, restoreRouting: true, OskCloseAction.Keyboard);
        }

        // The panel consumes the same Actions as the Shell does in its mode (AD-8): arrows, OK by phase, Back. OK repeat is the series of a held OK
        // on "Usuń" (AD-8, "Przytrzymanie w `osk`", ticket 8.16): only here it is forwarded, so the Shell and the other modes keep dropping it.
        return IsShellAction(action) || action is { Kind: ActionKind.Ok, Phase: ActionPhase.Repeat }
            ? new OrchestratorResult([new SendOskAction(NextCmdId(), osk.ShowId, action)], null)
            : OrchestratorResult.None;
    }

    /// <summary>
    /// The panel asks to close (AD-9): the current <c>showId</c> closes the keyboard like <c>Keyboard</c> does; any other, or a closed keyboard, is only
    /// a trace, so a late request cannot close a newer show.
    /// </summary>
    private OrchestratorResult OnOskCloseRequested(OskCloseRequested requested)
    {
        if (_osk is { } osk && osk.ShowId == requested.ShowId)
        {
            // Over a field "Gotowe" closes only after the value is written (AD-27, step 4).
            if (requested.Key == OskCloseKey.Done && osk.Text is { } text)
            {
                return OnTextDone(osk, text);
            }

            // `targetLost` is no key and no Action: the port gave up on a foreground window (AD-9), so the entry has a reason and no `action`.
            return requested.Key switch
            {
                OskCloseKey.Back => CloseOsk(OskReasons.Back, restoreRouting: true, OskCloseAction.Back),
                OskCloseKey.TargetLost => CloseOsk(OskReasons.TargetLost, restoreRouting: true),
                _ => CloseOsk(OskReasons.Done, restoreRouting: true, OskCloseAction.Done),
            };
        }

        return IgnoredOsk(OskReasons.StaleShowId, requested.ShowId, null);
    }

    /// <summary>
    /// Hides the keyboard: <see cref="HideOsk"/> with the current <c>showId</c> and, unless the caller routes on its own (Home), routing back to the
    /// mode before the keyboard (<see cref="RouteBeforeOsk"/>).
    /// </summary>
    private OrchestratorResult CloseOsk(string reason, bool restoreRouting, OskCloseAction? action = null, bool withSnapshot = true)
    {
        var osk = _osk!;
        _osk = null;
        var commands = new List<Command> { new HideOsk(NextCmdId(), osk.ShowId) };
        if (OskApp(osk) is { } app && PageOsk(app, active: false) is { } page)
        {
            commands.Add(page);
        }

        if (restoreRouting)
        {
            commands.Add(RouteBeforeOsk(osk));
        }

        // Over the home screen the snapshot carries `shellOsk`, so its closing is one too (Home builds its own, after the keyboard is gone).
        return new OrchestratorResult(commands, osk.AppId is null && withSnapshot ? Snapshot() : null)
        {
            Osk = new OskTrace(OskTraceKind.Closed, osk.ShowId, osk.AppId, reason) { Action = action },
        };
    }

    /// <summary>The app, when it is still in <c>Foreground</c>, gets its routing back; otherwise the Shell does.</summary>
    private SetInputRouting RouteBeforeOsk(OskSession osk) =>
        OskApp(osk) is { State: AppLifecycleState.Foreground } app
            ? Route(InputMode.App, app.Type, app.Pointer)
            : Route(InputMode.Shell, null, PointerPolicy.Blocked);

    /// <summary>
    /// Safety net, run once per step after the decision: when the keyboard is open but the mode is no longer <c>osk</c> or its app is no longer in
    /// <c>Foreground</c> (<see cref="CdpLost"/>, <see cref="ProcessExited"/>, a switch from outside, resume), the step gets <see cref="HideOsk"/> (and,
    /// for a <c>web</c> app, <see cref="SendPageOsk"/> with <c>active: false</c>) as its first commands. The keyboard over the home screen (no app)
    /// lives while the mode is <c>osk</c> and no app is in <c>Foreground</c>; an app that comes to the foreground closes it, with no <see cref="SendPageOsk"/>.
    /// The mode was already settled by <see cref="Route"/>, so there is no routing here. Returns an empty list when nothing is open or nothing left.
    /// </summary>
    private List<Command> CloseOskAfterExit(out OskTrace? trace)
    {
        trace = null;
        if (_osk is not { } osk
            || (_mode == InputMode.Osk && (OskApp(osk) is { } over
                ? over.State == AppLifecycleState.Foreground
                : !_apps.Exists(candidate => candidate.State == AppLifecycleState.Foreground))))
        {
            return [];
        }

        _osk = null;
        trace = new OskTrace(OskTraceKind.Closed, osk.ShowId, osk.AppId, OskReasons.Exit);
        var commands = new List<Command> { new HideOsk(NextCmdId(), osk.ShowId) };

        // A page that is gone (Failed, NotRunning, Stopping) has nobody to tell; the one still alive in the background gets its field back.
        var app = OskApp(osk);
        if (app is { State: AppLifecycleState.Foreground or AppLifecycleState.Background } && PageOsk(app, active: false) is { } page)
        {
            commands.Add(page);
        }

        return commands;
    }

    private static OrchestratorResult IgnoredOsk(string reason, long? showId, string? appId) =>
        OrchestratorResult.None with { Osk = new OskTrace(OskTraceKind.Ignored, showId, appId, reason) };
}
