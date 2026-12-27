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
    /// Porażka stopu nie jest dowodem, że proces zniknął: stan zostaje <c>Stopping</c>, a korelacja czeka
    /// na <see cref="ProcessExited"/> albo na timeout <c>Stopping</c>. Nieudany <c>StartApp</c> przenosi aplikację
    /// w <c>Failed</c> także wtedy, gdy okno zdążyło już dać <c>Foreground</c>/<c>Background</c>; porażka komendy
    /// spoza korelacji startu nie zmienia stanu.
    /// </summary>
    private OrchestratorResult OnCommandFailed(CommandFailed failed)
    {
        if (_repairCmdId != 0 && failed.CmdId == _repairCmdId)
        {
            return OnRepairEnded();
        }

        if (OnUpdateCommandFailed(failed) is { } update)
        {
            return update;
        }

        if (OnElevatedWriteFailed(failed) is { } elevatedWrite)
        {
            return elevatedWrite;
        }

        if (OnSettingWriteFailed(failed) is { } settingWrite)
        {
            return settingWrite;
        }

        if (OnAutostartResult(failed.CmdId, SettingErrorCode.AutostartFailed) is { } autostart)
        {
            return autostart;
        }

        if (_pendingStarts.Remove(failed.CmdId, out var appId)
            && _appsById.TryGetValue(appId, out var app)
            && app.State is AppLifecycleState.Starting or AppLifecycleState.Foreground or AppLifecycleState.Background)
        {
            // A missing program is not a failure of the app: the tile says what is missing, with one warning only (AD-31, DW-386).
            if (app is { State: AppLifecycleState.Starting, Type: AppType.Native } && failed.ErrorCode == ErrorCode.ClientNotFound)
            {
                return EnterProgramMissing(app);
            }

            return EnterFailed(app, wasForeground: app.State == AppLifecycleState.Foreground, processAlive: true);
        }

        return OrchestratorResult.None;
    }

    /// <summary>
    /// The start of a <c>native</c> app whose program file is gone (AD-31): the tile goes to <c>Unavailable</c> with the reason, the start correlation and the
    /// deadline go away, and the focus and the input mode stay, because the home screen never left.
    /// </summary>
    private OrchestratorResult EnterProgramMissing(AppState app)
    {
        app.State = AppLifecycleState.Unavailable;
        app.UnavailableReason = UnavailableReason.ProgramMissing;
        DropPendingStarts(app.AppId);
        var commands = new List<Command>();
        if (CancelStartTimeout(app.AppId) is { } cancel)
        {
            commands.Add(cancel);
        }

        return new OrchestratorResult(commands, Snapshot());
    }

    /// <summary>
    /// Zakończony proces domyka <c>Stopping</c> tak samo jak potwierdzony <see cref="StopApp"/>.
    /// W żywym cyklu (<c>Starting</c>, <c>Foreground</c>, <c>Background</c>) fakt jest awarią i prowadzi w <c>Failed</c>;
    /// <c>NotRunning</c>, <c>Failed</c> i <c>Stopping</c> bez korelacji stopu ignorują go, bo spóźniony fakt nie może
    /// wskrzesić kafelka. Wyjątek (AD-10, AD-31): kafelek <c>native</c> i kafelek <c>moonlight</c> w trybie aplikacji z kodem wyjścia 0 w <c>Foreground</c> albo
    /// <c>Background</c> wracają do <c>NotRunning</c> (<see cref="EnterNotRunning"/>). Drugi wyjątek (AD-10): <c>Failed</c> po terminie <c>Stopping</c> aplikacji
    /// <c>native</c> albo <c>moonlight</c> (<see cref="AppState.StopFailed"/>) przechodzi w <c>NotRunning</c>, bo program, który przeżył stop, właśnie się skończył.
    /// </summary>
    private OrchestratorResult OnProcessExited(ProcessExited exited)
    {
        if (!_appsById.TryGetValue(exited.AppId, out var app))
        {
            return OrchestratorResult.None;
        }

        if (app.State == AppLifecycleState.Stopping)
        {
            if (FindPendingStop(app.AppId) is not { } cmdId)
            {
                return OrchestratorResult.None;
            }

            var pending = _pendingStops[cmdId];
            _pendingStops.Remove(cmdId);

            // Proces zniknął w czekaniu na stronę: nie ma czego zatrzymywać, a późny wynik strony to już tylko `staleAnswer`.
            var cancelClose = DropClose(app.AppId);
            var stopped = OnStopped(pending);
            return cancelClose is null ? stopped : stopped with { Commands = [cancelClose, .. stopped.Commands] };
        }

        // Proces z `Failed` (reguła zachowana przy żywym procesie) zginął: reguła znika, stan i widok bez zmian,
        // a spóźnione okno martwego procesu (DW-4) już nie przyjdzie. Po nieudanym stopie kafelek przestaje być uruchomiony.
        if (app.State == AppLifecycleState.Failed)
        {
            app.LateWindowExpected = false;
            if (app.StopFailed)
            {
                return EnterNotRunning(app, wasForeground: false);
            }

            return ForgetRule(app) is { } forget
                ? new OrchestratorResult([forget], null)
                : OrchestratorResult.None;
        }

        // AD-10, AD-31: a program that had a window and ends with code 0 (the user closed it) is a normal end, not a failure: a native app, and the client
        // of a Moonlight tile in app mode.
        if ((app.Type == AppType.Native || app.MoonlightAppMode) && exited.ExitCode == 0
            && app.State is AppLifecycleState.Foreground or AppLifecycleState.Background)
        {
            return EnterNotRunning(app, wasForeground: app.State == AppLifecycleState.Foreground);
        }

        return app.State is AppLifecycleState.Starting or AppLifecycleState.Foreground or AppLifecycleState.Background
            ? EnterFailed(app, wasForeground: app.State == AppLifecycleState.Foreground, processAlive: false)
            : OrchestratorResult.None;
    }

    /// <summary>
    /// Czysty koniec procesu aplikacji <c>native</c> albo <c>moonlight</c> w trybie aplikacji (AD-10, AD-31): kod wyjścia 0 w <c>Foreground</c> albo <c>Background</c>.
    /// Kolejność jak w <see cref="EnterFailed"/> po śmierci procesu: <c>Hwnd</c> znika, stan <c>NotRunning</c> (bez <c>LateWindowExpected</c>),
    /// korelacje startu i stopu przepadają, potem <see cref="ForgetProcessTree"/>. Na pierwszym planie dalej: nowe <c>transitionId</c>,
    /// <see cref="ShowShell"/>, routing <c>shell</c> i fokus z nowym <c>seq</c> na kafelku (AD-5, AD-16). W tle zostaje samo <see cref="ForgetProcessTree"/>.
    /// Różnica wobec <c>Failed</c>: stan to <c>NotRunning</c>, więc <c>appStateChanged</c> jest na poziomie <c>info</c>.
    /// </summary>
    private OrchestratorResult EnterNotRunning(AppState app, bool wasForeground)
    {
        app.Hwnd = null;
        app.State = AppLifecycleState.NotRunning;
        var cancelWindow = LowerAdoptionWindow(app);
        DropPendingStarts(app.AppId);
        DropPendingStops(app.AppId);

        var commands = new List<Command>();
        if (ForgetRule(app) is { } forget)
        {
            commands.Add(forget);
        }

        if (wasForeground)
        {
            NextTransitionId();
            commands.Add(new ShowShell(NextCmdId()));
            commands.Add(Route(InputMode.Shell, null, PointerPolicy.Blocked));
            _focus = new FocusRequest(app.AppId, ++_focusSeq);
        }

        if (CancelStartTimeout(app.AppId) is { } cancel)
        {
            commands.Add(cancel);
        }

        if (cancelWindow is not null)
        {
            commands.Add(cancelWindow);
        }

        if (DropClose(app.AppId) is { } cancelClose)
        {
            commands.Add(cancelClose);
        }

        return new OrchestratorResult(commands, Snapshot());
    }

    /// <summary>
    /// Awaria przy żywym procesie (<see cref="CdpLost"/>, AD-10; <see cref="PageVersionRejected"/>, AD-7) liczy się tylko
    /// w żywym cyklu: <c>Starting</c>, <c>Foreground</c> i <c>Background</c> prowadzą w <c>Failed</c>. <c>Stopping</c>
    /// należy do korelacji stopu, a <c>NotRunning</c> i <c>Failed</c> nie mają żywego procesu, którego awarię fakt
    /// mógłby raportować. <c>Stopping</c> czekające na stronę wypuszcza stop, bo odpowiedź już nie przyjdzie.
    /// </summary>
    private OrchestratorResult OnLiveFailure(string appId)
    {
        if (!_appsById.TryGetValue(appId, out var app))
        {
            return OrchestratorResult.None;
        }

        if (_closes.TryGetValue(appId, out var close))
        {
            return ReleaseClose(close, CloseOutcome.Dropped, "cdpLost");
        }

        return app.State is AppLifecycleState.Starting or AppLifecycleState.Foreground or AppLifecycleState.Background
            ? EnterFailed(app, wasForeground: app.State == AppLifecycleState.Foreground, processAlive: true)
            : OrchestratorResult.None;
    }

    /// <summary>
    /// Wspólne wejście w <c>Failed</c>: okno po awarii nie jest już pod kontrolą Orchestratora, więc <c>Hwnd</c> znika,
    /// a korelacje startu i stopu przepadają — spóźniony wynik startu albo stopu nie może już zmienić stanu.
    /// Timeout <c>Starting</c> jest anulowany ostatnią komendą batcha, bo zegar nie ma już czego pilnować.
    /// Awaria na pierwszym planie pokazuje shell i oddaje mu wejście (AD-5/AD-15), a fokus z nowym <c>seq</c>
    /// wskazuje kafelek, który padł (AD-16); to także decyzja o pierwszym planie, więc dostaje nowe
    /// <c>transitionId</c>. Kolejność komend jest istotna (AD-5): przy żywym procesie najpierw
    /// <see cref="MuteProcessTree"/> i <see cref="MinimizeWindow"/> (reguła i <c>RootPid</c> zostają do stopu),
    /// przy martwym <see cref="ForgetProcessTree"/> (i zerowanie <c>RootPid</c>), potem <see cref="ShowShell"/>,
    /// routing, na końcu timer. <c>ProcessExited</c> w tle zostawia tylko <see cref="ForgetProcessTree"/>.
    /// <c>Failed</c> nie trzyma okna także po spóźnionym attachu (DW-4): ten zapisuje tylko <c>RootPid</c>.
    /// </summary>
    private OrchestratorResult EnterFailed(AppState app, bool wasForeground, bool processAlive)
    {
        var hwnd = app.Hwnd;
        var others = app.OtherHwnds;
        var wasStopping = app.State == AppLifecycleState.Stopping;
        app.Hwnd = null;
        app.State = AppLifecycleState.Failed;
        var cancelWindow = LowerAdoptionWindow(app);
        DropPendingStarts(app.AppId);
        DropPendingStops(app.AppId);

        var commands = new List<Command>();
        if (!processAlive)
        {
            if (ForgetRule(app) is { } forget)
            {
                commands.Add(forget);
            }
        }
        else if (wasForeground && hwnd is { } liveHwnd)
        {
            commands.Add(new MuteProcessTree(NextCmdId(), app.RootPid));
            AddMinimize(commands, liveHwnd, others);
        }
        else if (wasStopping && app.RootPid > 0)
        {
            // OnStop odciszyło drzewo przed StopApp; żywy proces po timeoucie stopu wraca pod regułę wyciszenia.
            commands.Add(new MuteProcessTree(NextCmdId(), app.RootPid));
        }

        if (wasForeground)
        {
            NextTransitionId();
            commands.Add(new ShowShell(NextCmdId()));
            commands.Add(Route(InputMode.Shell, null, PointerPolicy.Blocked));
            _focus = new FocusRequest(app.AppId, ++_focusSeq);
        }

        if (CancelStartTimeout(app.AppId) is { } cancel)
        {
            commands.Add(cancel);
        }

        if (cancelWindow is not null)
        {
            commands.Add(cancelWindow);
        }

        // Timeout `Stopping` w czekaniu na stronę: stop przepadł z korelacją, więc termin nie ma czego wypuszczać.
        if (DropClose(app.AppId) is { } cancelClose)
        {
            commands.Add(cancelClose);
        }

        return new OrchestratorResult(commands, Snapshot());
    }

    /// <summary>Korelacje startu aplikacji tracą znaczenie po wejściu w <c>Failed</c>.</summary>
    private void DropPendingStarts(string appId)
    {
        var stale = new List<long>();
        foreach (var (cmdId, pendingAppId) in _pendingStarts)
        {
            if (pendingAppId == appId)
            {
                stale.Add(cmdId);
            }
        }

        foreach (var cmdId in stale)
        {
            _pendingStarts.Remove(cmdId);
        }
    }

    /// <summary>
    /// Korelacje stopu aplikacji tracą znaczenie po wejściu w <c>Failed</c>: spóźniony wynik <see cref="StopApp"/>
    /// nie może zamknąć kafelka w <c>NotRunning</c> ani wystartować go od nowa.
    /// </summary>
    private void DropPendingStops(string appId)
    {
        var stale = new List<long>();
        foreach (var (cmdId, pending) in _pendingStops)
        {
            if (pending.AppId == appId)
            {
                stale.Add(cmdId);
            }
        }

        foreach (var cmdId in stale)
        {
            _pendingStops.Remove(cmdId);
        }
    }
}
