using System.Windows;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.6 (AD-9, "Wskaźnik"): the hit test of the real keyboard window. The key under a point is the key of the layer that is drawn or of the open variants
/// row; a point in the gap between keys is no key. The window is created, given its handle and shown parked off every screen, as the harness of the chrome does.
/// </summary>
[Collection("ForegroundHarness")]
public class OskWindowHitTestTests
{
    private static OskKey Letter(string letter) =>
        OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Letter && key.Text == letter);

    /// <summary>Runs <paramref name="body"/> with a laid-out keyboard window on an STA thread and closes the window afterwards.</summary>
    private static void WithWindow(Action<OskWindow> body)
    {
        StaThread.Run(() =>
        {
            var window = new OskWindow(new RecordingLog());
            try
            {
                window.CreateHandle();
                window.Show();
                window.UpdateLayout();
                body(window);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static Point Center(OskWindow window, OskKey key) =>
        window.CenterOf(key) ?? throw new InvalidOperationException("The key is not drawn.");

    [Fact]
    public void The_center_of_a_key_is_that_key()
    {
        WithWindow(window =>
        {
            foreach (var key in new[] { Letter("q"), Letter("p"), Letter("m"), OskPanelModel.Rows[3][1], OskPanelModel.Rows[2][^1] })
            {
                Assert.Equal(key, window.KeyAt(Center(window, key)));
            }
        });
    }

    [Fact]
    public void A_point_in_the_gap_between_two_keys_is_no_key()
    {
        WithWindow(window =>
        {
            var left = Center(window, Letter("q"));
            var right = Center(window, Letter("w"));
            var gap = new Point((left.X + right.X) / 2, left.Y);

            Assert.Null(window.KeyAt(gap));
        });
    }

    [Fact]
    public void A_point_outside_every_key_is_no_key()
    {
        WithWindow(window => Assert.Null(window.KeyAt(new Point(1, 1))));
    }

    [Fact]
    public void Every_edge_of_the_window_is_the_padding_of_the_panel_not_a_key()
    {
        // When ClipCursor pushes a still cursor to the edge of a window that shrank (the variants row closed), the cursor lands on the edge: no key is
        // there, so the move WPF raises for it cannot move the focus.
        WithWindow(window =>
        {
            var width = window.ActualWidth;
            var height = window.ActualHeight;
            foreach (var edge in new[] { new Point(width / 2, 0.5), new Point(width / 2, height - 0.5), new Point(0.5, height / 2), new Point(width - 0.5, height / 2) })
            {
                Assert.Null(window.KeyAt(edge));
            }
        });
    }

    [Fact]
    public void The_mouse_messages_of_the_window_reach_the_panel_as_their_kinds()
    {
        WithWindow(window =>
        {
            var kinds = new List<OskPointerKind>();
            window.Pointer += pointer => kinds.Add(pointer.Kind);

            window.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            {
                RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent,
            });
            window.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            {
                RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent,
            });
            window.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0)
            {
                RoutedEvent = UIElement.PreviewMouseMoveEvent,
            });

            // The cursor leaving the window ends a hold of the button (ticket 8.16): the real window must hand it on, not only register for it.
            window.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0)
            {
                RoutedEvent = System.Windows.Input.Mouse.MouseLeaveEvent,
            });

            Assert.Equal([OskPointerKind.Down, OskPointerKind.Up, OskPointerKind.Move, OskPointerKind.Leave], kinds);
        });
    }

    [Fact]
    public void A_key_of_the_hidden_layer_is_not_drawn_and_the_symbols_layer_is_hit_after_it_is_presented()
    {
        WithWindow(window =>
        {
            var symbol = OskPanelModel.SymbolLayerRows[0][0];
            Assert.Null(window.CenterOf(symbol));

            var model = new OskPanelModel();
            model.Apply(new Action(ActionKind.Down, ActionPhase.Press, ActionSource.Remote, 1));
            model.Click(OskPanelModel.Rows[3][0]);
            window.Present(model.View);
            window.UpdateLayout();

            Assert.Equal(symbol, window.KeyAt(Center(window, symbol)));
            Assert.Null(window.CenterOf(Letter("q")));
        });
    }

    [Fact]
    public void With_the_variants_row_open_the_variant_keys_are_hit_and_the_layer_keys_still_are()
    {
        WithWindow(window =>
        {
            var model = new OskPanelModel();
            model.PointAt(Letter("z"));
            model.Apply(new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Remote, 1));
            var view = model.View;
            Assert.True(view.VariantsOpen);

            window.Present(view);
            window.UpdateLayout();

            foreach (var variant in view.Variants)
            {
                Assert.Equal(variant, window.KeyAt(Center(window, variant)));
            }

            // The window grew upward and the keys of the layer moved down with the panel: they are still keys, and the model decides what a click on them does.
            Assert.Equal(Letter("k"), window.KeyAt(Center(window, Letter("k"))));
        });
    }

    [Fact]
    public void After_the_row_closes_the_variant_keys_are_no_longer_hit()
    {
        WithWindow(window =>
        {
            var model = new OskPanelModel();
            model.PointAt(Letter("a"));
            model.Apply(new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Remote, 1));
            var open = model.View;
            window.Present(open);
            window.UpdateLayout();
            var variant = open.Variants[0];
            var at = Center(window, variant);
            Assert.Equal(variant, window.KeyAt(at));

            model.Apply(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 2));
            window.Present(model.View);
            window.UpdateLayout();

            Assert.Null(window.CenterOf(variant));
            Assert.NotEqual(variant, window.KeyAt(at));
        });
    }
}
