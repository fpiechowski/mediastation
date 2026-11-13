using MediaStation.App.Shell;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.4 (AD-9, AD-16): the panel model (layout and key focus, no WPF type), the rule of which Actions the panel takes (<see cref="OskPanelController"/>)
/// and the shared freshness rule (<see cref="ActionAge"/>).
/// </summary>
public class OskPanelTests
{
    private static Action Act(ActionKind kind, ActionPhase phase = ActionPhase.Press, long ts = 1000) => new(kind, phase, ActionSource.Remote, ts);

    private static string Label(OskKey key) => key.Kind == OskKeyKind.Done ? "done" : key.Text!;

    private static string[] Rows() => OskPanelModel.Rows.Select(row => string.Concat(row.Select(key => key.Kind == OskKeyKind.Done ? "[done]" : key.Text))).ToArray();

    // ── Layout ───────────────────────────────────────────────────────────────

    [Fact]
    public void Layout_is_qwerty_in_three_rows_and_done_alone_in_the_fourth()
    {
        Assert.Equal(["qwertyuiop", "asdfghjkl", "zxcvbnm", "[done]"], Rows());
    }

    [Fact]
    public void Rows_are_centered_so_a_shorter_row_is_offset_by_half_a_key_pitch()
    {
        var first = OskPanelModel.Rows[0];
        var second = OskPanelModel.Rows[1];

        Assert.Equal(-first[^1].CenterX, first[0].CenterX, 6);
        Assert.Equal(-second[^1].CenterX, second[0].CenterX, 6);
        Assert.Equal((OskPanelModel.KeyWidth + OskPanelModel.KeyGap) / 2, second[0].CenterX - first[0].CenterX, 6);
        Assert.Equal(0, OskPanelModel.Rows[3][0].CenterX);
    }

    // ── Focus ────────────────────────────────────────────────────────────────

    [Fact]
    public void Focus_starts_on_q_and_a_reset_brings_it_back()
    {
        var model = new OskPanelModel();
        Assert.Equal("q", model.Focus.Text);

        model.Apply(Act(ActionKind.Right));
        model.Apply(Act(ActionKind.Down));
        model.Reset();

        Assert.Equal("q", model.Focus.Text);
    }

    [Theory]
    [InlineData(ActionPhase.Press)]
    [InlineData(ActionPhase.Repeat)]
    public void Horizontal_arrows_move_along_the_row_in_press_and_repeat(ActionPhase phase)
    {
        var model = new OskPanelModel();

        var right = model.Apply(Act(ActionKind.Right, phase));
        var left = model.Apply(Act(ActionKind.Left, phase));

        Assert.True(right.FocusChanged);
        Assert.True(left.FocusChanged);
        Assert.Equal("q", model.Focus.Text);
        model.Apply(Act(ActionKind.Right, phase));
        Assert.Equal("w", model.Focus.Text);
    }

    [Fact]
    public void Focus_stays_at_every_edge_and_reports_no_change()
    {
        var model = new OskPanelModel();

        Assert.False(model.Apply(Act(ActionKind.Left)).FocusChanged);
        Assert.False(model.Apply(Act(ActionKind.Up)).FocusChanged);
        Assert.Equal("q", model.Focus.Text);

        for (var i = 0; i < 20; i++)
        {
            model.Apply(Act(ActionKind.Right));
        }

        Assert.Equal("p", model.Focus.Text);
        Assert.False(model.Apply(Act(ActionKind.Right)).FocusChanged);

        for (var i = 0; i < 5; i++)
        {
            model.Apply(Act(ActionKind.Down));
        }

        Assert.Equal(OskKeyKind.Done, model.Focus.Kind);
        Assert.False(model.Apply(Act(ActionKind.Down)).FocusChanged);
        Assert.False(model.Apply(Act(ActionKind.Left)).FocusChanged);
        Assert.False(model.Apply(Act(ActionKind.Right)).FocusChanged);
    }

    [Fact]
    public void Down_moves_to_the_key_nearest_the_column_and_up_returns_to_where_the_focus_came_from()
    {
        var model = new OskPanelModel();

        // q is the far left of the first row: below it the nearest keys are a (row 2) and z (row 3).
        model.Apply(Act(ActionKind.Down));
        Assert.Equal("a", model.Focus.Text);
        model.Apply(Act(ActionKind.Down));
        Assert.Equal("z", model.Focus.Text);
        model.Apply(Act(ActionKind.Down));
        Assert.Equal(OskKeyKind.Done, model.Focus.Kind);

        // The way back keeps the column the focus came from, not the center of "Gotowe".
        model.Apply(Act(ActionKind.Up));
        Assert.Equal("z", model.Focus.Text);
        model.Apply(Act(ActionKind.Up));
        Assert.Equal("a", model.Focus.Text);
        model.Apply(Act(ActionKind.Up));
        Assert.Equal("q", model.Focus.Text);
    }

    /// <summary>A shorter row is offset by half a key pitch, so a key sits exactly between two below it; a tie goes to the left one.</summary>
    [Fact]
    public void A_horizontal_move_resets_the_column_the_vertical_moves_keep_and_ties_go_left()
    {
        var model = new OskPanelModel();
        for (var i = 0; i < 4; i++)
        {
            model.Apply(Act(ActionKind.Right));
        }

        Assert.Equal("t", model.Focus.Text);
        model.Apply(Act(ActionKind.Down));
        Assert.Equal("f", model.Focus.Text);
        model.Apply(Act(ActionKind.Down));
        Assert.Equal("c", model.Focus.Text);

        // After a horizontal move the column is the new key's: v, and the way up lands on g, right above it.
        model.Apply(Act(ActionKind.Right));
        Assert.Equal("v", model.Focus.Text);
        model.Apply(Act(ActionKind.Up));
        Assert.Equal("g", model.Focus.Text);
    }

    // ── OK and Back ──────────────────────────────────────────────────────────

    [Fact]
    public void Ok_press_on_a_letter_types_it_and_leaves_the_focus()
    {
        var model = new OskPanelModel();
        model.Apply(Act(ActionKind.Right));

        var step = model.Apply(Act(ActionKind.Ok));

        Assert.Equal("w", step.Text);
        Assert.Null(step.Close);
        Assert.False(step.FocusChanged);
        Assert.Equal("w", model.Focus.Text);
    }

    [Fact]
    public void Ok_press_on_done_asks_to_close_with_done_and_types_nothing()
    {
        var model = new OskPanelModel();
        for (var i = 0; i < 3; i++)
        {
            model.Apply(Act(ActionKind.Down));
        }

        var step = model.Apply(Act(ActionKind.Ok));

        Assert.Equal(OskCloseKey.Done, step.Close);
        Assert.Null(step.Text);
    }

    [Fact]
    public void Back_asks_to_close_with_back_and_types_nothing()
    {
        var step = new OskPanelModel().Apply(Act(ActionKind.Back));

        Assert.Equal(OskCloseKey.Back, step.Close);
        Assert.Null(step.Text);
    }

    [Theory]
    [InlineData(ActionKind.Ok, ActionPhase.Long)]
    [InlineData(ActionKind.Ok, ActionPhase.Repeat)]
    [InlineData(ActionKind.Back, ActionPhase.Long)]
    [InlineData(ActionKind.Up, ActionPhase.Long)]
    [InlineData(ActionKind.Home, ActionPhase.Press)]
    [InlineData(ActionKind.Keyboard, ActionPhase.Press)]
    public void Everything_else_does_nothing_here(ActionKind kind, ActionPhase phase)
    {
        var model = new OskPanelModel();

        var step = model.Apply(Act(kind, phase));

        Assert.Equal(OskStep.Nothing, step);
        Assert.Equal("q", model.Focus.Text);
    }

    // ── Controller: which Actions the panel takes ────────────────────────────

    [Fact]
    public void A_closed_panel_takes_nothing()
    {
        var panel = new OskPanelController();

        var delivery = panel.Deliver(1, Act(ActionKind.Ok), nowMs: 1000);

        Assert.False(delivery.Applied);
        Assert.Equal(OskDropReasons.Closed, delivery.DropReason);
    }

    [Fact]
    public void An_action_of_another_show_id_is_dropped_and_types_nothing()
    {
        var panel = new OskPanelController();
        panel.Show(2);

        var delivery = panel.Deliver(1, Act(ActionKind.Ok), nowMs: 1000);

        Assert.False(delivery.Applied);
        Assert.Equal(OskDropReasons.StaleShowId, delivery.DropReason);
        Assert.Null(delivery.Step.Text);
    }

    [Fact]
    public void An_action_older_than_the_bridge_threshold_is_dropped_and_one_at_the_threshold_is_not()
    {
        var panel = new OskPanelController();
        panel.Show(1);

        var late = panel.Deliver(1, Act(ActionKind.Ok, ts: 1000), nowMs: 1000 + ActionAge.MaxMs + 1);
        var edge = panel.Deliver(1, Act(ActionKind.Ok, ts: 1000), nowMs: 1000 + ActionAge.MaxMs);

        Assert.Equal(OskDropReasons.Stale, late.DropReason);
        Assert.Null(late.Step.Text);
        Assert.True(edge.Applied);
        Assert.Equal("q", edge.Step.Text);
    }

    [Fact]
    public void After_hide_nothing_is_typed_and_a_late_hide_of_an_older_show_leaves_the_new_one_open()
    {
        var panel = new OskPanelController();
        panel.Show(1);
        Assert.True(panel.Hide(1));
        Assert.Equal(OskDropReasons.Closed, panel.Deliver(1, Act(ActionKind.Ok), nowMs: 1000).DropReason);

        panel.Show(2);
        Assert.False(panel.Hide(1));
        Assert.Equal(2, panel.ShowId);
        Assert.Equal("q", panel.Deliver(2, Act(ActionKind.Ok), nowMs: 1000).Step.Text);
    }

    [Fact]
    public void Every_show_puts_the_focus_back_on_q()
    {
        var panel = new OskPanelController();
        panel.Show(1);
        panel.Deliver(1, Act(ActionKind.Right), nowMs: 1000);
        panel.Deliver(1, Act(ActionKind.Down), nowMs: 1000);
        Assert.NotEqual("q", Label(panel.Focus));

        panel.Show(2);

        Assert.Equal("q", Label(panel.Focus));
    }

    // ── ActionAge ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(2000, 1000, false)]
    [InlineData(2001, 1000, true)]
    [InlineData(1000, 1000, false)]
    [InlineData(1000, 1500, false)]
    public void Age_is_stale_only_beyond_the_threshold_and_never_for_the_future(long now, long ts, bool stale)
    {
        Assert.Equal(stale, ActionAge.IsStale(now, ts));
    }

    [Fact]
    public void Age_survives_the_wrap_of_the_32_bit_counter()
    {
        // TsMono comes from a 32-bit counter, the host clock from a 64-bit one: the difference is taken modulo 2^32.
        const long wrap = 1L << 32;

        Assert.False(ActionAge.IsStale(wrap + 100, wrap - 50));
        Assert.True(ActionAge.IsStale(wrap + 2000, wrap - 50));
        Assert.False(ActionAge.IsStale(5, wrap + 7));
    }

    [Fact]
    public void The_shell_outbox_uses_the_same_threshold()
    {
        Assert.Equal(ActionAge.MaxMs, ShellOutbox.MaxActionAgeMs);
    }
}
