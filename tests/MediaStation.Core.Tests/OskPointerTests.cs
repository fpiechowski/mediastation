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
    private static Action Act(ActionKind kind, ActionPhase phase = ActionPhase.Press) => new(kind, phase, ActionSource.Remote, 1000);

    private static OskKey Letter(string letter) =>
        OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Letter && key.Text == letter);

    private static OskKey Special(OskKeyKind kind, OskLayer layer = OskLayer.Letters) =>
        OskPanelModel.RowsOf(layer).SelectMany(row => row).Single(key => key.Kind == kind);

    private static OskKey Symbol(string text) =>
        OskPanelModel.SymbolLayerRows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Symbol && key.Text == text);

    private static OskPanelController Shown(long showId = 1)
    {
        var controller = new OskPanelController();
        controller.Show(showId);
        return controller;
    }

    private static OskStep Move(OskPanelController controller, int x, int y, OskKey? key) =>
        controller.Pointer(new OskPointerEvent(OskPointerKind.Move, x, y, key)).Step;

    private static OskStep Down(OskPanelController controller, int x, int y, OskKey? key) =>
        controller.Pointer(new OskPointerEvent(OskPointerKind.Down, x, y, key)).Step;

    private static OskStep Up(OskPanelController controller, int x, int y, OskKey? key) =>
        controller.Pointer(new OskPointerEvent(OskPointerKind.Up, x, y, key)).Step;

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
        var controller = new OskPanelController();

        var delivery = controller.Pointer(new OskPointerEvent(OskPointerKind.Move, 1, 1, Letter("k")));

        Assert.False(delivery.Applied);
        Assert.Equal(OskDropReasons.Closed, delivery.DropReason);
        Assert.Equal(OskStep.Nothing, Click(controller, 5, Letter("k")));

        controller.Show(1);
        controller.Hide(1);
        Assert.False(controller.Pointer(new OskPointerEvent(OskPointerKind.Up, 1, 1, Letter("k"))).Applied);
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
}
