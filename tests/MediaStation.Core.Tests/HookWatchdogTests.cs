using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// The hook watchdog (DW-6, ticket 11.15; DW-333, ticket 14.6) on the real <see cref="InputPolicy"/> with a fake clock and a fake registration: a silent hold registers
/// the hooks again once, writes one <c>inputHookReregistered</c> entry and resets the policy; a held key with autorepeat does not; every <see cref="HookWatchdog.HookRefreshMs"/>
/// both hooks are registered again without a condition, with no entry and no reset; a failing registration or target is a report and no exception; the reset emits
/// no Action and keeps the pad.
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
                    RegistrationTimes.Add(Time.GetUtcNow());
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

        public List<DateTimeOffset> RegistrationTimes { get; } = [];

        /// <summary>Ticks every 500 ms (the watchdog period of the hub) for <paramref name="milliseconds"/>.</summary>
        public void RunTicks(int milliseconds)
        {
            for (var elapsed = 0; elapsed < milliseconds; elapsed += 500)
            {
                Time.Advance(TimeSpan.FromMilliseconds(500));
                Watchdog.Tick();
            }
        }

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

        // The refresh of DW-333 is not due before HookRefreshMs; whatever it does, it is not the silent-hold registration.
        Assert.DoesNotContain(rig.Log.Entries, entry => entry.Msg == "inputHookReregistered");
        Assert.Empty(rig.Reports);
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

    [Fact]
    public void A_hook_the_system_removed_is_registered_again_after_the_refresh_period_with_no_entry_and_the_next_key_gives_a_press()
    {
        var rig = new Rig();

        // Nothing is held and nothing goes silent: the old code did nothing here to the end of the process.
        rig.Time.Advance(TimeSpan.FromMilliseconds(HookWatchdog.HookRefreshMs - 1));
        rig.Watchdog.Tick();
        Assert.Equal(0, rig.Calls);

        rig.Time.Advance(TimeSpan.FromMilliseconds(1));
        rig.Watchdog.Tick();

        Assert.Equal(1, rig.Calls);
        Assert.Empty(rig.Log.Entries);
        Assert.Empty(rig.Reports);
        var press = rig.Policy.OnKey(Down(HookWatchdog.HookRefreshMs + 5));
        Assert.Equal(
            new Contracts.Action(ActionKind.Down, ActionPhase.Press, ActionSource.Keyboard, HookWatchdog.HookRefreshMs + 5),
            Assert.Single(press.Actions));
    }

    [Fact]
    public void An_idle_half_minute_registers_the_hooks_three_times_each_period_after_the_last_one()
    {
        var rig = new Rig();

        rig.RunTicks(30_000);

        Assert.Equal([T0.AddSeconds(10), T0.AddSeconds(20), T0.AddSeconds(30)], rig.RegistrationTimes);
        Assert.Empty(rig.Log.Entries);
        Assert.Empty(rig.Reports);
    }

    [Fact]
    public void The_installation_at_the_start_moves_the_first_refresh_to_a_period_after_it()
    {
        var rig = new Rig();
        rig.Time.Advance(TimeSpan.FromMilliseconds(6000));

        rig.Watchdog.Installed(new HookReregistration(true, true));
        rig.Time.Advance(TimeSpan.FromMilliseconds(HookWatchdog.HookRefreshMs - 500));
        rig.Watchdog.Tick();
        Assert.Equal(0, rig.Calls);

        rig.Time.Advance(TimeSpan.FromMilliseconds(500));
        rig.Watchdog.Tick();
        Assert.Equal(1, rig.Calls);
    }

    [Fact]
    public void A_held_arrow_through_the_refresh_keeps_its_repeat_and_its_key_up_like_a_run_without_the_watchdog()
    {
        var withWatchdog = new Rig();
        var control = new Rig();
        var actionsWith = new List<Contracts.Action>();
        var actionsControl = new List<Contracts.Action>();

        // The arrow goes down 1 s before the refresh and the system autorepeats it (every 33 ms) up to its key-up; the watchdog ticks every 500 ms.
        withWatchdog.Time.Advance(TimeSpan.FromMilliseconds(9000));
        control.Time.Advance(TimeSpan.FromMilliseconds(9000));
        for (var elapsed = 0; elapsed <= 2000; elapsed += 33)
        {
            actionsWith.AddRange(withWatchdog.Policy.OnKey(Down(9000 + elapsed)).Actions);
            actionsControl.AddRange(control.Policy.OnKey(Down(9000 + elapsed)).Actions);
            actionsWith.AddRange(withWatchdog.Policy.OnTimer(withWatchdog.Time.GetUtcNow()).Actions);
            actionsControl.AddRange(control.Policy.OnTimer(control.Time.GetUtcNow()).Actions);
            if (elapsed % 495 < 33)
            {
                withWatchdog.Watchdog.Tick();
            }

            withWatchdog.Time.Advance(TimeSpan.FromMilliseconds(33));
            control.Time.Advance(TimeSpan.FromMilliseconds(33));
        }

        actionsWith.AddRange(withWatchdog.Policy.OnKey(Up(11_100)).Actions);
        actionsControl.AddRange(control.Policy.OnKey(Up(11_100)).Actions);

        Assert.Equal(1, withWatchdog.Calls);
        Assert.Empty(withWatchdog.Log.Entries);
        Assert.Equal(actionsControl, actionsWith);
        Assert.Contains(actionsWith, action => action.Phase == ActionPhase.Repeat);
        Assert.Single(actionsWith, action => action.Phase == ActionPhase.Press);
    }

    [Fact]
    public void A_silent_hold_registers_with_the_silentHold_reason_and_the_refresh_period_counts_from_that_registration()
    {
        var rig = new Rig();
        rig.Policy.OnKey(Down(1000));
        rig.Time.Advance(TimeSpan.FromMilliseconds(InputPolicy.HookSilenceMs + 500));

        rig.Watchdog.Tick();

        Assert.Equal(1, rig.Calls);
        Assert.Equal("silentHold", Assert.Single(rig.Log.Entries).Data!["reason"]);

        // The period counts from the registration of the silent hold at +3500 ms, so the refresh comes at +13 500 ms, writes no entry and resets nothing.
        rig.Time.Advance(TimeSpan.FromMilliseconds(HookWatchdog.HookRefreshMs - 1));
        rig.Watchdog.Tick();
        Assert.Equal(1, rig.Calls);
        rig.Time.Advance(TimeSpan.FromMilliseconds(1));
        rig.Watchdog.Tick();
        Assert.Equal(2, rig.Calls);
        Assert.Single(rig.Log.Entries);
    }

    [Fact]
    public void A_silent_hold_that_is_due_for_the_refresh_too_gives_one_registration_with_the_silentHold_reason()
    {
        var rig = new Rig();
        rig.Policy.OnKey(Down(1000));
        rig.Time.Advance(TimeSpan.FromMilliseconds(HookWatchdog.HookRefreshMs));

        rig.Watchdog.Tick();

        Assert.Equal(1, rig.Calls);
        Assert.Equal("silentHold", Assert.Single(rig.Log.Entries).Data!["reason"]);
        Assert.False(rig.Policy.IsKeyboardHoldSilent(rig.Time.GetUtcNow()));
    }

    [Fact]
    public void A_new_hook_that_fails_every_period_is_one_report_and_a_second_one_only_after_it_worked_again()
    {
        var failing = true;
        var rig = new Rig(() => failing
            ? new HookReregistration(KeyboardHook: false, MouseHook: true, KeyboardError: 1428)
            : new HookReregistration(true, true));

        rig.RunTicks(60_000);

        Assert.Equal(6, rig.Calls);
        Assert.Equal([(InputHubOperations.KeyboardHook, (int?)1428)], rig.Reports);

        failing = false;
        rig.RunTicks(10_000);
        Assert.Equal(7, rig.Calls);

        failing = true;
        rig.RunTicks(30_000);
        Assert.Equal(10, rig.Calls);
        Assert.Equal([(InputHubOperations.KeyboardHook, (int?)1428), (InputHubOperations.KeyboardHook, (int?)1428)], rig.Reports);
    }

    [Fact]
    public void A_mouse_hook_that_failed_at_the_start_is_not_reported_again_by_a_refresh_that_fails_too_and_works_after_one_that_succeeds()
    {
        var mouseWorks = false;
        var rig = new Rig(() => new HookReregistration(true, mouseWorks, MouseError: mouseWorks ? null : 5));
        rig.Watchdog.Installed(new HookReregistration(true, false));

        rig.RunTicks(30_000);

        Assert.Equal(3, rig.Calls);
        Assert.Empty(rig.Reports);

        mouseWorks = true;
        rig.RunTicks(10_000);
        Assert.Empty(rig.Reports);

        mouseWorks = false;
        rig.RunTicks(10_000);
        Assert.Equal([(InputHubOperations.MouseHook, (int?)5)], rig.Reports);
    }

    [Fact]
    public void A_refresh_that_throws_is_a_hookCallback_report_and_the_next_try_comes_after_a_full_period()
    {
        var rig = new Rig(() => throw new InvalidOperationException("boom"));

        rig.RunTicks(HookWatchdog.HookRefreshMs - 500);
        Assert.Equal(0, rig.Calls);

        rig.RunTicks(500);
        Assert.Equal(1, rig.Calls);
        Assert.Equal([(InputHubOperations.HookCallback, (int?)null)], rig.Reports);

        rig.RunTicks(HookWatchdog.HookRefreshMs - 500);
        Assert.Equal(1, rig.Calls);

        rig.RunTicks(500);
        Assert.Equal(2, rig.Calls);
        Assert.Equal(2, rig.Reports.Count);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public void A_target_that_throws_does_not_stop_the_refresh()
    {
        var time = new FakeTimeProvider(T0);
        var calls = 0;
        var watchdog = new HookWatchdog(new ThrowingTarget(), time, () => { calls++; return new HookReregistration(true, true); }, null, (operation, code) => Reports.Add(operation));

        time.Advance(TimeSpan.FromMilliseconds(HookWatchdog.HookRefreshMs));
        watchdog.Tick();

        Assert.Equal(1, calls);
        Assert.Equal([InputHubOperations.HookCallback], Reports);
    }

    [Fact]
    public void A_clock_that_stepped_back_does_not_stop_the_refresh_and_the_period_counts_from_the_new_time()
    {
        // FakeTimeProvider cannot go back, so the watchdog gets a clock that can; the policy has no key held, so its own clock does not matter.
        var clock = new SteppableClock(T0);
        var calls = 0;
        var watchdog = new HookWatchdog(new Rig().Policy, clock, () => { calls++; return new HookReregistration(true, true); }, null, (_, _) => { });

        clock.Now = T0.AddSeconds(5);
        watchdog.Tick();
        Assert.Equal(0, calls);

        clock.Now = T0.AddHours(-1);
        watchdog.Tick();
        Assert.Equal(1, calls);

        clock.Now = T0.AddHours(-1).AddMilliseconds(HookWatchdog.HookRefreshMs - 500);
        watchdog.Tick();
        Assert.Equal(1, calls);
        clock.Now = T0.AddHours(-1).AddMilliseconds(HookWatchdog.HookRefreshMs);
        watchdog.Tick();
        Assert.Equal(2, calls);
    }

    [Fact]
    public void A_silent_hold_registration_with_a_failing_new_hook_reports_once_per_change_to_failing()
    {
        var rig = new Rig(() => new HookReregistration(KeyboardHook: false, MouseHook: true, KeyboardError: 1428));

        for (var hold = 0; hold < 2; hold++)
        {
            rig.Policy.OnKey(Down(1000 + hold));
            rig.Time.Advance(TimeSpan.FromMilliseconds(InputPolicy.HookSilenceMs + 1));
            rig.Watchdog.Tick();
        }

        Assert.Equal(2, rig.Calls);
        Assert.Equal(2, rig.Log.Entries.Count);
        Assert.Equal([(InputHubOperations.KeyboardHook, (int?)1428)], rig.Reports);
    }

    // Test-only: reports are collected by the one test that needs them.
    private List<string> Reports { get; } = [];

    private sealed class SteppableClock(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;

        public override DateTimeOffset GetUtcNow() => Now;
    }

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
