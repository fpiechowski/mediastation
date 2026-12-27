using System;
using System.Collections.Generic;
using System.Threading;
using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Config;

/// <summary>
/// The executor of the config error screen (AD-24): <see cref="Repair"/> runs the steps of the plan on a thread of its own and answers once,
/// <see cref="Restart"/> ends the process with <see cref="ExitCode.RestartRequested"/>. The log has the file name, the step and the type of the
/// exception, never a path.
/// </summary>
/// <param name="shutdown">Ends the process with the code; in the app it is queued on the dispatcher.</param>
internal sealed class ConfigRecoveryExecutor(
    ConfigRepair repair,
    ConfigRecoveryPlan plan,
    IReadOnlyDictionary<string, byte[]> copies,
    Action<IOrchestratorMessage> post,
    Action<int> shutdown,
    ILog log) : IConfigRecoveryPort
{
    public const string Src = "config";

    public void Repair(RepairConfig command)
    {
        ArgumentNullException.ThrowIfNull(command);

        new Thread(() => Run(command)) { IsBackground = true, Name = "config-repair" }.Start();
    }

    public void Restart(RequestRestart command)
    {
        ArgumentNullException.ThrowIfNull(command);

        log.Info(Src, "configRestartRequested", new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        shutdown((int)ExitCode.RestartRequested);
    }

    // Nothing may leave this method: the thread is the port, and a port does not throw (AD-4).
    private void Run(RepairConfig command)
    {
        try
        {
            repair.Run(plan.Steps(command.Action), copies);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            var failed = ex as ConfigRepairException;
            log.Error(Src, "configRepairFailed", error: null, data: new Dictionary<string, object?>
            {
                ["cmdId"] = command.CmdId,
                ["action"] = command.Action,
                ["file"] = failed?.File,
                ["step"] = failed?.Step,
                ["reason"] = (failed?.InnerException ?? ex).GetType().Name,
            });
            post(new CommandFailed(command.CmdId, ErrorCode.ConfigRepairFailed));
            return;
        }

        log.Info(Src, "configRepaired", new Dictionary<string, object?> { ["cmdId"] = command.CmdId, ["action"] = command.Action });
        post(new CommandCompleted(command.CmdId));
    }
}
