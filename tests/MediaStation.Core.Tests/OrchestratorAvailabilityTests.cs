using System.Text.Json.Nodes;
using MediaStation.App.Orchestrator;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.5: the normal end of a program, the check of the program files and of Edge, and the tile that says what is missing
/// (E02-REQ-18, E02-REQ-19, E02-REQ-21, AD-31).
/// </summary>
public sealed class OrchestratorAvailabilityTests
{
    private const string Netflix = "netflix";
    private const string OnChrome = "chrome-site";
    private const string Plex = "plex";
    private const string Pc = "moonlight-pc";
    private const string Kino = "site-0000abcd";

    private const string Start_ = """
        {"schemaVersion":1,"wizard":{"state":"done"},"userName":"Eliza",
         "ownApps":[{"id":"site-0000abcd","type":"website","category":"video","title":"Kino","url":"https://kino.example"}]}
        """;

    private static readonly IReadOnlySet<AppType> AllTypes = new HashSet<AppType> { AppType.Web, AppType.Website, AppType.Native, AppType.Moonlight };

    /// <summary>The Orchestrator with the checks on, the timers on a <see cref="FakeTimeProvider"/>, and the preferences file of the app.</summary>
    private sealed class Run : IDisposable
    {
        private readonly List<IOrchestratorMessage> _elapsed = [];
        private readonly TimerScheduler _timers;

        public Run(IReadOnlySet<AppType>? hosted = null, bool checks = true, IReadOnlyList<ConfigError>? errors = null)
        {
            File = (JsonObject)JsonNode.Parse(Start_)!;
            var preferences = PreferencesReader.Read(File, hasTechnicalFile: true).Preferences!;
            var registry = AppRegistry.Compose(
                new AppsConfig([
                    new WebApp(Netflix, AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
                    new WebApp(OnChrome, AppCategory.Video, "Chrome", "chrome.png", "netflix", BrowserKind.Chrome, 9223),
                    new NativeApp(Plex, AppCategory.Video, "Plex", "plex.png", "C:\\Plex\\Plex.exe"),
                    new MoonlightApp(Pc, AppCategory.Game, "Moonlight", "moonlight.png", "192.168.1.10", "Desktop"),
                ]),
                preferences.OwnApps).Registry;
            Time = new FakeTimeProvider(T0);
            _timers = new TimerScheduler(Time, _elapsed.Add);
            Orchestrator = new CoreOrchestrator(
                new LoadedConfig(registry, new InputConfig([], []), new Settings()) { Preferences = preferences },
                Time,
                hostedTypes: hosted ?? AllTypes,
                configErrors: errors,
                windowsLanguage: "pl-PL",
                availabilityChecks: checks);
            Started = Handle(new OrchestratorStarted());
        }

        public FakeTimeProvider Time { get; }

        public CoreOrchestrator Orchestrator { get; }

        public OrchestratorResult Started { get; }

        public JsonObject File { get; private set; }

        /// <summary>The last snapshot of any step.</summary>
        public ShellSnapshot Last { get; private set; } = null!;

        public OrchestratorResult Handle(IOrchestratorMessage message)
        {
            var result = Orchestrator.Handle(message);
            foreach (var timer in result.Commands.OfType<TimerCommand>())
            {
                _timers.Execute(timer);
            }

            Last = result.Snapshot ?? Last;
            return result;
        }

        /// <summary>Time passes; the deadlines that run out come back into the Orchestrator, as in the loop of the app.</summary>
        public List<OrchestratorResult> Advance(TimeSpan time)
        {
            _elapsed.Clear();
            Time.Advance(time);
            return [.. _elapsed.ToList().Select(Handle)];
        }

        public OrchestratorResult Read(bool edgeMissing = false, params string[] missing) => Handle(new AvailabilityRead(0, edgeMissing, missing));

        public (AppLifecycleState State, UnavailableReason? Reason) Tile(string appId)
        {
            var app = Assert.Single(Last.Apps, app => app.AppId == appId);
            return (app.State, app.UnavailableReason);
        }

        /// <summary>OK on the tile and the window of the app.</summary>
        public OrchestratorResult Open(string appId, long hwnd = 0x1A2B)
        {
            Handle(new LaunchApp(appId));
            return Handle(new AppWindowAttached(appId, hwnd, 4321, Adopted: false));
        }

        public OrchestratorResult Home() => Handle(new Contracts.Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));

        /// <summary>The answer of the store to the one write of <paramref name="step"/>.</summary>
        public OrchestratorResult Stored(OrchestratorResult step)
        {
            var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
            File = SettingsReducer.Apply(File, write.Change);
            return Handle(new PreferencesChanged(write.CmdId, PreferencesReader.Read(File, hasTechnicalFile: true).Preferences!));
        }

        public void Dispose() => _timers.Dispose();
    }

    private static int Checks(OrchestratorResult result) => result.Commands.Count(command => command is CheckAvailability);

    private static bool Schedules(OrchestratorResult result) => result.Commands.Any(command => command is ScheduleTimer { TimerId: AvailabilityPolicy.TimerId });

    private static readonly (AppLifecycleState, UnavailableReason?) NotRunning = (AppLifecycleState.NotRunning, null);
    private static readonly (AppLifecycleState, UnavailableReason?) Failed = (AppLifecycleState.Failed, null);
    private static readonly (AppLifecycleState, UnavailableReason?) NoProgram = (AppLifecycleState.Unavailable, UnavailableReason.ProgramMissing);
    private static readonly (AppLifecycleState, UnavailableReason?) NoEdge = (AppLifecycleState.Unavailable, UnavailableReason.EdgeMissing);

    // E02-REQ-18: a program that had a window and ends with code 0.
    [Fact]
    public void Exit_code_0_of_a_native_app_in_the_foreground_goes_to_the_home_screen_and_not_running()
    {
        using var run = new Run();
        run.Open(Plex);

        var result = run.Handle(new ProcessExited(Plex, 0));

        Assert.Equal(NotRunning, run.Tile(Plex));
        Assert.Contains(result.Commands, command => command is ShowShell);
        Assert.Contains(result.Commands, command => command is SetInputRouting { Mode: InputMode.Shell });
        Assert.Equal(Plex, result.Snapshot!.FocusRequest!.Target);
        Assert.Equal(1, Checks(result));
        Assert.True(Schedules(result));
    }

    [Fact]
    public void Exit_code_0_of_a_native_app_in_the_background_only_ends_the_audio_rule()
    {
        using var run = new Run();
        run.Open(Plex);
        run.Home();
        Assert.Equal(AppLifecycleState.Background, run.Tile(Plex).State);

        var result = run.Handle(new ProcessExited(Plex, 0));

        Assert.Equal(NotRunning, run.Tile(Plex));
        Assert.Single(result.Commands.OfType<ForgetProcessTree>());
        // The list of the managed windows follows every change of state; no window, routing or timer command is sent.
        Assert.All(result.Commands, command => Assert.True(command is ForgetProcessTree or SetManagedWindows, command.GetType().Name));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public void Other_exit_code_or_unknown_code_of_a_native_app_is_a_failure(int? exitCode)
    {
        using var run = new Run();
        run.Open(Plex);

        run.Handle(new ProcessExited(Plex, exitCode));

        Assert.Equal(Failed, run.Tile(Plex));
    }

    [Fact]
    public void Exit_code_0_before_the_window_is_a_failure()
    {
        using var run = new Run();
        run.Handle(new LaunchApp(Plex));

        run.Handle(new ProcessExited(Plex, 0));

        Assert.Equal(Failed, run.Tile(Plex));
    }

    [Theory]
    [InlineData(Netflix)]
    [InlineData(Kino)]
    [InlineData(Pc)]
    public void Exit_code_0_of_an_app_of_another_type_is_a_failure_as_before(string appId)
    {
        using var run = new Run();
        run.Open(appId);

        run.Handle(new ProcessExited(appId, 0));

        Assert.Equal(Failed, run.Tile(appId));
    }

    // E02-REQ-19: a keyboard over the home screen does not stop the rhythm.
    [Fact]
    public void A_keyboard_over_the_home_screen_keeps_the_check_every_30_seconds()
    {
        using var run = new Run();

        var opened = run.Handle(new OpenTextField(OskTextField.UserName));

        Assert.Single(opened.Commands.OfType<ShowOsk>());
        Assert.DoesNotContain(opened.Commands, command => command is CancelTimer { TimerId: AvailabilityPolicy.TimerId });
        Assert.Equal(1, run.Advance(AvailabilityPolicy.Interval).Sum(Checks));
    }

    // E02-REQ-19: the answer of the check.
    [Fact]
    public void Missing_program_makes_the_tile_unavailable_and_the_return_of_the_file_makes_it_not_running()
    {
        using var run = new Run();

        var gone = run.Read(missing: [Plex, "not-an-app"]);

        Assert.NotNull(gone.Snapshot);
        Assert.Empty(gone.Commands);
        Assert.Equal(NoProgram, run.Tile(Plex));
        Assert.Equal(NotRunning, run.Tile(Netflix));
        Assert.Equal(NotRunning, run.Tile(Pc));

        var back = run.Read();

        Assert.NotNull(back.Snapshot);
        Assert.Equal(NotRunning, run.Tile(Plex));
    }

    [Fact]
    public void Missing_edge_makes_every_web_and_website_tile_without_a_process_unavailable()
    {
        using var run = new Run();

        run.Read(edgeMissing: true);

        Assert.Equal(NoEdge, run.Tile(Netflix));
        Assert.Equal(NoEdge, run.Tile(OnChrome));
        Assert.Equal(NoEdge, run.Tile(Kino));
        Assert.Equal(NotRunning, run.Tile(Plex));
        Assert.Equal(NotRunning, run.Tile(Pc));

        run.Read();

        Assert.Equal(NotRunning, run.Tile(Netflix));
        Assert.Equal(NotRunning, run.Tile(OnChrome));
        Assert.Equal(NotRunning, run.Tile(Kino));
    }

    [Theory]
    [InlineData("starting")]
    [InlineData("foreground")]
    [InlineData("background")]
    [InlineData("stopping")]
    [InlineData("failedWithProcess")]
    [InlineData("failedWithLateWindow")]
    public void Answer_changes_nothing_for_a_tile_with_a_process(string state)
    {
        using var run = new Run();
        switch (state)
        {
            case "starting":
                run.Handle(new LaunchApp(Netflix));
                break;
            case "foreground":
                run.Open(Netflix);
                break;
            case "background":
                run.Open(Netflix);
                run.Home();
                break;
            case "stopping":
                run.Open(Netflix);
                run.Home();
                run.Handle(new CloseApp(Netflix));
                break;
            case "failedWithProcess":
                run.Open(Netflix);
                run.Handle(new CdpLost(Netflix));
                break;
            default:
                var launch = run.Handle(new LaunchApp(Netflix));
                var deadline = Assert.Single(launch.Commands.OfType<ScheduleTimer>(), timer => timer.TimerId != AvailabilityPolicy.TimerId);
                run.Handle(new TimerElapsed(deadline.TimerId));
                break;
        }

        var before = run.Tile(Netflix);

        run.Read(edgeMissing: true);

        Assert.Equal(before, run.Tile(Netflix));
        Assert.Equal(
            state switch
            {
                "starting" => AppLifecycleState.Starting,
                "foreground" => AppLifecycleState.Foreground,
                "background" => AppLifecycleState.Background,
                "stopping" => AppLifecycleState.Stopping,
                _ => AppLifecycleState.Failed,
            },
            before.State);
    }

    [Theory]
    [InlineData(Plex)]
    [InlineData(Netflix)]
    public void Failed_tile_without_a_process_becomes_unavailable_or_stays_failed(string appId)
    {
        using var run = new Run();
        run.Open(appId);
        run.Handle(new ProcessExited(appId, 1));
        Assert.Equal(Failed, run.Tile(appId));

        var present = run.Read();

        Assert.Null(present.Snapshot);
        Assert.Equal(Failed, run.Tile(appId));

        run.Read(edgeMissing: true, Plex);

        Assert.Equal(appId == Plex ? NoProgram : NoEdge, run.Tile(appId));
    }

    /// <summary>
    /// Ticket 2.12 (BUG-05): a program that survived its stop still runs, also with no known process (a start that timed out, then a close that
    /// timed out), so a missing program file does not show it as not running.
    /// </summary>
    [Fact]
    public void A_missing_program_file_does_not_hide_a_program_that_survived_its_stop()
    {
        using var run = new Run();
        var launch = run.Handle(new LaunchApp(Plex));
        var starting = Assert.Single(launch.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Plex);
        run.Handle(new TimerElapsed(starting.TimerId));
        var close = run.Handle(new CloseApp(Plex));
        var stopping = Assert.Single(close.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Plex);
        run.Handle(new TimerElapsed(stopping.TimerId));
        Assert.Equal(Failed, run.Tile(Plex));

        run.Read(missing: Plex);

        Assert.Equal(Failed, run.Tile(Plex));

        // The mark goes with the state: after the program ends and a later start fails, a missing file makes the tile unavailable again.
        run.Handle(new ProcessExited(Plex));
        run.Read();
        var again = run.Handle(new LaunchApp(Plex));
        run.Handle(new CommandFailed(Assert.Single(again.Commands.OfType<StartApp>()).CmdId, ErrorCode.Unexpected));
        Assert.Equal(Failed, run.Tile(Plex));

        run.Read(missing: Plex);

        Assert.Equal(NoProgram, run.Tile(Plex));
    }

    [Fact]
    public void Same_answer_a_second_time_gives_no_snapshot()
    {
        using var run = new Run();
        run.Read(edgeMissing: true, Plex);
        var rev = run.Last.Rev;

        var again = run.Read(edgeMissing: true, Plex);

        Assert.Null(again.Snapshot);
        Assert.Empty(again.Commands);
        Assert.Equal(rev, run.Last.Rev);
    }

    [Theory]
    [InlineData("launch")]
    [InlineData("restart")]
    [InlineData("close")]
    public void Intent_on_an_unavailable_tile_with_a_reason_changes_nothing(string intent)
    {
        using var run = new Run();
        run.Read(edgeMissing: true, Plex);

        foreach (var appId in new[] { Plex, Netflix, Kino })
        {
            var result = run.Handle(intent switch
            {
                "launch" => new LaunchApp(appId),
                "restart" => new RestartApp(appId),
                _ => new CloseApp(appId),
            });

            Assert.Empty(result.Commands);
            Assert.Null(result.Snapshot);
            Assert.Null(result.IgnoredIntent);
        }
    }

    [Fact]
    public void Window_of_a_live_process_in_unavailable_is_adopted_as_from_not_running()
    {
        using var run = new Run();
        run.Read(missing: [Plex]);

        run.Handle(new AppWindowAttached(Plex, 0x1A2B, 4321, Adopted: true));

        Assert.Equal(AppLifecycleState.Background, run.Tile(Plex).State);
        Assert.Null(run.Tile(Plex).Reason);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tile_of_a_type_without_a_host_stays_unavailable_without_a_reason(bool missing)
    {
        using var run = new Run(hosted: new HashSet<AppType> { AppType.Web, AppType.Website });
        run.Handle(new LaunchApp(Plex));
        Assert.Equal((AppLifecycleState.Unavailable, (UnavailableReason?)null), run.Tile(Plex));

        var result = missing ? run.Read(missing: [Plex]) : run.Read();

        Assert.Null(result.Snapshot);
        Assert.Equal((AppLifecycleState.Unavailable, (UnavailableReason?)null), run.Tile(Plex));
    }

    [Fact]
    public void Hidden_tile_keeps_its_reason_and_shows_it_when_it_comes_back()
    {
        using var run = new Run();
        run.Read(edgeMissing: true);

        run.Stored(run.Handle(new ChangeSetting("h1", new SetTileHidden(Kino, true))));
        Assert.DoesNotContain(run.Last.Apps, app => app.AppId == Kino);

        run.Stored(run.Handle(new ChangeSetting("h2", new SetTileHidden(Kino, false))));
        Assert.Equal(NoEdge, run.Tile(Kino));
    }

    // E02-REQ-19: when the check is asked for.
    [Fact]
    public void Home_screen_is_checked_at_the_start_and_every_30_seconds()
    {
        using var run = new Run();

        Assert.Equal(1, Checks(run.Started));
        Assert.Equal(T0 + TimeSpan.FromSeconds(30), Assert.Single(run.Started.Commands.OfType<ScheduleTimer>(), timer => timer.TimerId == AvailabilityPolicy.TimerId).Due);
        Assert.IsType<ScheduleTimer>(run.Started.Commands[^1]);
        // The stale mute cleanup has a timer of its own; only the steps of the check count.
        Assert.DoesNotContain(run.Advance(TimeSpan.FromSeconds(29)), step => Checks(step) > 0);

        for (var period = 0; period < 3; period++)
        {
            var step = Assert.Single(run.Advance(TimeSpan.FromSeconds(period == 0 ? 1 : 30)), step => Checks(step) > 0);

            Assert.Equal(1, Checks(step));
            Assert.True(Schedules(step));
            Assert.Null(step.Snapshot);
        }
    }

    [Fact]
    public void App_in_the_foreground_has_no_check_and_home_checks_again()
    {
        using var run = new Run();
        run.Handle(new LaunchApp(Plex));
        var attached = run.Handle(new AppWindowAttached(Plex, 0x1A2B, 4321, Adopted: false));

        Assert.Contains(attached.Commands, command => command is CancelTimer { TimerId: AvailabilityPolicy.TimerId });
        Assert.Equal(0, Checks(attached));
        Assert.DoesNotContain(run.Advance(TimeSpan.FromMinutes(5)), step => Checks(step) > 0 || Schedules(step));

        var home = run.Home();

        Assert.Equal(1, Checks(home));
        Assert.True(Schedules(home));
    }

    [Fact]
    public void Resume_of_the_computer_asks_again()
    {
        using var run = new Run();

        var result = run.Handle(new SystemResumed("powerModes"));

        Assert.Equal(1, Checks(result));
    }

    [Fact]
    public void Change_of_the_registry_asks_again()
    {
        using var run = new Run();

        var result = run.Stored(run.Handle(new ChangeSetting("r1", new RemoveTile(Kino))));

        Assert.Contains(result.Commands, command => command is SetAppRegistry);
        Assert.Equal(1, Checks(result));
    }

    [Theory]
    [InlineData(ErrorCode.ClientNotFound)]
    [InlineData(ErrorCode.Unexpected)]
    public void Failed_start_asks_again(ErrorCode error)
    {
        using var run = new Run();
        var launch = run.Handle(new LaunchApp(Netflix));
        var cmdId = Assert.Single(launch.Commands.OfType<StartApp>()).CmdId;

        var result = run.Handle(new CommandFailed(cmdId, error));

        Assert.Equal(1, Checks(result));
        Assert.Equal(AppLifecycleState.Failed, run.Tile(Netflix).State);
        run.Read(edgeMissing: true);
        Assert.Equal(NoEdge, run.Tile(Netflix));
    }

    [Fact]
    public void Start_deadline_of_a_start_without_a_window_asks_again()
    {
        using var run = new Run();
        var launch = run.Handle(new LaunchApp(Netflix));
        var deadline = Assert.Single(launch.Commands.OfType<ScheduleTimer>(), timer => timer.TimerId != AvailabilityPolicy.TimerId);

        var result = run.Handle(new TimerElapsed(deadline.TimerId));

        Assert.Equal(1, Checks(result));
    }

    [Fact]
    public void Config_error_screen_has_no_check_and_no_timer()
    {
        using var run = new Run(errors: [new ConfigError("apps.json", null, "brak pliku")]);

        var resumed = run.Handle(new SystemResumed("powerModes"));

        Assert.Equal(0, Checks(run.Started) + Checks(resumed));
        Assert.False(Schedules(run.Started) || Schedules(resumed));
        Assert.Empty(run.Advance(TimeSpan.FromMinutes(5)));
    }

    // E02-REQ-21: OK when the file is gone.
    [Fact]
    public void Start_of_a_missing_program_goes_straight_to_unavailable_with_the_reason()
    {
        using var run = new Run();
        var launch = run.Handle(new LaunchApp(Plex));
        var cmdId = Assert.Single(launch.Commands.OfType<StartApp>()).CmdId;
        var deadline = Assert.Single(launch.Commands.OfType<ScheduleTimer>(), timer => timer.TimerId != AvailabilityPolicy.TimerId);

        var result = run.Handle(new CommandFailed(cmdId, ErrorCode.ClientNotFound));

        Assert.Equal(NoProgram, run.Tile(Plex));
        Assert.Contains(result.Commands, command => command is CancelTimer cancel && cancel.TimerId == deadline.TimerId);
        Assert.DoesNotContain(result.Commands, command => command is ShowShell or SetInputRouting);
        Assert.Equal(1, Checks(result));
        Assert.Empty(run.Handle(new TimerElapsed(deadline.TimerId)).Commands);
    }

    [Fact]
    public void Other_error_of_a_native_start_is_a_failure_as_before()
    {
        using var run = new Run();
        var cmdId = Assert.Single(run.Handle(new LaunchApp(Plex)).Commands.OfType<StartApp>()).CmdId;

        run.Handle(new CommandFailed(cmdId, ErrorCode.Unexpected));

        Assert.Equal(Failed, run.Tile(Plex));
    }

    // INV-8: a Moonlight tile without its client still ends in Failed.
    [Fact]
    public void Missing_client_of_moonlight_is_a_failure_as_before()
    {
        using var run = new Run();
        var cmdId = Assert.Single(run.Handle(new LaunchApp(Pc)).Commands.OfType<StartApp>()).CmdId;

        run.Handle(new CommandFailed(cmdId, ErrorCode.ClientNotFound));

        Assert.Equal(Failed, run.Tile(Pc));
    }

    // INV-5: with Edge present, Netflix gets the same commands as before; only the check and its timer are new.
    [Fact]
    public void Netflix_gets_the_same_commands_with_the_checks_as_without_them()
    {
        static List<Command> Sequence(bool checks)
        {
            using var run = new Run(checks: checks);
            var commands = new List<Command>(run.Started.Commands);
            commands.AddRange(run.Read().Commands);
            commands.AddRange(run.Handle(new LaunchApp(Netflix)).Commands);
            commands.AddRange(run.Handle(new AppWindowAttached(Netflix, 0x1A2B, 4321, Adopted: false)).Commands);
            commands.AddRange(run.Home().Commands);
            commands.AddRange(run.Handle(new CloseApp(Netflix)).Commands);
            commands.RemoveAll(command => command is CheckAvailability
                or ScheduleTimer { TimerId: AvailabilityPolicy.TimerId }
                or CancelTimer { TimerId: AvailabilityPolicy.TimerId });
            return commands;
        }

        Assert.Equal(Sequence(checks: false).Select(Describe), Sequence(checks: true).Select(Describe));

        static string Describe(Command command) => ContractJson.SerializeEnvelope<Command>(command);
    }
}
