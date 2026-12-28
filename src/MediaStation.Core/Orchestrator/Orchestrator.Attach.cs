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
    /// Okno bez wcześniejszego <c>StartApp</c> (<c>NotRunning</c> albo <c>Unavailable</c> z powodem, AD-31) jest adopcją: zapis <c>hwnd</c>, przejście
    /// w <c>Background</c> i <see cref="MinimizeWindow"/>, a shell zostaje na wierzchu. Okno po starcie daje
    /// <c>Foreground</c>, gdy decyzja o starcie wciąż jest bieżąca: aktywacja okna i routing wejścia według tabeli
    /// AD-8. Gdy w międzyczasie zapadła nowsza decyzja (Home, wybudzenie), okno dostaje kompensację:
    /// <see cref="MuteProcessTree"/>, <see cref="MinimizeWindow"/> i <c>Background</c> bez <see cref="ActivateWindow"/> i bez routingu, bo shell
    /// ma zostać na wierzchu (AD-14). Timeout <c>Starting</c> jest wtedy zdejmowany, a zapisane <c>hwnd</c> pozwala
    /// wrócić przez <c>LaunchApp</c>. Spóźnione okno po timeoucie <c>Starting</c> (<c>Failed</c> z flagą, DW-4) dostaje
    /// jedną kompensację w <see cref="OnLateWindow"/>. W <c>Foreground</c> i <c>Background</c> fakt z tym samym <c>rootPid</c> i innym
    /// <c>hwnd</c> to zmiana okna w obrębie procesu (AD-15): tylko <c>Hwnd</c> się zmienia, a <see cref="SetManagedWindows"/> dokłada
    /// <see cref="WithManagedWindows"/>. Poza tym fakt w innym stanie, także w <c>Unavailable</c> bez powodu, jest ignorowany.
    /// </summary>
    private OrchestratorResult OnAppWindowAttached(AppWindowAttached attached)
    {
        if (!_appsById.TryGetValue(attached.AppId, out var app))
        {
            return OrchestratorResult.None;
        }

        // Adopcję rozpoznaje sam stan: `StartApp` ustawia `Starting` synchronicznie w tym samym handlerze,
        // więc `NotRunning` znaczy brak startu w locie i brak terminu `Starting` do skorelowania.
        // A live window also wins over a missing program or browser (AD-31): the process runs, so it is adopted.
        if (app.State == AppLifecycleState.NotRunning
            || app is { State: AppLifecycleState.Unavailable, UnavailableReason: not null })
        {
            TakeElevated(app, attached);
            if (ReferenceEquals(app, _session))
            {
                return OnAdoptSession(attached);
            }

            app.RunsMoonlight = IsMoonlightEntry(app);
            return CloseSecondClient(app, OnAdopt(app, attached.Hwnd, attached.OtherHwnds, attached.RootPid, attached.Adopted));
        }

        if (app.State == AppLifecycleState.Failed)
        {
            if (!app.LateWindowExpected)
            {
                return OrchestratorResult.None;
            }

            TakeElevated(app, attached);
            return OnLateWindow(app, attached);
        }

        // AD-15, "Zmiana okna": a fact of the same process with another window is a change of window inside the process (Moonlight in app mode:
        // the Qt list of hosts and the SDL stream window). Only `Hwnd` moves; `SetManagedWindows` follows from `WithManagedWindows`. No window
        // command, no state change, no sound: Moonlight raises its own window. Another `rootPid` or the same `hwnd` changes nothing.
        // A website tile is the exception (AD-31, `OnWebsiteWindows`).
        if (app.State is AppLifecycleState.Foreground or AppLifecycleState.Background)
        {
            if (app.RootPid != attached.RootPid)
            {
                return OrchestratorResult.None;
            }

            // A repeated fact can raise `elevated` of the run (AD-26), also with the same window.
            TakeElevated(app, attached);
            if (app.Type == AppType.Website)
            {
                return OnWebsiteWindows(app, attached);
            }

            app.Hwnd = attached.Hwnd;
            return OrchestratorResult.None;
        }

        if (app.State != AppLifecycleState.Starting)
        {
            return OrchestratorResult.None;
        }

        // The window of the client of before, found while the session starts another game: the host closes that client (AD-30).
        if (ReferenceEquals(app, _session)
            && attached.Game is { } game
            && (_target is null || game.HostId != _target.HostId || game.GameId != _target.GameId))
        {
            return OrchestratorResult.None;
        }

        TakeElevated(app, attached);
        app.Hwnd = attached.Hwnd;
        app.OtherHwnds = attached.OtherHwnds ?? [];
        app.RootPid = attached.RootPid;
        if (app.ForegroundTransition != _transitionId)
        {
            app.State = AppLifecycleState.Background;
            var compensating = new List<Command> { new MuteProcessTree(NextCmdId(), attached.RootPid) };
            AddMinimize(compensating, attached.Hwnd, attached.OtherHwnds);
            if (CancelStartTimeout(app.AppId) is { } staleTimer)
            {
                compensating.Add(staleTimer);
            }

            if (attached.Adopted && RaiseAdoptionWindow(app) is { } compensatingWindow)
            {
                compensating.Add(compensatingWindow);
            }

            return new OrchestratorResult(compensating, Snapshot());
        }

        app.State = AppLifecycleState.Foreground;
        var activate = new ActivateWindow(NextCmdId(), attached.Hwnd);
        var unmute = new UnmuteProcessTree(NextCmdId(), attached.RootPid);
        var routing = Route(InputMode.App, app.Type, app.Pointer);
        var commands = new List<Command> { activate, unmute, routing };

        // Okno zdążyło przed deadlinem: timeout `Starting` traci znaczenie, a scheduler dostaje jawne anulowanie.
        if (CancelStartTimeout(app.AppId) is { } cancel)
        {
            commands.Add(cancel);
        }

        // An OK that came before the probe's fact: the process found alive is adopted while the app is already starting (DW-191).
        if (attached.Adopted && RaiseAdoptionWindow(app) is { } window)
        {
            commands.Add(window);
        }

        return new OrchestratorResult(commands, Snapshot());
    }

    /// <summary>
    /// The windows of a running website tile changed (AD-31): <c>Hwnd</c> is the current window, the newest window that the page opened or else the
    /// main one, and <c>OtherHwnds</c> are the rest. Unlike AD-15 the tile raises its current window itself: after Home and a return the older
    /// window is minimized and Edge does not restore it when the newer one closes. In <c>Foreground</c> another <c>Hwnd</c> gives
    /// <see cref="ActivateWindow"/>. In <c>Background</c> a window that the tile did not have gets <see cref="MinimizeWindow"/>, and then
    /// <see cref="ShowShell"/> when no app is active. No state change, no snapshot and no sound command.
    /// </summary>
    private OrchestratorResult OnWebsiteWindows(AppState app, AppWindowAttached attached)
    {
        var previous = app.Hwnd;
        var known = new HashSet<long>(app.OtherHwnds);
        if (previous is { } current)
        {
            known.Add(current);
        }

        app.Hwnd = attached.Hwnd;
        app.OtherHwnds = attached.OtherHwnds ?? [];
        var commands = new List<Command>();
        if (app.State == AppLifecycleState.Foreground)
        {
            if (previous != attached.Hwnd)
            {
                commands.Add(new ActivateWindow(NextCmdId(), attached.Hwnd));
            }
        }
        else
        {
            foreach (var hwnd in app.OtherHwnds.Append(attached.Hwnd).Where(hwnd => !known.Contains(hwnd)))
            {
                commands.Add(new MinimizeWindow(NextCmdId(), hwnd));
            }

            if (commands.Count > 0 && !AnotherAppIsActive(app))
            {
                commands.Add(new ShowShell(NextCmdId()));
            }
        }

        return commands.Count == 0 ? OrchestratorResult.None : new OrchestratorResult(commands, null);
    }

    /// <summary>
    /// Spóźnione okno po timeoucie <c>Starting</c> (DW-4): host nie minimalizuje okien (AD-14/15), więc Orchestrator
    /// chowa je raz, w kolejności z <see cref="OnAdopt"/> (AD-5): <see cref="MuteProcessTree"/>,
    /// <see cref="MinimizeWindow"/> i <see cref="ShowShell"/> tylko wtedy, gdy inna aplikacja nie jest aktywna.
    /// Zapisuje wyłącznie <c>RootPid</c>, żeby Close/Restart odciszyły drzewo przed stopem i zapomniały regułę po nim;
    /// <c>Failed</c> nadal nie ma <c>Hwnd</c>. Stan, snapshot, <c>transitionId</c> i fokus się nie zmieniają.
    /// </summary>
    private OrchestratorResult OnLateWindow(AppState app, AppWindowAttached attached)
    {
        app.LateWindowExpected = false;
        app.RootPid = attached.RootPid;
        var commands = new List<Command> { new MuteProcessTree(NextCmdId(), attached.RootPid) };
        AddMinimize(commands, attached.Hwnd, attached.OtherHwnds);
        if (!AnotherAppIsActive(app))
        {
            commands.Add(new ShowShell(NextCmdId()));
        }

        return new OrchestratorResult(commands, null);
    }

    /// <summary>
    /// Adopcja żywej aplikacji po restarcie (AD-10): <c>hwnd</c> trafia do stanu, aplikacja ląduje w <c>Background</c>,
    /// a shell zostaje na ekranie głównym. Adopcja nie jest decyzją o pierwszym planie: nie podbija
    /// <c>transitionId</c> ani <c>_focusSeq</c>, nie wysyła routingu wejścia, a jedyny jej timer to termin <c>pause</c> aplikacji <c>web</c>. Kolejność jest ta
    /// sama co w Home (AD-5/AD-15): najpierw <see cref="MuteProcessTree"/> (zapisuje też sesje wyciszone przez zabity MediaStation w księdze, więc późniejszy <see cref="UnmuteProcessTree"/> je odcisza), potem <see cref="MinimizeWindow"/>, potem <see cref="ShowShell"/> — i tylko
    /// wtedy, gdy inna aplikacja nie jest aktywna, bo sondy są fire-and-forget i odpowiedź hosta może dotrzeć po
    /// wyborze kafelka. Aplikacja <c>web</c> dostaje od razu termin i <see cref="ShowShell"/>, a wyciszenie i minimalizacja czekają na wynik <c>pause</c>, które pójdzie po
    /// <see cref="PageSessionReady"/>, bo adoptowany odcinek może grać, a strona nie jest jeszcze pod CDP.
    /// </summary>
    private OrchestratorResult OnAdopt(AppState app, long hwnd, IReadOnlyList<long>? others, int rootPid, bool adopted)
    {
        app.Hwnd = hwnd;
        app.OtherHwnds = others ?? [];
        app.RootPid = rootPid;
        app.State = AppLifecycleState.Background;

        // The adopted page has not answered yet: until PageSessionReady its unreachable page is expected (ticket 12.12, AD-14).
        // The window has a fixed deadline (DW-190); the flag and its timer come from one place.
        var window = adopted ? RaiseAdoptionWindow(app) : null;
        var commands = app.Type == AppType.Web ? BeginLeave(app, sendPause: false) : HideCommands(app);
        if (!AnotherAppIsActive(app))
        {
            commands.Add(new ShowShell(NextCmdId()));
        }

        if (window is not null)
        {
            commands.Add(window);
        }

        return new OrchestratorResult(commands, Snapshot());
    }
}
