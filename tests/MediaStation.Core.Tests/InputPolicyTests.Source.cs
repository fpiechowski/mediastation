using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

public partial class InputPolicyTests
{
    // ── Korelacja source ──────────────────────────────────────────────────────

    [Theory]
    [InlineData(RemoteHomeUsage, 0xAC, ActionKind.Home)]
    [InlineData(RemoteBackUsage, 0xA6, ActionKind.Back)]
    public void Exact_remote_consumer_and_browser_vk_pair_is_remote(int usage, int vk, ActionKind kind)
    {
        var (policy, _, _) = Create();

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 950, 0x0C, usage));
        var decision = policy.OnKey(Down(vk, 1000, injected: true));

        Assert.True(decision.Swallow);
        if (kind == ActionKind.Home)
        {
            // Home gives its press on the key-up, with the source of the key-down (AD-8, "Długi Home = klawisz Windows").
            Assert.Empty(decision.Actions);
            Assert.Equal(Press(kind, ActionSource.Remote, 1100), Assert.Single(policy.OnKey(Up(vk, 1100, injected: true)).Actions));
            return;
        }

        Assert.Equal(Press(kind, ActionSource.Remote, 1000), Assert.Single(decision.Actions));
    }

    [Fact]
    public void Injected_home_without_consumer_report_or_raw_input_is_keyboard()
    {
        var (policy, _, _) = Create();

        var decision = policy.OnKey(Down(0xAC, 1000, injected: true));

        Assert.True(decision.Swallow);
        Assert.Empty(decision.Actions);
        Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1100), Assert.Single(policy.OnKey(Up(0xAC, 1100, injected: true)).Actions));
    }

    [Fact]
    public void Consumer_report_outside_the_window_is_ignored()
    {
        var (policy, _, _) = Create();

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 949, 0x0C, RemoteHomeUsage));

        Assert.Empty(policy.OnKey(Down(0xAC, 1000, injected: true)).Actions);
        Assert.Equal(
            Press(ActionKind.Home, ActionSource.Keyboard, 1005),
            Assert.Single(policy.OnKey(Up(0xAC, 1005, injected: true)).Actions));

        Assert.Empty(policy.OnKey(Down(0xAC, 1400, injected: true)).Actions);
        Assert.Equal(
            Press(ActionKind.Home, ActionSource.Keyboard, 1450),
            Assert.Single(policy.OnKey(Up(0xAC, 1450, injected: true)).Actions));
    }

    [Fact]
    public void Single_home_press_with_repeated_or_second_vk_gives_one_action()
    {
        var (policy, _, _) = Create();

        var first = policy.OnKey(Down(0xAC, 1000));
        Assert.Empty(first.Actions);

        // Autorepeat without a key-up, the key-up and a new key-down of the same VK inside the window give no second Action.
        Assert.Empty(policy.OnKey(Down(0xAC, 1030)).Actions);
        Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1050), Assert.Single(policy.OnKey(Up(0xAC, 1050)).Actions));
        var again = policy.OnKey(Down(0xAC, 1100));
        Assert.True(again.Swallow);
        Assert.Empty(again.Actions);
        Assert.Empty(policy.OnKey(Up(0xAC, 1120)).Actions);

        // The second press after the window is a new Home: its press comes on its key-up.
        Assert.Empty(policy.OnKey(Down(0xAC, 1000 + InputPolicy.HomeCoalesceMs)).Actions);
        Assert.Equal(
            Press(ActionKind.Home, ActionSource.Keyboard, 1000 + InputPolicy.HomeCoalesceMs + 50),
            Assert.Single(policy.OnKey(Up(0xAC, 1000 + InputPolicy.HomeCoalesceMs + 50)).Actions));
    }

    [Fact]
    public void Second_vk_mapped_to_home_inside_the_window_gives_no_second_action()
    {
        var (policy, _) = RoutedWildcard(InputMode.Shell, null);

        Assert.Empty(policy.OnKey(Down(0xAC, 1000)).Actions);

        var second = policy.OnKey(Down(0x24, 1010));
        Assert.True(second.Swallow);
        Assert.Empty(second.Actions);
        Assert.Empty(policy.OnKey(Up(0x24, 1020)).Actions);
        Assert.Single(policy.OnKey(Up(0xAC, 1030)).Actions);
    }

    [Fact]
    public void Remote_home_followed_by_keyboard_home_inside_the_window_gives_one_remote_action()
    {
        var (policy, _, _) = Create();

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 990, 0x0C, RemoteHomeUsage));
        var first = policy.OnKey(Down(0xAC, 1000, injected: true));
        var firstUp = policy.OnKey(Up(0xAC, 1010, injected: true));
        var echo = policy.OnKey(Down(0xAC, 1020, injected: true));

        Assert.Empty(first.Actions);
        Assert.Equal(Press(ActionKind.Home, ActionSource.Remote, 1010), Assert.Single(firstUp.Actions));
        Assert.True(echo.Swallow);
        Assert.Empty(echo.Actions);
    }

    [Fact]
    public void Home_coalescing_window_ends_exactly_at_home_coalesce_ms()
    {
        var (policy, _, _) = Create();

        Assert.Empty(policy.OnKey(Down(0xAC, 1000)).Actions);
        Assert.Single(policy.OnKey(Up(0xAC, 1010)).Actions);

        Assert.Empty(policy.OnKey(Down(0xAC, 1000 + InputPolicy.HomeCoalesceMs - 1)).Actions);
        Assert.Empty(policy.OnKey(Up(0xAC, 1000 + InputPolicy.HomeCoalesceMs)).Actions);

        // A swallowed key-down does not move the window: it counts from the key-down that began the press.
        Assert.Empty(policy.OnKey(Down(0xAC, 1000 + InputPolicy.HomeCoalesceMs)).Actions);
        Assert.Single(policy.OnKey(Up(0xAC, 1000 + InputPolicy.HomeCoalesceMs + 10)).Actions);
    }

    [Fact]
    public void Home_coalescing_does_not_swallow_other_keys()
    {
        var (policy, _, _) = Create();

        Assert.Empty(policy.OnKey(Down(0xAC, 1000)).Actions);

        var back = policy.OnKey(Down(0xA6, 1010));
        Assert.Equal(Press(ActionKind.Back, ActionSource.Keyboard, 1010), Assert.Single(back.Actions));
    }

    [Fact]
    public void Consumer_report_after_the_key_is_ignored()
    {
        var (policy, _, _) = Create();

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 1010, 0x0C, RemoteHomeUsage));

        Assert.Empty(policy.OnKey(Down(0xAC, 1000, injected: true)).Actions);
        Assert.Equal(
            Press(ActionKind.Home, ActionSource.Keyboard, 1050),
            Assert.Single(policy.OnKey(Up(0xAC, 1050, injected: true)).Actions));
    }

    [Fact]
    public void Raw_keyboard_input_from_remote_row_does_not_change_a_mapped_key_source()
    {
        var (policy, _, _) = Create();

        policy.OnRawKeyboard(new RawKeyboardInput(DonglePath.ToLowerInvariant(), 980, 0x26, 0x48, Down: true));
        var decision = policy.OnKey(Down(0x26, 1000));

        Assert.Equal(Press(ActionKind.Up, ActionSource.Keyboard, 1000), Assert.Single(decision.Actions));
    }

    [Theory]
    [InlineData(@"\\?\HID#VID_046D&PID_C52B#1", 0x0C, RemoteHomeUsage)]
    [InlineData(DonglePath, 0x01, RemoteHomeUsage)]
    [InlineData(DonglePath, 0x0C, 0x00B0)]
    public void Consumer_report_from_wrong_device_page_or_usage_is_ignored(string path, int usagePage, int usage)
    {
        var (policy, _, _) = Create();

        policy.OnHidConsumer(new HidConsumerReport(path, 990, usagePage, usage));

        Assert.Empty(policy.OnKey(Down(0xAC, 1000, injected: true)).Actions);
        Assert.Equal(
            Press(ActionKind.Home, ActionSource.Keyboard, 1050),
            Assert.Single(policy.OnKey(Up(0xAC, 1050, injected: true)).Actions));
    }

    [Theory]
    [InlineData(RemoteHomeUsage, 0xA6, ActionKind.Back)]
    [InlineData(RemoteBackUsage, 0xAC, ActionKind.Home)]
    public void A_consumer_usage_with_the_wrong_home_back_pair_falls_back_to_keyboard(int usage, int vk, ActionKind kind)
    {
        var (policy, _, _) = Create();

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 990, 0x0C, usage));
        var decision = policy.OnKey(Down(vk, 1000, injected: true));

        Assert.True(decision.Swallow);
        if (kind == ActionKind.Home)
        {
            Assert.Empty(decision.Actions);
            Assert.Equal(Press(kind, ActionSource.Keyboard, 1050), Assert.Single(policy.OnKey(Up(vk, 1050, injected: true)).Actions));
            return;
        }

        Assert.Equal(Press(kind, ActionSource.Keyboard, 1000), Assert.Single(decision.Actions));
    }

    [Fact]
    public void One_consumer_report_cannot_authorize_two_home_presses()
    {
        var (policy, _, _) = Create();

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 990, 0x0C, RemoteHomeUsage));
        Assert.Empty(policy.OnKey(Down(0xAC, 1000, injected: true)).Actions);
        var firstUp = policy.OnKey(Up(0xAC, 1010, injected: true));
        Assert.Empty(policy.OnKey(Down(0xAC, 1400, injected: true)).Actions);
        var secondUp = policy.OnKey(Up(0xAC, 1450, injected: true));

        Assert.Equal(Press(ActionKind.Home, ActionSource.Remote, 1010), Assert.Single(firstUp.Actions));
        Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1450), Assert.Single(secondUp.Actions));
    }

    [Fact]
    public void Non_injected_key_ignores_a_fresh_consumer_report()
    {
        var (policy, _, _) = Create();

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 990, 0x0C, RemoteHomeUsage));

        var decision = policy.OnKey(Down(0x26, 1000));

        Assert.Equal(Press(ActionKind.Up, ActionSource.Keyboard, 1000), Assert.Single(decision.Actions));
    }

    [Fact]
    public void Long_press_keeps_source_from_key_down()
    {
        var (policy, time, _) = Create();

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 970, 0x0C, RemoteHomeUsage));
        policy.OnKey(Down(0x0D, 1000, injected: true));
        time.Advance(TimeSpan.FromMilliseconds(600));

        var timer = policy.OnTimer(time.GetUtcNow());

        Assert.Equal(
            new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Keyboard, 1600),
            Assert.Single(timer.Actions));
    }

    [Fact]
    public void Remote_input_row_mapping_still_produces_keyboard_source_without_a_home_back_pair()
    {
        var config = new InputConfig(
            [
                new InputDevice(
                    "VID_1915&PID_1025",
                    ActionSource.Remote,
                    new Dictionary<string, ActionKind> { ["0x5D"] = ActionKind.Keyboard }),
            ],
            [GamepadButton.Back, GamepadButton.Start]);
        var policy = new InputPolicy(config, new FakeTimeProvider(T0), new InputRoutingState());

        // Sam wpis `source: remote` w input.json nie stanowi dowodu, że to naciśnięcie pochodziło z pilota.
        policy.OnRawKeyboard(new RawKeyboardInput(DonglePath, 980, 0x5D, 0x2B, Down: true));
        var down = policy.OnKey(Down(0x5D, 1000));

        Assert.True(down.Swallow);

        var log = new RecordingLog();
        new LogActionSink(log).Deliver(Assert.Single(down.Actions));
        var entry = Assert.Single(log.Entries);
        Assert.Equal("action", entry.Msg);
        Assert.Equal(ActionKind.Keyboard, entry.Data!["kind"]);
        Assert.Equal(ActionPhase.Press, entry.Data["phase"]);
        Assert.Equal(ActionSource.Keyboard, entry.Data["source"]);
    }

    [Fact]
    public void Repeat_keeps_source_from_key_down()
    {
        var (policy, time, _) = Create();

        policy.OnHidConsumer(new HidConsumerReport(DonglePath, 970, 0x0C, RemoteHomeUsage));
        policy.OnKey(Down(0x26, 1000, injected: true));
        time.Advance(TimeSpan.FromMilliseconds(400));

        var timer = policy.OnTimer(time.GetUtcNow());

        Assert.False(timer.Swallow);
        Assert.Equal(Repeat(ActionKind.Up, ActionSource.Keyboard, 1400), Assert.Single(timer.Actions));
    }

    // ── Własne wstrzyknięcia (znacznik) ───────────────────────────────────────

    /// <summary>
    /// Wiersz macierzy „zdarzenie ze znacznikiem”: własne wstrzyknięcie MediaStation nie daje Actions i nie jest
    /// połknięte, niezależnie od key-down/key-up i od wiersza AD-8. Home jest połknięty w każdym wierszu, więc bez
    /// znacznika każde z tych zdarzeń dałoby Action — dowód, że reguła stoi przed mapowaniem, a nie w `ShouldSwallow`.
    /// </summary>
    [Theory]
    [InlineData(InputMode.Shell, null)]
    [InlineData(InputMode.Osk, null)]
    [InlineData(InputMode.App, AppType.Web)]
    [InlineData(InputMode.App, AppType.Moonlight)]
    [InlineData(InputMode.App, AppType.Native)]
    public void Marked_event_gives_no_action_and_is_not_swallowed_in_every_routing_row(InputMode mode, AppType? appType)
    {
        var (policy, _, _) = Create(mode, appType);
        var marker = InjectionMarker.MediaStation;

        var down = policy.OnKey(Down(0xAC, 1000, extraInfo: marker));
        var up = policy.OnKey(Up(0xAC, 1100, extraInfo: marker));

        Assert.False(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.False(up.Swallow);
        Assert.Empty(up.Actions);
        Assert.Null(policy.NextDeadline);
    }

    /// <summary>
    /// The Back policy <c>key:Escape</c> of a moonlight/native app (AD-8, AD-11) injects Escape with the marker; when the hook sees it again, it gives no Action
    /// and does not swallow it, so the injected key reaches the app and Back does not loop. A real Escape (no marker) is Back, swallowed in the same row.
    /// </summary>
    [Theory]
    [InlineData(AppType.Moonlight)]
    [InlineData(AppType.Native)]
    public void Marked_escape_in_app_mode_passes_to_the_app_without_an_action_while_a_real_one_is_back(AppType appType)
    {
        var (policy, _) = RoutedWildcard(InputMode.App, appType);

        var marked = policy.OnKey(Down(0x1B, 1000, extraInfo: InjectionMarker.MediaStation));
        Assert.False(marked.Swallow);
        Assert.Empty(marked.Actions);
        Assert.False(policy.OnKey(Up(0x1B, 1050, extraInfo: InjectionMarker.MediaStation)).Swallow);

        var real = policy.OnKey(Down(0x1B, 2000));
        Assert.True(real.Swallow);
        Assert.Equal(Press(ActionKind.Back, ActionSource.Keyboard, 2000), Assert.Single(real.Actions));
    }

    [Fact]
    public void Marked_key_up_leaves_real_hold_untouched()
    {
        var (policy, _, _) = Create();
        var marker = InjectionMarker.MediaStation;

        // Prawdziwy key-down OK uzbraja termin `long`; oznaczony key-up tego samego VK nie może go zamknąć.
        Assert.True(policy.OnKey(Down(0x0D, 1000)).Swallow);
        Assert.Equal(T0.AddMilliseconds(600), policy.NextDeadline);

        var markedUp = policy.OnKey(Up(0x0D, 1100, extraInfo: marker));
        Assert.False(markedUp.Swallow);
        Assert.Empty(markedUp.Actions);
        Assert.Equal(T0.AddMilliseconds(600), policy.NextDeadline);

        // Dopiero prawdziwy key-up zamyka trzymanie i daje press.
        var up = policy.OnKey(Up(0x0D, 1200));
        Assert.True(up.Swallow);
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1200), Assert.Single(up.Actions));
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Marked_key_down_does_not_arm_long_press_or_repeat()
    {
        var (policy, _, _) = Create();

        var down = policy.OnKey(Down(0x0D, 1000, extraInfo: InjectionMarker.MediaStation));

        Assert.False(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Injected_without_marker_is_still_mapped_and_swallowed()
    {
        var policy = new InputPolicy(WildcardConfig(), new FakeTimeProvider(T0), new InputRoutingState());

        // Sama flaga LLKHF_INJECTED nie jest ignorowana: brak znacznika to obce wstrzyknięcie (albo pilot),
        // więc trafia do mapowania i zostaje połknięte.
        var down = policy.OnKey(Down(0xAC, 1000, injected: true));

        Assert.True(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1100), Assert.Single(policy.OnKey(Up(0xAC, 1100, injected: true)).Actions));
    }

    // ── Wildcard `*` ──────────────────────────────────────────────────────────

    [Fact]
    public void Wildcard_maps_a_keyboard_without_its_own_entry()
    {
        var policy = new InputPolicy(WildcardConfig(), new FakeTimeProvider(T0), new InputRoutingState());

        var down = policy.OnKey(Down(0x71, 1000));

        Assert.True(down.Swallow);
        Assert.Equal(Press(ActionKind.Keyboard, ActionSource.Keyboard, 1000), Assert.Single(down.Actions));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Raw_keyboard_device_cannot_make_an_arrow_remote(bool wildcardFirst)
    {
        var policy = new InputPolicy(WildcardConfig(wildcardFirst), new FakeTimeProvider(T0), new InputRoutingState());

        policy.OnRawKeyboard(new RawKeyboardInput(DonglePath, 980, 0x26, 0x48, Down: true));

        var decision = policy.OnKey(Down(0x26, 1000));

        Assert.Equal(Press(ActionKind.Up, ActionSource.Keyboard, 1000), Assert.Single(decision.Actions));
    }

    [Fact]
    public void Unrelated_consumer_device_does_not_match_remote_signature()
    {
        var policy = new InputPolicy(WildcardConfig(wildcardFirst: true), new FakeTimeProvider(T0), new InputRoutingState());

        // Inny HID z tym samym usage nie może przypisać remote do wpisu dongla.
        policy.OnHidConsumer(new HidConsumerReport(@"\\?\HID#VID_046D&PID_C52B#1", 970, 0x0C, 0x00B0));
        policy.OnRawKeyboard(new RawKeyboardInput(DonglePath, 980, 0xAC, 0x45, Down: true));

        var decision = policy.OnKey(Down(0xAC, 1000, injected: true));

        Assert.True(decision.Swallow);
        Assert.Empty(decision.Actions);
        Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1100), Assert.Single(policy.OnKey(Up(0xAC, 1100, injected: true)).Actions));
    }

    [Fact]
    public void Device_signature_wildcard_matches_any_non_empty_path()
    {
        Assert.True(DeviceSignature.Matches(DonglePath, InputDevice.WildcardSignature));
        Assert.True(DeviceSignature.Matches(@"\\?\HID#VID_046D&PID_C52B#1", InputDevice.WildcardSignature));
        Assert.False(DeviceSignature.Matches("", InputDevice.WildcardSignature));
        Assert.False(DeviceSignature.Matches(null, InputDevice.WildcardSignature));
        Assert.False(DeviceSignature.Matches(DonglePath, null));
    }
}
