using MediaStation.App.Platform.Input;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;

namespace MediaStation.Core.Tests;

/// <summary>
/// State of the cursor clip (AD-8, ticket 8.6) without Win32: a valid window rectangle (visible, not minimized, non-zero, on a monitor), recomputing
/// on a move, a resize and a change of the system clip, release on a mode change and on a foreign foreground, and a <c>GetWindowRect</c>/<c>ClipCursor</c>
/// failure reported once per transition into failure (seams <c>measure</c>, <c>readSystemClip</c>, <c>apply</c>, <c>isManaged</c>).
/// </summary>
public class ClipCursorGateTests
{
    /// <summary>Rectangle of the on-screen keyboard window: <c>(10,20)-(110,220)</c>.</summary>
    private static readonly ScreenRectangle Rect = new(10, 20, 110, 220);

    /// <summary>Window rectangle after the variants row opens: the same bottom edge, a taller window (DW-240).</summary>
    private static readonly ScreenRectangle TallRect = new(10, -66, 110, 220);

    private static readonly ScreenRectangle Screen = new(0, 0, 3840, 2160);

    private static ClipWindowState Valid(ScreenRectangle rectangle) => new(rectangle, Visible: true, Minimized: false, OnMonitor: true);

    private sealed class Rig
    {
        public Rig()
        {
            Gate = new ClipCursorGate(
                handle =>
                {
                    Measured.Add(handle);
                    return State;
                },
                () => SystemClip,
                rectangle =>
                {
                    Applied.Add(rectangle);
                    if (rectangle is null)
                    {
                        // Releasing the clip: the system holds the whole screen again, unless the release failed.
                        if (ReleaseSucceeds)
                        {
                            SystemClip = Screen;
                        }

                        return ReleaseSucceeds;
                    }

                    if (!ApplySucceeds)
                    {
                        return false;
                    }

                    SystemClip = Trim ?? rectangle;
                    return true;
                },
                () => Managed);
        }

        public ClipCursorGate Gate { get; }

        public ClipWindowState? State { get; set; } = Valid(Rect);

        public ScreenRectangle? SystemClip { get; set; } = Screen;

        /// <summary>What the system keeps of a clip it was given (a window partly outside the screen); <c>null</c> means all of it.</summary>
        public ScreenRectangle? Trim { get; set; }

        public bool Managed { get; set; } = true;

        public bool ApplySucceeds { get; set; } = true;

        public bool ReleaseSucceeds { get; set; } = true;

        public List<long> Measured { get; } = [];

        public List<ScreenRectangle?> Applied { get; } = [];
    }

    private static InputRouting Osk(long? clipHwnd = 0x1234, long epoch = 1) =>
        new(InputMode.Osk, null, PointerPolicy.Allowed, epoch, clipHwnd);

    private static InputRouting Shell(long epoch = 2) =>
        new(InputMode.Shell, null, PointerPolicy.Blocked, epoch);

    // ── Applying the clip ─────────────────────────────────────────────────────

    [Fact]
    public void Osk_row_measures_the_window_and_applies_the_clip()
    {
        var rig = new Rig();

        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([0x1234L], rig.Measured);
        Assert.Equal([Rect], rig.Applied);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void An_unchanged_window_and_system_clip_do_not_apply_the_clip_again()
    {
        var rig = new Rig();

        rig.Gate.Apply(Osk());
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Unchanged, outcome);
        Assert.Equal([Rect], rig.Applied);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void The_window_is_measured_again_on_every_call_even_with_the_same_epoch()
    {
        var rig = new Rig();

        rig.Gate.Apply(Osk());
        rig.Gate.Apply(Osk());
        rig.Gate.Apply(Osk());

        // DW-22: the clip follows the window, not the epoch of the routing row.
        Assert.Equal([0x1234L, 0x1234L, 0x1234L], rig.Measured);
    }

    [Fact]
    public void A_clip_that_the_system_trims_is_not_applied_again_on_every_event()
    {
        // Window partly outside the screen: the system keeps the part on the screen, which is not the rectangle of the window.
        var rig = new Rig { Trim = new ScreenRectangle(10, 20, 110, 200) };

        var first = rig.Gate.Apply(Osk());
        var second = rig.Gate.Apply(Osk());
        var third = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, first);
        Assert.Equal(ClipOutcome.Unchanged, second);
        Assert.Equal(ClipOutcome.Unchanged, third);
        Assert.Equal([Rect], rig.Applied);
    }

    // ── Degenerate rectangle (DW-22) ──────────────────────────────────────────

    /// <summary>Left, top, right, bottom, visible, minimized, on a monitor: a window that is not a clip (the rows are named by their first column).</summary>
    public static TheoryData<string, int, int, int, int, bool, bool, bool> Degenerate => new()
    {
        { "zero rectangle", 0, 0, 0, 0, true, false, true },
        { "zero width", 50, 20, 50, 220, true, false, true },
        { "zero height", 10, 20, 110, 20, true, false, true },
        { "hidden", 10, 20, 110, 220, false, false, true },
        { "minimized", -32000, -32000, -31840, -31960, true, true, false },
        { "minimized with a rectangle", 10, 20, 110, 220, true, true, true },
        { "off every monitor", -5000, 20, -4900, 220, true, false, false },
    };

    [Theory]
    [MemberData(nameof(Degenerate))]
    public void A_degenerate_window_is_not_a_clip_and_is_not_a_failure(
        string name, int left, int top, int right, int bottom, bool visible, bool minimized, bool onMonitor)
    {
        var rig = new Rig { State = new ClipWindowState(new ScreenRectangle(left, top, right, bottom), visible, minimized, onMonitor) };

        var outcome = rig.Gate.Apply(Osk());

        Assert.False(string.IsNullOrEmpty(name));
        Assert.Equal(ClipOutcome.Unchanged, outcome);
        Assert.Empty(rig.Applied);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void A_window_that_becomes_valid_gets_the_clip_on_the_next_call()
    {
        var rig = new Rig { State = new ClipWindowState(Rect, Visible: false, Minimized: false, OnMonitor: true) };

        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk()));
        rig.State = Valid(Rect);
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void A_window_that_becomes_degenerate_releases_the_clip_without_a_failure()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.State = new ClipWindowState(Rect, Visible: true, Minimized: true, OnMonitor: false);
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([Rect, null], rig.Applied);
        Assert.Null(rig.Gate.Current);
    }

    // ── Recomputing on a window or system clip change ─────────────────────────

    [Fact]
    public void A_moved_window_gets_a_new_clip()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        var moved = new ScreenRectangle(210, 20, 310, 220);
        rig.State = Valid(moved);
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([Rect, moved], rig.Applied);
        Assert.Equal(moved, rig.Gate.Current);
    }

    [Fact]
    public void A_resized_window_gets_a_new_clip_for_the_variants_row()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.State = Valid(TallRect);
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([Rect, TallRect], rig.Applied);
        Assert.Equal(TallRect, rig.Gate.Current);
    }

    [Fact]
    public void A_clip_that_another_process_lifted_is_applied_again()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.SystemClip = Screen;
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([Rect, Rect], rig.Applied);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void A_clip_that_another_process_changed_is_applied_again()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.SystemClip = new ScreenRectangle(500, 500, 600, 600);
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([Rect, Rect], rig.Applied);
    }

    [Fact]
    public void A_system_clip_that_cannot_be_read_is_not_a_reason_to_apply_again()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.SystemClip = null;
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Unchanged, outcome);
        Assert.Equal([Rect], rig.Applied);
    }

    // ── Release: a mode change and a foreign window ───────────────────────────

    [Fact]
    public void Shell_row_releases_the_previous_clip_once()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        var outcome = rig.Gate.Apply(Shell());
        var again = rig.Gate.Apply(Shell(epoch: 3));

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal(ClipOutcome.Unchanged, again);
        Assert.Equal([Rect, null], rig.Applied);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void Row_without_a_clip_and_without_a_previous_clip_does_not_call_ClipCursor()
    {
        var rig = new Rig();

        var outcome = rig.Gate.Apply(Shell());

        Assert.Equal(ClipOutcome.Unchanged, outcome);
        Assert.Empty(rig.Applied);
        Assert.Null(rig.Gate.Current);
    }

    [Theory]
    [InlineData(InputMode.Osk, null)]
    [InlineData(InputMode.Osk, 0L)]
    [InlineData(InputMode.App, 0x1234L)]
    [InlineData(InputMode.Shell, 0x1234L)]
    public void Row_without_a_window_never_measures(InputMode mode, long? clipHwnd)
    {
        var rig = new Rig();

        var outcome = rig.Gate.Apply(new InputRouting(mode, AppType.Web, PointerPolicy.Allowed, 1, clipHwnd));

        Assert.Equal(ClipOutcome.Unchanged, outcome);
        Assert.Empty(rig.Measured);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void A_foreign_foreground_releases_the_clip_without_changing_the_mode_and_the_return_applies_it_again()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.Managed = false;
        var foreign = rig.Gate.Apply(Osk());
        var stillForeign = rig.Gate.Apply(Osk());
        rig.Managed = true;
        var back = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, foreign);
        Assert.Equal(ClipOutcome.Unchanged, stillForeign);
        Assert.Equal(ClipOutcome.Changed, back);
        Assert.Equal([Rect, null, Rect], rig.Applied);
        Assert.Equal(Rect, rig.Gate.Current);

        // A foreign window is not measured: the clip is not ours to compute there.
        Assert.Equal(2, rig.Measured.Count);
    }

    [Fact]
    public void A_gate_without_a_foreground_probe_treats_the_window_as_ours()
    {
        var applied = new List<ScreenRectangle?>();
        var gate = new ClipCursorGate(_ => Valid(Rect), () => Screen, rectangle =>
        {
            applied.Add(rectangle);
            return true;
        });

        Assert.Equal(ClipOutcome.Changed, gate.Apply(Osk()));
        Assert.Equal([Rect], applied);
    }

    // ── Failures ──────────────────────────────────────────────────────────────

    [Fact]
    public void Measure_failure_releases_the_clip_and_reports_it_once_per_transition()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.State = null;
        var first = rig.Gate.Apply(Osk());
        var second = rig.Gate.Apply(Osk());
        var third = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Failed, first);
        Assert.Equal(ClipOutcome.Unchanged, second);
        Assert.Equal(ClipOutcome.Unchanged, third);
        Assert.Equal([Rect, null], rig.Applied);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void A_failure_after_a_recovery_is_reported_again()
    {
        var rig = new Rig { State = null };

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
        rig.State = Valid(Rect);
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk()));
        rig.State = null;

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
    }

    [Fact]
    public void ClipCursor_failure_leaves_no_rectangle_and_reports_failure_once()
    {
        var rig = new Rig { ApplySucceeds = false };

        var first = rig.Gate.Apply(Osk());
        var second = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Failed, first);
        Assert.Equal(ClipOutcome.Unchanged, second);
        Assert.Equal([Rect, null, Rect, null], rig.Applied);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void A_failed_release_after_a_mode_change_is_a_failure()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.ReleaseSucceeds = false;
        var outcome = rig.Gate.Apply(Shell());

        Assert.Equal(ClipOutcome.Failed, outcome);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void A_failed_release_is_tried_again_on_the_next_release_and_reported_once()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.ReleaseSucceeds = false;
        var first = rig.Gate.Apply(Shell());
        var second = rig.Gate.Apply(Shell(epoch: 3));
        rig.ReleaseSucceeds = true;
        var third = rig.Gate.Apply(Shell(epoch: 4));
        var fourth = rig.Gate.Apply(Shell(epoch: 5));

        Assert.Equal(ClipOutcome.Failed, first);
        Assert.Equal(ClipOutcome.Unchanged, second);
        Assert.Equal(ClipOutcome.Changed, third);
        Assert.Equal(ClipOutcome.Unchanged, fourth);
        Assert.Equal([Rect, null, null, null], rig.Applied);
        Assert.Equal(Screen, rig.SystemClip);
    }

    [Fact]
    public void A_clip_that_another_application_put_in_place_of_ours_is_not_lifted_by_the_release()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        // A foreign window took the foreground and confined the cursor to its own rectangle before our next event.
        var theirs = new ScreenRectangle(500, 500, 900, 900);
        rig.SystemClip = theirs;
        rig.Managed = false;
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([Rect], rig.Applied);
        Assert.Equal(theirs, rig.SystemClip);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void A_clip_the_system_already_lifted_is_forgotten_without_ClipCursor()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.SystemClip = Screen;
        var outcome = rig.Gate.Apply(Shell());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([Rect], rig.Applied);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void A_measure_failure_is_reported_again_after_a_mode_change()
    {
        var rig = new Rig { State = null };

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
        rig.Gate.Apply(Shell());

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk(epoch: 3)));
    }

    [Fact]
    public void A_measure_failure_is_reported_again_after_a_foreign_foreground()
    {
        var rig = new Rig { State = null };

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
        rig.Managed = false;
        rig.Gate.Apply(Osk());
        rig.Managed = true;

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
    }

    [Fact]
    public void A_measure_failure_is_reported_again_after_an_invalid_window()
    {
        var rig = new Rig { State = null };

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
        rig.State = new ClipWindowState(Rect, Visible: false, Minimized: false, OnMonitor: true);
        rig.Gate.Apply(Osk());
        rig.State = null;

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
    }

    [Fact]
    public void Force_release_always_calls_ClipCursor()
    {
        var rig = new Rig();

        Assert.True(rig.Gate.ForceRelease());

        Assert.Equal([null], rig.Applied);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void Force_release_reports_a_failure()
    {
        var rig = new Rig { ReleaseSucceeds = false };
        rig.Gate.Apply(Osk());

        Assert.False(rig.Gate.ForceRelease());
        Assert.Null(rig.Gate.Current);
    }
}
