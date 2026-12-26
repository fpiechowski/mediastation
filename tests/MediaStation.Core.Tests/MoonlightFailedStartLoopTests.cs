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
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 10.4: a <c>moonlight</c> tile whose host has nothing to run ends in <c>Failed</c> with exactly one warning and leaves through
/// <c>CloseApp</c> in seconds. The real <see cref="MoonlightHost"/> (on the fake process, windows and clock of <see cref="MoonlightHostTests.Rig"/>)
/// runs under the real <see cref="OrchestratorLoop"/> and <see cref="CommandRouter"/>, and the assertions read the log and the published snapshots.
/// </summary>
public class MoonlightFailedStartLoopTests
{
    private const string AppId = "moonlight-pc";
    private const string QtClass = "Qt6QWindowIcon";

    [Fact]
    public void A_missing_client_enters_failed_with_one_warning_and_close_returns_to_not_running_without_time_passing()
    {
        using var fixture = new Fixture(startingTimeout: 30);
        fixture.Rig.ExistingFiles = [];

        fixture.Loop.Post(new LaunchApp(AppId));
        fixture.WaitForState(AppLifecycleState.Failed);

        var warning = fixture.CommandFailedWarning();
        Assert.Equal("commandFailed", warning.Msg);
        Assert.Equal(ErrorCode.ClientNotFound, warning.Data!["errorCode"]);
        Assert.Equal(nameof(CommandFailed), fixture.Transition("starting", "failed")!.Data!["cause"]);
        fixture.WaitForLog("moonlightStartFailed");
        var hostEntry = Assert.Single(fixture.Rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal(LogLevel.Info, hostEntry.Level);
        Assert.Equal("clientNotFound", hostEntry.Data!["reason"]);
        Assert.Empty(fixture.Rig.Starts);
        Assert.DoesNotContain(fixture.Rig.Log.Entries, e => e.Msg == "appLaunch");
        Assert.Equal(TimeSpan.Zero, fixture.Elapsed);

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.NotRunning);

        Assert.Equal(TimeSpan.Zero, fixture.Elapsed);
        Assert.Equal(2, fixture.WarningsAndErrors().Count);
        Assert.Equal(["starting", "failed", "stopping", "notRunning"], fixture.StateTrail());
    }

    /// <summary>
    /// An unreachable stream host: only the Qt connection window shows up. The failure comes from the host after <c>startingTimeout − 2 s</c>
    /// (at most 20 s), before the <c>Starting</c> deadline, and Close does not wait for <c>stoppingTimeout</c>.
    /// </summary>
    [Theory]
    [InlineData(30, 20)]
    [InlineData(10, 8)]
    public void No_stream_window_enters_failed_before_the_starting_deadline_and_close_needs_no_time(int startingTimeout, int windowSeconds)
    {
        using var fixture = new Fixture(startingTimeout);
        var process = fixture.Rig.Prepare();
        fixture.Rig.Windows.Add(new WindowInfo(901, process.Id, QtClass, Visible: true, HasOwner: false));

        fixture.Loop.Post(new LaunchApp(AppId));
        fixture.WaitForLog("appLaunch");
        fixture.AdvanceUntil(
            () => fixture.Rig.Log.Entries.Any(e => e.Msg == "commandFailed"),
            TimeSpan.FromSeconds(startingTimeout) - TimeSpan.FromMilliseconds(200));
        fixture.WaitForState(AppLifecycleState.Failed);

        var elapsed = fixture.Elapsed;
        Assert.True(elapsed >= TimeSpan.FromSeconds(windowSeconds), $"failed after {elapsed}");
        Assert.True(elapsed < TimeSpan.FromSeconds(startingTimeout), $"failed after {elapsed}, the Starting deadline is {startingTimeout} s");
        var warning = fixture.CommandFailedWarning();
        Assert.Equal("commandFailed", warning.Msg);
        Assert.Equal(ErrorCode.WindowNotFound, warning.Data!["errorCode"]);
        Assert.Equal(nameof(CommandFailed), fixture.Transition("starting", "failed")!.Data!["cause"]);
        fixture.WaitForLog("moonlightStartFailed");
        Assert.Equal(LogLevel.Info, Assert.Single(fixture.Rig.Log.Entries, e => e.Msg == "moonlightStartFailed").Level);
        Assert.Equal(1, process.KillCalls);

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.NotRunning);

        Assert.Equal(elapsed, fixture.Elapsed);
        Assert.Equal(2, fixture.WarningsAndErrors().Count);
        Assert.Equal(["starting", "failed", "stopping", "notRunning"], fixture.StateTrail());
    }

    /// <summary>
    /// Ticket 3.5 (DW-304, DW-305): the shortest deadlines and a client log that takes longer to read than the margin. The clock moves only to the
    /// timers of the host, so only the delay of the log seam can carry it past the <c>Starting</c> deadline.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(10)]
    public void A_slow_client_log_does_not_hide_the_cause_of_a_failed_start(int startingTimeout)
    {
        using var fixture = new Fixture(startingTimeout);
        fixture.Rig.ClientLogDelay = TimeSpan.FromSeconds(3);
        var process = fixture.Rig.Prepare();
        fixture.Rig.Windows.Add(new WindowInfo(901, process.Id, QtClass, Visible: true, HasOwner: false));

        fixture.Loop.Post(new LaunchApp(AppId));
        fixture.WaitForLog("appLaunch");
        fixture.Rig.Time.StepUntil(
            () => fixture.Rig.Log.Entries.Any(e => e.Msg == "moonlightStartFailed") && fixture.Rig.Log.Entries.Any(e => e.Msg == "commandFailed"),
            fixture.Rig.Started + TimeSpan.FromSeconds(startingTimeout),
            () => $"log: {string.Join(", ", fixture.Rig.Log.Messages())}.");
        fixture.WaitForState(AppLifecycleState.Failed);

        Assert.Equal(nameof(CommandFailed), fixture.Transition("starting", "failed")!.Data!["cause"]);
        var warning = fixture.CommandFailedWarning();
        Assert.Equal(ErrorCode.WindowNotFound, warning.Data!["errorCode"]);
        Assert.Equal(1, process.KillCalls);
    }

    [Fact]
    public void Restart_from_failed_with_a_missing_client_fails_again_with_one_new_warning()
    {
        using var fixture = new Fixture(startingTimeout: 30);
        fixture.Rig.ExistingFiles = [];
        fixture.Loop.Post(new LaunchApp(AppId));
        fixture.WaitForState(AppLifecycleState.Failed);

        fixture.Loop.Post(new RestartApp(AppId));
        fixture.WaitFor(() => fixture.StateTrail().Count(state => state == "failed") >= 2, "the second Failed");

        // Each failure is two warnings since DW-175: the commandFailed of the host and the appStateChanged to failed of the loop.
        var warnings = fixture.WarningsAndErrors();
        Assert.Equal(4, warnings.Count);
        var commandFailures = warnings.Where(w => w.Msg == "commandFailed").ToArray();
        Assert.Equal(2, commandFailures.Length);
        Assert.All(commandFailures, w => Assert.Equal(ErrorCode.ClientNotFound, w.Data!["errorCode"]));
        Assert.Equal(2, warnings.Count(w => w.Msg == "appStateChanged" && Equals(w.Data!["to"], AppLifecycleState.Failed)));
        Assert.Equal(["starting", "failed", "stopping", "starting", "failed"], fixture.StateTrail());
        Assert.Equal(TimeSpan.Zero, fixture.Elapsed);
    }

    /// <summary>The host, the router and the loop wired as in the composition root, over a fake world and a fake clock.</summary>
    private sealed class Fixture : IDisposable
    {
        private readonly ConcurrentQueue<ShellSnapshot> _published = new();
        private readonly TimerScheduler _timers;
        private OrchestratorLoop? _loop;

        public Fixture(int startingTimeout)
        {
            Rig = new MoonlightHostTests.Rig(MoonlightCli.WindowTimeout(startingTimeout));
            var config = new LoadedConfig(
                new AppsConfig([new MoonlightApp(AppId, AppCategory.Game, "Moonlight", "moonlight.png", "alder", "Desktop")]),
                new InputConfig([], []),
                new Settings { StartingTimeout = startingTimeout });
            _timers = new TimerScheduler(Rig.Time, message => _loop?.Post(message));
            var router = new CommandRouter(
                new Dictionary<AppType, IAppHostPort> { [AppType.Moonlight] = Rig.Port },
                new LogWindowManagerPort(Rig.Log),
                new SilentAudioRouter(),
                new InputHubRoutingPort(new InputRoutingState(), Rig.Log),
                new SilentKeyInjection(),
                _timers,
                new LogOskPort(Rig.Log),
                Rig.Log, autostart: new SilentAutostartPort());
            _loop = new OrchestratorLoop(new CoreOrchestrator(config, Rig.Time), router.Dispatch, _published.Enqueue, _ => { }, Rig.Log);
            Rig.Forward = message => _loop?.Post(message);
            _loop.Start();
            WaitFor(() => !_published.IsEmpty, "the startup snapshot");
        }

        public MoonlightHostTests.Rig Rig { get; }

        public OrchestratorLoop Loop => _loop!;

        /// <summary>Fake time since the rig was created.</summary>
        public TimeSpan Elapsed => Rig.Time.GetUtcNow() - Rig.Started;

        public void WaitForState(AppLifecycleState state) =>
            WaitFor(() => _published.LastOrDefault()?.Apps.Single().State == state, $"the tile in {state}");

        public void WaitForLog(string msg) => WaitFor(() => Rig.Log.Entries.Any(e => e.Msg == msg), $"log entry {msg}");

        public void WaitFor(Func<bool> condition, string what)
        {
            TestWait.Until(condition, () => $"Timed out waiting for {what}; log: {string.Join(", ", Rig.Log.Messages())}.");
        }

        /// <summary>
        /// Moves the fake clock in 100 ms steps (the host's poll interval) until <paramref name="done"/> holds, but never to <paramref name="limit"/>
        /// (fake time since the rig was created) or past it: there the clock stops and only real time passes, so a host thread lagging under load
        /// finishes its work instead of the fake clock reaching the <c>Starting</c> deadline first (TimerElapsed instead of the host's CommandFailed).
        /// </summary>
        public void AdvanceUntil(Func<bool> done, TimeSpan limit)
        {
            TestWait.AdvanceUntilLimit(Rig.Time, Rig.Started, done, limit, () => $"log: {string.Join(", ", Rig.Log.Messages())}.");
        }

        public IReadOnlyList<LogEntry> WarningsAndErrors() => Rig.Log.Entries.Where(e => e.Level >= LogLevel.Warn).ToArray();

        /// <summary>
        /// A failed start leaves two warnings (AD-14, "Wejście w Failed"): the <c>commandFailed</c> of the host and the <c>appStateChanged</c> to
        /// <c>failed</c> of the loop (DW-175). Returns the <c>commandFailed</c> one after checking the other.
        /// </summary>
        public LogEntry CommandFailedWarning()
        {
            var entries = WarningsAndErrors();
            Assert.Equal(2, entries.Count);
            var stateChange = Assert.Single(entries, e => e.Msg == "appStateChanged");
            Assert.Equal(LogLevel.Warn, stateChange.Level);
            Assert.Equal(AppLifecycleState.Failed, stateChange.Data!["to"]);
            return Assert.Single(entries, e => e.Msg == "commandFailed");
        }

        /// <summary>The <c>appStateChanged</c> entry from <paramref name="from"/> to <paramref name="to"/>, or <c>null</c>.</summary>
        public LogEntry? Transition(string from, string to) => Rig.Log.Entries.FirstOrDefault(e =>
            e.Msg == "appStateChanged"
            && string.Equals(e.Data!["from"]?.ToString(), from, StringComparison.OrdinalIgnoreCase)
            && string.Equals(e.Data["to"]?.ToString(), to, StringComparison.OrdinalIgnoreCase));

        /// <summary>The states the tile went through, from the <c>appStateChanged</c> entries (the first one is the state after <c>NotRunning</c>).</summary>
        public IReadOnlyList<string> StateTrail() => Rig.Log.Entries
            .Where(e => e.Msg == "appStateChanged")
            .Select(e => char.ToLowerInvariant(e.Data!["to"]!.ToString()![0]) + e.Data["to"]!.ToString()![1..])
            .ToArray();

        public void Dispose()
        {
            // A failed test can leave the host's poll thread in a fake-clock delay: a long step ends that wait before the loop goes away.
            Rig.Time.Advance(TimeSpan.FromMinutes(1));
            _loop?.Dispose();
            _timers.Dispose();
        }
    }

    private sealed class SilentAudioRouter : IAudioRouterPort
    {
        public void Execute(AudioCommand command)
        {
        }
    }

    private sealed class SilentKeyInjection : IKeyInjectionPort
    {
        public void Execute(SendKey command)
        {
        }
    }
}
