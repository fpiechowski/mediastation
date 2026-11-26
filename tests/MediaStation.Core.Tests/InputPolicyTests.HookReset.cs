using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;

namespace MediaStation.Core.Tests;

/// <summary>
/// The reset of the hook state and the silent-hold signal of the hook watchdog (DW-6, ticket 11.15): a lost key-up must not trap a VK until the process ends. An entry
/// of the keyboard that sees no hook event for <see cref="InputPolicy.HookSilenceMs"/> is silent; a held key with system autorepeat never is; the reset drops the
/// keyboard entries and the waiting long without any Action and leaves the gamepad alone.
/// </summary>
public partial class InputPolicyTests
{
    private const int Down0x28 = 0x28;

    [Fact]
    public void A_swallowed_arrow_with_no_hook_event_for_longer_than_the_silence_is_silent_and_the_reset_ends_its_repeat_and_frees_the_next_key_down()
    {
        var (policy, time, _) = Create();

        Assert.Equal(Press(ActionKind.Down, ActionSource.Keyboard, 1000), Assert.Single(policy.OnKey(Down(Down0x28, 1000)).Actions));
        Assert.False(policy.IsKeyboardHoldSilent(time.GetUtcNow()));

        // Just before the silence limit the hold is still alive; just after it is silent.
        time.Advance(TimeSpan.FromMilliseconds(InputPolicy.HookSilenceMs));
        Assert.False(policy.IsKeyboardHoldSilent(time.GetUtcNow()));
        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(policy.IsKeyboardHoldSilent(time.GetUtcNow()));

        policy.ResetHookState();

        // The grid is gone without an Action, and the key is not trapped: the next key-down is a new press, not swallowed as autorepeat.
        Assert.False(policy.IsKeyboardHoldSilent(time.GetUtcNow()));
        Assert.Null(policy.NextDeadline);
        Assert.Empty(policy.OnTimer(time.GetUtcNow().AddMinutes(1)).Actions);
        var again = policy.OnKey(Down(Down0x28, 5000));
        Assert.True(again.Swallow);
        Assert.Equal(Press(ActionKind.Down, ActionSource.Keyboard, 5000), Assert.Single(again.Actions));
    }

    [Fact]
    public void An_arrow_held_with_system_autorepeat_for_ten_seconds_is_never_silent_and_keeps_repeating()
    {
        var (policy, time, _) = Create();
        policy.OnKey(Down(Down0x28, 1000));

        var repeats = 0;
        for (var elapsed = 33; elapsed <= 10_000; elapsed += 33)
        {
            time.Advance(TimeSpan.FromMilliseconds(33));

            // The autorepeat of the system is a key-down without a key-up: swallowed, no Action, and it marks the entry as seen.
            var autorepeat = policy.OnKey(Down(Down0x28, 1000 + elapsed));
            Assert.True(autorepeat.Swallow);
            Assert.Empty(autorepeat.Actions);
            Assert.False(policy.IsKeyboardHoldSilent(time.GetUtcNow()), $"silent at {elapsed} ms");

            repeats += policy.OnTimer(time.GetUtcNow()).Actions.Count;
        }

        Assert.True(repeats > 50, $"the repeat grid went on: {repeats} repeats");
    }

    [Fact]
    public void A_key_that_passed_over_a_foreign_window_is_watched_too()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(T0);
        var routing = new InputRoutingState();
        routing.Apply(Route(1, InputMode.Shell));
        var policy = new InputPolicy(Config(), time, routing, new ForeignProbe());

        Assert.Empty(policy.OnKey(Down(Down0x28, 1000)).Actions);
        time.Advance(TimeSpan.FromMilliseconds(InputPolicy.HookSilenceMs + 1));

        Assert.True(policy.IsKeyboardHoldSilent(time.GetUtcNow()));
    }

    [Fact]
    public void A_waiting_long_press_is_dropped_by_the_reset_without_an_Action_and_the_key_up_gives_no_press()
    {
        var (policy, time, _) = Create(InputMode.Shell);

        // OK in the shell waits for its long.
        Assert.Empty(policy.OnKey(Down(0x0D, 1000)).Actions);
        Assert.NotNull(policy.NextDeadline);

        policy.ResetHookState();

        Assert.Null(policy.NextDeadline);
        time.Advance(TimeSpan.FromMilliseconds(700));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Empty(policy.OnKey(Up(0x0D, 1800)).Actions);
    }

    [Fact]
    public void A_held_gamepad_button_stays_after_the_reset_and_is_never_counted_as_a_silent_keyboard_hold()
    {
        var (policy, time, _) = Create();

        Assert.Equal(ActionKind.Down, Assert.Single(policy.OnGamepad(new GamepadSnapshot(1000, [GamepadButton.DpadDown])).Actions).Kind);
        time.Advance(TimeSpan.FromMilliseconds(InputPolicy.HookSilenceMs * 2));
        Assert.False(policy.IsKeyboardHoldSilent(time.GetUtcNow()));

        policy.ResetHookState();

        // Still the same hold: no new press for a button that stays down, and its repeat grid goes on (XInput does not lose a release).
        Assert.Empty(policy.OnGamepad(new GamepadSnapshot(8000, [GamepadButton.DpadDown])).Actions);
        Assert.NotNull(policy.NextDeadline);
    }

    [Fact]
    public void The_reset_with_nothing_held_does_nothing_and_a_fresh_policy_is_not_silent()
    {
        var (policy, time, _) = Create();

        Assert.False(policy.IsKeyboardHoldSilent(time.GetUtcNow().AddHours(1)));
        policy.ResetHookState();
        Assert.Null(policy.NextDeadline);
    }

    private sealed class ForeignProbe : IForegroundProbe
    {
        public bool IsManaged() => false;
    }
}
