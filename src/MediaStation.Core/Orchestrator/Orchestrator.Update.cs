using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

/// <summary>When the Updater checks for a release (AD-14, AD-17, ticket 11.13): at start and once a day, on a timer with an id of its own.</summary>
public static class UpdateCheckPolicy
{
    /// <summary>The time between two checks, counted from the previous timer.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    /// <summary>The fixed timer id, negative like <see cref="StaleMuteCleanupPolicy.TimerId"/>: the daily check does not shift the numbering of the other commands and timers.</summary>
    public const long TimerId = -2;

    /// <summary>The owner of the deadline in <see cref="Contracts.ScheduleTimer"/>.</summary>
    public const string TimerOwner = "updateCheck";
}

public sealed partial class Orchestrator
{
    /// <summary>
    /// A request to switch to another installed version (AD-17, ticket 11.11): one <see cref="ApplyUpdate"/> in every state, no state
    /// change and no snapshot. What may be applied is the executor's decision (it knows the install root); the Orchestrator only
    /// keeps every Command on its own path (AD-3). The arm of <see cref="UpdateStaged"/> (ticket 11.14) sends the same <see cref="ApplyUpdate"/>.
    /// </summary>
    private OrchestratorResult OnApplyVersionRequested(ApplyVersionRequested requested) =>
        new([new ApplyUpdate(NextCmdId(), requested.Path)], null);

    /// <summary>
    /// The start commands of the Updater (ticket 11.13): once per process, <see cref="CheckForUpdate"/> with <c>cmdId</c> 0 and the first daily timer. Nothing when the process does not check
    /// (<c>updateChecks</c> false), so the start of such a process is exactly what it was before the Updater.
    /// </summary>
    private void AddUpdateStart(List<Command> commands)
    {
        if (!_updateChecks || _updateCheckPlanned)
        {
            return;
        }

        _updateCheckPlanned = true;
        commands.Add(new CheckForUpdate(0));
        commands.Add(ScheduleUpdateCheck());
    }

    private ScheduleTimer ScheduleUpdateCheck() =>
        new(0, UpdateCheckPolicy.TimerId, UpdateCheckPolicy.TimerOwner, _time.GetUtcNow() + UpdateCheckPolicy.Interval);

    /// <summary>
    /// The daily timer: the next one is planned first, so a check that does not run (a download is going on) does not stop the series. A check goes only when no install is under way.
    /// </summary>
    private OrchestratorResult OnUpdateCheckTimer()
    {
        if (!_updateChecks)
        {
            return OrchestratorResult.None;
        }

        List<Command> commands = [ScheduleUpdateCheck()];
        if (_update.Phase is UpdatePhase.Idle or UpdatePhase.Failed)
        {
            commands.Add(new CheckForUpdate(0));
        }

        return new OrchestratorResult(commands, null);
    }

    /// <summary>
    /// The Updater found a newer release. In <c>idle</c> and <c>failed</c> a new version becomes the offer in <c>idle</c> (a failed attempt at an older offer is forgotten); the same version changes
    /// nothing. While a download or a switch is going on the offer does not change.
    /// </summary>
    private OrchestratorResult OnUpdateAvailable(UpdateAvailable available)
    {
        if (_update.Phase is UpdatePhase.Downloading or UpdatePhase.Applying
            || (_update.Available && string.Equals(_update.Version, available.Version, StringComparison.Ordinal)))
        {
            return OrchestratorResult.None;
        }

        return ChangeUpdate(new UpdateSnapshot(true, available.Version, UpdatePhase.Idle), [], nameof(UpdateAvailable), available.Version);
    }

    /// <summary>
    /// The user asked to install the offer. It starts a download in <c>idle</c> and <c>failed</c> (a retry) when an offer exists; the phase goes to <c>downloading</c> and the version of the
    /// offer is the one the Updater gets. In any other state the Intent leaves a trace in the log and nothing else.
    /// </summary>
    private OrchestratorResult OnInstallUpdate()
    {
        if (!_update.Available || _update.Version is not { } version || _update.Phase is not (UpdatePhase.Idle or UpdatePhase.Failed))
        {
            return OrchestratorResult.None with
            {
                Update = new UpdateTrace("installUpdateIgnored", _update.Phase, _update, nameof(InstallUpdate), null),
            };
        }

        _applyCmdId = 0;
        _downloadCmdId = NextCmdId();
        return ChangeUpdate(_update with { Phase = UpdatePhase.Downloading }, [new DownloadUpdate(_downloadCmdId, version)], nameof(InstallUpdate), version);
    }

    /// <summary>
    /// The package is unpacked: <c>applying</c> means "the new version is on disk and the switch is going on" (ticket 11.14). Only the version of the running download counts.
    /// The one <see cref="ApplyUpdate"/> goes out from here; its command id is kept so a rejection of exactly this command is the failure of the switch. A successful switch ends the process
    /// (exit code 15), so no completion is awaited.
    /// </summary>
    private OrchestratorResult OnUpdateStaged(UpdateStaged staged)
    {
        if (_update.Phase != UpdatePhase.Downloading || !string.Equals(_update.Version, staged.Version, StringComparison.Ordinal))
        {
            return OrchestratorResult.None;
        }

        _downloadCmdId = 0;
        _applyCmdId = NextCmdId();
        return ChangeUpdate(_update with { Phase = UpdatePhase.Applying }, [new ApplyUpdate(_applyCmdId, staged.Path)], nameof(UpdateStaged), staged.Version);
    }

    /// <summary>
    /// The running download failed (<c>downloading</c>), or the switch was rejected (<c>applying</c>): <c>failed</c>, the offer stays so the user can try again, and no command follows.
    /// A failure of any other command, or an old one, is not this.
    /// </summary>
    private OrchestratorResult? OnUpdateCommandFailed(CommandFailed failed)
    {
        var running = _update.Phase switch
        {
            UpdatePhase.Downloading => _downloadCmdId,
            UpdatePhase.Applying => _applyCmdId,
            _ => 0,
        };
        if (running == 0 || failed.CmdId != running)
        {
            return null;
        }

        _downloadCmdId = 0;
        _applyCmdId = 0;
        return ChangeUpdate(_update with { Phase = UpdatePhase.Failed }, [], nameof(CommandFailed), System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(failed.ErrorCode.ToString()));
    }

    private OrchestratorResult ChangeUpdate(UpdateSnapshot to, IReadOnlyList<Command> commands, string cause, string? detail)
    {
        var from = _update.Phase;
        _update = to;
        return new OrchestratorResult(commands, Snapshot())
        {
            Update = new UpdateTrace("updateState", from, to, cause, detail),
        };
    }
}
