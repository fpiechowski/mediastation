using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// The hook watchdog (DW-6, ticket 11.15) on the real <see cref="InputPolicy"/> with a fake clock and a fake registration: a silent hold registers the hooks again
/// once, writes one <c>inputHookReregistered</c> entry and resets the policy; a held key with autorepeat does not; a failing registration or target is a report and
/// no exception; the reset emits no Action and keeps the pad.
/// </summary>
public class HookWatchdogTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private sealed class Rig
    {
        public Rig(Func<HookReregistration>? reregister = null)
        {
            Routing.Apply(new SetInputRouting(1, InputMode.Shell, null, PointerPolicy.Blocked, 1));
            Policy = new InputPolicy(Config(), Time, Routing);
            Watchdog = new HookWatchdog(
                Policy,
                Time,
                () =>
                {
                    Calls++;
                    return (reregister ?? (() => new HookReregistration(true, true)))();
                },
                Log,
                (operation, code) => Reports.Add((operation, code)));
        }

        public FakeTimeProvider Time { get; } = new(T0);

        public InputRoutingState Routing { get; } = new();

        public InputPolicy Policy { get; }

        public HookWatchdog Watchdog { get; }

        public RecordingLog Log { get; } = new();

        public int Calls { get; private set; }

        public List<(string Operation, int? Code)> Reports { get; } = [];
    }

    private static InputConfig Config() => new(
        [new InputDevice(InputDevice.WildcardSignature, ActionSource.Keyboard, new Dictionary<string, ActionKind> { ["0x28"] = ActionKind.Down })],
        [GamepadButton.Back, GamepadButton.Start])
    {
        Timing = new InputTiming { LongPressMs = 600, RepeatDelayMs = 400, RepeatIntervalMs = 120 },
    };

    private static KeyStroke Down(long timeMs) => new(0x28, KeyTransition.Down, false, timeMs);

    private static KeyStroke Up(long timeMs) => new(0x28, KeyTransition.Up, false, timeMs);

    [Fact]
    public void A_silent_arrow_registers_the_hooks_once_logs_one_warn_and_frees_the_key()
    {
        var rig = new Rig();
        rig.Policy.OnKey(Down(1000));

        // Not silent yet: the tick does nothing.
        rig.Time.Advance(TimeSpan.FromMilliseconds(InputPolicy.HookSilenceMs));
        rig.Watchdog.Tick();
        Assert.Equal(0, rig.Calls);
        Assert.Empty(rig.Log.Entries);

        rig.Time.Advance(TimeSpan.FromMilliseconds(500));
        rig.Watchdog.Tick();

        Assert.Equal(1, rig.Calls);
        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("input", entry.Src);
        Assert.Equal("inputHookReregistered", entry.Msg);
        Assert.Equal("silentHold", entry.Data!["reason"]);
        Assert.Equal(true, entry.Data["keyboardHook"]);
        Assert.Equal(true, entry.Data["mouseHook"]);
        Assert.Empty(rig.Reports);

        // The reset is done: no repeat, no second registration on the next tick, and the next key-down is a new press.
        Assert.Empty(rig.Policy.OnTimer(rig.Time.GetUtcNow()).Actions);
        rig.Time.Advance(TimeSpan.FromMilliseconds(500));
        rig.Watchdog.Tick();
        Assert.Equal(1, rig.Calls);
        Assert.Single(rig.Log.Entries);
        var press = rig.Policy.OnKey(Down(9000));
        Assert.Equal(new Contracts.Action(ActionKind.Down, ActionPhase.Press, ActionSource.Keyboard, 9000), Assert.Single(press.Actions));
    }

    [Fact]
    public void An_arrow_held_with_autorepeat_for_ten_seconds_never_triggers_the_watchdog()
    {
        var rig = new Rig();
        rig.Policy.OnKey(Down(1000));

        for (var elapsed = 33; elapsed <= 10_000; elapsed += 33)
        {
            rig.Time.Advance(TimeSpan.FromMilliseconds(33));
            rig.Policy.OnKey(Down(1000 + elapsed));
            if (elapsed % 495 < 33)
            {
                rig.Watchdog.Tick();
            }
        }

        Assert.Equal(0, rig.Calls);
        Assert.Empty(rig.Log.Entries);
    }

    [Theory]
    [InlineData(0x28, 1300)]
    [InlineData(0x0D, 900)]
    public void A_short_injected_hold_of_a_check_without_autorepeat_never_triggers_the_watchdog(int virtualKey, int holdMs)
    {
        // The holds of tools/check-browserhost-action.ps1: an arrow for repeatDelayMs + 4 * repeatIntervalMs + 150 (about 1.3 s), OK for longPressMs + 300. They are injected, so the
        // system gives them no autorepeat; the 3 s silence limit must stay above them, and the live check is replaced by this test while DW-322 keeps that script off an isolated data root.
        var rig = new Rig();
        rig.Policy.OnKey(new KeyStroke(virtualKey, KeyTransition.Down, true, 1000));

        for (var elapsed = 0; elapsed < holdMs; elapsed += 100)
        {
            rig.Time.Advance(TimeSpan.FromMilliseconds(100));
            rig.Policy.OnTimer(rig.Time.GetUtcNow());
            rig.Watchdog.Tick();
        }

        rig.Policy.OnKey(new KeyStroke(virtualKey, KeyTransition.Up, true, 1000 + holdMs));
        rig.Watchdog.Tick();

        Assert.Equal(0, rig.Calls);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public void A_failing_new_hook_is_still_a_logged_registration_with_the_failure_in_the_entry_and_the_reset_happens()
    {
        var rig = new Rig(() => new HookReregistration(KeyboardHook: false, MouseHook: true));
        rig.Policy.OnKey(Down(1000));
        rig.Time.Advance(TimeSpan.FromMilliseconds(InputPolicy.HookSilenceMs + 1));

        rig.Watchdog.Tick();

        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal(false, entry.Data!["keyboardHook"]);
        Assert.Equal(true, entry.Data["mouseHook"]);
        Assert.False(rig.Policy.IsKeyboardHoldSilent(rig.Time.GetUtcNow()));
        Assert.Null(rig.Policy.NextDeadline);
    }

    [Fact]
    public void A_registration_that_throws_is_a_hookCallback_report_and_the_reset_still_happens()
    {
        var rig = new Rig(() => throw new InvalidOperationException("boom"));
        rig.Policy.OnKey(Down(1000));
        rig.Time.Advance(TimeSpan.FromMilliseconds(InputPolicy.HookSilenceMs + 1));

        rig.Watchdog.Tick();

        Assert.Equal([(InputHubOperations.HookCallback, (int?)null)], rig.Reports);
        Assert.False(rig.Policy.IsKeyboardHoldSilent(rig.Time.GetUtcNow()));
        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal(false, entry.Data!["keyboardHook"]);
    }

    [Fact]
    public void A_target_that_throws_is_a_hookCallback_report_and_never_an_exception()
    {
        var time = new FakeTimeProvider(T0);
        var watchdog = new HookWatchdog(new ThrowingTarget(), time, () => new HookReregistration(true, true), null, (operation, code) => Reports.Add(operation));

        watchdog.Tick();
        watchdog.Reregister("test");

        Assert.Equal([InputHubOperations.HookCallback, InputHubOperations.HookCallback], Reports);
    }

    [Fact]
    public void A_held_pad_button_stays_through_the_registration_and_gives_no_new_press()
    {
        var rig = new Rig();
        Assert.Single(rig.Policy.OnGamepad(new GamepadSnapshot(1000, [GamepadButton.DpadDown])).Actions);
        rig.Time.Advance(TimeSpan.FromMilliseconds(100));

        rig.Watchdog.Reregister("test");

        Assert.Empty(rig.Policy.OnGamepad(new GamepadSnapshot(1100, [GamepadButton.DpadDown])).Actions);
        Assert.Equal(1, rig.Calls);
    }

    [Fact]
    public void The_log_entry_carries_no_key_code_and_a_missing_log_is_fine()
    {
        var rig = new Rig();
        rig.Policy.OnKey(Down(1000));
        rig.Watchdog.Reregister("silentHold");

        var entry = Assert.Single(rig.Log.Entries);
        Assert.Equal(["reason", "keyboardHook", "mouseHook"], entry.Data!.Keys);

        var quiet = new HookWatchdog(rig.Policy, rig.Time, () => new HookReregistration(true, true), null, (_, _) => { });
        quiet.Reregister("silentHold");
    }

    // Test-only: reports are collected by the one test that needs them.
    private List<string> Reports { get; } = [];

    private sealed class ThrowingTarget : IInputTarget
    {
        public DateTimeOffset? NextDeadline => null;

        public InputDecision OnKey(KeyStroke key) => throw new InvalidOperationException();

        public InputDecision OnGamepad(GamepadSnapshot snapshot) => throw new InvalidOperationException();

        public InputDecision OnHidConsumer(HidConsumerReport report) => throw new InvalidOperationException();

        public InputDecision OnPointer(PointerStroke pointer, ScreenRectangle? clip) => throw new InvalidOperationException();

        public void OnRawKeyboard(RawKeyboardInput input) => throw new InvalidOperationException();

        public InputDecision OnTimer(DateTimeOffset now) => throw new InvalidOperationException();

        public bool IsKeyboardHoldSilent(DateTimeOffset now) => throw new InvalidOperationException();

        public void ResetHookState() => throw new InvalidOperationException();
    }
}
