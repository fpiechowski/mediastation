using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

public partial class InputPolicyTests
{
    // ── Long-press OK ─────────────────────────────────────────────────────────

    [Fact]
    public void Ok_in_shell_before_threshold_gives_press_only_on_key_up()
    {
        var (policy, time, _) = Create();

        Assert.True(policy.OnKey(Down(0x0D, 1000)).Swallow);

        // Press nie może zależeć od zegara TimeProvider: liczy się czas hooka.
        time.Advance(TimeSpan.FromMilliseconds(300));
        var up = policy.OnKey(Up(0x0D, 1300));

        Assert.True(up.Swallow);
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1300), Assert.Single(up.Actions));
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Ok_in_shell_after_threshold_gives_only_long_and_key_up_is_silent()
    {
        var (policy, time, _) = Create();

        policy.OnKey(Down(0x0D, 1000));
        time.Advance(TimeSpan.FromMilliseconds(600));

        var timer = policy.OnTimer(time.GetUtcNow());

        Assert.False(timer.Swallow);
        Assert.Equal(
            new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Keyboard, 1600),
            Assert.Single(timer.Actions));
        Assert.Null(policy.NextDeadline);

        var up = policy.OnKey(Up(0x0D, 1850));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
    }

    [Fact]
    public void Configured_long_press_threshold_drives_deadline_long_timestamp_and_press_window()
    {
        var (policy, time, _) = Create(longPressMs: 450);

        // Key-up przed progiem 450 ms daje jedno press, mimo że polityka nie używa wartości domyślnej.
        policy.OnKey(Down(0x0D, 1000));
        Assert.Equal(T0.AddMilliseconds(450), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(300));
        var up = policy.OnKey(Up(0x0D, 1300));
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1300), Assert.Single(up.Actions));
        Assert.Null(policy.NextDeadline);

        // Drugie naciśnięcie po progu 450 ms daje long z TsMono key-down + 450.
        policy.OnKey(Down(0x0D, 2000));
        Assert.Equal(T0.AddMilliseconds(750), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(450));
        var timer = policy.OnTimer(time.GetUtcNow());
        Assert.Equal(
            new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Keyboard, 2450),
            Assert.Single(timer.Actions));
    }

    [Fact]
    public void Key_up_press_uses_hook_time_not_the_provider_clock()
    {
        var (policy, time, _) = Create();

        policy.OnKey(Down(0x0D, 1000));

        // Zegar providera mija termin, ale OnTimer nie jest wołany; o press decyduje czas hooka.
        time.Advance(TimeSpan.FromMilliseconds(600));
        var up = policy.OnKey(Up(0x0D, 1400));

        Assert.True(up.Swallow);
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1400), Assert.Single(up.Actions));
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Ok_in_app_gives_press_on_key_down_and_arms_no_timer()
    {
        var (policy, _, _) = Create(InputMode.App, AppType.Web);

        var down = policy.OnKey(Down(0x0D, 1000));

        Assert.True(down.Swallow);
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1000), Assert.Single(down.Actions));
        Assert.Null(policy.NextDeadline);

        var up = policy.OnKey(Up(0x0D, 1050));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
    }

    [Fact]
    public void Timer_before_deadline_keeps_waiting()
    {
        var (policy, time, _) = Create();

        policy.OnKey(Down(0x0D, 1000));
        time.Advance(TimeSpan.FromMilliseconds(599));

        var decision = policy.OnTimer(time.GetUtcNow());

        Assert.False(decision.Swallow);
        Assert.Empty(decision.Actions);
        Assert.Equal(T0.AddMilliseconds(600), policy.NextDeadline);
    }

    [Fact]
    public void Late_timer_after_key_up_gives_no_action()
    {
        var (policy, time, _) = Create();

        policy.OnKey(Down(0x0D, 1000));
        var up = policy.OnKey(Up(0x0D, 1100));
        Assert.Single(up.Actions);

        time.Advance(TimeSpan.FromMilliseconds(600));
        var late = policy.OnTimer(time.GetUtcNow());

        Assert.False(late.Swallow);
        Assert.Empty(late.Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Late_timer_after_long_gives_no_second_action()
    {
        var (policy, time, _) = Create();

        policy.OnKey(Down(0x0D, 1000));
        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions);

        time.Advance(TimeSpan.FromMilliseconds(600));
        var late = policy.OnTimer(time.GetUtcNow());

        Assert.Empty(late.Actions);
        Assert.Null(policy.NextDeadline);
    }

    // ── Repeat trzymanej strzałki ─────────────────────────────────────────────

    [Fact]
    public void Held_arrow_repeats_after_delay_and_interval_until_key_up()
    {
        var (policy, time, _) = Create();

        Assert.Equal(Press(ActionKind.Up, ActionSource.Keyboard, 1000), Assert.Single(policy.OnKey(Down(0x26, 1000)).Actions));
        Assert.Equal(T0.AddMilliseconds(400), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(399));
        var early = policy.OnTimer(time.GetUtcNow());
        Assert.False(early.Swallow);
        Assert.Empty(early.Actions);
        Assert.Equal(T0.AddMilliseconds(400), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(1));
        var first = policy.OnTimer(time.GetUtcNow());
        Assert.False(first.Swallow);
        Assert.Equal(Repeat(ActionKind.Up, ActionSource.Keyboard, 1400), Assert.Single(first.Actions));
        Assert.Equal(T0.AddMilliseconds(520), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(120));
        var second = policy.OnTimer(time.GetUtcNow());
        Assert.Equal(Repeat(ActionKind.Up, ActionSource.Keyboard, 1520), Assert.Single(second.Actions));
        Assert.Equal(T0.AddMilliseconds(640), policy.NextDeadline);

        var up = policy.OnKey(Up(0x26, 1650));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
        Assert.Null(policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(120));
        var late = policy.OnTimer(time.GetUtcNow());
        Assert.False(late.Swallow);
        Assert.Empty(late.Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Repeat_thresholds_come_from_config()
    {
        var (policy, time, _) = Create(repeatDelayMs: 300, repeatIntervalMs: 80);

        policy.OnKey(Down(0x28, 1000));
        Assert.Equal(T0.AddMilliseconds(300), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(300));
        Assert.Equal(Repeat(ActionKind.Down, ActionSource.Keyboard, 1300), Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));
        Assert.Equal(T0.AddMilliseconds(380), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(80));
        Assert.Equal(Repeat(ActionKind.Down, ActionSource.Keyboard, 1380), Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));
    }

    [Fact]
    public void Late_timer_gives_one_repeat_and_snaps_the_grid_to_the_latest_deadline()
    {
        var (policy, time, _) = Create();

        policy.OnKey(Down(0x26, 1000));

        // 250 ms po pierwszym terminie 400: minęły trzy terminy siatki (400, 520 i 640), więc tsMono 1640
        // to trzeci repeat (1000 + 400 + 2 * 120), a siatka staje na 760.
        time.Advance(TimeSpan.FromMilliseconds(650));
        var timer = policy.OnTimer(time.GetUtcNow());

        Assert.False(timer.Swallow);
        Assert.Equal(Repeat(ActionKind.Up, ActionSource.Keyboard, 1640), Assert.Single(timer.Actions));
        Assert.Equal(T0.AddMilliseconds(760), policy.NextDeadline);
    }

    [Fact]
    public void Two_due_keys_repeat_in_deadline_order()
    {
        var (policy, time, _) = Create();

        policy.OnKey(Down(0x26, 1000));
        time.Advance(TimeSpan.FromMilliseconds(50));
        policy.OnKey(Down(0x25, 1050));

        // Terminy 400 (Up) i 450 (Left) minęły w jednym OnTimer; kolejność wynika z terminów, nie z VK.
        time.Advance(TimeSpan.FromMilliseconds(400));
        var timer = policy.OnTimer(time.GetUtcNow());

        Assert.False(timer.Swallow);
        Assert.Collection(
            timer.Actions,
            action => Assert.Equal(Repeat(ActionKind.Up, ActionSource.Keyboard, 1400), action),
            action => Assert.Equal(Repeat(ActionKind.Left, ActionSource.Keyboard, 1450), action));
        Assert.Equal(T0.AddMilliseconds(520), policy.NextDeadline);
    }

    [Fact]
    public void Autorepeat_does_not_shift_the_repeat_grid()
    {
        var (policy, time, _) = Create();

        policy.OnKey(Down(0x25, 1000));
        time.Advance(TimeSpan.FromMilliseconds(200));

        var autorepeat = policy.OnKey(Down(0x25, 1200));
        Assert.True(autorepeat.Swallow);
        Assert.Empty(autorepeat.Actions);
        Assert.Equal(T0.AddMilliseconds(400), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(200));
        Assert.Equal(
            Repeat(ActionKind.Left, ActionSource.Keyboard, 1400),
            Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));
    }

    [Theory]
    [InlineData(0xA6, ActionKind.Back)]
    [InlineData(0xAC, ActionKind.Home)]
    public void Held_non_arrow_key_never_repeats(int virtualKey, ActionKind kind)
    {
        var (policy, time, _) = Create();

        Assert.Equal(Press(kind, ActionSource.Keyboard, 1000), Assert.Single(policy.OnKey(Down(virtualKey, 1000)).Actions));
        Assert.Null(policy.NextDeadline);

        // repeatDelayMs + dwa interwały: gdyby siatka była uzbrojona, byłyby tu dwa repeat.
        time.Advance(TimeSpan.FromMilliseconds(640));
        var timer = policy.OnTimer(time.GetUtcNow());

        Assert.False(timer.Swallow);
        Assert.Empty(timer.Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Held_ok_in_shell_keeps_long_and_gets_no_repeat()
    {
        var (policy, time, _) = Create();

        Assert.True(policy.OnKey(Down(0x0D, 1000)).Swallow);

        time.Advance(TimeSpan.FromMilliseconds(600));
        var longDecision = policy.OnTimer(time.GetUtcNow());
        Assert.Equal(
            new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Keyboard, 1600),
            Assert.Single(longDecision.Actions));

        time.Advance(TimeSpan.FromMilliseconds(160));
        var timer = policy.OnTimer(time.GetUtcNow());

        Assert.Empty(timer.Actions);
        Assert.Null(policy.NextDeadline);

        var up = policy.OnKey(Up(0x0D, 1800));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
    }

    [Fact]
    public void Held_keyboard_key_never_repeats()
    {
        var time = new FakeTimeProvider(T0);
        var policy = new InputPolicy(WildcardConfig(), time, new InputRoutingState());

        var down = policy.OnKey(Down(0x71, 1000));
        Assert.True(down.Swallow);
        Assert.Equal(Press(ActionKind.Keyboard, ActionSource.Keyboard, 1000), Assert.Single(down.Actions));
        Assert.Null(policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(640));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Theory]
    [InlineData(0, 120)]
    [InlineData(400, 0)]
    [InlineData(-1, 120)]
    [InlineData(400, -1)]
    public void Non_positive_repeat_thresholds_arm_no_grid(int delay, int interval)
    {
        var (policy, time, _) = Create(repeatDelayMs: delay, repeatIntervalMs: interval);

        policy.OnKey(Down(0x26, 1000));
        Assert.Null(policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(640));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Missing_key_up_stops_repeats_after_max_hold_and_the_next_key_down_starts_a_new_press()
    {
        var (policy, time, _) = Create();

        Assert.True(policy.OnKey(Down(0x26, 1000)).Swallow);
        time.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Equal(Repeat(ActionKind.Up, ActionSource.Keyboard, 1400), Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));

        // Key-up nie dociera (blokada pulpitu, UAC, odpięta klawiatura): guard kończy siatkę bez emisji.
        time.Advance(TimeSpan.FromMilliseconds(InputPolicy.MaxRepeatHoldMs));
        var guard = policy.OnTimer(time.GetUtcNow());

        Assert.False(guard.Swallow);
        Assert.Empty(guard.Actions);
        Assert.Null(policy.NextDeadline);

        // A key-down older than MaxRepeatHoldMs starts a new press: press and a new grid (ticket 8.10).
        var again = policy.OnKey(Down(0x26, 70000));
        Assert.True(again.Swallow);
        Assert.Equal(Press(ActionKind.Up, ActionSource.Keyboard, 70000), Assert.Single(again.Actions));
        Assert.Equal(time.GetUtcNow().AddMilliseconds(400), policy.NextDeadline);

        var up = policy.OnKey(Up(0x26, 80000));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
        Assert.Null(policy.NextDeadline);
    }

    // ── Ticket 8.16 (AD-8, "Przytrzymanie w osk"): the held OK repeats after its long ──────────────────────

    [Fact]
    public void Held_ok_in_osk_repeats_on_the_grid_after_long_and_key_up_ends_it()
    {
        var (policy, time, _) = Create(InputMode.Osk);

        Assert.True(policy.OnKey(Down(0x0D, 1000)).Swallow);
        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Equal(
            new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Keyboard, 1600),
            Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions));

        // The first repeat is one interval after the long deadline; the nth is down + longPressMs + n * repeatIntervalMs.
        Assert.Equal(time.GetUtcNow().AddMilliseconds(120), policy.NextDeadline);
        for (var n = 1; n <= 3; n++)
        {
            time.Advance(TimeSpan.FromMilliseconds(120));
            var timer = policy.OnTimer(time.GetUtcNow());
            Assert.False(timer.Swallow);
            Assert.Equal(Repeat(ActionKind.Ok, ActionSource.Keyboard, 1600 + (n * 120)), Assert.Single(timer.Actions));
        }

        var up = policy.OnKey(Up(0x0D, 1960));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
        Assert.Null(policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(360));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
    }

    [Fact]
    public void Held_ok_in_osk_gets_one_repeat_from_a_late_timer_and_skips_the_missed_terms()
    {
        var (policy, time, _) = Create(InputMode.Osk);

        policy.OnKey(Down(0x0D, 1000));
        time.Advance(TimeSpan.FromMilliseconds(600));
        policy.OnTimer(time.GetUtcNow());

        // The window thread was busy for 3.5 intervals: one repeat, stamped with the latest term that passed.
        time.Advance(TimeSpan.FromMilliseconds(420));
        var late = policy.OnTimer(time.GetUtcNow());
        Assert.Equal(Repeat(ActionKind.Ok, ActionSource.Keyboard, 1600 + (3 * 120)), Assert.Single(late.Actions));
        Assert.Equal(T0.AddMilliseconds(600 + 480), policy.NextDeadline);
    }

    [Fact]
    public void Held_ok_in_osk_stops_repeating_when_the_mode_leaves_osk()
    {
        var (policy, time, routing) = Create(InputMode.Osk);

        policy.OnKey(Down(0x0D, 1000));
        time.Advance(TimeSpan.FromMilliseconds(600));
        policy.OnTimer(time.GetUtcNow());
        time.Advance(TimeSpan.FromMilliseconds(120));
        Assert.Single(policy.OnTimer(time.GetUtcNow()).Actions);

        Assert.True(routing.Apply(Route(2, InputMode.App, AppType.Web)));
        time.Advance(TimeSpan.FromMilliseconds(240));

        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Held_ok_in_osk_without_a_key_up_stops_at_the_max_hold_from_the_key_down()
    {
        var (policy, time, _) = Create(InputMode.Osk);

        policy.OnKey(Down(0x0D, 1000));
        time.Advance(TimeSpan.FromMilliseconds(600));
        policy.OnTimer(time.GetUtcNow());

        // The key-up is lost: the grid ends without emission once MaxRepeatHoldMs from the key-down has passed.
        time.Advance(TimeSpan.FromMilliseconds(InputPolicy.MaxRepeatHoldMs));
        var guard = policy.OnTimer(time.GetUtcNow());

        Assert.Empty(guard.Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Ok_pressed_before_the_threshold_in_osk_arms_no_grid()
    {
        var (policy, time, _) = Create(InputMode.Osk);

        policy.OnKey(Down(0x0D, 1000));
        time.Advance(TimeSpan.FromMilliseconds(300));
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1300), Assert.Single(policy.OnKey(Up(0x0D, 1300)).Actions));

        time.Advance(TimeSpan.FromMilliseconds(600));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Null(policy.NextDeadline);
    }
}
