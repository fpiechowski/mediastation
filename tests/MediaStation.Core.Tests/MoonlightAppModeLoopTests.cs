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
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Backlog-30: the tile in app mode through the real <see cref="MoonlightHost"/> (on the fake world of <see cref="MoonlightHostTests.Rig"/>), the real
/// <see cref="CommandRouter"/> and <see cref="OrchestratorLoop"/>. The surface is the snapshot of the shell: the client ending with code 0 leaves the tile
/// in <c>NotRunning</c> without a warning, another code leaves it in <c>Failed</c>, and a swap of the Qt and SDL windows changes nothing in the snapshot.
/// </summary>
public class MoonlightAppModeLoopTests
{
    private const string AppId = "moonlight-pc";
    private const string QtClass = "Qt673QWindowIcon";
    private const string SdlClass = "SDL_app";

    [Fact]
    public void A_client_that_ends_with_code_zero_leaves_the_tile_in_not_running_without_a_warning()
    {
        using var fixture = new Fixture();
        var process = fixture.ToForeground();

        process.ExitCodeValue = 0;
        process.Exit();
        fixture.WaitForState(AppLifecycleState.NotRunning);

        Assert.Equal(["starting", "foreground", "notRunning"], fixture.StateTrail());
        var transition = Assert.IsType<LogEntry>(fixture.Transition("foreground", "notRunning"));
        Assert.Equal("ProcessExited", transition.Data!["cause"]);
        Assert.Equal(LogLevel.Info, transition.Level);
        Assert.DoesNotContain(fixture.Rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        Assert.Equal(1, fixture.ForgetCalls);
        Assert.Equal(AppId, fixture.Snapshot!.FocusRequest!.Target);
    }

    [Fact]
    public void A_client_that_ends_with_another_code_leaves_the_tile_in_failed()
    {
        using var fixture = new Fixture();
        var process = fixture.ToForeground();

        process.ExitCodeValue = 1;
        process.Exit();
        fixture.WaitForState(AppLifecycleState.Failed);

        Assert.Equal(["starting", "foreground", "failed"], fixture.StateTrail());
        Assert.Equal(LogLevel.Warn, Assert.IsType<LogEntry>(fixture.Transition("foreground", "failed")).Level);
    }

    /// <summary>The user starts a stream from the list of hosts and ends it: the host reports each window, and the tile stays in <c>Foreground</c> all the time.</summary>
    [Fact]
    public void A_swap_of_the_qt_and_sdl_windows_leaves_the_tile_in_foreground_and_the_shell_hidden()
    {
        using var fixture = new Fixture();
        var process = fixture.ToForeground();
        var rev = fixture.Snapshot!.Rev;

        fixture.Rig.Windows.Remove(process.Id + 1);
        fixture.Rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: false, HasOwner: false));
        fixture.Rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        fixture.AdvanceUntil(() => fixture.Rig.Log.Entries.Any(e => e.Msg == "moonlightWindowChanged"));
        fixture.WaitFor(() => fixture.Rig.Posted.OfType<AppWindowAttached>().Count() == 2, "the second window fact");

        Assert.Equal(AppLifecycleState.Foreground, fixture.State);
        Assert.Equal(["starting", "foreground"], fixture.StateTrail());
        Assert.Equal(rev, fixture.Snapshot!.Rev);
        Assert.DoesNotContain(fixture.Rig.Log.Entries, e => e.Msg == "foregroundSwitch" || e.Level >= LogLevel.Warn);
    }

    /// <summary>The host, the router and the loop wired as in the composition root, over a fake world and a fake clock.</summary>
    private sealed class Fixture : IDisposable
    {
        private readonly ConcurrentQueue<ShellSnapshot> _published = new();
        private readonly TimerScheduler _timers;
        private OrchestratorLoop? _loop;
        private int _forgetCalls;

        public Fixture()
        {
            Rig = new MoonlightHostTests.Rig(MoonlightCli.WindowTimeout(30), new MoonlightApp(AppId, AppCategory.Game, "PC", "pc.png"));
            var config = new LoadedConfig(
                new AppsConfig([new MoonlightApp(AppId, AppCategory.Game, "PC", "pc.png")]),
                new InputConfig([], []),
                new Settings());
            _timers = new TimerScheduler(Rig.Time, message => _loop?.Post(message));
            var router = new CommandRouter(
                new Dictionary<string, AppType>(StringComparer.Ordinal) { [AppId] = AppType.Moonlight },
                new Dictionary<AppType, IAppHostPort> { [AppType.Moonlight] = Rig.Port },
                new LogWindowManagerPort(Rig.Log),
                new CountingAudioRouter(this),
                new InputHubRoutingPort(new InputRoutingState(), Rig.Log),
                new SilentKeyInjection(),
                _timers,
                new LogOskPort(Rig.Log),
                Rig.Log);
            _loop = new OrchestratorLoop(new CoreOrchestrator(config, Rig.Time), router.Dispatch, _published.Enqueue, _ => { }, Rig.Log);
            Rig.Forward = message => _loop?.Post(message);
            _loop.Start();
            WaitFor(() => !_published.IsEmpty, "the startup snapshot");
        }

        public MoonlightHostTests.Rig Rig { get; }

        public OrchestratorLoop Loop => _loop!;

        public int ForgetCalls => Volatile.Read(ref _forgetCalls);

        public ShellSnapshot? Snapshot => _published.LastOrDefault();

        public AppLifecycleState State => Snapshot?.Apps.Single().State ?? AppLifecycleState.NotRunning;

        /// <summary>Launches the tile and waits for the Qt window of the client: the tile is in <c>Foreground</c> with the list of hosts on the screen.</summary>
        public MoonlightHostTests.FakeProcess ToForeground()
        {
            var process = Rig.Prepare();
            Rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: true, HasOwner: false));
            Loop.Post(new LaunchApp(AppId));
            WaitForState(AppLifecycleState.Foreground);
            return process;
        }

        public void WaitForState(AppLifecycleState state) => WaitFor(() => State == state, $"the tile in {state}");

        public void WaitFor(Func<bool> condition, string what)
        {
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!condition())
            {
                if (DateTime.UtcNow > deadline)
                {
                    throw new TimeoutException($"Timed out waiting for {what}; log: {string.Join(", ", Rig.Log.Messages())}.");
                }

                Thread.Sleep(5);
            }
        }

        /// <summary>Moves the fake clock in 100 ms steps (the host's poll interval) until <paramref name="done"/> holds.</summary>
        public void AdvanceUntil(Func<bool> done)
        {
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (!done())
            {
                if (DateTime.UtcNow > deadline)
                {
                    throw new TimeoutException($"The condition did not hold; log: {string.Join(", ", Rig.Log.Messages())}.");
                }

                Rig.Time.Advance(TimeSpan.FromMilliseconds(100));
                Thread.Sleep(5);
            }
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

        private void Forgot() => Interlocked.Increment(ref _forgetCalls);

        private sealed class CountingAudioRouter(Fixture fixture) : IAudioRouterPort
        {
            public void Execute(AudioCommand command)
            {
                if (command is ForgetProcessTree)
                {
                    fixture.Forgot();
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
