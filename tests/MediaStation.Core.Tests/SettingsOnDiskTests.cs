using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using MediaStation.App.Config;
using MediaStation.App.Hosts;
using MediaStation.App.Orchestrator;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>Hide, show and order on the config of v0.3.0 with the real store, and the order of the loop (tickets 1.5 and 1.6).</summary>
public sealed class SettingsOnDiskTests : IDisposable
{
    private static readonly string[] Technical = ["apps.json", "input.json", "settings.json"];
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly string _config = Directory.CreateTempSubdirectory("ms-settings-").FullName;
    private readonly RecordingLog _log = new();
    private readonly BlockingCollection<IOrchestratorMessage> _posted = [];

    public void Dispose() => Directory.Delete(_config, recursive: true);

    private static string Fixture(string file)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "MediaStation.slnx")))
        {
            folder = folder.Parent;
        }

        return Path.Combine(folder!.FullName, "tests", "fixtures", "config-v0.3.0", file);
    }

    private IOrchestratorMessage Posted() =>
        _posted.TryTake(out var message, (int)Patience.TotalMilliseconds, TestContext.Current.CancellationToken)
            ? message
            : throw new TimeoutException("The store posted nothing.");

    [Fact]
    public void A_new_order_is_on_disk_and_in_the_first_snapshot_of_the_next_start()
    {
        foreach (var file in Technical)
        {
            File.Copy(Fixture(file), Path.Combine(_config, file));
        }

        var before = Technical.ToDictionary(file => file, file => File.ReadAllBytes(Path.Combine(_config, file)));
        var load = ConfigLoader.Load(_config, _log);
        var orchestrator = HostSelection.CreateOrchestrator(load.Result.Config!, new FakeTimeProvider(), foregroundLookup: null);
        using var store = new PreferencesStore(_config, load.HasTechnicalFile, load.Loaded, _posted.Add, _log, new FakeTimeProvider());
        orchestrator.Handle(new OrchestratorStarted());
        store.OpenWrites();

        OrchestratorResult Run(OrchestratorResult step)
        {
            store.Apply(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()));
            return orchestrator.Handle(Posted());
        }

        Run(orchestrator.Handle(new ReadinessReported()));
        var ordered = Run(orchestrator.Handle(new ChangeSetting("c1", new SetTileOrder(AppCategory.Video, ["plex", "netflix"]))));

        Assert.True(Assert.Single(ordered.SettingResults).Ok);
        Assert.Equal(["plex", "netflix"], ordered.Snapshot!.Apps.Where(app => app.Category == AppCategory.Video).Select(app => app.AppId));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "schemaVersion": 1, "language": "pl", "userName": "Eliza", "wizard": { "state": "done" }, "order": { "video": ["plex", "netflix"] } }
                """),
            JsonNode.Parse(File.ReadAllText(Path.Combine(_config, Preferences.FileName)))));

        var next = ShellSnapshotFactory.FromConfig(ConfigLoader.Load(_config, _log).Result, rev: 0);

        Assert.Equal(["plex", "netflix"], next.Apps.Where(app => app.Category == AppCategory.Video).Select(app => app.AppId));
        Assert.All(Technical, file => Assert.Equal(before[file], File.ReadAllBytes(Path.Combine(_config, file))));
    }

    [Fact]
    public void A_new_name_and_tile_name_are_in_the_first_snapshot_of_the_next_start_and_keep_the_technical_files()
    {
        foreach (var file in Technical)
        {
            File.Copy(Fixture(file), Path.Combine(_config, file));
        }

        var before = Technical.ToDictionary(file => file, file => File.ReadAllBytes(Path.Combine(_config, file)));
        var load = ConfigLoader.Load(_config, _log);
        var orchestrator = HostSelection.CreateOrchestrator(load.Result.Config!, new FakeTimeProvider(), foregroundLookup: null);
        using var store = new PreferencesStore(_config, load.HasTechnicalFile, load.Loaded, _posted.Add, _log, new FakeTimeProvider());
        orchestrator.Handle(new OrchestratorStarted());
        store.OpenWrites();

        OrchestratorResult Run(OrchestratorResult step)
        {
            store.Apply(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()));
            return orchestrator.Handle(Posted());
        }

        OrchestratorResult Type(OskTextField field, string? appId, string value, string changeId)
        {
            var showId = Assert.Single(orchestrator.Handle(new OpenTextField(field, appId)).Commands.OfType<ShowOsk>()).ShowId;
            orchestrator.Handle(new OskCloseRequested(showId, OskCloseKey.Done));
            return Run(orchestrator.Handle(new CommitText(showId, changeId, field, value, appId)));
        }

        Run(orchestrator.Handle(new ReadinessReported()));
        var titled = Type(OskTextField.TileTitle, "plex", "Kino", "c1");
        var named = Type(OskTextField.UserName, null, "   ", "c2");

        Assert.Equal("Kino", titled.Snapshot!.Apps.Single(app => app.AppId == "plex").Title);
        Assert.Equal(string.Empty, named.Snapshot!.UserName);
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "schemaVersion": 1, "language": "pl", "userName": "", "wizard": { "state": "done" }, "tiles": { "plex": { "title": "Kino" } } }
                """),
            JsonNode.Parse(File.ReadAllText(Path.Combine(_config, Preferences.FileName)))));

        var next = ShellSnapshotFactory.FromConfig(ConfigLoader.Load(_config, _log).Result, rev: 0);

        Assert.Equal("Kino", next.Apps.Single(app => app.AppId == "plex").Title);
        Assert.Equal(string.Empty, next.UserName);
        Assert.All(Technical, file => Assert.Equal(before[file], File.ReadAllBytes(Path.Combine(_config, file))));
    }

    [Fact]
    public void Hide_and_show_write_only_the_choices_and_keep_the_technical_files()
    {
        foreach (var file in Technical)
        {
            File.Copy(Fixture(file), Path.Combine(_config, file));
        }

        var before = Technical.ToDictionary(file => file, file => File.ReadAllBytes(Path.Combine(_config, file)));
        var load = ConfigLoader.Load(_config, _log);
        var orchestrator = HostSelection.CreateOrchestrator(load.Result.Config!, new FakeTimeProvider(), foregroundLookup: null);
        using var store = new PreferencesStore(_config, load.HasTechnicalFile, load.Loaded, _posted.Add, _log, new FakeTimeProvider());
        orchestrator.Handle(new OrchestratorStarted());
        store.OpenWrites();

        OrchestratorResult Run(OrchestratorResult step)
        {
            store.Apply(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()));
            return orchestrator.Handle(Posted());
        }

        Run(orchestrator.Handle(new ReadinessReported()));
        var hidden = Run(orchestrator.Handle(new ChangeSetting("c1", new SetTileHidden("netflix", true))));

        Assert.True(Assert.Single(hidden.SettingResults).Ok);
        Assert.DoesNotContain(hidden.Snapshot!.Apps, app => app.AppId == "netflix");
        Assert.True(ConfigLoader.Load(_config, _log).Result.Config!.Preferences.IsHidden("netflix"));

        var shown = Run(orchestrator.Handle(new ChangeSetting("c2", new SetTileHidden("netflix", false))));

        Assert.True(Assert.Single(shown.SettingResults).Ok);
        Assert.Contains(shown.Snapshot!.Apps, app => app.AppId == "netflix");
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "schemaVersion": 1, "language": "pl", "userName": "Eliza", "wizard": { "state": "done" }, "tiles": { "netflix": { "hidden": false } } }
                """),
            JsonNode.Parse(File.ReadAllText(Path.Combine(_config, Preferences.FileName)))));
        Assert.All(Technical, file => Assert.Equal(before[file], File.ReadAllBytes(Path.Combine(_config, file))));
    }

    [Fact]
    public void A_new_language_is_on_disk_and_in_the_next_start()
    {
        foreach (var file in Technical)
        {
            File.Copy(Fixture(file), Path.Combine(_config, file));
        }

        var before = Technical.ToDictionary(file => file, file => File.ReadAllBytes(Path.Combine(_config, file)));
        var load = ConfigLoader.Load(_config, _log);
        var orchestrator = HostSelection.CreateOrchestrator(load.Result.Config!, new FakeTimeProvider(), foregroundLookup: null);
        using var store = new PreferencesStore(_config, load.HasTechnicalFile, load.Loaded, _posted.Add, _log, new FakeTimeProvider());
        orchestrator.Handle(new OrchestratorStarted());
        store.OpenWrites();

        OrchestratorResult Run(OrchestratorResult step)
        {
            store.Apply(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()));
            return orchestrator.Handle(Posted());
        }

        Run(orchestrator.Handle(new ReadinessReported()));
        var changed = Run(orchestrator.Handle(new ChangeSetting("c1", new SetLanguageChoice(UiLanguage.En))));

        Assert.True(Assert.Single(changed.SettingResults).Ok);
        Assert.Equal(SettingsLanguage.En, changed.Settings!.Language);
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "schemaVersion": 1, "language": "en", "userName": "Eliza", "wizard": { "state": "done" } }
                """),
            JsonNode.Parse(File.ReadAllText(Path.Combine(_config, Preferences.FileName)))));
        Assert.Equal(UiLanguage.En, ConfigLoader.Load(_config, _log).Result.Config!.Preferences.Language);
        Assert.All(Technical, file => Assert.Equal(before[file], File.ReadAllBytes(Path.Combine(_config, file))));
    }

    [Fact]
    public void The_loop_publishes_the_snapshot_then_the_settings_then_the_answer()
    {
        var order = new ConcurrentQueue<string>();
        using var writes = new BlockingCollection<ApplyPreferenceChange>();
        using var answered = new ManualResetEventSlim();
        using var loop = new OrchestratorLoop(
            new MediaStation.Core.Orchestrator.Orchestrator(OrchestratorTestSupport.TwoApps(), new FakeTimeProvider(OrchestratorTestSupport.T0)),
            batch =>
            {
                foreach (var write in batch.OfType<ApplyPreferenceChange>())
                {
                    writes.Add(write);
                }
            },
            _ => order.Enqueue("snapshot"),
            _ => order.Enqueue("action"),
            _log,
            settings => order.Enqueue("settings"),
            answer =>
            {
                order.Enqueue("answer:" + answer.ChangeId);
                answered.Set();
            });
        loop.Start();
        loop.Post(new ChangeSetting("c1", new SetTileHidden("plex", true)));
        Assert.True(writes.TryTake(out var command, (int)Patience.TotalMilliseconds, TestContext.Current.CancellationToken));

        loop.Post(new PreferencesChanged(command!.CmdId, Preferences.NewInstall with { Tiles = new Dictionary<string, TilePreference> { ["plex"] = new(true) } }));

        Assert.True(answered.Wait(Patience, TestContext.Current.CancellationToken));
        // The first two entries are the start of the loop.
        Assert.Equal(["snapshot", "settings", "snapshot", "settings", "answer:c1"], order);
        var logged = Assert.Single(_log.Entries, entry => entry.Msg == "settingResult");
        Assert.Equal(true, logged.Data!["ok"]);
    }
}
