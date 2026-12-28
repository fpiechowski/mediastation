using System.Reflection;
using System.Text.Json.Serialization;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>The settings screens in the Orchestrator (tickets 1.5 and 1.6; AD-25, AD-26).</summary>
public class OrchestratorSettingsTests
{
    private static readonly Preferences Named = new(UiLanguage.Pl, "Eliza", new WizardPreference(WizardState.Done, null));

    private static LoadedConfig Config(params string[] hidden) => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp("moonlight-pc", AppCategory.Game, "PC", "pc.png", "192.168.1.10", "Desktop"),
            new MoonlightApp("moonlight", AppCategory.Game, "Moonlight", "moonlight.png", null, null),
            new NativeApp("plex", AppCategory.Video, "Plex", "plex.png", "C:\\Plex\\Plex.exe"),
        ]),
        new InputConfig([], []),
        new Settings())
    {
        Preferences = Named with { Tiles = Tiles(hidden) },
    };

    private static Dictionary<string, TilePreference> Tiles(params string[] hidden) =>
        hidden.ToDictionary(appId => appId, _ => new TilePreference(true), StringComparer.Ordinal);

    private static CoreOrchestrator Start(LoadedConfig? config = null)
    {
        var orchestrator = new CoreOrchestrator(config ?? Config(), new FakeTimeProvider(T0), windowsLanguage: "pl-PL");
        orchestrator.Handle(new OrchestratorStarted());
        return orchestrator;
    }

    private static OrchestratorResult Hide(CoreOrchestrator orchestrator, string appId, string changeId = "c1") =>
        orchestrator.Handle(new ChangeSetting(changeId, new SetTileHidden(appId, true)));

    private static OrchestratorResult Show(CoreOrchestrator orchestrator, string appId, string changeId = "c2") =>
        orchestrator.Handle(new ChangeSetting(changeId, new SetTileHidden(appId, false)));

    /// <summary>The answer of <c>PreferencesStore</c> to the write of <paramref name="step"/>.</summary>
    private static OrchestratorResult Written(CoreOrchestrator orchestrator, OrchestratorResult step, params string[] hidden)
    {
        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        return orchestrator.Handle(new PreferencesChanged(write.CmdId, Named with { Tiles = Tiles(hidden) }));
    }

    private static OrchestratorResult WriteFailed(CoreOrchestrator orchestrator, OrchestratorResult step)
    {
        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        return orchestrator.Handle(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));
    }

    private static void AssertOk(OrchestratorResult result, string changeId) =>
        Assert.Equal(new SettingResult(changeId, true, null, null), Assert.Single(result.SettingResults));

    private static void AssertError(OrchestratorResult result, string changeId, SettingErrorCode error, string? name = null)
    {
        var answer = Assert.Single(result.SettingResults);
        Assert.Equal((changeId, false, error), (answer.ChangeId, answer.Ok, answer.ErrorCode!.Value));
        Assert.Equal(name, answer.Args?["name"]);
    }

    private static string[] Ids(ShellSnapshot snapshot) => [.. snapshot.Apps.Select(app => app.AppId)];

    private static bool HiddenIn(ShellSettings settings, string appId) => settings.Tiles.Single(tile => tile.AppId == appId).Hidden;

    // ── The settings message ──────────────────────────────────────────────────

    [Fact]
    public void Start_gives_the_settings_with_every_tile_and_its_kind()
    {
        var orchestrator = new CoreOrchestrator(Config("plex"), new FakeTimeProvider(T0), windowsLanguage: "en-US");

        var started = orchestrator.Handle(new OrchestratorStarted());

        var settings = Assert.IsType<ShellSettings>(started.Settings);
        Assert.Equal(1, settings.Rev);
        Assert.Equal(SettingsLanguage.Pl, settings.Language);
        Assert.Equal(
            [
                new SettingsTile("netflix", AppCategory.Video, SettingsTileKind.Service, "Netflix", false, null, false, null, false),
                new SettingsTile("moonlight-pc", AppCategory.Game, SettingsTileKind.MoonlightGame, "PC", false, null, false, null, false),
                new SettingsTile("moonlight", AppCategory.Game, SettingsTileKind.MoonlightApp, "Moonlight", false, null, false, null, false),
                new SettingsTile("plex", AppCategory.Video, SettingsTileKind.Program, "Plex", true, null, false, null, false),
            ],
            settings.Tiles);
        Assert.Equal(["netflix", "moonlight-pc", "moonlight"], Ids(started.Snapshot!));
    }

    // Ticket 2.1: every app type has its own kind, so a new type cannot fall into the kind of another one.
    [Fact]
    public void Every_app_type_has_a_settings_kind()
    {
        var config = Config() with
        {
            Apps = new AppsConfig([.. Config().Apps.Apps, new WebsiteApp("site-0a1b2c3d", AppCategory.Audio, "Radio", "https://radio.example/")]),

            // Ticket 3.2: a computer is no app, but it has a tile and a kind of its own.
            Computers = [new MoonlightComputer("host-00000000-0000-4000-8000-000000000001", "TEST-PC-1", true, [])],

            // Ticket 3.9: a pinned game is no app either.
            Preferences = Config().Preferences with { PinnedGames = [new PinnedGame("game-0a1b2c3d", "host-00000000-0000-4000-8000-000000000001", 1, "TEST-GAME-1")] },
        };
        var orchestrator = new CoreOrchestrator(config, new FakeTimeProvider(T0), windowsLanguage: "en-US");

        var tiles = orchestrator.Handle(new OrchestratorStarted()).Settings!.Tiles;

        Assert.Equal(Enum.GetValues<AppType>().Order(), config.Apps.Apps.Select(AppEntry.AppTypeOf).Distinct().Order());
        Assert.Equal(SettingsTileKind.Website, tiles.Single(tile => tile.AppId == "site-0a1b2c3d").Kind);
        Assert.Equal(Enum.GetValues<SettingsTileKind>().Order(), tiles.Select(tile => tile.Kind).Distinct().Order());
    }

    [Theory]
    [InlineData(UiLanguage.Auto, "en-US", SettingsLanguage.En)]
    [InlineData(UiLanguage.Auto, "pl-PL", SettingsLanguage.Pl)]
    [InlineData(UiLanguage.En, "pl-PL", SettingsLanguage.En)]
    public void The_language_of_the_settings_comes_from_the_choice_and_Windows(UiLanguage choice, string windows, SettingsLanguage expected)
    {
        var config = Config() with { Preferences = Named with { Language = choice } };
        var orchestrator = new CoreOrchestrator(config, new FakeTimeProvider(T0), windowsLanguage: windows);

        Assert.Equal(expected, orchestrator.Handle(new OrchestratorStarted()).Settings!.Language);
    }

    [Fact]
    public void A_change_of_the_language_on_disk_gives_new_settings()
    {
        var orchestrator = Start();

        var result = orchestrator.Handle(new PreferencesChanged(99, Named with { Language = UiLanguage.En }));

        Assert.Equal(SettingsLanguage.En, result.Settings!.Language);
        Assert.Equal(2, result.Settings.Rev);
        Assert.Empty(result.SettingResults);
    }

    // ── Hide and show ─────────────────────────────────────────────────────────

    [Fact]
    public void Hide_of_an_idle_tile_writes_first_and_changes_the_home_screen_after_the_write()
    {
        var orchestrator = Start();

        var hide = Hide(orchestrator, "netflix");

        var write = Assert.IsType<ApplyPreferenceChange>(Assert.Single(hide.Commands));
        Assert.Equal(new TileHiddenPreference("netflix", true), write.Change);
        Assert.Null(write.Initial);
        Assert.Null(hide.Snapshot);
        Assert.Empty(hide.SettingResults);

        var written = Written(orchestrator, hide, "netflix");

        Assert.Empty(written.Commands);
        Assert.DoesNotContain("netflix", Ids(written.Snapshot!));
        Assert.True(HiddenIn(written.Settings!, "netflix"));
        AssertOk(written, "c1");
    }

    [Fact]
    public void Hide_of_a_background_web_app_prepares_the_page_stops_it_and_writes_after_the_exit()
    {
        var orchestrator = Start();
        Background(orchestrator, "netflix");

        var hide = Hide(orchestrator, "netflix");

        Assert.Single(hide.Commands.OfType<SendPagePrepareClose>());
        Assert.Empty(hide.Commands.OfType<StopApp>());
        Assert.Empty(hide.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(AppLifecycleState.Stopping, StateOf(hide.Snapshot!, "netflix"));

        var close = ConfirmClose(orchestrator, hide);
        var stop = Assert.Single(close.Commands.OfType<StopApp>());
        Assert.Empty(close.Commands.OfType<ApplyPreferenceChange>());

        var stopped = orchestrator.Handle(new CommandCompleted(stop.CmdId));

        Assert.Equal(AppLifecycleState.NotRunning, StateOf(stopped.Snapshot!, "netflix"));
        Assert.Equal(new TileHiddenPreference("netflix", true), Assert.Single(stopped.Commands.OfType<ApplyPreferenceChange>()).Change);
        Assert.Empty(stopped.SettingResults);
        var written = Written(orchestrator, stopped, "netflix");
        Assert.DoesNotContain("netflix", Ids(written.Snapshot!));
        AssertOk(written, "c1");
    }

    [Fact]
    public void Hide_of_a_background_app_writes_when_the_process_exits()
    {
        var orchestrator = Start();
        Background(orchestrator, "plex");
        var hide = Hide(orchestrator, "plex");
        Assert.Single(hide.Commands.OfType<StopApp>());

        var exited = orchestrator.Handle(new ProcessExited("plex"));

        Assert.Single(exited.Commands.OfType<ApplyPreferenceChange>());
    }

    [Fact]
    public void A_stop_that_times_out_gives_an_error_and_the_tile_stays()
    {
        var orchestrator = Start();
        Background(orchestrator, "plex");
        var hide = Hide(orchestrator, "plex");
        var timeout = hide.Commands.OfType<ScheduleTimer>().Single(timer => timer.Owner == "plex");

        var result = orchestrator.Handle(new TimerElapsed(timeout.TimerId));

        AssertError(result, "c1", SettingErrorCode.AppCloseFailed, "Plex");
        Assert.Empty(result.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(AppLifecycleState.Failed, StateOf(result.Snapshot!, "plex"));
        Assert.Contains("plex", Ids(result.Snapshot!));
    }

    [Fact]
    public void The_error_of_a_close_names_the_tile_by_the_name_that_the_user_gave()
    {
        var titled = Named with { Tiles = new Dictionary<string, TilePreference> { ["plex"] = new(false, "Kino") } };
        var orchestrator = Start(Config() with { Preferences = titled });
        Background(orchestrator, "plex");
        var timeout = Hide(orchestrator, "plex").Commands.OfType<ScheduleTimer>().Single(timer => timer.Owner == "plex");

        var result = orchestrator.Handle(new TimerElapsed(timeout.TimerId));

        AssertError(result, "c1", SettingErrorCode.AppCloseFailed, "Kino");
    }

    [Fact]
    public void Hide_of_a_failed_app_stops_it_and_writes_after_the_exit()
    {
        var orchestrator = Start();
        Background(orchestrator, "plex");
        var first = Hide(orchestrator, "plex");
        var timeout = first.Commands.OfType<ScheduleTimer>().Single(timer => timer.Owner == "plex");
        orchestrator.Handle(new TimerElapsed(timeout.TimerId));

        var again = Hide(orchestrator, "plex", "c2");

        Assert.Single(again.Commands.OfType<StopApp>());
        Assert.Empty(again.Commands.OfType<ApplyPreferenceChange>());
        var exited = orchestrator.Handle(new ProcessExited("plex"));
        var written = Written(orchestrator, exited, "plex");
        AssertOk(written, "c2");
        Assert.DoesNotContain("plex", Ids(written.Snapshot!));
    }

    /// <summary>Ticket 2.12 (BUG-07): the program ends after its failed stop, so the tile is not running and the retry writes with no stop.</summary>
    [Theory]
    [InlineData("plex")]
    [InlineData("moonlight-pc")]
    public void A_program_that_ends_after_a_failed_hide_or_removal_is_not_running_and_the_retry_writes(string appId)
    {
        var orchestrator = Start();
        Background(orchestrator, appId);
        var hide = Hide(orchestrator, appId);
        var stop = Assert.Single(hide.Commands.OfType<StopApp>());
        orchestrator.Handle(new CommandFailed(stop.CmdId, ErrorCode.Unexpected));
        var timeout = hide.Commands.OfType<ScheduleTimer>().Single(timer => timer.Owner == appId);
        orchestrator.Handle(new TimerElapsed(timeout.TimerId));

        var exited = orchestrator.Handle(new ProcessExited(appId));

        Assert.NotNull(exited.Snapshot);
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(exited.Snapshot, appId));
        var again = Hide(orchestrator, appId, "c2");
        Assert.Empty(again.Commands.OfType<StopApp>());
        AssertOk(Written(orchestrator, again, appId), "c2");
    }

    [Fact]
    public void Hide_during_a_close_waits_for_the_same_stop()
    {
        var orchestrator = Start();
        Background(orchestrator, "plex");
        var close = orchestrator.Handle(new CloseApp("plex"));
        var stop = Assert.Single(close.Commands.OfType<StopApp>());

        var hide = Hide(orchestrator, "plex");

        Assert.Empty(hide.Commands);
        Assert.Empty(hide.SettingResults);
        var stopped = orchestrator.Handle(new CommandCompleted(stop.CmdId));
        Assert.Single(stopped.Commands.OfType<ApplyPreferenceChange>());
    }

    [Fact]
    public void Hide_during_a_restart_fails()
    {
        var orchestrator = Start();
        Background(orchestrator, "plex");
        orchestrator.Handle(new RestartApp("plex"));

        var hide = Hide(orchestrator, "plex");

        Assert.Empty(hide.Commands);
        AssertError(hide, "c1", SettingErrorCode.AppCloseFailed, "Plex");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hide_of_a_starting_or_foreground_app_fails_with_no_command(bool attached)
    {
        var orchestrator = Start();
        if (attached)
        {
            Foreground(orchestrator, "netflix");
        }
        else
        {
            orchestrator.Handle(new LaunchApp("netflix"));
        }

        var hide = Hide(orchestrator, "netflix");

        Assert.Empty(hide.Commands);
        AssertError(hide, "c1", SettingErrorCode.AppCloseFailed, "Netflix");
    }

    [Fact]
    public void Hide_of_a_background_app_fails_while_another_app_is_active()
    {
        var orchestrator = Start();
        Background(orchestrator, "plex");
        orchestrator.Handle(new LaunchApp("netflix"));

        AssertError(Hide(orchestrator, "plex"), "c1", SettingErrorCode.AppCloseFailed, "Plex");
    }

    [Fact]
    public void A_second_request_while_waiting_takes_the_place_of_the_first_with_one_stop()
    {
        var orchestrator = Start();
        Background(orchestrator, "plex");
        var first = Hide(orchestrator, "plex", "c1");
        var stop = Assert.Single(first.Commands.OfType<StopApp>());

        var second = Hide(orchestrator, "plex", "c3");

        Assert.Empty(second.Commands);
        var stopped = orchestrator.Handle(new CommandCompleted(stop.CmdId));
        AssertOk(Written(orchestrator, stopped, "plex"), "c3");
    }

    [Fact]
    public void A_second_request_during_the_write_takes_the_place_of_the_first_with_one_write()
    {
        var orchestrator = Start();
        var first = Hide(orchestrator, "netflix", "c1");

        var second = Hide(orchestrator, "netflix", "c3");

        Assert.Empty(second.Commands);
        Assert.Empty(second.SettingResults);
        AssertOk(Written(orchestrator, first, "netflix"), "c3");
    }

    [Fact]
    public void Show_during_the_hide_write_writes_again()
    {
        var orchestrator = Start();
        Hide(orchestrator, "netflix");

        var show = Show(orchestrator, "netflix");

        Assert.Equal(new TileHiddenPreference("netflix", false), Assert.Single(show.Commands.OfType<ApplyPreferenceChange>()).Change);
    }

    [Fact]
    public void Show_cancels_a_hide_that_waits_for_the_stop()
    {
        var orchestrator = Start();
        Background(orchestrator, "plex");
        var hide = Hide(orchestrator, "plex");
        var stop = Assert.Single(hide.Commands.OfType<StopApp>());

        AssertOk(Show(orchestrator, "plex"), "c2");

        var stopped = orchestrator.Handle(new CommandCompleted(stop.CmdId));
        Assert.Empty(stopped.Commands.OfType<ApplyPreferenceChange>());
        Assert.Empty(stopped.SettingResults);
    }

    [Theory]
    [InlineData("netflix", false)]
    [InlineData("plex", true)]
    public void A_value_that_is_already_so_is_ok_without_a_write(string appId, bool hidden)
    {
        var orchestrator = Start(Config("plex"));

        var result = orchestrator.Handle(new ChangeSetting("c1", new SetTileHidden(appId, hidden)));

        Assert.Empty(result.Commands);
        AssertOk(result, "c1");
    }

    [Fact]
    public void A_failed_write_keeps_the_tile()
    {
        var orchestrator = Start();

        var failed = WriteFailed(orchestrator, Hide(orchestrator, "netflix"));

        AssertError(failed, "c1", SettingErrorCode.PreferencesWriteFailed);
        Assert.Null(failed.Snapshot);
        Assert.Null(failed.Settings);
        Assert.Single(orchestrator.Handle(new LaunchApp("netflix")).Commands.OfType<StartApp>());
    }

    [Fact]
    public void An_unknown_tile_gives_an_error()
    {
        var result = Hide(Start(), "gog");

        Assert.Empty(result.Commands);
        AssertError(result, "c1", SettingErrorCode.UnknownTile);
    }

    [Fact]
    public void On_the_config_error_screen_a_change_gives_a_write_error_and_no_command()
    {
        var orchestrator = new CoreOrchestrator(Config(), new FakeTimeProvider(T0), configErrors: [new ConfigError("apps.json", "$", "bad")]);
        Assert.Null(orchestrator.Handle(new OrchestratorStarted()).Settings);

        var result = Hide(orchestrator, "netflix");

        Assert.Empty(result.Commands);
        AssertError(result, "c1", SettingErrorCode.PreferencesWriteFailed);
    }

    [Fact]
    public void Hide_of_an_unavailable_tile_leaves_it_not_running()
    {
        var orchestrator = new CoreOrchestrator(Config(), new FakeTimeProvider(T0), hostedTypes: new HashSet<AppType> { AppType.Web });
        orchestrator.Handle(new OrchestratorStarted());
        orchestrator.Handle(new LaunchApp("plex"));

        var written = Written(orchestrator, Hide(orchestrator, "plex"), "plex");

        AssertOk(written, "c1");
        var shown = Written(orchestrator, Show(orchestrator, "plex"));
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(shown.Snapshot!, "plex"));
    }

    // ── A hidden tile does not start ──────────────────────────────────────────

    [Fact]
    public void A_hidden_tile_gets_no_probe_and_gets_one_when_it_is_shown()
    {
        var orchestrator = new CoreOrchestrator(Config("plex"), new FakeTimeProvider(T0));
        var started = orchestrator.Handle(new OrchestratorStarted());
        Assert.DoesNotContain("plex", started.Commands.OfType<ProbeExisting>().Select(probe => probe.AppId));

        var shown = Written(orchestrator, Show(orchestrator, "plex"));

        Assert.Equal("plex", Assert.Single(shown.Commands.OfType<ProbeExisting>()).AppId);
        var hiddenAgain = Written(orchestrator, Hide(orchestrator, "plex", "c3"), "plex");
        Assert.Empty(hiddenAgain.Commands);
        Assert.Empty(Written(orchestrator, Show(orchestrator, "plex", "c4")).Commands);
    }

    [Fact]
    public void A_launch_of_a_hidden_tile_or_of_one_being_hidden_is_ignored()
    {
        var orchestrator = Start(Config("plex"));

        var hidden = orchestrator.Handle(new LaunchApp("plex"));
        Hide(orchestrator, "netflix");
        var hiding = orchestrator.Handle(new LaunchApp("netflix"));

        Assert.All([hidden, hiding], result =>
        {
            Assert.Empty(result.Commands);
            Assert.Equal("LaunchApp", result.IgnoredIntent!.Intent);
        });
    }

    // ── DW-590 ────────────────────────────────────────────────────────────────

    [Fact]
    public void The_start_values_go_with_each_change_until_a_write_succeeds()
    {
        var initial = new InitializePreferences(Named);
        var orchestrator = Start(Config() with { InitialPreferences = initial });
        var readiness = orchestrator.Handle(new ReadinessReported());
        WriteFailed(orchestrator, readiness);

        var first = Hide(orchestrator, "netflix");
        Assert.Equal(Named, Assert.Single(first.Commands.OfType<ApplyPreferenceChange>()).Initial);
        WriteFailed(orchestrator, first);

        var second = Hide(orchestrator, "netflix");
        Assert.Equal(Named, Assert.Single(second.Commands.OfType<ApplyPreferenceChange>()).Initial);
        Written(orchestrator, second, "netflix");

        var third = Show(orchestrator, "netflix");
        Assert.Null(Assert.Single(third.Commands.OfType<ApplyPreferenceChange>()).Initial);
        Assert.Empty(orchestrator.Handle(new ReadinessReported()).Commands);
    }

    // ── The order of a tab (ticket 1.6) ───────────────────────────────────────

    private static OrchestratorResult Order(CoreOrchestrator orchestrator, string changeId, AppCategory category, params string[] appIds) =>
        orchestrator.Handle(new ChangeSetting(changeId, new SetTileOrder(category, appIds)));

    private static Preferences VideoOrder(params string[] appIds) =>
        Named with { Order = new Dictionary<AppCategory, IReadOnlyList<string>> { [AppCategory.Video] = appIds } };

    private static OrchestratorResult Stored(CoreOrchestrator orchestrator, OrchestratorResult step, Preferences preferences) =>
        orchestrator.Handle(new PreferencesChanged(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()).CmdId, preferences));

    private static string[] TabOf(IEnumerable<(string AppId, AppCategory Category)> tiles, AppCategory tab) =>
        [.. tiles.Where(tile => tile.Category == tab).Select(tile => tile.AppId)];

    private static string[] Video(ShellSnapshot snapshot) => TabOf(snapshot.Apps.Select(app => (app.AppId, app.Category)), AppCategory.Video);

    private static string[] Video(ShellSettings settings) => TabOf(settings.Tiles.Select(tile => (tile.AppId, tile.Category)), AppCategory.Video);

    private static void AssertOrderWrite(OrchestratorResult result, params string[] appIds)
    {
        var write = Assert.IsType<ApplyPreferenceChange>(Assert.Single(result.Commands));
        var change = Assert.IsType<TileOrderPreference>(write.Change);
        Assert.Equal(AppCategory.Video, change.Category);
        Assert.Equal(appIds, change.AppIds);
    }

    [Fact]
    public void A_new_order_writes_first_and_reaches_the_screens_after_the_write()
    {
        var orchestrator = Start();

        var order = Order(orchestrator, "c1", AppCategory.Video, "plex", "netflix");

        AssertOrderWrite(order, "plex", "netflix");
        Assert.Null(order.Snapshot);
        Assert.Null(order.Settings);
        Assert.Empty(order.SettingResults);

        var written = Stored(orchestrator, order, VideoOrder("plex", "netflix"));

        Assert.Empty(written.Commands);
        Assert.Equal(["plex", "netflix"], Video(written.Snapshot!));
        Assert.Equal(["plex", "netflix"], Video(written.Settings!));
        AssertOk(written, "c1");
    }

    [Fact]
    public void A_failed_write_of_the_order_keeps_the_old_one()
    {
        var orchestrator = Start();

        var failed = WriteFailed(orchestrator, Order(orchestrator, "c1", AppCategory.Video, "plex", "netflix"));

        AssertError(failed, "c1", SettingErrorCode.PreferencesWriteFailed);
        Assert.Null(failed.Snapshot);
        Assert.Null(failed.Settings);
        // The old order is still the value: a request for it needs no write.
        AssertOk(Order(orchestrator, "c2", AppCategory.Video, "netflix", "plex"), "c2");
    }

    [Fact]
    public void The_order_that_is_already_so_is_ok_without_a_write()
    {
        var orchestrator = Start(Config() with { Preferences = VideoOrder("plex", "netflix") });

        var result = Order(orchestrator, "c1", AppCategory.Video, "plex", "netflix");

        Assert.Empty(result.Commands);
        AssertOk(result, "c1");
    }

    [Fact]
    public void While_a_write_of_the_tab_runs_each_request_writes_and_gets_its_own_answer()
    {
        var orchestrator = Start();
        var first = Order(orchestrator, "c1", AppCategory.Video, "plex", "netflix");

        var back = Order(orchestrator, "c2", AppCategory.Video, "netflix", "plex");

        // The value on disk is still netflix first, but the write on the way would change it.
        AssertOrderWrite(back, "netflix", "plex");
        Assert.Empty(back.SettingResults);
        AssertOk(Stored(orchestrator, first, VideoOrder("plex", "netflix")), "c1");
        var last = Stored(orchestrator, back, VideoOrder("netflix", "plex"));
        AssertOk(last, "c2");
        Assert.Equal(["netflix", "plex"], Video(last.Snapshot!));
    }

    [Fact]
    public void A_write_of_another_tab_does_not_force_a_write()
    {
        var orchestrator = Start();
        Order(orchestrator, "c1", AppCategory.Game, "moonlight", "moonlight-pc");

        var result = Order(orchestrator, "c2", AppCategory.Video, "netflix", "plex");

        Assert.Empty(result.Commands);
        AssertOk(result, "c2");
    }

    [Fact]
    public void A_hide_and_a_new_order_that_wait_together_each_get_their_own_answer()
    {
        var orchestrator = Start();
        var hide = Hide(orchestrator, "netflix");
        var order = Order(orchestrator, "c2", AppCategory.Video, "plex", "netflix");

        AssertOrderWrite(order, "plex", "netflix");
        AssertOk(Written(orchestrator, hide, "netflix"), "c1");
        AssertError(WriteFailed(orchestrator, order), "c2", SettingErrorCode.PreferencesWriteFailed);
    }

    [Theory]
    [InlineData("plex")]
    [InlineData("")]
    [InlineData("plex plex")]
    [InlineData("plex netflix plex")]
    [InlineData("plex null")]
    [InlineData("plex gog")]
    [InlineData("plex moonlight")]
    [InlineData("plex netflix moonlight")]
    public void A_list_that_is_not_the_whole_tab_is_refused_without_a_write(string list)
    {
        var orchestrator = Start();
        // "null" stands for a null element, which the bridge lets through.
        string[] appIds = [.. list.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(id => id == "null" ? null! : id)];

        var result = Order(orchestrator, "c1", AppCategory.Video, appIds);

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
        Assert.Null(result.Settings);
        AssertError(result, "c1", SettingErrorCode.UnknownTile);
    }

    [Fact]
    public void A_list_without_the_hidden_tile_of_the_tab_is_refused_and_one_with_it_writes()
    {
        var orchestrator = Start(Config("plex"));

        AssertError(Order(orchestrator, "c1", AppCategory.Video, "netflix"), "c1", SettingErrorCode.UnknownTile);
        AssertOrderWrite(Order(orchestrator, "c2", AppCategory.Video, "plex", "netflix"), "plex", "netflix");
    }

    [Fact]
    public void An_edit_of_the_order_on_disk_gives_a_new_snapshot_and_new_settings()
    {
        var orchestrator = Start();

        var result = orchestrator.Handle(new PreferencesChanged(99, VideoOrder("plex", "netflix")));

        Assert.Equal(["plex", "netflix"], Video(result.Snapshot!));
        Assert.Equal(["plex", "netflix"], Video(result.Settings!));
        Assert.Empty(result.SettingResults);
    }

    [Fact]
    public void A_list_on_disk_that_changes_no_place_gives_nothing_new()
    {
        var orchestrator = Start();

        var result = orchestrator.Handle(new PreferencesChanged(99, VideoOrder("gone", "netflix")));

        Assert.Null(result.Snapshot);
        Assert.Null(result.Settings);
    }

    [Fact]
    public void The_start_values_go_with_a_change_of_the_order()
    {
        var orchestrator = Start(Config() with { InitialPreferences = new InitializePreferences(Named) });
        WriteFailed(orchestrator, orchestrator.Handle(new ReadinessReported()));

        var order = Order(orchestrator, "c1", AppCategory.Video, "plex", "netflix");

        Assert.Equal(Named, Assert.Single(order.Commands.OfType<ApplyPreferenceChange>()).Initial);
    }

    // ── AD-25, the proof that a change needs no restart ───────────────────────

    [Fact]
    public void No_setting_change_ends_a_process_or_changes_a_window()
    {
        var samples = new SettingChange[]
        {
            new SetTileHidden("netflix", true),
            new SetTileOrder(AppCategory.Video, ["plex", "netflix"]),
            new SetLanguageChoice(UiLanguage.En),
            new SetStartWithWindows(true),
            new AddWebsite("https://kino.example", "Kino", AppCategory.Video),
            new SetWebsiteUrl("netflix", "https://kino.example"),
            new SetTileCategory("netflix", AppCategory.Audio),
            new RemoveTile("netflix"),
            new AddProgram("k"),
            new SetProgram("plex", "k"),
            new SetMoonlightProgram("k"),
            new ResetRemote(),
            new PinGame("host-00000000-0000-4000-8000-000000000001", 1),
            new UnpinGame("game-0a1b2c3d"),
        };
        var declared = typeof(SettingChange).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(attribute => attribute.DerivedType);
        Assert.Equal(declared, samples.Select(sample => sample.GetType()));

        foreach (var sample in samples)
        {
            var result = Start().Handle(new ChangeSetting("c1", sample));

            // A write of the choices or of the trigger of the task, and nothing that touches a process or a window.
            Assert.All(result.Commands, command => Assert.True(command is ApplyPreferenceChange or SetAutostart, command.GetType().Name));
        }
    }
}
