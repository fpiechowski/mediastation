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
                () =>
                {
                    if (SystemClipUnreadableOnce)
                    {
                        SystemClipUnreadableOnce = false;
                        return null;
                    }

                    return SystemClip;
                },
                rectangle =>
                {
                    Applied.Add(rectangle);
                    Events.Add(rectangle is null ? "release" : "clip");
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
                () => Managed,
                () =>
                {
                    Events.Add("read");
                    return CursorReadFails ? null : Cursor;
                });
        }

        public ClipCursorGate Gate { get; }

        public ClipWindowState? State { get; set; } = Valid(Rect);

        public ScreenRectangle? SystemClip { get; set; } = Screen;

        /// <summary>The next read of the system clip fails (<c>GetClipCursor</c> returns <c>false</c>), then the reads work again.</summary>
        public bool SystemClipUnreadableOnce { get; set; }

        /// <summary>What the system keeps of a clip it was given (a window partly outside the screen); <c>null</c> means all of it.</summary>
        public ScreenRectangle? Trim { get; set; }

        public bool Managed { get; set; } = true;

        public bool ApplySucceeds { get; set; } = true;

        public bool ReleaseSucceeds { get; set; } = true;

        public List<long> Measured { get; } = [];

        public List<ScreenRectangle?> Applied { get; } = [];

        /// <summary>Where the cursor is; <c>(60,120)</c> is inside <see cref="Rect"/>.</summary>
        public ScreenPoint Cursor { get; set; } = new(60, 120);

        public bool CursorReadFails { get; set; }

        /// <summary>The clip releases and clips in the order the gate made them, and the cursor reads.</summary>
        public List<string> Events { get; } = [];

        public ClipOutcome Close(InputRouting row)
        {
            Events.Clear();
            return Gate.Apply(row);
        }
    }

    private static InputRouting Web(PointerPolicy pointer = PointerPolicy.Blocked, long epoch = 2) =>
        new(InputMode.App, AppType.Web, pointer, epoch);

    private static InputRouting Native(long epoch = 2) =>
        new(InputMode.App, AppType.Native, PointerPolicy.Allowed, epoch);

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

    // ── The corner inset of the clip (ticket 8.22, DW-288) ────────────────────

    /// <summary>The window of <see cref="Rect"/> measured with a corner inset, as the Win32 measurement reports it for a window with a rounded region.</summary>
    private static ClipWindowState Inset(int inset, ScreenRectangle? rectangle = null) =>
        new(rectangle ?? Rect, Visible: true, Minimized: false, OnMonitor: true, CornerInset: inset);

    [Fact]
    public void The_clip_is_the_window_rectangle_drawn_in_by_the_corner_inset_and_the_gate_stays_the_window_rectangle()
    {
        var rig = new Rig { State = Inset(6) };

        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([new ScreenRectangle(16, 26, 104, 214)], rig.Applied);
        Assert.Equal(Rect, rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);
    }

    [Fact]
    public void A_narrowed_clip_that_the_system_holds_unchanged_is_not_applied_again()
    {
        var rig = new Rig { State = Inset(6) };

        rig.Gate.Apply(Osk());
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Unchanged, outcome);
        Assert.Single(rig.Applied);
    }

    [Fact]
    public void A_narrowed_clip_that_another_process_replaced_is_applied_again()
    {
        var rig = new Rig { State = Inset(6) };
        rig.Gate.Apply(Osk());

        // The system holds the whole window rectangle (the clip of before 8.22) or any other rectangle: it is not the clip this gate applied.
        rig.SystemClip = Rect;
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([new ScreenRectangle(16, 26, 104, 214), new ScreenRectangle(16, 26, 104, 214)], rig.Applied);
    }

    [Fact]
    public void A_system_clip_that_cannot_be_read_right_after_a_narrowed_clip_still_lets_the_release_free_the_cursor()
    {
        // The gate remembers the rectangle it handed to ClipCursor (the narrowed one) when GetClipCursor fails once after it; remembering the window
        // rectangle would make the release see "another process owns the clip" and leave the physical mouse confined to the keyboard (ticket 8.22).
        var rig = new Rig { State = Inset(6), SystemClipUnreadableOnce = true };
        rig.Gate.Apply(Osk());

        rig.Close(Shell());

        Assert.Null(rig.Applied[^1]);
        Assert.Equal(Screen, rig.SystemClip);
    }

    [Theory]
    [InlineData(0, 0, 200, 40, 20)]
    [InlineData(0, 0, 40, 200, 20)]
    [InlineData(0, 0, 200, 41, 20)]
    public void The_narrowed_rectangle_follows_the_inset_only_while_both_sides_keep_a_positive_size(int left, int top, int right, int bottom, int inset)
    {
        // One side collapsing is enough to keep the window rectangle: a 40 px tall window cannot be drawn in by 20 px on both sides.
        var rectangle = new ScreenRectangle(left, top, right, bottom);
        var narrowed = Inset(inset, rectangle).ClipRectangle;

        Assert.Equal(bottom - top > 2 * inset && right - left > 2 * inset ? new ScreenRectangle(left + inset, top + inset, right - inset, bottom - inset) : rectangle, narrowed);
    }

    [Fact]
    public void A_change_of_the_inset_alone_applies_the_clip_again()
    {
        var rig = new Rig { State = Inset(6) };
        rig.Gate.Apply(Osk());

        // The region changed (the variants row) while the rectangle did not: the clip follows the new inset.
        rig.State = Inset(9);
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal([new ScreenRectangle(16, 26, 104, 214), new ScreenRectangle(19, 29, 101, 211)], rig.Applied);
        Assert.Equal(Rect, rig.Gate.Current);

        // And back to no inset (the region is gone or lags the window): the clip is the rectangle again.
        rig.State = Inset(0);
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk()));
        Assert.Equal(Rect, rig.Applied[^1]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(50)]
    [InlineData(100)]
    public void An_inset_that_is_none_or_would_empty_the_rectangle_gives_the_window_rectangle(int inset)
    {
        // Rect is 100 px wide: an inset of 50 leaves nothing, so the clip stays the window and the click rule of ticket 8.18 holds the corners.
        var rig = new Rig { State = Inset(inset) };

        rig.Gate.Apply(Osk());

        Assert.Equal([Rect], rig.Applied);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void A_window_that_moves_with_the_same_inset_applies_the_clip_again_at_the_new_place()
    {
        var rig = new Rig { State = Inset(6) };
        rig.Gate.Apply(Osk());

        rig.State = Inset(6, TallRect);
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk()));

        Assert.Equal(new ScreenRectangle(16, -60, 104, 214), rig.Applied[^1]);
        Assert.Equal(TallRect, rig.Gate.Current);
    }

    [Fact]
    public void A_release_after_a_narrowed_clip_releases_and_the_next_clip_is_applied_again()
    {
        var rig = new Rig { State = Inset(6) };
        rig.Gate.Apply(Osk());
        rig.Close(Shell());

        Assert.Null(rig.Gate.Current);
        Assert.Null(rig.Applied[^1]);

        rig.Gate.Apply(Osk(epoch: 3));
        Assert.Equal(new ScreenRectangle(16, 26, 104, 214), rig.Applied[^1]);
    }

    [Fact]
    public void The_engagement_judges_the_cursor_against_the_narrowed_clip_not_the_window_rectangle()
    {
        // The cursor stands in the strip between the window rectangle and the narrowed clip: it is over the corner outside the rounded region, so the clip
        // does not engage there (ticket 8.23); the click gate is the window rectangle and the region rule of 8.18 swallows a press in that strip.
        var rig = new Rig { State = Inset(6), Cursor = new ScreenPoint(12, 22) };

        rig.Gate.Apply(Osk());

        Assert.Equal(["read"], rig.Events);
        Assert.Null(rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);

        // The cursor moves to the narrowed rectangle: the clip engages with the narrowed rectangle, and the gate stays the window rectangle.
        rig.Events.Clear();
        rig.Cursor = new ScreenPoint(16, 26);
        rig.Gate.Apply(Osk());

        Assert.Equal(["read", "clip"], rig.Events);
        Assert.Equal(new ScreenRectangle(16, 26, 104, 214), rig.Applied[^1]);
        Assert.Equal(Rect, rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);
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
        var gate = new ClipCursorGate(
            _ => Valid(Rect),
            () => Screen,
            rectangle =>
            {
                applied.Add(rectangle);
                return true;
            },
            readCursor: () => new ScreenPoint(60, 120));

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

    // ── Engaging the clip (ticket 8.23, AD-8 "Kursor stoi tam, gdzie go zostawiono") ───────────────────────────────────────

    public static TheoryData<string, int, int> CursorsOutside => new()
    {
        { "far outside", 500, 500 },
        { "left of the window", 5, 120 },
        { "on the right edge, which is outside", 110, 120 },
        { "on the bottom edge, which is outside", 60, 220 },
        { "above the window", 60, 19 },
    };

    [Theory]
    [MemberData(nameof(CursorsOutside))]
    public void A_cursor_outside_the_window_does_not_engage_the_clip_and_the_click_gate_is_the_window_rectangle(string name, int x, int y)
    {
        var rig = new Rig { Cursor = new ScreenPoint(x, y) };

        var outcome = rig.Gate.Apply(Osk());

        Assert.False(string.IsNullOrEmpty(name));
        Assert.Equal(ClipOutcome.Unchanged, outcome);
        Assert.Equal(["read"], rig.Events);
        Assert.Null(rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);
        Assert.Equal(new ScreenPoint(x, y), rig.Cursor);
    }

    [Theory]
    [InlineData(60, 120)]
    [InlineData(10, 20)]
    [InlineData(109, 219)]
    public void A_cursor_inside_the_window_engages_the_clip_on_the_first_call_and_nothing_moves_it(int x, int y)
    {
        var rig = new Rig { Cursor = new ScreenPoint(x, y) };

        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal(["read", "clip"], rig.Events);
        Assert.Equal(Rect, rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);
        Assert.Equal(new ScreenPoint(x, y), rig.Cursor);
    }

    [Fact]
    public void A_cursor_that_enters_the_window_engages_the_clip_at_the_next_call()
    {
        var rig = new Rig { Cursor = new ScreenPoint(500, 500) };
        rig.Gate.Apply(Osk());
        Assert.Null(rig.Gate.Current);

        rig.Cursor = new ScreenPoint(60, 120);
        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal(Rect, rig.Gate.Current);
        Assert.Equal([Rect], rig.Applied);
    }

    [Fact]
    public void In_the_mouse_hook_the_point_of_the_event_decides_and_the_cursor_is_not_read()
    {
        // The position GetCursorPos would give in the callback is the one before the event; the point of the event is where the cursor is going.
        var inside = new Rig { Cursor = new ScreenPoint(500, 500) };
        Assert.Equal(ClipOutcome.Changed, inside.Gate.Apply(Osk(), inPointerHook: true, eventPoint: new ScreenPoint(60, 120)));
        Assert.Equal(["clip"], inside.Events);
        Assert.Equal(Rect, inside.Gate.Current);

        var outside = new Rig { Cursor = new ScreenPoint(60, 120) };
        Assert.Equal(ClipOutcome.Unchanged, outside.Gate.Apply(Osk(), inPointerHook: true, eventPoint: new ScreenPoint(500, 500)));
        Assert.Empty(outside.Events);
        Assert.Null(outside.Gate.Current);
        Assert.Equal(Rect, outside.Gate.ClickGate);

        // A hook call without the point does not judge, and does not read the cursor either.
        var unknown = new Rig();
        Assert.Equal(ClipOutcome.Unchanged, unknown.Gate.Apply(Osk(), inPointerHook: true));
        Assert.Empty(unknown.Events);
        Assert.Null(unknown.Gate.Current);
        Assert.Equal(Rect, unknown.Gate.ClickGate);
    }

    [Fact]
    public void A_call_outside_the_hook_reads_the_cursor_whatever_the_event_point()
    {
        var rig = new Rig { Cursor = new ScreenPoint(500, 500) };

        rig.Gate.Apply(Osk(), inPointerHook: false, eventPoint: new ScreenPoint(60, 120));

        Assert.Equal(["read"], rig.Events);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void An_engaged_clip_follows_a_moved_window_and_the_variants_row_without_asking_where_the_cursor_is()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Events.Clear();
        rig.Cursor = new ScreenPoint(5000, 5000);

        rig.State = Valid(TallRect);
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk()));
        Assert.Equal(["clip"], rig.Events);
        Assert.Equal(TallRect, rig.Gate.Current);

        var moved = new ScreenRectangle(300, 400, 400, 600);
        rig.State = Valid(moved);
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk()));
        Assert.Equal(moved, rig.Gate.Current);
        Assert.Equal(moved, rig.Gate.ClickGate);
        Assert.Equal(new ScreenPoint(5000, 5000), rig.Cursor);
    }

    [Fact]
    public void A_foreign_window_on_top_drops_the_clip_and_the_gate_and_the_clip_engages_again_only_with_the_cursor_inside()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        Assert.Equal(Rect, rig.Gate.Current);

        rig.Managed = false;
        rig.Gate.Apply(Osk());
        Assert.Null(rig.Gate.Current);
        Assert.Null(rig.Gate.ClickGate);

        rig.Managed = true;
        rig.Cursor = new ScreenPoint(500, 500);
        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk()));
        Assert.Null(rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);

        rig.Cursor = new ScreenPoint(60, 120);
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk()));
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void A_clip_that_another_process_replaced_is_forgotten_without_a_release_and_engages_again_only_with_the_cursor_inside()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.SystemClip = new ScreenRectangle(1, 1, 50, 50);
        rig.Cursor = new ScreenPoint(500, 500);
        rig.Events.Clear();

        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal(["read"], rig.Events);
        Assert.Null(rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);

        // Nothing is released: the clip in place is not ours (the release later does not lift it either).
        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Web()));
        Assert.DoesNotContain("release", rig.Events);

        rig.Cursor = new ScreenPoint(60, 120);
        rig.Events.Clear();
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk(epoch: 3)));
        Assert.Equal(["read", "clip"], rig.Events);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void A_foreign_clip_that_holds_the_cursor_inside_the_window_is_replaced_by_ours_in_the_same_call()
    {
        // The realistic case of a foreign clip (ticket 8.23 review): it confines the cursor, so the cursor stands inside it, and here also inside our window.
        // The gate forgets its clip and, by the engagement rule, engages again at once; ClipCursor does not move a cursor that is already inside.
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.SystemClip = new ScreenRectangle(0, 0, 80, 150);
        rig.Cursor = new ScreenPoint(60, 120);
        rig.Events.Clear();

        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal(["read", "clip"], rig.Events);
        Assert.Equal(Rect, rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);
    }

    [Fact]
    public void A_clip_that_failed_to_apply_still_leaves_the_click_gate_the_window_rectangle()
    {
        var rig = new Rig { ApplySucceeds = false };

        var outcome = rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Failed, outcome);
        Assert.Null(rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);

        // The failure is reported once; the click gate stays on the following calls.
        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk()));
        Assert.Equal(Rect, rig.Gate.ClickGate);
    }

    [Fact]
    public void A_cursor_that_cannot_be_read_does_not_engage_the_clip_and_does_not_throw()
    {
        var read = new Rig { CursorReadFails = true };
        Assert.Equal(ClipOutcome.Unchanged, read.Gate.Apply(Osk()));
        Assert.Null(read.Gate.Current);
        Assert.Equal(Rect, read.Gate.ClickGate);

        var thrown = new ClipCursorGate(_ => Valid(Rect), () => Screen, _ => true, readCursor: () => throw new InvalidOperationException("seam"));
        Assert.Equal(ClipOutcome.Unchanged, thrown.Apply(Osk()));
        Assert.Null(thrown.Current);
        Assert.Equal(Rect, thrown.ClickGate);

        var none = new ClipCursorGate(_ => Valid(Rect), () => Screen, _ => true);
        Assert.Equal(ClipOutcome.Unchanged, none.Apply(Osk()));
        Assert.Null(none.Current);
        Assert.Equal(Rect, none.ClickGate);
    }

    // ── Closing the keyboard only releases the clip (ticket 8.23) ─────────────────────────────────────────────────────────

    public static TheoryData<string> ClosingRows => new()
    {
        "web blocked",
        "web allowed",
        "shell",
        "native",
        "moonlight",
    };

    private static InputRouting ClosingRow(string name) => name switch
    {
        "web blocked" => Web(),
        "web allowed" => Web(PointerPolicy.Allowed),
        "shell" => Shell(),
        "native" => Native(),
        "moonlight" => new InputRouting(InputMode.App, AppType.Moonlight, PointerPolicy.Allowed, 2),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [MemberData(nameof(ClosingRows))]
    public void Leaving_osk_only_releases_the_clip_and_does_not_read_or_move_the_cursor(string row)
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        var outcome = rig.Close(ClosingRow(row));

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal(["release"], rig.Events);
        Assert.Equal(new ScreenPoint(60, 120), rig.Cursor);
        Assert.Null(rig.Gate.Current);
        Assert.Null(rig.Gate.ClickGate);
    }

    [Fact]
    public void A_release_that_fails_on_leaving_osk_is_reported_as_before_and_the_cursor_stays()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.ReleaseSucceeds = false;

        var outcome = rig.Close(Web());

        Assert.Equal(ClipOutcome.Failed, outcome);
        Assert.Equal(new ScreenPoint(60, 120), rig.Cursor);
    }

    [Fact]
    public void A_release_that_failed_is_tried_again_by_the_next_osk_call_even_when_the_cursor_is_outside_the_window()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.ReleaseSucceeds = false;
        Assert.Equal(ClipOutcome.Failed, rig.Close(Web()));

        // The keyboard comes back while the cursor stands outside it: the clip it left in the system is released, not kept.
        rig.ReleaseSucceeds = true;
        rig.Cursor = new ScreenPoint(500, 500);
        rig.Events.Clear();
        var outcome = rig.Gate.Apply(Osk(epoch: 3));

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal(["read", "release"], rig.Events);
        Assert.Equal(Screen, rig.SystemClip);
        Assert.Null(rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);
    }

    [Fact]
    public void A_new_epoch_with_the_same_window_keeps_the_clip_without_a_second_look_at_the_cursor()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Events.Clear();

        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk(epoch: 3)));

        Assert.Empty(rig.Events);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    // ── The click gate (ticket 8.23, AD-8 "Ważny prostokąt") ──────────────────────────────────────────────────────────────

    [Fact]
    public void The_click_gate_is_the_window_rectangle_with_or_without_the_clip_and_nothing_without_a_valid_rectangle()
    {
        var rig = new Rig { Cursor = new ScreenPoint(500, 500) };
        Assert.Null(rig.Gate.ClickGate);

        rig.Gate.Apply(Osk());
        Assert.Equal(Rect, rig.Gate.ClickGate);
        Assert.Null(rig.Gate.Current);

        rig.Cursor = new ScreenPoint(60, 120);
        rig.Gate.Apply(Osk());
        Assert.Equal(Rect, rig.Gate.ClickGate);
        Assert.Equal(Rect, rig.Gate.Current);

        rig.Gate.Apply(Web());
        Assert.Null(rig.Gate.ClickGate);
    }

    [Fact]
    public void A_window_that_cannot_be_measured_or_is_not_valid_gives_the_click_gate_nothing()
    {
        var unmeasured = new Rig { State = null, Cursor = new ScreenPoint(500, 500) };
        Assert.Equal(ClipOutcome.Failed, unmeasured.Gate.Apply(Osk(), inPointerHook: true, eventPoint: new ScreenPoint(500, 500)));
        Assert.Null(unmeasured.Gate.ClickGate);

        var hidden = new Rig { State = new ClipWindowState(Rect, Visible: false, Minimized: false, OnMonitor: true), Cursor = new ScreenPoint(500, 500) };
        Assert.Equal(ClipOutcome.Unchanged, hidden.Gate.Apply(Osk(), inPointerHook: true, eventPoint: new ScreenPoint(500, 500)));
        Assert.Null(hidden.Gate.ClickGate);

        // The window shows: the next call gives the gate (DW-284 holds only while there is no valid rectangle).
        hidden.State = Valid(Rect);
        hidden.Gate.Apply(Osk(), inPointerHook: true, eventPoint: new ScreenPoint(500, 500));
        Assert.Equal(Rect, hidden.Gate.ClickGate);
    }

    [Fact]
    public void A_row_that_leaves_osk_or_a_foreign_window_clears_the_click_gate_in_the_same_call()
    {
        var rig = new Rig { Cursor = new ScreenPoint(500, 500) };
        rig.Gate.Apply(Osk(), inPointerHook: true, eventPoint: new ScreenPoint(500, 500));
        Assert.Equal(Rect, rig.Gate.ClickGate);

        rig.Gate.Apply(Native(epoch: 4), inPointerHook: true, eventPoint: new ScreenPoint(500, 500));
        Assert.Null(rig.Gate.ClickGate);

        rig.Gate.Apply(Osk(epoch: 5), inPointerHook: true, eventPoint: new ScreenPoint(500, 500));
        rig.Managed = false;
        rig.Gate.Apply(Osk(epoch: 5), inPointerHook: true, eventPoint: new ScreenPoint(500, 500));
        Assert.Null(rig.Gate.ClickGate);
    }

    [Fact]
    public void A_forced_release_drops_the_click_gate()
    {
        var rig = new Rig { Cursor = new ScreenPoint(500, 500) };
        rig.Gate.Apply(Osk());
        Assert.Equal(Rect, rig.Gate.ClickGate);

        Assert.True(rig.Gate.ForceRelease());

        Assert.Null(rig.Gate.ClickGate);
        Assert.Null(rig.Gate.Current);
    }

    // ── The two failures are counted apart (ticket 11.15, DW-294) ──────────────

    [Fact]
    public void A_measurement_that_succeeds_without_an_engagement_ends_the_measure_failure_so_the_next_one_is_reported()
    {
        // The window is valid but the cursor stands outside it, so nothing is applied: the old single flag stayed true here and swallowed the next report.
        var rig = new Rig { State = null };
        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));

        rig.State = Valid(Rect);
        rig.Cursor = new ScreenPoint(500, 500);
        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk()));
        Assert.Null(rig.Gate.Current);

        rig.State = null;
        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
        Assert.Empty(rig.Applied);
    }

    [Fact]
    public void A_ClipCursor_that_keeps_failing_while_the_cursor_leaves_and_enters_is_one_report()
    {
        var rig = new Rig { ApplySucceeds = false };
        var failed = 0;

        void Step(ScreenPoint cursor)
        {
            rig.Cursor = cursor;
            if (rig.Gate.Apply(Osk()) == ClipOutcome.Failed)
            {
                failed++;
            }
        }

        Step(new ScreenPoint(60, 120));
        Step(new ScreenPoint(500, 500));
        Step(new ScreenPoint(60, 120));
        Step(new ScreenPoint(500, 500));
        Step(new ScreenPoint(60, 120));

        Assert.Equal(1, failed);
    }

    [Theory]
    [InlineData("shell")]
    [InlineData("foreign")]
    [InlineData("invalid")]
    public void A_ClipCursor_failure_is_reported_again_after_the_stretch_ends(string ending)
    {
        var rig = new Rig { ApplySucceeds = false };
        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));

        switch (ending)
        {
            case "shell":
                rig.Gate.Apply(Shell());
                break;
            case "foreign":
                rig.Managed = false;
                rig.Gate.Apply(Osk());
                rig.Managed = true;
                break;
            default:
                rig.State = new ClipWindowState(Rect, Visible: false, Minimized: false, OnMonitor: true);
                rig.Gate.Apply(Osk());
                rig.State = Valid(Rect);
                break;
        }

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
    }

    [Fact]
    public void A_ClipCursor_failure_keeps_the_result_of_the_release_that_came_with_it()
    {
        var rig = new Rig { ApplySucceeds = false };

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));

        Assert.Equal(true, rig.Gate.LastFailureReleased);
        Assert.Equal([Rect, null], rig.Applied);
    }

    [Fact]
    public void When_the_release_of_a_failed_clip_fails_too_it_is_recorded_and_the_next_release_tries_again()
    {
        var rig = new Rig { ApplySucceeds = false, ReleaseSucceeds = false };

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
        Assert.Equal(false, rig.Gate.LastFailureReleased);

        // The cursor may still be confined: the next call that releases calls ClipCursor(NULL) again, and this time it works.
        rig.ReleaseSucceeds = true;
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Shell()));

        Assert.Equal([Rect, null, null], rig.Applied);
        Assert.Equal(Screen, rig.SystemClip);
    }

    [Fact]
    public void A_measure_failure_has_no_release_result()
    {
        var rig = new Rig { State = null };

        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));

        Assert.Null(rig.Gate.LastFailureReleased);
    }

    [Fact]
    public void A_failed_force_release_is_recorded_as_not_released()
    {
        var rig = new Rig { ReleaseSucceeds = false };

        Assert.False(rig.Gate.ForceRelease());

        Assert.Equal(false, rig.Gate.LastFailureReleased);
    }

    [Fact]
    public void A_ClipCursor_failure_is_reported_again_after_a_clip_applied_in_between()
    {
        // The failure ends with a ClipCursor that works, not only with the end of the stretch: a later failure is a new one (DW-294).
        var rig = new Rig { ApplySucceeds = false };
        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));

        rig.ApplySucceeds = true;
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk()));
        Assert.Equal(Rect, rig.Gate.Current);

        rig.ApplySucceeds = false;
        rig.State = Valid(TallRect);
        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));
    }

    [Fact]
    public void A_measure_failure_that_has_to_release_an_applied_clip_reports_that_release()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.State = null;
        rig.ReleaseSucceeds = false;
        Assert.Equal(ClipOutcome.Failed, rig.Gate.Apply(Osk()));

        // The cursor may still be confined, and the report says so.
        Assert.Equal(false, rig.Gate.LastFailureReleased);
    }
}