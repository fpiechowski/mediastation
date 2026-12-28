using System.Collections.Concurrent;
using System.Text.Json;
using MediaStation.App.Config;
using MediaStation.App.Hosts;
using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 1.4 (E01-REQ-05, INV-5, INV-7, INV-8): the read of a real <c>config\</c> folder with missing technical files.</summary>
public sealed class ConfigLoaderDefaultsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("ms-defaults-").FullName;
    private readonly RecordingLog _log = new();

    private string Config => Path.Combine(_root, "config");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_empty_config_gives_the_home_screen_with_netflix_and_moonlight(bool folderExists)
    {
        if (folderExists)
        {
            Directory.CreateDirectory(Config);
        }

        var load = ConfigLoader.Load(Config, _log, iconsDir: Path.Combine(Config, "icons"));

        Assert.Empty(load.Result.Errors);
        Assert.Equal(ConfigPreflight.RequiredFiles, Defaulted());
        Assert.False(load.HasTechnicalFile);
        Assert.True(load.Result.Config!.AppsBuiltIn);
        Assert.Empty(load.Loaded);
        Assert.Equal(["netflix", "moonlight-app"], _log.Entries.Where(e => e.Msg == "appIconMissing").Select(e => (string)e.Data!["appId"]!));

        var orchestrator = HostSelection.CreateOrchestrator(load.Result.Config!, new FakeTimeProvider(), foregroundLookup: null, configErrors: load.Result.Errors);
        var snapshot = orchestrator.Handle(new OrchestratorStarted()).Snapshot!;

        Assert.Equal(ShellScreen.Placeholder, snapshot.Screen);
        Assert.Equal(["netflix", "moonlight-app"], snapshot.Apps.Select(a => a.AppId));
        Assert.Equal(["Netflix", "Moonlight"], snapshot.Apps.Select(a => a.Title));
        Assert.All(snapshot.Apps, a => Assert.Null(a.Icon));
        Assert.All(snapshot.Apps, a => Assert.Equal(AppLifecycleState.NotRunning, a.State));
        Assert.Equal(folderExists, Directory.Exists(Config));
    }

    [Fact]
    public void One_missing_file_gets_the_built_in_value_and_the_two_others_come_from_the_disk()
    {
        Sample("apps.json", "input.json");

        var load = ConfigLoader.Load(Config, _log);

        Assert.Empty(load.Result.Errors);
        Assert.Equal(["settings.json"], Defaulted());
        Assert.Same(BuiltInConfig.Settings, load.Result.Config!.Settings);
        Assert.NotSame(BuiltInConfig.Apps, load.Result.Config.Apps);
        Assert.NotSame(BuiltInConfig.Input, load.Result.Config.Input);
        Assert.Equal(["apps.json", "input.json"], load.Loaded.Select(f => f.File));
        Assert.True(load.HasTechnicalFile);
    }

    [Fact]
    public void A_bad_file_stays_an_error_and_a_missing_one_is_not_in_the_list()
    {
        Sample("input.json", "settings.json");
        File.WriteAllText(Path.Combine(Config, "apps.json"), "{");

        var load = ConfigLoader.Load(Config, _log);

        Assert.Null(load.Result.Config);
        Assert.Equal(["apps.json"], load.Result.Errors.Select(e => e.File));
        Assert.Equal(["apps.json"], ErrorFiles());
        Assert.Empty(Defaulted());
        Assert.Empty(load.Loaded);
    }

    [Fact]
    public void A_bad_file_beside_a_missing_one_gives_the_error_and_the_entry_of_the_missing_one()
    {
        Sample("settings.json");
        File.WriteAllText(Path.Combine(Config, "apps.json"), "{");

        var load = ConfigLoader.Load(Config, _log);

        Assert.Null(load.Result.Config);
        Assert.Equal(["apps.json"], load.Result.Errors.Select(e => e.File));
        Assert.Equal(["input.json"], load.Result.Defaulted);
        Assert.Equal(["input.json"], Defaulted());
    }

    [Fact]
    public void A_file_that_cannot_be_read_is_an_error_and_gets_no_built_in_value()
    {
        Sample("apps.json", "input.json", "settings.json");
        using var held = new FileStream(Path.Combine(Config, "input.json"), FileMode.Open, FileAccess.Read, FileShare.None);

        var load = ConfigLoader.Load(Config, _log);

        Assert.Null(load.Result.Config);
        var error = Assert.Single(load.Result.Errors);
        Assert.Equal("input.json", error.File);
        Assert.StartsWith(ConfigPreflight.UnreadableReason, error.Reason, StringComparison.Ordinal);
        Assert.Empty(Defaulted());
    }

    [Theory]
    [InlineData("apps.json")]
    [InlineData("input.json")]
    [InlineData("settings.json")]
    public void Calibration_reads_strictly_and_ends_with_code_6(string missing)
    {
        Sample([.. ConfigPreflight.RequiredFiles.Where(f => f != missing)]);

        var load = ConfigLoader.Load(Config, _log, calibration: true);

        Assert.Equal(new ConfigError(missing, null, ConfigPreflight.MissingReason), Assert.Single(load.Result.Errors));
        Assert.Equal([missing], ErrorFiles());
        Assert.Empty(Defaulted());
        Assert.Equal(ExitCode.ConfigInvalid, StartDecision.CalibrationExit(load.Result));
    }

    [Fact]
    public void The_config_of_v030_keeps_its_tiles_and_takes_no_built_in_value()
    {
        CopyFixture();
        var strict = ConfigValidation.Validate(ConfigFileReader.ReadAll(Config, ConfigPreflight.RequiredFiles)).Config!;
        var before = Files();

        var load = ConfigLoader.Load(Config, _log);

        Assert.Empty(Defaulted());
        Assert.Empty(load.Result.Errors);
        Assert.False(load.Result.Config!.AppsBuiltIn);
        Assert.Equal(Json(strict.Apps), Json(load.Result.Config.Apps));
        Assert.Equal(Json(strict.Input), Json(load.Result.Config.Input));
        Assert.Equal(Json(strict.Settings), Json(load.Result.Config.Settings));
        EffectiveInputMapTests.AssertSameMap(EffectiveInputMapTests.Recorded(), EffectiveInputMapTests.Of(load.Result.Config.Input));
        Assert.Equal(before, Files());
    }

    [Theory]
    [InlineData()]
    [InlineData("apps.json")]
    [InlineData("input.json")]
    [InlineData("settings.json")]
    [InlineData("apps.json", "input.json")]
    [InlineData("apps.json", "settings.json")]
    [InlineData("input.json", "settings.json")]
    [InlineData("apps.json", "input.json", "settings.json")]
    public void The_start_leaves_every_set_of_technical_files_byte_for_byte_and_creates_none(params string[] present)
    {
        Sample(present);
        var before = Files();

        ConfigLoader.Load(Config, _log);

        Assert.Equal(before, Files());
    }

    [Fact]
    public void A_new_installation_writes_only_the_choices_and_their_copy_after_the_readiness()
    {
        Directory.CreateDirectory(Config);
        var load = ConfigLoader.Load(Config, _log);
        var orchestrator = HostSelection.CreateOrchestrator(load.Result.Config!, new FakeTimeProvider(), foregroundLookup: null);
        var answers = new ConcurrentQueue<IOrchestratorMessage>();

        using (var store = new PreferencesStore(Config, load.HasTechnicalFile, load.Loaded, answers.Enqueue, _log, new FakeTimeProvider()))
        {
            var gate = new ReadinessGate(static () => true, installedVersion: null, static () => null, _log);
            gate.Attach(store.OpenWrites, message =>
            {
                // The first home screen also asks for the availability of the programs and for Moonlight; that writes nothing.
                foreach (var command in orchestrator.Handle(message).Commands.Where(c => c is not (CheckAvailability or FindMoonlightProgram or ScheduleTimer)))
                {
                    store.Apply(Assert.IsType<ApplyPreferenceChange>(command));
                }
            });
            gate.OnHomeScreen();
        }

        Assert.IsType<PreferencesChanged>(Assert.Single(answers));
        var written = Files().Keys.ToArray();
        Assert.Contains("preferences.json", written);
        Assert.All(written, path => Assert.StartsWith("preferences.json", Path.GetFileName(path), StringComparison.Ordinal));
    }

    // Ticket 2.6 (AD-26): the picture of an own program is looked for in data\images\ only.
    [Fact]
    public void A_missing_picture_of_an_own_program_gives_one_warning_and_no_icon()
    {
        var icons = Path.Combine(Config, "icons");
        var images = Path.Combine(_root, "data", "images");
        Directory.CreateDirectory(icons);
        Directory.CreateDirectory(images);
        var file = new string('a', 64) + ".png";
        File.WriteAllText(Path.Combine(icons, file), "png");
        File.WriteAllText(
            Path.Combine(Config, "preferences.json"),
            $$"""
            { "schemaVersion": 1, "wizard": { "state": "done" }, "ownApps": [
              { "id": "program-0a1b2c3d", "type": "native", "category": "video", "title": "Kodi", "icon": "{{file}}", "program": { "exe": "C:\\Kodi\\kodi.exe" } }
            ] }
            """);

        var load = ConfigLoader.Load(Config, _log, iconsDir: icons, imagesDir: images);

        var config = load.Result.Config!;
        var tile = Assert.IsType<NativeApp>(config.Apps.Apps.Single(a => a.Id == "program-0a1b2c3d"));
        Assert.Null(config.IconOf(tile));
        var warning = Assert.Single(_log.Entries, e => e.Msg == "appIconMissing" && (string)e.Data!["appId"]! == "program-0a1b2c3d");
        Assert.Equal(file, warning.Data!["icon"]);
    }

    // Ticket 2.1 (E02-REQ-04): the own tiles of preferences.json join the registry of the start.
    [Fact]
    public void An_own_website_tile_is_in_the_registry_without_an_icon_and_apps_json_wins_an_id()
    {
        var icons = Path.Combine(Config, "icons");
        Directory.CreateDirectory(icons);
        File.WriteAllText(Path.Combine(icons, "netflix.png"), "png");
        File.WriteAllText(Path.Combine(icons, "kino.png"), "png");
        File.WriteAllText(
            Path.Combine(Config, "apps.json"),
            """
            { "apps": [
              { "type": "web", "id": "netflix", "category": "video", "title": "Netflix", "icon": "netflix.png", "service": "netflix", "browser": "edge", "cdpPort": 9222 },
              { "type": "native", "id": "site-0a1b2c3d", "category": "video", "title": "Plex", "icon": "netflix.png", "exe": "plex.exe" }
            ] }
            """);
        File.WriteAllText(
            Path.Combine(Config, "preferences.json"),
            """
            { "schemaVersion": 1, "wizard": { "state": "done" }, "ownApps": [
              { "id": "site-ffffffff", "type": "website", "category": "video", "title": "Kino domowe", "url": "https://kino.example/start", "icon": "kino.png" },
              { "id": "site-0a1b2c3d", "type": "website", "category": "video", "title": "Zajete", "url": "https://zajete.example/" }
            ] }
            """);

        var load = ConfigLoader.Load(Config, _log, iconsDir: icons);

        Assert.Empty(load.Result.Errors);
        var config = load.Result.Config!;
        Assert.Equal(["netflix", "site-0a1b2c3d", "moonlight-app", "site-ffffffff"], config.Apps.Apps.Select(a => a.Id));
        Assert.IsType<NativeApp>(config.Apps.Apps[1]);
        Assert.IsType<WebsiteApp>(config.Apps.Apps[3]);
        var skipped = Assert.Single(_log.Entries, e => e.Msg == "preferenceIgnored");
        Assert.Equal(LogLevel.Warn, skipped.Level);
        Assert.Equal("$.ownApps", skipped.Data!["path"]);
        Assert.Equal("site-0a1b2c3d", skipped.Data["appId"]);
        Assert.DoesNotContain(_log.Entries, e => e.Msg == "appIconMissing");
        Assert.DoesNotContain(
            _log.Entries.SelectMany(e => e.Data?.Values ?? []).Select(v => v?.ToString() ?? string.Empty),
            text => text.Contains("kino.example", StringComparison.Ordinal) || text.Contains("Kino domowe", StringComparison.Ordinal));

        var fromConfig = ShellSnapshotFactory.FromConfig(load.Result, rev: 0);
        var orchestrator = HostSelection.CreateOrchestrator(config, new FakeTimeProvider(), foregroundLookup: null);
        var started = orchestrator.Handle(new OrchestratorStarted()).Snapshot!;
        foreach (var snapshot in new[] { fromConfig, started })
        {
            var tile = snapshot.Apps.Single(a => a.AppId == "site-ffffffff");
            Assert.Equal("Kino domowe", tile.Title);
            Assert.Null(tile.Icon);
        }
    }

    // E03-REQ-03: exactly one tile of the whole Moonlight application, with the first free id when a tile of apps.json took the usual one.
    [Fact]
    public void The_registry_gets_one_tile_of_the_whole_Moonlight_application()
    {
        var stream = new AppsConfig([new MoonlightApp("moonlight-app", AppCategory.Game, "PC", "pc.png", "127.0.0.1", "Desktop")]);

        var (added, id) = AppRegistry.WithMoonlightApp(stream, []);
        var (again, none) = AppRegistry.WithMoonlightApp(added, []);

        Assert.Equal("moonlight-app-2", id);
        Assert.Equal(["moonlight-app", "moonlight-app-2"], added.Apps.Select(a => a.Id));
        Assert.Same(added, again);
        Assert.Null(none);
    }

    private string[] Defaulted() => _log.Entries
        .Where(e => e.Msg == "configFileDefaulted")
        .Select(e =>
        {
            Assert.Equal(LogLevel.Info, e.Level);
            return (string)e.Data!["file"]!;
        })
        .ToArray();

    private string[] ErrorFiles() => _log.Entries.Where(e => e.Msg == "configError").Select(e => (string)e.Data!["file"]!).ToArray();

    private void Sample(params string[] files) => Copy(Path.Combine("tools", "samples", "config"), files);

    private void CopyFixture() => Copy(Path.Combine("tests", "fixtures", "config-v0.3.0"), [.. ConfigPreflight.RequiredFiles]);

    private void Copy(string folder, string[] files)
    {
        Directory.CreateDirectory(Config);
        foreach (var file in files)
        {
            File.Copy(Path.Combine(EffectiveInputMapTests.RepoRoot(), folder, file), Path.Combine(Config, file));
        }
    }

    private SortedDictionary<string, string> Files()
    {
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(Config, "*", SearchOption.AllDirectories))
        {
            files[Path.GetRelativePath(Config, path)] = Convert.ToBase64String(File.ReadAllBytes(path));
        }

        return files;
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, ConfigJson.Options);
}
