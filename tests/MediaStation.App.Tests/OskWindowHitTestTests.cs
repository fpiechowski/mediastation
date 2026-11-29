using System.Windows;
using MediaStation.App.Platform.Input;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.6 (AD-9, "Wskaźnik"): the hit test of the real keyboard window. The key under a point is the key of the layer that is drawn or of the open variants
/// row; a point in the gap between keys is no key. The window is created, given its handle and shown parked off every screen, as the harness of the chrome does.
/// </summary>
[Collection("ForegroundHarness")]
[Trait("Category", "Desktop")]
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

    /// <summary>
    /// Ends the current input pass: a move with the button up waits for it (Review 11.16), so a test that checks what such a move handed on pumps the dispatcher below
    /// the priority of input first.
    /// </summary>
    private static void EndInputPass(OskWindow window) =>
        window.Dispatcher.Invoke(static () => { }, System.Windows.Threading.DispatcherPriority.Background);

    private static void RaiseMove(OskWindow window) =>
        window.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0)
        {
            RoutedEvent = UIElement.PreviewMouseMoveEvent,
        });

    private static void RaiseButton(OskWindow window, RoutedEvent routedEvent) =>
        window.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
        {
            RoutedEvent = routedEvent,
        });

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
    public void A_move_is_reported_at_the_position_the_system_holds_for_the_mouse_not_at_one_derived_from_the_message()
    {
        // Ticket 10.10: with the mouse left over `q`, OK on a variant (the window gets shorter, WPF raises a move) put the focus on `q`, because the position
        // derived from that move differed from the previous one although the mouse had not moved. The panel only compares positions, so the window must hand it the
        // real one: the same position for the same mouse, whatever the message says (here also after the window changed its height and place, as it does when the
        // variants row closes), and the new one as soon as the mouse is somewhere else. The harness cannot move the real mouse, so the seam stands for it; the default
        // wiring of the seam is pinned by the test below, and the whole path by the F3v step of tools/check-osk-netflix.ps1 -Target foreground.
        WithWindow(window =>
        {
            var seen = new List<(int X, int Y)>();
            window.Pointer += pointer => seen.Add((pointer.X, pointer.Y));
            var mouse = new ScreenPoint(1234, 567);
            window.ReadMouse = () => mouse;

            void Move() => window.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0)
            {
                RoutedEvent = UIElement.PreviewMouseMoveEvent,
            });

            Move();
            window.Height -= 40;
            window.Top += 40;
            window.UpdateLayout();
            Move();
            mouse = new ScreenPoint(1300, 600);
            Move();
            EndInputPass(window);

            Assert.Equal([(1234, 567), (1234, 567), (1300, 600)], seen);
        });
    }

    [Fact]
    public void The_window_reads_the_mouse_from_the_system_by_default()
    {
        WithWindow(window => Assert.Equal((Func<ScreenPoint?>)PointerInput.ReadCursor, window.ReadMouse));
    }

    private static ScreenPoint ToScreen(OskWindow window, Point inWindow)
    {
        var onScreen = window.PointToScreen(inWindow);
        return new ScreenPoint((int)Math.Round(onScreen.X), (int)Math.Round(onScreen.Y));
    }

    [Fact]
    public void The_cursor_read_at_a_term_of_the_hold_is_the_key_under_the_system_cursor_with_the_button_taken_as_down()
    {
        // DW-339: the port asks the window at each term where the cursor is. The harness cannot move the real mouse, so the seam stands for it.
        WithWindow(window =>
        {
            var delete = DeleteKey();
            window.ReadMouse = () => ToScreen(window, Center(window, delete));

            var read = window.ReadPointer();

            Assert.NotNull(read);
            Assert.Equal(OskPointerKind.Move, read.Value.Kind);
            Assert.Equal(delete, read.Value.Key);
            Assert.True(read.Value.LeftButtonDown);
            Assert.Equal(window.ReadMouse()!.Value.X, read.Value.X);
            Assert.Equal(window.ReadMouse()!.Value.Y, read.Value.Y);
        });
    }

    [Fact]
    public void The_port_reaches_the_cursor_read_of_the_window_through_the_surface_interface()
    {
        // The interface member has a default (null), so a window whose method no longer implements it would compile and the port would never read the cursor (DW-339).
        WithWindow(window =>
        {
            var delete = DeleteKey();
            window.ReadMouse = () => ToScreen(window, Center(window, delete));

            var read = ((MediaStation.App.Platform.Window.IOskSurface)window).ReadPointer();

            Assert.NotNull(read);
            Assert.Equal(delete, read.Value.Key);
        });
    }

    [Fact]
    public void The_cursor_read_above_the_window_has_no_key()
    {
        WithWindow(window =>
        {
            window.ReadMouse = () => ToScreen(window, new Point(window.ActualWidth / 2, -20));

            var read = window.ReadPointer();

            Assert.NotNull(read);
            Assert.Null(read.Value.Key);
        });
    }

    [Fact]
    public void The_cursor_read_in_the_corner_of_the_window_has_no_key()
    {
        WithWindow(window =>
        {
            window.ReadMouse = () => ToScreen(window, new Point(0.5, 0.5));

            var read = window.ReadPointer();

            Assert.NotNull(read);
            Assert.Null(read.Value.Key);
        });
    }

    [Fact]
    public void The_cursor_read_is_nothing_when_the_system_cannot_tell_where_the_mouse_is()
    {
        WithWindow(window =>
        {
            window.ReadMouse = () => null;

            Assert.Null(window.ReadPointer());
        });
    }

    private static OskKey DeleteKey() =>
        OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Delete);

    [Fact]
    public void A_move_is_still_reported_at_the_position_of_the_message_when_the_system_cannot_tell_where_the_mouse_is()
    {
        WithWindow(window =>
        {
            var seen = new List<OskPointerEvent>();
            window.Pointer += seen.Add;
            window.ReadMouse = () => null;

            window.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0)
            {
                RoutedEvent = UIElement.PreviewMouseMoveEvent,
            });

            EndInputPass(window);

            var derived = window.PointToScreen(System.Windows.Input.Mouse.PrimaryDevice.GetPosition(window));
            var moved = Assert.Single(seen);
            Assert.Equal(OskPointerKind.Move, moved.Kind);
            Assert.Equal((int)Math.Round(derived.X), moved.X);
            Assert.Equal((int)Math.Round(derived.Y), moved.Y);
        });
    }
    /// <summary>
    /// Ticket 11.16 (DW-246): the window hands the panel the state of the left button of the mouse device with every move. The harness cannot press the button, so
    /// this pins the half it can: with the button up the move says so, and a constant <c>true</c> in the window would show here.
    /// </summary>
    [Fact]
    public void A_move_of_the_real_window_reports_the_left_button_as_up_when_it_is_up()
    {
        WithWindow(window =>
        {
            var seen = new List<OskPointerEvent>();
            window.Pointer += seen.Add;

            RaiseMove(window);
            EndInputPass(window);

            var moved = Assert.Single(seen);
            Assert.Equal(OskPointerKind.Move, moved.Kind);
            Assert.Equal(System.Windows.Input.Mouse.PrimaryDevice.LeftButton == System.Windows.Input.MouseButtonState.Pressed, moved.LeftButtonDown);
        });
    }

    /// <summary>
    /// Review 11.16: WPF raises the move of a release whose position changed before the release, in the same input pass, and the button already reads up in it. The
    /// window hands that move on as a move of the press, so the release after it is still a click (an air mouse that drifts on the release). The result is the same
    /// whatever state the harness gives the button: a move with the button down is handed on as it is.
    /// </summary>
    [Fact]
    public void A_move_raised_in_the_same_input_pass_as_the_release_is_a_move_of_the_press()
    {
        WithWindow(window =>
        {
            var seen = new List<OskPointerEvent>();
            window.Pointer += seen.Add;

            RaiseMove(window);
            RaiseButton(window, UIElement.PreviewMouseLeftButtonUpEvent);
            EndInputPass(window);

            Assert.Equal([OskPointerKind.Move, OskPointerKind.Up], seen.Select(pointer => pointer.Kind));
            Assert.True(seen[0].LeftButtonDown);
        });
    }

    /// <summary>
    /// Review 11.16: a move with the button up and no release in its input pass is handed on as it was before anything that comes after it (a press, the leave, the
    /// next move, the elapsed hold), so the panel still ends the press on it (DW-246).
    /// </summary>
    [Fact]
    public void A_move_with_the_button_up_goes_on_before_the_next_message_when_no_release_follows_it()
    {
        WithWindow(window =>
        {
            Assert.SkipWhen(
                System.Windows.Input.Mouse.PrimaryDevice.LeftButton == System.Windows.Input.MouseButtonState.Pressed,
                "The left button of the mouse is down: a move with the button up cannot be raised.");
            var seen = new List<OskPointerEvent>();
            window.Pointer += seen.Add;

            RaiseMove(window);
            RaiseButton(window, UIElement.PreviewMouseLeftButtonDownEvent);
            RaiseMove(window);
            window.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0)
            {
                RoutedEvent = System.Windows.Input.Mouse.MouseLeaveEvent,
            });
            EndInputPass(window);

            Assert.Equal([OskPointerKind.Move, OskPointerKind.Down, OskPointerKind.Move, OskPointerKind.Leave], seen.Select(pointer => pointer.Kind));
            Assert.False(seen[0].LeftButtonDown);
            Assert.False(seen[2].LeftButtonDown);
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
