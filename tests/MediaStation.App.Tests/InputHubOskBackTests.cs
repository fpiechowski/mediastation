using System.IO;
using System.Text.Json;
using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Orchestrator;
using MediaStation.Core.Ports;
using Microsoft.Extensions.Time.Testing;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.21 (AD-8, AD-13; DW-285): every code that <c>input.json</c> maps to <c>back</c> or <c>home</c>, fed to the real <see cref="InputHub"/> through its
/// seams (the keyboard-hook and HID Consumer entry points, no hardware, no <c>SendInput</c>), decided by the real <see cref="InputPolicy"/> built from the
/// sample <c>input.json</c> through the production loader, and handled by the real <see cref="CoreOrchestrator"/> with the on-screen keyboard open over
/// <c>netflix</c>. A Back closes the keyboard only (<c>reason=back</c>, no <c>ShowShell</c>, Netflix stays in <c>Foreground</c>); a Home closes it with
/// <c>reason=exit</c> and shows the shell. The panel is simulated by its one rule for Back: a <see cref="SendOskAction"/> with Back closes the show.
/// Not through the hub: the gamepad cases go to <see cref="InputPolicy.OnGamepad"/> directly (polling needs the window), and with no window the hub arms
/// no timer, so Actions that only a deadline gives (long phase, repeat, the Home coalescing window) are outside this table.
/// </summary>
public sealed class InputHubOskBackTests
{
    private const string Netflix = "netflix";
    private const long NetflixHwnd = 0x1A2B;
    private const uint HidTime = 100_000;

    /// <summary>The Raw Input path of the G20S Pro dongle; the sample config holds its signature <c>VID_1915&amp;PID_1025</c>.</summary>
    private const string DonglePath =
        @"\\?\HID#VID_1915&PID_1025&MI_01#7&2a3b4c5d&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";

    private const int RemoteHomeUsage = 0x0223;
    private const int RemoteBackUsage = 0x0224;
    private const uint BrowserBack = 0xA6;
    private const uint BrowserHome = 0xAC;
    private const uint Escape = 0x1B;
    private const uint HomeKey = 0x24;

    /// <summary>
    /// The cases of the table and the code of <c>input.json</c> each one feeds (the key as the guard test reads it, or <c>pad:&lt;name&gt;</c>). The theories
    /// and the guard test both read this one map, so a case cannot be dropped without the guard seeing its code go missing.
    /// </summary>
    private static readonly Dictionary<string, string> BackCaseCodes = new(StringComparer.Ordinal)
    {
        ["remote-0xA6+consumer-0x0224"] = "0xA6",
        ["remote-0xA6-no-consumer"] = "0xA6",
        ["remote-0xA6-autorepeat"] = "0xA6",
        ["keyboard-0x1B"] = "0x1B",
        ["pad-b"] = "pad:b",
    };

    private static readonly Dictionary<string, string> HomeCaseCodes = new(StringComparer.Ordinal)
    {
        ["remote-0xAC+consumer-0x0223"] = "0xAC",
        ["keyboard-0x24"] = "0x24",
        ["pad-gamepadHome"] = "pad:gamepadHome",
    };

    public static TheoryData<string> BackCases() => [.. BackCaseCodes.Keys];

    public static TheoryData<string> HomeCases() => [.. HomeCaseCodes.Keys];

    /// <summary>
    /// The <c>source</c> the policy gives each case: <c>remote</c> only for the injected Browser Back/Home VK paired with its Consumer usage within 50 ms;
    /// the same VK without that evidence, and every physical keyboard key, is <c>keyboard</c>.
    /// </summary>
    private static ActionSource ExpectedSource(string name) => name switch
    {
        "remote-0xA6+consumer-0x0224" or "remote-0xA6-autorepeat" or "remote-0xAC+consumer-0x0223" => ActionSource.Remote,
        "pad-b" or "pad-gamepadHome" => ActionSource.Gamepad,
        _ => ActionSource.Keyboard,
    };

    // ── The table ────────────────────────────────────────────────────────────

    [Theory]
    [MemberData(nameof(BackCases))]
    public void Back_with_the_keyboard_open_closes_only_the_keyboard(string name)
    {
        using var rig = new Rig();
        rig.OpenKeyboard();

        var actions = rig.Feed(name);
        rig.Pump();

        var action = Assert.Single(actions);
        Assert.Equal(ActionKind.Back, action.Kind);
        Assert.Equal(ActionPhase.Press, action.Phase);
        Assert.Equal(ExpectedSource(name), action.Source);
        var closed = Assert.Single(rig.Traces, trace => trace.Kind == OskTraceKind.Closed);
        Assert.Equal(OskReasons.Back, closed.Reason);
        Assert.Equal(OskCloseAction.Back, closed.Action);
        Assert.Contains(rig.Commands, command => command is SendOskAction { Action.Kind: ActionKind.Back });
        Assert.Single(rig.Commands.OfType<HideOsk>());
        Assert.DoesNotContain(rig.Commands, command => command is ShowShell);
        Assert.Empty(rig.Snapshots);
        Assert.Equal(InputMode.App, rig.Routing.Current.Mode);
        Assert.Equal(AppType.Web, rig.Routing.Current.AppType);
        Assert.Empty(rig.Errors);
    }

    [Theory]
    [MemberData(nameof(HomeCases))]
    public void Home_with_the_keyboard_open_closes_it_with_exit_and_shows_the_shell(string name)
    {
        using var rig = new Rig();
        rig.OpenKeyboard();

        var actions = rig.Feed(name);
        rig.Pump();

        var action = Assert.Single(actions);
        Assert.Equal(ActionKind.Home, action.Kind);
        Assert.Equal(ActionPhase.Press, action.Phase);
        Assert.Equal(ExpectedSource(name), action.Source);
        var closed = Assert.Single(rig.Traces, trace => trace.Kind == OskTraceKind.Closed);
        Assert.Equal(OskReasons.Exit, closed.Reason);
        Assert.Equal(OskCloseAction.Home, closed.Action);
        var hide = rig.Commands.FindIndex(command => command is HideOsk);
        var show = rig.Commands.FindIndex(command => command is ShowShell);
        Assert.InRange(hide, 0, int.MaxValue);
        Assert.True(hide < show, "HideOsk must come before ShowShell");
        Assert.Equal(AppLifecycleState.Background, rig.Snapshots[^1].Apps.Single(app => app.AppId == Netflix).State);
        Assert.Equal(InputMode.Shell, rig.Routing.Current.Mode);
        Assert.Empty(rig.Errors);
    }

    [Fact]
    public void Keyboard_home_over_the_hung_shell_with_no_ghost_is_swallowed_and_gives_home()
    {
        // DW-31 (AD-8): with ghosting off a hung shell stays the window on top, and the gate knows it by its hwnd.
        var window = new FakeForegroundWindow { Value = new ForegroundWindowInfo(ShellHwnd, 7001) };
        using var rig = new Rig(Probe(window));

        Assert.True(rig.KeyboardHomeDown());
        Assert.Empty(rig.Drain());

        Assert.True(rig.KeyboardHomeUp());
        Assert.Equal(ActionKind.Home, Assert.Single(rig.Drain()).Kind);
    }

    [Fact]
    public void Keyboard_home_over_a_dwm_ghost_passes_without_an_action()
    {
        // The state before the fix, which ghosting off no longer creates over the shell: the ghost belongs to dwm, so it is no managed window.
        var window = new FakeForegroundWindow { Value = new ForegroundWindowInfo(0x900, 6004) };
        using var rig = new Rig(Probe(window));

        Assert.False(rig.KeyboardHomeDown());

        Assert.Empty(rig.Drain());
    }

    [Fact]
    public void A_remote_back_key_held_down_gives_one_close_and_no_action_from_autorepeat()
    {
        using var rig = new Rig();
        rig.OpenKeyboard();

        rig.Feed("remote-0xA6-autorepeat");
        rig.Pump();

        // The autorepeat key-downs of the held key were swallowed with no Action; one Back closed the keyboard once.
        Assert.Single(rig.Traces, trace => trace.Kind == OskTraceKind.Closed);
        Assert.Single(rig.Commands.OfType<HideOsk>());
    }

    [Fact]
    public void Consumer_home_alone_gives_no_action_and_leaves_the_keyboard_open()
    {
        using var rig = new Rig();
        rig.OpenKeyboard();

        rig.Hub.DeliverHidConsumer(DonglePath, HidTime, RemoteHomeUsage);

        Assert.Empty(rig.Drain());
        rig.Pump();
        Assert.DoesNotContain(rig.Traces, trace => trace.Kind == OskTraceKind.Closed);
        Assert.DoesNotContain(rig.Commands, command => command is HideOsk or ShowShell);
        Assert.Equal(InputMode.Osk, rig.Routing.Current.Mode);
    }

    [Fact]
    public void A_back_the_panel_does_not_turn_into_a_close_leaves_the_keyboard_and_the_app_alone()
    {
        // A variants popup closes before the keyboard does (OskPanelModel): that Back reaches the panel and goes no further, so no close request follows.
        using var rig = new Rig();
        rig.OpenKeyboard();

        rig.Feed("keyboard-0x1B");
        rig.Pump(panelClosesOnBack: false);

        Assert.Contains(rig.Commands, command => command is SendOskAction { Action.Kind: ActionKind.Back });
        Assert.DoesNotContain(rig.Commands, command => command is HideOsk or ShowShell);
        Assert.Equal(InputMode.Osk, rig.Routing.Current.Mode);
    }

    // ── The guard ────────────────────────────────────────────────────────────

    /// <summary>
    /// Every key of <c>input.json</c> that maps to <c>back</c> or <c>home</c>, every gamepad button that does, and the <c>gamepadHome</c> combination
    /// must have a case above. A new code added to the sample config fails here until its row exists.
    /// </summary>
    [Fact]
    public void Every_back_and_home_code_of_input_json_has_a_case()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(SamplePath()));
        var root = document.RootElement;
        var codes = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var device in root.GetProperty("devices").EnumerateArray())
        {
            if (device.TryGetProperty("keys", out var keys))
            {
                foreach (var key in keys.EnumerateObject())
                {
                    if (key.Value.GetString() is "back" or "home")
                    {
                        codes.Add(NormalizeKey(key.Name));
                    }
                }
            }

            // A direct HID mapping of back or home (none in the sample today) is a code too: it needs its own case before the guard passes.
            if (device.TryGetProperty("hid", out var hid))
            {
                foreach (var usage in hid.EnumerateObject())
                {
                    if (usage.Value.GetString() is "back" or "home")
                    {
                        codes.Add($"hid:{usage.Name}");
                    }
                }
            }
        }

        foreach (var button in root.GetProperty("gamepad").EnumerateObject())
        {
            if (button.Value.GetString() is "back" or "home")
            {
                codes.Add($"pad:{button.Name}");
            }
        }

        if (root.TryGetProperty("gamepadHome", out var combo) && combo.GetArrayLength() > 0)
        {
            codes.Add("pad:gamepadHome");
        }

        // The codes of the file are exactly the codes the cases feed; the theories read the same maps, so a case cannot leave them without its code going missing here.
        var covered = new SortedSet<string>(BackCaseCodes.Values.Concat(HomeCaseCodes.Values), StringComparer.Ordinal);
        Assert.Equal(covered, codes);
    }

    // Ticket 4.1 (AD-28): in a step of the learning the hub queues the answer of the policy in place of an Action.
    [Fact]
    public void In_the_step_of_the_learning_the_hub_queues_the_answer_and_no_action()
    {
        using var rig = new Rig();
        Assert.True(rig.Routing.Apply(new SetInputRouting(1, InputMode.Learning, null, PointerPolicy.Blocked, 1, LearnId: 7)));

        Assert.True(rig.PressKeyboard(0xB3));

        Assert.True(rig.Queue.TryDequeue(out var message));
        var button = Assert.IsType<RawButtonObserved>(message);
        Assert.Equal((7L, ButtonSource.Key, 0xB3, ButtonPress.Short), (button.LearnId, button.Source!.Value, button.Code!.Value, button.Press));
        Assert.False(rig.Queue.TryDequeue(out _));
        Assert.Empty(rig.Errors);
    }

    [Fact]
    public void In_the_step_of_the_learning_the_hub_queues_the_answer_of_a_hid_button()
    {
        using var rig = new Rig();
        Assert.True(rig.Routing.Apply(new SetInputRouting(1, InputMode.Learning, null, PointerPolicy.Blocked, 1, LearnId: 7)));

        rig.Hub.DeliverHidConsumer(DonglePath, HidTime, 0x00CF);
        Assert.False(rig.Queue.TryDequeue(out _));
        rig.Hub.DeliverHidConsumer(DonglePath, HidTime + 200, 0);

        Assert.True(rig.Queue.TryDequeue(out var message));
        var button = Assert.IsType<RawButtonObserved>(message);
        Assert.Equal((7L, ButtonSource.Hid, 0x00CF, ButtonPress.Short), (button.LearnId, button.Source!.Value, button.Code!.Value, button.Press));
        Assert.False(rig.Queue.TryDequeue(out _));
        Assert.Empty(rig.Errors);
    }

    [Fact]
    public void In_the_step_of_the_learning_the_timer_of_the_hub_queues_the_held_back()
    {
        using var rig = new Rig();
        Assert.True(rig.Routing.Apply(new SetInputRouting(1, InputMode.Learning, null, PointerPolicy.Blocked, 1, LearnId: 7)));

        Assert.True(rig.HoldKeyboard(Escape, ms: 600));

        Assert.True(rig.Queue.TryDequeue(out var message));
        var button = Assert.IsType<RawButtonObserved>(message);
        Assert.Equal((7L, (ActionKind?)ActionKind.Back, ButtonPress.Long), (button.LearnId, button.KnownFunction, button.Press));
        Assert.False(rig.Queue.TryDequeue(out _));
        Assert.Empty(rig.Errors);
    }

    private static string NormalizeKey(string key) => "0x" + Convert.ToInt32(key, 16).ToString("X2", System.Globalization.CultureInfo.InvariantCulture);

    private static string SamplePath()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "tools", "samples", "config", "input.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("tools/samples/config/input.json not found above the test binaries");
    }

    private const long ShellHwnd = 0x100;

    private static ManagedForegroundProbe Probe(FakeForegroundWindow window)
    {
        var managed = new ManagedWindows();
        managed.SetShell(ShellHwnd);
        return new ManagedForegroundProbe(window, managed);
    }

    private sealed class FakeForegroundWindow : IForegroundWindow
    {
        public ForegroundWindowInfo? Value { get; set; }

        public ForegroundWindowInfo? Current() => Value;
    }

    // ── The rig ──────────────────────────────────────────────────────────────

    /// <summary>Real hub (never started: no window, no hook), real policy from the sample <c>input.json</c>, real orchestrator, a loop that does what the production one does.</summary>
    private sealed class Rig : IDisposable
    {
        private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero));
        private readonly InputPolicy _policy;
        private readonly CoreOrchestrator _orchestrator;
        private readonly List<Action> _pending = [];
        private long _showId;

        public Rig(IForegroundProbe? probe = null)
        {
            Routing = new InputRoutingState();
            Queue = new ActionQueue();
            var config = LoadSampleInput();
            _policy = new InputPolicy(config, _time, Routing, probe);
            Hub = new InputHub(_policy, Queue, new ErrorSink(Errors), _time, Routing, registrationTraceLog: null, foreground: null);
            _orchestrator = new CoreOrchestrator(
                new LoadedConfig(
                    new AppsConfig([new WebApp(Netflix, AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222)]),
                    config,
                    new Settings()),
                _time);
        }

        public InputHub Hub { get; }

        public InputRoutingState Routing { get; }

        public ActionQueue Queue { get; }

        public List<string> Errors { get; } = [];

        public List<Command> Commands { get; } = [];

        public List<OskTrace> Traces { get; } = [];

        /// <summary>Snapshots published after the keyboard was opened; a Back publishes none.</summary>
        public List<ShellSnapshot> Snapshots { get; } = [];

        /// <summary>Netflix in <c>Foreground</c>, its page reports a text field, and the keyboard opens: the mode is <c>osk</c> (AD-8).</summary>
        public void OpenKeyboard()
        {
            _orchestrator.Handle(new LaunchApp(Netflix));
            _orchestrator.Handle(new AppWindowAttached(Netflix, NetflixHwnd, 4321, Adopted: false));
            Handle(new PageTextFocusReported(Netflix, true));
            Assert.Equal(InputMode.Osk, Routing.Current.Mode);
            Assert.Equal(OskTraceKind.Opened, Assert.Single(Traces).Kind);
            Commands.Clear();
            Traces.Clear();
            Snapshots.Clear();
        }

        /// <summary>Takes the queued Actions through the orchestrator; <paramref name="panelClosesOnBack"/> is the panel's rule for a Back it receives.</summary>
        public void Pump(bool panelClosesOnBack = true)
        {
            Drain();
            foreach (var action in _pending)
            {
                Handle(action, panelClosesOnBack);
            }

            _pending.Clear();
        }

        /// <summary>Moves what the hub queued into the pending list and returns the list.</summary>
        public IReadOnlyList<Action> Drain()
        {
            while (Queue.TryDequeue(out var message))
            {
                _pending.Add(Assert.IsType<Action>(message));
            }

            return [.. _pending];
        }

        private void Handle(IOrchestratorMessage message, bool panelClosesOnBack = true)
        {
            var result = _orchestrator.Handle(message);
            if (result.Osk is { Kind: OskTraceKind.Opened, ShowId: { } opened })
            {
                _showId = opened;
            }

            if (result.Osk is { } trace)
            {
                Traces.Add(trace);
            }

            if (result.Snapshot is { } snapshot)
            {
                Snapshots.Add(snapshot);
            }

            foreach (var command in result.Commands)
            {
                Commands.Add(command);
                switch (command)
                {
                    case SetInputRouting routing:
                        Routing.Apply(routing);
                        break;
                    case SendOskAction { Action.Kind: ActionKind.Back, Action.Phase: ActionPhase.Press } when panelClosesOnBack:
                        Handle(new OskCloseRequested(_showId, OskCloseKey.Back));
                        break;
                    case SendPagePause pause:
                        Handle(new PagePauseAnswered(pause.AppId, pause.CmdId, true, 1));
                        break;
                }
            }
        }

        /// <summary>Feeds one press of the named code through the hub seams (or the policy for the pad) and returns the Actions that reached the queue.</summary>
        public IReadOnlyList<Action> Feed(string name)
        {
            switch (name)
            {
                case "remote-0xA6+consumer-0x0224":
                    Hub.DeliverHidConsumer(DonglePath, HidTime, RemoteBackUsage);
                    Assert.True(Key(BrowserBack, down: true, injected: true, HidTime + 20));
                    Assert.True(Key(BrowserBack, down: false, injected: true, HidTime + 120));
                    break;
                case "remote-0xA6-no-consumer":
                    Assert.True(Key(BrowserBack, down: true, injected: true, HidTime + 20));
                    Assert.True(Key(BrowserBack, down: false, injected: true, HidTime + 120));
                    break;
                case "remote-0xA6-autorepeat":
                    Hub.DeliverHidConsumer(DonglePath, HidTime, RemoteBackUsage);
                    Assert.True(Key(BrowserBack, down: true, injected: true, HidTime + 20));
                    Assert.True(Key(BrowserBack, down: true, injected: true, HidTime + 60));
                    Assert.True(Key(BrowserBack, down: true, injected: true, HidTime + 100));
                    Assert.True(Key(BrowserBack, down: false, injected: true, HidTime + 140));
                    break;
                case "keyboard-0x1B":
                    Assert.True(Key(Escape, down: true, injected: false, HidTime + 20));
                    Assert.True(Key(Escape, down: false, injected: false, HidTime + 120));
                    break;
                case "remote-0xAC+consumer-0x0223":
                    Hub.DeliverHidConsumer(DonglePath, HidTime, RemoteHomeUsage);
                    Assert.True(Key(BrowserHome, down: true, injected: true, HidTime + 20));
                    Assert.True(Key(BrowserHome, down: false, injected: true, HidTime + 120));
                    break;
                case "keyboard-0x24":
                    Assert.True(Key(HomeKey, down: true, injected: false, HidTime + 20));
                    Assert.True(Key(HomeKey, down: false, injected: false, HidTime + 120));
                    break;
                case "pad-b":
                    Pad(1000, GamepadButton.B);
                    Pad(1100);
                    break;
                case "pad-gamepadHome":
                    Pad(1000, GamepadButton.Back, GamepadButton.Start);
                    Pad(1100);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(name), name, "no such case");
            }

            return Drain();
        }

        /// <summary>One keyboard Home key-down through the hub's hook seam; returns whether the hook swallowed it.</summary>
        public bool KeyboardHomeDown() => Key(HomeKey, down: true, injected: false, HidTime + 20);

        /// <summary>The key-up of that Home: the press comes on it (AD-8, "Długi Home = klawisz Windows"); returns whether the hook swallowed it.</summary>
        public bool KeyboardHomeUp() => Key(HomeKey, down: false, injected: false, HidTime + 120);

        /// <summary>A press and a release of a key of the keyboard through the hook seam; <c>true</c> when both are swallowed.</summary>
        public bool PressKeyboard(uint vk) =>
            Key(vk, down: true, injected: false, HidTime + 20) & Key(vk, down: false, injected: false, HidTime + 120);

        /// <summary>A key-down through the hook seam, then the deadline timer after <paramref name="ms"/>; returns whether the hook swallowed the key.</summary>
        public bool HoldKeyboard(uint vk, int ms)
        {
            var swallowed = Key(vk, down: true, injected: false, HidTime + 20);
            _time.Advance(TimeSpan.FromMilliseconds(ms));
            Hub.OnTimer();
            return swallowed;
        }

        private bool Key(uint vk, bool down, bool injected, uint time)
        {
            var data = new KBDLLHOOKSTRUCT
            {
                vkCode = vk,
                time = time,
                flags = injected ? KBDLLHOOKSTRUCT_FLAGS.LLKHF_INJECTED : 0,
            };
            return Hub.DeliverKeyboardHook(down ? PInvoke.WM_KEYDOWN : PInvoke.WM_KEYUP, in data);
        }

        /// <summary>One XInput read of the pad: the policy decides, the hub's queue takes the Actions (the hub's own polling needs the window).</summary>
        private void Pad(long timeMs, params GamepadButton[] buttons)
        {
            foreach (var action in _policy.OnGamepad(new GamepadSnapshot(timeMs, buttons)).Actions)
            {
                Queue.Enqueue(action);
            }
        }

        public void Dispose() => Hub.Dispose();

        private static InputConfig LoadSampleInput()
        {
            var dir = Path.GetDirectoryName(SamplePath())!;
            var files = new Dictionary<string, ConfigFileState>
            {
                [ConfigPreflight.AppsFile] = new ConfigFileState.Present(File.ReadAllText(Path.Combine(dir, ConfigPreflight.AppsFile))),
                [ConfigPreflight.InputFile] = new ConfigFileState.Present(File.ReadAllText(Path.Combine(dir, ConfigPreflight.InputFile))),
                [ConfigPreflight.SettingsFile] = new ConfigFileState.Present(File.ReadAllText(Path.Combine(dir, ConfigPreflight.SettingsFile))),
            };
            var result = ConfigValidation.Validate(files);
            Assert.Empty(result.Errors);
            return result.Config!.Input;
        }
    }

    private sealed class ErrorSink(List<string> errors) : IInputHubErrorSink
    {
        public void Report(InputHubError error) => errors.Add(error.Operation);
    }
}
