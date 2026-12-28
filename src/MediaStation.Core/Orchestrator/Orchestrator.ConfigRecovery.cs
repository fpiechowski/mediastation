using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Orchestrator;

/// <summary>The time of the restart after a choice on the config error screen (AD-24, UX-20).</summary>
public static class ConfigRecoveryPolicy
{
    public const long TimerId = -5;

    public const string TimerOwner = "configRecovery";

    /// <summary>How long the sentence about the restart stays before the process ends.</summary>
    public static readonly TimeSpan RestartDelay = TimeSpan.FromSeconds(3);
}

/// <summary>
/// What the Orchestrator knows about the config error screen (AD-24): the language and the folder of its texts, the first button from the
/// <see cref="Config.ConfigRecoveryPlan"/> and why an action is closed. <see cref="BlockedReason"/> is <c>probation</c> or
/// <c>probationUnreadable</c> (E04-REQ-21), or <c>null</c>.
/// </summary>
public sealed record ConfigRecoveryContext(SettingsLanguage Language, string Folder, ConfigRecoveryAction FirstAction, string? BlockedReason = null)
{
    /// <summary>The part of the snapshot of the error screen.</summary>
    public ConfigRecoverySnapshot Snapshot(bool restarting) => new(Language, Folder, FirstAction, restarting);

    // The folder has the name of the Windows account, so it is in no ToString().
    public override string ToString() => $"ConfigRecoveryContext {{ Language = {Language}, FirstAction = {FirstAction}, BlockedReason = {BlockedReason} }}";
}

public sealed partial class Orchestrator
{
    private const string ConfigRecoveryAppId = "-";

    private readonly ConfigRecoveryContext? _recovery;

    // Set by the first accepted action: from then on the screen shows the sentence and nothing the user does is read.
    private bool _restarting;

    // The cmdId of the running RepairConfig, or 0 when none runs.
    private long _repairCmdId;
    private bool _restartDelayOver;
    private bool _restartRequested;

    /// <summary>E04-REQ-17: the answer to an Action or an Intent while the restart waits, or <c>null</c> for every other message.</summary>
    private OrchestratorResult? IgnoredWhileRestarting(IOrchestratorMessage message) => (_restarting, message) switch
    {
        (true, ActionMessage) => OrchestratorResult.None,
        (true, Intent intent) => Ignored(intent.GetType().Name, ConfigRecoveryAppId, "restarting"),
        _ => null,
    };

    /// <summary>
    /// The choice on the config error screen: the keyboard goes, <see cref="RepairConfig"/> goes out (not for <c>retry</c>), the timer of
    /// <see cref="ConfigRecoveryPolicy.RestartDelay"/> starts and the snapshot says <c>restarting</c>.
    /// </summary>
    private OrchestratorResult OnConfigRecovery(ConfigRecovery intent)
    {
        if (_recovery is not { } recovery || _configErrors.Count == 0)
        {
            return Ignored(nameof(ConfigRecovery), ConfigRecoveryAppId, "noConfigError");
        }

        if (intent.Action != recovery.FirstAction && intent.Action != ConfigRecoveryAction.Retry)
        {
            return Ignored(nameof(ConfigRecovery), ConfigRecoveryAppId, "notOffered");
        }

        if (recovery.BlockedReason is { } reason)
        {
            return Ignored(nameof(ConfigRecovery), ConfigRecoveryAppId, reason);
        }

        _restarting = true;
        var commands = new List<Command>();
        OskTrace? trace = null;
        if (_osk is not null)
        {
            var closed = CloseOsk(OskReasons.Exit, restoreRouting: true, withSnapshot: false);
            commands.AddRange(closed.Commands);
            trace = closed.Osk;
        }

        if (intent.Action != ConfigRecoveryAction.Retry)
        {
            _repairCmdId = NextCmdId();
            commands.Add(new RepairConfig(_repairCmdId, intent.Action));
        }

        commands.Add(new ScheduleTimer(NextCmdId(), ConfigRecoveryPolicy.TimerId, ConfigRecoveryPolicy.TimerOwner, _time.GetUtcNow() + ConfigRecoveryPolicy.RestartDelay));
        return new OrchestratorResult(commands, Snapshot()) { Osk = trace };
    }

    private OrchestratorResult OnRestartDelayOver()
    {
        _restartDelayOver = _restarting;
        return RequestRestartWhenDue();
    }

    /// <summary>The answer to <see cref="RepairConfig"/>, done or failed: a failed repair restarts too, and the next start shows the screen again.</summary>
    private OrchestratorResult OnRepairEnded()
    {
        _repairCmdId = 0;
        return RequestRestartWhenDue();
    }

    private OrchestratorResult RequestRestartWhenDue()
    {
        if (!_restartDelayOver || _repairCmdId != 0 || _restartRequested)
        {
            return OrchestratorResult.None;
        }

        _restartRequested = true;
        return new OrchestratorResult([new RequestRestart(NextCmdId())], null);
    }
}
