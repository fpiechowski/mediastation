using System.Collections.Concurrent;
using MediaStation.App.Hosts.Moonlight;
using MediaStation.App.Orchestrator;
using MediaStation.App.Platform.Input;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Orchestrator;
using MediaStation.Core.Ports;
using ContractAction = MediaStation.Core.Contracts.Action;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 10.6: Close from <c>Background</c> on a <c>moonlight</c> tile, through the real <see cref="MoonlightHost"/> (on the fake world of
/// <see cref="MoonlightHostTests.Rig"/>), the real <see cref="CommandRouter"/> and <see cref="OrchestratorLoop"/>. The tree is unmuted before the host
/// starts <c>quit</c> (AD-5), the tile leaves <c>Stopping</c> with the client's <see cref="ProcessExited"/> and not at <c>stoppingTimeout</c> (DW-266),
/// and the worst case of a client that ignores both <c>quit</c> and <c>WM_CLOSE</c> ends before the default 45 s.
/// </summary>
public class MoonlightQuitLoopTests
{
    private const string AppId = "moonlight-pc";
    private const string SdlClass = "SDL_app";

    [Fact]
    public void Close_unmutes_the_tree_before_quit_and_the_tile_leaves_stopping_with_the_exit_of_the_client()
    {
        using var fixture = new Fixture();
        fixture.Rig.QuitRootExitsAfter = TimeSpan.FromSeconds(2);
        var process = fixture.ToBackground();
        var closedAt = fixture.Elapsed;

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.Stopping);
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-414).
        fixture.WaitLog("moonlightQuit");
        fixture.AdvanceUntil(() => fixture.State == AppLifecycleState.NotRunning);

        var took = fixture.Elapsed - closedAt;
        Assert.True(took >= TimeSpan.FromSeconds(2) && took < TimeSpan.FromSeconds(3), $"stopped after {took}");
        Assert.Equal([process.Id], fixture.Unmutes.ToArray());
        Assert.Equal(0, fixture.QuitStartsAtUnmute);
        Assert.Single(fixture.Rig.QuitStarts);
        Assert.Equal("ProcessExited", fixture.Transition("stopping", "notRunning")!.Data!["cause"]);
        Assert.DoesNotContain(fixture.Rig.Log.Entries, e => e.Msg == "stoppingTimeout" || e.Level >= LogLevel.Warn);
        Assert.Empty(fixture.Rig.PostedCloses);
        Assert.Equal(["starting", "foreground", "stopping", "notRunning"], fixture.StateTrail().Where(s => s != "background").ToArray());
    }

    [Fact]
    public void A_client_that_ignores_quit_and_wm_close_is_gone_after_thirty_five_seconds_before_the_stopping_deadline()
    {
        using var fixture = new Fixture();
        fixture.Rig.QuitRootExitsAfter = null;
        fixture.Rig.IgnoreClose = true;
        var process = fixture.ToBackground();
        var closedAt = fixture.Elapsed;

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.Stopping);
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-414).
        fixture.WaitLog("moonlightQuit");
        fixture.AdvanceUntil(() => fixture.State == AppLifecycleState.NotRunning);

        var took = fixture.Elapsed - closedAt;
        Assert.True(took >= TimeSpan.FromSeconds(35) && took < TimeSpan.FromSeconds(36), $"stopped after {took}");
        Assert.True(took < TimeSpan.FromSeconds(new Settings().StoppingTimeout));
        Assert.Equal(1, process.KillCalls);
        Assert.Equal("ProcessExited", fixture.Transition("stopping", "notRunning")!.Data!["cause"]);
        Assert.DoesNotContain(fixture.Rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        Assert.Contains(fixture.Rig.Log.Entries, e => e.Msg == "moonlightQuitTimedOut");
    }

    /// <summary>Ticket 10.13 (DW-309): the real client's stream window goes, the client stays: the tile leaves <c>Stopping</c> with the exit, not at the timers.</summary>
    [Fact]
    public void A_client_that_stays_after_its_window_is_gone_leaves_stopping_before_five_seconds_without_a_timer()
    {
        using var fixture = new Fixture();
        fixture.Rig.QuitRootExitsAfter = null;
        fixture.Rig.QuitExitCode = null;
        fixture.Rig.QuitRemovesWindowAfter = TimeSpan.FromSeconds(0.5);
        var process = fixture.ToBackground();
        var closedAt = fixture.Elapsed;

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.Stopping);
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-414).
        fixture.WaitLog("moonlightQuit");
        fixture.AdvanceUntil(() => fixture.State == AppLifecycleState.NotRunning);

        var took = fixture.Elapsed - closedAt;
        Assert.True(took < TimeSpan.FromSeconds(5), $"stopped after {took}");
        Assert.Equal(1, process.KillCalls);
        Assert.Equal("ProcessExited", fixture.Transition("stopping", "notRunning")!.Data!["cause"]);
        Assert.DoesNotContain(fixture.Rig.Log.Entries, e => e.Msg is "stoppingTimeout" or "moonlightQuitTimedOut" || e.Level >= LogLevel.Warn);
        Assert.Equal("quit", Assert.Single(fixture.Rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
        Assert.Empty(fixture.Rig.PostedCloses);
    }

    /// <summary>Ticket 10.13: the host's answer in the log of <c>quit</c> and a client that waits for the end of <c>quit</c> end the stop after about a second.</summary>
    [Fact]
    public void An_answer_in_the_quit_log_and_a_client_that_waits_for_quit_leave_stopping_after_about_a_second()
    {
        using var fixture = new Fixture();
        fixture.Rig.QuitRootExitsAfter = null;
        fixture.Rig.QuitExitCode = null;
        fixture.Rig.QuitAnswerAfter = TimeSpan.FromSeconds(1);
        fixture.Rig.RootExitsWhenQuitEnds = true;
        fixture.ToBackground();
        var closedAt = fixture.Elapsed;

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.Stopping);
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-414).
        fixture.WaitLog("moonlightQuit");
        fixture.AdvanceUntil(() => fixture.State == AppLifecycleState.NotRunning);

        var took = fixture.Elapsed - closedAt;
        Assert.True(took >= TimeSpan.FromSeconds(1) && took < TimeSpan.FromSeconds(1.6), $"stopped after {took}");
        Assert.Equal("ProcessExited", fixture.Transition("stopping", "notRunning")!.Data!["cause"]);
        Assert.Single(fixture.Rig.Log.Entries, e => e.Msg == "moonlightQuitAnswered");
        Assert.DoesNotContain(fixture.Rig.Log.Entries, e => e.Msg is "stoppingTimeout" or "moonlightQuitTimedOut" || e.Level >= LogLevel.Warn);
        Assert.Empty(fixture.Rig.PostedCloses);
    }

    /// <summary>
    /// Ticket 3.5 (DW-385): a <c>stoppingTimeout</c> shorter than the budget of the stop. The limits of the stages shrink, so the tile leaves
    /// <c>Stopping</c> with the exit of the client and not with its timer.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(40)]
    public void A_short_stopping_timeout_ends_the_stop_with_the_exit_before_the_deadline(int stoppingTimeout)
    {
        using var fixture = new Fixture(stoppingTimeout);
        fixture.Rig.QuitRootExitsAfter = null;
        fixture.Rig.IgnoreClose = true;
        var process = fixture.ToBackground();
        var closedAt = fixture.Rig.Time.GetUtcNow();
        var deadline = closedAt + TimeSpan.FromSeconds(stoppingTimeout);

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.Stopping);
        fixture.WaitLog("moonlightQuit");
        fixture.Rig.Time.StepUntil(
            () => fixture.State is AppLifecycleState.NotRunning or AppLifecycleState.Failed,
            deadline,
            () => $"log: {string.Join(", ", fixture.Rig.Log.Messages())}.");

        Assert.Equal(AppLifecycleState.NotRunning, fixture.State);
        Assert.Equal("ProcessExited", fixture.Transition("stopping", "notRunning")!.Data!["cause"]);
        Assert.True(fixture.Rig.Time.GetUtcNow() < deadline, $"the stop ended {fixture.Rig.Time.GetUtcNow() - closedAt} after the close");
        Assert.Equal(1, process.KillCalls);
    }

    /// <summary>Ticket 3.5 review (DW-385): a slow read of the log of <c>quit</c> counts against the limit of <c>quit</c> at once, not one poll later.</summary>
    [Fact]
    public void A_slow_quit_log_does_not_carry_a_short_stop_past_its_deadline()
    {
        using var fixture = new Fixture(stoppingTimeout: 5);
        fixture.Rig.QuitRootExitsAfter = null;
        fixture.Rig.QuitExitCode = null;
        fixture.Rig.IgnoreClose = true;
        fixture.Rig.QuitLogDelay = TimeSpan.FromSeconds(3);
        fixture.ToBackground();
        var deadline = fixture.Rig.Time.GetUtcNow() + TimeSpan.FromSeconds(5);

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.Stopping);
        fixture.WaitLog("moonlightQuit");
        fixture.Rig.Time.StepUntil(
            () => fixture.State is AppLifecycleState.NotRunning or AppLifecycleState.Failed,
            deadline,
            () => $"log: {string.Join(", ", fixture.Rig.Log.Messages())}.");

        Assert.Equal(AppLifecycleState.NotRunning, fixture.State);
        Assert.Equal("ProcessExited", fixture.Transition("stopping", "notRunning")!.Data!["cause"]);
        Assert.True(fixture.Rig.Time.GetUtcNow() < deadline, $"the stop ended at {fixture.Rig.Time.GetUtcNow()}, the deadline is {deadline}");
    }

    /// <summary>Ticket 3.5 (DW-385): the window goes and the client stays; a short deadline shortens the wait for it and the wait after the kill.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_client_left_without_its_window_gets_an_answer_before_a_short_stopping_deadline(bool survivesTheKill)
    {
        using var fixture = new Fixture(stoppingTimeout: 2);
        fixture.Rig.QuitRootExitsAfter = null;
        fixture.Rig.QuitExitCode = null;
        fixture.Rig.QuitRemovesWindowAfter = TimeSpan.FromMilliseconds(100);
        var process = fixture.ToBackground();
        process.IgnoreKill = survivesTheKill;
        var deadline = fixture.Rig.Time.GetUtcNow() + TimeSpan.FromSeconds(2);

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.Stopping);
        fixture.WaitLog("moonlightQuit");
        if (survivesTheKill)
        {
            // Ticket 2.12: the host fails the stop before the deadline, and the deadline gives Failed: the client still runs.
            // The answers are the one of the start, then the one of the stop.
            fixture.Rig.Time.StepUntil(
                () => fixture.Rig.Posted.Count(m => m is CommandCompleted or CommandFailed) >= 2,
                deadline,
                () => $"log: {string.Join(", ", fixture.Rig.Log.Messages())}.");

            Assert.Contains(fixture.Rig.Posted, m => m is CommandFailed);
            Assert.DoesNotContain(fixture.Rig.Posted, m => m is ProcessExited);
            Assert.Equal("quit", Assert.Single(fixture.Rig.Log.Entries, e => e.Msg == "appStopFailed").Data!["stage"]);
            fixture.AdvanceUntil(() => fixture.State == AppLifecycleState.Failed);
        }
        else
        {
            fixture.Rig.Time.StepUntil(
                () => fixture.State is AppLifecycleState.NotRunning or AppLifecycleState.Failed,
                deadline,
                () => $"log: {string.Join(", ", fixture.Rig.Log.Messages())}.");

            Assert.Equal(AppLifecycleState.NotRunning, fixture.State);
            Assert.Equal("ProcessExited", fixture.Transition("stopping", "notRunning")!.Data!["cause"]);
            Assert.Equal("quit", Assert.Single(fixture.Rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
        }

        Assert.Equal(1, process.KillCalls);
    }

    /// <summary>Ticket 2.12 (BUG-03, BUG-08): the client survives the stop of a hide: the tile stays with <c>appCloseFailed</c>.</summary>
    [Fact]
    public void A_hide_of_a_client_that_cannot_be_closed_keeps_the_tile()
    {
        using var fixture = new Fixture();
        fixture.Rig.QuitRootExitsAfter = null;
        fixture.Rig.IgnoreClose = true;
        var process = fixture.ToBackground();
        process.IgnoreKill = true;

        fixture.Loop.Post(new ChangeSetting("c1", new SetTileHidden(AppId, true)));
        fixture.WaitForState(AppLifecycleState.Stopping);
        fixture.WaitLog("moonlightQuit");
        fixture.AdvanceUntil(() => fixture.Rig.Posted.Count(m => m is CommandCompleted or CommandFailed) >= 2);

        Assert.IsType<CommandFailed>(fixture.Rig.Posted.Last(m => m is CommandCompleted or CommandFailed));
        Assert.DoesNotContain(fixture.Rig.Posted, m => m is ProcessExited);
        Assert.Equal(1, process.KillCalls);

        fixture.AdvanceUntil(() => !fixture.Results.IsEmpty);
        var result = Assert.Single(fixture.Results);
        Assert.Equal(("c1", false, SettingErrorCode.AppCloseFailed), (result.ChangeId, result.Ok, result.ErrorCode!.Value));
        Assert.Equal("Moonlight", result.Args!["name"]);
        fixture.WaitForState(AppLifecycleState.Failed);
        Assert.Empty(fixture.Writes);
    }

    /// <summary>The host, the router and the loop wired as in the composition root, over a fake world and a fake clock.</summary>
    // Ticket 3.7 (DW-307): the window of `quit` shows while the user is in MediaStation, and MediaStation is on top again within 2 s.
    [Fact]
    public void The_window_of_quit_is_minimized_and_MediaStation_shows_within_2_s()
    {
        using var fixture = new Fixture();
        fixture.Rig.QuitRootExitsAfter = null;
        fixture.Rig.QuitExitCode = null;
        var process = fixture.ToBackground();
        var closedAt = fixture.Elapsed;
        var before = fixture.Windows.Count;

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.Stopping);
        fixture.WaitLog("moonlightQuit");
        fixture.Rig.Windows.Add(new WindowInfo(901, fixture.Rig.QuitProcesses[0].Id, "Qt673QWindowIcon", Visible: true, HasOwner: false));
        fixture.AdvanceUntil(() => fixture.Windows.Skip(before).Any(command => command is ShowShell));

        var took = fixture.Elapsed - closedAt;
        Assert.True(took < TimeSpan.FromSeconds(2), $"MediaStation showed after {took}");
        var commands = fixture.Windows.Skip(before).ToList();
        var minimize = commands.FindIndex(command => command is MinimizeWindow { Hwnd: 901 });
        Assert.InRange(minimize, 0, commands.FindLastIndex(command => command is ShowShell) - 1);
        process.Exit();
        fixture.AdvanceUntil(() => fixture.State == AppLifecycleState.NotRunning);
    }

    private sealed class Fixture : IDisposable, IPreferencesPort
    {
        private readonly ConcurrentQueue<ShellSnapshot> _published = new();
        private readonly ConcurrentQueue<int> _unmutes = new();
        private readonly ConcurrentQueue<WindowCommand> _windowCommands = new();
        private readonly TimerScheduler _timers;
        private OrchestratorLoop? _loop;

        public Fixture(int stoppingTimeout = 45)
        {
            Rig = new MoonlightHostTests.Rig(MoonlightCli.WindowTimeout(30), stoppingTimeout: TimeSpan.FromSeconds(stoppingTimeout));
            var config = new LoadedConfig(
                new AppsConfig([new MoonlightApp(AppId, AppCategory.Game, "Moonlight", "moonlight.png", "alder", "Desktop")]),
                new InputConfig([], []),
                new Settings { StoppingTimeout = stoppingTimeout });
            _timers = new TimerScheduler(Rig.Time, message => _loop?.Post(message));
            var router = new CommandRouter(
                new Dictionary<AppType, IAppHostPort> { [AppType.Moonlight] = Rig.Port },
                new RecordingWindowManager(this),
                new RecordingAudioRouter(this),
                new InputHubRoutingPort(new InputRoutingState(), Rig.Log),
                new SilentKeyInjection(),
                _timers,
                new LogOskPort(Rig.Log),
                Rig.Log, autostart: new SilentAutostartPort(), preferences: this);
            _loop = new OrchestratorLoop(
                new CoreOrchestrator(config, Rig.Time), router.Dispatch, _published.Enqueue, _ => { }, Rig.Log, publishSettingResult: Results.Enqueue);
            Rig.Forward = message => _loop?.Post(message);
            _loop.Start();
            WaitFor(() => !_published.IsEmpty, "the startup snapshot");
        }

        public MoonlightHostTests.Rig Rig { get; }

        /// <summary>The answers to the settings screens, in order.</summary>
        public ConcurrentQueue<SettingResult> Results { get; } = new();

        /// <summary>The writes of the preferences that the Orchestrator asked for, in order.</summary>
        public ConcurrentQueue<ApplyPreferenceChange> Writes { get; } = new();

        public void Apply(ApplyPreferenceChange command) => Writes.Enqueue(command);

        public OrchestratorLoop Loop => _loop!;

        public IReadOnlyCollection<int> Unmutes => _unmutes;

        /// <summary>The window commands, in order.</summary>
        public IReadOnlyList<WindowCommand> Windows => _windowCommands.ToArray();

        /// <summary>How many <c>quit</c> processes had started when the last <see cref="UnmuteProcessTree"/> was executed.</summary>
        public int QuitStartsAtUnmute { get; private set; } = -1;

        public TimeSpan Elapsed => Rig.Time.GetUtcNow() - Rig.Started;

        public AppLifecycleState State => _published.LastOrDefault()?.Apps.Single().State ?? AppLifecycleState.NotRunning;

        /// <summary>Launches the tile, waits for the stream window, presses Home and returns the client process.</summary>
        public MoonlightHostTests.FakeProcess ToBackground()
        {
            var process = Rig.Prepare();
            Rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, SdlClass, Visible: true, HasOwner: false));
            Loop.Post(new LaunchApp(AppId));
            WaitForState(AppLifecycleState.Foreground);
            Loop.Post(new ContractAction(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 5));
            WaitForState(AppLifecycleState.Background);
            _unmutes.Clear();
            QuitStartsAtUnmute = -1;
            return process;
        }

        public void WaitForState(AppLifecycleState state) => WaitFor(() => State == state, $"the tile in {state}");

        /// <summary>Waits until the host has written a log entry with this message.</summary>
        public void WaitLog(string msg) => WaitFor(() => Rig.Log.Entries.Any(e => e.Msg == msg), $"the {msg} log entry");

        public void WaitFor(Func<bool> condition, string what)
        {
            TestWait.Until(condition, () => $"Timed out waiting for {what}; log: {string.Join(", ", Rig.Log.Messages())}.");
        }

        /// <summary>Moves the fake clock in 100 ms steps (the host's poll interval) until <paramref name="done"/> holds.</summary>
        public void AdvanceUntil(Func<bool> done)
        {
            TestWait.AdvanceUntil(Rig.Time, done, MoonlightHostTests.Rig.AdvanceLimit, () => $"log: {string.Join(", ", Rig.Log.Messages())}.");
        }

        public LogEntry? Transition(string from, string to) => Rig.Log.Entries.FirstOrDefault(e =>
            e.Msg == "appStateChanged"
            && string.Equals(e.Data!["from"]?.ToString(), from, StringComparison.OrdinalIgnoreCase)
            && string.Equals(e.Data["to"]?.ToString(), to, StringComparison.OrdinalIgnoreCase));

        public IReadOnlyList<string> StateTrail() => Rig.Log.Entries
            .Where(e => e.Msg == "appStateChanged")
            .Select(e => char.ToLowerInvariant(e.Data!["to"]!.ToString()![0]) + e.Data["to"]!.ToString()![1..])
            .ToArray();

        public void Dispose()
        {
            Rig.Time.Advance(TimeSpan.FromMinutes(1));
            _loop?.Dispose();
            _timers.Dispose();
        }

        private void Unmuted(int rootPid)
        {
            _unmutes.Enqueue(rootPid);
            QuitStartsAtUnmute = Rig.QuitStarts.Count;
        }

        private sealed class RecordingWindowManager(Fixture fixture) : IWindowManagerPort
        {
            public void Execute(WindowCommand command) => fixture._windowCommands.Enqueue(command);
        }

        private sealed class RecordingAudioRouter(Fixture fixture) : IAudioRouterPort
        {
            public void Execute(AudioCommand command)
            {
                if (command is UnmuteProcessTree unmute)
                {
                    fixture.Unmuted(unmute.RootPid);
                }
            }
        }
    }

    private sealed class SilentKeyInjection : IKeyInjectionPort
    {
        public void Execute(SendKey command)
        {
        }
    }
}
