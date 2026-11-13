using System;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

/// <summary>Fakt <c>textFocus</c> do wpisu <c>pageTextFocusHandled</c> w logu: <see cref="Ignored"/> mówi, że aplikacja nie była aktywna (AD-7).</summary>
public sealed record TextFocusHandled(string AppId, bool Active, bool Ignored);

public sealed partial class Orchestrator
{
    // Aplikacja, której strona zgłosiła pole z fokusem. Wystarczy jedno pole, bo `Foreground` ma najwyżej jedna aplikacja.
    private string? _textFocusApp;

    /// <summary>Czy aktywna aplikacja zgłosiła pole z fokusem (AD-9). Read by the <c>Keyboard</c> gate in <c>app</c> + <c>web</c> (<see cref="OnKeyboardInApp"/>).</summary>
    internal bool HasTextFocus(string appId) => string.Equals(_textFocusApp, appId, StringComparison.Ordinal);

    /// <summary>
    /// Tylko aplikacja w <c>Foreground</c> zmienia pamięć (AD-7); fakt nie daje snapshotu. <c>active:true</c> of a <c>web</c> app in the <c>app</c> mode
    /// opens the keyboard (AD-9, DW-109) unless it is already open; the result then carries <see cref="OrchestratorResult.TextFocus"/> too.
    /// </summary>
    private OrchestratorResult OnPageTextFocus(PageTextFocusReported reported)
    {
        if (!_appsById.TryGetValue(reported.AppId, out var app) || app.State != AppLifecycleState.Foreground)
        {
            return OrchestratorResult.None with { TextFocus = new TextFocusHandled(reported.AppId, reported.Active, Ignored: true) };
        }

        _textFocusApp = reported.Active ? app.AppId : null;
        var handled = new TextFocusHandled(reported.AppId, reported.Active, Ignored: false);
        if (reported.Active && app.Type == AppType.Web && _mode == InputMode.App && _osk is null)
        {
            return OpenOsk(app, OskTarget.Web(app.AppId), OskReasons.TextFocus) with { TextFocus = handled };
        }

        return OrchestratorResult.None with { TextFocus = handled };
    }

    /// <summary>Jedno miejsce dla każdego wyjścia z <c>Foreground</c> (AD-9): po powrocie strona musi zgłosić fakt od nowa.</summary>
    private void ForgetTextFocusOutsideForeground()
    {
        if (_textFocusApp is { } appId && _appsById[appId].State != AppLifecycleState.Foreground)
        {
            _textFocusApp = null;
        }
    }

    /// <summary>Nowa sesja: nawigacja nie daje <c>focusout</c>, a po reconnekcie fakt mógł zginąć. Bez fokusu OSK się nie otwiera, więc to bezpieczny kierunek.</summary>
    private void ForgetTextFocusOfSession(string appId)
    {
        if (HasTextFocus(appId))
        {
            _textFocusApp = null;
        }
    }
}
