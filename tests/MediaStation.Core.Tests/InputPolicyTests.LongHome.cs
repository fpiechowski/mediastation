using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Home from the hook (AD-8, "Długi Home = klawisz Windows", ticket backlog-29): <c>press</c> on the key-up before the
/// <c>timing.longPressMs</c> threshold, <c>long</c> after it, like OK in <c>shell</c>. The rule holds for the keyboard and
/// the <c>remote</c> in every mode. <c>gamepadHome</c> stays an immediate <c>press</c>.
/// </summary>
public partial class InputPolicyTests
{
    private static Action Long(ActionKind kind, ActionSource source, long tsMono) =>
        new(kind, ActionPhase.Long, source, tsMono);

    private static (InputPolicy Policy, FakeTimeProvider Time, InputRoutingState Routing) CreateWildcard(
        InputMode mode = InputMode.Shell,
        AppType? appType = null,
        IForegroundProbe? probe = null)
    {
        var time = new FakeTimeProvider(T0);
        var routing = new InputRoutingState();
        routing.Apply(Route(1, mode, appType));
        return (new InputPolicy(WildcardConfig(), time, routing, probe), time, routing);
    }

    [Fact]
    public void Short_home_gives_no_press_on_key_down_and_one_press_on_key_up()
    {
        var (policy, _, _) = CreateWildcard();

        var down = policy.OnKey(Down(0x24, 1000));
        Assert.True(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.NotNull(policy.NextDeadline);

        var up = policy.OnKey(Up(0x24, 1150));
        Assert.True(up.Swallow);
        Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1150), Assert.Single(up.Actions));
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Held_home_gives_one_long_after_the_threshold_and_nothing_on_key_up()
    {
        var (policy, time, _) = CreateWildcard();

        Assert.Empty(policy.OnKey(Down(0x24, 1000)).Actions);

        time.Advance(TimeSpan.FromMilliseconds(600));
        var timer = policy.OnTimer(time.GetUtcNow());
        Assert.Equal(Long(ActionKind.Home, ActionSource.Keyboard, 1600), Assert.Single(timer.Actions));
        Assert.Null(policy.NextDeadline);

        var autorepeat = policy.OnKey(Down(0x24, 1630));
        Assert.True(autorepeat.Swallow);
        Assert.Empty(autorepeat.Actions);

        var up = policy.OnKey(Up(0x24, 1900));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
    }

    [Fact]
    public void Held_home_gets_no_repeat_after_its_long()
    {
        var (policy, time, _) = CreateWildcard();

        policy.OnKey(Down(0x24, 1000));
        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions);

        time.Advance(TimeSpan.FromMilliseconds(2000));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Remote_home_over_a_foreign_window_gives_long_and_nothing_on_key_up()
    {
        var (policy, time, _) = CreateWildcard(probe: new ForeignProbe());

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 950, 0x0C, RemoteHomeUsage));
        var down = policy.OnKey(Down(0xAC, 1000, injected: true));
        Assert.True(down.Swallow);
        Assert.Empty(down.Actions);

        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(Long(ActionKind.Home, ActionSource.Remote, 1600), Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));

        var up = policy.OnKey(Up(0xAC, 1700));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
    }

    [Fact]
    public void Remote_home_over_a_foreign_window_released_before_the_threshold_gives_press_on_key_up()
    {
        var (policy, _, _) = CreateWildcard(probe: new ForeignProbe());

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 950, 0x0C, RemoteHomeUsage));
        Assert.Empty(policy.OnKey(Down(0xAC, 1000, injected: true)).Actions);

        var up = policy.OnKey(Up(0xAC, 1200));
        Assert.True(up.Swallow);
        Assert.Equal(Press(ActionKind.Home, ActionSource.Remote, 1200), Assert.Single(up.Actions));
    }

    [Fact]
    public void Keyboard_home_over_a_foreign_window_passes_without_actions_and_without_swallow()
    {
        var (policy, time, _) = CreateWildcard(probe: new ForeignProbe());

        var down = policy.OnKey(Down(0x24, 1000));
        Assert.False(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.Null(policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);

        var up = policy.OnKey(Up(0x24, 1700));
        Assert.False(up.Swallow);
        Assert.Empty(up.Actions);
    }

    [Fact]
    public void Second_vk_mapped_to_home_in_the_window_is_swallowed_and_the_first_gives_one_press()
    {
        var (policy, _, _) = CreateWildcard();

        Assert.Empty(policy.OnKey(Down(0xAC, 1000)).Actions);

        var second = policy.OnKey(Down(0x24, 1100));
        Assert.True(second.Swallow);
        Assert.Empty(second.Actions);

        var secondUp = policy.OnKey(Up(0x24, 1120));
        Assert.True(secondUp.Swallow);
        Assert.Empty(secondUp.Actions);

        Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1200), Assert.Single(policy.OnKey(Up(0xAC, 1200)).Actions));
    }

    [Fact]
    public void Echo_key_down_after_a_key_up_in_the_window_is_swallowed_without_a_deadline()
    {
        var (policy, time, _) = CreateWildcard();

        policy.OnKey(Down(0xAC, 1000));
        Assert.Single(policy.OnKey(Up(0xAC, 1050)).Actions);

        var echo = policy.OnKey(Down(0xAC, 1100));
        Assert.True(echo.Swallow);
        Assert.Empty(echo.Actions);
        Assert.Null(policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(700));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);

        var echoUp = policy.OnKey(Up(0xAC, 1150));
        Assert.True(echoUp.Swallow);
        Assert.Empty(echoUp.Actions);
    }

    [Fact]
    public void The_coalescing_window_counts_from_key_down_to_key_down()
    {
        var (policy, _, _) = CreateWildcard();

        policy.OnKey(Down(0xAC, 1000));
        Assert.Single(policy.OnKey(Up(0xAC, 1050)).Actions);

        // The second press comes exactly HomeCoalesceMs after the first key-down: it is a new press.
        Assert.Empty(policy.OnKey(Down(0xAC, 1000 + InputPolicy.HomeCoalesceMs)).Actions);
        Assert.NotNull(policy.NextDeadline);
        Assert.Equal(
            Press(ActionKind.Home, ActionSource.Keyboard, 1300),
            Assert.Single(policy.OnKey(Up(0xAC, 1300)).Actions));
    }

    [Fact]
    public void Home_after_a_waiting_ok_gives_press_at_once_and_ok_keeps_its_long()
    {
        var (policy, time, _) = CreateWildcard();

        Assert.Empty(policy.OnKey(Down(0x0D, 1000)).Actions);

        var home = policy.OnKey(Down(0x24, 1100));
        Assert.True(home.Swallow);
        Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1100), Assert.Single(home.Actions));
        Assert.Empty(policy.OnKey(Up(0x24, 1150)).Actions);

        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(Long(ActionKind.Ok, ActionSource.Keyboard, 1600), Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));
    }

    [Fact]
    public void Ok_after_a_waiting_home_gives_press_at_once()
    {
        var (policy, _, _) = CreateWildcard();

        Assert.Empty(policy.OnKey(Down(0x24, 1000)).Actions);

        var ok = policy.OnKey(Down(0x0D, 1100));
        Assert.True(ok.Swallow);
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1100), Assert.Single(ok.Actions));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_mode_change_while_home_is_held_keeps_its_deadline(bool reachThreshold)
    {
        var (policy, time, routing) = CreateWildcard();

        Assert.Empty(policy.OnKey(Down(0x24, 1000)).Actions);
        routing.Apply(Route(2, InputMode.App, AppType.Web));

        if (reachThreshold)
        {
            time.Advance(TimeSpan.FromMilliseconds(600));
            Assert.Equal(Long(ActionKind.Home, ActionSource.Keyboard, 1600), Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));
        }
        else
        {
            Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1200), Assert.Single(policy.OnKey(Up(0x24, 1200)).Actions));
        }
    }

    [Theory]
    [InlineData(InputMode.Shell, null)]
    [InlineData(InputMode.Osk, null)]
    [InlineData(InputMode.App, AppType.Web)]
    [InlineData(InputMode.App, AppType.Moonlight)]
    [InlineData(InputMode.App, AppType.Native)]
    public void Home_gives_press_on_key_up_and_long_after_the_threshold_in_every_mode(InputMode mode, AppType? appType)
    {
        var (policy, time, _) = CreateWildcard(mode, appType);

        Assert.Empty(policy.OnKey(Down(0x24, 1000)).Actions);
        Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1100), Assert.Single(policy.OnKey(Up(0x24, 1100)).Actions));

        Assert.Empty(policy.OnKey(Down(0x24, 2000)).Actions);
        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(Long(ActionKind.Home, ActionSource.Keyboard, 2600), Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));
    }

    [Fact]
    public void A_hook_reset_while_home_is_held_gives_no_action_and_the_next_press_arms_again()
    {
        var (policy, time, _) = CreateWildcard();

        Assert.Empty(policy.OnKey(Down(0x24, 1000)).Actions);
        policy.ResetHookState();
        Assert.Null(policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(700));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Empty(policy.OnKey(Up(0x24, 1800)).Actions);

        Assert.Empty(policy.OnKey(Down(0x24, 3000)).Actions);
        Assert.NotNull(policy.NextDeadline);
    }

    [Fact]
    public void A_stale_home_entry_is_replaced_by_a_new_press_that_arms_the_deadline()
    {
        var (policy, _, _) = CreateWildcard();

        Assert.Empty(policy.OnKey(Down(0x24, 1000)).Actions);

        var stale = policy.OnKey(Down(0x24, 1000 + InputPolicy.MaxRepeatHoldMs + 1));
        Assert.True(stale.Swallow);
        Assert.Empty(stale.Actions);
        Assert.NotNull(policy.NextDeadline);

        Assert.Equal(
            Press(ActionKind.Home, ActionSource.Keyboard, 1000 + InputPolicy.MaxRepeatHoldMs + 100),
            Assert.Single(policy.OnKey(Up(0x24, 1000 + InputPolicy.MaxRepeatHoldMs + 100)).Actions));
    }

    [Fact]
    public void Gamepad_home_combination_still_gives_one_press_at_once_without_a_deadline()
    {
        var (policy, _, _) = Create();

        var combo = policy.OnGamepad(new GamepadSnapshot(1000, [GamepadButton.Back, GamepadButton.Start]));

        Assert.Equal(Press(ActionKind.Home, ActionSource.Gamepad, 1000), Assert.Single(combo.Actions));
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Own_windows_key_returning_from_the_hook_gives_no_actions_and_is_not_swallowed()
    {
        var (policy, _, _) = CreateWildcard();

        var down = policy.OnKey(Down(0x5B, 1000, injected: true, extraInfo: InjectionMarker.MediaStation));
        var up = policy.OnKey(Up(0x5B, 1050, injected: true, extraInfo: InjectionMarker.MediaStation));

        Assert.False(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.False(up.Swallow);
        Assert.Empty(up.Actions);
        Assert.Null(policy.NextDeadline);
    }
}
