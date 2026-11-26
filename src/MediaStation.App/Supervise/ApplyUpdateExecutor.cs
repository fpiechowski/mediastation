using System;
using System.Collections.Generic;
using System.IO;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Supervise;

/// <summary>
/// The executor of <see cref="ApplyUpdate"/> (AD-17, ticket 11.11) and the only place that ends the process with <see cref="ExitCode.ApplyVersion"/>.
/// It checks the target against the install root of the running exe, leaves the name of the version for the supervisor in
/// <c>staging\handoff-&lt;supervisorPid&gt;.json</c> (written whole, then renamed), answers <see cref="CommandCompleted"/> and asks for the exit.
/// A target it rejects, a process without a supervisor and a failed write answer <see cref="CommandFailed"/> and leave the process running. It never
/// writes into a version folder.
/// </summary>
public sealed class ApplyUpdateExecutor : IUpdatePort
{
    public const string Src = "update";

    private readonly InstallContext? _install;
    private readonly int? _supervisorPid;
    private readonly string _stagingDir;
    private readonly Func<string, bool> _fileExists;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly Action<int> _shutdown;
    private readonly ILog _log;

    /// <param name="shutdown">Ends the process with the code; in the app it is queued on the dispatcher, so the loop thread does not wait for the teardown.</param>
    public ApplyUpdateExecutor(
        InstallContext? install,
        int? supervisorPid,
        string stagingDir,
        Func<string, bool> fileExists,
        Action<IOrchestratorMessage> post,
        Action<int> shutdown,
        ILog log)
    {
        ArgumentException.ThrowIfNullOrEmpty(stagingDir);
        ArgumentNullException.ThrowIfNull(fileExists);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(shutdown);
        ArgumentNullException.ThrowIfNull(log);

        _install = install;
        _supervisorPid = supervisorPid;
        _stagingDir = stagingDir;
        _fileExists = fileExists;
        _post = post;
        _shutdown = shutdown;
        _log = log;
    }

    public void Apply(ApplyUpdate command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var target = ApplyVersionTarget.Resolve(command.Path, _install, _fileExists);
        if (target is not ApplyVersionTarget.Accepted accepted)
        {
            Reject(command, "applyUpdateRejected", ((ApplyVersionTarget.Rejected)target).Reason);
            return;
        }

        if (_supervisorPid is not { } supervisorPid)
        {
            Reject(command, "applyUpdateRejected", "notSupervised");
            return;
        }

        // The supervisor could not point any task at the new version without a name: end nothing instead of restarting the child for a handoff that will fail.
        if (string.IsNullOrWhiteSpace(_install?.TaskName))
        {
            Reject(command, "applyUpdateRejected", SupervisorHandoff.NoTaskName);
            return;
        }

        try
        {
            Directory.CreateDirectory(_stagingDir);
            var file = Path.Combine(_stagingDir, HandoffRequest.FileName(supervisorPid));
            var temp = file + ".tmp";
            File.WriteAllText(temp, HandoffRequest.Serialize(accepted.Version));
            File.Move(temp, file, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error(
                Src,
                "applyUpdateFailed",
                ex,
                new Dictionary<string, object?> { ["cmdId"] = command.CmdId, ["path"] = command.Path, ["reason"] = "writeFailed" });
            _post(new CommandFailed(command.CmdId, ErrorCode.UpdateApplyRejected));
            return;
        }

        _log.Info(Src, "applyUpdate", new Dictionary<string, object?> { ["cmdId"] = command.CmdId, ["version"] = accepted.Version });
        _post(new CommandCompleted(command.CmdId));
        _shutdown((int)MediaStation.Core.Cli.ExitCode.ApplyVersion);
    }

    private void Reject(ApplyUpdate command, string msg, string reason)
    {
        _log.Error(
            Src,
            msg,
            error: null,
            data: new Dictionary<string, object?> { ["cmdId"] = command.CmdId, ["path"] = command.Path, ["reason"] = reason });
        _post(new CommandFailed(command.CmdId, ErrorCode.UpdateApplyRejected));
    }
}
