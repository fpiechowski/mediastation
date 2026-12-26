using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 2.10: the <c>elevated</c> fact of a program in <c>preferences.json</c> and on the settings screens (E02-REQ-20; AD-26, UX-22).</summary>
public sealed class OrchestratorElevatedTests
{
    private const string Own = "program-0000abcd";
    private const string Exe = @"C:\Program Files\Kodi\kodi.exe";

    private sealed class Lookup : IForegroundLookup
    {
        public long ShellHwnd => 0x1111;

        public long OskHwnd => 0x7777;
    }

    /// <summary>An Orchestrator with a <c>preferences.json</c> in memory: the answer to a write is the file after the change, as the store gives it.</summary>
    private sealed class Run
    {
        private readonly FakeTimeProvider _time = new(T0);
        private int _windows;

        public Run(JsonObject? tiles = null, bool ready = true)
        {
            File = new JsonObject
            {
                ["language"] = "pl",
                ["userName"] = "Eliza",
                ["wizard"] = new JsonObject { ["state"] = "done" },
                ["ownApps"] = new JsonArray(new JsonObject
                {
                    ["id"] = Own,
                    ["type"] = "native",
                    ["category"] = "video",
                    ["title"] = "Kodi",
                    ["program"] = new JsonObject { ["exe"] = Exe, ["args"] = new JsonArray() },
                }),
            };
            if (tiles is not null)
            {
                File["tiles"] = tiles;
            }

            var preferences = PreferencesReader.Read(File, hasTechnicalFile: true).Preferences!;
            var registry = AppRegistry.Compose(
                new AppsConfig([
                    new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
                    new NativeApp("plex", AppCategory.Video, "Plex", "plex.png", @"C:\Apps\Plex\Plex.exe"),
                ]),
                preferences.OwnApps).Registry;
            Orchestrator = new CoreOrchestrator(
                new LoadedConfig(registry, new InputConfig([], []), new Settings()) { Preferences = preferences },
                _time,
                new Lookup(),
                windowsLanguage: "pl-PL");
            Handle(new OrchestratorStarted());
            if (ready)
            {
                Handle(new ReadinessReported());
            }
        }

        public CoreOrchestrator Orchestrator { get; }

        public JsonObject File { get; private set; }

        /// <summary>Every write of <c>elevated</c> so far.</summary>
        public List<ApplyPreferenceChange> Elevated { get; } = [];

        public OrchestratorResult Handle(IOrchestratorMessage message)
        {
            var result = Orchestrator.Handle(message);
            Elevated.AddRange(result.Commands.OfType<ApplyPreferenceChange>().Where(write => write.Change is TileElevatedPreference));
            return result;
        }

        public OrchestratorResult Change(SettingChange change, string changeId = "s1") => Handle(new ChangeSetting(changeId, change));

        /// <summary>A start of the tile; its window comes with <see cref="Window"/>.</summary>
        public StartApp Launch(string appId) => Assert.Single(Handle(new LaunchApp(appId)).Commands.OfType<StartApp>());

        /// <summary>A window fact of the process 500 of the tile; each call gives the same process.</summary>
        public OrchestratorResult Window(string appId, bool? elevated, bool adopted = false) =>
            Handle(new AppWindowAttached(appId, 9000 + _windows++, 500, adopted, elevated));

        /// <summary>The settings as the Shell gets them now.</summary>
        public ShellSettings Settings() => Handle(new ClockFormatChanged(ClockFormat.H12)).Settings ?? Handle(new ClockFormatChanged(ClockFormat.H24)).Settings!;

        public bool SettingsElevated(string appId) => Settings().Tiles.Single(tile => tile.AppId == appId).Elevated;

        /// <summary>The answer of the store to <paramref name="write"/>.</summary>
        public OrchestratorResult Stored(ApplyPreferenceChange write)
        {
            File = SettingsReducer.Apply(File, write.Change);
            return Handle(new PreferencesChanged(write.CmdId, PreferencesReader.Read(File, hasTechnicalFile: true).Preferences!));
        }

        /// <summary>The answer of the store to the one write of <paramref name="step"/>.</summary>
        public OrchestratorResult Stored(OrchestratorResult step) => Stored(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()));

        public OrchestratorResult Failed(ApplyPreferenceChange write) => Handle(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));

        /// <summary>The list of programs with VLC, so that <c>setProgram</c> has a key.</summary>
        public void ReadPrograms()
        {
            var read = Assert.Single(Handle(new RequestPrograms()).Commands.OfType<ReadPrograms>());
            Handle(new ProgramsRead(read.CmdId) { Programs = [new ProgramEntry("v", "VLC", @"C:\Apps\VLC\vlc.exe", [], null), new ProgramEntry("k", "Kodi", Exe, [], null)] });
        }

        public void Elapse(ScheduleTimer timer)
        {
            _time.Advance(timer.Due - _time.GetUtcNow());
            Handle(new TimerElapsed(timer.TimerId));
        }
    }

    private static JsonObject Tiles(string appId, bool elevated = true) => new() { [appId] = new JsonObject { ["elevated"] = elevated } };

    private static bool InFile(Run run, string appId) => run.File["tiles"]?[appId]?["elevated"] is not null;

    [Fact]
    public void A_program_with_administrator_rights_is_written_and_the_settings_follow_without_a_restart()
    {
        var run = new Run();
        run.Launch(Own);

        var attached = run.Window(Own, true);

        var write = Assert.Single(run.Elevated);
        Assert.Contains(write, attached.Commands);
        Assert.Equal(new TileElevatedPreference(Own, true), write.Change);
        Assert.Null(attached.Settings);

        var stored = run.Stored(write);

        Assert.True(stored.Settings!.Tiles.Single(tile => tile.AppId == Own).Elevated);
        Assert.Null(stored.Snapshot);
        Assert.Empty(stored.SettingResults);
        Assert.Empty(stored.Commands);
        Assert.True(InFile(run, Own));
    }

    [Fact]
    public void A_tile_of_apps_json_is_warned_too()
    {
        var run = new Run();
        run.Launch("plex");

        run.Window("plex", true);
        run.Stored(Assert.Single(run.Elevated));

        Assert.True(run.SettingsElevated("plex"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void A_fact_that_the_file_holds_already_is_not_written(bool? elevated)
    {
        var run = new Run();
        run.Launch(Own);

        run.Window(Own, elevated);

        Assert.Empty(run.Elevated);
        Assert.False(run.SettingsElevated(Own));
    }

    [Fact]
    public void An_adoption_waits_for_the_readiness_and_writes_once_on_a_difference()
    {
        var run = new Run(ready: false);

        run.Window(Own, true, adopted: true);
        run.Window(Own, true, adopted: true);
        Assert.Empty(run.Elevated);

        run.Handle(new ReadinessReported());

        // The readiness itself writes: a host may send no second fact.
        Assert.Equal(new TileElevatedPreference(Own, true), Assert.Single(run.Elevated).Change);
        run.Window(Own, true, adopted: true);
        Assert.Single(run.Elevated);
    }

    [Fact]
    public void An_adoption_with_the_value_of_the_file_writes_nothing()
    {
        var run = new Run(Tiles(Own));

        run.Window(Own, true, adopted: true);

        Assert.Empty(run.Elevated);
    }

    [Fact]
    public void Without_readiness_nothing_is_written()
    {
        var run = new Run(ready: false);
        run.Launch(Own);

        run.Window(Own, true);
        run.Handle(new ProcessExited(Own, 0));

        Assert.Empty(run.Elevated);
    }

    // The start values of the startup table go with every write until one succeeds (DW-590).
    [Fact]
    public void A_write_before_the_first_success_takes_the_start_values_with_it()
    {
        var start = new Preferences(UiLanguage.Pl, "Eliza", new WizardPreference(WizardState.Done, null));
        var orchestrator = new CoreOrchestrator(
            new LoadedConfig(new AppsConfig([new NativeApp("plex", AppCategory.Video, "Plex", "plex.png", @"C:\Apps\Plex\Plex.exe")]), new InputConfig([], []), new Settings())
            {
                Preferences = start,
                InitialPreferences = new InitializePreferences(start),
            },
            new FakeTimeProvider(T0),
            new Lookup(),
            windowsLanguage: "pl-PL");
        orchestrator.Handle(new OrchestratorStarted());
        orchestrator.Handle(new ReadinessReported());

        var attached = orchestrator.Handle(new AppWindowAttached("plex", 1, 500, Adopted: true, true));

        Assert.Equal(start, Assert.Single(attached.Commands.OfType<ApplyPreferenceChange>()).Initial);
    }

    [Fact]
    public void A_second_window_of_the_run_can_raise_the_value()
    {
        var run = new Run();
        run.Launch(Own);
        run.Window(Own, false);

        run.Window(Own, true);

        Assert.Equal(new TileElevatedPreference(Own, true), Assert.Single(run.Elevated).Change);
    }

    // A probe reports the same window again, so the handle of the second fact is the one of the first.
    [Fact]
    public void A_repeated_fact_of_the_same_window_can_raise_the_value()
    {
        var run = new Run();
        run.Launch(Own);
        run.Handle(new AppWindowAttached(Own, 9000, 500, false, null));

        run.Handle(new AppWindowAttached(Own, 9000, 500, false, true));

        Assert.Equal(new TileElevatedPreference(Own, true), Assert.Single(run.Elevated).Change);
    }

    // The Orchestrator does not take these windows, so it does not take their value either.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_fact_of_another_process_changes_nothing(bool stored)
    {
        var run = new Run(stored ? Tiles(Own) : null);
        run.Launch(Own);
        run.Window(Own, stored);

        run.Handle(new AppWindowAttached(Own, 9100, 501, false, !stored));

        Assert.Empty(run.Elevated);
        Assert.Equal(stored, run.SettingsElevated(Own));
    }

    [Fact]
    public void A_fact_after_a_failed_start_changes_nothing()
    {
        var run = new Run();
        var start = run.Launch(Own);
        run.Handle(new CommandFailed(start.CmdId, ErrorCode.WindowNotFound));

        run.Window(Own, true);

        Assert.Empty(run.Elevated);
    }

    [Fact]
    public void A_fact_during_the_stop_changes_nothing()
    {
        var run = new Run();
        run.Launch(Own);
        run.Window(Own, false);
        run.Handle(new Contracts.Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        Assert.Single(run.Handle(new RestartApp(Own)).Commands.OfType<StopApp>());

        run.Window(Own, true);

        Assert.Empty(run.Elevated);
    }

    [Fact]
    public void A_second_window_without_a_value_changes_nothing()
    {
        var run = new Run();
        run.Launch(Own);
        run.Window(Own, true);
        run.Stored(Assert.Single(run.Elevated));

        run.Window(Own, null);

        Assert.Single(run.Elevated);
        Assert.True(run.SettingsElevated(Own));
    }

    // A fact that comes while the write of the fact runs waits for it: the value on disk is not yet known.
    [Fact]
    public void A_fact_during_the_write_of_the_fact_waits_for_it()
    {
        var run = new Run(Tiles(Own));
        run.Launch(Own);
        run.Window(Own, false);
        var clear = Assert.Single(run.Elevated);
        Assert.Equal(new TileElevatedPreference(Own, false), clear.Change);

        run.Window(Own, true);
        Assert.Single(run.Elevated);

        run.Stored(clear);

        Assert.Equal(new TileElevatedPreference(Own, true), run.Elevated[^1].Change);
        Assert.Equal(2, run.Elevated.Count);
    }

    [Fact]
    public void After_a_restart_the_stored_value_warns_without_a_start()
    {
        var run = new Run(Tiles(Own));

        Assert.True(run.SettingsElevated(Own));
        Assert.Empty(run.Elevated);
    }

    [Fact]
    public void A_run_without_administrator_rights_removes_the_field_and_the_warning()
    {
        var run = new Run(Tiles(Own));
        run.Launch(Own);

        run.Window(Own, false);
        run.Stored(Assert.Single(run.Elevated));

        Assert.False(InFile(run, Own));
        Assert.False(run.SettingsElevated(Own));
    }

    [Fact]
    public void A_new_program_removes_the_value_in_its_one_write()
    {
        var run = new Run(Tiles(Own));
        run.ReadPrograms();

        var step = run.Change(new SetProgram(Own, "v"));
        var stored = run.Stored(step);

        Assert.False(InFile(run, Own));
        Assert.False(stored.Settings!.Tiles.Single(tile => tile.AppId == Own).Elevated);
        Assert.Empty(run.Elevated);
    }

    [Fact]
    public void A_failed_write_of_a_new_program_keeps_the_old_program_and_its_value()
    {
        var run = new Run(Tiles(Own));
        run.ReadPrograms();

        var step = run.Change(new SetProgram(Own, "v"));
        run.Failed(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()));

        Assert.True(run.SettingsElevated(Own));
        Assert.Empty(run.Elevated);
    }

    [Fact]
    public void The_program_that_the_tile_has_keeps_the_warning()
    {
        var run = new Run(Tiles(Own));
        run.ReadPrograms();

        var result = run.Change(new SetProgram(Own, "k"));

        Assert.Empty(result.Commands);
        Assert.True(Assert.Single(result.SettingResults).Ok);
        Assert.True(run.SettingsElevated(Own));
    }

    [Fact]
    public void A_window_of_the_old_program_does_not_set_the_value_again_until_the_next_start()
    {
        var run = new Run();
        run.ReadPrograms();
        run.Launch(Own);
        run.Window(Own, false);
        run.Stored(run.Change(new SetProgram(Own, "v")));

        run.Window(Own, true);
        Assert.Empty(run.Elevated);

        run.Handle(new ProcessExited(Own, 0));
        run.Launch(Own);
        run.Window(Own, true);

        Assert.Equal(new TileElevatedPreference(Own, true), Assert.Single(run.Elevated).Change);
    }

    // The old program has no window yet when the tile gets the new one: it still starts, or its start timed out.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_first_window_of_the_old_program_after_the_change_does_not_set_the_value(bool timedOut)
    {
        var run = new Run();
        run.ReadPrograms();
        var launch = run.Handle(new LaunchApp(Own));
        if (timedOut)
        {
            run.Elapse(Assert.Single(launch.Commands.OfType<ScheduleTimer>()));
        }

        run.Stored(run.Change(new SetProgram(Own, "v")));
        run.Window(Own, true);

        Assert.Empty(run.Elevated);
        Assert.False(run.SettingsElevated(Own));
    }

    [Fact]
    public void A_restart_of_the_tile_reads_the_new_program_again()
    {
        var run = new Run();
        run.ReadPrograms();
        run.Launch(Own);
        run.Window(Own, false);
        run.Stored(run.Change(new SetProgram(Own, "v")));

        run.Handle(new Contracts.Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        var stop = Assert.Single(run.Handle(new RestartApp(Own)).Commands.OfType<StopApp>());
        Assert.Contains(run.Handle(new CommandCompleted(stop.CmdId)).Commands, command => command is StartApp);
        run.Window(Own, true);

        Assert.Equal(new TileElevatedPreference(Own, true), Assert.Single(run.Elevated).Change);
    }

    [Fact]
    public void A_fact_during_the_write_of_a_new_program_goes_with_the_old_program()
    {
        var run = new Run();
        run.ReadPrograms();
        run.Launch(Own);
        run.Window(Own, false);
        var step = run.Change(new SetProgram(Own, "v"));

        run.Window(Own, true);
        Assert.Empty(run.Elevated);
        run.Stored(step);

        Assert.Empty(run.Elevated);
        Assert.False(run.SettingsElevated(Own));
    }

    [Fact]
    public void A_fact_during_a_failed_write_of_a_new_program_is_written()
    {
        var run = new Run();
        run.ReadPrograms();
        run.Launch(Own);
        run.Window(Own, false);
        var step = run.Change(new SetProgram(Own, "v"));
        run.Window(Own, true);

        var failed = run.Failed(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()));

        Assert.False(Assert.Single(failed.SettingResults).Ok);
        Assert.Equal(new TileElevatedPreference(Own, true), Assert.Single(run.Elevated).Change);
        Assert.Contains(run.Elevated[0], failed.Commands);
    }

    [Fact]
    public void A_removed_tile_takes_its_whole_entry_away()
    {
        var run = new Run(Tiles(Own));

        run.Stored(run.Change(new RemoveTile(Own)));

        Assert.Null(run.File["tiles"]![Own]);
        Assert.Empty(run.Elevated);
    }

    [Fact]
    public void A_fact_during_the_removal_of_the_tile_writes_nothing()
    {
        var run = new Run();
        var step = run.Change(new RemoveTile(Own));

        run.Window(Own, true, adopted: true);
        Assert.Empty(run.Elevated);
        run.Stored(step);

        Assert.Empty(run.Elevated);
        Assert.Null(run.File["tiles"]?[Own]);
    }

    [Fact]
    public void A_fact_during_a_failed_removal_of_the_tile_is_written()
    {
        var run = new Run();
        var step = run.Change(new RemoveTile(Own));
        run.Window(Own, true, adopted: true);

        run.Failed(Assert.Single(step.Commands.OfType<ApplyPreferenceChange>()));

        Assert.Equal(new TileElevatedPreference(Own, true), Assert.Single(run.Elevated).Change);
    }

    [Fact]
    public void A_failed_write_keeps_the_old_value_with_no_answer_and_no_second_try_until_the_next_run()
    {
        var run = new Run();
        run.Launch(Own);
        run.Window(Own, true);

        var failed = run.Failed(Assert.Single(run.Elevated));

        Assert.Empty(failed.Commands);
        Assert.Empty(failed.SettingResults);
        Assert.Null(failed.Settings);
        run.Window(Own, true);
        Assert.Single(run.Elevated);
        Assert.False(run.SettingsElevated(Own));

        run.Handle(new ProcessExited(Own, 0));
        run.Launch(Own);
        run.Window(Own, true);

        Assert.Equal(2, run.Elevated.Count);
    }

    // A locked file fails only after some tries, so the program can end and start again before the answer comes.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_write_of_the_last_run_that_fails_late_does_not_silence_the_new_run(bool windowFirst)
    {
        var run = new Run();
        run.Launch(Own);
        run.Window(Own, true);
        var old = Assert.Single(run.Elevated);
        run.Handle(new ProcessExited(Own, 0));
        run.Launch(Own);

        if (windowFirst)
        {
            run.Window(Own, true);
            Assert.Single(run.Elevated);
            run.Failed(old);
        }
        else
        {
            run.Failed(old);
            run.Window(Own, true);
        }

        Assert.Equal(2, run.Elevated.Count);
        Assert.Equal(new TileElevatedPreference(Own, true), run.Elevated[^1].Change);
    }

    [Fact]
    public void A_late_window_of_a_timed_out_start_is_a_fact_too()
    {
        var run = new Run();
        var launch = run.Handle(new LaunchApp(Own));
        run.Elapse(Assert.Single(launch.Commands.OfType<ScheduleTimer>()));

        run.Window(Own, true);

        Assert.Equal(new TileElevatedPreference(Own, true), Assert.Single(run.Elevated).Change);
    }

    [Fact]
    public void An_entry_of_an_unknown_tile_does_no_harm()
    {
        var run = new Run(Tiles("program-ffffffff"));

        var tiles = run.Settings().Tiles;

        Assert.Equal(["netflix", "plex", Own], tiles.Select(tile => tile.AppId));
        Assert.All(tiles, tile => Assert.False(tile.Elevated));
        Assert.Empty(run.Elevated);
    }

    [Fact]
    public void Only_a_program_tile_warns()
    {
        var run = new Run(Tiles("netflix"));
        run.Launch("netflix");
        run.Window("netflix", true);

        Assert.False(run.SettingsElevated("netflix"));
        Assert.Empty(run.Elevated);
    }
}
