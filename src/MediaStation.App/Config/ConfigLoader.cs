using System.IO;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Config;

/// <summary>
/// The result of <see cref="ConfigLoader.Load"/>. <see cref="Loaded"/> holds the bytes of the files that the start read (for the last good copy), and it is
/// empty when the config has errors.
/// </summary>
internal sealed record ConfigLoad(ConfigResult Result, bool HasTechnicalFile, IReadOnlyList<(string File, byte[] Bytes)> Loaded);

/// <summary>
/// The read and the validation of <c>config\</c> (AD-11, AD-24), the same for the normal start and <c>--smoke</c>: App reads the files, Core validates,
/// and each error goes to the log as <c>configError</c>. Calibration does not read <c>preferences.json</c>.
/// </summary>
internal static class ConfigLoader
{
    public const string Src = "config";

    /// <param name="iconsDir">The folder of the tile icons, or <c>null</c> to not check them.</param>
    public static ConfigLoad Load(string configDir, ILog log, string? iconsDir = null, bool readPreferences = true)
    {
        ArgumentNullException.ThrowIfNull(configDir);
        ArgumentNullException.ThrowIfNull(log);

        var bytes = new List<(string File, byte[] Bytes)>();
        var files = new Dictionary<string, ConfigFileState>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in ConfigPreflight.RequiredFiles)
        {
            files[name] = Read(configDir, name, bytes);
        }

        var hasTechnicalFile = StartupPreferences.HasTechnicalFile(files);
        var result = ConfigValidation.Validate(files);

        if (readPreferences)
        {
            result = WithPreferences(result, StartupPreferences.Resolve(Read(configDir, Preferences.FileName, bytes), hasTechnicalFile), log);
        }

        foreach (var error in result.Errors)
        {
            log.Error(Src, "configError", data: new Dictionary<string, object?>
            {
                ["file"] = error.File,
                ["path"] = error.Path,
                ["reason"] = error.Reason,
            });
        }

        if (iconsDir is not null && result.Config is { } loaded)
        {
            // Brak pliku ikony to ostrzeżenie, nie błąd: kafelek pokaże sam tytuł (snapshot niesie `icon: null`).
            var missing = AppIcons.FindMissing(loaded.Apps.Apps, iconsDir, File.Exists);
            foreach (var app in missing)
            {
                log.Warn(Src, "appIconMissing", data: new Dictionary<string, object?>
                {
                    ["appId"] = app.Id,
                    ["icon"] = app.Icon,
                });
            }

            var withIcons = loaded with { MissingIcons = new HashSet<string>(missing.Select(static a => a.Id), StringComparer.Ordinal) };
            result = new ConfigResult(withIcons, result.Errors);
        }

        return new ConfigLoad(result, hasTechnicalFile, result.Config is null ? [] : bytes);
    }

    private static ConfigResult WithPreferences(ConfigResult result, StartupResult startup, ILog log)
    {
        foreach (var path in startup.Ignored)
        {
            log.Warn(Src, "preferenceIgnored", new Dictionary<string, object?> { ["file"] = Preferences.FileName, ["path"] = path });
        }

        if (startup.Error is { } error)
        {
            return new ConfigResult(null, [.. result.Errors, error]);
        }

        return result.Config is { } config
            ? new ConfigResult(config with { Preferences = startup.Preferences!, InitialPreferences = startup.Initial }, result.Errors)
            : result;
    }

    private static ConfigFileState Read(string configDir, string name, List<(string File, byte[] Bytes)> bytes)
    {
        var state = ConfigFileReader.Read(Path.Combine(configDir, name), out var content);
        if (content is not null)
        {
            bytes.Add((name, content));
        }

        return state;
    }
}
