using MediaStation.App.Shell;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>
/// Tickets 8.4 and 8.5 (AD-9, AD-16): the panel model (layout, the "123" layer, the variants row and key focus, no WPF type), the rule of which Actions the panel
/// takes (<see cref="OskPanelController"/>) and the shared freshness rule (<see cref="ActionAge"/>).
/// </summary>
public class OskPanelTests
{
    // The thresholds of the shipped input.json (timing.longPressMs, timing.repeatIntervalMs); the panel rules take them from the caller.
    private const int LongPressMs = 600;
    private const int RepeatIntervalMs = 120;

    private static Action Act(ActionKind kind, ActionPhase phase = ActionPhase.Press, long ts = 1000) => new(kind, phase, ActionSource.Remote, ts);

    private static string Label(OskKey key) => key.Kind switch
    {
        OskKeyKind.Done => "[done]",
        OskKeyKind.Delete => "[delete]",
        OskKeyKind.Space => "[space]",
        OskKeyKind.Layer => "[layer]",
        _ => key.Text!,
    };

    private static string[] RowsOf(OskLayer layer) => OskPanelModel.RowsOf(layer).Select(row => string.Concat(row.Select(Label))).ToArray();

    /// <summary>From the first letter to "Gotowe": three rows down land on "123", the nearest key, and two keys to the right are "Spacja" and "Gotowe".</summary>
    private static readonly ActionKind[] DoneWalk = [ActionKind.Down, ActionKind.Down, ActionKind.Down, ActionKind.Right, ActionKind.Right];

    private static OskStep Feed(OskPanelModel model, params ActionKind[] keys)
    {
        var last = OskStep.Nothing;
        foreach (var key in keys)
        {
            last = model.Apply(Act(key));
        }

        return last;
    }

    /// <summary>A fresh model with the focus moved, with arrows only, to the key of the letters layer that <paramref name="match"/> picks.</summary>
    private static OskPanelModel FocusOn(Func<OskKey, bool> match)
    {
        var target = OskPanelModel.Rows.SelectMany(row => row).Single(match);
        var model = new OskPanelModel();
        for (var row = 0; row < target.Row; row++)
        {
            model.Apply(Act(ActionKind.Down));
        }

        for (var guard = 0; guard < 20 && model.Focus != target; guard++)
        {
            model.Apply(Act(model.Focus.CenterX < target.CenterX ? ActionKind.Right : ActionKind.Left));
        }

        Assert.Equal(target, model.Focus);
        return model;
    }

    private static OskPanelModel FocusOnLetter(string letter) => FocusOn(key => key.Kind == OskKeyKind.Letter && key.Text == letter);

    // ── The name row of a field of the Shell (ticket 1.7) ────────────────────

    /// <summary>A panel over a name field with <paramref name="length"/> characters.</summary>
    private static OskPanelModel Named(int length = 0, int limit = 20)
    {
        var model = new OskPanelModel();
        model.Reset(OskExtraRow.Name, length, limit);
        return model;
    }

    private static string? Typed(OskPanelModel model) => model.Apply(Act(ActionKind.Ok)).Text;

    // Ticket 2.2 (E02-REQ-01-H): the signs of an address, with the endings of the language, in both layers; no "Aa" and no length.
    [Theory]
    [InlineData(SettingsLanguage.Pl, ".pl", ".com")]
    [InlineData(SettingsLanguage.En, ".com", ".net")]
    public void The_address_row_has_nine_signs_with_the_endings_of_the_language(SettingsLanguage language, string first, string second)
    {
        foreach (var layer in new[] { OskLayer.Letters, OskLayer.Symbols })
        {
            var row = OskPanelModel.ExtraRowOf(OskExtraRow.Address, layer, language);
            Assert.Equal([".", "/", "-", ":", "?", "=", "&", first, second], row.Select(key => key.Text));
            Assert.All(row, key => Assert.Equal((OskKeyKind.Symbol, layer, OskPanelModel.ExtraRowIndex), (key.Kind, key.Layer, key.Row)));
        }

        var model = new OskPanelModel();
        model.Reset(OskExtraRow.Address, limit: 2048, language: language);
        Assert.False(model.View.Caps);
        Assert.Equal("q", model.Apply(Act(ActionKind.Ok)).Text);
        Feed(model, ActionKind.Up);
        Assert.Equal(OskPanelModel.ExtraRowIndex, model.Focus.Row);
        for (var i = 0; i < 9; i++)
        {
            Feed(model, ActionKind.Right);
        }

        Assert.Equal(second, model.Apply(Act(ActionKind.Ok)).Text);
    }

    [Fact]
    public void The_name_row_stands_above_the_letters_of_both_layers_and_Up_from_the_first_letter_reaches_Aa()
    {
        var model = Named();

        foreach (var layer in new[] { OskLayer.Letters, OskLayer.Symbols })
        {
            var row = OskPanelModel.ExtraRowOf(OskExtraRow.Name, layer);
            Assert.Equal([null, "-", ".", "'"], row.Select(key => key.Text));
            Assert.Equal(OskKeyKind.Case, row[0].Kind);
            Assert.All(row, key => Assert.Equal((layer, OskPanelModel.ExtraRowIndex), (key.Layer, key.Row)));
        }

        Assert.Empty(OskPanelModel.ExtraRowOf(OskExtraRow.None, OskLayer.Letters));
        Feed(model, ActionKind.Up);
        Assert.Equal(OskKeyKind.Case, model.Focus.Kind);
        Feed(model, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right);
        Assert.Equal("'", model.Focus.Text);
        Feed(model, ActionKind.Down);
        Assert.Equal(0, model.Focus.Row);
        Assert.Equal(OskExtraRow.Name, model.View.ExtraRow);

        var without = new OskPanelModel();
        Assert.Equal(OskStep.Nothing, without.Apply(Act(ActionKind.Up)));
    }

    [Fact]
    public void Aa_is_on_in_an_empty_field_and_the_next_letter_is_a_capital()
    {
        var model = Named();

        Assert.True(model.View.Caps);
        Assert.Equal("Q", Typed(model));
        Assert.False(model.View.Caps);
        Assert.Equal("q", Typed(model));
        Assert.False(Named(length: 3).View.Caps);
    }

    [Fact]
    public void OK_on_Aa_turns_the_capital_on_and_off()
    {
        var model = Named(length: 3);
        Feed(model, ActionKind.Up);

        Assert.True(model.Apply(Act(ActionKind.Ok)).FocusChanged);
        Assert.True(model.View.Caps);
        model.Apply(Act(ActionKind.Ok));
        Assert.False(model.View.Caps);
    }

    [Fact]
    public void A_space_and_a_delete_to_an_empty_field_turn_Aa_on_and_a_sign_leaves_it()
    {
        var space = Named(length: 3);
        Feed(space, ActionKind.Down, ActionKind.Down, ActionKind.Down, ActionKind.Right);
        Assert.Equal(" ", Typed(space));
        Assert.True(space.View.Caps);

        var emptied = Named(length: 1);
        Feed(emptied, ActionKind.Down, ActionKind.Down);
        Feed(emptied, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right);
        Assert.Equal(OskKeyKind.Delete, emptied.Focus.Kind);
        Assert.True(emptied.Apply(Act(ActionKind.Ok)).Delete);
        Assert.True(emptied.View.Caps);

        var sign = Named();
        Feed(sign, ActionKind.Up, ActionKind.Right);
        Assert.Equal("-", Typed(sign));
        Assert.True(sign.View.Caps);
    }

    [Fact]
    public void A_variant_is_a_capital_while_Aa_is_on_and_the_variants_row_takes_the_place_of_the_name_row()
    {
        var model = Named();
        Feed(model, ActionKind.Down);
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));

        Assert.True(model.View.VariantsOpen);
        Assert.False(model.CanPoint(OskPanelModel.ExtraRowOf(OskExtraRow.Name, OskLayer.Letters)[0]));
        Assert.Equal("Ą", Typed(model));
        Assert.False(model.View.Caps);
        Assert.Equal(OskExtraRow.Name, model.View.ExtraRow);
    }

    [Fact]
    public void A_click_on_a_key_of_the_name_row_acts_as_OK()
    {
        var model = Named(length: 3);
        var row = OskPanelModel.ExtraRowOf(OskExtraRow.Name, OskLayer.Letters);

        Assert.True(model.CanPoint(row[1]));
        Assert.Equal("-", model.Click(row[1]).Text);
        Assert.False(model.CanPoint(OskPanelModel.ExtraRowOf(OskExtraRow.Name, OskLayer.Symbols)[1]));
    }

    [Fact]
    public void A_click_types_a_capital_toggles_Aa_and_a_click_on_delete_to_an_empty_field_turns_it_on()
    {
        var model = Named();
        var q = OskPanelModel.Rows[0][0];
        var aa = OskPanelModel.ExtraRowOf(OskExtraRow.Name, OskLayer.Letters)[0];
        var delete = OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Delete);

        Assert.Equal("Q", model.Click(q).Text);
        Assert.False(model.View.Caps);
        model.Click(aa);
        Assert.True(model.View.Caps);
        model.Click(aa);
        Assert.True(model.Click(delete).Delete);
        Assert.True(model.View.Caps);

        var held = Named(length: 1);
        Assert.True(held.LongClick(delete).Delete);
        Assert.True(held.View.Caps);
    }

    [Fact]
    public void The_count_stops_at_the_limit_of_the_field_so_one_delete_empties_a_full_field()
    {
        var model = Named(length: 1, limit: 1);
        model.Click(OskPanelModel.Rows[0][0]);

        model.Click(OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Delete));

        Assert.True(model.View.Caps);
    }

    [Fact]
    public void A_physical_keyboard_puts_the_focus_on_done_and_the_panel_stops_counting()
    {
        var model = Named(length: 1);

        Assert.True(model.FocusDone().FocusChanged);
        Assert.Equal(OskKeyKind.Done, model.Focus.Kind);
        Assert.False(model.View.Caps);
        // From "done", Up reaches "delete": the field of one character is empty now, and the panel does not know it.
        Feed(model, ActionKind.Up);
        Assert.True(model.Apply(Act(ActionKind.Ok)).Delete);
        Assert.False(model.View.Caps);
    }

    // ── Layout ───────────────────────────────────────────────────────────────

    [Fact]
    public void The_letters_layer_is_qwerty_with_delete_in_the_third_row_and_123_space_and_done_in_the_fourth()
    {
        Assert.Equal(["qwertyuiop", "asdfghjkl", "zxcvbnm[delete]", "[layer][space][done]"], RowsOf(OskLayer.Letters));
    }

    [Fact]
    public void The_123_layer_has_digits_symbols_delete_alone_and_abc_space_and_done_so_both_layers_have_four_rows()
    {
        Assert.Equal(["1234567890", "@._-", "[delete]", "[layer][space][done]"], RowsOf(OskLayer.Symbols));
        Assert.Equal(OskPanelModel.RowsOf(OskLayer.Letters).Count, OskPanelModel.RowsOf(OskLayer.Symbols).Count);
        Assert.Same(OskPanelModel.Rows, OskPanelModel.RowsOf(OskLayer.Letters));
        Assert.All(OskPanelModel.SymbolLayerRows.SelectMany(row => row).Where(key => key.Kind == OskKeyKind.Symbol), key => Assert.Equal(OskLayer.Symbols, key.Layer));
    }

    [Fact]
    public void Every_key_knows_its_place_and_layer_and_has_the_width_of_its_kind()
    {
        foreach (var layer in new[] { OskLayer.Letters, OskLayer.Symbols })
        {
            var rows = OskPanelModel.RowsOf(layer);
            for (var r = 0; r < rows.Count; r++)
            {
                for (var c = 0; c < rows[r].Count; c++)
                {
                    var key = rows[r][c];
                    Assert.Equal((r, c, layer), (key.Row, key.Column, key.Layer));
                }
            }
        }

        var widths = OskPanelModel.Rows.SelectMany(row => row).GroupBy(key => key.Kind).ToDictionary(group => group.Key, group => group.Select(key => key.Width).Distinct().Single());
        Assert.Equal(OskPanelModel.KeyWidth, widths[OskKeyKind.Letter]);
        Assert.Equal(200, widths[OskKeyKind.Delete]);
        Assert.Equal(200, widths[OskKeyKind.Layer]);
        Assert.Equal(904, widths[OskKeyKind.Space]);
        Assert.Equal(260, widths[OskKeyKind.Done]);
    }

    [Theory]
    [InlineData(OskLayer.Letters)]
    [InlineData(OskLayer.Symbols)]
    public void Rows_are_centered_and_each_key_is_one_gap_from_the_next(OskLayer layer)
    {
        foreach (var row in OskPanelModel.RowsOf(layer))
        {
            var left = row[0].CenterX - (row[0].Width / 2);
            var right = row[^1].CenterX + (row[^1].Width / 2);
            Assert.Equal(-right, left, 6);
            for (var c = 1; c < row.Count; c++)
            {
                Assert.Equal(OskPanelModel.KeyGap, (row[c].CenterX - (row[c].Width / 2)) - (row[c - 1].CenterX + (row[c - 1].Width / 2)), 6);
            }
        }
    }

    [Fact]
    public void A_shorter_letter_row_is_offset_by_half_a_key_pitch()
    {
        var first = OskPanelModel.Rows[0];
        var second = OskPanelModel.Rows[1];

        Assert.Equal((OskPanelModel.KeyWidth + OskPanelModel.KeyGap) / 2, second[0].CenterX - first[0].CenterX, 6);
    }

    [Fact]
    public void The_layer_key_is_in_the_same_place_in_both_layers_so_the_focus_stays_under_the_thumb()
    {
        var letters = OskPanelModel.RowsOf(OskLayer.Letters)[^1][0];
        var symbols = OskPanelModel.RowsOf(OskLayer.Symbols)[^1][0];

        Assert.Equal((letters.Row, letters.Column, letters.CenterX), (symbols.Row, symbols.Column, symbols.CenterX));
        Assert.Equal(OskKeyKind.Layer, letters.Kind);
        Assert.Equal(OskKeyKind.Layer, symbols.Kind);
    }

    [Fact]
    public void Only_a_c_e_l_n_o_s_z_have_the_variants_mark()
    {
        var withVariants = OskPanelModel.Rows.SelectMany(row => row).Where(key => key.HasVariants).Select(key => key.Text).Order(StringComparer.Ordinal);

        Assert.Equal(["a", "c", "e", "l", "n", "o", "s", "z"], withVariants);
        Assert.DoesNotContain(OskPanelModel.SymbolLayerRows.SelectMany(row => row), key => key.HasVariants);
    }

    [Theory]
    [InlineData("a", new[] { "ą" })]
    [InlineData("c", new[] { "ć" })]
    [InlineData("e", new[] { "ę" })]
    [InlineData("l", new[] { "ł" })]
    [InlineData("n", new[] { "ń" })]
    [InlineData("o", new[] { "ó" })]
    [InlineData("s", new[] { "ś" })]
    [InlineData("z", new[] { "ź", "ż" })]
    [InlineData("q", new string[0])]
    public void The_variants_of_a_letter_are_its_polish_characters(string letter, string[] expected)
    {
        Assert.Equal(expected, OskVariants.For(letter));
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

    [Fact]
    public void A_reset_returns_to_the_letters_layer_and_closes_the_variants_row()
    {
        var model = new OskPanelModel();
        Feed(model, ActionKind.Down, ActionKind.Down, ActionKind.Down, ActionKind.Ok);
        Assert.Equal(OskLayer.Symbols, model.Layer);
        model.Reset();
        Feed(model, ActionKind.Down);
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));
        Assert.True(model.View.VariantsOpen);

        model.Reset();

        Assert.Equal(OskLayer.Letters, model.Layer);
        Assert.False(model.View.VariantsOpen);
        Assert.Null(model.View.Source);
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
        Assert.False(model.Apply(Act(ActionKind.Right)).FocusChanged);
        Assert.True(model.Apply(Act(ActionKind.Left)).FocusChanged);
        Assert.Equal(OskKeyKind.Space, model.Focus.Kind);
    }

    [Fact]
    public void Down_moves_to_the_key_nearest_the_column_and_up_returns_to_where_the_focus_came_from()
    {
        var model = new OskPanelModel();

        // q is the far left of the first row: below it the nearest keys are a (row 2), z (row 3) and "123" (row 4).
        model.Apply(Act(ActionKind.Down));
        Assert.Equal("a", model.Focus.Text);
        model.Apply(Act(ActionKind.Down));
        Assert.Equal("z", model.Focus.Text);
        model.Apply(Act(ActionKind.Down));
        Assert.Equal(OskKeyKind.Layer, model.Focus.Kind);

        // The way back keeps the column the focus came from, not the center of "123".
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

        // The third row has "Usuń" after the letters, so it is wider and centered differently: v is the key nearest to the column of t.
        model.Apply(Act(ActionKind.Down));
        Assert.Equal("v", model.Focus.Text);

        // After a horizontal move the column is the new key's: b, and the way up lands on g, right above it.
        model.Apply(Act(ActionKind.Right));
        Assert.Equal("b", model.Focus.Text);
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
        Assert.False(step.Delete);
        Assert.Equal("w", model.Focus.Text);
    }

    [Fact]
    public void Ok_press_on_done_asks_to_close_with_done_and_types_nothing()
    {
        var model = new OskPanelModel();
        Feed(model, DoneWalk);

        var step = model.Apply(Act(ActionKind.Ok));

        Assert.Equal(OskCloseKey.Done, step.Close);
        Assert.Null(step.Text);
        Assert.False(step.Delete);
    }

    [Fact]
    public void Ok_press_on_delete_deletes_and_types_nothing()
    {
        var model = FocusOn(key => key.Kind == OskKeyKind.Delete);

        var step = model.Apply(Act(ActionKind.Ok));

        Assert.True(step.Delete);
        Assert.Null(step.Text);
        Assert.Null(step.Close);
        Assert.False(step.FocusChanged);
        Assert.Equal(OskKeyKind.Delete, model.Focus.Kind);
    }

    [Fact]
    public void Ok_press_on_space_types_one_space()
    {
        var model = FocusOn(key => key.Kind == OskKeyKind.Space);

        var step = model.Apply(Act(ActionKind.Ok));

        Assert.Equal(" ", step.Text);
        Assert.False(step.Delete);
        Assert.Null(step.Close);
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

    // ── The "123" layer ──────────────────────────────────────────────────────

    [Fact]
    public void Ok_on_123_switches_to_the_symbols_and_the_focus_goes_to_abc_in_the_same_place_and_ok_on_abc_goes_back()
    {
        var model = new OskPanelModel();
        var before = Feed(model, ActionKind.Down, ActionKind.Down, ActionKind.Down);
        var layerKey = model.Focus;
        Assert.True(before.FocusChanged);
        Assert.Equal(OskKeyKind.Layer, layerKey.Kind);

        var toSymbols = model.Apply(Act(ActionKind.Ok));

        Assert.True(toSymbols.FocusChanged);
        Assert.Null(toSymbols.Text);
        Assert.Null(toSymbols.Close);
        Assert.False(toSymbols.Delete);
        Assert.Equal(OskLayer.Symbols, model.Layer);
        Assert.Equal(OskLayer.Symbols, model.View.Layer);
        Assert.Equal(OskKeyKind.Layer, model.Focus.Kind);
        Assert.Equal(OskLayer.Symbols, model.Focus.Layer);
        Assert.Equal((layerKey.Row, layerKey.Column, layerKey.CenterX), (model.Focus.Row, model.Focus.Column, model.Focus.CenterX));

        var toLetters = model.Apply(Act(ActionKind.Ok));

        Assert.True(toLetters.FocusChanged);
        Assert.Equal(OskLayer.Letters, model.Layer);
        Assert.Equal(layerKey, model.Focus);
    }

    [Fact]
    public void Symbols_are_typed_and_have_no_variants_on_long_ok()
    {
        var model = new OskPanelModel();
        Feed(model, ActionKind.Down, ActionKind.Down, ActionKind.Down, ActionKind.Ok, ActionKind.Up, ActionKind.Up, ActionKind.Up);
        Assert.Equal("1", model.Focus.Text);

        Assert.Equal("1", model.Apply(Act(ActionKind.Ok)).Text);
        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Ok, ActionPhase.Long)));
        Feed(model, ActionKind.Down);
        Assert.Equal("@", model.Focus.Text);
        Assert.Equal("@", model.Apply(Act(ActionKind.Ok)).Text);
    }

    [Fact]
    public void Back_on_the_symbols_layer_asks_to_close_like_on_the_letters()
    {
        var model = new OskPanelModel();
        Feed(model, ActionKind.Down, ActionKind.Down, ActionKind.Down, ActionKind.Ok);

        Assert.Equal(OskCloseKey.Back, model.Apply(Act(ActionKind.Back)).Close);
    }

    // ── The variants row ─────────────────────────────────────────────────────

    [Theory]
    [InlineData("a", new[] { "ą" })]
    [InlineData("c", new[] { "ć" })]
    [InlineData("e", new[] { "ę" })]
    [InlineData("l", new[] { "ł" })]
    [InlineData("n", new[] { "ń" })]
    [InlineData("o", new[] { "ó" })]
    [InlineData("s", new[] { "ś" })]
    [InlineData("z", new[] { "ź", "ż" })]
    public void Long_ok_on_a_letter_opens_its_variants_row_without_typing_with_the_focus_on_the_first_variant(string letter, string[] variants)
    {
        var model = FocusOnLetter(letter);
        var source = model.Focus;

        var step = model.Apply(Act(ActionKind.Ok, ActionPhase.Long));

        Assert.Null(step.Text);
        Assert.Null(step.Close);
        Assert.False(step.Delete);
        Assert.True(step.FocusChanged);
        var view = model.View;
        Assert.True(view.VariantsOpen);
        Assert.Equal(variants, view.Variants.Select(key => key.Text));
        Assert.Equal(source, view.Source);
        Assert.Equal(view.Variants[0], view.Focus);
        Assert.Equal(view.Variants[0], model.Focus);
        Assert.All(view.Variants, key => Assert.Equal(OskKeyKind.Variant, key.Kind));
        for (var i = 0; i < variants.Length; i++)
        {
            // Every variant stands in the column of its source, the next ones a key step to the right.
            Assert.Equal(source.CenterX + (i * (OskPanelModel.KeyWidth + OskPanelModel.KeyGap)), view.Variants[i].CenterX, 6);
            Assert.Equal((OskPanelModel.VariantsRow, i), (view.Variants[i].Row, view.Variants[i].Column));
        }
    }

    [Theory]
    [InlineData("a", "ą")]
    [InlineData("c", "ć")]
    [InlineData("e", "ę")]
    [InlineData("l", "ł")]
    [InlineData("n", "ń")]
    [InlineData("o", "ó")]
    [InlineData("s", "ś")]
    [InlineData("z", "ź")]
    public void Ok_in_the_row_types_the_variant_closes_the_row_and_puts_the_focus_back_on_the_base_key(string letter, string variant)
    {
        var model = FocusOnLetter(letter);
        var source = model.Focus;
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));

        var step = model.Apply(Act(ActionKind.Ok));

        Assert.Equal(variant, step.Text);
        Assert.Null(step.Close);
        Assert.True(step.FocusChanged);
        Assert.False(model.View.VariantsOpen);
        Assert.Null(model.View.Source);
        Assert.Equal(source, model.Focus);
    }

    [Fact]
    public void The_second_variant_of_z_is_reached_with_right_and_typed_with_ok()
    {
        var model = FocusOnLetter("z");
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));

        Assert.True(model.Apply(Act(ActionKind.Right)).FocusChanged);
        Assert.Equal("ż", model.Focus.Text);
        Assert.False(model.Apply(Act(ActionKind.Right)).FocusChanged);
        Assert.Equal("ż", model.Apply(Act(ActionKind.Ok)).Text);
        Assert.Equal("z", model.Focus.Text);
    }

    [Fact]
    public void In_the_row_only_left_and_right_move_and_the_ends_stay()
    {
        var model = FocusOnLetter("z");
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));

        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Left)));
        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Up)));
        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Down)));
        Assert.Equal("ź", model.Focus.Text);
        Assert.True(model.View.VariantsOpen);
    }

    [Fact]
    public void Back_in_the_row_closes_it_without_typing_without_a_close_request_and_with_the_focus_on_the_base_key()
    {
        var model = FocusOnLetter("e");
        var source = model.Focus;
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));

        var step = model.Apply(Act(ActionKind.Back));

        Assert.Null(step.Close);
        Assert.Null(step.Text);
        Assert.False(step.Delete);
        Assert.True(step.FocusChanged);
        Assert.False(model.View.VariantsOpen);
        Assert.Equal(source, model.Focus);

        // Now there is no row, so the next Back asks to close the keyboard.
        Assert.Equal(OskCloseKey.Back, model.Apply(Act(ActionKind.Back)).Close);
    }

    [Fact]
    public void Long_ok_on_a_key_without_variants_types_nothing_and_opens_nothing()
    {
        // "Usuń" is not here: since ticket 8.16 long OK on it deletes one character and starts a series (AD-8, "Przytrzymanie w `osk`").
        var keys = OskPanelModel.Rows.SelectMany(row => row).Where(key => !key.HasVariants && key.Kind != OskKeyKind.Delete).ToList();

        Assert.Contains(keys, key => key.Kind == OskKeyKind.Letter);
        Assert.Contains(keys, key => key.Kind == OskKeyKind.Space);
        Assert.Contains(keys, key => key.Kind == OskKeyKind.Layer);
        Assert.Contains(keys, key => key.Kind == OskKeyKind.Done);
        foreach (var key in keys)
        {
            var model = FocusOn(candidate => candidate == key);

            var step = model.Apply(Act(ActionKind.Ok, ActionPhase.Long));

            Assert.Equal(OskStep.Nothing, step);
            Assert.False(model.View.VariantsOpen);
            Assert.Equal(key, model.Focus);
        }
    }

    [Fact]
    public void Long_ok_inside_the_row_does_nothing()
    {
        var model = FocusOnLetter("a");
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));
        var view = model.View;

        var step = model.Apply(Act(ActionKind.Ok, ActionPhase.Long));

        Assert.Equal(OskStep.Nothing, step);
        Assert.Equal(view, model.View);
    }

    // ── Ticket 8.16: long OK on "Usuń" deletes and starts a series of OK repeats ──

    private static OskPanelModel FocusOnDelete() => FocusOn(key => key.Kind == OskKeyKind.Delete);

    [Fact]
    public void Long_ok_on_delete_deletes_one_character_and_each_ok_repeat_of_the_series_deletes_another()
    {
        var model = FocusOnDelete();

        var first = model.Apply(Act(ActionKind.Ok, ActionPhase.Long));
        Assert.True(first.Delete);
        Assert.False(first.FocusChanged);
        Assert.Null(first.Text);
        Assert.Null(first.Close);

        for (var n = 0; n < 3; n++)
        {
            var repeat = model.Apply(Act(ActionKind.Ok, ActionPhase.Repeat));
            Assert.True(repeat.Delete);
            Assert.False(repeat.FocusChanged);
        }

        Assert.Equal(OskKeyKind.Delete, model.Focus.Kind);
    }

    [Fact]
    public void Ok_repeat_on_delete_without_a_long_deletes_nothing()
    {
        var model = FocusOnDelete();

        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Ok, ActionPhase.Repeat)));
    }

    [Theory]
    [InlineData(ActionKind.Left)]
    [InlineData(ActionKind.Up)]
    public void A_focus_move_ends_the_series_even_when_the_focus_comes_back_to_delete(ActionKind away)
    {
        var model = FocusOnDelete();
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));
        var back = away == ActionKind.Left ? ActionKind.Right : ActionKind.Down;

        Assert.True(model.Apply(Act(away)).FocusChanged);
        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Ok, ActionPhase.Repeat)));
        Assert.True(model.Apply(Act(back)).FocusChanged);
        Assert.Equal(OskKeyKind.Delete, model.Focus.Kind);

        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Ok, ActionPhase.Repeat)));
    }

    [Fact]
    public void The_cursor_moving_the_focus_ends_the_series()
    {
        var model = FocusOnDelete();
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));

        model.PointAt(OskPanelModel.Rows.SelectMany(row => row).First(key => key.Kind == OskKeyKind.Letter));
        model.PointAt(OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Delete));

        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Ok, ActionPhase.Repeat)));
    }

    [Fact]
    public void Back_and_reset_end_the_series()
    {
        var model = FocusOnDelete();
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));
        model.Apply(Act(ActionKind.Back));
        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Ok, ActionPhase.Repeat)));

        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));
        model.Reset();

        // Back to "Usuń" by the arrows, on the same instance: a series that Reset did not end would still delete here.
        while (model.Focus.Kind != OskKeyKind.Delete)
        {
            model.Apply(Act(model.Focus.Row < 2 ? ActionKind.Down : ActionKind.Right));
        }

        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Ok, ActionPhase.Repeat)));
    }

    [Fact]
    public void Ok_repeat_on_any_other_key_does_nothing_even_after_a_long_that_opened_the_row()
    {
        var model = FocusOnLetter("a");
        model.Apply(Act(ActionKind.Ok, ActionPhase.Long));

        Assert.True(model.View.VariantsOpen);
        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Ok, ActionPhase.Repeat)));
        Assert.True(model.View.VariantsOpen);

        foreach (var key in OskPanelModel.Rows.SelectMany(row => row).Where(key => key.Kind != OskKeyKind.Delete))
        {
            Assert.Equal(OskStep.Nothing, FocusOn(candidate => candidate == key).Apply(Act(ActionKind.Ok, ActionPhase.Repeat)));
        }
    }

    [Fact]
    public void Ok_repeat_never_opens_the_row_and_the_letter_is_never_typed_by_the_long_press()
    {
        var model = FocusOnLetter("a");

        Assert.Equal(OskStep.Nothing, model.Apply(Act(ActionKind.Ok, ActionPhase.Repeat)));
        Assert.Null(model.Apply(Act(ActionKind.Ok, ActionPhase.Long)).Text);
    }

    // ── The path of the live check (tools/check-osk-netflix.ps1, step 4b) ────

    /// <summary>
    /// The keys the live check sends, from the focus on <c>q</c> after <c>zqzq</c> is typed: "1" through the "123" layer, back to the letters, a z that is deleted,
    /// a space, and the variant ą of a with long OK. The expected text is the field after each part.
    /// </summary>
    [Fact]
    public void The_path_of_the_live_check_types_1_space_and_the_polish_letter_through_123_delete_space_and_long_ok()
    {
        var model = new OskPanelModel();
        var field = "zqzq";

        string Run(params (ActionKind Kind, ActionPhase Phase)[] keys)
        {
            foreach (var (kind, phase) in keys)
            {
                var step = model.Apply(Act(kind, phase));
                if (step.Text is { } text)
                {
                    field += text;
                }

                if (step.Delete)
                {
                    field = field[..^1];
                }
            }

            return field;
        }

        static (ActionKind, ActionPhase) K(ActionKind kind, ActionPhase phase = ActionPhase.Press) => (kind, phase);
        static (ActionKind, ActionPhase)[] Times(int count, ActionKind kind) => Enumerable.Repeat(K(kind), count).ToArray();

        // 1: down x3, OK (123), up x3, OK.
        Run([.. Times(3, ActionKind.Down), K(ActionKind.Ok)]);
        Assert.Equal(OskLayer.Symbols, model.Layer);
        Assert.Equal("zqzq", field);
        Assert.Equal("zqzq1", Run([.. Times(3, ActionKind.Up), K(ActionKind.Ok)]));

        // Back to the letters: down x3, OK (abc); z: up, OK.
        Run([.. Times(3, ActionKind.Down), K(ActionKind.Ok)]);
        Assert.Equal(OskLayer.Letters, model.Layer);
        Assert.Equal("zqzq1z", Run(K(ActionKind.Up), K(ActionKind.Ok)));

        // Usuń: right x7, OK; Spacja: down, left, OK.
        Assert.Equal("zqzq1", Run([.. Times(7, ActionKind.Right), K(ActionKind.Ok)]));
        Assert.Equal("zqzq1 ", Run(K(ActionKind.Down), K(ActionKind.Left), K(ActionKind.Ok)));

        // ą: left, up, up, long OK, OK.
        Assert.Equal("zqzq1 ", Run(K(ActionKind.Left), K(ActionKind.Up), K(ActionKind.Up), K(ActionKind.Ok, ActionPhase.Long)));
        Assert.True(model.View.VariantsOpen);
        Assert.Equal("zqzq1 ą", Run(K(ActionKind.Ok)));
        Assert.False(model.View.VariantsOpen);
    }

    [Fact]
    public void The_path_of_the_live_check_to_done_from_q_is_down_three_right_two_ok()
    {
        var model = new OskPanelModel();

        Feed(model, DoneWalk);

        Assert.Equal(OskKeyKind.Done, model.Focus.Kind);
        Assert.Equal(OskCloseKey.Done, model.Apply(Act(ActionKind.Ok)).Close);
    }

    // ── Controller: which Actions the panel takes ────────────────────────────

    [Fact]
    public void A_closed_panel_takes_nothing()
    {
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);

        var delivery = panel.Deliver(1, Act(ActionKind.Ok), nowMs: 1000);

        Assert.False(delivery.Applied);
        Assert.Equal(OskDropReasons.Closed, delivery.DropReason);
    }

    [Fact]
    public void An_action_of_another_show_id_is_dropped_and_types_nothing()
    {
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);
        panel.Show(2);

        var delivery = panel.Deliver(1, Act(ActionKind.Ok), nowMs: 1000);

        Assert.False(delivery.Applied);
        Assert.Equal(OskDropReasons.StaleShowId, delivery.DropReason);
        Assert.Null(delivery.Step.Text);
        Assert.False(delivery.Step.Delete);
    }

    [Fact]
    public void An_action_older_than_the_bridge_threshold_is_dropped_and_one_at_the_threshold_is_not()
    {
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);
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
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);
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
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);
        panel.Show(1);
        panel.Deliver(1, Act(ActionKind.Right), nowMs: 1000);
        panel.Deliver(1, Act(ActionKind.Down), nowMs: 1000);
        Assert.NotEqual("q", Label(panel.Focus));

        panel.Show(2);

        Assert.Equal("q", Label(panel.Focus));
    }

    [Fact]
    public void Every_show_starts_on_the_letters_layer_without_a_variants_row_and_the_view_says_what_is_drawn()
    {
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);
        panel.Show(1);
        panel.Deliver(1, Act(ActionKind.Down), nowMs: 1000);
        panel.Deliver(1, Act(ActionKind.Ok, ActionPhase.Long), nowMs: 1000);
        Assert.True(panel.View.VariantsOpen);
        Assert.Equal("ą", panel.View.Focus.Text);

        panel.Show(2);

        Assert.Equal(OskLayer.Letters, panel.View.Layer);
        Assert.False(panel.View.VariantsOpen);
        Assert.Equal("q", panel.View.Focus.Text);
    }

    [Fact]
    public void A_deletion_is_judged_like_a_character_by_show_id_and_age()
    {
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);
        panel.Show(1);
        foreach (var key in new[] { ActionKind.Down, ActionKind.Down, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right, ActionKind.Right })
        {
            panel.Deliver(1, Act(key), nowMs: 1000);
        }

        Assert.Equal(OskKeyKind.Delete, panel.Focus.Kind);
        Assert.False(panel.Deliver(2, Act(ActionKind.Ok), nowMs: 1000).Step.Delete);
        Assert.False(panel.Deliver(1, Act(ActionKind.Ok, ts: 1000), nowMs: 1000 + ActionAge.MaxMs + 1).Step.Delete);
        Assert.True(panel.Deliver(1, Act(ActionKind.Ok), nowMs: 1000).Step.Delete);
        panel.Hide(1);
        Assert.False(panel.Deliver(1, Act(ActionKind.Ok), nowMs: 1000).Step.Delete);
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

    // ── The hint of a keyboard without a field (ticket 8.25, AD-9 "Wskazówka bez pola") ──

    [Fact]
    public void A_show_without_a_target_carries_the_hint_and_a_show_with_one_does_not()
    {
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);

        panel.Show(1, hint: true);
        Assert.True(panel.View.Hint);
        panel.Show(2);
        Assert.False(panel.View.Hint);
    }

    [Fact]
    public void Clearing_the_hint_changes_only_the_hint_the_focus_the_layer_and_the_show_stay()
    {
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);
        panel.Show(3, hint: true);
        panel.Deliver(3, Act(ActionKind.Right), 1000);
        panel.Deliver(3, Act(ActionKind.Down), 1000);
        var before = panel.View;

        var cleared = panel.ClearHint(3);

        Assert.True(cleared);
        Assert.Equal(before with { Hint = false }, panel.View);
        Assert.Equal(3, panel.ShowId);
        Assert.False(panel.ClearHint(3));
    }

    [Fact]
    public void The_strip_of_the_hint_stays_reserved_after_the_hint_is_cleared_until_the_show_ends()
    {
        // DW-300: a late target removes the hint line, not the strip it stood in, so the window keeps its height and the cursor clip does not shrink under the cursor.
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);
        panel.Show(3, hint: true);
        Assert.True(panel.View.HintSlot);

        Assert.True(panel.ClearHint(3));

        Assert.False(panel.View.Hint);
        Assert.True(panel.View.HintSlot);
        Assert.True(panel.HintSlot);

        // A show that opens with a target has no strip, and the next show or the end of this one gives it back.
        panel.Show(4);
        Assert.False(panel.View.HintSlot);
        panel.Show(5, hint: true);
        panel.ClearHint(5);
        panel.Hide(5);
        Assert.False(panel.View.HintSlot);
    }

    [Fact]
    public void Clearing_the_hint_of_another_or_a_closed_show_does_nothing()
    {
        var panel = new OskPanelController(LongPressMs, RepeatIntervalMs);
        Assert.False(panel.ClearHint(1));
        panel.Show(2, hint: true);

        Assert.False(panel.ClearHint(1));
        Assert.True(panel.View.Hint);
        panel.Hide(2);
        Assert.False(panel.ClearHint(2));
        Assert.False(panel.View.Hint);
    }

    [Fact]
    public void Actions_move_the_focus_the_same_with_the_hint_as_without_it()
    {
        var withHint = new OskPanelController(LongPressMs, RepeatIntervalMs);
        var without = new OskPanelController(LongPressMs, RepeatIntervalMs);
        withHint.Show(1, hint: true);
        without.Show(1);

        foreach (var kind in new[] { ActionKind.Down, ActionKind.Right, ActionKind.Right, ActionKind.Up, ActionKind.Left })
        {
            Assert.Equal(without.Deliver(1, Act(kind), 1000), withHint.Deliver(1, Act(kind), 1000));
        }

        Assert.Equal(without.View, withHint.View with { Hint = false, HintSlot = false });
    }
}
