using System.Collections.Concurrent;
using System.ComponentModel;
using MediaStation.App.Hosts;
using MediaStation.App.Hosts.Native;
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
using ContractAction = MediaStation.Core.Contracts.Action;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 11.20 (F1, F2): a <c>native</c> tile under the real <see cref="OrchestratorLoop"/> and <see cref="CommandRouter"/>, with the real
/// <c>NativeAppHost</c> on the fake process, windows and clock of <see cref="NativeAppHostTests.Rig"/>. The assertions read the log and the published
/// snapshots: a MediaStation restart over a live single-instance app, and a start whose window never comes.
/// </summary>
public class NativeAppLoopTests
{
    private const string AppId = "plex";
    private const string Exe = @"C:\Apps\Plex\Plex.exe";

    // The entry of the loop: the live process of a test that adopts one has its arguments (ticket 2.11).
    private static readonly NativeApp Entry = new(AppId, AppCategory.Video, "Plex", "plex.png", Exe);

    /// <summary>
    /// F1: the startup probe is held at its process snapshot, the user's OK arrives first and adopts the live app. The tile goes
    /// <c>starting → foreground</c>, no second process starts, and nothing is logged as a warning (no <c>exitedBeforeWindow</c>).
    /// </summary>
    [Fact]
    public void A_quick_ok_after_a_restart_over_a_live_app_adopts_it_and_starts_no_second_instance()
    {
        var rig = new NativeAppHostTests.Rig(Entry) { BlockFirstImagePaths = true };
        rig.Adoptable(700);
        using var fixture = new Fixture(rig, startingTimeout: 30);
        Assert.True(rig.ImagePathsEntered.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken), "the startup probe did not reach its snapshot");

        fixture.Loop.Post(new LaunchApp(AppId));
        fixture.WaitForState(AppLifecycleState.Foreground);
        rig.ReleaseImagePaths.Set();
        Thread.Sleep(200);

        Assert.Empty(rig.Starts);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg is "appLaunch" or "nativeStartFailed");
        Assert.Equal(true, Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached").Data!["adopted"]);
        Assert.Equal(["starting", "foreground"], fixture.StateTrail());
        Assert.Empty(fixture.WarningsAndErrors());
        Assert.Equal(AppLifecycleState.Foreground, fixture.LastState);
    }

    /// <summary>F2: no window comes. The failure is the host's <c>WindowNotFound</c>, before the <c>Starting</c> deadline, so the tile does not end in <c>TimerElapsed</c>.</summary>
    [Theory]
    [InlineData(30, 20)]
    [InlineData(10, 8)]
    public void No_window_enters_failed_with_window_not_found_before_the_starting_deadline(int startingTimeout, int windowSeconds)
    {
        var rig = new NativeAppHostTests.Rig(windowTimeout: HostWindow.Timeout(startingTimeout));
        var process = rig.Prepare();
        using var fixture = new Fixture(rig, startingTimeout);

        fixture.Loop.Post(new LaunchApp(AppId));
        fixture.WaitForLog("appLaunch");
        fixture.AdvanceUntil(
            () => rig.Log.Entries.Any(e => e.Msg == "commandFailed"),
            TimeSpan.FromSeconds(startingTimeout) - TimeSpan.FromMilliseconds(200));
        fixture.WaitForState(AppLifecycleState.Failed);

        var elapsed = fixture.Elapsed;
        Assert.True(elapsed >= TimeSpan.FromSeconds(windowSeconds), $"failed after {elapsed}");
        Assert.True(elapsed < TimeSpan.FromSeconds(startingTimeout), $"failed after {elapsed}, the Starting deadline is {startingTimeout} s");
        var failure = Assert.Single(rig.Log.Entries, e => e.Msg == "commandFailed");
        Assert.Equal(ErrorCode.WindowNotFound, failure.Data!["errorCode"]);
        var transition = Assert.Single(rig.Log.Entries, e => e.Msg == "appStateChanged" && Equals(e.Data!["to"], AppLifecycleState.Failed));
        Assert.Equal(nameof(CommandFailed), transition.Data!["cause"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Data is not null && e.Data.Values.Any(v => Equals(v?.ToString(), "TimerElapsed")));
        Assert.Equal("windowTimeout", Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed").Data!["reason"]);
        Assert.Equal(1, process.KillCalls);
        Assert.Equal(["starting", "failed"], fixture.StateTrail());
    }

    /// <summary>DW-386: a missing <c>exe</c> gives one warning, without a stack and without an error entry.</summary>
    [Fact]
    public void A_start_of_a_missing_exe_writes_exactly_one_warning_and_no_error()
    {
        var rig = new NativeAppHostTests.Rig { StartException = new Win32Exception(2) };
        using var fixture = new Fixture(rig, startingTimeout: 30);

        fixture.Loop.Post(new LaunchApp(AppId));
        fixture.WaitFor(() => fixture.StateTrail().Count >= 2, "the end of the start");
        Thread.Sleep(200);

        var warning = Assert.Single(fixture.WarningsAndErrors());
        Assert.Equal("commandFailed", warning.Msg);
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal(ErrorCode.ClientNotFound, warning.Data!["errorCode"]);
        Assert.Equal(["starting", "unavailable"], fixture.StateTrail());
        Assert.Equal(AppLifecycleState.Unavailable, fixture.LastState);
        var transition = Assert.Single(rig.Log.Entries, e => e.Msg == "appStateChanged" && Equals(e.Data!["to"], AppLifecycleState.Unavailable));
        Assert.Equal((LogLevel.Info, "programMissing"), (transition.Level, transition.Data!["reason"]));
    }

    // Ticket 2.7: a program of the Store.
    private static readonly StoreApp Store = new(AppId, AppCategory.Video, "Contoso", string.Empty, "Contoso.App_0123456789abc!App");

    /// <summary>E02-REQ-19, DW-386: an activation of a program that Windows does not know gives one warning and the state <c>programMissing</c>.</summary>
    [Fact]
    public void A_start_of_a_missing_program_of_the_store_writes_exactly_one_warning_and_no_error()
    {
        var rig = new NativeAppHostTests.Rig(Store)
        {
            OnActivate = static _ => new StoreActivation(unchecked((int)0x80270254), 0),
            IsStoreAppMissing = static _ => true,
        };
        using var fixture = new Fixture(rig, startingTimeout: 30, entry: Store);

        fixture.Loop.Post(new LaunchApp(AppId));
        fixture.WaitFor(() => fixture.StateTrail().Count >= 2, "the end of the start");
        Thread.Sleep(200);

        var warning = Assert.Single(fixture.WarningsAndErrors());
        Assert.Equal((LogLevel.Warn, "commandFailed"), (warning.Level, warning.Msg));
        Assert.Equal(["starting", "unavailable"], fixture.StateTrail());
        var transition = Assert.Single(rig.Log.Entries, e => e.Msg == "appStateChanged" && Equals(e.Data!["to"], AppLifecycleState.Unavailable));
        Assert.Equal("programMissing", transition.Data!["reason"]);
    }

    /// <summary>E02-REQ-21: an activation error gives the tile <c>Failed</c> and one warning of the host about the start.</summary>
    [Fact]
    public void A_start_with_an_activation_error_ends_failed_with_one_warning_of_the_host()
    {
        var rig = new NativeAppHostTests.Rig(Store) { OnActivate = static _ => new StoreActivation(unchecked((int)0x80270254), 0) };
        using var fixture = new Fixture(rig, startingTimeout: 30, entry: Store);

        fixture.Loop.Post(new LaunchApp(AppId));
        fixture.WaitForState(AppLifecycleState.Failed);
        Thread.Sleep(200);

        Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed");
        Assert.DoesNotContain(fixture.WarningsAndErrors(), e => e.Level > LogLevel.Warn);
        Assert.Equal(["starting", "failed"], fixture.StateTrail());
    }

    /// <summary>Ticket 3.5 (DW-385): the close of a program that ignores <c>WM_CLOSE</c> ends before a short <c>Stopping</c> deadline.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void A_short_stopping_timeout_ends_the_stop_with_the_exit_before_the_deadline(int stoppingTimeout)
    {
        var rig = new NativeAppHostTests.Rig(stoppingTimeout: TimeSpan.FromSeconds(stoppingTimeout)) { IgnoreClose = true };
        var process = rig.Prepare();
        rig.AddWindow(process.Id);
        using var fixture = new Fixture(rig, startingTimeout: 30, stoppingTimeout);
        fixture.Loop.Post(new LaunchApp(AppId));
        fixture.WaitForState(AppLifecycleState.Foreground);
        fixture.Loop.Post(new ContractAction(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 5));
        fixture.WaitForState(AppLifecycleState.Background);
        var closedAt = rig.Time.GetUtcNow();
        var deadline = closedAt + TimeSpan.FromSeconds(stoppingTimeout);

        fixture.Loop.Post(new CloseApp(AppId));
        fixture.WaitForState(AppLifecycleState.Stopping);
        fixture.WaitFor(() => rig.PostedCloses.Count > 0, "the WM_CLOSE of the stop");
        rig.Time.StepUntil(
            () => fixture.LastState is AppLifecycleState.NotRunning or AppLifecycleState.Failed,
            deadline,
            () => $"log: {string.Join(", ", rig.Log.Messages())}.");

        Assert.Equal(AppLifecycleState.NotRunning, fixture.LastState);
        Assert.True(rig.Time.GetUtcNow() < deadline, $"the stop ended {rig.Time.GetUtcNow() - closedAt} after the close");
        Assert.Equal(1, process.KillCalls);
    }

    /// <summary>Ticket 2.12 (BUG-03, BUG-04): the program survives the stop of a hide: the tile stays with <c>appCloseFailed</c>, also the second time.</summary>
    [Fact]
    public void A_hide_of_a_program_that_cannot_be_closed_keeps_the_tile() => KeepsTheTile(new SetTileHidden(AppId, true), own: false);

    /// <summary>Ticket 2.12 (BUG-03, BUG-04): the same for the removal of an own tile.</summary>
    [Fact]
    public void A_removal_of_a_program_that_cannot_be_closed_keeps_the_tile() => KeepsTheTile(new RemoveTile(AppId), own: true);

    /// <summary>
    /// Ticket 2.12 (BUG-06, BUG-07): a restart of a program that survives the stop starts no second copy; its end after the deadline makes the tile
    /// not running.
    /// </summary>
    [Fact]
    public void A_restart_of_a_program_that_cannot_be_closed_starts_no_second_copy()
    {
        var rig = new NativeAppHostTests.Rig(Entry) { IgnoreClose = true };
        var process = rig.Prepare();
        process.IgnoreKill = true;
        rig.AddWindow(process.Id);
        using var fixture = new Fixture(rig, startingTimeout: 30);
        fixture.ToBackground();

        fixture.Loop.Post(new RestartApp(AppId));
        fixture.AdvanceUntil(() => Answers(rig).Count >= 2, fixture.Elapsed + TimeSpan.FromSeconds(40));
        Assert.IsType<CommandFailed>(Answers(rig)[1]);
        fixture.AdvanceUntil(() => fixture.LastState == AppLifecycleState.Failed, fixture.Elapsed + TimeSpan.FromSeconds(60));
        Assert.Single(rig.Starts);

        process.Exit();
        fixture.WaitForState(AppLifecycleState.NotRunning);

        Assert.Single(rig.Starts);
        Assert.Single(rig.Posted, message => message is ProcessExited);
    }

    /// <summary>Ticket 2.12 (BUG-07): the program ends after the failed stop and before the deadline: the hide that waits is written.</summary>
    [Fact]
    public void A_program_that_ends_before_the_deadline_lets_the_waiting_hide_write()
    {
        var rig = new NativeAppHostTests.Rig(Entry) { IgnoreClose = true };
        var process = rig.Prepare();
        process.IgnoreKill = true;
        rig.AddWindow(process.Id);
        using var fixture = new Fixture(rig, startingTimeout: 30, settings: true);
        fixture.ToBackground();

        fixture.Loop.Post(new ChangeSetting("c1", new SetTileHidden(AppId, true)));
        fixture.AdvanceUntil(() => Answers(rig).Count >= 2, fixture.Elapsed + TimeSpan.FromSeconds(40));
        Assert.IsType<CommandFailed>(Answers(rig)[1]);
        Assert.Empty(fixture.Writes);

        process.Exit();
        fixture.WaitForState(AppLifecycleState.NotRunning);
        fixture.WaitFor(() => fixture.Writes.Count > 0, "the write of the hide");

        Assert.Equal(new TileHiddenPreference(AppId, true), Assert.Single(fixture.Writes).Change);
    }

    /// <summary>Ticket 2.12 (INV-8): a stop that cannot end does not hold the close of MediaStation: the loop goes away with no step of the clock.</summary>
    [Fact]
    public async Task Closing_MediaStation_does_not_wait_for_a_stop_that_cannot_end()
    {
        var rig = new NativeAppHostTests.Rig(Entry) { IgnoreClose = true };
        var process = rig.Prepare();
        process.IgnoreKill = true;
        rig.AddWindow(process.Id);
        var fixture = new Fixture(rig, startingTimeout: 30);
        try
        {
            fixture.ToBackground();
            fixture.Loop.Post(new CloseApp(AppId));
            fixture.WaitForState(AppLifecycleState.Stopping);
            fixture.WaitFor(() => rig.PostedCloses.Count > 0, "the WM_CLOSE of the stop");

            var closing = Task.Run(fixture.Close, TestContext.Current.CancellationToken);

            // A close that waited for the stop would end in a TimeoutException here: the clock does not move.
            await closing.WaitAsync(TestWait.HangGuard, TestContext.Current.CancellationToken);
            Assert.Single(Answers(rig));
        }
        finally
        {
            fixture.Dispose();
        }
    }

    // The answers of the host: the one of the start, then one of each stop.
    private static List<IOrchestratorMessage> Answers(NativeAppHostTests.Rig rig) =>
        rig.Posted.Where(message => message is CommandCompleted or CommandFailed).ToList();

    private static void KeepsTheTile(SettingChange change, bool own)
    {
        var rig = new NativeAppHostTests.Rig(Entry) { IgnoreClose = true };
        var process = rig.Prepare();
        process.IgnoreKill = true;
        rig.AddWindow(process.Id);
        using var fixture = new Fixture(rig, startingTimeout: 30, own: own, settings: true);
        fixture.ToBackground();

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            fixture.Loop.Post(new ChangeSetting($"c{attempt}", change));

            // The host answers the stop before the Stopping deadline of 45 s.
            var answers = attempt + 1;
            fixture.AdvanceUntil(() => Answers(rig).Count >= answers, fixture.Elapsed + TimeSpan.FromSeconds(40));
            Assert.IsType<CommandFailed>(Answers(rig)[attempt]);
            Assert.DoesNotContain(rig.Posted, message => message is ProcessExited);
            Assert.Equal(attempt, process.KillCalls);
            Assert.Equal(AppLifecycleState.Stopping, fixture.LastState);

            fixture.AdvanceUntil(() => fixture.Results.Count >= attempt, fixture.Elapsed + TimeSpan.FromSeconds(60));
            var result = fixture.Results[attempt - 1];
            Assert.Equal(($"c{attempt}", false, SettingErrorCode.AppCloseFailed), (result.ChangeId, result.Ok, result.ErrorCode!.Value));
            Assert.Equal("Plex", result.Args!["name"]);
            fixture.WaitForState(AppLifecycleState.Failed);
        }

        Assert.Empty(fixture.Writes);
        Assert.Single(rig.Starts);
    }

    /// <summary>The host, the router and the loop wired as in the composition root, over a fake world and a fake clock.</summary>
    private sealed class Fixture : IDisposable, IPreferencesPort
    {
        private readonly ConcurrentQueue<ShellSnapshot> _published = new();
        private readonly ConcurrentQueue<SettingResult> _results = new();
        private readonly ConcurrentQueue<ApplyPreferenceChange> _writes = new();
        private readonly TimerScheduler _timers;
        private readonly NativeAppHostTests.Rig _rig;
        private OrchestratorLoop? _loop;

        public Fixture(
            NativeAppHostTests.Rig rig, int startingTimeout, int stoppingTimeout = 45, NativeApp? entry = null, bool own = false, bool settings = false)
        {
            _rig = rig;
            var config = new LoadedConfig(
                new AppsConfig([entry ?? Entry]),
                new InputConfig([], []),
                new Settings { StartingTimeout = startingTimeout, StoppingTimeout = stoppingTimeout });
            if (settings)
            {
                config = config with
                {
                    Preferences = new Preferences(UiLanguage.Pl, "Eliza", new WizardPreference(WizardState.Done, null))
                    {
                        OwnApps = own ? [entry ?? Entry] : [],
                    },
                };
            }

            _timers = new TimerScheduler(rig.Time, message => _loop?.Post(message));
            var router = new CommandRouter(
                new Dictionary<AppType, IAppHostPort> { [AppType.Native] = rig.Port },
                new LogWindowManagerPort(rig.Log),
                new SilentAudioRouter(),
                new InputHubRoutingPort(new InputRoutingState(), rig.Log),
                new SilentKeyInjection(),
                _timers,
                new LogOskPort(rig.Log),
                rig.Log, autostart: new SilentAutostartPort(), preferences: this);
            _loop = new OrchestratorLoop(
                new CoreOrchestrator(config, rig.Time), router.Dispatch, _published.Enqueue, _ => { }, rig.Log, publishSettingResult: _results.Enqueue);
            rig.Forward = message => _loop?.Post(message);
            _loop.Start();
            WaitFor(() => !_published.IsEmpty, "the startup snapshot");
        }

        public OrchestratorLoop Loop => _loop!;

        /// <summary>The answers to the settings screens, in order.</summary>
        public IReadOnlyList<SettingResult> Results => _results.ToArray();

        /// <summary>The writes of the preferences that the Orchestrator asked for, in order.</summary>
        public IReadOnlyList<ApplyPreferenceChange> Writes => _writes.ToArray();

        public void Apply(ApplyPreferenceChange command) => _writes.Enqueue(command);

        /// <summary>Launches the tile, waits for its window and presses Home.</summary>
        public void ToBackground()
        {
            Loop.Post(new LaunchApp(AppId));
            WaitForState(AppLifecycleState.Foreground);
            Loop.Post(new ContractAction(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 5));
            WaitForState(AppLifecycleState.Background);
        }

        /// <summary>The close of MediaStation: the loop and the timers go away, the fake clock does not move.</summary>
        public void Close()
        {
            _loop?.Dispose();
            _loop = null;
            _timers.Dispose();
        }

        /// <summary>Fake time since the rig was created.</summary>
        public TimeSpan Elapsed => _rig.Time.GetUtcNow() - _rig.Started;

        public AppLifecycleState? LastState => _published.LastOrDefault()?.Apps.Single().State;

        public void WaitForState(AppLifecycleState state) => WaitFor(() => LastState == state, $"the tile in {state}");

        public void WaitForLog(string msg) => WaitFor(() => _rig.Log.Entries.Any(e => e.Msg == msg), $"log entry {msg}");

        public void WaitFor(Func<bool> condition, string what)
        {
            TestWait.Until(condition, () => $"Timed out waiting for {what}; log: {string.Join(", ", _rig.Log.Messages())}.");
        }

        /// <summary>
        /// Moves the fake clock in 100 ms steps (the host's poll interval) until <paramref name="done"/> holds, but never to <paramref name="limit"/>
        /// (fake time since the rig was created) or past it: there the clock stops and only real time passes, so a host thread lagging under load
        /// finishes its work instead of the fake clock reaching the <c>Starting</c> deadline first (TimerElapsed instead of the host's CommandFailed).
        /// </summary>
        public void AdvanceUntil(Func<bool> done, TimeSpan limit)
        {
            TestWait.AdvanceUntilLimit(_rig.Time, _rig.Started, done, limit, () => $"log: {string.Join(", ", _rig.Log.Messages())}.");
        }

        public IReadOnlyList<LogEntry> WarningsAndErrors() => _rig.Log.Entries.Where(e => e.Level >= LogLevel.Warn).ToArray();

        /// <summary>The states the tile went through, from the <c>appStateChanged</c> entries (the first one is the state after <c>NotRunning</c>).</summary>
        public IReadOnlyList<string> StateTrail() => _rig.Log.Entries
            .Where(e => e.Msg == "appStateChanged")
            .Select(e => char.ToLowerInvariant(e.Data!["to"]!.ToString()![0]) + e.Data["to"]!.ToString()![1..])
            .ToArray();

        public void Dispose()
        {
            // A failed test can leave the host's poll thread in a fake-clock delay: a long step ends that wait before the loop goes away.
            _rig.ReleaseImagePaths.Set();
            _rig.Time.Advance(TimeSpan.FromMinutes(1));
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
