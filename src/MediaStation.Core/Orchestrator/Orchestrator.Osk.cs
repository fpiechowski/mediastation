using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Orchestrator;

/// <summary>What happened to the on-screen keyboard in one step: the kind of the <c>oskOpened</c>, <c>oskClosed</c> and <c>oskIgnored</c> log entries.</summary>
public enum OskTraceKind
{
    Opened,
    Closed,
    Ignored,
}

/// <summary>
/// What closed the keyboard, for the <c>action</c> field of the <c>oskClosed</c> entry (ticket 8.21, DW-285). A closed list: <c>reason=exit</c> alone
/// does not tell a Home from the app leaving; <c>back</c>, <c>done</c> and <c>keyboard</c> repeat their <see cref="OskReasons"/>. It never carries a
/// character, so it is not a key of the panel (AD-13). The log writes the member's name in lower case; <c>OrchestratorLoopTests</c> pins all four strings.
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
    /// the closes no Action caused (<c>textFocusLost</c>, the safety net after an exit). An <c>init</c> property, not a positional field, so a
    /// trace without it is the same value as before ticket 8.21.
    /// </summary>
    public OskCloseAction? Action { get; init; }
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

    /// <summary><c>Keyboard</c> over a <c>web</c> app whose page reported no text field.</summary>
    public const string NoTextFocus = "noTextFocus";

    /// <summary><c>Keyboard</c> over a <c>moonlight</c> or <c>native</c> app whose window handle is unknown.</summary>
    public const string NoWindow = "noWindow";

    /// <summary><c>Keyboard</c> in the <c>shell</c> mode: the Shell reports no <c>textFocus</c> (AD-9, DW-17).</summary>
    public const string ShellNoTextFocus = "shellNoTextFocus";

    /// <summary><see cref="OskCloseRequested"/> of another show than the current one, or of a closed keyboard.</summary>
    public const string StaleShowId = "staleShowId";

    /// <summary>Closed by <c>textFocus{active:false}</c> of the app the keyboard is over (AD-8, "Utrata pola"; ticket 8.8, DW-227).</summary>
    public const string TextFocusLost = "textFocusLost";
}

public sealed partial class Orchestrator
{
    // Show of the on-screen keyboard (AD-9). `null` means closed; when set, the mode is `osk` until the step ends (CloseOskAfterExit).
    private OskSession? _osk;
    private long _showId;

    /// <summary>
    /// The keyboard is open over <see cref="AppId"/> with the show <see cref="ShowId"/>. The mode before it is not stored: the keyboard opens only
    /// over the app in <c>Foreground</c> in the <c>app</c> mode, so the way back is that app (<see cref="RouteBeforeOsk"/>).
    /// </summary>
    private sealed record OskSession(long ShowId, string AppId);

    /// <summary>
    /// The page of a <c>web</c> app learns about the keyboard (AD-7, AD-9; ticket 8.4, DW-112): <see cref="SendPageOsk"/> with the app's own adoption flag,
    /// set explicitly like for every <c>SendPage*</c>. A <c>moonlight</c> or <c>native</c> app has no page, so it gets none.
    /// </summary>
    private SendPageOsk? PageOsk(AppState app, bool active) =>
        app.Type == AppType.Web ? new SendPageOsk(NextCmdId(), app.AppId, active, app.AdoptionPending) : null;

    /// <summary>
    /// <c>Keyboard</c> (<c>press</c>) in the <c>app</c> mode (AD-8, AD-9): a <c>web</c> app needs the page's <c>textFocus</c>, <c>moonlight</c> and
    /// <c>native</c> apps need only a known window. Without them nothing is sent and the trace says why.
    /// </summary>
    private OrchestratorResult OnKeyboardInApp(AppState app)
    {
        if (app.Type == AppType.Web)
        {
            return HasTextFocus(app.AppId)
                ? OpenOsk(app, OskTarget.Web(app.AppId), OskReasons.Keyboard)
                : IgnoredOsk(OskReasons.NoTextFocus, null, app.AppId);
        }

        return app.Hwnd is { } hwnd and not 0
            ? OpenOsk(app, OskTarget.Foreground(hwnd), OskReasons.Keyboard)
            : IgnoredOsk(OskReasons.NoWindow, null, app.AppId);
    }

    /// <summary>
    /// Shows the keyboard over <paramref name="app"/>: <see cref="ShowOsk"/> with a new <c>showId</c>, then routing <c>osk</c> with the app's type and a
    /// visible pointer (AD-8). It changes no <c>transitionId</c>, snapshot or app state. The routing carries <c>clipHwnd</c>, the handle of the keyboard
    /// window, so InputHub confines the cursor to it (AD-8, ticket 8.6); an unknown handle (<c>0</c>) leaves <c>clipHwnd</c> <c>null</c>, which is no confinement.
    /// </summary>
    private OrchestratorResult OpenOsk(AppState app, OskTarget target, string reason)
    {
        var showId = ++_showId;
        _osk = new OskSession(showId, app.AppId);
        var commands = new List<Command> { new ShowOsk(NextCmdId(), target, showId) };
        if (PageOsk(app, active: true) is { } page)
        {
            commands.Add(page);
        }

        long? clipHwnd = _foreground is { OskHwnd: not 0 and var oskHwnd } ? oskHwnd : null;
        commands.Add(Route(InputMode.Osk, app.Type, PointerPolicy.Allowed, clipHwnd));
        return new OrchestratorResult(commands, null)
        {
            Osk = new OskTrace(OskTraceKind.Opened, showId, app.AppId, reason),
        };
    }

    /// <summary>
    /// An Action in the <c>osk</c> mode (AD-8): Home hides the keyboard and then goes the usual way, without a second routing; <c>Keyboard</c> (<c>press</c>)
    /// closes it; the navigation Actions and OK <c>repeat</c> go to the keyboard only (<see cref="SendOskAction"/>); everything else is dropped. The Shell and the page get nothing,
    /// except the Home that the Shell always gets.
    /// </summary>
    private OrchestratorResult OnOskAction(ActionMessage action, OskSession osk)
    {
        if (action.Kind == ActionKind.Home)
        {
            var hidden = CloseOsk(OskReasons.Exit, restoreRouting: false, OskCloseAction.Home);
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
            return requested.Key == OskCloseKey.Back
                ? CloseOsk(OskReasons.Back, restoreRouting: true, OskCloseAction.Back)
                : CloseOsk(OskReasons.Done, restoreRouting: true, OskCloseAction.Done);
        }

        return IgnoredOsk(OskReasons.StaleShowId, requested.ShowId, null);
    }

    /// <summary>
    /// Hides the keyboard: <see cref="HideOsk"/> with the current <c>showId</c> and, unless the caller routes on its own (Home), routing back to the
    /// mode before the keyboard (<see cref="RouteBeforeOsk"/>).
    /// </summary>
    private OrchestratorResult CloseOsk(string reason, bool restoreRouting, OskCloseAction? action = null)
    {
        var osk = _osk!;
        _osk = null;
        var commands = new List<Command> { new HideOsk(NextCmdId(), osk.ShowId) };
        if (PageOsk(_appsById[osk.AppId], active: false) is { } page)
        {
            commands.Add(page);
        }

        if (restoreRouting)
        {
            commands.Add(RouteBeforeOsk(osk));
        }

        return new OrchestratorResult(commands, null)
        {
            Osk = new OskTrace(OskTraceKind.Closed, osk.ShowId, osk.AppId, reason) { Action = action },
        };
    }

    /// <summary>The app, when it is still in <c>Foreground</c>, gets its routing back; otherwise the Shell does.</summary>
    private SetInputRouting RouteBeforeOsk(OskSession osk) =>
        _appsById[osk.AppId] is { State: AppLifecycleState.Foreground } app
            ? Route(InputMode.App, app.Type, app.Pointer)
            : Route(InputMode.Shell, null, PointerPolicy.Blocked);

    /// <summary>
    /// Safety net, run once per step after the decision: when the keyboard is open but the mode is no longer <c>osk</c> or its app is no longer in
    /// <c>Foreground</c> (<see cref="CdpLost"/>, <see cref="ProcessExited"/>, a switch from outside, resume), the step gets <see cref="HideOsk"/> (and,
    /// for a <c>web</c> app, <see cref="SendPageOsk"/> with <c>active: false</c>) as its first commands. The mode was already settled by <see cref="Route"/>,
    /// so there is no routing here. Returns an empty list when nothing is open or nothing left.
    /// </summary>
    private List<Command> CloseOskAfterExit(out OskTrace? trace)
    {
        trace = null;
        if (_osk is not { } osk
            || (_mode == InputMode.Osk && _appsById[osk.AppId].State == AppLifecycleState.Foreground))
        {
            return [];
        }

        _osk = null;
        trace = new OskTrace(OskTraceKind.Closed, osk.ShowId, osk.AppId, OskReasons.Exit);
        var commands = new List<Command> { new HideOsk(NextCmdId(), osk.ShowId) };

        // A page that is gone (Failed, NotRunning, Stopping) has nobody to tell; the one still alive in the background gets its field back.
        var app = _appsById[osk.AppId];
        if (app.State is AppLifecycleState.Foreground or AppLifecycleState.Background && PageOsk(app, active: false) is { } page)
        {
            commands.Add(page);
        }

        return commands;
    }

    private static OrchestratorResult IgnoredOsk(string reason, long? showId, string? appId) =>
        OrchestratorResult.None with { Osk = new OskTrace(OskTraceKind.Ignored, showId, appId, reason) };
}
