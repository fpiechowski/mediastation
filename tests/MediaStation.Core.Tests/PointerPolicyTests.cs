using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Polityka wskaźnika (AD-8) na lokalnej kopii routingu: wskaźnik nie jest połykany w żadnym wierszu (także przy
/// <c>pointer: blocked</c>, bo fizyczna mysz musi zawsze działać), a w <c>osk</c> z prostokątem clipu połykane jest
/// tylko kliknięcie poza nim. Własne wstrzyknięcie (<see cref="InjectionMarker"/>) i zmiana wiersza routingu
/// (zwolnienie clipu) mają osobne przypadki.
/// </summary>
public class PointerPolicyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 22, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Prostokąt klawiatury ekranowej: <c>(0,0)-(100,100)</c>, prawa i dolna krawędź wyłączna.</summary>
    private static readonly ScreenRectangle Clip = new(0, 0, 100, 100);

    private static (InputPolicy Policy, InputRoutingState Routing) Create(
        InputMode mode,
        AppType? appType,
        PointerPolicy pointer,
        long? clipHwnd = null)
    {
        var routing = new InputRoutingState();
        routing.Apply(new SetInputRouting(1, mode, appType, pointer, 1, clipHwnd));

        var policy = new InputPolicy(new InputConfig([], []), new FakeTimeProvider(T0), routing);
        return (policy, routing);
    }

    private static PointerStroke Stroke(
        PointerMessage message,
        int x = 50,
        int y = 50,
        PointerButton button = PointerButton.None,
        int wheelDelta = 0,
        bool injected = false,
        long extraInfo = 0) =>
        new(message, button, x, y, wheelDelta, injected, 1000, extraInfo);

    private static void AssertPassed(InputDecision decision)
    {
        Assert.False(decision.Swallow);
        Assert.Empty(decision.Actions);
    }

    private static void AssertSwallowed(InputDecision decision)
    {
        Assert.True(decision.Swallow);
        Assert.Empty(decision.Actions);
    }

    // ── Wiersze bez clipu ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(PointerMessage.Move, PointerButton.None)]
    [InlineData(PointerMessage.ButtonDown, PointerButton.Left)]
    [InlineData(PointerMessage.ButtonUp, PointerButton.Left)]
    [InlineData(PointerMessage.Wheel, PointerButton.None)]
    public void Blocked_row_passes_movement_clicks_and_wheel_so_a_physical_mouse_always_works(PointerMessage message, PointerButton button)
    {
        var (policy, _) = Create(InputMode.Shell, null, PointerPolicy.Blocked);

        AssertPassed(policy.OnPointer(Stroke(message, button: button), clip: null));
    }

    [Fact]
    public void Blocked_row_in_app_web_passes_the_whole_pointer_matrix()
    {
        var (policy, _) = Create(InputMode.App, AppType.Web, PointerPolicy.Blocked);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.Move), clip: null));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, button: PointerButton.Left), clip: null));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, button: PointerButton.Right), clip: null));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, button: PointerButton.Middle), clip: null));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, button: PointerButton.XButton1), clip: null));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, button: PointerButton.XButton2), clip: null));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.Wheel, wheelDelta: -120), clip: null));
    }

    [Fact]
    public void Blocked_row_in_osk_still_swallows_only_a_click_outside_the_clip()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Blocked, clipHwnd: 0x1234);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.Move, x: 5000, y: 5000), Clip));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 50, y: 50, button: PointerButton.Left), Clip));
        AssertSwallowed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 5000, y: 5000, button: PointerButton.Left), Clip));
    }

    [Theory]
    [InlineData(AppType.Moonlight)]
    [InlineData(AppType.Native)]
    public void Allowed_app_row_passes_the_whole_pointer_matrix(AppType appType)
    {
        var (policy, _) = Create(InputMode.App, appType, PointerPolicy.Allowed);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.Move), clip: null));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 5000, y: 5000, button: PointerButton.Left), clip: null));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 5000, y: 5000, button: PointerButton.Left), clip: null));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.Wheel, wheelDelta: 120), clip: null));
    }

    [Fact]
    public void Osk_without_clip_passes_clicks_because_the_cursor_is_not_confined()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 5000, y: 5000, button: PointerButton.Left), clip: null));
    }

    // ── Clip w osk ────────────────────────────────────────────────────────────

    [Fact]
    public void Click_inside_the_clip_rectangle_is_passed()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 99, y: 99, button: PointerButton.Left), Clip));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 0, y: 0, button: PointerButton.Left), Clip));
    }

    [Theory]
    [InlineData(100, 50)]
    [InlineData(50, 100)]
    [InlineData(-1, 50)]
    [InlineData(50, -1)]
    public void Click_outside_the_clip_rectangle_is_swallowed(int x, int y)
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertSwallowed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x, y, PointerButton.Left), Clip));
        AssertSwallowed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x, y, PointerButton.Left), Clip));
    }

    [Fact]
    public void A_press_inside_the_clip_rectangle_but_outside_the_window_shape_is_swallowed_with_its_release()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);
        var corner = Stroke(PointerMessage.ButtonDown, x: 99, y: 0, button: PointerButton.Left) with { LandsOnWindow = false };

        AssertSwallowed(policy.OnPointer(corner, Clip));

        // The release follows its press even though the release is not asked about the window.
        AssertSwallowed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 99, y: 0, button: PointerButton.Left), Clip));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 99, y: 0, button: PointerButton.Left), Clip));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(null)]
    public void A_press_inside_the_clip_rectangle_that_lands_on_the_window_or_has_no_answer_is_passed(bool? landsOnWindow)
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 99, y: 0, button: PointerButton.Left) with { LandsOnWindow = landsOnWindow }, Clip));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 99, y: 0, button: PointerButton.Left), Clip));
    }

    [Theory]
    [InlineData(InputMode.Shell, null)]
    [InlineData(InputMode.App, AppType.Web)]
    [InlineData(InputMode.App, AppType.Moonlight)]
    public void An_answer_that_the_point_is_outside_the_window_swallows_nothing_outside_the_osk_mode(InputMode mode, AppType? appType)
    {
        var (policy, _) = Create(mode, appType, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 99, y: 0, button: PointerButton.Left) with { LandsOnWindow = false }, Clip));
    }

    [Fact]
    public void An_answer_that_the_point_is_outside_the_window_swallows_nothing_when_the_clip_is_released()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 99, y: 0, button: PointerButton.Left) with { LandsOnWindow = false }, clip: null));
    }

    [Fact]
    public void Our_own_injected_press_passes_even_when_it_lands_outside_the_window_shape()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);
        var own = Stroke(PointerMessage.ButtonDown, x: 99, y: 0, button: PointerButton.Left, injected: true, extraInfo: InjectionMarker.MediaStation) with { LandsOnWindow = false };

        AssertPassed(policy.OnPointer(own, Clip));
    }

    [Fact]
    public void An_answer_that_the_point_is_on_the_window_does_not_rescue_a_click_outside_the_clip_rectangle()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertSwallowed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 100, y: 50, button: PointerButton.Left) with { LandsOnWindow = true }, Clip));
    }

    [Fact]
    public void Movement_and_wheel_are_passed_in_a_corner_outside_the_window_shape()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.Move, x: 99, y: 0) with { LandsOnWindow = false }, Clip));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.Wheel, x: 99, y: 0, wheelDelta: 120) with { LandsOnWindow = false }, Clip));
    }

    [Fact]
    public void Movement_and_wheel_are_passed_even_outside_the_clip_rectangle()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        // Kursor i tak jest uwięziony przez ClipCursor, więc ruch i kółko nie wymagają połknięcia.
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.Move, x: 5000, y: 5000), Clip));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.Wheel, x: 5000, y: 5000, wheelDelta: 120), Clip));
    }

    [Fact]
    public void Clip_rectangle_excludes_its_right_and_bottom_edges()
    {
        Assert.True(Clip.Contains(0, 0));
        Assert.True(Clip.Contains(99, 99));
        Assert.False(Clip.Contains(100, 50));
        Assert.False(Clip.Contains(50, 100));
    }

    // ── Where a click lands (DW-220) ──────────────────────────────────────────

    /// <summary>A 3840x2160 screen: the system clip when nobody holds a clip.</summary>
    private static readonly ScreenRectangle FullScreen = new(0, 0, 3840, 2160);

    /// <summary>The seam hook → <see cref="PointerStroke"/> → <see cref="InputPolicy.OnPointer"/>: <c>pt</c> and the system clip are the hook data and <c>GetClipCursor</c>.</summary>
    private static InputDecision Hook(
        InputPolicy policy,
        PointerMessage message,
        int x,
        int y,
        ScreenRectangle? systemClip,
        ScreenRectangle? gateClip,
        long extraInfo = 0) =>
        policy.OnPointer(
            PointerLanding.Stroke(message, PointerButton.Left, x, y, 0, injected: false, 1000, extraInfo, systemClip),
            gateClip);

    [Fact]
    public void Click_whose_pt_is_outside_the_clip_but_lands_inside_it_is_not_swallowed()
    {
        // DW-220: the system holds the clip (GetClipCursor = the window), the cursor is inside, but pt of the hook carries the target of an injected
        // move far outside the rectangle. The click lands inside, so it is not swallowed.
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertPassed(Hook(policy, PointerMessage.ButtonDown, 5000, 5000, systemClip: Clip, gateClip: Clip));
        AssertPassed(Hook(policy, PointerMessage.ButtonUp, 5000, 5000, systemClip: Clip, gateClip: Clip));
    }

    [Fact]
    public void Click_really_outside_the_window_is_swallowed_when_the_system_holds_no_clip()
    {
        // Another process lifted the clip: GetClipCursor is the whole screen, so the click lands where pt is, outside the window.
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertSwallowed(Hook(policy, PointerMessage.ButtonDown, 2000, 1000, systemClip: FullScreen, gateClip: Clip));
        AssertSwallowed(Hook(policy, PointerMessage.ButtonUp, 2000, 1000, systemClip: FullScreen, gateClip: Clip));
    }

    [Fact]
    public void Click_inside_the_window_passes_when_the_system_holds_no_clip()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertPassed(Hook(policy, PointerMessage.ButtonDown, 50, 50, systemClip: FullScreen, gateClip: Clip));
        AssertPassed(Hook(policy, PointerMessage.ButtonUp, 50, 50, systemClip: FullScreen, gateClip: Clip));
    }

    [Fact]
    public void Click_without_a_landing_falls_back_to_the_raw_point()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertSwallowed(Hook(policy, PointerMessage.ButtonDown, 5000, 5000, systemClip: null, gateClip: Clip));
    }

    [Fact]
    public void The_stroke_keeps_the_raw_point_and_carries_the_landing_next_to_it()
    {
        var stroke = PointerLanding.Stroke(PointerMessage.ButtonDown, PointerButton.Left, 5000, -30, 0, injected: true, 77, 9, Clip);

        Assert.Equal(5000, stroke.X);
        Assert.Equal(-30, stroke.Y);
        Assert.Equal(99, stroke.LandX);
        Assert.Equal(0, stroke.LandY);
        Assert.True(stroke.Injected);
        Assert.Equal(77, stroke.TimeMs);
        Assert.Equal(9, stroke.ExtraInfo);
        Assert.Null(PointerLanding.Stroke(PointerMessage.Move, PointerButton.None, 1, 2, 0, injected: false, 1, 0, null).LandX);
    }

    [Theory]
    [InlineData(50, 50, 50, 50)]
    [InlineData(-5, 50, 0, 50)]
    [InlineData(150, 50, 99, 50)]
    [InlineData(50, 100, 50, 99)]
    [InlineData(5000, 5000, 99, 99)]
    [InlineData(-5000, -5000, 0, 0)]
    public void Clamp_keeps_a_point_inside_the_rectangle_and_pulls_one_outside_to_its_edge(int x, int y, int expectedX, int expectedY)
    {
        Assert.Equal((expectedX, expectedY), PointerLanding.Clamp(x, y, Clip));
        Assert.True(Clip.Contains(PointerLanding.Clamp(x, y, Clip).X, PointerLanding.Clamp(x, y, Clip).Y));
    }

    [Fact]
    public void A_degenerate_clip_clips_nothing()
    {
        Assert.Equal((5, 6), PointerLanding.Clamp(5, 6, new ScreenRectangle(10, 10, 10, 50)));
        Assert.Equal((5, 6), PointerLanding.Clamp(5, 6, new ScreenRectangle(0, 0, 0, 0)));
    }

    // ── The release of a button follows its press ─────────────────────────────

    [Fact]
    public void The_release_of_a_swallowed_press_is_swallowed_wherever_it_lands()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertSwallowed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 5000, y: 5000, button: PointerButton.Left), Clip));

        // The clip was applied by the event of the press, so the cursor is now inside; the release still follows the press.
        AssertSwallowed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 50, y: 50, button: PointerButton.Left), Clip));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 50, y: 50, button: PointerButton.Left), Clip));
    }

    [Fact]
    public void The_reset_of_the_hook_state_forgets_a_swallowed_press_so_its_release_passes()
    {
        // The hooks were registered again (DW-6, ticket 11.15): the release that the old hook would have seen is lost, and a stale entry must not swallow a later one.
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);
        AssertSwallowed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 5000, y: 5000, button: PointerButton.Left), Clip));

        policy.ResetHookState();

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 50, y: 50, button: PointerButton.Left), Clip));
    }

    [Fact]
    public void The_release_of_a_press_that_passed_passes_even_outside_the_clip()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 50, y: 50, button: PointerButton.Left), Clip));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 5000, y: 5000, button: PointerButton.Left), Clip));
    }

    [Fact]
    public void The_release_of_a_press_from_before_the_clip_passes_because_the_application_got_the_press()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 5000, y: 5000, button: PointerButton.Left), Clip));
    }

    [Fact]
    public void Each_button_follows_its_own_press()
    {
        var (policy, _) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);

        AssertSwallowed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 5000, y: 5000, button: PointerButton.Left), Clip));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonDown, x: 50, y: 50, button: PointerButton.Right), Clip));
        AssertPassed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 5000, y: 5000, button: PointerButton.Right), Clip));
        AssertSwallowed(policy.OnPointer(Stroke(PointerMessage.ButtonUp, x: 50, y: 50, button: PointerButton.Left), Clip));
    }

    // ── Znacznik własnego wstrzyknięcia ───────────────────────────────────────

    [Fact]
    public void MediaStation_injected_pointer_event_is_passed_even_in_a_blocked_row()
    {
        var (policy, _) = Create(InputMode.Shell, null, PointerPolicy.Blocked);

        AssertPassed(policy.OnPointer(
            Stroke(PointerMessage.ButtonDown, button: PointerButton.Left, injected: true, extraInfo: InjectionMarker.MediaStation),
            clip: null));
    }

    [Fact]
    public void Foreign_injection_without_the_marker_is_passed_in_a_blocked_row()
    {
        var (policy, _) = Create(InputMode.Shell, null, PointerPolicy.Blocked);

        // Wskaźnik nie jest połykany, więc znacznik nie ma tu znaczenia; test pilnuje, że flaga `injected` nic nie zmienia.
        AssertPassed(policy.OnPointer(
            Stroke(PointerMessage.ButtonDown, button: PointerButton.Left, injected: true, extraInfo: 0),
            clip: null));
    }

    // ── Zmiana wiersza routingu ───────────────────────────────────────────────

    [Fact]
    public void Pointer_events_pass_before_and_after_a_routing_row_change()
    {
        var (policy, routing) = Create(InputMode.Shell, null, PointerPolicy.Blocked);
        var move = Stroke(PointerMessage.Move);
        var click = Stroke(PointerMessage.ButtonDown, button: PointerButton.Left);
        var wheel = Stroke(PointerMessage.Wheel, wheelDelta: 120);

        AssertPassed(policy.OnPointer(move, clip: null));
        AssertPassed(policy.OnPointer(click, clip: null));
        AssertPassed(policy.OnPointer(wheel, clip: null));

        routing.Apply(new SetInputRouting(2, InputMode.Osk, null, PointerPolicy.Allowed, 2));

        AssertPassed(policy.OnPointer(move, clip: null));
        AssertPassed(policy.OnPointer(click, clip: null));
        AssertPassed(policy.OnPointer(wheel, clip: null));
    }

    [Fact]
    public void Switching_from_osk_clip_to_shell_releases_the_clip_rule()
    {
        var (policy, routing) = Create(InputMode.Osk, null, PointerPolicy.Allowed, clipHwnd: 0x1234);
        var outside = Stroke(PointerMessage.ButtonDown, x: 5000, y: 5000, button: PointerButton.Left);

        AssertSwallowed(policy.OnPointer(outside, Clip));
        Assert.Equal(0x1234, PointerClip.WindowOf(routing.Current));

        routing.Apply(new SetInputRouting(2, InputMode.Shell, null, PointerPolicy.Allowed, 2));

        // Nowy wiersz nie ma clipu: hub woła ClipCursor(null), więc ten sam klik przechodzi.
        Assert.Null(PointerClip.WindowOf(routing.Current));
        AssertPassed(policy.OnPointer(outside, clip: null));
    }
}
