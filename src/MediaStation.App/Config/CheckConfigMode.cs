using System.IO;
using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Install;

namespace MediaStation.App.Config;

/// <summary>
/// <c>--check-config [&lt;folder&gt;]</c> (backlog-34, rule P7 of the release strategy): the I/O of the mode. It reads the three config files and <c>preferences.json</c>
/// with <see cref="ConfigFileReader"/>, lets <see cref="ConfigCheck"/> decide, and writes the lines to <paramref name="output"/>. It only reads:
/// it holds no instance mutex, writes no log entry, writes nothing in the folder and opens no window, so it also runs while MediaStation runs.
/// </summary>
internal static class CheckConfigMode
{
    /// <param name="directory">
    /// The folder to read, which must exist; null reads the <c>config\</c> of the data root of the installed app, where a missing folder is a new
    /// installation.
    /// </param>
    /// <param name="resolveDataRoot">
    /// Resolves the data root the regular start would use (<c>install.json</c>, AD-17). It is called only when <paramref name="directory"/> is null:
    /// a folder that the caller named is read as it is, with no <c>install.json</c>.
    /// </param>
    /// <param name="output">Where the lines go: stdout, because the exe is a <c>WinExe</c> and the caller redirects it.</param>
    internal static ExitCode Run(string? directory, Func<DataRootResolution> resolveDataRoot, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(resolveDataRoot);
        ArgumentNullException.ThrowIfNull(output);

        ConfigCheckReport report;
        if (directory is not null)
        {
            report = Check(directory, named: true);
        }
        else
        {
            report = resolveDataRoot() switch
            {
                DataRootResolution.Resolved resolved => Check(new DataPaths(resolved.DataRoot).Config, named: false),
                DataRootResolution.Invalid invalid => ConfigCheck.InstallInvalid(invalid.Reason),
                var other => throw new InvalidOperationException($"Unknown data root resolution: {other.GetType().Name}"),
            };
        }

        foreach (var line in report.Lines)
        {
            output.WriteLine(line);
        }

        output.Flush();
        return report.Code;
    }

    private static readonly string[] FileNames = [.. ConfigPreflight.RequiredFiles, Preferences.FileName];

    private static ConfigCheckReport Check(string directory, bool named)
    {
        string full;
        IReadOnlyDictionary<string, ConfigFileState> files;
        try
        {
            // A relative folder is read from the current folder of the process; the confirmation line names the full path.
            full = Path.GetFullPath(directory);
            if (named && !Directory.Exists(full))
            {
                return ConfigCheck.FolderMissing(full);
            }

            files = ConfigFileReader.ReadAll(full, FileNames);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // A folder name that Windows cannot use (for example a null character): every file is unreadable, so the exit code is 6, not a crash.
            // The try covers only the path and the read, so a fault inside the validation is not hidden as an unreadable file.
            var unreadable = ConfigPreflight.RequiredFiles.ToDictionary(
                name => name,
                name => (ConfigFileState)new ConfigFileState.Unreadable(ex.Message));
            return ConfigCheck.Evaluate(directory, unreadable);
        }

        return ConfigCheck.Evaluate(full, files);
    }
}
