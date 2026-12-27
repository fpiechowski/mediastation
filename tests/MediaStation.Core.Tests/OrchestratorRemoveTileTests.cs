using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 2.4: an own tile moved to another tab, or removed, without a restart (E02-REQ-12, E02-REQ-13; AD-24..AD-27).</summary>
public sealed class OrchestratorRemoveTileTests
{
    private const string Site = "site-0000abcd";
    private const string Radio = "site-0000beef";
    private const long OskHandle = 0x7777;

    private sealed class Lookup : IForegroundLookup
    {
        public long ShellHwnd => 0x1111;

        public long OskHwnd => OskHandle;
    }

    private const string Start_ = """
        {"schemaVersion":1,"wizard":{"state":"done"},"userName":"Eliza",
         "ownApps":[
           {"id":"site-0000abcd","type":"website","category":"video","title":"Kino","url":"https://kino.example"},
           {"id":"site-0000beef","type":"website","category":"audio","title":"Radio","url":"https://radio.example"}
         ]}
        """;

    /// <summary>The Orchestrator and the file of <c>PreferencesStore</c>: a write goes through the reducer and the reader, as in the app.</summary>
    private sealed class Run
    {
        public Run(string json = Start_, IReadOnlySet<AppType>? hostedTypes = null, params string[] ids)
        {
            File = (JsonObject)JsonNode.Parse(json)!;
            var preferences = PreferencesReader.Read(File, hasTechnicalFile: true).Preferences!;
            var registry = AppRegistry.Compose(
                new AppsConfig([
                    new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
                    new NativeApp("plex", AppCategory.Video, "Plex", "plex.png", "C:\\Plex\\Plex.exe"),
                ]),
                preferences.OwnApps).Registry;
            var next = new Queue<string>(ids);
            Orchestrator = new CoreOrchestrator(
                new LoadedConfig(registry, new InputConfig([], []), new Settings()) { Preferences = preferences },
                new FakeTimeProvider(T0),
                new Lookup(),
                windowsLanguage: "pl-PL",
                hostedTypes: hostedTypes,
                newSiteId: ids.Length > 0 ? next.Dequeue : null);
            Started = Orchestrator.Handle(new OrchestratorStarted());
        }

        public CoreOrchestrator Orchestrator { get; }

        public OrchestratorResult Started { get; }

        public JsonObject File { get; private set; }

        public OrchestratorResult Handle(IOrchestratorMessage message) => Orchestrator.Handle(message);

        public OrchestratorResult Change(SettingChange change, string changeId = "s1") => Handle(new ChangeSetting(changeId, change));

        public OrchestratorResult Remove(string appId = Site, string changeId = "s1") => Change(new RemoveTile(appId), changeId);

        public OrchestratorResult Move(AppCategory category, string appId = Site, string changeId = "s1") =>
            Change(new SetTileCategory(appId, category), changeId);

        /// <summary>The answer of the store to the one write of <paramref name="step"/>.</summary>
        public OrchestratorResult Stored(OrchestratorResult step)
        {
            var write = Write(step);
            File = SettingsReducer.Apply(File, write.Change);
            return Handle(new PreferencesChanged(write.CmdId, PreferencesReader.Read(File, hasTechnicalFile: true).Preferences!));
        }
    }

    private static ApplyPreferenceChange Write(OrchestratorResult step) => Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());

    private static string[] Tab(ShellSnapshot snapshot, AppCategory tab) =>
        [.. snapshot.Apps.Where(app => app.Category == tab).Select(app => app.AppId)];

    private static void AssertOk(OrchestratorResult result, string changeId = "s1") =>
        Assert.Equal(new SettingResult(changeId, true, null, null), Assert.Single(result.SettingResults));

    private static void AssertError(OrchestratorResult result, SettingErrorCode error, string? name = null, string changeId = "s1")
    {
        var answer = Assert.Single(result.SettingResults);
        Assert.Equal((changeId, false, error), (answer.ChangeId, answer.Ok, answer.ErrorCode!.Value));
        Assert.Equal(name, answer.Args?["name"]);
    }

    private static void AssertRefused(OrchestratorResult result, SettingErrorCode error, string? name = null)
    {
        Assert.Empty(result.Commands);
        AssertError(result, error, name);
    }

    // ── own (E02-REQ-12) ──────────────────────────────────────────────────────

    [Fact]
    public void Only_a_tile_from_ownApps_is_own()
    {
        var run = new Run();

        Assert.Equal(
            [("netflix", false), ("plex", false), (Site, true), (Radio, true)],
            run.Started.Settings!.Tiles.Select(tile => (tile.AppId, tile.Own)));
    }

    // ── The tab (E02-REQ-12) ──────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData(",\"order\":{\"audio\":[\"site-0000beef\"],\"video\":[\"site-0000abcd\",\"plex\",\"netflix\"]}")]
    public void Another_tab_is_one_write_and_the_tile_is_the_last_one_of_the_new_tab(string order)
    {
        var run = new Run(Start_.TrimEnd().TrimEnd('}') + order + "}");
        var video = Tab(run.Started.Snapshot!, AppCategory.Video).Where(appId => appId != Site).ToArray();

        var step = run.Move(AppCategory.Audio);

        var change = Assert.IsType<TileCategoryPreference>(Assert.IsType<ApplyPreferenceChange>(Assert.Single(step.Commands)).Change);
        Assert.Equal((Site, AppCategory.Audio), (change.AppId, change.Category));
        Assert.Equal([Radio], change.Order);
        Assert.Null(step.Snapshot);
        Assert.Empty(step.SettingResults);

        var stored = run.Stored(step);

        var registry = Assert.IsType<SetAppRegistry>(stored.Commands[0]);
        Assert.Equal(AppCategory.Audio, registry.Entries.Single(entry => entry.Id == Site).Category);
        Assert.Equal([Radio, Site], Tab(stored.Snapshot!, AppCategory.Audio));
        Assert.Equal(video, Tab(stored.Snapshot!, AppCategory.Video));
        Assert.Equal(AppCategory.Audio, stored.Settings!.Tiles.Single(tile => tile.AppId == Site).Category);
        AssertOk(stored);
    }

    [Fact]
    public void The_same_tab_is_ok_without_a_write()
    {
        var result = new Run().Move(AppCategory.Video);

        Assert.Empty(result.Commands);
        AssertOk(result);
    }

    [Fact]
    public void A_way_back_during_the_write_writes_again_and_ends_at_the_end_of_the_first_tab()
    {
        var run = new Run();
        var first = run.Move(AppCategory.Audio);

        var back = run.Move(AppCategory.Video, changeId: "s2");

        Assert.Equal(AppCategory.Video, Assert.IsType<TileCategoryPreference>(Write(back).Change).Category);
        run.Stored(first);
        var stored = run.Stored(back);
        Assert.Equal(["netflix", "plex", Site], Tab(stored.Snapshot!, AppCategory.Video));
        AssertOk(stored, "s2");
    }

    [Fact]
    public void Another_tab_keeps_a_running_page_as_it_is()
    {
        var run = new Run();
        Background(run.Orchestrator, Site);

        var step = run.Move(AppCategory.Game);
        var stored = run.Stored(step);

        Assert.Empty(step.Commands.OfType<StopApp>());
        Assert.Empty(stored.Commands.OfType<StopApp>());
        Assert.Equal(AppLifecycleState.Background, StateOf(stored.Snapshot!, Site));
    }

    [Fact]
    public void A_failed_write_of_the_tab_keeps_the_tile_where_it_is()
    {
        var run = new Run();
        var write = Write(run.Move(AppCategory.Audio));

        var failed = run.Handle(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));

        Assert.Null(failed.Snapshot);
        Assert.Null(failed.Settings);
        AssertError(failed, SettingErrorCode.PreferencesWriteFailed);
        AssertOk(run.Move(AppCategory.Video));
    }

    [Theory]
    [InlineData("gog")]
    [InlineData("netflix")]
    [InlineData("plex")]
    public void A_tile_that_is_unknown_or_from_apps_json_cannot_be_moved_or_removed(string appId)
    {
        var run = new Run();

        AssertRefused(run.Move(AppCategory.Audio, appId), SettingErrorCode.UnknownTile);
        AssertRefused(run.Remove(appId), SettingErrorCode.UnknownTile);
    }

    [Fact]
    public void A_tab_of_an_entry_that_left_the_file_is_not_saved()
    {
        var run = new Run();
        var step = run.Move(AppCategory.Audio);
        var write = Write(step);
        var removed = (JsonObject)run.File.DeepClone();
        ((JsonArray)removed["ownApps"]!).RemoveAt(0);

        var stored = run.Handle(new PreferencesChanged(write.CmdId, PreferencesReader.Read(removed, hasTechnicalFile: true).Preferences!));

        AssertError(stored, SettingErrorCode.UnknownTile);
    }

    // ── Removal (E02-REQ-13) ──────────────────────────────────────────────────

    [Fact]
    public void A_removal_of_an_idle_tile_writes_at_once_and_the_registry_is_first_after_the_write()
    {
        var run = new Run();

        var step = run.Remove();

        Assert.Equal(new TileRemovedPreference(Site, WithProfile: true), Assert.IsType<ApplyPreferenceChange>(Assert.Single(step.Commands)).Change);
        Assert.Null(step.Snapshot);
        Assert.Null(step.Settings);
        Assert.Empty(step.SettingResults);

        var stored = run.Stored(step);

        var registry = Assert.IsType<SetAppRegistry>(stored.Commands[0]);
        Assert.Equal(["netflix", "plex", Radio], registry.Entries.Select(entry => entry.Id));
        Assert.DoesNotContain(stored.Snapshot!.Apps, app => app.AppId == Site);
        Assert.DoesNotContain(stored.Settings!.Tiles, tile => tile.AppId == Site);
        AssertOk(stored);
        Assert.Contains(Site, run.File["removedProfiles"]!.ToJsonString());
        AssertRefused(run.Remove(changeId: "s1"), SettingErrorCode.UnknownTile);
        Assert.Equal("nieznany appId", run.Handle(new LaunchApp(Site)).IgnoredIntent!.Reason);
    }

    [Fact]
    public void A_removal_of_an_unavailable_tile_writes_at_once()
    {
        var run = new Run(hostedTypes: new HashSet<AppType> { AppType.Web });
        run.Handle(new LaunchApp(Site));

        var stored = run.Stored(run.Remove());

        Assert.DoesNotContain(stored.Snapshot!.Apps, app => app.AppId == Site);
        AssertOk(stored);
    }

    [Fact]
    public void A_removal_of_a_running_page_stops_it_and_writes_after_the_exit()
    {
        var run = new Run();
        Background(run.Orchestrator, Site);

        var remove = run.Remove();

        var stop = Assert.Single(remove.Commands.OfType<StopApp>());
        Assert.Equal(Site, stop.AppId);
        Assert.Empty(remove.Commands.OfType<ApplyPreferenceChange>());
        var exited = run.Handle(new ProcessExited(Site));
        Assert.Equal(new TileRemovedPreference(Site, WithProfile: true), Write(exited).Change);
        var stored = run.Stored(exited);
        Assert.IsType<SetAppRegistry>(stored.Commands[0]);
        Assert.DoesNotContain(stored.Snapshot!.Apps, app => app.AppId == Site);
        AssertOk(stored);
    }

    [Fact]
    public void A_removal_during_a_close_waits_for_the_same_stop()
    {
        var run = new Run();
        Background(run.Orchestrator, Site);
        var close = run.Handle(new CloseApp(Site));
        var stop = Assert.Single(close.Commands.OfType<StopApp>());

        var remove = run.Remove();

        Assert.Empty(remove.Commands);
        Assert.Empty(remove.SettingResults);
        Assert.IsType<TileRemovedPreference>(Write(run.Handle(new CommandCompleted(stop.CmdId))).Change);
    }

    [Fact]
    public void A_stop_that_times_out_keeps_the_tile_and_it_can_be_removed_later()
    {
        var run = new Run();
        Background(run.Orchestrator, Site);
        var timeout = run.Remove().Commands.OfType<ScheduleTimer>().Single(timer => timer.Owner == Site);

        var result = run.Handle(new TimerElapsed(timeout.TimerId));

        AssertError(result, SettingErrorCode.AppCloseFailed, "Kino");
        Assert.Empty(result.Commands.OfType<ApplyPreferenceChange>());
        Assert.Contains(result.Snapshot!.Apps, app => app.AppId == Site);
        Assert.Single(run.Remove(changeId: "s2").Commands.OfType<StopApp>());
    }

    /// <summary>Ticket 2.12 (BUG-07): the own program ends after its failed stop, so the tile is not running and the retry writes with no stop.</summary>
    [Fact]
    public void A_program_that_ends_after_a_failed_hide_or_removal_is_not_running_and_the_retry_writes()
    {
        const string program = "program-0000abcd";
        var run = new Run("""
            {"schemaVersion":1,"wizard":{"state":"done"},"userName":"Eliza",
             "ownApps":[{"id":"program-0000abcd","type":"native","category":"video","title":"Kodi","program":{"exe":"C:\\Kodi\\kodi.exe"}}]}
            """);
        Background(run.Orchestrator, program);
        var remove = run.Remove(program);
        var stop = Assert.Single(remove.Commands.OfType<StopApp>());
        run.Handle(new CommandFailed(stop.CmdId, ErrorCode.Unexpected));
        var timeout = remove.Commands.OfType<ScheduleTimer>().Single(timer => timer.Owner == program);
        AssertError(run.Handle(new TimerElapsed(timeout.TimerId)), SettingErrorCode.AppCloseFailed, "Kodi");

        var exited = run.Handle(new ProcessExited(program));

        Assert.NotNull(exited.Snapshot);
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(exited.Snapshot, program));
        var again = run.Remove(program, "s2");
        Assert.Empty(again.Commands.OfType<StopApp>());
        AssertOk(run.Stored(again), "s2");
    }

    [Theory]
    [InlineData("starting")]
    [InlineData("foreground")]
    [InlineData("restart")]
    [InlineData("another")]
    public void A_removal_of_a_page_that_cannot_be_closed_now_fails_with_no_command(string state)
    {
        var run = new Run();
        switch (state)
        {
            case "starting":
                run.Handle(new LaunchApp(Site));
                break;
            case "foreground":
                Foreground(run.Orchestrator, Site);
                break;
            case "restart":
                Background(run.Orchestrator, Site);
                run.Handle(new RestartApp(Site));
                break;
            default:
                Background(run.Orchestrator, Site);
                run.Handle(new LaunchApp("netflix"));
                break;
        }

        AssertRefused(run.Remove(), SettingErrorCode.AppCloseFailed, "Kino");
    }

    [Fact]
    public void A_failed_write_of_the_removal_keeps_the_tile_and_it_starts()
    {
        var run = new Run();
        Background(run.Orchestrator, Site);
        var stop = Assert.Single(run.Remove().Commands.OfType<StopApp>());
        var write = Write(run.Handle(new CommandCompleted(stop.CmdId)));

        var failed = run.Handle(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));

        AssertError(failed, SettingErrorCode.PreferencesWriteFailed);
        Assert.Null(failed.Settings);
        Assert.Contains(run.Handle(new LaunchApp(Site)).Commands, command => command is StartApp { AppId: Site });
    }

    [Fact]
    public void A_second_removal_while_the_stop_runs_gives_one_stop_and_one_write_and_answers_the_last()
    {
        var run = new Run();
        Background(run.Orchestrator, Site);
        var stop = Assert.Single(run.Remove().Commands.OfType<StopApp>());

        var second = run.Remove(changeId: "s2");

        Assert.Empty(second.Commands);
        Assert.Empty(second.SettingResults);
        AssertOk(run.Stored(run.Handle(new CommandCompleted(stop.CmdId))), "s2");
    }

    [Fact]
    public void A_second_removal_during_the_write_gives_one_write_and_answers_the_last()
    {
        var run = new Run();
        var first = run.Remove();

        var second = run.Remove(changeId: "s2");

        Assert.Empty(second.Commands);
        Assert.Empty(second.SettingResults);
        AssertOk(run.Stored(first), "s2");
    }

    [Fact]
    public void A_removal_replaces_a_hide_that_waits_for_the_stop()
    {
        var run = new Run();
        Background(run.Orchestrator, Site);
        var stop = Assert.Single(run.Change(new SetTileHidden(Site, true), "h1").Commands.OfType<StopApp>());

        var remove = run.Remove(changeId: "s2");

        Assert.Empty(remove.Commands);
        var stopped = run.Handle(new CommandCompleted(stop.CmdId));
        Assert.IsType<TileRemovedPreference>(Write(stopped).Change);
        AssertOk(run.Stored(stopped), "s2");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_other_change_and_no_start_of_a_tile_that_is_being_removed(bool writing)
    {
        var run = new Run();
        if (!writing)
        {
            Background(run.Orchestrator, Site);
        }

        run.Remove(changeId: "r1");

        AssertRefused(run.Change(new SetTileHidden(Site, true)), SettingErrorCode.UnknownTile);
        AssertRefused(run.Change(new SetTileHidden(Site, false)), SettingErrorCode.UnknownTile);
        AssertRefused(run.Move(AppCategory.Audio), SettingErrorCode.UnknownTile);
        AssertRefused(run.Change(new SetWebsiteUrl(Site, "nowe.example")), SettingErrorCode.UnknownTile);
        var launch = run.Handle(new LaunchApp(Site));
        Assert.Empty(launch.Commands);
        Assert.Equal("LaunchApp", launch.IgnoredIntent!.Intent);
        var open = run.Handle(new OpenTextField(OskTextField.TileTitle, Site));
        Assert.Empty(open.Commands);
        Assert.Equal("openTextField", open.IgnoredIntent!.Intent);
    }

    [Fact]
    public void A_field_that_is_open_for_the_removed_tile_closes_as_on_Back()
    {
        var run = new Run();
        var show = Assert.Single(run.Handle(new OpenTextField(OskTextField.TileTitle, Site)).Commands.OfType<ShowOsk>());

        // The removal of the same tile while its field is open: the field closes with the write.
        var stored = run.Stored(run.Remove());

        Assert.IsType<SetAppRegistry>(stored.Commands[0]);
        Assert.Equal(TextCloseReason.Cancelled, Assert.Single(stored.TextMessages.OfType<TextClose>()).Reason);
        Assert.Contains(stored.Commands, command => command is HideOsk hide && hide.ShowId == show.ShowId);
        Assert.False(stored.Snapshot!.ShellOsk);
        AssertOk(stored);
    }

    [Fact]
    public void A_value_of_the_field_of_a_tile_that_is_being_removed_is_not_written()
    {
        var run = new Run();
        var show = Assert.Single(run.Handle(new OpenTextField(OskTextField.TileTitle, Site)).Commands.OfType<ShowOsk>());
        run.Handle(new OskCloseRequested(show.ShowId, OskCloseKey.Done));
        run.Remove(changeId: "r1");

        var commit = run.Handle(new CommitText(show.ShowId, "s1", OskTextField.TileTitle, "Nowa", Site));

        Assert.Empty(commit.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(TextCommitOutcome.Unexpected, commit.TextCommit!.Outcome);
    }

    [Fact]
    public void Late_timers_and_events_for_a_removed_tile_do_nothing()
    {
        var run = new Run();
        var launch = run.Handle(new LaunchApp(Site));
        var startTimer = launch.Commands.OfType<ScheduleTimer>().Single(timer => timer.Owner == Site);
        run.Handle(new AppWindowAttached(Site, 0x1A2B, 4321, Adopted: false));
        var home = run.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        ConfirmPause(run.Orchestrator, home);
        var remove = run.Remove();
        var stop = Assert.Single(remove.Commands.OfType<StopApp>());
        var stopTimer = remove.Commands.OfType<ScheduleTimer>().Single(timer => timer.Owner == Site);
        var exited = run.Handle(new ProcessExited(Site));
        run.Stored(exited);

        IOrchestratorMessage[] late =
        [
            new TimerElapsed(startTimer.TimerId),
            new TimerElapsed(stopTimer.TimerId),
            new CommandCompleted(stop.CmdId),
            new CommandFailed(stop.CmdId, ErrorCode.Unexpected),
            new ProcessExited(Site),
            new AppWindowAttached(Site, 0x1A2B, 4321, Adopted: true),
            new PagePauseAnswered(Site, stop.CmdId, true, 1),
            new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 2),
            new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 3),
        ];
        foreach (var message in late)
        {
            var result = run.Handle(message);

            Assert.DoesNotContain(result.Commands, command => command is StartApp { AppId: Site } or StopApp { AppId: Site } or ApplyPreferenceChange);
            Assert.DoesNotContain(result.Snapshot?.Apps ?? [], app => app.AppId == Site);
        }

        Assert.Contains(run.Handle(new LaunchApp("plex")).Commands, command => command is StartApp { AppId: "plex" });
    }

    [Fact]
    public void A_new_page_gets_no_id_of_a_removed_tile()
    {
        var run = new Run(ids: [Site, "site-00000009"]);
        run.Stored(run.Remove());

        var add = run.Change(new AddWebsite("kino.example", "Kino", AppCategory.Video), "a1");

        Assert.Equal("site-00000009", Assert.IsType<OwnWebsitePreference>(Write(add).Change).AppId);
    }
}
