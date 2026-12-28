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
    /// Wybór kafelka uruchamia aplikację w <c>NotRunning</c> (<c>cmdId</c> zostaje w korelacji startu) i planuje
    /// timeout <c>Starting</c> na <c>startingTimeout</c>, albo przywraca ją z <c>Background</c>. Start jest decyzją
    /// o pierwszym planie, więc przed <c>Starting</c> aplikacja dostaje bieżący <c>transitionId</c>; jeśli w międzyczasie
    /// zapadnie nowsza decyzja (Home, wybudzenie), spóźnione okno nie wejdzie na wierzch. Guard „inna aplikacja
    /// w <c>Foreground</c>/<c>Starting</c>” stoi tu, we wspólnym wejściu obu gałęzi, więc launch jest wtedy odrzucany;
    /// przełączanie między dwiema żywymi aplikacjami dokłada osobna gałąź.
    /// </summary>
    private OrchestratorResult OnLaunchApp(LaunchApp launch)
    {
        // The session is no tile: only launchGame reaches it (AD-30).
        if (!_appsById.TryGetValue(launch.AppId, out var app) || ReferenceEquals(app, _session))
        {
            return Ignored(launch, "nieznany appId");
        }

        // A tile that shows because the store of Moonlight cannot be read starts also when the user hid it (INV-4).
        if (IsHiddenOrHiding(app.AppId) && !_revealed.Contains(app.AppId))
        {
            return Ignored(launch, "the tile is hidden");
        }

        return Launch(app, nameof(LaunchApp));
    }

    // "Open Moonlight" (AD-26, AD-25): the one entry of the whole application, also when its tile is hidden; the tile stays hidden. A failed one restarts.
    private OrchestratorResult OnOpenMoonlight()
    {
        if (_apps.Find(app => app.MoonlightAppMode) is not { } app)
        {
            return Ignored(nameof(OpenMoonlight), "-", "no entry of the whole application");
        }

        if (_moonlightProgram && app.State == AppLifecycleState.Unavailable)
        {
            return OnOpenUnavailableMoonlight(app);
        }

        return app.State == AppLifecycleState.Failed ? OnStop(app.AppId, restart: true) : Launch(app, nameof(OpenMoonlight));
    }

    // The part of a launch after the check of the tile; <paramref name="intent"/> names the Intent of the log entry.
    private OrchestratorResult Launch(AppState app, string intent)
    {
        if (IsRemoving(app.AppId))
        {
            return Ignored(intent, app.AppId, "the tile is being removed");
        }

        // A type with no host ends in Unavailable at once, no commands (AD-10); before the guard, so another active app does not matter.
        if (app.State == AppLifecycleState.Unavailable)
        {
            return OrchestratorResult.None;
        }

        if (app.State == AppLifecycleState.NotRunning && !HasHost(app))
        {
            app.State = AppLifecycleState.Unavailable;
            return new OrchestratorResult([], Snapshot());
        }

        if (AnotherAppIsActive(app))
        {
            return Ignored(intent, app.AppId, "inna aplikacja jest aktywna");
        }

        if (app.State == AppLifecycleState.Background)
        {
            return app.Hwnd is { } hwnd ? OnResume(app, hwnd) : Ignored(intent, app.AppId, "brak okna aplikacji w tle");
        }

        if (app.State != AppLifecycleState.NotRunning)
        {
            return Ignored(intent, app.AppId, $"stan {app.State} nie pozwala na uruchomienie");
        }

        // The client of another entry ends first (AD-30): the tile stays NotRunning, and SettleClientStart closes and starts. The start also waits for the
        // end of a game, because its `quit` can end the stream of a new client.
        if (StartsClient(app) && (_ending is not null || _apps.Exists(HasLiveClient)))
        {
            _clientStart = new ClientStart(app.AppId, NextTransitionId(), intent, IsHiddenOrHiding(app.AppId));
            return OrchestratorResult.None;
        }

        var commands = StartEntry(app, NextTransitionId());
        return new OrchestratorResult(commands, Snapshot());
    }

    /// <summary>Odrzucenie <see cref="LaunchApp"/>: bez komend i snapshotu, z <see cref="IgnoredIntent"/> do logu pętli.</summary>
    private static OrchestratorResult Ignored(LaunchApp launch, string reason) =>
        Ignored(nameof(LaunchApp), launch.AppId, reason);

    /// <summary>Odrzucenie Intentu o danej nazwie: bez komend i snapshotu, z <see cref="IgnoredIntent"/> do logu pętli.</summary>
    private static OrchestratorResult Ignored(string intent, string appId, string reason) =>
        OrchestratorResult.None with { IgnoredIntent = new IgnoredIntent(intent, appId, reason) };

    /// <summary>
    /// Powrót z tła: proces żyje, więc wystarczą <see cref="ActivateWindow"/>, <see cref="UnmuteProcessTree"/> i routing wejścia aplikacji.
    /// Guard niezmiennika jednej aplikacji na pierwszym planie stoi w <see cref="OnLaunchApp"/>. Powrót jest
    /// nową decyzją o pierwszym planie, więc podbija <c>transitionId</c> i zapisuje je w aplikacji.
    /// </summary>
    private OrchestratorResult OnResume(AppState app, long hwnd)
    {
        app.ForegroundTransition = NextTransitionId();
        app.State = AppLifecycleState.Foreground;
        var activate = new ActivateWindow(NextCmdId(), hwnd);
        var unmute = new UnmuteProcessTree(NextCmdId(), app.RootPid);
        var routing = Route(InputMode.App, app.Type, app.Pointer);
        return new OrchestratorResult([activate, unmute, routing], Snapshot());
    }
}
