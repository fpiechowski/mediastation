using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 1.7 (E01-REQ-17): the panel of the keyboard with the row of a name, drawn from the visual tree of the real window that is never shown, at three
/// scales, to <c>artifacts/osk-panel/</c>. The fonts are the resources of the application, linked into this assembly.
/// </summary>
public class OskPanelImageTests
{
    private const int PanelWidth = 1696;

    /// <summary>The panel of 332 and the extra row of 84 (DESIGN <c>osk-extra-row</c>).</summary>
    private const int PanelHeight = 416;

    private static string Folder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "MediaStation.slnx")))
        {
            folder = folder.Parent;
        }

        return Directory.CreateDirectory(Path.Combine(folder!.FullName, "artifacts", "osk-panel")).FullName;
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(3.0)]
    public void The_panel_with_the_name_row_is_drawn_to_an_image_without_a_window_on_screen(double scale)
    {
        StaThread.Run(() =>
        {
            var window = new OskWindow(new RecordingLog());
            var model = new OskPanelModel();
            model.Reset(OskExtraRow.Name, length: 0, limit: 20);
            window.Present(model.View);

            var content = (FrameworkElement)window.Content;
            content.Measure(new Size(PanelWidth, PanelHeight));
            content.Arrange(new Rect(0, 0, PanelWidth, PanelHeight));
            content.UpdateLayout();

            Assert.False(window.IsVisible);
            Assert.Equal("Roboto Flex", window.LoadedFontFamily());
            var panel = (FrameworkElement)window.FindName("Panel");
            Assert.Equal((PanelWidth, PanelHeight), ((int)panel.ActualWidth, (int)panel.ActualHeight));

            var width = (int)(PanelWidth * scale);
            var height = (int)(PanelHeight * scale);
            var bitmap = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(content);

            // The four keys of the name row stand above the letters: each has pixels that differ from the surface of the panel.
            var pixels = new int[width * height];
            bitmap.CopyPixels(pixels, width * 4, 0);
            var surface = pixels[(20 * width) + (width / 2)];
            // The window is never shown, so its own template draws nothing: the keys are read from the row in the content.
            var host = (Border)window.FindName("ExtraRowHost");
            Assert.Equal(Visibility.Visible, host.Visibility);
            var keys = ((StackPanel)host.Child).Children.Cast<FrameworkElement>().ToArray();
            Assert.Equal(4, keys.Length);
            foreach (var drawn in keys)
            {
                var centre = drawn.TransformToAncestor(content).Transform(new Point(drawn.ActualWidth / 2, drawn.ActualHeight / 2));
                Assert.InRange(centre.Y, 36, 36 + 70);
                var row = (int)(centre.Y * scale) * width;
                var from = (int)((centre.X - (drawn.ActualWidth / 2)) * scale);
                var to = (int)((centre.X + (drawn.ActualWidth / 2)) * scale) - 1;
                Assert.Contains(pixels[(row + from)..(row + to)], pixel => pixel != surface);
            }

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            var path = Path.Combine(Folder(), string.Create(CultureInfo.InvariantCulture, $"name-row-{scale}x.png"));
            using var file = File.Create(path);
            encoder.Save(file);
        });
    }

    [Fact]
    public void The_labels_follow_Aa_and_the_variants_row_over_a_field_does_not_make_the_panel_taller()
    {
        StaThread.Run(() =>
        {
            var window = new OskWindow(new RecordingLog());
            var model = new OskPanelModel();
            model.Reset(OskExtraRow.Name, length: 0, limit: 20);
            var content = (FrameworkElement)window.Content;

            IReadOnlyList<string> Draw()
            {
                window.Present(model.View);
                content.Measure(new Size(PanelWidth, double.PositiveInfinity));
                content.Arrange(new Rect(content.DesiredSize));
                content.UpdateLayout();
                Assert.Equal(PanelHeight, (int)content.DesiredSize.Height);
                return [.. Labels(content)];
            }

            Assert.Contains("Q", Draw());

            // One letter is typed: Aa goes off.
            model.Apply(Press(ActionPhase.Press));
            var lower = Draw();
            Assert.Contains("q", lower);
            Assert.DoesNotContain("Q", lower);

            // The variants of "a" over the field.
            model.Apply(new Action(ActionKind.Down, ActionPhase.Press, ActionSource.Remote, 1));
            model.Apply(Press(ActionPhase.Long));
            Assert.True(model.View.VariantsOpen);
            Assert.Contains("ą", Draw());
            Assert.Equal(Visibility.Collapsed, ((Border)window.FindName("ExtraRowHost")).Visibility);
        });
    }

    private static Action Press(ActionPhase phase) => new(ActionKind.Ok, phase, ActionSource.Remote, 1);

    private static IEnumerable<string> Labels(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            // The window is never shown, so IsVisible says nothing: a collapsed or hidden element is skipped by its own property.
            if (child is UIElement { Visibility: not Visibility.Visible })
            {
                continue;
            }

            if (child is TextBlock text)
            {
                yield return text.Text;
            }

            foreach (var label in Labels(child))
            {
                yield return label;
            }
        }
    }
}
