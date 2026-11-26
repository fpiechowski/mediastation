using System;
using System.Collections.Generic;

namespace MediaStation.Core.Supervise;

/// <summary>
/// The scheduled-task and process commands of a handoff (see <see cref="SupervisorHandoff.Plan"/>) or of a rollback (see
/// <see cref="SupervisorHandoff.PlanRollback"/>). <paramref name="RollbackTo"/> is the version the new supervisor returns to when its child does not become
/// ready; it is <c>null</c> for a rollback, whose new supervisor starts without it, so the good version never returns to the bad one (ticket 11.12).
/// </summary>
public sealed record HandoffPlan(string TaskName, string ExePath, string WorkingDirectory, string Arguments, string? RollbackTo)
{
    /// <summary>The arguments of the new supervisor process.</summary>
    public IReadOnlyList<string> SupervisorArguments =>
        RollbackTo is null ? [SupervisorHandoff.TaskArguments] : SupervisorHandoff.NewSupervisorArguments(RollbackTo);
}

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
    public static HandoffResult Plan(InstallContext? install, string version, Func<string, bool> fileExists) =>
        Build(install, version, fileExists, rollback: false);

    /// <summary>
    /// The plan of a rollback (AD-17, ticket 11.12): the same commands as <see cref="Plan"/> for the version the supervisor was told to return to
    /// (<c>--rollback-to</c>), but the new supervisor starts with <c>--supervise</c> only. The current version is refused as <c>sameVersion</c>.
    /// </summary>
    public static HandoffResult PlanRollback(InstallContext? install, string rollbackTo, Func<string, bool> fileExists) =>
        Build(install, rollbackTo, fileExists, rollback: true);

    private static HandoffResult Build(InstallContext? install, string version, Func<string, bool> fileExists, bool rollback)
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
                rollback ? null : install.CurrentVersion)),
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
