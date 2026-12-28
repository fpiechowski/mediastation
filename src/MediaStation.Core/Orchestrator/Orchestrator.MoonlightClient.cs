using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Orchestrator;

// One Moonlight client at a time (AD-30): which entry has a client, the close of every client before a new start, the start of a tile that waits for it
// and the second client that a restart of MediaStation can bring. Only the Orchestrator closes, each host its own session. No step here sends `quit`:
// every StopApp has `Disconnect`.
public sealed partial class Orchestrator
{
    // `moonlightExe` of settings.json: the program before the first search answers.
    private readonly string? _configuredExe;

    // The one start of a tile that waits for the end of the clients of before, or null.
    private ClientStart? _clientStart;

    // The full path of Moonlight that the hosts get (AD-30); null while no path is known.
    private string? MoonlightExe => _inUse ?? _preferences.MoonlightProgram ?? _configuredExe;

    // A `native` entry of the Moonlight program; arguments do not count, and another file or a file name alone is no match.
    private bool IsMoonlightEntry(AppState app) =>
        app.Type == AppType.Native
        && _entries.OfType<NativeApp>().FirstOrDefault(entry => entry.Id == app.AppId) is { } native
        && MoonlightProgramRules.SamePath(native.Exe, MoonlightExe);

    // A start of this entry makes a client.
    private bool StartsClient(AppState app) => app.Type == AppType.Moonlight || IsMoonlightEntry(app);

    // A client that can still run. A native entry keeps the answer of its start: a later change of the program does not change the running process.
    private static bool HasLiveClient(AppState app) =>
        (app.Type == AppType.Moonlight || app.RunsMoonlight)
        && (app.State is AppLifecycleState.Starting or AppLifecycleState.Foreground or AppLifecycleState.Background or AppLifecycleState.Stopping
            || (app.State == AppLifecycleState.Failed && (app.RootPid > 0 || app.StopFailed || app.LateWindowExpected)));

    // The start of an entry, the same for a launch, a restart and a start that waited.
    private IReadOnlyList<Command> StartEntry(AppState app, long transition)
    {
        var cmdId = NextCmdId();
        app.ForegroundTransition = transition;
        app.State = AppLifecycleState.Starting;
        app.RunsMoonlight = IsMoonlightEntry(app);
        StartElevatedRun(app);
        ForgetTextFocusOfSession(app.AppId);
        _pendingStarts.Add(cmdId, app.AppId);
        return [new StartApp(cmdId, app.AppId), ScheduleStartTimeout(app.AppId)];
    }

    // One step of the close before a start: each live client that does not stop yet gets StopApp. `tried` holds the clients that the start waited for,
    // so a stop that ran out of its deadline ends the start, and a late end of that process starts nothing.
    private Clearing CloseClients(SessionStep step, HashSet<string> tried, string nextHostId, int nextGameId)
    {
        if (_apps.Exists(app => tried.Contains(app.AppId) && app is { State: AppLifecycleState.Failed, StopFailed: true }))
        {
            return Clearing.Failed;
        }

        var waiting = false;
        foreach (var app in _apps.Where(HasLiveClient).ToArray())
        {
            waiting = true;
            tried.Add(app.AppId);
            if (app.State != AppLifecycleState.Stopping)
            {
                DisconnectClient(step, app, nextHostId, nextGameId);
            }
        }

        return waiting ? Clearing.Waiting : Clearing.Free;
    }

    // StopApp with `Disconnect` to the entry of a client, with the same correlation and deadline as a close of the user.
    private void DisconnectClient(SessionStep step, AppState app, string nextHostId, int nextGameId)
    {
        if (app.State == AppLifecycleState.Starting)
        {
            DropPendingStarts(app.AppId);
            if (CancelStartTimeout(app.AppId) is { } cancel)
            {
                step.Commands.Add(cancel);
            }
        }

        if (ReferenceEquals(app, _session))
        {
            // The user started another client: an end that waits for the computer gets no result.
            RememberOwnGame(nextHostId, nextGameId);
            _end = null;
            CloseSession(step, disconnect: true);
            return;
        }

        if (app.RootPid > 0)
        {
            step.Commands.Add(new UnmuteProcessTree(NextCmdId(), app.RootPid));
        }

        var stop = new StopApp(NextCmdId(), app.AppId, Disconnect: true);
        app.LateWindowExpected = false;
        app.State = AppLifecycleState.Stopping;
        _pendingStops.Add(stop.CmdId, new PendingStop(app.AppId, Restart: false, TransitionId: 0));
        step.Commands.Add(stop);
        step.Commands.Add(ScheduleTimeout(_stopTimers, app.AppId, _stoppingTimeout));
        step.Changed = true;
    }

    // An adoption that brings a second client after a restart of MediaStation: the second one ends. The same process is no second client.
    private OrchestratorResult CloseSecondClient(AppState app, OrchestratorResult adopted)
    {
        if (!HasLiveClient(app) || !_apps.Exists(other => !ReferenceEquals(other, app) && HasLiveClient(other) && other.RootPid != app.RootPid))
        {
            return adopted;
        }

        var step = new SessionStep();
        DisconnectClient(step, app, string.Empty, 0);
        return step.Merge(this, adopted);
    }

    // After each step: a newer decision, a hide or a removal cancels the start that waits; a stop that failed ends it; else it goes on when no client is left.
    private OrchestratorResult SettleClientStart(OrchestratorResult result)
    {
        if (_clientStart is not { } start)
        {
            return result;
        }

        var app = _appsById.GetValueOrDefault(start.AppId);
        if (app is null
            || start.Transition != _transitionId
            || IsRemoving(start.AppId)
            || (!start.Hidden && IsHiddenOrHiding(start.AppId)))
        {
            return Abandon(result, start, "the start was cancelled");
        }

        var step = new SessionStep();
        switch (CloseClients(step, start.Tried, string.Empty, 0))
        {
            case Clearing.Failed:
                // The window of "Open Moonlight" did not open (E03-REQ-09).
                if (app.MoonlightAppMode)
                {
                    _openFailure = new ShellOpenFailure((_openFailure?.Seq ?? 0) + 1, OpenFailureReason.Failed);
                }

                return Abandon(result, start, "the client of before did not end");

            case Clearing.Free when _ending is null:
                if (app.State != AppLifecycleState.NotRunning || AnotherAppIsActive(app))
                {
                    return Abandon(result, start, "the start was cancelled");
                }

                _clientStart = null;
                step.Commands.AddRange(StartEntry(app, start.Transition));
                step.Changed = true;
                break;

            // A client still ends, or `quit` still runs.
            default:
                break;
        }

        return step.IsEmpty ? result : step.Merge(this, result);
    }

    private OrchestratorResult Abandon(OrchestratorResult result, ClientStart start, string reason)
    {
        _clientStart = null;
        return result.IgnoredIntent is null ? result with { IgnoredIntent = new IgnoredIntent(start.Intent, start.AppId, reason) } : result;
    }

    private enum Clearing
    {
        /// <summary>No client is left.</summary>
        Free,

        /// <summary>A client still ends.</summary>
        Waiting,

        /// <summary>A client did not end within its deadline.</summary>
        Failed,
    }

    // Hidden: the tile was hidden already at the decision, as the one of "Open Moonlight" can be.
    private sealed class ClientStart(string appId, long transition, string intent, bool hidden)
    {
        public string AppId { get; } = appId;

        public long Transition { get; } = transition;

        public string Intent { get; } = intent;

        public bool Hidden { get; } = hidden;

        public HashSet<string> Tried { get; } = new(StringComparer.Ordinal);
    }
}
