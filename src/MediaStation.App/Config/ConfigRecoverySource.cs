using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Config;

/// <summary>
/// What a start with config errors needs for the config error screen (AD-24): <see cref="Context"/> for the screen, the plan of the repair and the
/// checked bytes of the good copies of the broken files.
/// </summary>
internal sealed record ConfigRecoveryStart(ConfigRecoveryContext Context, ConfigRecoveryPlan Plan, IReadOnlyDictionary<string, byte[]> Copies);

/// <summary>
/// Reads <see cref="ConfigRecoveryStart"/> once, only at a start with config errors. This is the only place that reads <c>config\last-good\</c>. A copy
/// that cannot be read or that the start would not accept counts as no copy (E04-REQ-13). Nothing here writes a file.
/// </summary>
internal static class ConfigRecoverySource
{
    /// <param name="load">The load with the errors.</param>
    /// <param name="installedVersion">The version folder of an installed exe; <c>null</c> without <c>install.json</c>, and then nobody reads the probation file.</param>
    /// <param name="readProbation">The text of the probation file, <c>null</c> without a file.</param>
    /// <param name="windowsLanguage">The culture name of the Windows user interface.</param>
    public static ConfigRecoveryStart Read(string configDir, ConfigLoad load, string? installedVersion, Func<string?> readProbation, string? windowsLanguage)
    {
        ArgumentException.ThrowIfNullOrEmpty(configDir);
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(readProbation);

        var broken = load.Result.Errors.Select(static error => error.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var files = new Dictionary<string, ConfigFileCheck>(StringComparer.OrdinalIgnoreCase);
        var copies = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in ConfigRecoveryPlan.Files)
        {
            if (!broken.Contains(name))
            {
                files[name] = new ConfigFileCheck(File.Exists(Path.Combine(configDir, name)) ? ConfigFileCondition.Good : ConfigFileCondition.Missing);
                continue;
            }

            var copy = GoodCopy(configDir, name, load.HasTechnicalFile);
            if (copy is not null)
            {
                copies[name] = copy;
            }

            files[name] = new ConfigFileCheck(ConfigFileCondition.Broken, copy is not null);
        }

        var plan = ConfigRecoveryPlan.For(files);
        var probation = installedVersion is null ? new ProbationRead.None() : ProbationReader.Read(readProbation);
        var context = new ConfigRecoveryContext(
            LanguageRule.Resolve(load.FileLanguage, windowsLanguage),
            configDir,
            plan.FirstAction,
            // E04-REQ-21: the same rule as the writes of preferences.json after a failed signal (AD-24).
            ReadinessDecision.Resolve(signalled: false, installedVersion, probation).HeldReason);
        return new ConfigRecoveryStart(context, plan, copies);
    }

    // AD-24, "Dobra kopia": a file in last-good\ that can be read and passes the same check as the file at the start.
    private static byte[]? GoodCopy(string configDir, string name, bool hasTechnicalFile)
    {
        try
        {
            var state = ConfigFileReader.Read(Path.Combine(configDir, LastGoodCopy.FolderName, name), out var bytes);
            if (state is not ConfigFileState.Present present)
            {
                return null;
            }

            var good = name == Preferences.FileName
                ? PreferencesReader.Read(present.Text, hasTechnicalFile).Error is null
                : ConfigValidation.Validate(new Dictionary<string, ConfigFileState> { [name] = present }, builtInForMissing: true).Errors.Count == 0;
            return good ? bytes : null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A copy that breaks the check does not stop the start: the screen offers what works without it.
            return null;
        }
    }
}
