using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.6 (AD-8, DW-220): which hook messages get a landing point from <c>GetClipCursor</c>. The decision is the pure
/// <see cref="PointerLanding.StrokeFor"/>, so inverting it (a landing for moves, none for clicks in <c>osk</c>) fails here and not silently in Win32 code.
/// </summary>
public class PointerLandingTests
{
    private static readonly ScreenRectangle Window = new(100, 200, 500, 400);

    private static readonly ScreenRectangle Screen = new(0, 0, 3840, 2160);

    private static InputRouting Osk(long? clipHwnd = 0x1234) => new(InputMode.Osk, null, PointerPolicy.Allowed, 1, clipHwnd);

    private sealed class Reader(ScreenRectangle? clip)
    {
        public int Calls { get; private set; }

        public ScreenRectangle? Read()
        {
            Calls++;
            return clip;
        }
    }

    private static PointerStroke Of(InputRouting routing, PointerMessage message, Reader reader, int x = 5000, int y = -30) =>
        PointerLanding.StrokeFor(routing, message, PointerButton.Left, x, y, 0, injected: true, 77, 9, reader.Read);

    [Theory]
    [InlineData(PointerMessage.ButtonDown)]
    [InlineData(PointerMessage.ButtonUp)]
    public void A_click_in_osk_with_a_clip_hwnd_lands_where_the_system_clip_lets_it(PointerMessage message)
    {
        var reader = new Reader(Window);

        var stroke = Of(Osk(), message, reader);

        Assert.Equal(1, reader.Calls);
        Assert.Equal(499, stroke.LandX);
        Assert.Equal(200, stroke.LandY);
        Assert.Equal(5000, stroke.X);
        Assert.Equal(-30, stroke.Y);
    }

    [Theory]
    [InlineData(PointerMessage.Move)]
    [InlineData(PointerMessage.Wheel)]
    public void A_move_and_a_wheel_never_read_the_clip_and_have_no_landing(PointerMessage message)
    {
        var reader = new Reader(Window);

        var stroke = Of(Osk(), message, reader);

        Assert.Equal(0, reader.Calls);
        Assert.Null(stroke.LandX);
        Assert.Null(stroke.LandY);
    }

    public static TheoryData<string, InputMode, long?> RowsWithoutAClip => new()
    {
        { "shell", InputMode.Shell, null },
        { "shell with a stale handle", InputMode.Shell, 0x1234L },
        { "app with a stale handle", InputMode.App, 0x1234L },
        { "osk without a handle", InputMode.Osk, null },
        { "osk with a zero handle", InputMode.Osk, 0L },
    };

    [Theory]
    [MemberData(nameof(RowsWithoutAClip))]
    public void A_click_in_a_row_that_does_not_confine_the_cursor_never_reads_the_clip(string name, InputMode mode, long? clipHwnd)
    {
        var reader = new Reader(Window);
        var routing = new InputRouting(mode, mode == InputMode.App ? AppType.Web : null, PointerPolicy.Allowed, 1, clipHwnd);

        var down = Of(routing, PointerMessage.ButtonDown, reader);
        var up = Of(routing, PointerMessage.ButtonUp, reader);

        Assert.False(string.IsNullOrEmpty(name));
        Assert.Equal(0, reader.Calls);
        Assert.Null(down.LandX);
        Assert.Null(up.LandY);
    }

    [Fact]
    public void An_unreadable_system_clip_leaves_no_landing_so_the_gate_uses_the_raw_point()
    {
        var reader = new Reader(null);

        var stroke = Of(Osk(), PointerMessage.ButtonDown, reader);

        Assert.Equal(1, reader.Calls);
        Assert.Null(stroke.LandX);
    }

    [Fact]
    public void A_click_whose_raw_pt_is_outside_but_whose_system_clip_is_the_window_is_not_swallowed()
    {
        // DW-220 end to end: the hook, the stroke factory and the policy. The system holds the clip, so the click lands inside the window.
        var routing = new InputRoutingState();
        routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, 0x1234));
        var policy = new InputPolicy(new InputConfig([], []), new FakeTimeProvider(new DateTimeOffset(2026, 11, 14, 12, 0, 0, TimeSpan.Zero)), routing);
        var reader = new Reader(Window);

        var down = policy.OnPointer(Of(routing.Current, PointerMessage.ButtonDown, reader), Window);
        var up = policy.OnPointer(Of(routing.Current, PointerMessage.ButtonUp, reader), Window);

        Assert.False(down.Swallow);
        Assert.False(up.Swallow);
    }

    [Fact]
    public void A_click_whose_system_clip_is_the_whole_screen_is_swallowed_by_the_same_seam()
    {
        var routing = new InputRoutingState();
        routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, 0x1234));
        var policy = new InputPolicy(new InputConfig([], []), new FakeTimeProvider(new DateTimeOffset(2026, 11, 14, 12, 0, 0, TimeSpan.Zero)), routing);
        var reader = new Reader(Screen);

        var down = policy.OnPointer(Of(routing.Current, PointerMessage.ButtonDown, reader, x: 2000, y: 1000), Window);

        Assert.True(down.Swallow);
    }
}
