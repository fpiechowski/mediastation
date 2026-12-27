using System;
using System.Collections.Generic;
using System.Linq;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Config;

/// <summary>The state of one file of <c>config\</c> at a start with config errors.</summary>
public enum ConfigFileCondition
{
    /// <summary>The file is there, and the start accepts it.</summary>
    Good,

    /// <summary>The start reports an error for the file.</summary>
    Broken,

    /// <summary>There is no file.</summary>
    Missing,
}

/// <summary>One file of <c>config\</c> and whether <c>last-good\</c> holds a copy of it that the start accepts (AD-24).</summary>
public sealed record ConfigFileCheck(ConfigFileCondition Condition, bool HasGoodCopy = false);

/// <summary>What a repair step does with its file.</summary>
public enum ConfigRepairKind
{
    /// <summary>The file gets the name <c>&lt;name&gt;.broken-&lt;yyyyMMdd-HHmmss&gt;</c>; a missing file is skipped.</summary>
    SetAside,

    /// <summary>The content of the file goes to <c>&lt;name&gt;.broken-…</c>, when there is a file, and the good copy takes the name.</summary>
    Restore,
}

/// <summary>One step of a repair: the file and what happens to it.</summary>
public sealed record ConfigRepairStep(string File, ConfigRepairKind Kind);

/// <summary>
/// The plan of the repair on the config error screen (AD-24, "Kiedy jest <c>restore</c>"): the first button and the ordered file steps of
/// <c>restore</c> and <c>startOver</c>. <c>retry</c> has no step. The button and the file operation take the same plan. Pure: App reads the files.
/// </summary>
public sealed record ConfigRecoveryPlan(
    ConfigRecoveryAction FirstAction,
    IReadOnlyList<ConfigRepairStep> Restore,
    IReadOnlyList<ConfigRepairStep> StartOver)
{
    /// <summary>The four files a repair can touch: the technical files, then <c>preferences.json</c>.</summary>
    public static IReadOnlyList<string> Files { get; } = [.. ConfigPreflight.RequiredFiles, Preferences.FileName];

    /// <summary>The ordered steps of <paramref name="action"/>.</summary>
    public IReadOnlyList<ConfigRepairStep> Steps(ConfigRecoveryAction action) => action switch
    {
        ConfigRecoveryAction.Restore => Restore,
        ConfigRecoveryAction.StartOver => StartOver,
        _ => [],
    };

    /// <param name="files">The check of each file by its name; a file without a key is missing.</param>
    public static ConfigRecoveryPlan For(IReadOnlyDictionary<string, ConfigFileCheck> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        ConfigFileCheck Check(string name) => files.TryGetValue(name, out var check) ? check : new ConfigFileCheck(ConfigFileCondition.Missing);
        bool IsBroken(string name) => Check(name).Condition == ConfigFileCondition.Broken;

        var preferences = Check(Preferences.FileName);
        var startOverFirst = preferences.Condition switch
        {
            ConfigFileCondition.Broken => !preferences.HasGoodCopy,
            // Without preferences.json there is no trace of a good start, so a broken technical file without a copy has nothing to go back to.
            ConfigFileCondition.Missing => ConfigPreflight.RequiredFiles.Any(name => IsBroken(name) && !Check(name).HasGoodCopy),
            _ => false,
        };

        ConfigRepairStep[] restore =
        [
            .. Files.Where(IsBroken).Select(name => new ConfigRepairStep(name, Check(name).HasGoodCopy ? ConfigRepairKind.Restore : ConfigRepairKind.SetAside)),
        ];

        // E04-REQ-18: the files that are not broken go first and preferences.json goes last, so a stop before the end leaves a broken file or
        // preferences.json, and never only good technical files, which the startup table takes for a home from before preferences.json. A broken file
        // without a good copy goes last of the technical files: without preferences.json it is what makes the next start offer startOver again.
        ConfigRepairStep[] startOver =
        [
            .. ConfigPreflight.RequiredFiles.Where(name => !IsBroken(name))
                .Concat(ConfigPreflight.RequiredFiles.Where(IsBroken).OrderByDescending(name => Check(name).HasGoodCopy))
                .Append(Preferences.FileName)
                .Select(name => new ConfigRepairStep(name, ConfigRepairKind.SetAside)),
        ];

        return new ConfigRecoveryPlan(startOverFirst ? ConfigRecoveryAction.StartOver : ConfigRecoveryAction.Restore, restore, startOver);
    }
}
