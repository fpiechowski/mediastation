using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using ActionMessage = MediaStation.Core.Contracts.Action;

namespace MediaStation.Core.Tests;

/// <summary>
/// The Moonlight program in the Orchestrator (AD-29): a missing, outdated and unknown program, the choice of the user, "Refresh the list", the website of
/// Moonlight and a start of its window that failed. All names, paths and ids are made up.
/// </summary>
public class OrchestratorMoonlightProgramTests
{
    private const string A = "host-00000000-0000-4000-8000-000000000001";
    private const string B = "host-00000000-0000-4000-8000-000000000002";
    private const string WholeApp = "moonlight-app";
    private const string Link = "moonlight-link";
    private const string Exe = @"C:\Test\Moonlight Game Streaming\Moonlight.exe";
    private const string Other = @"C:\Test\Portable\Moonlight.exe";

    private static readonly ViewChanged Section = new(ShellView.MoonlightSection);
    private static readonly ViewChanged GameTab = new(ShellView.Home, AppCategory.Game);

    private readonly FakeTimeProvider _time = new(T0);
    private CoreOrchestrator _orchestrator = null!;
    private Preferences _preferences = null!;
    private long _storeRead;
    private long _programRead;
    private bool _searching;
    private ShellSnapshot _snapshot = null!;
    private ShellMoonlight? _moonlight;

    [Fact]
    public void Moonlight_that_was_never_here_shows_no_computer_and_no_tile_of_the_whole_application()
    {
        Start(program: Read(MoonlightProgramState.Missing));

        Assert.Equal(["netflix"], _snapshot.Apps.Select(app => app.AppId));
        Assert.Equal(MoonlightProgramState.Missing, _moonlight!.Program!.State);
    }

    [Fact]
    public void An_entry_of_apps_json_stays_unavailable_although_Moonlight_was_never_here()
    {
        Start(program: Read(MoonlightProgramState.Missing), builtIn: false);

        var tile = Tile(WholeApp);
        Assert.Equal((AppLifecycleState.Unavailable, UnavailableReason.MoonlightMissing), (tile.State, tile.UnavailableReason));
    }

    [Fact]
    public void A_start_with_a_missing_program_reads_no_store_and_asks_no_computer()
    {
        var started = Start(program: Read(MoonlightProgramState.Missing), seen: true);

        Assert.Single(started.Commands.OfType<FindMoonlightProgram>());
        Assert.DoesNotContain(started.Commands, command => command is ReadMoonlightStore);
        Assert.DoesNotContain(View(GameTab).Commands, command => command is AskMoonlightComputers);
    }

    [Fact]
    public void A_program_that_disappears_takes_the_computers_and_the_whole_application_with_it()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Stored(Computer(A));
        View(GameTab);

        var gone = Found(Read(MoonlightProgramState.Missing));

        Assert.All([Tile(WholeApp), Tile(A)], tile =>
            Assert.Equal((AppLifecycleState.Unavailable, UnavailableReason.MoonlightMissing), (tile.State, tile.UnavailableReason)));
        Assert.Contains(gone.Commands, command => command is UseMoonlightProgram { Exe: null });
        Assert.Contains(gone.Commands, command => command is CancelTimer { TimerId: MoonlightPolicy.TimerId });
        var ok = Step(new LaunchApp(WholeApp));
        Assert.DoesNotContain(ok.Commands, command => command is StartApp);
    }

    [Fact]
    public void A_program_that_comes_back_gives_the_tiles_back_and_reads_the_store()
    {
        Start(program: Read(MoonlightProgramState.Missing), seen: true);

        var back = Found(Read(MoonlightProgramState.Found, Exe));

        Assert.Equal(AppLifecycleState.NotRunning, Tile(WholeApp).State);
        Assert.Contains(back.Commands, command => command is ReadMoonlightStore);
        Assert.Equal(Exe, Assert.Single(back.Commands.OfType<UseMoonlightProgram>()).Exe);
    }

    [Fact]
    public void A_running_window_stays_when_its_program_disappears()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Step(new OpenMoonlight());
        Step(new AppWindowAttached(WholeApp, 0x22, 4322, Adopted: false));

        Found(Read(MoonlightProgramState.Missing));

        Assert.Equal(AppLifecycleState.Foreground, Tile(WholeApp).State);
    }

    // Tickets 2.12 and 3.8 together (merge of master): a client that survived its stop may still run, also when it never had a window.
    [Fact]
    public void The_tile_of_a_client_that_survived_its_stop_stays_until_the_process_ends()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        LeaveASurvivor();

        Found(Read(MoonlightProgramState.Missing));
        Assert.Equal(AppLifecycleState.Failed, Tile(WholeApp).State);

        Step(new ProcessExited(WholeApp));
        Assert.Equal(AppLifecycleState.Unavailable, Tile(WholeApp).State);
    }

    [Fact]
    public void The_store_is_read_after_the_late_end_of_a_client_that_survived_its_stop()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Stored();

        var survived = LeaveASurvivor();
        var exited = Step(new ProcessExited(WholeApp));

        Assert.DoesNotContain(survived.Commands, command => command is ReadMoonlightStore);
        Assert.Single(exited.Commands.OfType<ReadMoonlightStore>());
    }

    // The first search came late: the window opened from a file that the search does not take for Moonlight.
    [Fact]
    public void The_tile_of_a_running_window_stays_although_Moonlight_was_never_here()
    {
        Start(program: null);
        Step(new OpenMoonlight());
        Step(new AppWindowAttached(WholeApp, 0x22, 4322, Adopted: false));

        Found(Read(MoonlightProgramState.Missing));
        Assert.Equal(AppLifecycleState.Foreground, Tile(WholeApp).State);

        Step(new ProcessExited(WholeApp));
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == WholeApp);
    }

    [Fact]
    public void The_start_gives_the_found_program_to_the_hosts_before_the_first_probe()
    {
        var commands = Start(program: Read(MoonlightProgramState.Found, Exe)).Commands.ToList();

        var use = commands.FindIndex(command => command is UseMoonlightProgram { Exe: Exe });
        Assert.True(use >= 0 && use < commands.FindIndex(command => command is ProbeExisting));
    }

    [Fact]
    public void Without_an_answer_of_the_first_search_nothing_is_hidden_and_the_state_is_unknown()
    {
        var started = Start(program: null);

        Assert.Single(started.Commands.OfType<FindMoonlightProgram>());
        Assert.Equal(AppLifecycleState.NotRunning, Tile(WholeApp).State);
        Assert.Null(Assert.IsType<ShellMoonlight>(started.Moonlight).Program);
    }

    [Fact]
    public void A_late_answer_of_the_first_search_changes_the_state()
    {
        Start(program: null);

        var gone = Found(Read(MoonlightProgramState.Missing));

        Assert.Equal(MoonlightProgramState.Missing, _moonlight!.Program!.State);
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == WholeApp);
        // The list of the tiles in the settings changes in the same step.
        Assert.DoesNotContain(gone.Settings!.Tiles, tile => tile.AppId == WholeApp);
        Assert.Contains(Found(Read(MoonlightProgramState.Found, Exe)).Settings!.Tiles, tile => tile.AppId == WholeApp);
    }

    [Fact]
    public void A_check_of_the_availability_searches_the_program_again()
    {
        Start(program: Read(MoonlightProgramState.Missing), seen: true, checks: true);

        var resumed = Step(new SystemResumed("test"));

        Assert.Contains(resumed.Commands, command => command is CheckAvailability);
        Assert.Single(resumed.Commands.OfType<FindMoonlightProgram>());
        Found(Read(MoonlightProgramState.Found, Exe));
        Assert.Equal(AppLifecycleState.NotRunning, Tile(WholeApp).State);
    }

    [Fact]
    public void Without_Edge_the_website_is_not_opened()
    {
        Start(program: Read(MoonlightProgramState.Missing), seen: true, checks: true);
        Step(new AvailabilityRead(0, true, []));

        var open = Step(new OpenLink(ShellLink.MoonlightDownload));

        Assert.Equal(nameof(OpenLink), open.IgnoredIntent!.Intent);
        Assert.DoesNotContain(open.Commands, command => command is StartApp);
    }

    [Fact]
    public void An_outdated_program_reads_no_games_and_keeps_the_whole_application()
    {
        Start(program: Read(MoonlightProgramState.Outdated, Exe, "6.1.0"));
        Stored(Computer(A));

        var open = View(new ViewChanged(ShellView.Computer, HostId: A));

        Assert.DoesNotContain(open.Commands, command => command is ReadMoonlightGames);
        Assert.Equal(MoonlightProgramState.Outdated, _moonlight!.Program!.State);
        Assert.Contains(Step(new LaunchApp(WholeApp)).Commands, command => command is StartApp);
    }

    [Fact]
    public void A_picked_program_is_checked_written_and_used()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Programs(Program("p", Other));

        var picked = Step(new ChangeSetting("s1", new SetMoonlightProgram("p")));
        var inspect = Assert.Single(picked.Commands.OfType<InspectMoonlightProgram>());
        Assert.Equal(Other, inspect.Exe);
        var checkedOk = Step(new MoonlightProgramInspected(inspect.CmdId, true, "6.3.0"));
        var write = Assert.Single(checkedOk.Commands.OfType<ApplyPreferenceChange>());
        Assert.Equal(new MoonlightProgramPreference(Other), write.Change);
        _preferences = _preferences with { MoonlightProgram = Other };
        var written = Step(new PreferencesChanged(write.CmdId, _preferences));

        Assert.True(Assert.Single(written.SettingResults).Ok);
        Assert.Equal(Other, Assert.Single(written.Commands.OfType<UseMoonlightProgram>()).Exe);
        Assert.Equal(Other, Assert.Single(written.Commands.OfType<FindMoonlightProgram>()).Chosen);
        Assert.Equal("6.3.0", _moonlight!.Program!.Version);
    }

    [Fact]
    public void The_answer_of_a_search_from_before_the_choice_does_not_bring_the_old_program_back()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Programs(Program("p", Other));
        Step(new CommandFailed(999, ErrorCode.ClientNotFound));
        var old = _programRead;
        var inspect = Assert.Single(Step(new ChangeSetting("s1", new SetMoonlightProgram("p"))).Commands.OfType<InspectMoonlightProgram>());
        var write = Assert.Single(Step(new MoonlightProgramInspected(inspect.CmdId, true, "6.3.0")).Commands.OfType<ApplyPreferenceChange>());
        _preferences = _preferences with { MoonlightProgram = Other };
        var written = Step(new PreferencesChanged(write.CmdId, _preferences));

        var late = Step(Read(MoonlightProgramState.Found, Exe) with { CmdId = old });

        Assert.Equal(Other, Assert.Single(written.Commands.OfType<FindMoonlightProgram>()).Chosen);
        Assert.Empty(late.Commands);
        Assert.Equal("6.3.0", _moonlight!.Program!.Version);
    }

    // The user went back to the current program while the first choice was still on its way: the last choice wins, so it is not "already used".
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_current_program_is_checked_again_while_another_choice_waits(bool writing)
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Programs(Program("p", Other), Program("now", Exe));
        var first = Assert.Single(Step(new ChangeSetting("s1", new SetMoonlightProgram("p"))).Commands.OfType<InspectMoonlightProgram>());
        if (writing)
        {
            Assert.Single(Step(new MoonlightProgramInspected(first.CmdId, true, "6.3.0")).Commands.OfType<ApplyPreferenceChange>());
        }

        var second = Step(new ChangeSetting("s2", new SetMoonlightProgram("now")));

        Assert.Equal(Exe, Assert.Single(second.Commands.OfType<InspectMoonlightProgram>()).Exe);
        Assert.Empty(second.SettingResults);
    }

    [Fact]
    public void A_failed_write_keeps_the_previous_program()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Programs(Program("p", Other));
        var inspect = Assert.Single(Step(new ChangeSetting("s1", new SetMoonlightProgram("p"))).Commands.OfType<InspectMoonlightProgram>());
        var write = Assert.Single(Step(new MoonlightProgramInspected(inspect.CmdId, true, "6.3.0")).Commands.OfType<ApplyPreferenceChange>());

        var failed = Step(new CommandFailed(write.CmdId, ErrorCode.Unexpected));

        var result = Assert.Single(failed.SettingResults);
        Assert.Equal((false, SettingErrorCode.PreferencesWriteFailed), (result.Ok, result.ErrorCode));
        Assert.DoesNotContain(failed.Commands, command => command is UseMoonlightProgram);
    }

    [Theory]
    [InlineData("foreign", SettingErrorCode.NotMoonlight)]
    [InlineData("store", SettingErrorCode.NotMoonlight)]
    [InlineData("none", SettingErrorCode.UnknownProgram)]
    public void A_bad_choice_writes_nothing(string choice, SettingErrorCode error)
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Programs(Program("foreign", @"C:\Test\Other\Other.exe"), new ProgramEntry("store", "TEST-APP", "", [], null) { Aumid = "Test_1!App" });

        var picked = Step(new ChangeSetting("s1", new SetMoonlightProgram(choice)));
        var result = picked.SettingResults.Count > 0
            ? picked
            : Step(new MoonlightProgramInspected(Assert.Single(picked.Commands.OfType<InspectMoonlightProgram>()).CmdId, false, null));

        Assert.Equal(error, Assert.Single(result.SettingResults).ErrorCode);
        Assert.DoesNotContain(picked.Commands.Concat(result.Commands), command => command is ApplyPreferenceChange);
    }

    [Fact]
    public void The_program_that_is_already_used_is_saved_without_a_write()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Programs(Program("p", Exe.ToUpperInvariant()));

        var picked = Step(new ChangeSetting("s1", new SetMoonlightProgram("p")));

        Assert.True(Assert.Single(picked.SettingResults).Ok);
        Assert.DoesNotContain(picked.Commands, command => command is ApplyPreferenceChange or InspectMoonlightProgram);
    }

    [Theory]
    [InlineData(true, "plain")]
    [InlineData(false, "arguments")]
    public void The_list_names_the_current_program_and_prefers_the_entry_without_arguments(bool plain, string expected)
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        ProgramEntry[] entries =
        [
            new("arguments", "A", Exe.ToLowerInvariant(), ["--test"], null),
            Program("other", Other),
            .. plain ? new[] { Program("plain", Exe) } : [],
        ];

        var rows = Programs(entries);

        Assert.Equal(expected, rows.MoonlightProgramKey);
    }

    [Theory]
    [InlineData(MoonlightProgramState.Found)]
    [InlineData(MoonlightProgramState.Missing)]
    public void Without_the_program_in_the_list_no_row_is_current(MoonlightProgramState state)
    {
        Start(program: Read(state, state == MoonlightProgramState.Missing ? null : Exe));

        Assert.Null(Programs(Program("p", Other)).MoonlightProgramKey);
    }

    [Fact]
    public void Refresh_the_list_reads_the_program_and_the_store_and_asks_all_computers_at_once()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Stored(Computer(A), Computer(B));
        var first = Ask(View(Section));
        Answer(first, A);
        Answer(first, B);
        _time.Advance(TimeSpan.FromSeconds(5));

        var refresh = Step(new RefreshHosts());
        var twice = Step(new RefreshHosts());

        Assert.Single(refresh.Commands.OfType<FindMoonlightProgram>());
        Assert.Single(refresh.Commands.OfType<ReadMoonlightStore>());
        Assert.Equal([A, B], Ask(refresh).HostIds);
        Assert.True(Assert.IsType<ShellMoonlight>(refresh.Moonlight).Refreshing);
        Assert.Equal(nameof(RefreshHosts), twice.IgnoredIntent!.Intent);

        // The refresh ends with its last answer, not before it.
        Answer(Ask(refresh), A);
        Answer(Ask(refresh), B);
        Assert.True(_moonlight!.Refreshing);
        Found(Read(MoonlightProgramState.Found, Exe));
        Assert.True(_moonlight.Refreshing);
        Stored(Computer(A), Computer(B));
        Assert.False(_moonlight.Refreshing);
        Assert.DoesNotContain(Elapse(15).Commands, command => command is AskMoonlightComputers);
        Assert.Equal([A, B], Ask(Elapse(5)).HostIds);
    }

    [Fact]
    public void Refresh_the_list_waits_for_a_computer_that_answers_last()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Stored(Computer(A));
        Answer(Ask(View(Section)), A);

        var ask = Ask(Step(new RefreshHosts()));
        Found(Read(MoonlightProgramState.Found, Exe));
        Stored(Computer(A));

        Assert.True(_moonlight!.Refreshing);
        Answer(ask, A);
        Assert.False(_moonlight.Refreshing);
    }

    [Theory]
    [InlineData(ShellView.Settings)]
    [InlineData(ShellView.Home)]
    public void Refresh_the_list_outside_the_section_is_ignored(ShellView view)
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Stored(Computer(A));
        View(new ViewChanged(view, view == ShellView.Home ? AppCategory.Game : null));

        var refresh = Step(new RefreshHosts());

        Assert.Equal(nameof(RefreshHosts), refresh.IgnoredIntent!.Intent);
        Assert.Empty(refresh.Commands);
    }

    [Fact]
    public void Without_a_computer_the_section_refreshes_and_asks_nothing()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Stored();

        Assert.DoesNotContain(View(Section).Commands, command => command is AskMoonlightComputers or ScheduleTimer);
        var refresh = Step(new RefreshHosts());

        Assert.Single(refresh.Commands.OfType<ReadMoonlightStore>());
        Assert.DoesNotContain(refresh.Commands, command => command is AskMoonlightComputers or ScheduleTimer);
    }

    [Fact]
    public void The_section_asks_every_20_seconds_and_stops_when_it_is_not_seen()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Stored(Computer(A));
        Answer(Ask(View(Section)), A);
        Answer(Ask(Elapse(20)), A);
        Answer(Ask(Elapse(20)), A);

        View(new ViewChanged(ShellView.Settings));
        for (var i = 0; i < 3; i++)
        {
            Assert.DoesNotContain(Elapse(20).Commands, command => command is AskMoonlightComputers);
        }

        // Also not while an application is in front.
        View(Section);
        Step(new OpenMoonlight());
        Step(new AppWindowAttached(WholeApp, 0x22, 4322, Adopted: false));
        Assert.DoesNotContain(Elapse(20).Commands, command => command is AskMoonlightComputers);
    }

    [Fact]
    public void The_section_lists_the_hidden_computers_and_asks_them()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe), hidden: A);
        Stored(Computer(A));

        Assert.DoesNotContain(View(GameTab).Commands, command => command is AskMoonlightComputers);
        Assert.Equal([A], Ask(View(Section)).HostIds);
    }

    [Fact]
    public void A_window_that_goes_to_the_background_reads_only_the_store()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        Step(new OpenMoonlight());
        Step(new AppWindowAttached(WholeApp, 0x22, 4322, Adopted: false));
        Stored();

        var home = Step(new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));

        Assert.Single(home.Commands.OfType<ReadMoonlightStore>());
        Assert.DoesNotContain(home.Commands, command => command is FindMoonlightProgram or AskMoonlightComputers);
        var listed = Stored(Computer(A));
        Assert.Equal([A], Assert.IsType<ShellMoonlight>(listed.Moonlight).Computers.Select(computer => computer.HostId));
        Assert.DoesNotContain(View(new ViewChanged(ShellView.Settings)).Commands, command => command is AskMoonlightComputers);
    }

    [Fact]
    public void The_website_opens_its_own_entry_which_is_in_no_list_of_tiles()
    {
        var started = Start(program: Read(MoonlightProgramState.Missing), seen: true);

        var open = Step(new OpenLink(ShellLink.MoonlightDownload));
        Step(new AppWindowAttached(Link, 0x33, 4333, Adopted: false));

        // The hosts know the entry of the website from the registry (AD-25).
        Assert.Contains(Assert.Single(started.Commands.OfType<SetAppRegistry>()).Entries, entry => entry.Id == Link);

        Assert.Equal(Link, Assert.Single(open.Commands.OfType<StartApp>()).AppId);
        Assert.Equal(Link, _moonlight!.LinkAppId);
        Assert.DoesNotContain(_snapshot.Apps, app => app.AppId == Link);
        var hide = Step(new ChangeSetting("s1", new SetTileHidden(Link, true)));
        Assert.False(Assert.Single(hide.SettingResults).Ok);
        var home = Step(new ActionMessage(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        Assert.Equal(Link, Assert.Single(home.Actions).FromAppId);
    }

    [Theory]
    [InlineData(OskTextField.TileTitle)]
    [InlineData(OskTextField.SiteAddress)]
    public void The_entry_of_the_website_has_no_text_to_change(OskTextField field)
    {
        Start(program: Read(MoonlightProgramState.Missing), seen: true);

        var open = Step(new OpenTextField(field, Link));

        Assert.Equal("unknownApp", open.IgnoredIntent!.Reason);
        Assert.Empty(open.Commands);
    }

    [Fact]
    public void A_failed_website_is_started_again()
    {
        Start(program: Read(MoonlightProgramState.Missing), seen: true);
        var start = Assert.Single(Step(new OpenLink(ShellLink.MoonlightDownload)).Commands.OfType<StartApp>());
        Step(new CommandFailed(start.CmdId, ErrorCode.Unexpected));

        var again = Step(new OpenLink(ShellLink.MoonlightDownload));

        Assert.Equal(Link, Assert.Single(again.Commands.OfType<StopApp>()).AppId);
    }

    [Fact]
    public void A_start_of_the_window_that_fails_says_so_with_a_new_number_each_time()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        var start = Assert.Single(Step(new OpenMoonlight()).Commands.OfType<StartApp>());

        var failed = Step(new CommandFailed(start.CmdId, ErrorCode.Unexpected));
        var first = Assert.IsType<ShellMoonlight>(failed.Moonlight).OpenFailure;
        var stop = Assert.Single(Step(new OpenMoonlight()).Commands.OfType<StopApp>());
        var restarted = Assert.Single(Step(new CommandCompleted(stop.CmdId)).Commands.OfType<StartApp>());
        Step(new CommandFailed(restarted.CmdId, ErrorCode.Unexpected));

        Assert.Equal(OpenFailureReason.Failed, first!.Reason);
        Assert.Equal(first.Seq + 1, _moonlight!.OpenFailure!.Seq);
    }

    [Fact]
    public void A_start_without_the_program_says_that_it_is_missing()
    {
        Start(program: Read(MoonlightProgramState.Missing), seen: true);

        var open = Step(new OpenMoonlight());

        Assert.Equal(nameof(OpenMoonlight), open.IgnoredIntent!.Intent);
        Assert.Equal(OpenFailureReason.MoonlightMissing, Assert.IsType<ShellMoonlight>(open.Moonlight).OpenFailure!.Reason);
    }

    [Fact]
    public void A_program_that_is_gone_at_the_start_changes_the_reason_of_the_failure_after_the_search()
    {
        Start(program: Read(MoonlightProgramState.Found, Exe));
        var start = Assert.Single(Step(new OpenMoonlight()).Commands.OfType<StartApp>());
        var failed = Step(new CommandFailed(start.CmdId, ErrorCode.ClientNotFound));
        var seq = _moonlight!.OpenFailure!.Seq;
        Assert.Single(failed.Commands.OfType<FindMoonlightProgram>());

        Found(Read(MoonlightProgramState.Missing));

        Assert.Equal((seq, OpenFailureReason.MoonlightMissing), (_moonlight!.OpenFailure!.Seq, _moonlight.OpenFailure.Reason));
    }

    [Fact]
    public void A_change_of_the_program_is_reported_once_and_without_a_path()
    {
        var started = Start(program: Read(MoonlightProgramState.Found, Exe));

        var same = Found(Read(MoonlightProgramState.Found, Exe));
        var outdated = Found(Read(MoonlightProgramState.Outdated, Exe, "6.1.0"));

        Assert.Equal(new MoonlightProgramChange(MoonlightProgramState.Found, "6.2.0", MoonlightProgramSource.Apps), started.MoonlightProgram);
        Assert.Null(same.MoonlightProgram);
        Assert.Equal(MoonlightProgramState.Outdated, outdated.MoonlightProgram!.State);
        Assert.DoesNotContain("Test", outdated.MoonlightProgram.ToString(), StringComparison.Ordinal);
        Assert.All(outdated.Commands, command => Assert.DoesNotContain(@"C:\", command.ToString(), StringComparison.Ordinal));
    }

    private static MoonlightProgramRead Read(MoonlightProgramState state, string? exe = null, string version = "6.2.0") =>
        new(0, state, state == MoonlightProgramState.Missing ? null : version, state == MoonlightProgramState.Missing ? null : MoonlightProgramSource.Apps)
        {
            Exe = exe,
        };

    private static ProgramEntry Program(string key, string exe) => new(key, key, exe, [], null);

    private static MoonlightComputer Computer(string hostId) => new(hostId, "TEST-PC-1", true, []);

    private static LoadedConfig Config(MoonlightProgramRead? program, bool seen, bool builtIn, string? hidden)
    {
        var apps = new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp(WholeApp, AppCategory.Game, "Moonlight", "moonlight.png"),
        ]);
        var config = new LoadedConfig(apps, new InputConfig([], []), new Settings())
        {
            InternalMoonlightAppId = builtIn ? WholeApp : null,
            MoonlightSeen = seen,
            MoonlightProgram = program,
            LinkApp = AppRegistry.LinkEntry(apps),
        };
        var tiles = new Dictionary<string, TilePreference>();
        if (builtIn)
        {
            // The internal tile is hidden without a choice; these tests want to see it.
            tiles[WholeApp] = new(false);
        }

        if (hidden is not null)
        {
            tiles[hidden] = new(true);
        }

        return config with { Preferences = config.Preferences with { Tiles = tiles } };
    }

    private OrchestratorResult Start(MoonlightProgramRead? program, bool seen = false, bool builtIn = true, string? hidden = null, bool checks = false)
    {
        var config = Config(program, seen, builtIn, hidden);
        _preferences = config.Preferences;
        _orchestrator = new CoreOrchestrator(config, _time, availabilityChecks: checks, moonlightCatalog: true, moonlightProgram: true);
        var started = Step(new OrchestratorStarted());
        if (program is not null)
        {
            // The port answers the search of the start with what the start already read.
            Found(program);
        }

        return started;
    }

    private OrchestratorResult Step(IOrchestratorMessage message)
    {
        var result = _orchestrator.Handle(message);
        _snapshot = result.Snapshot ?? _snapshot;
        _moonlight = result.Moonlight ?? _moonlight;
        foreach (var read in result.Commands.OfType<ReadMoonlightStore>())
        {
            _storeRead = read.CmdId;
        }

        foreach (var find in result.Commands.OfType<FindMoonlightProgram>())
        {
            _programRead = find.CmdId;
            _searching = true;
        }

        return result;
    }

    // The answer of the search that runs. Without one, a client that was not found asks for it first.
    private OrchestratorResult Found(MoonlightProgramRead read)
    {
        if (!_searching)
        {
            Step(new CommandFailed(999, ErrorCode.ClientNotFound));
        }

        _searching = false;
        return Step(read with { CmdId = _programRead });
    }

    // No window comes before the start deadline, and the stop of the client does not end before its deadline.
    private OrchestratorResult LeaveASurvivor()
    {
        var launch = Step(new OpenMoonlight());
        Step(new TimerElapsed(Deadline(launch).TimerId));
        Stored();
        var close = Step(new CloseApp(WholeApp));
        return Step(new TimerElapsed(Deadline(close).TimerId));
    }

    private static ScheduleTimer Deadline(OrchestratorResult result) =>
        Assert.Single(result.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == WholeApp);

    private ShellPrograms Programs(params ProgramEntry[] entries)
    {
        var read = Assert.Single(Step(new RequestPrograms()).Commands.OfType<ReadPrograms>());
        return Assert.IsType<ShellPrograms>(Step(new ProgramsRead(read.CmdId) { Programs = entries }).Programs);
    }

    private OrchestratorResult Stored(params MoonlightComputer[] computers) =>
        Step(new MoonlightStoreRead(_storeRead, MoonlightStoreStatus.Ok, null, computers));

    private OrchestratorResult View(ViewChanged view) => Step(view);

    private OrchestratorResult Elapse(int seconds)
    {
        _time.Advance(TimeSpan.FromSeconds(seconds));
        return Step(new TimerElapsed(MoonlightPolicy.TimerId));
    }

    private static AskMoonlightComputers Ask(OrchestratorResult result) => Assert.Single(result.Commands.OfType<AskMoonlightComputers>());

    private OrchestratorResult Answer(AskMoonlightComputers ask, string hostId) => Step(new MoonlightComputerRead(ask.CmdId, hostId, true, RunningGame.Unknown));

    private AppSnapshot Tile(string appId) => Assert.Single(_snapshot.Apps, app => app.AppId == appId);
}
