using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// The policy and the learned buttons (AD-28): the step of the learning gives one answer for each button and no Action, the map changes between two events,
/// and a HID button works from every device (E04-REQ-01 to E04-REQ-06).
/// </summary>
public class LearningInputPolicyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
    private const string DonglePath = @"\\?\HID#VID_1915&PID_1025&MI_01#1";
    private const string OtherPath = @"\\?\HID#VID_046D&PID_C52B#1";
    private const int RareKey = 0xB3;
    private const int RareUsage = 0x00CF;
    private const int Esc = 0x1B;

    private sealed class Probe : IForegroundProbe
    {
        public bool Managed { get; set; } = true;

        public bool IsManaged() => Managed;
    }

    private sealed record Rig(InputPolicy Policy, FakeTimeProvider Time, InputRoutingState Routing, InputMapState Map, Probe Foreground)
    {
        public void Mode(InputMode mode, long? learnId = null, AppType? appType = null) =>
            Routing.Apply(new SetInputRouting(Routing.Current.Epoch + 1, mode, appType, PointerPolicy.Blocked, Routing.Current.Epoch + 1, LearnId: learnId));

        public void Learned(params LearnedButton[] buttons) => Map.Apply(new SetInputMap(1) { Learned = buttons });

        public InputDecision Down(int key, long timeMs) => Policy.OnKey(new KeyStroke(key, KeyTransition.Down, false, timeMs));

        public InputDecision Up(int key, long timeMs) => Policy.OnKey(new KeyStroke(key, KeyTransition.Up, false, timeMs));

        public InputDecision Hid(int usage, long timeMs, string path = DonglePath) => Policy.OnHidConsumer(new HidConsumerReport(path, timeMs, 0x0C, usage));

        public InputDecision Advance(int ms)
        {
            Time.Advance(TimeSpan.FromMilliseconds(ms));
            return Policy.OnTimer(Time.GetUtcNow());
        }
    }

    private static InputConfig Config() => new(
        [new InputDevice("VID_1915&PID_1025", ActionSource.Remote, new Dictionary<string, ActionKind> { ["0xAC"] = ActionKind.Home })],
        [GamepadButton.Back, GamepadButton.Start]);

    private static Rig Create(InputMode mode = InputMode.Learning, long learnId = 1, params LearnedButton[] learned)
    {
        var time = new FakeTimeProvider(T0);
        var routing = new InputRoutingState();
        var map = new InputMapState(Config(), learned);
        var foreground = new Probe();
        var rig = new Rig(new InputPolicy(Config(), time, routing, foreground, map), time, routing, map, foreground);
        rig.Mode(mode, mode == InputMode.Learning ? learnId : null);
        return rig;
    }

    private static RawButtonObserved Answer(InputDecision decision)
    {
        Assert.Empty(decision.Actions);
        return Assert.IsType<RawButtonObserved>(decision.Button);
    }

    private static void Silent(InputDecision decision)
    {
        Assert.Empty(decision.Actions);
        Assert.Null(decision.Button);
    }

    [Fact]
    public void A_key_is_swallowed_and_answers_at_its_release()
    {
        var rig = Create();

        var down = rig.Down(RareKey, 1000);
        Assert.True(down.Swallow);
        Silent(down);
        var up = rig.Up(RareKey, 1100);

        Assert.True(up.Swallow);
        var button = Answer(up);
        Assert.Equal((1L, ButtonSource.Key, (ActionKind?)null, ButtonPress.Short, false), (button.LearnId, button.Source!.Value, button.KnownFunction, button.Press, button.System));
        Assert.Equal(RareKey, button.Code);
    }

    [Fact]
    public void A_key_of_the_map_answers_with_its_function_and_gives_no_action()
    {
        var rig = Create();

        rig.Down(0x26, 1000);
        var button = Answer(rig.Up(0x26, 1050));

        Assert.Equal((ActionKind?)ActionKind.Up, button.KnownFunction);
    }

    [Fact]
    public void A_key_of_the_system_goes_to_windows_and_its_answer_has_no_code()
    {
        var rig = Create();

        var down = rig.Down(0x41, 1000);
        var up = rig.Up(0x41, 1050);

        Assert.False(down.Swallow);
        Assert.False(up.Swallow);
        var button = Answer(up);
        Assert.True(button.System);
        Assert.Null(button.Code);
    }

    [Fact]
    public void A_key_held_from_before_the_step_is_no_answer()
    {
        var rig = Create(InputMode.Shell);
        Assert.True(rig.Down(0x0D, 1000).Swallow);
        rig.Mode(InputMode.Learning, 1);

        Silent(rig.Down(0x0D, 1100));
        var up = rig.Up(0x0D, 1200);

        Assert.True(up.Swallow);
        Silent(up);
    }

    [Fact]
    public void A_short_back_and_a_home_answer_like_every_button_and_a_long_home_sends_no_windows_key()
    {
        var rig = Create();
        rig.Down(Esc, 1000);
        Assert.Equal((ActionKind?)ActionKind.Back, Answer(rig.Up(Esc, 1100)).KnownFunction);

        rig.Down(0x24, 2000);
        Silent(rig.Advance(700));
        var home = Answer(rig.Up(0x24, 2800));

        Assert.Equal(((ActionKind?)ActionKind.Home, ButtonPress.Short), (home.KnownFunction, home.Press));
    }

    [Theory]
    [InlineData(Esc)]
    [InlineData(RareKey)]
    public void A_held_back_answers_long_after_600_ms_and_its_release_gives_nothing(int key)
    {
        // RareKey is a learned Back.
        var rig = Create(learned: new LearnedButton(ActionKind.Back, ButtonSource.Key, RareKey));
        rig.Down(key, 1000);
        Silent(rig.Advance(599));

        var held = Answer(rig.Advance(1));
        var up = rig.Up(key, 1700);

        Assert.Equal(((ActionKind?)ActionKind.Back, ButtonPress.Long), (held.KnownFunction, held.Press));
        Assert.True(up.Swallow);
        Silent(up);
    }

    [Fact]
    public void Keys_over_a_foreign_window_go_to_it_but_the_home_of_the_remote_still_leads_home()
    {
        var rig = Create();
        rig.Foreground.Managed = false;

        Assert.False(rig.Down(RareKey, 1000).Swallow);
        var up = rig.Up(RareKey, 1100);
        Assert.False(up.Swallow);
        Silent(up);

        rig.Hid(0x223, 2000);
        // The dongle types its Home key as an injected key.
        var home = rig.Policy.OnKey(new KeyStroke(0xAC, KeyTransition.Down, true, 2010));
        Assert.Equal(new Contracts.Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 2010), Assert.Single(home.Actions));
    }

    [Fact]
    public void A_hid_button_answers_at_its_release_after_the_correlation_window()
    {
        var rig = Create();

        Silent(rig.Hid(RareUsage, 1000));
        var button = Answer(rig.Hid(0, 1200));

        Assert.Equal((ButtonSource.Hid, RareUsage), (button.Source!.Value, button.Code!.Value));
    }

    [Fact]
    public void A_fast_release_waits_for_the_window_and_a_key_in_it_is_the_answer()
    {
        var rig = Create();
        rig.Hid(RareUsage, 1000);
        Silent(rig.Hid(0, 1010));
        var button = Answer(rig.Advance(40));
        Assert.Equal(ButtonSource.Hid, button.Source);

        rig.Hid(RareUsage, 2000);
        rig.Hid(0, 2010);
        rig.Down(RareKey, 2020);
        Silent(rig.Advance(100));
        Assert.Equal((ButtonSource.Key, RareKey), (Answer(rig.Up(RareKey, 2100)).Source!.Value, RareKey));
    }

    [Fact]
    public void A_report_after_its_key_is_no_second_answer_while_the_key_is_held_and_after_its_release()
    {
        var held = Create();
        held.Down(RareKey, 1000);
        Silent(held.Hid(RareUsage, 1010));
        Silent(held.Hid(0, 1090));
        Silent(held.Advance(100));
        Assert.Equal(ButtonSource.Key, Answer(held.Up(RareKey, 1100)).Source);

        var released = Create();
        released.Down(0x26, 1000);
        Assert.Equal((ActionKind?)ActionKind.Up, Answer(released.Up(0x26, 1020)).KnownFunction);
        Silent(released.Hid(RareUsage, 1030));
        Silent(released.Hid(0, 1200));
        Silent(released.Advance(200));

        // The next press of a HID button is an answer again.
        released.Hid(RareUsage, 3000);
        Assert.Equal(ButtonSource.Hid, Answer(released.Hid(0, 3200)).Source);
    }

    [Theory]
    [InlineData(995)]
    [InlineData(1080)]
    public void A_key_that_comes_while_its_report_waits_is_the_answer(long keyMs)
    {
        // The two clocks can put the key a little before the report, and a slow remote can send it after the correlation window.
        var rig = Create();
        rig.Hid(RareUsage, 1000);
        rig.Down(RareKey, keyMs);

        Silent(rig.Hid(0, 1200));
        Silent(rig.Advance(200));

        Assert.Equal(ButtonSource.Key, Answer(rig.Up(RareKey, 1210)).Source);
    }

    [Fact]
    public void A_learned_hid_home_over_a_foreign_window_leads_home_from_the_step_too()
    {
        var rig = Create(learned: [new(ActionKind.Home, ButtonSource.Hid, 0x40), new(ActionKind.Up, ButtonSource.Hid, 0x41)]);
        rig.Foreground.Managed = false;

        var home = rig.Hid(0x40, 1000, OtherPath);

        Assert.Equal(new Contracts.Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1000), Assert.Single(home.Actions));
        Assert.Null(home.Button);
        Silent(rig.Hid(0, 1200, OtherPath));
        Silent(rig.Hid(0x41, 1300, OtherPath));
        Silent(rig.Hid(0, 1500, OtherPath));
    }

    [Fact]
    public void A_back_that_ended_the_step_stays_silent_until_its_release()
    {
        var key = Create();
        key.Down(Esc, 1000);
        Answer(key.Advance(600));
        key.Mode(InputMode.Shell);
        var repeat = key.Down(Esc, 1650);
        var up = key.Up(Esc, 1700);
        Assert.True(repeat.Swallow);
        Assert.True(up.Swallow);
        Silent(repeat);
        Silent(up);

        var pad = Create();
        pad.Policy.OnGamepad(new GamepadSnapshot(1000, [GamepadButton.B]));
        Answer(pad.Advance(600));
        pad.Mode(InputMode.Shell);
        Silent(pad.Policy.OnGamepad(new GamepadSnapshot(1650, [GamepadButton.B])));
        Silent(pad.Policy.OnGamepad(new GamepadSnapshot(1700, [])));
    }

    [Fact]
    public void The_home_combination_held_out_of_the_step_gives_no_home()
    {
        var rig = Create();
        Silent(rig.Policy.OnGamepad(new GamepadSnapshot(1000, [GamepadButton.Back, GamepadButton.Start])));
        rig.Mode(InputMode.Shell);

        Silent(rig.Policy.OnGamepad(new GamepadSnapshot(1100, [GamepadButton.Back, GamepadButton.Start])));
    }

    [Fact]
    public void A_reset_of_the_hook_frees_the_presses_of_the_step()
    {
        var rig = Create();
        rig.Down(RareKey, 1000);
        rig.Policy.ResetHookState();

        Silent(rig.Hid(RareUsage, 5000));
        Assert.Equal(ButtonSource.Hid, Answer(rig.Hid(0, 5200)).Source);
    }

    [Fact]
    public void A_passed_key_with_a_lost_release_answers_after_the_silence_limit()
    {
        var rig = Create(InputMode.Shell);
        Assert.False(rig.Down(RareKey, 1000).Swallow);
        rig.Mode(InputMode.Learning, 1);

        Assert.True(rig.Down(RareKey, 1000 + InputPolicy.HookSilenceMs + 1).Swallow);
        Assert.Equal(RareKey, Answer(rig.Up(RareKey, 4100)).Code);
    }

    [Fact]
    public void A_colliding_usage_is_no_answer_and_a_system_usage_has_no_code()
    {
        var rig = Create();
        rig.Hid(0x224, 1000);
        Silent(rig.Hid(0, 1200));

        rig.Hid(0xE9, 2000);
        var volume = Answer(rig.Hid(0, 2200));

        Assert.True(volume.System);
        Assert.Null(volume.Code);
    }

    [Fact]
    public void A_learned_hid_back_held_600_ms_ends_the_step()
    {
        var rig = Create(learned: new LearnedButton(ActionKind.Back, ButtonSource.Hid, RareUsage));
        rig.Hid(RareUsage, 1000);

        var held = Answer(rig.Advance(600));
        Silent(rig.Hid(0, 1700));

        Assert.Equal((ButtonPress.Long, (ActionKind?)ActionKind.Back), (held.Press, held.KnownFunction));
    }

    [Fact]
    public void The_pad_gives_nothing_in_the_step_but_the_held_b()
    {
        var rig = Create();
        foreach (var buttons in new[] { new[] { GamepadButton.DpadUp }, [], [GamepadButton.A], [], [GamepadButton.Back, GamepadButton.Start], [], [GamepadButton.B], [] })
        {
            Silent(rig.Policy.OnGamepad(new GamepadSnapshot(1000, buttons)));
        }

        rig.Policy.OnGamepad(new GamepadSnapshot(2000, [GamepadButton.B]));
        var held = Answer(rig.Advance(600));

        Assert.Equal(((ButtonSource?)null, (ActionKind?)ActionKind.Back, ButtonPress.Long), (held.Source, held.KnownFunction, held.Press));
        Silent(rig.Policy.OnGamepad(new GamepadSnapshot(2800, [])));
    }

    [Fact]
    public void A_b_held_from_before_the_step_does_not_end_it()
    {
        var rig = Create(InputMode.Shell);
        rig.Policy.OnGamepad(new GamepadSnapshot(1000, [GamepadButton.B]));
        rig.Mode(InputMode.Learning, 1);

        rig.Policy.OnGamepad(new GamepadSnapshot(1100, [GamepadButton.B]));

        Silent(rig.Advance(1000));
    }

    [Fact]
    public void A_key_that_passed_before_the_step_is_no_answer_at_its_autorepeat_and_release()
    {
        var rig = Create(InputMode.Shell);
        Assert.False(rig.Down(RareKey, 1000).Swallow);
        rig.Mode(InputMode.Learning, 1);

        var repeat = rig.Down(RareKey, 1100);
        var up = rig.Up(RareKey, 1200);

        Assert.False(repeat.Swallow);
        Assert.False(up.Swallow);
        Silent(repeat);
        Silent(up);
    }

    [Fact]
    public void A_key_code_that_no_key_has_is_answered_as_a_key_of_the_system()
    {
        var rig = Create();

        rig.Down(0xFF, 1000);
        var button = Answer(rig.Up(0xFF, 1050));

        Assert.True(button.System);
        Assert.Null(button.Code);
    }

    [Fact]
    public void The_next_deadline_holds_the_wait_of_a_hid_answer_and_goes_with_the_step()
    {
        var held = Create(learned: new LearnedButton(ActionKind.Back, ButtonSource.Hid, RareUsage));
        held.Hid(RareUsage, 1000);
        Assert.Equal(T0.AddMilliseconds(600), held.Policy.NextDeadline);

        var fast = Create();
        fast.Hid(RareUsage, 1000);
        fast.Hid(0, 1010);
        Assert.Equal(T0.AddMilliseconds(40), fast.Policy.NextDeadline);

        fast.Mode(InputMode.Shell);
        Silent(fast.Advance(40));
        Assert.Null(fast.Policy.NextDeadline);
    }

    [Theory]
    [InlineData(ActionKind.Back)]
    [InlineData(ActionKind.Keyboard)]
    [InlineData(ActionKind.Home)]
    public void A_learned_key_gives_its_action_over_an_application_like_a_standard_one(ActionKind function)
    {
        foreach (var appType in new[] { AppType.Web, AppType.Moonlight, AppType.Native, AppType.Website })
        {
            var rig = Create(InputMode.Shell, learned: new LearnedButton(function, ButtonSource.Key, RareKey));
            rig.Mode(InputMode.App, appType: appType);

            var down = rig.Down(RareKey, 1000);
            var up = rig.Up(RareKey, 1100);

            Assert.True(down.Swallow);
            Assert.Equal(function, Assert.Single(down.Actions.Concat(up.Actions)).Kind);
        }
    }

    [Fact]
    public void A_learned_key_works_from_the_next_event_and_outside_the_step_like_a_standard_button()
    {
        var rig = Create(InputMode.Shell);
        Assert.False(rig.Down(RareKey, 1000).Swallow);
        rig.Up(RareKey, 1100);

        rig.Learned(new LearnedButton(ActionKind.Up, ButtonSource.Key, RareKey));
        var down = rig.Down(RareKey, 2000);

        Assert.True(down.Swallow);
        Assert.Equal(new Contracts.Action(ActionKind.Up, ActionPhase.Press, ActionSource.Keyboard, 2000), Assert.Single(down.Actions));
    }

    [Fact]
    public void A_key_up_follows_the_decision_of_its_key_down_when_the_map_changes_between_them()
    {
        // Added while held: the key and its release stay with the application, without a new press.
        var added = Create(InputMode.Shell);
        Assert.False(added.Down(RareKey, 1000).Swallow);
        added.Learned(new LearnedButton(ActionKind.Up, ButtonSource.Key, RareKey));
        Assert.False(added.Down(RareKey, 1400).Swallow);
        Assert.False(added.Up(RareKey, 1500).Swallow);

        // Removed while held: the release is swallowed and nothing stays held.
        var removed = Create(InputMode.Shell, learned: new LearnedButton(ActionKind.Ok, ButtonSource.Key, RareKey));
        Assert.True(removed.Down(RareKey, 1000).Swallow);
        removed.Learned();
        var up = removed.Up(RareKey, 1100);

        Assert.True(up.Swallow);
        Assert.Equal(ActionKind.Ok, Assert.Single(up.Actions).Kind);
        Assert.False(removed.Down(RareKey, 1200).Swallow);
        Assert.False(removed.Up(RareKey, 1300).Swallow);
    }

    [Theory]
    [InlineData(InputMode.Shell, null, true)]
    [InlineData(InputMode.Osk, null, true)]
    [InlineData(InputMode.App, AppType.Web, true)]
    [InlineData(InputMode.App, AppType.Moonlight, false)]
    [InlineData(InputMode.App, AppType.Native, false)]
    [InlineData(InputMode.App, AppType.Website, false)]
    public void A_learned_arrow_follows_the_row_of_the_routing_table_like_a_standard_one(InputMode mode, AppType? appType, bool acts)
    {
        var rig = Create(InputMode.Shell, learned: [new(ActionKind.Up, ButtonSource.Key, RareKey), new(ActionKind.Ok, ButtonSource.Hid, RareUsage)]);
        rig.Mode(mode, appType: appType);

        var key = rig.Down(RareKey, 1000);
        var hid = rig.Hid(RareUsage, 1100, OtherPath);

        Assert.Equal(acts, key.Swallow);
        Assert.Equal(acts ? 1 : 0, key.Actions.Count);
        Assert.Equal(acts ? 1 : 0, hid.Actions.Count);
        Assert.False(hid.Swallow);
    }

    [Fact]
    public void A_learned_hid_button_gives_one_press_per_press_with_no_repeat_and_no_long()
    {
        var rig = Create(InputMode.Shell, learned: new LearnedButton(ActionKind.Ok, ButtonSource.Hid, RareUsage));

        var first = rig.Hid(RareUsage, 1000, OtherPath);
        var again = rig.Hid(RareUsage, 1100, OtherPath);
        var timer = rig.Advance(2000);
        rig.Hid(0, 1200, OtherPath);
        var second = rig.Hid(RareUsage, 3000, OtherPath);

        Assert.Equal(new Contracts.Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 1000), Assert.Single(first.Actions));
        Assert.Empty(again.Actions);
        Assert.Empty(timer.Actions);
        Assert.Null(rig.Policy.NextDeadline);
        Assert.Single(second.Actions);
    }

    [Fact]
    public void A_learned_hid_home_works_over_a_foreign_window_and_an_arrow_does_not()
    {
        var rig = Create(InputMode.Shell, learned: [new(ActionKind.Home, ButtonSource.Hid, 0x40), new(ActionKind.Up, ButtonSource.Hid, 0x41)]);
        rig.Foreground.Managed = false;

        Assert.Equal(ActionKind.Home, Assert.Single(rig.Hid(0x40, 1000, OtherPath).Actions).Kind);
        rig.Hid(0, 1100, OtherPath);
        Assert.Empty(rig.Hid(0x41, 1200, OtherPath).Actions);
    }
}
