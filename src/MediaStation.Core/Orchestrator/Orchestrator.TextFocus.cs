using System;
using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

/// <summary>A <c>textFocus</c> fact for the <c>pageTextFocusHandled</c> log entry: <see cref="Ignored"/> means an unknown app, an app without a page (not <c>web</c> and not <c>website</c>) or a state that forgets the memory (AD-7, AD-31).</summary>
public sealed record TextFocusHandled(string AppId, bool Active, bool Ignored);

public sealed partial class Orchestrator
{
    // Apps whose page last reported a field with focus (AD-7, "Kierunek DW-110"). A set, not one app: a fact remembered in `Background` belongs
    // to another app than the one in `Foreground`.
    private readonly HashSet<string> _textFocusApps = new(StringComparer.Ordinal);

    /// <summary>Whether the last fact of the app is a field with focus (AD-9). Read by the <c>Keyboard</c> gate in <c>app</c> + <c>web</c> (<see cref="OnKeyboardInApp"/>).</summary>
    internal bool HasTextFocus(string appId) => _textFocusApps.Contains(appId);

    /// <summary>
    /// The keyboard target of a field of the page of <paramref name="app"/>: a <c>web</c> page takes the characters itself, a website tile gets them in its
    /// window (AD-31), like any other app without a page; without a known window there is no target.
    /// </summary>
    private static OskTarget FieldTarget(AppState app) =>
        app.Type == AppType.Web ? OskTarget.Web(app.AppId)
        : app.Hwnd is { } hwnd and not 0 ? OskTarget.Foreground(hwnd)
        : OskTarget.None;

    /// <summary>
    /// A <c>web</c> app and a website tile remember their last fact in <c>Starting</c>, <c>Foreground</c> and <c>Background</c> (AD-7, "Kierunek DW-110"; AD-31;
    /// <see cref="RemembersTextFocus"/>); a fact of an unknown app, of another type or in any other state (<c>NotRunning</c>, <c>Stopping</c>, <c>Failed</c>, <c>Unavailable</c>) is ignored. The fact gives no snapshot. Only in <c>Foreground</c> does it
    /// also act: <c>active:true</c> in the <c>app</c> mode opens the keyboard (AD-9, DW-109) unless it is already open, and the result then carries
    /// <see cref="OrchestratorResult.TextFocus"/> too. <c>active:false</c> of the app the open keyboard is over closes it like "Done" (AD-8, "Utrata pola";
    /// ticket 8.8, DW-227): the keyboard over a page without a field would hold a second focus and have no target for characters. A fact of another
    /// app, <c>false</c> with the keyboard closed and <c>true</c> with it open close nothing. A fact remembered outside <c>Foreground</c> never opens
    /// the keyboard, not even on the return (ticket 8.9, DW-110): only the <c>Keyboard</c> gate reads it.
    /// </summary>
    private OrchestratorResult OnPageTextFocus(PageTextFocusReported reported)
    {
        if (!_appsById.TryGetValue(reported.AppId, out var app) || app.Type is not (AppType.Web or AppType.Website) || !RemembersTextFocus(app.State))
        {
            return OrchestratorResult.None with { TextFocus = new TextFocusHandled(reported.AppId, reported.Active, Ignored: true) };
        }

        if (reported.Active)
        {
            _textFocusApps.Add(app.AppId);
        }
        else
        {
            _textFocusApps.Remove(app.AppId);
        }

        var handled = new TextFocusHandled(reported.AppId, reported.Active, Ignored: false);
        if (app.State != AppLifecycleState.Foreground)
        {
            return OrchestratorResult.None with { TextFocus = handled };
        }

        if (reported.Active && _mode == InputMode.App && _osk is null)
        {
            return OpenOsk(app, FieldTarget(app), OskReasons.TextFocus) with { TextFocus = handled };
        }

        if (reported.Active && _mode == InputMode.Osk && FieldTarget(app).Kind != OskTargetKind.None
            && _osk is { Target.Kind: OskTargetKind.None } bare && string.Equals(bare.AppId, app.AppId, StringComparison.Ordinal))
        {
            return GainOskField(app, bare) with { TextFocus = handled };
        }

        // Only a keyboard with a field closes with it (DW-227); one without a field has nothing to lose, so the fact is only remembered. Over a website tile
        // the keyboard of a field and of the Keyboard button type into the window, and both close (AD-31).
        if (!reported.Active && _mode == InputMode.Osk
            && _osk is { } osk && osk.Target.Kind == (app.Type == AppType.Web ? OskTargetKind.Web : OskTargetKind.Foreground)
            && string.Equals(osk.AppId, app.AppId, StringComparison.Ordinal))
        {
            return CloseOsk(OskReasons.TextFocusLost, restoreRouting: true) with { TextFocus = handled };
        }

        return OrchestratorResult.None with { TextFocus = handled };
    }

    /// <summary>
    /// One place for every state that ignores the fact (AD-7): every state outside <see cref="RemembersTextFocus"/> (the end of the app: <c>NotRunning</c>, <c>Stopping</c>,
    /// <c>Failed</c>; an app without a host: <c>Unavailable</c>) forgets its field.
    /// Leaving <c>Foreground</c> for <c>Background</c> does not, because the page repeats nothing when the window comes back. <c>Starting</c> is entered
    /// from <c>NotRunning</c>, <c>Failed</c> and (restart, inside one <c>Handle</c>, see <c>OnStopped</c>) <c>Stopping</c>; each entry forgets explicitly
    /// through <see cref="ForgetTextFocusOfSession"/>, so no fact of the old session survives, while a fact reported later in <c>Starting</c> does.
    /// </summary>
    private void ForgetTextFocusOfEndedApps()
    {
        if (_textFocusApps.Count == 0)
        {
            return;
        }

        _textFocusApps.RemoveWhere(appId => !_appsById.TryGetValue(appId, out var app) || !RemembersTextFocus(app.State));
    }

    /// <summary>
    /// The states in which an app keeps the last <c>textFocus</c> fact (DW-281): a list of the allowed states, so a state added later is refused by default and
    /// needs a decision here. One function for <see cref="OnPageTextFocus"/> and <see cref="ForgetTextFocusOfEndedApps"/>, so the two cannot drift apart.
    /// </summary>
    internal static bool RemembersTextFocus(AppLifecycleState state) =>
        state is AppLifecycleState.Starting or AppLifecycleState.Foreground or AppLifecycleState.Background;

    /// <summary>A new session: a navigation gives no <c>focusout</c> and after a reconnect the fact may be lost. Without focus the keyboard does not open, so this is the safe direction.</summary>
    private void ForgetTextFocusOfSession(string appId) => _textFocusApps.Remove(appId);
}
