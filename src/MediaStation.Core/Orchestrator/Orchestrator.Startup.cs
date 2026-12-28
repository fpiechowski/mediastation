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
    /// Start pętli: ekran główny z nowym <c>seq</c> fokusu plus <see cref="SetInputRouting"/> z trybem <c>shell</c>
    /// i po jednej sondzie <see cref="ProbeExisting"/> dla każdej pozycji <c>apps.json</c>, w kolejności pliku.
    /// Sondy są fire-and-forget (AD-14): host albo podpina żywe okno przez <see cref="AppWindowAttached"/>,
    /// albo milczy, a spóźniona odpowiedź ląduje w adopcji w <see cref="OnAppWindowAttached"/>. Drugi start też
    /// wysyła routing z nowym <c>epoch</c>, bo to jedyny przypadek powtórzenia trybu.
    /// On the config error screen (AD-24) the start gives only the routing and the snapshot: no probe, no cleanup of mutes and no update check.
    /// </summary>
    private OrchestratorResult OnOrchestratorStarted()
    {
        var commands = new List<Command>(_apps.Count + 2)
        {
            Route(InputMode.Shell, null, PointerPolicy.Blocked),
        };
        if (_configErrors.Count > 0)
        {
            return OnDefaultFocus(commands);
        }

        // The hosts and the router know an app only from the registry (AD-25), so it goes before the first probe. No answer is matched with it.
        commands.Add(new SetAppRegistry(0) { Entries = _entries });

        // Before the probes: the native host does not take the window of this program.
        if (_program?.Exe is { } moonlight)
        {
            _inUse = moonlight;
            commands.Add(new UseMoonlightProgram(0) { Exe = moonlight });
        }

        foreach (var app in _apps)
        {
            // The session is no tile: its client of an earlier instance is adopted only for a game of the catalog (AD-30).
            if (ReferenceEquals(app, _session))
            {
                if (GamesToAdopt() is { Count: > 0 } games)
                {
                    commands.Add(new ProbeExisting(NextCmdId(), app.AppId) { Games = games });
                }

                continue;
            }

            // An adopted application would have no tile (AD-25).
            if (IsHidden(app.AppId))
            {
                _notProbed.Add(app.AppId);
            }
            else
            {
                commands.Add(new ProbeExisting(NextCmdId(), app.AppId));
            }
        }

        // Once per process: a second start (never in the app, only in tests) does not plan a second cleanup.
        if (_staleMuteStartedAt is null)
        {
            _staleMuteStartedAt = _time.GetUtcNow();
            commands.Add(ScheduleStaleMuteCheck(StaleMuteCleanupPolicy.FirstCheck));
        }

        // The keyboard and the settings start with the values of this run (AD-25, AD-32). No answer of them is matched with a command, so they
        // take no number, like the first update check.
        commands.Add(new SetLanguage(0, LanguageRule.Resolve(_preferences.Language, _windowsLanguage)));
        commands.Add(new ReadAutostart(0));
        if (_moonlightCatalog && !MoonlightAbsent)
        {
            ReadStore(commands);
        }

        AddUpdateStart(commands);

        return OnDefaultFocus(commands) with { Settings = SettingsState() };
    }

    private ScheduleTimer ScheduleStaleMuteCheck(TimeSpan after) =>
        new(0, StaleMuteCleanupPolicy.TimerId, StaleMuteCleanupPolicy.TimerOwner, _time.GetUtcNow() + after);

    /// <summary>
    /// End of the adoption window after the start (AD-14): once nothing waits for an adopted page or a leave, the AudioRouter clears the mutes the earlier
    /// instance left behind (AD-5). It waits at most <see cref="StaleMuteCleanupPolicy.Latest"/> from the start and sends the command once.
    /// </summary>
    private OrchestratorResult OnStaleMuteCheck()
    {
        if (_staleMuteStartedAt is not { } started || _staleMuteCleared)
        {
            return OrchestratorResult.None;
        }

        var elapsed = _time.GetUtcNow() - started;
        var pending = _apps.Exists(app => app.AdoptionPending);
        if (!StaleMuteCleanupPolicy.ShouldClear(elapsed, pending, _leaves.Count > 0))
        {
            return new OrchestratorResult([ScheduleStaleMuteCheck(StaleMuteCleanupPolicy.Recheck)], null);
        }

        _staleMuteCleared = true;
        return new OrchestratorResult([new ClearStaleAudioMutes(NextCmdId())], null);
    }

    /// <summary>
    /// Ekran główny z nowym <c>seq</c> fokusu i nowym <c>transitionId</c>: kolejna decyzja o pierwszym planie
    /// zastępuje poprzednią, więc spóźniony <see cref="AppWindowAttached"/> po starcie pętli nie wchodzi na wierzch.
    /// </summary>
    private OrchestratorResult OnDefaultFocus(IReadOnlyList<Command>? commands = null)
    {
        NextTransitionId();
        _focusSeq++;
        _focus = new FocusRequest(FocusRequest.DefaultTarget, _focusSeq);
        return new OrchestratorResult(commands ?? Array.Empty<Command>(), Snapshot());
    }

    /// <summary>
    /// Wybudzenie z Modern Standby: pełna polityka pierwszej decyzji po powrocie. Nowe <c>transitionId</c>
    /// powstaje przed komendami, bo wybudzenie zastępuje każdą wcześniejszą decyzję o pierwszym planie —
    /// okno startujące w trakcie wybudzenia trafi w kompensację z <see cref="OnAppWindowAttached"/>,
    /// a timeout <c>Starting</c> biegnie dalej. Aplikacja z <c>Foreground</c> schodzi do <c>Background</c>
    /// w kolejności Home (AD-5/AD-15): <see cref="MuteProcessTree"/>, <see cref="MinimizeWindow"/>, <see cref="ShowShell"/>, routing <c>shell</c>.
    /// Aplikacja webowa dostaje od razu termin, <see cref="ShowShell"/> i routing, a wyciszenie i minimalizacja czekają na wynik <c>pause</c>, które pójdzie po <see cref="PageSessionReady"/>.
    /// Na końcu każda aplikacja webowa w <c>Foreground</c> albo <c>Background</c> dostaje fire-and-forget
    /// <see cref="RenewSession"/> w kolejności <c>apps.json</c>: po schowaniu shell ma wrócić na wierzch,
    /// a zminimalizowana przeglądarka nadal potrzebuje świeżej sesji CDP. Gdy nic nie jest w <c>Foreground</c>,
    /// routing i minimalizacja nie lecą — <c>Background</c>, <c>Starting</c> i <c>Stopping</c> utrzymują
    /// tryb <c>shell</c> — ale lecą jedno <see cref="ShowShell"/>, przed <see cref="RenewSession"/>, bo obce okno
    /// (np. Edge „Nowa karta”) mogło po wybudzeniu zakryć shell (AD-10, bilet 14.13). Spóźnione okno <c>Starting</c>
    /// dostaje tylko kompensację <see cref="MinimizeWindow"/>. <c>Starting</c>, <c>Stopping</c>, <c>Failed</c>
    /// i <c>NotRunning</c> nie dostają <see cref="RenewSession"/>. Aplikacja z <c>Foreground</c> bez znanego <c>hwnd</c>
    /// nie dostaje żadnej komendy okienkowej: zostaje na pierwszym planie, więc <see cref="ShowShell"/> bez routingu
    /// dałby niespójny stan.
    /// </summary>
    private OrchestratorResult OnSystemResumed()
    {
        NextTransitionId();
        _focusSeq++;
        _focus = new FocusRequest(FocusRequest.DefaultTarget, _focusSeq);

        var commands = new List<Command>();
        var foreground = _apps.Find(candidate => candidate.State == AppLifecycleState.Foreground);
        if (foreground is null)
        {
            // The mode is already `shell`, but a foreign window may cover it after the wake (AD-10): no routing, no minimize.
            commands.Add(new ShowShell(NextCmdId()));
        }
        else if (foreground.Hwnd is { } hwnd)
        {
            foreground.State = AppLifecycleState.Background;
            if (foreground.Type == AppType.Web)
            {
                // Przed uśpieniem sesja mogła paść, więc `pause` czeka na PageSessionReady; termin liczy się od wybudzenia.
                commands.AddRange(BeginLeave(foreground, sendPause: false));
            }
            else
            {
                commands.Add(new MuteProcessTree(NextCmdId(), foreground.RootPid));
                AddMinimize(commands, hwnd, foreground.OtherHwnds);
            }

            commands.Add(new ShowShell(NextCmdId()));
            commands.Add(Route(InputMode.Shell, null, PointerPolicy.Blocked));
        }

        foreach (var app in _apps)
        {
            if (app.Type == AppType.Web
                && app.State is AppLifecycleState.Foreground or AppLifecycleState.Background)
            {
                commands.Add(new RenewSession(NextCmdId(), app.AppId));
            }
        }

        // The keyboard of a field closes with the wake (AD-27, step 6). The keyboard without a field over the home screen stays, as before.
        OskTrace? trace = null;
        if (_osk is { Text: not null })
        {
            var closed = CloseOsk(OskReasons.Exit, restoreRouting: true, withSnapshot: false);
            commands.AddRange(closed.Commands);
            trace = closed.Osk;
        }

        return new OrchestratorResult(commands, Snapshot()) { Osk = trace };
    }
}
