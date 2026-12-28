using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

/// <summary>
/// When the Orchestrator asks for the availability of the programs and of Edge again (AD-31, E02-REQ-19): every 30 seconds while the home screen shows, on a
/// timer with an id of its own.
/// </summary>
public static class AvailabilityPolicy
{
    /// <summary>The time between two checks on the home screen.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    /// <summary>The fixed timer id, negative like <see cref="StaleMuteCleanupPolicy.TimerId"/>: the check does not shift the numbering of the other timers.</summary>
    public const long TimerId = -3;

    /// <summary>The owner of the deadline in <see cref="ScheduleTimer"/>.</summary>
    public const string TimerOwner = "availability";
}

// A tile whose program or browser is missing shows Unavailable with a reason before the user presses OK (AD-31). The checks run off the loop in App, and
// this file only decides when to ask and what the answer changes.
public sealed partial class Orchestrator
{
    private readonly bool _availabilityChecks;

    // Whether the home screen showed after the last step: a change from false to true asks again, and a change to false stops the timer.
    private bool _homeShown;

    /// <summary>The home screen shows: the input belongs to the Shell, or the keyboard stands over the Shell.</summary>
    private bool HomeScreenShows => _mode == InputMode.Shell || _osk is { AppId: null };

    /// <summary>The apps with a start that runs now; a start that fails or finds no program asks again.</summary>
    private HashSet<string> StartingApps() =>
        _availabilityChecks
            ? _apps.Where(app => app.State == AppLifecycleState.Starting && IsChecked(app)).Select(app => app.AppId).ToHashSet(StringComparer.Ordinal)
            : [];

    // Moonlight has its own host states (epic-hosty-moonlight), and a type without a host is Unavailable without a reason (AD-10).
    private bool IsChecked(AppState app) => app.Type is AppType.Native or AppType.Web or AppType.Website && HasHost(app);

    /// <summary>
    /// The last part of every step (with the flag and without config errors): one <see cref="CheckAvailability"/> when the step set the registry, showed
    /// the home screen, woke the computer, ended a start in <c>Failed</c> or <c>Unavailable</c>, or ran out the timer. While the home screen shows, the
    /// timer is set again, and it is cancelled when the home screen goes away. The commands go to the end of the step.
    /// </summary>
    private OrchestratorResult PlanAvailabilityCheck(OrchestratorResult result, IOrchestratorMessage message, HashSet<string> startingBefore)
    {
        if (!_availabilityChecks || _configErrors.Count > 0)
        {
            return result;
        }

        var wasShown = _homeShown;
        _homeShown = HomeScreenShows;
        var failedStart = startingBefore.Any(appId => _appsById.TryGetValue(appId, out var app)
            && app.State is AppLifecycleState.Failed or AppLifecycleState.Unavailable);
        var check = result.Commands.Any(command => command is SetAppRegistry)
            || (_homeShown && !wasShown)
            || message is SystemResumed
            || failedStart
            || (_homeShown && message is TimerElapsed { TimerId: AvailabilityPolicy.TimerId });

        var commands = new List<Command>(result.Commands);
        if (check)
        {
            commands.Add(new CheckAvailability(0));
            if (_homeShown)
            {
                // The same id replaces the deadline of the check before.
                commands.Add(new ScheduleTimer(0, AvailabilityPolicy.TimerId, AvailabilityPolicy.TimerOwner, _time.GetUtcNow() + AvailabilityPolicy.Interval));
            }
        }

        if (wasShown && !_homeShown)
        {
            commands.Add(new CancelTimer(0, AvailabilityPolicy.TimerId));
        }

        return commands.Count == result.Commands.Count ? result : result with { Commands = commands };
    }

    /// <summary>
    /// The answer of the port. A tile with no process (<c>NotRunning</c>, or <c>Failed</c> with no known process, no late window and no failed stop) goes to
    /// <c>Unavailable</c> with the reason, and it goes back to <c>NotRunning</c> when the reason is gone. A tile with a process stays as it is. The same
    /// answer a second time changes nothing and gives no snapshot.
    /// </summary>
    private OrchestratorResult OnAvailabilityRead(AvailabilityRead read)
    {
        var missing = read.MissingPrograms.ToHashSet(StringComparer.Ordinal);
        var changed = false;
        foreach (var app in _apps.Where(IsChecked))
        {
            UnavailableReason? reason = app.Type == AppType.Native
                ? missing.Contains(app.AppId) ? UnavailableReason.ProgramMissing : null
                : read.EdgeMissing ? UnavailableReason.EdgeMissing : null;

            if (reason is null)
            {
                if (app.State == AppLifecycleState.Unavailable && app.UnavailableReason is not null)
                {
                    app.State = AppLifecycleState.NotRunning;
                    changed = true;
                }
            }
            else if (app.State == AppLifecycleState.NotRunning
                || (app.State == AppLifecycleState.Failed && app.RootPid <= 0 && !app.LateWindowExpected && !app.StopFailed))
            {
                app.State = AppLifecycleState.Unavailable;
                app.UnavailableReason = reason;
                changed = true;
            }
        }

        return changed ? new OrchestratorResult([], Snapshot()) : OrchestratorResult.None;
    }
}
