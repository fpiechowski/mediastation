using System.IO;
using System.Text.Json;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;

namespace MediaStation.App.Config;

/// <summary>
/// The result of <see cref="ConfigLoader.Load"/>. <see cref="Loaded"/> holds the bytes of the files that the start read (for the last good copy), and it is
/// empty when the config has errors.
/// </summary>
internal sealed record ConfigLoad(ConfigResult Result, bool HasTechnicalFile, IReadOnlyList<(string File, byte[] Bytes)> Loaded)
{
    /// <summary>The language choice of a readable <c>preferences.json</c>, also when another file has an error; <c>auto</c> without one (E04-REQ-20).</summary>
    public UiLanguage FileLanguage { get; init; } = UiLanguage.Auto;

    /// <summary>The learned buttons of a readable <c>preferences.json</c>, also when another file has an error: they work on the config error screen too (AD-28).</summary>
    public IReadOnlyList<LearnedButton> FileLearned { get; init; } = [];
}

/// <summary>
/// The read and the validation of <c>config\</c> (AD-11, AD-24), the same for the normal start and <c>--smoke</c>: App reads the files, Core validates,
/// each missing technical file that got its built-in value goes to the log as <c>configFileDefaulted</c>, and each error as <c>configError</c>.
/// Calibration reads strictly (a missing file is an error) and does not read <c>preferences.json</c>. Nothing here writes a file.
/// </summary>
internal static class ConfigLoader
{
    public const string Src = "config";

    /// <param name="iconsDir">The folder of the tile icons, or <c>null</c> to not check them.</param>
    /// <param name="imagesDir">The folder of the icons of the own programs, or <c>null</c> to not check them.</param>
    public static ConfigLoad Load(string configDir, ILog log, string? iconsDir = null, bool calibration = false, string? imagesDir = null)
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
        var result = ConfigValidation.Validate(files, builtInForMissing: !calibration);
        foreach (var file in result.Defaulted)
        {
            log.Info(Src, "configFileDefaulted", new Dictionary<string, object?> { ["file"] = file });
        }

        var fileLanguage = UiLanguage.Auto;
        IReadOnlyList<LearnedButton> fileLearned = [];
        if (!calibration)
        {
            var preferences = Read(configDir, Preferences.FileName, bytes);
            var startup = StartupPreferences.Resolve(preferences, hasTechnicalFile);

            // Without the file, the startup table gives the values of the migration, and they are no choice of the user.
            if (preferences is ConfigFileState.Present && startup.Preferences is { } read)
            {
                fileLanguage = read.Language;
                fileLearned = read.Learned;
            }

            result = WithPreferences(result, startup, log);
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
            var missing = AppIcons.FindMissing(loaded.Apps.Apps, iconsDir, File.Exists, imagesDir, loaded.IsOwn);
            // The internal tile is hidden and nobody added a picture for it, so its missing file is no news.
            foreach (var app in missing.Where(app => app.Id != loaded.InternalMoonlightAppId))
            {
                log.Warn(Src, "appIconMissing", data: new Dictionary<string, object?>
                {
                    ["appId"] = app.Id,
                    ["icon"] = app.Icon,
                });
            }

            var withIcons = loaded with { MissingIcons = new HashSet<string>(missing.Select(static a => a.Id), StringComparer.Ordinal) };
            result = result with { Config = withIcons };
        }

        return new ConfigLoad(result, hasTechnicalFile, result.Config is null ? [] : bytes) { FileLanguage = fileLanguage, FileLearned = fileLearned };
    }

    private static ConfigResult WithPreferences(ConfigResult result, StartupResult startup, ILog log)
    {
        foreach (var path in startup.Ignored)
        {
            log.Warn(Src, "preferenceIgnored", new Dictionary<string, object?> { ["file"] = Preferences.FileName, ["path"] = path });
        }

        if (startup.Error is { } error)
        {
            return result with { Config = null, Errors = [.. result.Errors, error] };
        }

        if (result.Config is not { } config)
        {
            return result;
        }

        // AD-25: an apps.json without the tile of the whole Moonlight application gets the internal one, so there is always a way to a game (INV-4).
        var (apps, internalMoonlightId) = config.AppsBuiltIn ? (config.Apps, null) : AppRegistry.WithMoonlightApp(config.Apps, startup.Preferences!.OwnApps);

        // AD-24, AD-26: the own tiles follow the entries of apps.json; an id that apps.json takes stays with apps.json.
        var (registry, skipped) = AppRegistry.Compose(apps, startup.Preferences!.OwnApps);
        foreach (var appId in skipped)
        {
            log.Warn(Src, "preferenceIgnored", new Dictionary<string, object?>
            {
                ["file"] = Preferences.FileName,
                ["path"] = "$.ownApps",
                ["appId"] = appId,
            });
        }

        LogOverriddenOrder(registry.Apps, startup.Preferences!, log);
        LogOverriddenTitles(registry.Apps, startup.Preferences!, log);
        if (startup.Preferences!.MoonlightProgram is { } chosen && config.Settings.MoonlightExe is { } technical && !MoonlightProgramRules.SamePath(chosen, technical))
        {
            log.Info(Src, "settingOverridden", new Dictionary<string, object?> { ["key"] = "moonlight.program" });
        }

        LogOverriddenLearned(config.Input, startup.Preferences!, log);
        return result with
        {
            Config = config with
            {
                Apps = registry,
                Preferences = startup.Preferences!,
                InitialPreferences = startup.Initial,
                InternalMoonlightAppId = internalMoonlightId,
                LinkApp = AppRegistry.LinkEntry(registry),
            },
        };
    }

    // AD-24, "effective value": a choice of the user that covers the technical file goes to the log by its key, without the value.
    private static void LogOverriddenOrder(IReadOnlyList<AppEntry> registry, Preferences preferences, ILog log)
    {
        var effective = TileOrder.Apply(registry, app => app.Id, app => app.Category, preferences.Order).ToArray();
        foreach (var tab in Enum.GetValues<AppCategory>())
        {
            if (!effective.Where(app => app.Category == tab).SequenceEqual(registry.Where(app => app.Category == tab), ReferenceEqualityComparer.Instance))
            {
                log.Info(Src, "settingOverridden", new Dictionary<string, object?> { ["key"] = "order." + JsonNamingPolicy.CamelCase.ConvertName(tab.ToString()) });
            }
        }
    }

    private static void LogOverriddenTitles(IReadOnlyList<AppEntry> registry, Preferences preferences, ILog log)
    {
        foreach (var app in registry)
        {
            if (preferences.TitleOf(app.Id, app.Title) != app.Title)
            {
                log.Info(Src, "settingOverridden", new Dictionary<string, object?> { ["key"] = $"tiles.{app.Id}.title" });
            }
        }
    }

    // A learned button changes what input.json says only for a usage that the file gives one device (E04-REQ-06). One entry, with no code.
    private static void LogOverriddenLearned(InputConfig input, Preferences preferences, ILog log)
    {
        if (preferences.Learned.Any(button => InputMap.Overrides(input, button)))
        {
            log.Info(Src, "settingOverridden", new Dictionary<string, object?> { ["key"] = "remote.learned" });
        }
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
