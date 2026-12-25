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

    // Ticket 2.2: the address row of the field of a website, in both languages at the three scales.
    [Theory]
    [InlineData(SettingsLanguage.Pl, 1.0)]
    [InlineData(SettingsLanguage.Pl, 1.5)]
    [InlineData(SettingsLanguage.Pl, 3.0)]
    [InlineData(SettingsLanguage.En, 1.0)]
    [InlineData(SettingsLanguage.En, 1.5)]
    [InlineData(SettingsLanguage.En, 3.0)]
    public void The_panel_with_the_address_row_is_drawn_with_nine_keys_that_hold_their_texts(SettingsLanguage language, double scale)
    {
        StaThread.Run(() =>
        {
            var window = new OskWindow(new RecordingLog());
            window.SetLanguage(language);
            var model = new OskPanelModel();
            model.Reset(OskExtraRow.Address, length: 0, limit: 2048, language: language);
            window.Present(model.View);

            var content = (FrameworkElement)window.Content;
            content.Measure(new Size(PanelWidth, double.PositiveInfinity));
            content.Arrange(new Rect(content.DesiredSize));
            content.UpdateLayout();
            Assert.Equal((PanelWidth, PanelHeight), ((int)content.DesiredSize.Width, (int)content.DesiredSize.Height));

            var host = (Border)window.FindName("ExtraRowHost");
            Assert.Equal(Visibility.Visible, host.Visibility);
            var keys = ((StackPanel)host.Child).Children.Cast<FrameworkElement>().ToArray();
            Assert.Equal(9, keys.Length);
            var labels = keys.Select(key => Assert.Single(Texts(key))).ToArray();
            Assert.Equal(model.View.ExtraKeys.Select(key => key.Text), labels.Select(label => label.Text));
            foreach (var (key, label) in keys.Zip(labels))
            {
                var bounds = label.TransformToAncestor(key).TransformBounds(new Rect(new Point(), label.RenderSize));
                Assert.True(
                    bounds.Left >= 0 && bounds.Right <= key.ActualWidth && label.DesiredSize.Width <= key.ActualWidth,
                    $"{label.Text} is {bounds.Width} wide at {bounds.Left} in a key of {key.ActualWidth}");
            }

            var bitmap = new RenderTargetBitmap((int)(PanelWidth * scale), (int)(PanelHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            var name = string.Create(CultureInfo.InvariantCulture, $"address-row-{language.ToString().ToLowerInvariant()}-{scale}x.png");
            using var file = File.Create(Path.Combine(Folder(), name));
            encoder.Save(file);
        });
    }

    // Ticket 2.2: the app has one window, and the signs of an address are the same keys in both languages.
    [Fact]
    public void One_window_draws_the_address_row_again_after_a_change_of_the_language()
    {
        StaThread.Run(() =>
        {
            var window = new OskWindow(new RecordingLog());
            var model = new OskPanelModel();
            foreach (var language in new[] { SettingsLanguage.Pl, SettingsLanguage.En, SettingsLanguage.Pl })
            {
                window.SetLanguage(language);
                model.Reset(OskExtraRow.Address, length: 0, limit: 2048, language: language);
                window.Present(model.View);

                var row = (StackPanel)((Border)window.FindName("ExtraRowHost")).Child;
                Assert.Equal(
                    model.View.ExtraKeys.Select(key => key.Text),
                    row.Children.Cast<FrameworkElement>().Select(key => Assert.Single(Texts(key)).Text));
            }
        });
    }

    // Ticket 2.2: the form of a website opens the address and then the name in the one window, in both layers. Each fill of the row gives the keys of the view, and
    // the visuals that several rows share keep no old focus.
    [Fact]
    public void One_window_draws_each_row_and_layer_with_one_focus()
    {
        StaThread.Run(() =>
        {
            var window = new OskWindow(new RecordingLog());
            var model = new OskPanelModel();
            var focusedStyle = window.FindResource("OskKeyFocusedStyle");

            Border[] Draw(int count)
            {
                window.Present(model.View);
                var host = (Border)window.FindName("ExtraRowHost");
                Assert.Equal(Visibility.Visible, host.Visibility);
                var keys = ((StackPanel)host.Child).Children.Cast<Border>().ToArray();
                Assert.Equal(count, keys.Length);
                Assert.All(model.View.ExtraKeys, key => Assert.Equal(model.Layer, key.Layer));
                Assert.Equal(model.View.ExtraKeys.Select(key => key.Text ?? "Aa"), keys.Select(key => Assert.Single(Texts(key)).Text));
                Assert.Equal(model.View.ExtraKeys.Select(key => key == model.View.Focus), keys.Select(key => ReferenceEquals(key.Style, focusedStyle)));
                return keys;
            }

            void Step(ActionKind kind) => model.Apply(new Action(kind, ActionPhase.Press, ActionSource.Remote, 1));

            foreach (var language in new[] { SettingsLanguage.Pl, SettingsLanguage.En, SettingsLanguage.Pl })
            {
                window.SetLanguage(language);
                model.Reset(OskExtraRow.Address, length: 0, limit: 2048, language: language);
                Draw(9);
                Step(ActionKind.Up);
                Assert.Contains(model.View.Focus, model.View.ExtraKeys);
                var letters = Draw(9);

                // The focus was in the row when the keyboard closed; the next show starts on a letter.
                model.Reset(OskExtraRow.Address, length: 0, limit: 2048, language: language);
                Assert.Equal(letters, Draw(9));

                for (var i = 0; i < 12 && model.View.Focus.Kind != OskKeyKind.Layer; i++)
                {
                    Step(i < 3 ? ActionKind.Down : ActionKind.Left);
                }

                Step(ActionKind.Ok);
                Assert.Equal(OskLayer.Symbols, model.Layer);
                Assert.Empty(letters.Intersect(Draw(9)));

                model.Reset(OskExtraRow.Name, length: 0, limit: 40);
                Draw(4);
            }
        });
    }

    [Fact]
    public void The_english_panel_is_drawn_with_Delete_Space_and_Done_inside_their_keys()
    {
        StaThread.Run(() =>
        {
            var window = new OskWindow(new RecordingLog());
            window.SetLanguage(SettingsLanguage.En);
            var model = new OskPanelModel();
            model.Reset(OskExtraRow.Name, length: 0, limit: 20);
            window.Present(model.View);

            var content = (FrameworkElement)window.Content;
            content.Measure(new Size(PanelWidth, PanelHeight));
            content.Arrange(new Rect(0, 0, PanelWidth, PanelHeight));
            content.UpdateLayout();

            var texts = Texts(content).ToArray();
            foreach (var word in new[] { "Delete", "Space", "Done" })
            {
                var label = Assert.Single(texts, text => text.Text == word);
                var key = KeyOf(label);
                var bounds = label.TransformToAncestor(key).TransformBounds(new Rect(new Point(), label.RenderSize));
                Assert.True(
                    bounds.Left >= 0 && bounds.Right <= key.ActualWidth && label.DesiredSize.Width <= key.ActualWidth,
                    $"{word} is {bounds.Width} wide at {bounds.Left} in a key of {key.ActualWidth}");
            }

            Assert.DoesNotContain(texts, text => text.Text is "Usuń" or "Spacja" or "Gotowe");

            var bitmap = new RenderTargetBitmap(PanelWidth, PanelHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(Folder(), "name-row-en-1x.png"));
            encoder.Save(file);
        });
    }

    [Fact]
    public void The_hint_and_the_labels_change_in_place_with_the_language()
    {
        StaThread.Run(() =>
        {
            var window = new OskWindow(new RecordingLog());
            window.Present(new OskPanelModel().View);
            var hint = (TextBlock)window.FindName("HintText");
            var content = (FrameworkElement)window.Content;
            content.Measure(new Size(PanelWidth, double.PositiveInfinity));
            content.Arrange(new Rect(content.DesiredSize));
            content.UpdateLayout();
            var before = Texts(content).ToArray();
            Assert.Equal("Tu nie ma pola do pisania. Gotowe zamyka klawiaturę.", hint.Text);

            window.SetLanguage(SettingsLanguage.En);

            Assert.Equal("There is no text field here. Done closes the keyboard.", hint.Text);
            // The same elements: only their texts change.
            Assert.Equal(before, Texts(content).ToArray());
            Assert.Contains("Delete", Labels(content));
            window.SetLanguage(SettingsLanguage.Pl);
            Assert.Contains("Usuń", Labels(content));
        });
    }

    private static IEnumerable<TextBlock> Texts(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is TextBlock text)
            {
                yield return text;
            }

            foreach (var found in Texts(child))
            {
                yield return found;
            }
        }
    }

    /// <summary>The key that holds a label: the nearest <see cref="Border"/> above it.</summary>
    private static Border KeyOf(DependencyObject label)
    {
        var parent = VisualTreeHelper.GetParent(label);
        while (parent is not Border)
        {
            parent = VisualTreeHelper.GetParent(parent!);
        }

        return (Border)parent;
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
