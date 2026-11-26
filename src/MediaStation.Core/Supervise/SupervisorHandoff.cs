using System;
using System.Collections.Generic;

namespace MediaStation.Core.Supervise;

/// <summary>The scheduled-task and process commands of a handoff (see <see cref="SupervisorHandoff.Plan"/>).</summary>
public sealed record HandoffPlan(string TaskName, string ExePath, string WorkingDirectory, string Arguments, string RollbackTo);

/// <summary>
/// The pure part of the handoff (AD-17, ticket 11.11): from the install context and the requested version name to the
/// commands the supervisor runs. The task name comes only from <c>install.json</c>; the new version is a folder directly in
/// the install root of the running exe; the task action takes no flag but <c>--supervise</c> (the new supervisor gets
/// <c>--rollback-to</c> from the process start, so a restart of the task never rolls back by itself).
/// </summary>
public static class SupervisorHandoff
{
    public const string TaskArguments = "--supervise";

    public const string NoTaskName = "noTaskName";
    public const string InvalidCurrentVersion = "invalidCurrentVersion";

    public static IReadOnlyList<string> NewSupervisorArguments(string rollbackTo) =>
        [TaskArguments, "--rollback-to", rollbackTo];

    /// <returns><see cref="HandoffPlan"/> or the reason it cannot be made (a <see cref="HandoffResult.Rejected"/>).</returns>
    public static HandoffResult Plan(InstallContext? install, string version, Func<string, bool> fileExists)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(fileExists);

        if (install is null)
        {
            return new HandoffResult.Rejected(ApplyVersionTarget.NotInstalled);
        }

        if (string.IsNullOrWhiteSpace(install.TaskName))
        {
            return new HandoffResult.Rejected(NoTaskName);
        }

        if (!VersionFolder.IsValidName(install.CurrentVersion))
        {
            return new HandoffResult.Rejected(InvalidCurrentVersion);
        }

        var root = install.InstallRoot.Replace('/', '\\').TrimEnd('\\');
        var target = ApplyVersionTarget.Resolve(root + "\\" + version, install, fileExists);
        return target switch
        {
            ApplyVersionTarget.Accepted accepted => new HandoffResult.Planned(new HandoffPlan(
                install.TaskName,
                accepted.ExePath,
                accepted.VersionDir,
                TaskArguments,
                install.CurrentVersion)),
            ApplyVersionTarget.Rejected rejected => new HandoffResult.Rejected(rejected.Reason),
            _ => throw new InvalidOperationException("Unknown target result."),
        };
    }
}

/// <summary>Result of <see cref="SupervisorHandoff.Plan"/>.</summary>
public abstract record HandoffResult
{
    private HandoffResult()
    {
    }

    public sealed record Planned(HandoffPlan Plan) : HandoffResult;

    public sealed record Rejected(string Reason) : HandoffResult;
}
