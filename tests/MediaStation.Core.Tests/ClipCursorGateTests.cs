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
        public Rig(bool deferring = false)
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
                },
                point =>
                {
                    Events.Add($"move:{point.X},{point.Y}");
                    Moves.Add(point);
                    if (MoveSucceeds)
                    {
                        Cursor = point;
                    }

                    return MoveSucceeds;
                },
                rectangle => ParkPoint ?? new ScreenPoint(Screen.Left + 2, Screen.Top + 2),
                deferring
                    ? () =>
                    {
                        Events.Add("sync");
                        return SyncSucceeds;
                    }
                    : null,
                () => Now);
        }

        /// <summary>The clock of the restore deferral (milliseconds), advanced by the test.</summary>
        public long Now { get; set; }

        public bool SyncSucceeds { get; set; } = true;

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

        public bool MoveSucceeds { get; set; } = true;

        /// <summary>The park point the seam answers; <c>null</c> means the corner of <see cref="Screen"/> plus 2 px.</summary>
        public ScreenPoint? ParkPoint { get; set; }

        public List<ScreenPoint> Moves { get; } = [];

        /// <summary>The clip releases, clips and cursor moves in the order the gate made them, and the cursor reads.</summary>
        public List<string> Events { get; } = [];

        public ClipOutcome Close(InputRouting row)
        {
            Events.Clear();
            Moves.Clear();
            return Gate.Apply(row);
        }
    }

    private static InputRouting Web(PointerPolicy pointer = PointerPolicy.Blocked, long epoch = 2) =>
        new(InputMode.App, AppType.Web, pointer, epoch);

    private static InputRouting Native(long epoch = 2) =>
        new(InputMode.App, AppType.Native, PointerPolicy.Allowed, epoch);

    private static readonly ScreenPoint Park = new(2, 2);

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
    public void The_park_and_the_restore_judge_the_cursor_against_the_window_rectangle_not_the_narrowed_clip()
    {
        // The cursor stands in the strip between the window rectangle and the narrowed clip: it is over the keyboard window as far as the rule of the
        // park is concerned (8.15), and it is put back there (8.20) before ClipCursor draws it in.
        var rig = new Rig { State = Inset(6), Cursor = new ScreenPoint(12, 22) };
        rig.Gate.Apply(Osk());

        rig.Close(Web());

        Assert.Equal(["release", "read", "move:2,2"], rig.Events);

        rig.Events.Clear();
        rig.Gate.Apply(Osk(epoch: 3));

        Assert.Equal(["read", "move:12,22", "clip"], rig.Events);
        Assert.Equal(new ScreenRectangle(16, 26, 104, 214), rig.Applied[^1]);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void While_the_first_clip_waits_for_the_restore_the_click_gate_is_the_window_rectangle_not_the_narrowed_clip()
    {
        var rig = new Rig(deferring: true) { State = Inset(6) };
        rig.Gate.Apply(Osk());
        rig.Close(Web());
        rig.Events.Clear();

        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park));

        Assert.Null(rig.Gate.Current);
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

    // ── Parking the cursor on leaving the osk mode (ticket 8.15, AD-8, R14) ──────

    public static TheoryData<string> ClosingRows => new()
    {
        "web",
        "shell",
    };

    private static InputRouting ClosingRow(string name) => name == "shell" ? Shell() : Web();

    [Theory]
    [MemberData(nameof(ClosingRows))]
    public void Leaving_osk_over_a_blocked_pointer_moves_a_cursor_inside_the_window_to_the_park_point_after_the_release(string row)
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        var outcome = rig.Close(ClosingRow(row));

        Assert.Equal(ClipOutcome.Changed, outcome);

        // The release comes first: SetCursorPos is trimmed to the clip the system holds, so a move before it would stay inside the window.
        Assert.Equal(["release", "read", "move:2,2"], rig.Events);
        Assert.Equal(Park, rig.Cursor);
    }

    [Fact]
    public void An_allowed_pointer_row_leaves_the_cursor_where_it_is()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.Close(Native());

        Assert.Equal(["release"], rig.Events);
        Assert.Equal(new ScreenPoint(60, 120), rig.Cursor);

        var moonlight = new Rig();
        moonlight.Gate.Apply(Osk());
        moonlight.Close(new InputRouting(InputMode.App, AppType.Moonlight, PointerPolicy.Allowed, 2));

        Assert.Equal(["release"], moonlight.Events);
    }

    [Fact]
    public void A_cursor_outside_the_window_is_not_moved()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Cursor = new ScreenPoint(500, 500);

        rig.Close(Web());

        Assert.Equal(["release", "read"], rig.Events);
        Assert.Empty(rig.Moves);
    }

    [Fact]
    public void A_window_that_never_held_the_clip_does_not_park()
    {
        var rig = new Rig { State = new ClipWindowState(Rect, Visible: false, Minimized: false, OnMonitor: true) };
        rig.Gate.Apply(Osk());

        rig.Close(Web());

        Assert.Empty(rig.Moves);
        Assert.DoesNotContain("read", rig.Events);
    }

    [Fact]
    public void A_foreign_window_on_top_when_the_row_changes_does_not_park()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Managed = false;

        rig.Close(Web());

        Assert.Empty(rig.Moves);
    }

    [Fact]
    public void A_release_that_fails_does_not_park_and_is_reported_as_before()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.ReleaseSucceeds = false;

        var outcome = rig.Close(Web());

        Assert.Equal(ClipOutcome.Failed, outcome);
        Assert.Empty(rig.Moves);
        Assert.Equal(new ScreenPoint(60, 120), rig.Cursor);
    }

    [Fact]
    public void Another_osk_row_with_a_new_epoch_does_not_park()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        rig.Close(Osk(epoch: 5));

        Assert.Empty(rig.Moves);
        Assert.DoesNotContain("release", rig.Events);
    }

    [Fact]
    public void A_window_that_disappears_before_the_new_row_still_parks_the_cursor_that_was_inside_it()
    {
        // HideOsk (the window manager thread) and the routing row (the Input thread) are asynchronous: a mouse event can see the hidden window first.
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.State = new ClipWindowState(Rect, Visible: false, Minimized: false, OnMonitor: true);
        rig.Gate.Apply(Osk());

        rig.Close(Web());

        Assert.Equal(Park, rig.Cursor);
    }

    [Fact]
    public void The_cursor_is_parked_once_per_close()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Close(Web());
        rig.Cursor = new ScreenPoint(60, 120);

        rig.Close(Web(epoch: 3));

        Assert.Empty(rig.Moves);
    }

    [Fact]
    public void A_failing_read_move_or_park_point_does_nothing_and_does_not_throw()
    {
        var read = new Rig { CursorReadFails = true };
        read.Gate.Apply(Osk());
        read.Close(Web());
        Assert.Empty(read.Moves);

        var move = new Rig { MoveSucceeds = false };
        move.Gate.Apply(Osk());
        move.Close(Web());
        Assert.Equal(new ScreenPoint(60, 120), move.Cursor);

        // No restore after a move that failed: the cursor was never parked.
        move.MoveSucceeds = true;
        move.Moves.Clear();
        move.Gate.Apply(Osk(epoch: 3));
        Assert.Empty(move.Moves);

        var thrown = new ClipCursorGate(
            _ => Valid(Rect),
            () => Screen,
            _ => true,
            readCursor: () => throw new InvalidOperationException("seam"),
            moveCursor: _ => throw new InvalidOperationException("seam"),
            parkPointOf: _ => throw new InvalidOperationException("seam"));
        thrown.Apply(Osk());
        thrown.Apply(Web());
    }

    [Fact]
    public void A_gate_without_cursor_seams_does_not_park()
    {
        var gate = new ClipCursorGate(_ => Valid(Rect), () => Screen, _ => true);

        gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Changed, gate.Apply(Web()));
    }

    [Fact]
    public void Reopening_restores_a_cursor_that_stayed_at_the_park_point_before_the_clip_is_applied()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Close(Web());
        rig.Cursor = new ScreenPoint(3, 1);

        rig.Events.Clear();
        rig.Moves.Clear();
        rig.Gate.Apply(Osk(epoch: 3));

        Assert.Equal(["read", "move:60,120", "clip"], rig.Events);
        Assert.Equal(new ScreenPoint(60, 120), rig.Cursor);
    }

    [Fact]
    public void Each_close_and_reopen_pair_restores_once()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Close(Web());
        rig.Gate.Apply(Osk(epoch: 3));
        Assert.Equal(new ScreenPoint(60, 120), rig.Cursor);

        rig.Close(Web(epoch: 4));
        Assert.Equal(Park, rig.Cursor);
        rig.Gate.Apply(Osk(epoch: 5));
        Assert.Equal(new ScreenPoint(60, 120), rig.Cursor);

        // Nothing left to restore: a second clip in the same row does not move the cursor.
        rig.Moves.Clear();
        rig.State = Valid(TallRect);
        rig.Cursor = Park;
        rig.Gate.Apply(Osk(epoch: 5));
        Assert.Empty(rig.Moves);
    }

    [Fact]
    public void A_cursor_moved_in_the_meantime_is_not_restored()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Close(Web());
        rig.Cursor = new ScreenPoint(800, 600);

        rig.Events.Clear();
        rig.Moves.Clear();
        rig.Gate.Apply(Osk(epoch: 3));

        Assert.Empty(rig.Moves);
        Assert.Equal(["read", "clip"], rig.Events);
    }

    [Fact]
    public void An_osk_row_without_a_valid_window_does_not_restore_and_the_next_valid_one_does()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Close(Web());
        rig.Moves.Clear();
        rig.State = new ClipWindowState(Rect, Visible: false, Minimized: false, OnMonitor: true);

        rig.Gate.Apply(Osk(epoch: 3));
        Assert.Empty(rig.Moves);

        rig.State = Valid(Rect);
        rig.Gate.Apply(Osk(epoch: 3));
        Assert.Equal(new ScreenPoint(60, 120), rig.Cursor);
    }

    [Fact]
    public void A_new_epoch_with_the_same_window_keeps_the_rectangle_for_the_park_on_leaving()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());

        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk(epoch: 3)));
        rig.Close(Web(epoch: 4));

        Assert.Equal(Park, rig.Cursor);
    }

    [Fact]
    public void A_new_epoch_whose_window_never_held_the_clip_does_not_inherit_the_rectangle_of_the_previous_one()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.State = new ClipWindowState(Rect, Visible: false, Minimized: false, OnMonitor: true);
        rig.Gate.Apply(Osk(epoch: 3));

        rig.Close(Web(epoch: 4));

        Assert.Empty(rig.Moves);
    }

    [Fact]
    public void A_cursor_two_pixels_from_the_park_point_counts_as_moved_and_is_not_restored()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Close(Web());
        rig.Cursor = new ScreenPoint(4, 2);

        rig.Moves.Clear();
        rig.Gate.Apply(Osk(epoch: 3));

        Assert.Empty(rig.Moves);
    }

    [Fact]
    public void Force_release_forgets_the_keyboard_rectangle_so_a_later_row_does_not_park()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Gate.ForceRelease();

        rig.Close(Web());

        Assert.Empty(rig.Moves);
    }

    [Theory]
    [InlineData("read")]
    [InlineData("move")]
    public void A_seam_that_throws_on_the_restore_does_not_stop_the_clip(string thrower)
    {
        var cursor = new ScreenPoint(60, 120);
        var armed = false;
        ClipCursorGate gate = null!;
        gate = new ClipCursorGate(
            _ => Valid(Rect),
            () => Screen,
            _ => true,
            readCursor: () => armed && thrower == "read" ? throw new InvalidOperationException("seam") : cursor,
            moveCursor: point =>
            {
                if (armed && thrower == "move")
                {
                    throw new InvalidOperationException("seam");
                }

                cursor = point;
                return true;
            },
            parkPointOf: _ => Park);
        gate.Apply(Osk());
        gate.Apply(Web());
        Assert.Equal(Park, cursor);
        armed = true;

        var outcome = gate.Apply(Osk(epoch: 3));

        Assert.Equal(ClipOutcome.Changed, outcome);
        Assert.Equal(Rect, gate.Current);
    }

    [Fact]
    public void A_park_point_seam_that_throws_leaves_the_cursor_where_it_is()
    {
        var cursor = new ScreenPoint(60, 120);
        var gate = new ClipCursorGate(
            _ => Valid(Rect),
            () => Screen,
            _ => true,
            readCursor: () => cursor,
            moveCursor: point =>
            {
                cursor = point;
                return true;
            },
            parkPointOf: _ => throw new InvalidOperationException("seam"));
        gate.Apply(Osk());

        gate.Apply(Web());

        Assert.Equal(new ScreenPoint(60, 120), cursor);
    }

    // ── No cursor move inside the mouse hook (review of 8.15): the event passed on after the callback would undo it ──────

    [Fact]
    public void A_park_inside_the_mouse_hook_is_deferred_to_the_next_call_outside_it()
    {
        var rig = new Rig(deferring: true);
        rig.Gate.Apply(Osk());

        rig.Events.Clear();
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Web(), inPointerHook: true));
        Assert.Equal(["release", "sync"], rig.Events);

        // More mouse events before the sync: the park stays pending and the sync is not asked for again.
        rig.Events.Clear();
        rig.Gate.Apply(Web(), inPointerHook: true);
        Assert.Empty(rig.Events);

        rig.Gate.Apply(Web());
        Assert.Equal(["read", "move:2,2"], rig.Events);
        Assert.Equal(Park, rig.Cursor);
    }

    [Fact]
    public void A_sync_that_cannot_be_requested_parks_at_once()
    {
        var rig = new Rig(deferring: true) { SyncSucceeds = false };
        rig.Gate.Apply(Osk());

        rig.Events.Clear();
        rig.Gate.Apply(Web(), inPointerHook: true);

        Assert.Equal(["release", "sync", "read", "move:2,2"], rig.Events);
    }

    [Fact]
    public void A_keyboard_back_before_the_deferred_park_drops_it()
    {
        var rig = new Rig(deferring: true);
        rig.Gate.Apply(Osk());
        rig.Gate.Apply(Web(), inPointerHook: true);

        rig.Gate.Apply(Osk(epoch: 3));
        rig.Gate.Apply(Native(epoch: 4));

        Assert.Empty(rig.Moves);
    }

    [Fact]
    public void An_allowed_pointer_row_after_the_deferred_park_drops_it()
    {
        var rig = new Rig(deferring: true);
        rig.Gate.Apply(Osk());
        rig.Gate.Apply(Web(), inPointerHook: true);

        rig.Gate.Apply(Native(epoch: 3));

        Assert.Empty(rig.Moves);
        Assert.Equal(new ScreenPoint(60, 120), rig.Cursor);
    }

    [Fact]
    public void A_restore_inside_the_mouse_hook_holds_the_clip_until_the_sync_and_then_comes_before_it()
    {
        var rig = new Rig(deferring: true);
        rig.Gate.Apply(Osk());
        rig.Close(Web());
        Assert.Equal(Park, rig.Cursor);

        rig.Events.Clear();
        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true));
        Assert.Equal(["sync"], rig.Events);
        Assert.Null(rig.Gate.Current);

        rig.Events.Clear();
        rig.Gate.Apply(Osk(epoch: 3));
        Assert.Equal(["read", "move:60,120", "clip"], rig.Events);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void A_clip_inside_the_mouse_hook_without_a_parked_cursor_is_applied_at_once()
    {
        var rig = new Rig(deferring: true);

        rig.Gate.Apply(Osk(), inPointerHook: true);

        Assert.Equal(["clip"], rig.Events);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void A_park_point_inside_the_keyboard_rectangle_does_not_move_the_cursor()
    {
        var rig = new Rig { ParkPoint = new ScreenPoint(12, 22) };
        rig.Gate.Apply(Osk());

        rig.Close(Web());

        Assert.Empty(rig.Moves);
        Assert.Equal(new ScreenPoint(60, 120), rig.Cursor);
    }

    [Fact]
    public void A_way_back_outside_the_new_keyboard_rectangle_is_not_restored()
    {
        var rig = new Rig();
        rig.Gate.Apply(Osk());
        rig.Close(Web());
        rig.State = Valid(new ScreenRectangle(1000, 1000, 1100, 1200));

        rig.Events.Clear();
        rig.Moves.Clear();
        rig.Gate.Apply(Osk(epoch: 3));

        Assert.Empty(rig.Moves);
        Assert.Equal(["read", "clip"], rig.Events);
    }

    // ── The click gate while the first clip waits for the restore sync (ticket 8.20) ─────────────────────────────────────

    /// <summary>A rig with the cursor parked after a keyboard that closed over a blocked pointer (the park point <see cref="Park"/>, it came from <c>(60,120)</c>), ready for the reopen.</summary>
    private static Rig ParkedRig(bool deferring = true)
    {
        var rig = new Rig(deferring);
        rig.Gate.Apply(Osk());
        rig.Close(Web());
        Assert.Equal(Park, rig.Cursor);
        rig.Events.Clear();
        rig.Moves.Clear();
        return rig;
    }

    [Fact]
    public void A_press_at_the_park_point_after_the_reopen_defers_the_clip_and_the_click_gate_is_the_measured_rectangle()
    {
        var rig = ParkedRig();

        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park));

        Assert.Equal(["sync"], rig.Events);
        Assert.Null(rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);

        // The sync outside the hook restores the cursor before the clip, and the gate is the clip from then on.
        rig.Events.Clear();
        rig.Gate.Apply(Osk(epoch: 3));
        Assert.Equal(["read", "move:60,120", "clip"], rig.Events);
        Assert.Equal(Rect, rig.Gate.ClickGate);
        Assert.Equal(Rect, rig.Gate.Current);
    }

    [Fact]
    public void The_click_gate_is_the_clip_when_there_is_a_clip_and_nothing_without_a_valid_rectangle()
    {
        var rig = new Rig(deferring: true);
        Assert.Null(rig.Gate.ClickGate);

        rig.Gate.Apply(Osk());
        Assert.Equal(Rect, rig.Gate.ClickGate);

        rig.Gate.Apply(Web());
        Assert.Null(rig.Gate.ClickGate);
    }

    [Fact]
    public void A_cursor_moved_since_the_park_forgets_the_restore_without_a_sync_and_without_a_move_in_the_hook()
    {
        // The cursor the hook reads is the one before the event (still at the park point); the event's own point says it moved.
        var rig = ParkedRig();

        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: new ScreenPoint(60, 120)));

        Assert.Equal(["clip"], rig.Events);
        Assert.Equal(Rect, rig.Gate.Current);
        Assert.Equal(Rect, rig.Gate.ClickGate);
        Assert.Equal(Park, rig.Cursor);

        // The restore is gone for good: the later sync outside the hook moves nothing.
        rig.Events.Clear();
        rig.Gate.Apply(Osk(epoch: 4));
        Assert.Empty(rig.Moves);
    }

    [Fact]
    public void A_cursor_within_one_pixel_of_the_park_point_still_counts_as_untouched()
    {
        var rig = ParkedRig();

        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: new ScreenPoint(Park.X + 1, Park.Y - 1)));

        Assert.Equal(["sync"], rig.Events);
        Assert.Equal(Rect, rig.Gate.ClickGate);
    }

    [Fact]
    public void A_way_back_outside_the_new_rectangle_forgets_the_restore_without_a_sync()
    {
        var rig = ParkedRig();
        rig.State = Valid(new ScreenRectangle(1000, 1000, 1100, 1200));

        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park));

        Assert.Equal(["clip"], rig.Events);
        Assert.Equal(new ScreenRectangle(1000, 1000, 1100, 1200), rig.Gate.ClickGate);
        Assert.Empty(rig.Moves);
    }

    [Fact]
    public void A_window_that_cannot_be_measured_or_is_not_valid_defers_nothing_and_gives_the_click_gate_nothing()
    {
        var unmeasured = ParkedRig();
        unmeasured.State = null;

        Assert.Equal(ClipOutcome.Failed, unmeasured.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park));
        Assert.DoesNotContain("sync", unmeasured.Events);
        Assert.Null(unmeasured.Gate.ClickGate);

        var hidden = ParkedRig();
        hidden.State = new ClipWindowState(Rect, Visible: false, Minimized: false, OnMonitor: true);

        Assert.Equal(ClipOutcome.Unchanged, hidden.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park));
        Assert.DoesNotContain("sync", hidden.Events);
        Assert.Null(hidden.Gate.ClickGate);

        // The park waits for a valid measurement: the window shows, the next press defers as before.
        hidden.State = Valid(Rect);
        hidden.Events.Clear();
        Assert.Equal(ClipOutcome.Unchanged, hidden.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park));
        Assert.Equal(["sync"], hidden.Events);
        Assert.Equal(Rect, hidden.Gate.ClickGate);
    }

    [Fact]
    public void A_deferral_lasts_at_most_100_ms_and_then_the_clip_comes_at_once_without_a_move_in_the_hook()
    {
        var rig = ParkedRig();
        rig.Now = 5_000;
        rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park);
        Assert.Equal(["sync"], rig.Events);

        // 99 ms: still waiting, no second request.
        rig.Events.Clear();
        rig.Now = 5_099;
        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park));
        Assert.Empty(rig.Events);
        Assert.Equal(Rect, rig.Gate.ClickGate);

        // 100 ms and the timer has not come: the restore is forgotten and the clip is applied in the hook.
        rig.Now = 5_100;
        Assert.Equal(ClipOutcome.Changed, rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park));
        Assert.Equal(["clip"], rig.Events);
        Assert.Equal(Rect, rig.Gate.Current);
        Assert.Empty(rig.Moves);
        Assert.Equal(Park, rig.Cursor);
    }

    [Fact]
    public void A_new_park_starts_a_new_deferral_clock()
    {
        var rig = ParkedRig();
        rig.Now = 5_000;
        rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park);

        // The deferral ends with the restore at the sync; the next stretch closes, parks again and defers from its own first event.
        rig.Gate.Apply(Osk(epoch: 3));
        rig.Close(Web(epoch: 4));
        Assert.Equal(Park, rig.Cursor);

        rig.Now = 9_000;
        rig.Events.Clear();
        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk(epoch: 5), inPointerHook: true, eventPoint: Park));
        Assert.Equal(["sync"], rig.Events);
    }

    [Fact]
    public void A_row_that_leaves_osk_during_the_deferral_clears_the_click_gate()
    {
        var rig = ParkedRig();
        rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park);
        Assert.Equal(Rect, rig.Gate.ClickGate);

        rig.Gate.Apply(Native(epoch: 4), inPointerHook: true, eventPoint: Park);

        Assert.Null(rig.Gate.ClickGate);
        Assert.Null(rig.Gate.Current);
    }

    [Fact]
    public void A_deferral_that_ended_by_leaving_osk_does_not_shorten_the_next_one()
    {
        // The row leaves osk without parking (an allowed pointer), so the park of the first close is kept; the next stretch measures its own 100 ms.
        var inHook = ParkedRig();
        inHook.Now = 5_000;
        inHook.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park);
        inHook.Gate.Apply(Native(epoch: 4), inPointerHook: true, eventPoint: Park);

        inHook.Now = 9_000;
        inHook.Events.Clear();
        Assert.Equal(ClipOutcome.Unchanged, inHook.Gate.Apply(Osk(epoch: 5), inPointerHook: true, eventPoint: Park));
        Assert.Empty(inHook.Moves);
        Assert.Null(inHook.Gate.Current);
        Assert.Equal(Rect, inHook.Gate.ClickGate);

        // The sync that finds the window not valid yet ends the wait too: the clip waits for the next valid measurement, with a fresh clock.
        var blip = ParkedRig();
        blip.Now = 5_000;
        blip.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park);
        blip.State = new ClipWindowState(Rect, Visible: false, Minimized: false, OnMonitor: true);
        blip.Gate.Apply(Osk(epoch: 3));
        blip.State = Valid(Rect);

        blip.Now = 9_000;
        blip.Events.Clear();
        Assert.Equal(ClipOutcome.Unchanged, blip.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park));
        Assert.Equal(["sync"], blip.Events);
        Assert.Empty(blip.Moves);
    }

    [Fact]
    public void A_forced_release_drops_the_click_gate_and_the_deferral_clock()
    {
        var rig = ParkedRig();
        rig.Now = 5_000;
        rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park);
        Assert.Equal(Rect, rig.Gate.ClickGate);

        Assert.True(rig.Gate.ForceRelease());

        Assert.Null(rig.Gate.ClickGate);
        rig.Now = 9_000;
        rig.Events.Clear();
        Assert.Equal(ClipOutcome.Unchanged, rig.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park));
        Assert.Equal(Rect, rig.Gate.ClickGate);
        Assert.Empty(rig.Moves);
    }

    [Fact]
    public void Without_a_sync_seam_or_with_a_failed_request_the_restore_and_the_clip_come_at_once_inside_the_hook()
    {
        var none = ParkedRig(deferring: false);
        none.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park);
        Assert.Equal(["read", "move:60,120", "clip"], none.Events);

        var failed = ParkedRig();
        failed.SyncSucceeds = false;
        failed.Gate.Apply(Osk(epoch: 3), inPointerHook: true, eventPoint: Park);
        Assert.Equal(["sync", "read", "move:60,120", "clip"], failed.Events);
        Assert.Equal(Rect, failed.Gate.ClickGate);
    }

    [Fact]
    public void A_call_outside_the_hook_restores_before_the_clip_whatever_the_event_point()
    {
        var rig = ParkedRig();

        rig.Gate.Apply(Osk(epoch: 3), inPointerHook: false, eventPoint: new ScreenPoint(900, 900));

        Assert.Equal(["read", "move:60,120", "clip"], rig.Events);
    }
}
