using System;
using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Cli;

/// <summary>The result of <c>--check-config</c>: the exit code and the lines the mode writes on stdout (one per error or one confirmation, then one per warning).</summary>
public sealed record ConfigCheckReport(ExitCode Code, IReadOnlyList<string> Lines);

/// <summary>
/// The decision of <c>--check-config</c> (backlog-34, rule P7 of the release strategy): a pure function (AD-3, no I/O) from the state of the
/// config files to a report. It calls <see cref="ConfigValidation.Validate"/> as the start of the app does, so the lines are exactly its errors, in its
/// order (apps, input, settings), one line per error. <c>preferences.json</c> (AD-24) adds its parse error as one more line. The <c>warning:</c> lines come
/// after all other lines: first each missing technical file, then each ignored value of <c>preferences.json</c>.
/// </summary>
public static class ConfigCheck
{
    /// <summary>The name that <see cref="InstallInvalid"/> puts first in its line; it is the file the reason is about.</summary>
    public const string InstallFileName = "install.json";

    /// <summary>The reason of a <c>warning:</c> line of a missing technical file.</summary>
    public const string DefaultedReason = "brak pliku, obowiązuje wartość wbudowana";

    /// <summary>The reason of the line of a folder that the caller named and that does not exist.</summary>
    public const string FolderMissingReason = "brak folderu";

    /// <summary>The reason of a <c>warning:</c> line of <c>preferences.json</c>.</summary>
    public const string IgnoredReason = "zła wartość, obowiązuje domyślna";

    /// <param name="directory">The folder that was read, as a full path (App resolves it; Core handles no file system paths, AD-3); the confirmation line names it.</param>
    /// <param name="files">The state of each config file by name, as <c>ConfigFileReader.ReadAll</c> returns it.</param>
    public static ConfigCheckReport Evaluate(string directory, IReadOnlyDictionary<string, ConfigFileState> files)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(files);

        var result = ConfigValidation.Validate(files, builtInForMissing: true);
        var preferences = StartupPreferences.Resolve(
            files.TryGetValue(Preferences.FileName, out var state) ? state : new ConfigFileState.Missing(),
            StartupPreferences.HasTechnicalFile(files));
        IReadOnlyList<ConfigError> errors = preferences.Error is { } parse ? [.. result.Errors, parse] : result.Errors;

        var lines = new List<string>(errors.Count + result.Defaulted.Count + preferences.Ignored.Count);
        foreach (var error in errors)
        {
            lines.Add(error.Path is null
                ? $"{error.File}: {error.Reason}"
                : $"{error.File}: {error.Path}: {error.Reason}");
        }

        if (errors.Count == 0)
        {
            lines.Add($"config ok: {directory}");
        }

        // A missing technical file is no error (AD-24): the app starts with the built-in value.
        foreach (var file in result.Defaulted)
        {
            lines.Add($"warning: {file}: {DefaultedReason}");
        }

        // A bad value of a choice is no error (AD-24): the app starts with the default of the field.
        foreach (var path in preferences.Ignored)
        {
            lines.Add($"warning: {Preferences.FileName}: {path}: {IgnoredReason}");
        }

        return new ConfigCheckReport(errors.Count == 0 ? ExitCode.Ok : ExitCode.ConfigInvalid, lines);
    }

    /// <summary>
    /// The folder that the caller named does not exist. Without this line a wrong path would be a folder with no files, so <c>config ok</c>.
    /// </summary>
    public static ConfigCheckReport FolderMissing(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);

        return new ConfigCheckReport(ExitCode.ConfigInvalid, [$"{directory}: {FolderMissingReason}"]);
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
