using System.Reflection;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;

namespace MediaStation.Core.Tests;

/// <summary>
/// A lost key-up must not freeze a swallowed arrow or a long-press OK (DW-223, ticket 8.10), and a routing mode change
/// ends the repeat grid and the waiting long of keys pressed in the previous mode without emission (AD-8, DW-6).
/// </summary>
public partial class InputPolicyTests
{
    private const int StaleGapMs = InputPolicy.MaxRepeatHoldMs + 1;

    [Theory]
    [InlineData(InputMode.Shell, null)]
    [InlineData(InputMode.App, AppType.Web)]
    [InlineData(InputMode.Osk, null)]
    public void Arrow_without_key_up_stops_repeating_and_the_next_key_down_after_max_hold_starts_a_new_press(
        InputMode mode,
        AppType? appType)
    {
        var (policy, time, _) = Create(mode, appType);

        Assert.Equal(Press(ActionKind.Up, ActionSource.Keyboard, 1000), Assert.Single(policy.OnKey(Down(0x26, 1000)).Actions));
        time.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Equal(Repeat(ActionKind.Up, ActionSource.Keyboard, 1400), Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));

        // At the bound (and before it) a key-down is still system autorepeat: swallowed, no Actions.
        var atBound = policy.OnKey(Down(0x26, 1000 + InputPolicy.MaxRepeatHoldMs));
        Assert.True(atBound.Swallow);
        Assert.Empty(atBound.Actions);

        // The key-up never comes: the grid ends at MaxRepeatHoldMs without emission.
        time.Advance(TimeSpan.FromMilliseconds(InputPolicy.MaxRepeatHoldMs));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Null(policy.NextDeadline);

        var again = policy.OnKey(Down(0x26, 1000 + StaleGapMs));
        Assert.True(again.Swallow);
        Assert.Equal(Press(ActionKind.Up, ActionSource.Keyboard, 1000 + StaleGapMs), Assert.Single(again.Actions));
        Assert.Equal(time.GetUtcNow().AddMilliseconds(400), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Equal(
            Repeat(ActionKind.Up, ActionSource.Keyboard, 1000 + StaleGapMs + 400),
            Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));
    }

    [Theory]
    [InlineData(InputMode.Shell)]
    [InlineData(InputMode.Osk)]
    public void Ok_without_key_up_after_long_starts_a_new_press_on_the_next_key_down_after_max_hold(InputMode mode)
    {
        var (policy, time, _) = Create(mode);

        policy.OnKey(Down(0x0D, 1000));
        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(
            new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Keyboard, 1600),
            Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));

        // Within the window the key-down is autorepeat of the same hold.
        var atBound = policy.OnKey(Down(0x0D, 1000 + InputPolicy.MaxRepeatHoldMs));
        Assert.True(atBound.Swallow);
        Assert.Empty(atBound.Actions);

        // In osk the long armed the repeat grid (ticket 8.16), which the autorepeat does not move.
        Assert.Equal(mode == InputMode.Osk ? T0.AddMilliseconds(720) : null, policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(InputPolicy.MaxRepeatHoldMs));
        var again = policy.OnKey(Down(0x0D, 1000 + StaleGapMs));
        Assert.True(again.Swallow);
        Assert.Empty(again.Actions);
        Assert.Equal(time.GetUtcNow().AddMilliseconds(600), policy.NextDeadline);

        var up = policy.OnKey(Up(0x0D, 1000 + StaleGapMs + 100));
        Assert.True(up.Swallow);
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1000 + StaleGapMs + 100), Assert.Single(up.Actions));
    }

    [Theory]
    [InlineData(InputMode.Shell)]
    [InlineData(InputMode.Osk)]
    public void Stale_entry_with_a_waiting_long_releases_it_and_the_new_key_down_arms_its_own_term(InputMode mode)
    {
        var (policy, time, _) = Create(mode);

        policy.OnKey(Down(0x0D, 1000));
        Assert.Equal(T0.AddMilliseconds(600), policy.NextDeadline);

        // The timer never ran and the key-up got lost: the waiting long must not block the new press.
        time.Advance(TimeSpan.FromMilliseconds(StaleGapMs));
        var again = policy.OnKey(Down(0x0D, 1000 + StaleGapMs));
        Assert.True(again.Swallow);
        Assert.Empty(again.Actions);
        Assert.Equal(time.GetUtcNow().AddMilliseconds(600), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(
            new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Keyboard, 1000 + StaleGapMs + 600),
            Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));
        Assert.Equal(mode == InputMode.Osk ? time.GetUtcNow().AddMilliseconds(120) : null, policy.NextDeadline);
    }

    [Theory]
    [InlineData(InputMode.App, AppType.Web)]
    [InlineData(InputMode.Osk, null)]
    public void Mode_change_during_hold_ends_the_arrow_grid_without_emission_and_key_up_follows_the_key_down(
        InputMode newMode,
        AppType? newAppType)
    {
        var (policy, time, routing) = Create();

        Assert.Equal(Press(ActionKind.Up, ActionSource.Keyboard, 1000), Assert.Single(policy.OnKey(Down(0x26, 1000)).Actions));
        Assert.True(routing.Apply(Route(2, newMode, newAppType)));

        time.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Null(policy.NextDeadline);

        // The decision of the key-down rules the autorepeat and the key-up in the new mode.
        var autorepeat = policy.OnKey(Down(0x26, 1500));
        Assert.True(autorepeat.Swallow);
        Assert.Empty(autorepeat.Actions);

        var up = policy.OnKey(Up(0x26, 1600));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
    }

    [Fact]
    public void Mode_change_during_hold_ends_the_waiting_long_without_emission_and_key_up_gives_no_press()
    {
        var (policy, time, routing) = Create();

        policy.OnKey(Down(0x0D, 1000));
        Assert.True(routing.Apply(Route(2, InputMode.Osk)));

        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Null(policy.NextDeadline);

        var up = policy.OnKey(Up(0x0D, 1700));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
    }

    [Fact]
    public void Mode_change_before_key_up_gives_no_press_even_when_no_timer_ran()
    {
        var (policy, _, routing) = Create();

        policy.OnKey(Down(0x0D, 1000));
        Assert.True(routing.Apply(Route(2, InputMode.App, AppType.Web)));

        var up = policy.OnKey(Up(0x0D, 1100));

        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Second_ok_held_in_parallel_from_the_pad_gets_press_at_once_and_leaves_the_first_long_deadline_alone()
    {
        var (policy, _, _) = Create();

        policy.OnKey(Down(0x0D, 1000));
        Assert.Equal(T0.AddMilliseconds(600), policy.NextDeadline);

        // One long deadline (AD-8): the pad A cannot arm a second one, so its press comes at once.
        var pad = policy.OnGamepad(new GamepadSnapshot(1100, [GamepadButton.A]));
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Gamepad, 1100), Assert.Single(pad.Actions));
        Assert.Equal(T0.AddMilliseconds(600), policy.NextDeadline);

        // The keyboard hold still owns the long: its key-up before the threshold gives its own press.
        var up = policy.OnKey(Up(0x0D, 1300));
        Assert.True(up.Swallow);
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1300), Assert.Single(up.Actions));
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Releasing_a_stale_entry_does_not_clear_the_long_waiting_for_another_source()
    {
        var (policy, time, _) = Create();

        // Back has no repeat grid and never waits for a long; its entry goes stale when the key-up is lost.
        Assert.Single(policy.OnKey(Down(0xA6, 1000)).Actions);
        Assert.Empty(policy.OnGamepad(new GamepadSnapshot(1000, [GamepadButton.A])).Actions);
        Assert.Equal(T0.AddMilliseconds(600), policy.NextDeadline);

        // The stale Back entry is released by its next key-down; the pad A keeps the single pending long.
        var again = policy.OnKey(Down(0xA6, 1000 + StaleGapMs));
        Assert.Equal(Press(ActionKind.Back, ActionSource.Keyboard, 1000 + StaleGapMs), Assert.Single(again.Actions));
        Assert.Equal(T0.AddMilliseconds(600), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(
            new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Gamepad, 1600),
            Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));
    }

    [Fact]
    public void Hold_state_is_only_reachable_through_operations_of_the_hold_grid()
    {
        const BindingFlags flags = BindingFlags.Instance
            | BindingFlags.Static
            | BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.DeclaredOnly;
        var type = typeof(InputHolds);

        // A collection member that is not private lets a caller mutate the hold state from outside.
        foreach (var field in type.GetFields(flags).Where(field => !field.IsPrivate))
        {
            Assert.False(IsCollection(field.FieldType), $"Field {field.Name} exposes a collection.");
        }

        foreach (var property in type.GetProperties(flags))
        {
            Assert.False(IsCollection(property.PropertyType), $"Property {property.Name} exposes a collection.");
            Assert.True(
                property.SetMethod is null || property.SetMethod.IsPrivate,
                $"Property {property.Name} has a setter that is not private.");
        }

        static bool IsCollection(Type candidate) =>
            candidate != typeof(string) && typeof(System.Collections.IEnumerable).IsAssignableFrom(candidate);
    }
}
