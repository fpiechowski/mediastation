using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.14 (AD-9, DW-269): the keys of the real keyboard window are horizontal capsules, not ellipses. The test renders each key the window draws and
/// measures the covered pixels: the shorter ends are half circles of a radius of half the key height, the same in both axes, and the longer sides are straight.
/// DESIGN <c>osk-key</c> and <c>focus-pill</c> take <c>{rounded.full}</c> (CSS clamps it to half the shorter side); WPF clamps an oversized radius per axis,
/// which makes an ellipse, so the dictionary holds the clamped value.
/// </summary>
[Collection("ForegroundHarness")]
[Trait("Category", "Desktop")]
public class OskKeyShapeTests
{
    /// <summary>Pixels of the rendered key per pixel of the stage; the measure tolerates one stage pixel.</summary>
    private const int Scale = 4;

    private const double Tolerance = 1.0;

    private static OskKey Letter(string letter) =>
        OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == OskKeyKind.Letter && key.Text == letter);

    private static OskKey OfKind(OskKeyKind kind) =>
        OskPanelModel.Rows.SelectMany(row => row).Single(key => key.Kind == kind);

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

    private static void Present(OskWindow window, OskView view)
    {
        window.Present(view);
        window.UpdateLayout();
    }

    /// <summary>Renders the element of <paramref name="key"/> alone, in its own coordinates, at <see cref="Scale"/> times the stage size, and returns the alpha channel.</summary>
    private static (byte[] Alpha, int Width, int Height) Render(OskWindow window, OskKey key)
    {
        var border = window.DrawnKey(key) ?? throw new InvalidOperationException($"The key {Describe(key)} is not drawn.");
        var width = border.ActualWidth;
        var height = border.ActualHeight;
        var pixelWidth = (int)Math.Round(width * Scale);
        var pixelHeight = (int)Math.Round(height * Scale);
        // The key is drawn alone: a VisualBrush of its own box (the box starts at the offset the layout gave it, the margin included), scaled to the bitmap.
        var offset = VisualTreeHelper.GetOffset(border);
        var brush = new VisualBrush(border)
        {
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(offset.X, offset.Y, width, height),
            Stretch = Stretch.Fill,
        };
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(brush, null, new Rect(0, 0, pixelWidth, pixelHeight));
        }

        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var pixels = new byte[pixelWidth * pixelHeight * 4];
        bitmap.CopyPixels(pixels, pixelWidth * 4, 0);
        var alpha = new byte[pixelWidth * pixelHeight];
        for (var i = 0; i < alpha.Length; i++)
        {
            alpha[i] = pixels[(i * 4) + 3];
        }

        return (alpha, pixelWidth, pixelHeight);
    }

    private static string Describe(OskKey key) => key.Text ?? key.Kind.ToString();

    /// <summary>Asserts that the key the window draws is a capsule: r = height / 2 in both axes, straight longer sides.</summary>
    private static void AssertCapsule(OskWindow window, OskKey key, string situation)
    {
        var (alpha, pixelWidth, pixelHeight) = Render(window, key);
        var width = (double)pixelWidth / Scale;
        var height = (double)pixelHeight / Scale;
        var r = height / 2;
        var name = $"{Describe(key)} ({situation}, {width}x{height})";

        for (var row = 0; row < pixelHeight; row++)
        {
            var left = -1;
            var right = -1;
            for (var column = 0; column < pixelWidth; column++)
            {
                if (alpha[(row * pixelWidth) + column] >= 128)
                {
                    left = left < 0 ? column : left;
                    right = column;
                }
            }

            Assert.True(left >= 0, $"{name}: row {row} is empty.");

            // The ends are half circles around (r, r) and (W - r, r): the radial distance of the edge pixel from that center is r in every row.
            var y = (row + 0.5) / Scale;
            var leftEdge = (double)left / Scale;
            var rightEdge = (double)(right + 1) / Scale;
            var leftDistance = Math.Sqrt(Math.Pow(leftEdge - r, 2) + Math.Pow(y - r, 2));
            var rightDistance = Math.Sqrt(Math.Pow(rightEdge - (width - r), 2) + Math.Pow(y - r, 2));
            Assert.True(Math.Abs(leftDistance - r) <= Tolerance, $"{name}: left edge in row {row} is {leftDistance:0.0} from the center of the end, expected {r}.");
            Assert.True(Math.Abs(rightDistance - r) <= Tolerance, $"{name}: right edge in row {row} is {rightDistance:0.0} from the center of the end, expected {r}.");
        }

        // The longer sides are straight: the first and the last row hold the whole segment between the ends.
        foreach (var row in new[] { 0, pixelHeight - 1 })
        {
            for (var column = (int)Math.Ceiling((r + 1) * Scale); column < (int)Math.Floor((width - r - 1) * Scale); column++)
            {
                Assert.True(alpha[(row * pixelWidth) + column] >= 128, $"{name}: the side in row {row} is not straight at x = {(double)column / Scale}.");
            }
        }
    }

    [Fact]
    public void Every_key_of_the_letters_layer_is_a_capsule()
    {
        WithWindow(window =>
        {
            foreach (var key in OskPanelModel.RowsOf(OskLayer.Letters).SelectMany(row => row))
            {
                AssertCapsule(window, key, "letters layer");
            }
        });
    }

    [Fact]
    public void The_named_keys_are_capsules_of_the_same_radius_whatever_their_width()
    {
        WithWindow(window =>
        {
            // 128 wide (a letter), 200 ("Usuń", "123"), 904 ("Spacja") and 260 ("Gotowe"): the radius is half the height, not half the width.
            foreach (var key in new[] { Letter("q"), OfKind(OskKeyKind.Delete), OfKind(OskKeyKind.Layer), OfKind(OskKeyKind.Space), OfKind(OskKeyKind.Done) })
            {
                AssertCapsule(window, key, "named key");
            }
        });
    }

    [Fact]
    public void Every_key_of_the_symbols_layer_is_a_capsule()
    {
        WithWindow(window =>
        {
            var model = new OskPanelModel();
            model.Apply(new Action(ActionKind.Down, ActionPhase.Press, ActionSource.Remote, 1));
            model.Click(OskPanelModel.Rows[3][0]);
            Present(window, model.View);
            Assert.Equal(OskLayer.Symbols, model.View.Layer);

            foreach (var key in OskPanelModel.RowsOf(OskLayer.Symbols).SelectMany(row => row))
            {
                AssertCapsule(window, key, "symbols layer");
            }
        });
    }

    [Fact]
    public void The_variant_keys_and_the_key_the_row_came_from_are_capsules()
    {
        WithWindow(window =>
        {
            var model = new OskPanelModel();
            model.PointAt(Letter("a"));
            model.Apply(new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Remote, 1));
            var view = model.View;
            Assert.True(view.VariantsOpen);
            Assert.Contains(view.Variants, key => key.Text == "ą");
            Present(window, view);

            foreach (var variant in view.Variants)
            {
                AssertCapsule(window, variant, "variants row");
            }

            AssertCapsule(window, view.Source ?? throw new InvalidOperationException("No source key."), "source key of the row");
        });
    }

    [Fact]
    public void The_focused_key_keeps_the_outline_of_the_capsule_for_every_width()
    {
        WithWindow(window =>
        {
            foreach (var key in new[] { Letter("q"), Letter("m"), OfKind(OskKeyKind.Delete), OfKind(OskKeyKind.Space), OfKind(OskKeyKind.Done) })
            {
                var model = new OskPanelModel();
                model.PointAt(key);
                Present(window, model.View);
                Assert.Equal(key, model.View.Focus);

                // The focus-pill is drawn: the key has the focus fill, and the outline is still the capsule.
                var drawn = window.DrawnKey(key)!;
                Assert.Equal(((SolidColorBrush)window.FindResource("OskFocus")).Color, ((SolidColorBrush)drawn.Background).Color);
                AssertCapsule(window, key, "focused");
            }
        });
    }
}
