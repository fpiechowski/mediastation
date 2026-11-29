using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Tests;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.25 (AD-9, "Wskazówka bez pola"): the hint line of the keyboard without a field on the real keyboard window, and the two static Roboto Flex faces the
/// panel draws its text with. The window grows upward by the row of the hint like it does by the variants row, the open variants row takes the place of the hint,
/// and the hint never takes a key's place or the focus. Which face WPF really picks from the pack URI is not decided here (the test host has no pack of the app);
/// the live check shows it (<c>oskFont</c> says <c>loadedBody</c>, and the screenshot shows the line).
/// </summary>
[Collection("ForegroundHarness")]
[Trait("Category", "Desktop")]
public class OskWindowHintTests
{
    private const double VariantsRowHeight = 86;
    private const double StageWidth = 1696;

    private static OskView View(bool hint, bool variants = false, bool hintSlot = false)
    {
        var model = new OskPanelModel();
        if (variants)
        {
            // A long OK on "a" (first key of the second row) opens its variants row, as the panel does.
            model.Apply(new Action(ActionKind.Down, ActionPhase.Press, ActionSource.Remote, 1));
            model.Apply(new Action(ActionKind.Ok, ActionPhase.Long, ActionSource.Remote, 2));
            Assert.True(model.View.VariantsOpen);
        }

        return model.View with { Hint = hint, HintSlot = hintSlot };
    }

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

    /// <summary>Window height in stage pixels: the window is the panel scaled by the width it has, so the stage height is height divided by that scale.</summary>
    private static double StageHeight(OskWindow window) => window.Height / (window.Width / StageWidth);

    [Fact]
    public void The_hint_makes_the_window_taller_by_the_row_of_the_variants_and_clearing_it_gives_the_height_back()
    {
        WithWindow(window =>
        {
            window.Present(View(hint: false));
            var closed = StageHeight(window);
            Assert.Equal(Visibility.Collapsed, window.HintText.Visibility);

            window.Present(View(hint: true));
            var hinted = StageHeight(window);
            window.UpdateLayout();

            Assert.Equal(VariantsRowHeight, hinted - closed, 2);
            Assert.Equal(Visibility.Visible, window.HintText.Visibility);

            window.Present(View(hint: false));
            Assert.Equal(closed, StageHeight(window), 2);
            Assert.Equal(Visibility.Collapsed, window.HintText.Visibility);
        });
    }

    [Fact]
    public void A_late_target_removes_the_hint_line_but_the_strip_stays_so_the_window_keeps_its_height_and_place()
    {
        // DW-300: the cursor clip is a rectangle inside the window, so a window that shrinks under a cursor at the hint row would pull the cursor onto a key.
        WithWindow(window =>
        {
            window.Present(View(hint: true, hintSlot: true));
            var hinted = window.Height;
            var top = window.Top;
            var hintedRectangle = (window.Left, window.Top, window.Width, window.Height);
            Assert.Equal(Visibility.Visible, window.HintText.Visibility);

            window.Present(View(hint: false, hintSlot: true));
            window.UpdateLayout();

            Assert.Equal(Visibility.Collapsed, window.HintText.Visibility);
            Assert.Equal(hinted, window.Height, 2);
            Assert.Equal(top, window.Top, 2);
            Assert.Equal(hintedRectangle, (window.Left, window.Top, window.Width, window.Height));
        });
    }

    [Fact]
    public void The_variants_row_opens_in_the_reserved_strip_after_the_hint_went_without_changing_the_window()
    {
        WithWindow(window =>
        {
            window.Present(View(hint: true, hintSlot: true));
            var height = window.Height;
            var top = window.Top;

            window.Present(View(hint: false, variants: true, hintSlot: true));
            Assert.Equal(Visibility.Visible, window.VariantsHost.Visibility);
            Assert.Equal(height, window.Height, 2);
            Assert.Equal(top, window.Top, 2);

            window.Present(View(hint: false, hintSlot: true));
            Assert.Equal(Visibility.Collapsed, window.VariantsHost.Visibility);
            Assert.Equal(height, window.Height, 2);
        });
    }

    [Fact]
    public void The_strip_goes_with_the_show_and_the_window_gets_its_height_back()
    {
        WithWindow(window =>
        {
            window.Present(View(hint: false));
            var closed = window.Height;
            window.Present(View(hint: true, hintSlot: true));
            window.Present(View(hint: false, hintSlot: true));

            window.Present(View(hint: false));

            Assert.Equal(closed, window.Height, 2);
        });
    }

    [Fact]
    public void The_window_grows_upward_from_the_same_bottom_edge()
    {
        WithWindow(window =>
        {
            window.Present(View(hint: false));
            var bottom = window.Top + window.Height;

            window.Present(View(hint: true));

            Assert.Equal(bottom, window.Top + window.Height, 2);
        });
    }

    [Fact]
    public void An_open_variants_row_takes_the_place_of_the_hint_without_moving_the_window_and_gives_it_back()
    {
        WithWindow(window =>
        {
            window.Present(View(hint: true));
            var hinted = window.Height;
            var top = window.Top;

            window.Present(View(hint: true, variants: true));
            Assert.Equal(Visibility.Collapsed, window.HintText.Visibility);
            Assert.Equal(Visibility.Visible, window.VariantsHost.Visibility);
            Assert.Equal(hinted, window.Height, 2);
            Assert.Equal(top, window.Top, 2);

            window.Present(View(hint: true));
            Assert.Equal(Visibility.Visible, window.HintText.Visibility);
            Assert.Equal(Visibility.Collapsed, window.VariantsHost.Visibility);
            Assert.Equal(hinted, window.Height, 2);
        });
    }

    [Fact]
    public void The_hint_is_drawn_in_the_slot_of_the_variants_row_and_is_no_key()
    {
        WithWindow(window =>
        {
            window.Present(View(hint: true));
            window.UpdateLayout();

            // The slot above the rows holds the hint at the height of the variants row, and no key is at its center, so the cursor over it moves no focus.
            Assert.Equal(VariantsRowHeight, window.HintText.ActualHeight, 2);
            var center = window.HintText.TransformToAncestor(window).Transform(new Point(window.HintText.ActualWidth / 2, window.HintText.ActualHeight / 2));
            Assert.Null(window.KeyAt(center));
            Assert.False(window.HintText.Focusable);
            Assert.Single(window.Rows.Children.OfType<System.Windows.Controls.Grid>());
        });
    }

    [Theory]
    [InlineData("RobotoFlex-Medium.ttf", 500)]
    [InlineData("RobotoFlex-Regular.ttf", 400)]
    public void The_static_faces_are_one_family_told_apart_by_weight(string file, int weight)
    {
        var path = FontFile(file);

        var glyphs = new GlyphTypeface(new Uri(path));

        Assert.Equal("Roboto Flex", glyphs.Win32FamilyNames[CultureInfo.GetCultureInfo("en-US")]);
        Assert.Equal(weight, glyphs.Weight.ToOpenTypeWeight());
        Assert.True(glyphs.CharacterToGlyphMap.ContainsKey('ł'));
        Assert.True(glyphs.CharacterToGlyphMap.ContainsKey('ż'));
        Assert.True(glyphs.CharacterToGlyphMap.ContainsKey('.'));
    }

    [Fact]
    public void Wpf_resolves_the_family_to_the_regular_face_for_normal_and_to_the_medium_face_for_medium()
    {
        StaThread.Run(() =>
        {
            // The folder of the two files as a family, the way the pack URI of the panel names it: one family name, the face told apart by the weight.
            var folder = new Uri(Path.GetDirectoryName(FontFile("RobotoFlex-Medium.ttf"))! + Path.DirectorySeparatorChar);
            var family = new FontFamily(folder, "./#Roboto Flex");

            foreach (var (weight, file, opentype) in new[] { (FontWeights.Normal, "RobotoFlex-Regular.ttf", 400), (FontWeights.Medium, "RobotoFlex-Medium.ttf", 500) })
            {
                Assert.True(new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal).TryGetGlyphTypeface(out var glyphs), file);
                Assert.EndsWith(file, glyphs.FontUri.LocalPath, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(opentype, glyphs.Weight.ToOpenTypeWeight());
            }
        });
    }

    private static string FontFile(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "MediaStation.App", "Resources", "Fonts", name);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException(name);
    }
}
