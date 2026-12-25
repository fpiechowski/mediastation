using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Polityka wejścia (AD-8) na <see cref="FakeTimeProvider"/>: połknięcie i <c>kind</c> po VK, korelacja
/// <c>source</c> w oknie 50 ms, jedno naciśnięcie = jedna Action, reguła long-press OK w Shell, repeat trzymanej
/// strzałki (z liveness guardem) i fallback dopasowania urządzenia przez sygnaturę <c>*</c>.
/// </summary>
public partial class InputPolicyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 22, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Ścieżka Raw Input dongla G20S Pro; config trzyma w niej sygnaturę <c>VID_1915&amp;PID_1025</c>.</summary>
    private const string DonglePath =
        @"\\?\HID#VID_1915&PID_1025&MI_01#7&2a3b4c5d&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";

    private const int RemoteHomeUsage = 0x0223;

    private const int RemoteBackUsage = 0x0224;

    private static InputDevice RemoteDevice() => new(
        "VID_1915&PID_1025",
        ActionSource.Remote,
        new Dictionary<string, ActionKind>
        {
            ["0x25"] = ActionKind.Left,
            ["0x26"] = ActionKind.Up,
            ["0x27"] = ActionKind.Right,
            ["0x28"] = ActionKind.Down,
            ["0x0D"] = ActionKind.Ok,
            ["0xA6"] = ActionKind.Back,
            ["0xAC"] = ActionKind.Home,
        });

    /// <summary>Urządzenie zastępcze <c>*</c>: każda klawiatura bez własnego wpisu (source: keyboard).</summary>
    private static InputDevice WildcardDevice() => new(
        InputDevice.WildcardSignature,
        ActionSource.Keyboard,
        new Dictionary<string, ActionKind>
        {
            ["0x0D"] = ActionKind.Ok,
            ["0x1B"] = ActionKind.Back,
            ["0x24"] = ActionKind.Home,
            ["0x25"] = ActionKind.Left,
            ["0x26"] = ActionKind.Up,
            ["0x27"] = ActionKind.Right,
            ["0x28"] = ActionKind.Down,
            ["0x71"] = ActionKind.Keyboard,
        });

    private static InputConfig Config(
        int longPressMs = 600,
        int repeatDelayMs = 400,
        int repeatIntervalMs = 120) => new(
        [RemoteDevice()],
        [GamepadButton.Back, GamepadButton.Start])
    {
        Timing = new InputTiming
        {
            LongPressMs = longPressMs,
            RepeatDelayMs = repeatDelayMs,
            RepeatIntervalMs = repeatIntervalMs,
        },
    };

    private static InputConfig WildcardConfig(bool wildcardFirst = true) => new(
        wildcardFirst ? [WildcardDevice(), RemoteDevice()] : [RemoteDevice(), WildcardDevice()],
        [GamepadButton.Back, GamepadButton.Start]);

    /// <summary>Polityka z mapowaniem <c>*</c>, żeby wiersze routingu mogły użyć także klawisza Keyboard.</summary>
    private static (InputPolicy Policy, InputRoutingState Routing) RoutedWildcard(
        InputMode mode,
        AppType? appType)
    {
        var routing = new InputRoutingState();
        routing.Apply(Route(1, mode, appType));
        return (new InputPolicy(WildcardConfig(), new FakeTimeProvider(T0), routing), routing);
    }

    private static SetInputRouting Route(long epoch, InputMode mode, AppType? appType = null) =>
        new(epoch, mode, appType, PointerPolicy.Blocked, epoch);

    /// <summary>
    /// Polityka z lokalną kopią routingu: <paramref name="mode"/> i <paramref name="appType"/> to wiersz tabeli
    /// AD-8 zapisany jako <c>epoch</c> 1. Kolejne wiersze testy zapisują przez <see cref="InputRoutingState.Apply"/>.
    /// </summary>
    private static (InputPolicy Policy, FakeTimeProvider Time, InputRoutingState Routing) Create(
        InputMode mode = InputMode.Shell,
        AppType? appType = null,
        int longPressMs = 600,
        int repeatDelayMs = 400,
        int repeatIntervalMs = 120)
    {
        var time = new FakeTimeProvider(T0);
        var routing = new InputRoutingState();
        routing.Apply(Route(1, mode, appType));
        return (new InputPolicy(Config(longPressMs, repeatDelayMs, repeatIntervalMs), time, routing), time, routing);
    }

    private static KeyStroke Down(int virtualKey, long timeMs, bool injected = false, long extraInfo = 0) =>
        new(virtualKey, KeyTransition.Down, injected, timeMs, ExtraInfo: extraInfo);

    private static KeyStroke Up(int virtualKey, long timeMs, bool injected = false, long extraInfo = 0) =>
        new(virtualKey, KeyTransition.Up, injected, timeMs, ExtraInfo: extraInfo);

    private static Action Press(ActionKind kind, ActionSource source, long tsMono) =>
        new(kind, ActionPhase.Press, source, tsMono);

    private static Action Repeat(ActionKind kind, ActionSource source, long tsMono) =>
        new(kind, ActionPhase.Repeat, source, tsMono);

    // ── Mapowanie i połknięcie ────────────────────────────────────────────────

    [Fact]
    public void Mapped_arrow_gives_one_press_on_key_down_and_is_swallowed()
    {
        var (policy, _, _) = Create();

        var down = policy.OnKey(Down(0x26, 1000));

        Assert.True(down.Swallow);
        Assert.Equal(Press(ActionKind.Up, ActionSource.Keyboard, 1000), Assert.Single(down.Actions));
        Assert.Equal(T0.AddMilliseconds(400), policy.NextDeadline);

        var up = policy.OnKey(Up(0x26, 1080));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Mapped_ok_in_shell_is_swallowed_and_gives_press_on_key_up()
    {
        var (policy, _, _) = Create();

        var down = policy.OnKey(Down(0x0D, 1000));
        Assert.True(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.Equal(T0.AddMilliseconds(600), policy.NextDeadline);

        var up = policy.OnKey(Up(0x0D, 1200));
        Assert.True(up.Swallow);
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1200), Assert.Single(up.Actions));
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Autorepeat_is_swallowed_and_gives_no_action()
    {
        var (policy, _, _) = Create();

        var first = policy.OnKey(Down(0x25, 1000));
        var second = policy.OnKey(Down(0x25, 1030));

        Assert.Equal(Press(ActionKind.Left, ActionSource.Keyboard, 1000), Assert.Single(first.Actions));
        Assert.True(second.Swallow);
        Assert.Empty(second.Actions);
    }

    [Fact]
    public void Unknown_vk_is_not_swallowed_and_gives_no_action()
    {
        var (policy, _, _) = Create();

        // F1: no device of the config and no key of the base map.
        var down = policy.OnKey(Down(0x70, 1000));
        var up = policy.OnKey(Up(0x70, 1050));

        Assert.False(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.False(up.Swallow);
        Assert.Empty(up.Actions);
    }

    // ── Routing z lokalnej kopii (AD-8) ───────────────────────────────────────

    [Fact]
    public void Osk_ok_past_the_threshold_gives_only_long_and_no_press()
    {
        var (policy, time, _) = Create(InputMode.Osk);

        var down = policy.OnKey(Down(0x0D, 1000));
        Assert.True(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.Equal(T0.AddMilliseconds(600), policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(600));
        var timer = policy.OnTimer(time.GetUtcNow());
        Assert.False(timer.Swallow);
        Assert.Equal(
            new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Keyboard, 1600),
            Assert.Single(timer.Actions));

        // The long of OK in osk starts the repeat grid of the held key (AD-8, ticket 8.16): the first repeat is one interval later.
        Assert.Equal(T0.AddMilliseconds(720), policy.NextDeadline);

        var up = policy.OnKey(Up(0x0D, 1850));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Osk_ok_before_the_threshold_gives_press_on_key_up()
    {
        var (policy, _, _) = Create(InputMode.Osk);

        Assert.True(policy.OnKey(Down(0x0D, 1000)).Swallow);
        var up = policy.OnKey(Up(0x0D, 1200));

        Assert.True(up.Swallow);
        Assert.Equal(Press(ActionKind.Ok, ActionSource.Keyboard, 1200), Assert.Single(up.Actions));
    }

    [Theory]
    [InlineData(AppType.Moonlight, 0x25)]
    [InlineData(AppType.Moonlight, 0x0D)]
    [InlineData(AppType.Native, 0x28)]
    [InlineData(AppType.Native, 0x0D)]
    [InlineData(AppType.Website, 0x26)]
    [InlineData(AppType.Website, 0x0D)]
    public void App_with_moonlight_or_native_passes_dpad_and_ok_without_actions_or_grid(
        AppType appType,
        int virtualKey)
    {
        var (policy, time, _) = Create(InputMode.App, appType);

        var down = policy.OnKey(Down(virtualKey, 1000));

        Assert.False(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.Null(policy.NextDeadline);

        // Minięte okno repeat nie produkuje nic: siatka nie jest uzbrojona dla przepuszczonego klawisza.
        time.Advance(TimeSpan.FromMilliseconds(640));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);
        Assert.Null(policy.NextDeadline);

        var up = policy.OnKey(Up(virtualKey, 1700));
        Assert.False(up.Swallow);
        Assert.Empty(up.Actions);
    }

    [Theory]
    [InlineData(AppType.Moonlight, 0xA6, ActionKind.Back)]
    [InlineData(AppType.Moonlight, 0xAC, ActionKind.Home)]
    [InlineData(AppType.Moonlight, 0x71, ActionKind.Keyboard)]
    [InlineData(AppType.Native, 0xA6, ActionKind.Back)]
    [InlineData(AppType.Native, 0xAC, ActionKind.Home)]
    [InlineData(AppType.Native, 0x71, ActionKind.Keyboard)]
    [InlineData(AppType.Website, 0xA6, ActionKind.Back)]
    [InlineData(AppType.Website, 0xAC, ActionKind.Home)]
    [InlineData(AppType.Website, 0x71, ActionKind.Keyboard)]
    public void App_with_moonlight_or_native_swallows_back_home_and_keyboard(
        AppType appType,
        int virtualKey,
        ActionKind kind)
    {
        var (policy, _) = RoutedWildcard(InputMode.App, appType);

        var down = policy.OnKey(Down(virtualKey, 1000));

        Assert.True(down.Swallow);
        if (kind == ActionKind.Home)
        {
            // Home from the hook gives its press on the key-up (AD-8, "Długi Home = klawisz Windows").
            Assert.Empty(down.Actions);
            Assert.Equal(Press(kind, ActionSource.Keyboard, 1100), Assert.Single(policy.OnKey(Up(virtualKey, 1100)).Actions));
            return;
        }

        Assert.Equal(Press(kind, ActionSource.Keyboard, 1000), Assert.Single(down.Actions));
    }

    [Theory]
    [InlineData(InputMode.Shell, null)]
    [InlineData(InputMode.Osk, null)]
    [InlineData(InputMode.App, AppType.Web)]
    [InlineData(InputMode.App, AppType.Moonlight)]
    [InlineData(InputMode.App, AppType.Native)]
    [InlineData(InputMode.App, null)]
    public void Home_is_swallowed_with_action_in_every_row(InputMode mode, AppType? appType)
    {
        var (policy, _, _) = Create(mode, appType);

        var down = policy.OnKey(Down(0xAC, 1000));

        Assert.True(down.Swallow);
        Assert.Empty(down.Actions);

        var up = policy.OnKey(Up(0xAC, 1100));
        Assert.True(up.Swallow);
        Assert.Equal(Press(ActionKind.Home, ActionSource.Keyboard, 1100), Assert.Single(up.Actions));
    }

    [Theory]
    [InlineData(0x25)]
    [InlineData(0x0D)]
    public void App_without_app_type_swallows_dpad_and_ok(int virtualKey)
    {
        var (policy, _, _) = Create(InputMode.App);

        var down = policy.OnKey(Down(virtualKey, 1000));

        Assert.True(down.Swallow);
        Assert.Single(down.Actions);
    }

    /// <summary>
    /// Wiersze połykające (<c>shell</c>, <c>osk</c> i <c>app</c> + <c>web</c>): D-pad, OK, Back, Home i Keyboard
    /// dają dokładnie jedną Action <c>press</c> (OK w <c>shell</c> i <c>osk</c> oraz Home na key-up, reszta na key-down),
    /// a klawisz jest połknięty na key-down i na key-up.
    /// </summary>
    [Theory]
    [InlineData(InputMode.Shell, null, 0x26, ActionKind.Up)]
    [InlineData(InputMode.Shell, null, 0x0D, ActionKind.Ok)]
    [InlineData(InputMode.Shell, null, 0x1B, ActionKind.Back)]
    [InlineData(InputMode.Shell, null, 0x24, ActionKind.Home)]
    [InlineData(InputMode.Shell, null, 0x71, ActionKind.Keyboard)]
    [InlineData(InputMode.Osk, null, 0x26, ActionKind.Up)]
    [InlineData(InputMode.Osk, null, 0x0D, ActionKind.Ok)]
    [InlineData(InputMode.Osk, null, 0x1B, ActionKind.Back)]
    [InlineData(InputMode.Osk, null, 0x24, ActionKind.Home)]
    [InlineData(InputMode.Osk, null, 0x71, ActionKind.Keyboard)]
    [InlineData(InputMode.App, AppType.Web, 0x26, ActionKind.Up)]
    [InlineData(InputMode.App, AppType.Web, 0x0D, ActionKind.Ok)]
    [InlineData(InputMode.App, AppType.Web, 0x1B, ActionKind.Back)]
    [InlineData(InputMode.App, AppType.Web, 0x24, ActionKind.Home)]
    [InlineData(InputMode.App, AppType.Web, 0x71, ActionKind.Keyboard)]
    public void Swallowing_row_gives_exactly_one_press_action_per_key_press(
        InputMode mode,
        AppType? appType,
        int virtualKey,
        ActionKind kind)
    {
        var (policy, _) = RoutedWildcard(mode, appType);

        var down = policy.OnKey(Down(virtualKey, 1000));
        var up = policy.OnKey(Up(virtualKey, 1100));

        Assert.True(down.Swallow);
        Assert.True(up.Swallow);
        var action = Assert.Single(down.Actions.Concat(up.Actions).ToArray());
        Assert.Equal(kind, action.Kind);
        Assert.Equal(ActionPhase.Press, action.Phase);
    }

    [Fact]
    public void Rejected_stale_epoch_keeps_the_old_routing_row_for_the_policy()
    {
        var (policy, _, routing) = Create(InputMode.App, AppType.Moonlight);

        // Port odrzuca `epoch` równy i starszy, więc kopia zostaje przy wierszu `app` + `moonlight`.
        Assert.False(routing.Apply(Route(1, InputMode.Shell)));
        Assert.False(routing.Apply(Route(0, InputMode.Shell)));
        Assert.Equal(new InputRouting(InputMode.App, AppType.Moonlight, PointerPolicy.Blocked, 1), routing.Current);

        Assert.False(policy.OnKey(Down(0x26, 1000)).Swallow);
    }

    [Fact]
    public void Mode_change_during_hold_keeps_key_up_and_autorepeat_swallowed_and_ends_the_repeat_grid()
    {
        var (policy, time, routing) = Create();

        Assert.Equal(Press(ActionKind.Up, ActionSource.Keyboard, 1000), Assert.Single(policy.OnKey(Down(0x26, 1000)).Actions));
        Assert.True(routing.Apply(Route(2, InputMode.App, AppType.Moonlight)));

        // A `mode` change ends the grid without emission, and autorepeat still follows the decision of its key-down (AD-8, DW-6).
        var autorepeat = policy.OnKey(Down(0x26, 1100));
        Assert.True(autorepeat.Swallow);
        Assert.Empty(autorepeat.Actions);
        Assert.Null(policy.NextDeadline);

        time.Advance(TimeSpan.FromMilliseconds(400));
        Assert.Empty(policy.OnTimer(time.GetUtcNow()).Actions);

        var up = policy.OnKey(Up(0x26, 1600));
        Assert.True(up.Swallow);
        Assert.Empty(up.Actions);
        Assert.Null(policy.NextDeadline);
    }

    [Fact]
    public void Passed_key_stays_passed_after_the_row_changes_to_shell()
    {
        var (policy, _, routing) = Create(InputMode.App, AppType.Moonlight);

        var down = policy.OnKey(Down(0x26, 1000));
        Assert.False(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.Null(policy.NextDeadline);

        Assert.True(routing.Apply(Route(2, InputMode.Shell)));

        var autorepeat = policy.OnKey(Down(0x26, 1100));
        Assert.False(autorepeat.Swallow);
        Assert.Empty(autorepeat.Actions);

        var up = policy.OnKey(Up(0x26, 1200));
        Assert.False(up.Swallow);
        Assert.Empty(up.Actions);
    }

    [Fact]
    public void Passed_key_with_missing_key_up_is_stale_after_max_hold_and_swallows_again()
    {
        var (policy, _, routing) = Create(InputMode.App, AppType.Moonlight);

        // Key-up przepuszczonego klawisza ginie (secure desktop, UAC, odpięta klawiatura, usunięty hook).
        var down = policy.OnKey(Down(0x26, 1000));
        Assert.False(down.Swallow);
        Assert.Empty(down.Actions);

        // Do granicy MaxRepeatHoldMs wpis jest jeszcze świeży: ten sam VK dalej przechodzi bez Actions.
        var beforeBound = policy.OnKey(Down(0x26, 1000 + InputPolicy.MaxRepeatHoldMs));
        Assert.False(beforeBound.Swallow);
        Assert.Empty(beforeBound.Actions);

        // Po granicy wpis jest nieświeży: key-down zaczyna nowe trzymanie według bieżącego wiersza (tutaj `shell`).
        Assert.True(routing.Apply(Route(2, InputMode.Shell)));
        var afterBound = policy.OnKey(Down(0x26, 1000 + InputPolicy.MaxRepeatHoldMs + 1));

        Assert.True(afterBound.Swallow);
        Assert.Equal(
            Press(ActionKind.Up, ActionSource.Keyboard, 1000 + InputPolicy.MaxRepeatHoldMs + 1),
            Assert.Single(afterBound.Actions));
        Assert.Equal(T0.AddMilliseconds(400), policy.NextDeadline);
    }

    [Fact]
    public void Swallowed_home_with_missing_key_up_is_stale_after_max_hold_and_acts_again()
    {
        var (policy, _, _) = Create(InputMode.Shell);

        // Key-up połkniętego Home ginie (secure desktop, zablokowana stacja): bez wygaszania Home byłby martwy.
        var first = policy.OnKey(Down(0xAC, 1000));
        Assert.True(first.Swallow);
        Assert.Empty(first.Actions);

        // Do granicy MaxRepeatHoldMs wpis jest świeży: to autorepeat, połykany bez Actions.
        var beforeBound = policy.OnKey(Down(0xAC, 1000 + InputPolicy.MaxRepeatHoldMs));
        Assert.True(beforeBound.Swallow);
        Assert.Empty(beforeBound.Actions);

        // Po granicy key-down zaczyna nowe naciśnięcie: bez Action na key-down (press przychodzi na key-up, AD-8), ale z nowym terminem.
        var afterBound = policy.OnKey(Down(0xAC, 1000 + InputPolicy.MaxRepeatHoldMs + 1));
        Assert.True(afterBound.Swallow);
        Assert.Empty(afterBound.Actions);
        Assert.Equal(
            Press(ActionKind.Home, ActionSource.Keyboard, 1000 + InputPolicy.MaxRepeatHoldMs + 100),
            Assert.Single(policy.OnKey(Up(0xAC, 1000 + InputPolicy.MaxRepeatHoldMs + 100)).Actions));
    }

    [Fact]
    public void Key_up_without_key_down_follows_the_current_row()
    {
        var (policy, _, routing) = Create(InputMode.App, AppType.Moonlight);

        Assert.False(policy.OnKey(Up(0x26, 1000)).Swallow);

        Assert.True(routing.Apply(Route(2, InputMode.Shell)));
        Assert.True(policy.OnKey(Up(0x27, 1100)).Swallow);
    }

    [Theory]
    [InlineData(InputMode.Shell, null)]
    [InlineData(InputMode.Osk, null)]
    [InlineData(InputMode.App, AppType.Web)]
    [InlineData(InputMode.App, AppType.Moonlight)]
    public void Unmapped_key_passes_through_without_actions_in_every_row(InputMode mode, AppType? appType)
    {
        var (policy, _, _) = Create(mode, appType);

        var down = policy.OnKey(Down(0x70, 1000));
        var up = policy.OnKey(Up(0x70, 1050));

        Assert.False(down.Swallow);
        Assert.Empty(down.Actions);
        Assert.False(up.Swallow);
        Assert.Empty(up.Actions);
    }
}
