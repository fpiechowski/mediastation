using MediaStation.App.Shell;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.6 (AD-9, "Wskaźnik"): the panel takes the cursor from the mouse messages of its own window. The focus follows the cursor only on a real move
/// (a position other than the previous one), the first message after a show sets the base without moving the focus, a click is a press and a release on the
/// same key, and with the variants row open the moves and clicks go to its keys. The model (<see cref="OskPanelModel.PointAt"/>, <see cref="OskPanelModel.Click"/>)
/// and the rule (<see cref="OskPanelController.Pointer"/>) have no WPF type, so these tests need no window.
/// </summary>
public class OskPointerTests
{
    // The thresholds of the shipped input.json (timing.longPressMs, timing.repeatIntervalMs); the panel rules take them from the caller.
    private const int LongPressMs = 600;
    private const int RepeatIntervalMs = 120;

    private static Action Act(ActionKind kind, ActionPhase phase = ActionPhase.Press) => new(kind, phase, ActionSource.Remote, 1000);

    private static OskKey Letter(string letter) =>
        OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Letter && key.Text == letter);

    private static OskKey Special(OskKeyKind kind, OskLayer layer = OskLayer.Letters) =>
        OskPanelModel.RowsOf(layer).SelectMany(row => row).Single(key => key.Kind == kind);

    private static OskKey Symbol(string text) =>
        OskPanelModel.SymbolLayerRows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Symbol && key.Text == text);

    private static OskPanelController Shown(long showId = 1)
    {
        var controller = new OskPanelController(LongPressMs, RepeatIntervalMs);
        controller.Show(showId);
        return controller;
    }

    /// <summary>A move of the cursor; <paramref name="leftDown"/> is the state of the left button (<see cref="OskPointerEvent.LeftButtonDown"/>), down unless a test says otherwise.</summary>
    private static OskStep Move(OskPanelController controller, int x, int y, OskKey? key, long nowMs = 0, bool leftDown = true) =>
        controller.Pointer(new OskPointerEvent(OskPointerKind.Move, x, y, key, leftDown), nowMs).Step;

    private static OskStep Down(OskPanelController controller, int x, int y, OskKey? key, long nowMs = 0) =>
        controller.Pointer(new OskPointerEvent(OskPointerKind.Down, x, y, key, true), nowMs).Step;

    private static OskStep Up(OskPanelController controller, int x, int y, OskKey? key, long nowMs = 0) =>
        controller.Pointer(new OskPointerEvent(OskPointerKind.Up, x, y, key, false), nowMs).Step;

    /// <summary>A click at <paramref name="x"/>: a press and a release on <paramref name="key"/>; returns what the release did.</summary>
    private static OskStep Click(OskPanelController controller, int x, OskKey? key)
    {
        Down(controller, x, 10, key);
        return Up(controller, x, 10, key);
    }

    // ── Model: PointAt ───────────────────────────────────────────────────────

    [Fact]
    public void PointAt_moves_the_one_focus_to_the_key_and_reports_the_change_once()
    {
        var model = new OskPanelModel();

        var first = model.PointAt(Letter("k"));
        var again = model.PointAt(Letter("k"));

        Assert.True(first.FocusChanged);
        Assert.Equal(Letter("k"), model.Focus);
        Assert.Equal(OskStep.Nothing, again);
    }

    [Fact]
    public void After_PointAt_a_vertical_arrow_starts_from_the_column_of_the_key_under_the_cursor()
    {
        var model = new OskPanelModel();
        model.PointAt(Letter("p"));

        model.Apply(Act(ActionKind.Down));

        Assert.Equal(Letter("l"), model.Focus);
    }

    [Fact]
    public void PointAt_ignores_a_key_of_the_hidden_layer()
    {
        var model = new OskPanelModel();

        var step = model.PointAt(Symbol("1"));

        Assert.Equal(OskStep.Nothing, step);
        Assert.Equal(Letter("q"), model.Focus);
        Assert.False(model.CanPoint(Symbol("1")));
        Assert.True(model.CanPoint(Letter("q")));
    }

    [Fact]
    public void PointAt_on_the_symbols_layer_takes_its_keys_and_not_the_letters()
    {
        var model = new OskPanelModel();
        model.Apply(Act(ActionKind.Down));
        model.Apply(Act(ActionKind.Down));
        model.Apply(Act(ActionKind.Down));
        model.Apply(Act(ActionKind.Ok));
        Assert.Equal(OskLayer.Symbols, model.Layer);

        Assert.True(model.PointAt(Symbol("@")).FocusChanged);
        Assert.Equal(OskStep.Nothing, model.PointAt(Letter("q")));
    }

    // ── Model: Click ─────────────────────────────────────────────────────────

    [Fact]
    public void Click_on_a_letter_moves_the_focus_there_and_types_it()
    {
        var model = new OskPanelModel();

        var step = model.Click(Letter("m"));

        Assert.Equal("m", step.Text);
        Assert.True(step.FocusChanged);
        Assert.Equal(Letter("m"), model.Focus);
    }

    [Fact]
    public void Click_on_the_key_with_the_focus_types_it_without_a_focus_change()
    {
        var model = new OskPanelModel();

        var step = model.Click(Letter("q"));

        Assert.Equal("q", step.Text);
        Assert.False(step.FocusChanged);
    }

    [Fact]
    public void Click_acts_like_ok_on_every_kind_of_key()
    {
        var model = new OskPanelModel();

        Assert.True(model.Click(Special(OskKeyKind.Delete)).Delete);
        Assert.Equal(" ", model.Click(Special(OskKeyKind.Space)).Text);
        Assert.Equal(OskCloseKey.Done, model.Click(Special(OskKeyKind.Done)).Close);

        var layer = model.Click(Special(OskKeyKind.Layer));
        Assert.True(layer.FocusChanged);
        Assert.Null(layer.Text);
        Assert.Equal(OskLayer.Symbols, model.Layer);
        Assert.Equal("7", model.Click(Symbol("7")).Text);
    }

    [Fact]
    public void Click_on_a_key_of_the_hidden_layer_does_nothing()
    {
        var model = new OskPanelModel();

        Assert.Equal(OskStep.Nothing, model.Click(Symbol("1")));
    }

    [Fact]
    public void With_the_variants_row_open_a_click_on_a_variant_types_it_and_closes_the_row()
    {
        var model = new OskPanelModel();
        model.PointAt(Letter("z"));
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));
        var second = model.View.Variants[1];

        var step = model.Click(second);

        Assert.Equal("ż", step.Text);
        Assert.False(model.View.VariantsOpen);
        Assert.Equal(Letter("z"), model.Focus);
    }

    [Fact]
    public void With_the_variants_row_open_a_click_on_another_key_closes_the_row_without_typing()
    {
        var model = new OskPanelModel();
        model.PointAt(Letter("a"));
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));
        Assert.True(model.View.VariantsOpen);

        var step = model.Click(Letter("d"));

        Assert.Null(step.Text);
        Assert.Null(step.Close);
        Assert.True(step.FocusChanged);
        Assert.False(model.View.VariantsOpen);
        Assert.Equal(Letter("a"), model.Focus);
    }

    [Fact]
    public void With_the_variants_row_open_the_cursor_moves_only_between_its_keys()
    {
        var model = new OskPanelModel();
        model.PointAt(Letter("z"));
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));
        var variants = model.View.Variants;

        Assert.Equal(variants[0], model.Focus);
        Assert.True(model.PointAt(variants[1]).FocusChanged);
        Assert.Equal(variants[1], model.Focus);
        Assert.Equal(OskStep.Nothing, model.PointAt(Letter("d")));
        Assert.Equal(variants[1], model.Focus);
    }

    // ── Controller: the base position and the real move ──────────────────────

    [Fact]
    public void The_first_message_after_a_show_sets_the_base_and_moves_no_focus()
    {
        var controller = Shown();

        var step = Move(controller, 500, 400, Letter("k"));

        Assert.Equal(OskStep.Nothing, step);
        Assert.Equal(Letter("q"), controller.Focus);
    }

    [Fact]
    public void A_message_with_the_same_position_moves_no_focus_so_a_mouse_enter_or_a_layout_change_cannot_move_it()
    {
        var controller = Shown();
        Move(controller, 500, 400, Letter("q"));

        // WPF raises a move over the key that came under a still cursor; the position is the same as the previous one.
        var step = Move(controller, 500, 400, Letter("k"));

        Assert.Equal(OskStep.Nothing, step);
        Assert.Equal(Letter("q"), controller.Focus);
    }

    [Fact]
    public void A_move_to_another_position_moves_the_focus_to_the_key_under_the_cursor()
    {
        var controller = Shown();
        Move(controller, 500, 400, Letter("q"));

        var step = Move(controller, 620, 400, Letter("k"));

        Assert.True(step.FocusChanged);
        Assert.Equal(Letter("k"), controller.Focus);
    }

    [Fact]
    public void A_move_over_the_gap_between_keys_keeps_the_focus()
    {
        var controller = Shown();
        Move(controller, 500, 400, Letter("q"));
        Move(controller, 620, 400, Letter("k"));

        var step = Move(controller, 640, 400, null);

        Assert.Equal(OskStep.Nothing, step);
        Assert.Equal(Letter("k"), controller.Focus);
    }

    [Fact]
    public void A_move_to_a_new_position_over_the_key_with_the_focus_changes_nothing()
    {
        var controller = Shown();
        Move(controller, 500, 400, Letter("q"));

        Assert.Equal(OskStep.Nothing, Move(controller, 510, 400, Letter("q")));
    }

    [Fact]
    public void The_base_is_reset_by_every_show_so_the_first_message_of_the_next_show_moves_no_focus()
    {
        var controller = Shown(1);
        Move(controller, 500, 400, Letter("q"));
        Move(controller, 620, 400, Letter("k"));
        controller.Hide(1);

        controller.Show(2);
        var step = Move(controller, 700, 400, Letter("m"));

        Assert.Equal(OskStep.Nothing, step);
        Assert.Equal(Letter("q"), controller.Focus);
    }

    [Fact]
    public void A_closed_panel_ignores_the_mouse()
    {
        var controller = new OskPanelController(LongPressMs, RepeatIntervalMs);

        var delivery = controller.Pointer(new OskPointerEvent(OskPointerKind.Move, 1, 1, Letter("k"), true), 0);

        Assert.False(delivery.Applied);
        Assert.Equal(OskDropReasons.Closed, delivery.DropReason);
        Assert.Equal(OskStep.Nothing, Click(controller, 5, Letter("k")));

        controller.Show(1);
        controller.Hide(1);
        Assert.False(controller.Pointer(new OskPointerEvent(OskPointerKind.Up, 1, 1, Letter("k"), false), 0).Applied);
    }

    [Fact]
    public void The_cursor_and_the_arrows_share_the_one_focus()
    {
        var controller = Shown();
        Move(controller, 500, 400, Letter("q"));
        Move(controller, 620, 400, Letter("k"));

        var arrow = controller.Deliver(1, Act(ActionKind.Right), nowMs: 1000);

        Assert.True(arrow.Step.FocusChanged);
        Assert.Equal(Letter("l"), controller.Focus);
    }

    // ── Controller: the click is a release on the key of the press ───────────

    [Fact]
    public void A_press_alone_types_nothing_the_release_on_the_same_key_does()
    {
        var controller = Shown();

        var press = Down(controller, 500, 400, Letter("k"));
        var release = Up(controller, 500, 400, Letter("k"));

        Assert.Equal(OskStep.Nothing, press);
        Assert.Equal("k", release.Text);
        Assert.Equal(Letter("k"), controller.Focus);
    }

    [Fact]
    public void A_release_on_another_key_or_outside_any_key_cancels_the_click()
    {
        var controller = Shown();

        Down(controller, 500, 400, Letter("k"));
        Assert.Equal(OskStep.Nothing, Up(controller, 640, 400, Letter("l")));
        Down(controller, 500, 400, Letter("k"));
        Assert.Equal(OskStep.Nothing, Up(controller, 640, 400, null));
        Down(controller, 500, 400, null);
        Assert.Equal(OskStep.Nothing, Up(controller, 500, 400, Letter("k")));
        Assert.Equal(Letter("q"), controller.Focus);
    }

    [Fact]
    public void A_release_without_a_press_of_this_show_types_nothing()
    {
        var controller = Shown();

        Assert.Equal(OskStep.Nothing, Up(controller, 500, 400, Letter("k")));
    }

    [Fact]
    public void A_press_from_an_earlier_show_does_not_click_in_the_next_one()
    {
        var controller = Shown(1);
        Down(controller, 500, 400, Letter("k"));
        controller.Hide(1);
        controller.Show(2);

        Assert.Equal(OskStep.Nothing, Up(controller, 500, 400, Letter("k")));
    }

    [Fact]
    public void A_click_works_without_any_move_before_it_and_does_not_need_the_base()
    {
        var controller = Shown();

        var step = Click(controller, 500, Letter("w"));

        Assert.Equal("w", step.Text);
    }

    [Fact]
    public void A_click_on_done_asks_to_close_on_the_release_and_not_on_the_press()
    {
        var controller = Shown();
        var done = Special(OskKeyKind.Done);

        var press = Down(controller, 500, 400, done);
        var release = Up(controller, 500, 400, done);

        Assert.Null(press.Close);
        Assert.Equal(OskCloseKey.Done, release.Close);
    }

    [Fact]
    public void A_click_on_delete_deletes_and_on_the_layer_key_switches_the_layer()
    {
        var controller = Shown();

        Assert.True(Click(controller, 500, Special(OskKeyKind.Delete)).Delete);
        Assert.True(Click(controller, 500, Special(OskKeyKind.Layer)).FocusChanged);
        Assert.Equal(OskLayer.Symbols, controller.View.Layer);
    }

    // ── Controller: the variants row ─────────────────────────────────────────

    private static OskPanelController WithVariantsOpen(string letter)
    {
        var controller = Shown();

        // Walk to the letter with the cursor, then open the row with long OK.
        Move(controller, 100, 100, Letter("q"));
        Move(controller, 200, 100, Letter(letter));
        controller.Deliver(1, Act(ActionKind.Ok, ActionPhase.Long), 1000);
        Assert.True(controller.View.VariantsOpen);
        return controller;
    }

    [Fact]
    public void With_the_row_open_a_move_over_a_variant_moves_the_focus_and_a_click_types_it()
    {
        var controller = WithVariantsOpen("z");
        var variants = controller.View.Variants;

        var move = Move(controller, 300, 100, variants[1]);
        var click = Click(controller, 300, variants[1]);

        Assert.True(move.FocusChanged);
        Assert.Equal("ż", click.Text);
        Assert.False(controller.View.VariantsOpen);
    }

    [Fact]
    public void With_the_row_open_a_move_over_other_keys_does_nothing_and_a_click_on_them_closes_the_row_without_typing()
    {
        var controller = WithVariantsOpen("a");
        var focus = controller.Focus;

        Assert.Equal(OskStep.Nothing, Move(controller, 300, 100, Letter("k")));
        Assert.Equal(focus, controller.Focus);

        var click = Click(controller, 300, Letter("k"));

        Assert.Null(click.Text);
        Assert.False(controller.View.VariantsOpen);
        Assert.Equal(Letter("a"), controller.Focus);
    }

    // ── Ticket 8.16 (AD-8, "Przytrzymanie w osk"): the hold of the left button is measured by the panel ──────────────

    private static OskDelivery Tick(OskPanelController controller, long nowMs) => controller.Tick(nowMs);

    private static OskPointerEvent Leave() => new(OskPointerKind.Leave, 0, 0, null, false);

    [Theory]
    [InlineData("a", "ą")]
    [InlineData("c", "ć")]
    [InlineData("e", "ę")]
    [InlineData("l", "ł")]
    [InlineData("n", "ń")]
    [InlineData("o", "ó")]
    [InlineData("s", "ś")]
    [InlineData("z", "ź")]
    public void A_button_held_past_the_threshold_on_a_letter_with_variants_opens_its_row_and_types_nothing(string letter, string firstVariant)
    {
        var controller = Shown();
        var key = Letter(letter);

        Down(controller, 100, 10, key, nowMs: 5000);
        Assert.Equal(5000 + LongPressMs, controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Tick(controller, 5000 + LongPressMs - 1).Step);

        var delivery = Tick(controller, 5000 + LongPressMs);

        Assert.True(delivery.Applied);
        Assert.True(delivery.FromHold);
        Assert.True(delivery.Step.FocusChanged);
        Assert.Null(delivery.Step.Text);
        Assert.False(delivery.Step.Delete);
        Assert.Null(delivery.Step.Close);
        Assert.True(controller.View.VariantsOpen);
        Assert.Equal(firstVariant, controller.Focus.Text);
        Assert.Null(controller.HoldDeadlineMs);

        // The release after the long click is no click, so nothing is typed and the row stays.
        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, key, nowMs: 5900));
        Assert.True(controller.View.VariantsOpen);
    }

    [Fact]
    public void The_release_that_finds_the_threshold_passed_before_the_timer_ran_is_the_long_click_and_not_a_click()
    {
        var controller = Shown();
        var key = Letter("a");

        Down(controller, 100, 10, key, nowMs: 0);
        var delivery = controller.Pointer(new OskPointerEvent(OskPointerKind.Up, 100, 10, key, false), LongPressMs + 30);

        Assert.True(delivery.FromHold);
        Assert.True(delivery.Step.FocusChanged);
        Assert.Null(delivery.Step.Text);
        Assert.True(controller.View.VariantsOpen);
        Assert.Null(controller.HoldDeadlineMs);

        // The timer comes late and finds nothing.
        Assert.Equal(OskStep.Nothing, Tick(controller, LongPressMs + 60).Step);
    }

    [Fact]
    public void A_release_before_the_threshold_is_still_the_click_of_ticket_8_6()
    {
        var controller = Shown();
        var key = Letter("a");

        Down(controller, 100, 10, key, nowMs: 0);
        var up = Up(controller, 100, 10, key, nowMs: LongPressMs - 1);

        Assert.Equal("a", up.Text);
        Assert.False(controller.View.VariantsOpen);
        Assert.Null(controller.HoldDeadlineMs);
    }

    [Fact]
    public void A_button_held_on_delete_deletes_one_character_at_the_threshold_and_one_every_interval_until_the_release()
    {
        var controller = Shown();
        var delete = Special(OskKeyKind.Delete);
        Move(controller, 10, 10, Letter("q"));

        Down(controller, 100, 10, delete, nowMs: 1000);
        var first = Tick(controller, 1000 + LongPressMs);

        Assert.True(first.FromHold);
        Assert.True(first.Step.Delete);
        Assert.True(first.Step.FocusChanged);
        Assert.Equal(delete, controller.Focus);
        Assert.Equal(1000 + LongPressMs + RepeatIntervalMs, controller.HoldDeadlineMs);

        for (var n = 1; n <= 3; n++)
        {
            Assert.Equal(OskStep.Nothing, Tick(controller, 1000 + LongPressMs + (n * RepeatIntervalMs) - 1).Step);
            var next = Tick(controller, 1000 + LongPressMs + (n * RepeatIntervalMs));
            Assert.True(next.FromHold);
            Assert.True(next.Step.Delete);
            Assert.False(next.Step.FocusChanged);
            Assert.Equal(1000 + LongPressMs + ((n + 1) * RepeatIntervalMs), controller.HoldDeadlineMs);
        }

        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, delete, nowMs: 2000));
        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Tick(controller, 2500).Step);
    }

    [Fact]
    public void A_late_tick_on_delete_takes_one_deletion_and_skips_the_terms_it_missed()
    {
        var controller = Shown();
        var delete = Special(OskKeyKind.Delete);

        Down(controller, 100, 10, delete, nowMs: 0);
        Assert.True(Tick(controller, LongPressMs + 400).Step.Delete);

        // The long click came 400 ms late (3.3 intervals): the next term is the first grid term after now, not the one that was missed.
        Assert.Equal(LongPressMs + (4 * RepeatIntervalMs), controller.HoldDeadlineMs);

        var late = Tick(controller, LongPressMs + (4 * RepeatIntervalMs) + 250);
        Assert.True(late.Step.Delete);
        Assert.Equal(LongPressMs + (7 * RepeatIntervalMs), controller.HoldDeadlineMs);
    }

    [Fact]
    public void The_series_on_delete_ends_at_the_max_hold_from_the_press_without_a_step()
    {
        var controller = Shown();
        var delete = Special(OskKeyKind.Delete);

        Down(controller, 100, 10, delete, nowMs: 0);
        Tick(controller, LongPressMs);

        Assert.Equal(OskStep.Nothing, Tick(controller, MediaStation.Core.Input.InputPolicy.MaxRepeatHoldMs).Step);
        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Tick(controller, MediaStation.Core.Input.InputPolicy.MaxRepeatHoldMs + RepeatIntervalMs).Step);
    }

    [Fact]
    public void Shaking_inside_the_key_does_not_end_the_hold_but_another_key_or_a_gap_does()
    {
        var controller = Shown();
        var delete = Special(OskKeyKind.Delete);

        Down(controller, 100, 10, delete, nowMs: 0);
        Move(controller, 103, 12, delete);
        Assert.True(Tick(controller, LongPressMs).Step.Delete);

        // Over a gap: the series ends.
        Move(controller, 140, 12, null);
        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Tick(controller, LongPressMs + RepeatIntervalMs).Step);
        Assert.Equal(OskStep.Nothing, Up(controller, 140, 12, null, nowMs: 2000));
    }

    [Fact]
    public void Moving_to_another_key_ends_the_series_and_the_release_there_is_no_click_after_the_long_click()
    {
        var controller = Shown();
        var delete = Special(OskKeyKind.Delete);
        var letter = Letter("m");

        Down(controller, 100, 10, delete, nowMs: 0);
        Tick(controller, LongPressMs);
        var moved = Move(controller, 200, 10, letter);

        Assert.True(moved.FocusChanged);
        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Tick(controller, LongPressMs + RepeatIntervalMs).Step);
        Assert.Equal(OskStep.Nothing, Up(controller, 200, 10, letter, nowMs: 1500));
    }

    [Fact]
    public void A_move_to_another_key_before_the_threshold_disarms_it_and_the_release_on_the_pressed_key_before_the_threshold_still_clicks()
    {
        var controller = Shown();
        var key = Letter("a");

        Down(controller, 100, 10, key, nowMs: 0);
        Move(controller, 200, 10, Letter("s"), nowMs: 100);
        Assert.Null(controller.HoldDeadlineMs);
        Move(controller, 100, 10, key, nowMs: 200);

        Assert.Equal("a", Up(controller, 100, 10, key, nowMs: LongPressMs - 1).Text);
        Assert.False(controller.View.VariantsOpen);
    }

    [Fact]
    public void Back_on_the_pressed_key_the_threshold_counts_from_the_press_and_the_hold_is_the_long_click()
    {
        var controller = Shown();
        var key = Letter("a");

        // A gyro that drifts over the gap and back while the button is down (review of 8.16).
        Down(controller, 100, 10, key, nowMs: 0);
        Move(controller, 140, 10, null, nowMs: 100);
        Move(controller, 100, 10, key, nowMs: 150);
        Assert.Equal(LongPressMs, controller.HoldDeadlineMs);

        var delivery = Tick(controller, LongPressMs);

        Assert.True(delivery.FromHold);
        Assert.True(controller.View.VariantsOpen);
        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, key, nowMs: LongPressMs + 300));
    }

    [Fact]
    public void Done_pressed_and_released_on_it_past_the_threshold_after_the_cursor_left_it_never_closes_the_keyboard()
    {
        var controller = Shown();
        var done = Special(OskKeyKind.Done);

        Down(controller, 100, 10, done, nowMs: 0);
        Move(controller, 140, 10, null, nowMs: 100);
        Assert.Equal(OskStep.Nothing, Tick(controller, LongPressMs).Step);

        // Back on "Gotowe" past the threshold: the hold is armed again for a term that already passed, and the release that beats the timer is the long click.
        Move(controller, 100, 10, done, nowMs: LongPressMs + 400);
        Assert.Equal(LongPressMs, controller.HoldDeadlineMs);
        var up = controller.Pointer(new OskPointerEvent(OskPointerKind.Up, 100, 10, done, false), LongPressMs + 450);

        Assert.True(up.FromHold);
        Assert.Null(up.Step.Close);
        Assert.Equal(done, controller.Focus);
        Assert.Null(controller.HoldDeadlineMs);
    }

    [Fact]
    public void Back_on_delete_after_its_series_ended_on_another_key_does_not_start_it_again()
    {
        var controller = Shown();
        var delete = Special(OskKeyKind.Delete);

        Down(controller, 100, 10, delete, nowMs: 0);
        Assert.True(Tick(controller, LongPressMs).Step.Delete);
        Move(controller, 140, 10, null, nowMs: LongPressMs + 10);
        Move(controller, 100, 10, delete, nowMs: LongPressMs + 20);

        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, delete, nowMs: LongPressMs + 500));
    }

    [Fact]
    public void A_release_on_delete_past_the_threshold_before_the_timer_ran_deletes_once_and_starts_no_series()
    {
        var controller = Shown();
        var delete = Special(OskKeyKind.Delete);

        Down(controller, 100, 10, delete, nowMs: 0);
        var up = controller.Pointer(new OskPointerEvent(OskPointerKind.Up, 100, 10, delete, false), LongPressMs + 30);

        Assert.True(up.FromHold);
        Assert.True(up.Step.Delete);
        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Tick(controller, LongPressMs + RepeatIntervalMs + 30).Step);
    }

    [Fact]
    public void The_series_on_delete_ends_without_a_step_when_the_remote_switches_the_layer_under_the_held_key()
    {
        var controller = Shown();
        var delete = Special(OskKeyKind.Delete);

        Down(controller, 100, 10, delete, nowMs: 0);
        Assert.True(Tick(controller, LongPressMs).Step.Delete);

        // The remote walks to "123" and presses OK while the button is still held on "Usuń".
        controller.Deliver(1, Act(ActionKind.Down), 1000);
        for (var i = 0; i < 6 && controller.Focus.Kind != OskKeyKind.Layer; i++)
        {
            controller.Deliver(1, Act(ActionKind.Left), 1000);
        }

        Assert.Equal(OskKeyKind.Layer, controller.Focus.Kind);
        controller.Deliver(1, Act(ActionKind.Ok), 1000);
        Assert.Equal(OskLayer.Symbols, controller.View.Layer);

        Assert.Equal(OskStep.Nothing, Tick(controller, LongPressMs + RepeatIntervalMs).Step);
        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, delete, nowMs: LongPressMs + 500));
    }

    [Fact]
    public void The_cursor_leaving_the_window_ends_the_hold_and_cancels_the_click()
    {
        var controller = Shown();
        var delete = Special(OskKeyKind.Delete);

        Down(controller, 100, 10, delete, nowMs: 0);
        var leave = controller.Pointer(Leave(), 100);

        Assert.Equal(OskStep.Nothing, leave.Step);
        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Tick(controller, LongPressMs + 50).Step);
        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, delete, nowMs: LongPressMs + 60));
    }

    // ── Ticket 11.16 (DW-246): a move with the button up ends the press ──────────────────────────────────────────────

    [Fact]
    public void A_release_over_the_key_after_the_cursor_left_with_the_button_released_is_no_click()
    {
        var controller = Shown();
        var key = Letter("k");

        Down(controller, 100, 10, key, nowMs: 0);

        // The button went up outside the window (no Up and no MouseLeave reached it); the next move over the window says it is up.
        Assert.Equal(OskStep.Nothing, Move(controller, 100, 10, key, nowMs: 50, leftDown: false));
        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, key, nowMs: 60));
    }

    [Fact]
    public void A_click_with_a_move_over_the_key_while_the_button_is_down_still_clicks()
    {
        var controller = Shown();
        var key = Letter("k");

        Down(controller, 100, 10, key, nowMs: 0);
        Move(controller, 102, 10, key, nowMs: 20, leftDown: true);
        var up = Up(controller, 102, 10, key, nowMs: 40);

        Assert.Equal("k", up.Text);
    }

    [Fact]
    public void After_a_long_click_a_move_with_the_button_released_clears_the_state_and_the_next_click_on_another_key_clicks()
    {
        var controller = Shown();
        var first = Special(OskKeyKind.Space);
        var second = Letter("k");

        Down(controller, 50, 10, first, nowMs: 0);
        Tick(controller, LongPressMs);
        Move(controller, 80, 10, second, nowMs: LongPressMs + 20, leftDown: false);
        Down(controller, 80, 10, second, nowMs: LongPressMs + 40);
        var up = Up(controller, 80, 10, second, nowMs: LongPressMs + 60);

        Assert.Equal("k", up.Text);
    }

    [Fact]
    public void A_move_with_the_button_released_and_nothing_pressed_changes_nothing_else()
    {
        var controller = Shown();
        var key = Letter("w");

        Move(controller, 10, 10, key);
        var step = Move(controller, 30, 10, key, leftDown: false);

        // The focus still follows the cursor on a plain move, as before.
        Assert.True(step.FocusChanged);
        Assert.Equal(key, controller.Focus);
    }

    [Fact]
    public void Done_held_past_the_threshold_only_takes_the_focus_and_the_release_never_closes_the_keyboard()
    {
        var controller = Shown();
        var done = Special(OskKeyKind.Done);

        Down(controller, 100, 10, done, nowMs: 0);
        var step = Tick(controller, LongPressMs);

        Assert.True(step.FromHold);
        Assert.True(step.Step.FocusChanged);
        Assert.Null(step.Step.Close);
        Assert.Null(step.Step.Text);
        Assert.False(step.Step.Delete);
        Assert.Equal(done, controller.Focus);
        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, done, nowMs: LongPressMs + 400));
    }

    [Theory]
    [InlineData(OskKeyKind.Space)]
    [InlineData(OskKeyKind.Layer)]
    public void A_button_held_on_space_or_the_layer_key_only_takes_the_focus_and_the_release_does_nothing(OskKeyKind kind)
    {
        var controller = Shown();
        var key = Special(kind);

        Down(controller, 100, 10, key, nowMs: 0);
        var step = Tick(controller, LongPressMs);

        Assert.True(step.Step.FocusChanged);
        Assert.Null(step.Step.Text);
        Assert.Equal(OskLayer.Letters, controller.View.Layer);
        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, key, nowMs: LongPressMs + 300));
        Assert.Equal(OskLayer.Letters, controller.View.Layer);
    }

    [Fact]
    public void A_button_held_on_a_letter_without_variants_only_takes_the_focus()
    {
        var controller = Shown();
        var key = Letter("k");

        Down(controller, 100, 10, key, nowMs: 0);
        var step = Tick(controller, LongPressMs);

        Assert.True(step.Step.FocusChanged);
        Assert.Null(step.Step.Text);
        Assert.False(controller.View.VariantsOpen);
        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, key, nowMs: LongPressMs + 300));
    }

    [Fact]
    public void A_button_held_on_a_key_of_the_variants_row_does_nothing_and_the_release_is_no_click()
    {
        var controller = Shown();
        Down(controller, 100, 10, Letter("a"), nowMs: 0);
        Tick(controller, LongPressMs);
        Up(controller, 100, 10, Letter("a"), nowMs: LongPressMs + 10);
        var variant = controller.View.Variants[0];

        Down(controller, 100, 10, variant, nowMs: 2000);
        var step = Tick(controller, 2000 + LongPressMs);

        Assert.Equal(OskStep.Nothing, step.Step);
        Assert.Null(step.Step.Text);
        Assert.Equal(OskStep.Nothing, Up(controller, 100, 10, variant, nowMs: 2000 + LongPressMs + 100));
        Assert.True(controller.View.VariantsOpen);
    }

    [Fact]
    public void A_press_on_a_key_the_panel_cannot_take_arms_nothing_and_the_release_closes_the_row()
    {
        var controller = WithVariantsOpenForHold("a");

        Down(controller, 100, 10, Letter("k"), nowMs: 0);

        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Tick(controller, LongPressMs + 100).Step);
        var up = Up(controller, 100, 10, Letter("k"), nowMs: LongPressMs + 200);
        Assert.Null(up.Text);
        Assert.False(controller.View.VariantsOpen);
    }

    private static OskPanelController WithVariantsOpenForHold(string letter)
    {
        var controller = Shown();
        controller.Deliver(1, Act(ActionKind.Right), 1000);
        Move(controller, 100, 100, Letter("q"));
        Move(controller, 200, 100, Letter(letter));
        controller.Deliver(1, Act(ActionKind.Ok, ActionPhase.Long), 1000);
        Assert.True(controller.View.VariantsOpen);
        return controller;
    }

    [Fact]
    public void Hide_and_show_clear_the_hold()
    {
        var controller = Shown();
        Down(controller, 100, 10, Special(OskKeyKind.Delete), nowMs: 0);
        Tick(controller, LongPressMs);
        Assert.NotNull(controller.HoldDeadlineMs);

        Assert.True(controller.Hide(1));
        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskDropReasons.Closed, Tick(controller, LongPressMs + RepeatIntervalMs).DropReason);

        controller.Show(2);
        Down(controller, 100, 10, Special(OskKeyKind.Delete), nowMs: 5000);
        Assert.NotNull(controller.HoldDeadlineMs);
        controller.Show(3);
        Assert.Null(controller.HoldDeadlineMs);
        Assert.Equal(OskStep.Nothing, Tick(controller, 5000 + LongPressMs).Step);
    }

    [Fact]
    public void A_long_click_on_delete_does_not_start_the_series_of_OK_repeats()
    {
        var controller = Shown();
        var delete = Special(OskKeyKind.Delete);

        Down(controller, 100, 10, delete, nowMs: 0);
        Tick(controller, LongPressMs);

        // The series of the mouse is the controller's; an OK repeat on the same focus deletes nothing (the model has no OK series).
        Assert.Equal(OskStep.Nothing, controller.Deliver(1, Act(ActionKind.Ok, ActionPhase.Repeat), 1000).Step);
    }

    [Fact]
    public void The_panel_takes_the_thresholds_it_is_given_and_none_that_are_not_positive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OskPanelController(0, 120));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OskPanelController(600, 0));

        var controller = new OskPanelController(300, 50);
        controller.Show(1);
        Down(controller, 100, 10, Special(OskKeyKind.Delete), nowMs: 0);
        Assert.Equal(300, controller.HoldDeadlineMs);
        Assert.True(Tick(controller, 300).Step.Delete);
        Assert.Equal(350, controller.HoldDeadlineMs);
    }
}
