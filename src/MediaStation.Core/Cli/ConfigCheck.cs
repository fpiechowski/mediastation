using System;
using System.Collections.Generic;
using MediaStation.Core.Config;

namespace MediaStation.Core.Cli;

/// <summary>The result of <c>--check-config</c>: the exit code and the lines the mode writes on stdout (one per error, or one confirmation).</summary>
public sealed record ConfigCheckReport(ExitCode Code, IReadOnlyList<string> Lines);

/// <summary>
/// The decision of <c>--check-config</c> (backlog-34, rule P7 of the release strategy): a pure function (AD-3, no I/O) from the state of the
/// config files to a report. It calls <see cref="ConfigValidation.Validate"/> unchanged, so the lines are exactly its errors, in its order
/// (apps, input, settings), one line per error.
/// </summary>
public static class ConfigCheck
{
    /// <summary>The name that <see cref="InstallInvalid"/> puts first in its line; it is the file the reason is about.</summary>
    public const string InstallFileName = "install.json";

    /// <param name="directory">The folder that was read, as a full path (App resolves it; Core handles no file system paths, AD-3); the confirmation line names it.</param>
    /// <param name="files">The state of each config file by name, as <c>ConfigFileReader.ReadAll</c> returns it.</param>
    public static ConfigCheckReport Evaluate(string directory, IReadOnlyDictionary<string, ConfigFileState> files)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(files);

        var result = ConfigValidation.Validate(files);
        if (result.Errors.Count == 0)
        {
            return new ConfigCheckReport(ExitCode.Ok, [$"config ok: {directory}"]);
        }

        var lines = new List<string>(result.Errors.Count);
        foreach (var error in result.Errors)
        {
            lines.Add(error.Path is null
                ? $"{error.File}: {error.Reason}"
                : $"{error.File}: {error.Path}: {error.Reason}");
        }

        return new ConfigCheckReport(ExitCode.ConfigInvalid, lines);
    }

    /// <summary>
    /// <c>install.json</c> cannot be trusted, so the folder the normal start would read is not known and no config file is read (D3 of the plan).
    /// The code is the existing <see cref="ExitCode.InstallInvalid"/>: the repair is <c>install.ps1</c>, not the config.
    /// </summary>
    public static ConfigCheckReport InstallInvalid(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);

        return new ConfigCheckReport(ExitCode.InstallInvalid, [$"{InstallFileName}: {reason}"]);
    }
}
