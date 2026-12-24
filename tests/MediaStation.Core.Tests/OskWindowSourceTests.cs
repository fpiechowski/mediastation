using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MediaStation.App.Shell;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.4 (AD-9, AD-2 exception): the source of the keyboard window is held to the rules that a unit test can read: the token dictionary equals the
/// frontmatter of <c>DESIGN.md</c>, no other file of the window holds a color or a size, and the window files have no child window type, no <c>Button</c>,
/// no <c>Owner</c>, and no way to show, hide or activate the window (AD-14, AD-15). The WPF window itself needs a desktop, so it is exercised by the
/// live check; this reads the files.
/// </summary>
public partial class OskWindowSourceTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Nie znaleziono MediaStation.slnx.");
    }

    private static string AppFile(params string[] parts) => Path.Combine([RepoRoot(), "src", "MediaStation.App", .. parts]);

    private static readonly string[] WindowFiles =
    [
        Path.Combine("Shell", "OskWindow.xaml"),
        Path.Combine("Shell", "OskWindow.xaml.cs"),
        Path.Combine("Platform", "Window", "OskWindowChrome.cs"),
    ];

    // ── DESIGN.md frontmatter ────────────────────────────────────────────────

    /// <summary>The frontmatter of DESIGN.md flattened to <c>colors.surface</c>, <c>components.button.height</c>, ... by its indentation.</summary>
    private static Dictionary<string, string> DesignTokens()
    {
        var path = Path.Combine(RepoRoot(), "_bmad-output", "initiative-mediastation-mvp", "ux-mediastation", "DESIGN.md");
        var lines = File.ReadAllLines(path);
        Assert.Equal("---", lines[0]);
        var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
        var stack = new List<(int Indent, string Key)>();
        foreach (var line in lines.Skip(1).TakeWhile(l => l != "---"))
        {
            var match = FrontmatterLine().Match(line);
            if (!match.Success)
            {
                continue;
            }

            var indent = match.Groups["indent"].Length;
            var key = match.Groups["key"].Value.Trim('\'', '"');
            var value = match.Groups["value"].Value.Trim().Trim('\'', '"');
            while (stack.Count > 0 && stack[^1].Indent >= indent)
            {
                stack.RemoveAt(stack.Count - 1);
            }

            stack.Add((indent, key));
            if (value.Length > 0)
            {
                tokens[string.Join('.', stack.Select(s => s.Key))] = value;
            }
        }

        return tokens;
    }

    [GeneratedRegex(@"^(?<indent> *)(?<key>[^:#\s][^:]*):(?: +(?<value>.*))?$")]
    private static partial Regex FrontmatterLine();

    private static Dictionary<string, XElement> Dictionary()
    {
        var document = XDocument.Load(AppFile("Shell", "OskResources.xaml"));
        return document.Root!.Elements().Where(e => e.Attribute(Xaml + "Key") is not null).ToDictionary(e => (string)e.Attribute(Xaml + "Key")!, StringComparer.Ordinal);
    }

    private static double Number(Dictionary<string, XElement> dictionary, string key) =>
        double.Parse(dictionary[key].Value.Trim(), CultureInfo.InvariantCulture);

    private static double Pixels(string token) => double.Parse(token.Replace("px", string.Empty, StringComparison.Ordinal), CultureInfo.InvariantCulture);

    /// <summary>#RRGGBB of the frontmatter as #AARRGGBB of XAML (opaque).</summary>
    private static string Argb(string rgb) => "#FF" + rgb.TrimStart('#').ToUpperInvariant();

    [Theory]
    [InlineData("colors.surface", "OskSurfaceColor")]
    [InlineData("colors.surface-2", "OskKeyColor")]
    [InlineData("colors.text", "OskTextColor")]
    [InlineData("colors.text-2", "OskText2Color")]
    [InlineData("colors.text-3", "OskText3Color")]
    [InlineData("colors.line", "OskLineColor")]
    [InlineData("colors.focus", "OskFocusColor")]
    [InlineData("colors.focus-ink", "OskFocusInkColor")]
    public void Color_tokens_equal_the_design_frontmatter_as_argb(string token, string key)
    {
        Assert.Equal(Argb(DesignTokens()[token]), Dictionary()[key].Value.Trim());
    }

    [Fact]
    public void Brushes_use_the_color_tokens_and_the_focus_pill_inverts_them()
    {
        var dictionary = Dictionary();

        Assert.Equal("{StaticResource OskSurfaceColor}", (string)dictionary["OskSurface"].Attribute("Color")!);
        Assert.Equal("{StaticResource OskKeyColor}", (string)dictionary["OskKey"].Attribute("Color")!);
        Assert.Equal("{StaticResource OskFocusColor}", (string)dictionary["OskFocus"].Attribute("Color")!);
        Assert.Equal("{StaticResource OskText2Color}", (string)dictionary["OskText2"].Attribute("Color")!);
        Assert.Equal("{StaticResource OskText3Color}", (string)dictionary["OskText3"].Attribute("Color")!);
        Assert.Equal("{StaticResource OskLineColor}", (string)dictionary["OskLine"].Attribute("Color")!);

        // components.focus-pill: focus fill, focus-ink text and icon.
        var pill = DesignTokens();
        Assert.Equal("{colors.focus}", pill["components.focus-pill.background"]);
        Assert.Equal("{colors.focus-ink}", pill["components.focus-pill.textColor"]);
        Assert.Equal("{colors.focus-ink}", pill["components.focus-pill.iconColor"]);
        Assert.Equal("OskFocus", StyleSetter(dictionary, "OskKeyFocusedStyle", "Background"));
        Assert.Equal("OskFocusInk", StyleSetter(dictionary, "OskLabelFocusedStyle", "Foreground"));
        Assert.Equal("OskFocusInk", StyleSetter(dictionary, "OskIconFocusedStyle", "Fill"));
        Assert.Equal("OskFocusInk", StyleSetter(dictionary, "OskStrokeIconFocusedStyle", "Stroke"));
        Assert.Equal("OskFocusInk", StyleSetter(dictionary, "OskVariantMarkFocusedStyle", "Fill"));
    }

    [Fact]
    public void The_special_keys_the_variants_mark_and_the_pressed_source_key_use_text_2_text_3_and_line()
    {
        var dictionary = Dictionary();

        // DESIGN.md: text-3 is the variants mark, line is the separator of the row; the mockup colors "Spacja" text-2 and the key a row came from line.
        Assert.Equal("OskText3", StyleSetter(dictionary, "OskVariantMarkStyle", "Fill"));
        Assert.Equal("OskText2", StyleSetter(dictionary, "OskMutedLabelStyle", "Foreground"));
        Assert.Equal("OskText2", StyleSetter(dictionary, "OskStrokeIconMutedStyle", "Stroke"));
        Assert.Equal("OskLine", StyleSetter(dictionary, "OskKeySourceStyle", "Background"));
        Assert.Equal("OskText", StyleSetter(dictionary, "OskStrokeIconStyle", "Stroke"));
        Assert.Equal("{colors.text-3}", DesignTokens()["components.osk-key.variantMark"]);
        Assert.Contains("{StaticResource OskLine}", File.ReadAllText(AppFile("Shell", "OskWindow.xaml")), StringComparison.Ordinal);
    }

    private static string StyleSetter(Dictionary<string, XElement> dictionary, string style, string property)
    {
        var value = dictionary[style].Elements(Presentation + "Setter").Single(s => (string)s.Attribute("Property")! == property).Attribute("Value")!.Value;
        return Regex.Match(value, @"\{StaticResource (?<key>\w+)\}").Groups["key"].Value;
    }

    [Fact]
    public void Radii_spacing_and_key_height_equal_the_design_frontmatter()
    {
        var tokens = DesignTokens();
        var dictionary = Dictionary();

        Assert.Equal(Pixels(tokens["rounded.tile"]), double.Parse(dictionary["OskPanelRadius"].Value.Trim(), CultureInfo.InvariantCulture));
        Assert.Equal(Pixels(tokens["spacing.gutter"]), Number(dictionary, "OskGutter"));
        Assert.Equal(Pixels(tokens["spacing.title-safe-y"]), Number(dictionary, "OskSafeY"));
        Assert.Equal(Pixels(tokens["spacing.5"]), double.Parse(dictionary["OskPanelPadding"].Value.Trim(), CultureInfo.InvariantCulture));
        Assert.Equal(Pixels(tokens["components.button.height"]), Number(dictionary, "OskKeyHeight"));
        Assert.Equal($"0,0,0,{Pixels(tokens["spacing.2"]).ToString(CultureInfo.InvariantCulture)}", dictionary["OskRowGap"].Value.Trim());
        Assert.Equal($"{(Pixels(tokens["spacing.2"]) / 2).ToString(CultureInfo.InvariantCulture)},0,{(Pixels(tokens["spacing.2"]) / 2).ToString(CultureInfo.InvariantCulture)},0", dictionary["OskKeyGapMargin"].Value.Trim());
    }

    [Fact]
    public void The_key_radius_is_the_css_clamp_of_rounded_full_to_half_the_key_height()
    {
        var tokens = DesignTokens();
        var dictionary = Dictionary();

        // One number: the same radius in every corner (WPF clamps an oversized radius per axis, which makes an ellipse of a key).
        var radius = dictionary["OskKeyRadius"].Value.Trim();
        Assert.DoesNotContain(',', radius);
        var value = double.Parse(radius, CultureInfo.InvariantCulture);

        // {rounded.full} is a radius no key reaches; CSS clamps it to half the shorter side, so a key is a capsule of radius height / 2.
        var half = Number(dictionary, "OskKeyHeight") / 2;
        Assert.True(Pixels(tokens["rounded.full"]) >= half);
        Assert.Equal(Math.Min(Pixels(tokens["rounded.full"]), half), value);
    }

    [Fact]
    public void Only_the_key_style_sets_the_key_radius_and_the_focus_and_source_styles_inherit_it()
    {
        var dictionary = Dictionary();
        var window = File.ReadAllText(AppFile("Shell", "OskWindow.xaml"));
        var code = File.ReadAllText(AppFile("Shell", "OskWindow.xaml.cs"));

        Assert.Equal("OskKeyRadius", StyleSetter(dictionary, "OskKeyStyle", "CornerRadius"));
        foreach (var style in new[] { "OskKeyFocusedStyle", "OskKeySourceStyle" })
        {
            Assert.Equal("{StaticResource OskKeyStyle}", (string)dictionary[style].Attribute("BasedOn")!);
            Assert.DoesNotContain(dictionary[style].Elements(Presentation + "Setter"), s => (string)s.Attribute("Property")! == "CornerRadius");
        }

        // The key radius is used by that one style: no other style, and no file of the window, holds it or a radius of its own.
        var users = dictionary.Where(entry => entry.Key != "OskKeyRadius" && entry.Value.DescendantsAndSelf().Any(d => d.Attributes().Any(a => a.Value.Contains("OskKeyRadius", StringComparison.Ordinal))))
            .Select(entry => entry.Key)
            .ToArray();
        Assert.Equal(["OskKeyStyle"], users);
        Assert.DoesNotContain("OskKeyRadius", window, StringComparison.Ordinal);
        Assert.DoesNotContain("OskKeyRadius", code, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"CornerRadius\s*=\s*""\s*\d", window);
    }

    [Fact]
    public void The_variants_mark_stays_inside_the_capsule_of_the_key()
    {
        var dictionary = Dictionary();
        var height = Number(dictionary, "OskKeyHeight");
        var radius = double.Parse(dictionary["OskKeyRadius"].Value.Trim(), CultureInfo.InvariantCulture);
        var size = Number(dictionary, "OskVariantMarkSize");
        var margin = dictionary["OskVariantMarkMargin"].Value.Trim().Split(',').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();

        // The mark is a dot in the top right corner: Right and Top aligned, margin left, top, right, bottom.
        Assert.Equal("Right", StyleProperty(dictionary, "OskVariantMarkStyle", "HorizontalAlignment"));
        Assert.Equal("Top", StyleProperty(dictionary, "OskVariantMarkStyle", "VerticalAlignment"));
        Assert.Equal(4, margin.Length);

        // The right half circle is centered on (W - r, height / 2); the box of the mark is inside the capsule when all four of its corners are.
        foreach (var right in new[] { margin[2], margin[2] + size })
        {
            foreach (var top in new[] { margin[1], margin[1] + size })
            {
                var dx = radius - right;
                var dy = (height / 2) - top;
                Assert.True(Math.Sqrt((dx * dx) + (dy * dy)) <= radius, $"the corner of the mark {right} from the right and {top} from the top is outside the capsule");
            }
        }
    }

    private static string StyleProperty(Dictionary<string, XElement> dictionary, string style, string property) =>
        dictionary[style].Elements(Presentation + "Setter").Single(s => (string)s.Attribute("Property")! == property).Attribute("Value")!.Value;

    [Fact]
    public void Typography_equals_the_tab_and_button_tokens_with_roboto_flex_medium()
    {
        var tokens = DesignTokens();
        var dictionary = Dictionary();

        Assert.Equal(Pixels(tokens["typography.tab.fontSize"]), Number(dictionary, "OskLetterFontSize"));
        Assert.Equal(Pixels(tokens["typography.button.fontSize"]), Number(dictionary, "OskSpecialFontSize"));
        Assert.Equal("500", tokens["typography.tab.fontWeight"]);
        Assert.Equal("500", tokens["typography.button.fontWeight"]);
        Assert.Equal("Medium", dictionary["OskFontWeight"].Value.Trim());
        Assert.Equal("Roboto Flex", tokens["typography.tab.fontFamily"]);
        Assert.EndsWith("#Roboto Flex", dictionary["OskFontFamily"].Value.Trim(), StringComparison.Ordinal);
    }

    [Fact]
    public void Body_typography_of_the_hint_equals_the_design_token_with_roboto_flex_regular()
    {
        var tokens = DesignTokens();
        var dictionary = Dictionary();

        Assert.Equal(Pixels(tokens["typography.body.fontSize"]), Number(dictionary, "OskBodyFontSize"));
        Assert.Equal("400", tokens["typography.body.fontWeight"]);
        Assert.Equal("Normal", dictionary["OskBodyFontWeight"].Value.Trim());
        Assert.Equal("Roboto Flex", tokens["typography.body.fontFamily"]);
        Assert.EndsWith("#Roboto Flex", dictionary["OskBodyFontFamily"].Value.Trim(), StringComparison.Ordinal);
        Assert.Equal(dictionary["OskFontFamily"].Value.Trim(), dictionary["OskBodyFontFamily"].Value.Trim());
        Assert.Equal(double.Parse(tokens["typography.body.lineHeight"], CultureInfo.InvariantCulture) * Number(dictionary, "OskBodyFontSize"), Number(dictionary, "OskBodyLineHeight"), 6);
    }

    [Fact]
    public void The_hint_style_follows_osk_hint_text_2_body_no_background_and_no_focus()
    {
        var tokens = DesignTokens();
        var dictionary = Dictionary();

        Assert.Equal("{colors.text-2}", tokens["components.osk-hint.textColor"]);
        Assert.Equal("{typography.body}", tokens["components.osk-hint.typography"]);
        Assert.Equal("OskText2", StyleSetter(dictionary, "OskHintStyle", "Foreground"));
        Assert.Equal("OskBodyFontFamily", StyleSetter(dictionary, "OskHintStyle", "FontFamily"));
        Assert.Equal("OskBodyFontWeight", StyleSetter(dictionary, "OskHintStyle", "FontWeight"));
        Assert.Equal("OskBodyFontSize", StyleSetter(dictionary, "OskHintStyle", "FontSize"));
        Assert.Equal("OskBodyLineHeight", StyleSetter(dictionary, "OskHintStyle", "LineHeight"));
        Assert.DoesNotContain(dictionary["OskHintStyle"].Elements(Presentation + "Setter"), setter => (string)setter.Attribute("Property")! is "Background" or "BorderBrush");
        Assert.Equal("False", StyleProperty(dictionary, "OskHintStyle", "Focusable"));
    }

    [Fact]
    public void The_hint_has_the_height_of_the_variants_row_and_starts_at_the_left_edge_of_the_first_key()
    {
        var tokens = DesignTokens();
        var dictionary = Dictionary();
        var padding = Pixels(tokens["spacing.5"]);

        Assert.Equal(Number(dictionary, "OskVariantsRowHeight"), Number(dictionary, "OskHintHeight"));

        // The top row is centered in the panel, each key with half the gap on both sides: the left edge of its first key is where the line starts.
        var row = OskPanelModel.Rows[0];
        var width = row.Sum(key => key.Width + OskPanelModel.KeyGap);
        var left = ((Number(dictionary, "OskPanelWidth") - (2 * padding) - width) / 2) + (OskPanelModel.KeyGap / 2);
        var inset = dictionary["OskHintPadding"].Value.Trim().Split(',').Select(value => double.Parse(value, CultureInfo.InvariantCulture)).ToArray();
        Assert.Equal(left, inset[0]);
        Assert.Equal("{StaticResource OskHintPadding}", StyleProperty(dictionary, "OskHintStyle", "Padding"));

        // The line sits on the center of a key row: the line height inside the 56 of a key.
        Assert.Equal((Number(dictionary, "OskKeyHeight") - Number(dictionary, "OskBodyLineHeight")) / 2, inset[1], 0);
    }

    [Fact]
    public void The_hint_is_declared_in_the_slot_of_the_variants_row_beside_it_in_xaml_with_a_constant_text()
    {
        var document = XDocument.Load(AppFile("Shell", "OskWindow.xaml"));
        var rows = document.Descendants(Presentation + "StackPanel").Single(e => (string?)e.Attribute(Xaml + "Name") == "Rows");
        var slot = rows.Elements().First();
        var hint = slot.Elements(Presentation + "TextBlock").Single();

        Assert.Equal("Grid", slot.Name.LocalName);
        Assert.Equal("HintText", (string)hint.Attribute(Xaml + "Name")!);
        // The extra row of a field of the Shell shares the slot (ticket 1.7).
        Assert.Equal(["ExtraRowHost", "VariantsHost"], slot.Elements(Presentation + "Border").Select(border => (string)border.Attribute(Xaml + "Name")!));
        Assert.Equal("False", (string)hint.Attribute("Focusable")!);
        Assert.Equal("{StaticResource OskHintStyle}", (string)hint.Attribute("Style")!);
        Assert.Equal("Collapsed", (string)hint.Attribute("Visibility")!);
        // The window sets the text in the current language (AD-26), so the XAML has none.
        Assert.Null(hint.Attribute("Text"));
        Assert.Null(hint.Attribute("Background"));
    }

    [Fact]
    public void Panel_geometry_follows_the_stage_the_gutter_and_the_mockup_rows()
    {
        var tokens = DesignTokens();
        var dictionary = Dictionary();
        var stage = File.ReadAllText(Path.Combine(RepoRoot(), "web", "shell", "src", "stage.ts"));

        // The stage of the shell (stageFit, used by fitStage; backlog-27 moved the constants from main.tsx to stage.ts) and the panel "full width minus the gutter,
        // bottom at the title-safe margin".
        Assert.Equal(Number(dictionary, "OskStageWidth"), double.Parse(Regex.Match(stage, @"STAGE_WIDTH = (\d+)").Groups[1].Value, CultureInfo.InvariantCulture));
        Assert.Equal(Number(dictionary, "OskStageHeight"), double.Parse(Regex.Match(stage, @"STAGE_HEIGHT = (\d+)").Groups[1].Value, CultureInfo.InvariantCulture));
        Assert.Equal(Number(dictionary, "OskStageWidth") - (2 * Pixels(tokens["spacing.gutter"])), Number(dictionary, "OskPanelWidth"));

        // The mockup: padding, four rows of keys and three gaps (key-netflix-search-osk.html); both layers have the same four rows.
        var padding = Pixels(tokens["spacing.5"]);
        var gap = Pixels(tokens["spacing.2"]);
        var rows = OskPanelModel.Rows.Count;
        Assert.Equal(rows, OskPanelModel.SymbolLayerRows.Count);
        Assert.Equal((2 * padding) + (rows * Number(dictionary, "OskKeyHeight")) + ((rows - 1) * gap), Number(dictionary, "OskPanelHeight"));

        // The widths that the focus moves are computed with (OskPanelModel) are the ones that are drawn.
        Assert.Equal(OskPanelModel.KeyWidth, Number(dictionary, "OskKeyWidth"));
        Assert.Equal(OskPanelModel.ActionKeyWidth, Number(dictionary, "OskActionKeyWidth"));
        Assert.Equal(OskPanelModel.SpaceKeyWidth, Number(dictionary, "OskSpaceKeyWidth"));
        Assert.Equal(OskPanelModel.DoneKeyWidth, Number(dictionary, "OskDoneKeyWidth"));
        Assert.Equal(OskPanelModel.KeyGap, gap);

        // The widest row of either layer fits inside the panel.
        var widest = new[] { OskLayer.Letters, OskLayer.Symbols }
            .SelectMany(OskPanelModel.RowsOf)
            .Max(row => row.Sum(key => key.Width) + ((row.Count - 1) * gap));
        Assert.True(widest <= Number(dictionary, "OskPanelWidth") - (2 * padding));
    }

    [Fact]
    public void The_variants_row_is_one_key_row_12_of_padding_a_2_separator_and_4_of_margin_over_the_gap_of_the_rows()
    {
        var tokens = DesignTokens();
        var dictionary = Dictionary();
        var gap = Pixels(tokens["spacing.2"]);

        // The mockup (.row.variants: padding-bottom 12, border-bottom 2, margin-bottom 4, and the 12 gap of the column) makes 56 + 12 + 2 + 4 + 12 = 86.
        Assert.Equal(Number(dictionary, "OskKeyHeight") + gap + 2 + 4 + gap, Number(dictionary, "OskVariantsRowHeight"));
        Assert.Equal($"0,0,0,{gap.ToString(CultureInfo.InvariantCulture)}", dictionary["OskVariantsPadding"].Value.Trim());
        Assert.Equal($"0,0,0,{(4 + gap).ToString(CultureInfo.InvariantCulture)}", dictionary["OskVariantsMargin"].Value.Trim());
        Assert.Equal("0,0,0,2", dictionary["OskSeparatorThickness"].Value.Trim());
        Assert.Equal(7, Number(dictionary, "OskVariantMarkSize"));
        Assert.Equal("0,10,18,0", dictionary["OskVariantMarkMargin"].Value.Trim());
    }

    [Fact]
    public void The_window_code_gives_the_hint_the_slot_of_the_variants_row_and_the_row_wins()
    {
        var code = Code("Shell/OskWindow.xaml.cs");

        // The hint and the variants row share the slot and its height; the row hides the hint, and the window grows when either is there.
        Assert.Contains("view.Hint && !open", code, StringComparison.Ordinal);
        Assert.Contains("open || view.Hint", code, StringComparison.Ordinal);
        Assert.Contains("OskVariantsRowHeight", code, StringComparison.Ordinal);
    }

    [Fact]
    public void The_window_grows_by_the_variants_row_upward_from_the_same_bottom_edge()
    {
        var dictionary = Dictionary();
        var closed = OskPlacement.Compute(1920, 1080, 1920, 1080, 112, 54, 1696, Number(dictionary, "OskPanelHeight"));
        var open = OskPlacement.Compute(1920, 1080, 1920, 1080, 112, 54, 1696, Number(dictionary, "OskPanelHeight") + Number(dictionary, "OskVariantsRowHeight"));

        Assert.Equal(closed.Top + closed.Height, open.Top + open.Height, 6);
        Assert.Equal(Number(dictionary, "OskVariantsRowHeight"), open.Height - closed.Height, 6);
        Assert.Equal(closed.Width, open.Width);
    }

    [Fact]
    public void The_font_and_its_license_are_in_the_app_resources()
    {
        var project = File.ReadAllText(AppFile("MediaStation.App.csproj"));

        Assert.Contains("<Resource Include=\"Resources\\Fonts\\RobotoFlex-Medium.ttf\" />", project, StringComparison.Ordinal);
        Assert.True(File.Exists(AppFile("Resources", "Fonts", "RobotoFlex-Medium.ttf")));
        Assert.Contains("<Resource Include=\"Resources\\Fonts\\RobotoFlex-Regular.ttf\" />", project, StringComparison.Ordinal);
        Assert.True(File.Exists(AppFile("Resources", "Fonts", "RobotoFlex-Regular.ttf")));
        Assert.Contains("SIL OPEN FONT LICENSE", File.ReadAllText(AppFile("Resources", "Fonts", "OFL.txt")), StringComparison.Ordinal);
        Assert.Contains("Roboto Flex", File.ReadAllText(AppFile("Resources", "Fonts", "OFL.txt")), StringComparison.Ordinal);
    }

    // ── No literals in the other files ───────────────────────────────────────

    private static string Code(string file)
    {
        var text = File.ReadAllText(AppFile(file));
        text = Regex.Replace(text, @"<!--.*?-->", string.Empty, RegexOptions.Singleline);
        if (file.EndsWith(".xaml", StringComparison.Ordinal))
        {
            // The namespaces of a XAML file hold "//"; only its comments go.
            return text;
        }

        text = Regex.Replace(text, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        return Regex.Replace(text, @"//[^\r\n]*", string.Empty);
    }

    [Theory]
    [InlineData("Shell/OskWindow.xaml")]
    [InlineData("Shell/OskWindow.xaml.cs")]
    [InlineData("Platform/Window/OskWindowChrome.cs")]
    public void The_window_files_hold_no_color_literal(string file)
    {
        var code = Code(file);

        Assert.DoesNotMatch(@"#[0-9A-Fa-f]{3,8}\b", code);
        Assert.DoesNotMatch(@"Color\.From|new Color\b|Brushes\.|new SolidColorBrush|Colors\.", code);
    }

    [Theory]
    [InlineData("Shell/OskWindow.xaml")]
    [InlineData("Shell/OskWindow.xaml.cs")]
    [InlineData("Platform/Window/OskWindowChrome.cs")]
    public void The_window_files_hold_no_size_literal(string file)
    {
        var code = Code(file);

        // An attribute or an initializer with a number: Width="12", Height = 12, FontSize="30", new Thickness(4), new CornerRadius(8), Margin="0,0,0,12".
        Assert.DoesNotMatch(@"\b(Width|Height|MinWidth|MinHeight|MaxWidth|MaxHeight|FontSize|Margin|Padding|CornerRadius|BorderThickness|Left|Top)\s*[=]\s*""?-?\d", code);
        Assert.DoesNotMatch(@"new (Thickness|CornerRadius|Size|Point|Rect)\(\s*-?\d", code);
    }

    // ── The window is what AD-9 says it is ───────────────────────────────────

    [Theory]
    [InlineData("Shell/OskWindow.xaml")]
    [InlineData("Shell/OskWindow.xaml.cs")]
    [InlineData("Shell/OskResources.xaml")]
    [InlineData("Platform/Window/OskWindowChrome.cs")]
    public void The_window_files_have_no_child_window_type_no_button_and_no_owner(string file)
    {
        var code = Code(file);

        Assert.DoesNotMatch(@"\b(Button|ToggleButton|RepeatButton|Popup|ToolTip|ContextMenu|Menu|ComboBox|TextBox|ScrollViewer|WebView2|HwndHost|WindowsFormsHost|Frame|ListBox|ListView)\b", code);
        Assert.DoesNotMatch(@"\bOwner\b|\bShowDialog\b|new Window\b", code);
    }

    [Theory]
    [InlineData("Shell/OskWindow.xaml")]
    [InlineData("Shell/OskWindow.xaml.cs")]
    [InlineData("Platform/Window/OskWindowChrome.cs")]
    public void The_window_files_never_show_hide_raise_or_activate_the_window(string file)
    {
        var code = Code(file);

        Assert.DoesNotMatch(@"\.(Show|Hide|Activate|Focus|BringIntoView|Close)\(\)", code);
        Assert.DoesNotMatch(@"\b(Topmost|WindowState|ShowDialog|SetForegroundWindow|SetActiveWindow|SetFocus|ShowWindow|ShowWindowAsync|SetWindowPos|SW_SHOW|BringWindowToTop)\b", code);
    }

    [Fact]
    public void The_window_is_non_activating_opaque_and_without_focusable_keys()
    {
        var window = File.ReadAllText(AppFile("Shell", "OskWindow.xaml"));
        var code = File.ReadAllText(AppFile("Shell", "OskWindow.xaml.cs"));
        var chrome = File.ReadAllText(AppFile("Platform", "Window", "OskWindowChrome.cs"));

        Assert.Contains("ShowActivated=\"False\"", window, StringComparison.Ordinal);
        Assert.Contains("AllowsTransparency=\"False\"", window, StringComparison.Ordinal);
        Assert.Contains("ShowInTaskbar=\"False\"", window, StringComparison.Ordinal);
        Assert.Contains("WS_EX_NOACTIVATE", chrome, StringComparison.Ordinal);
        Assert.Contains("WS_EX_TOOLWINDOW", chrome, StringComparison.Ordinal);
        Assert.Contains("PInvoke.WM_MOUSEACTIVATE", chrome, StringComparison.Ordinal);
        Assert.Contains("MouseActivateNoActivate", chrome, StringComparison.Ordinal);
        Assert.Contains("\"oskWindowActivated\"", chrome, StringComparison.Ordinal);
        Assert.Contains("PInvoke.WM_ACTIVATE", chrome, StringComparison.Ordinal);
        Assert.Contains("PInvoke.WM_NCACTIVATE", chrome, StringComparison.Ordinal);
        Assert.Contains("PInvoke.WM_SETFOCUS", chrome, StringComparison.Ordinal);

        // Every control the window builds is not focusable: the borders and the text of the keys, the icon and the variants mark.
        Assert.Equal(4, Regex.Matches(code, @"Focusable = false").Count);
        Assert.Contains("Focusable=\"False\"", window, StringComparison.Ordinal);
    }

    [Fact]
    public void The_cursor_is_visible_over_the_window_and_the_window_hands_its_mouse_messages_to_the_panel()
    {
        var window = File.ReadAllText(AppFile("Shell", "OskWindow.xaml"));
        var code = Code("Shell/OskWindow.xaml.cs");

        // DW-232: the window had Cursor="None", which hid the pointer over the panel.
        Assert.DoesNotContain("Cursor=", window, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\bCursor\b|\bCursors\.", code);

        // Ticket 8.6 (AD-9, "Wskaźnik"): the window forwards move, press and release of the left button and decides nothing itself.
        Assert.Contains("PreviewMouseMove", code, StringComparison.Ordinal);
        Assert.Contains("PreviewMouseLeftButtonDown", code, StringComparison.Ordinal);
        Assert.Contains("PreviewMouseLeftButtonUp", code, StringComparison.Ordinal);

        // Ticket 8.16 (AD-8, "Przytrzymanie w `osk`"): the cursor leaving the window ends the hold of the button, and the window owns the one-shot timer that measures
        // it, so MouseLeave and the DispatcherTimer are here; MouseEnter and the mouse capture stay out, and the window still decides nothing itself.
        Assert.Matches(@"MouseLeave\s*\+=[^;]*RaisePointer\(OskPointerKind\.Leave", code);
        Assert.Contains("DispatcherTimer", code, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\bMouseEnter\b|\bCaptureMouse\b", code);
    }

    // ── AD-1: the sources that may call DeleteBackward ───────────────────────

    private static string WithoutComments(string text)
    {
        text = Regex.Replace(text, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        return Regex.Replace(text, @"//[^\r\n]*", string.Empty);
    }

    /// <summary>
    /// AD-1: <c>IWebTextSink.DeleteBackward</c> (the <c>Backspace</c> of "Usuń") is called only by the code of the keyboard window: files of
    /// <c>Platform/Window/*Osk*</c> and <c>Shell/Osk*</c>; never by the hosts or the Core, so a page cannot reach it.
    /// </summary>
    [Fact]
    public void Delete_backward_is_called_only_from_the_code_of_the_keyboard_window()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var allowed = new[]
        {
            Path.Combine(src, "MediaStation.App", "Platform", "Window"),
            Path.Combine(src, "MediaStation.App", "Shell"),
        };
        var callers = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => Regex.IsMatch(WithoutComments(File.ReadAllText(f)), @"\.DeleteBackward\("))
            .ToList();

        Assert.NotEmpty(callers);
        Assert.All(callers, file =>
        {
            Assert.Contains(allowed, dir => string.Equals(Path.GetDirectoryName(file), dir, StringComparison.OrdinalIgnoreCase));
            Assert.Contains("Osk", Path.GetFileName(file), StringComparison.Ordinal);
        });
        Assert.Contains(callers, file => Path.GetFileName(file) == "WindowOskPort.cs");
    }

    /// <summary>
    /// AD-9 (review of ticket 8.7): the <c>foreground</c> route types into whatever window is in the foreground, so <c>IForegroundTextSink.TypeText</c> and
    /// <c>EraseBackward</c> are called only by the keyboard port, behind the guards of the panel (current <c>showId</c>, fresh, before <c>HideOsk</c>); never by
    /// the Orchestrator, a host or another adapter.
    /// </summary>
    [Fact]
    public void The_foreground_text_sink_is_called_only_from_the_keyboard_port()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var callers = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => Regex.IsMatch(WithoutComments(File.ReadAllText(f)), @"\.(TypeText|EraseBackward)\("))
            .Select(f => Path.GetRelativePath(src, f))
            .ToList();

        Assert.Equal([Path.Combine("MediaStation.App", "Platform", "Window", "WindowOskPort.cs")], callers);
    }

    [Fact]
    public void The_composition_root_has_the_only_show_of_the_window_and_the_window_manager_has_the_visibility()
    {
        var root = File.ReadAllText(AppFile("CompositionRoot.cs"));
        var executor = File.ReadAllText(AppFile("Platform", "Window", "OskWindowExecutor.cs"));
        var api = File.ReadAllText(AppFile("Platform", "Window", "Win32WindowApi.cs"));

        // The one Show() of the keyboard window is inside the guard of the start (ticket 11.16, DW-235), in the lambda of the `show` stage, between the pragmas.
        Assert.Single(Regex.Matches(root, @"created\.Show\(\)"));
        Assert.DoesNotContain("oskWindow.Show", root, StringComparison.Ordinal);
        Assert.Contains("#pragma warning disable RS0030\n                created.Show();\n#pragma warning restore RS0030".Replace("\n", Environment.NewLine), root, StringComparison.Ordinal);
        Assert.Contains("windowManager.HideOsk(oskHwnd, 0);", root, StringComparison.Ordinal);
        Assert.Contains("_api.ShowOskWindow(hwnd)", executor, StringComparison.Ordinal);
        Assert.Contains("WindowShow.HideOsk", executor, StringComparison.Ordinal);

        // SetWindowPos(HWND_TOPMOST, NOMOVE | NOSIZE | NOACTIVATE | NOOWNERZORDER | SHOWWINDOW | ASYNCWINDOWPOS), as AD-9 names it.
        var show = api[api.IndexOf("public bool ShowOskWindow", StringComparison.Ordinal)..api.IndexOf("public bool SetForeground(", StringComparison.Ordinal)];
        foreach (var flag in new[] { "HWND.HWND_TOPMOST", "SWP_NOMOVE", "SWP_NOSIZE", "SWP_NOACTIVATE", "SWP_NOOWNERZORDER", "SWP_SHOWWINDOW", "SWP_ASYNCWINDOWPOS" })
        {
            Assert.Contains(flag, show, StringComparison.Ordinal);
        }

        Assert.Contains("WindowShow.HideOsk => SHOW_WINDOW_CMD.SW_HIDE", api, StringComparison.Ordinal);
    }

    [Fact]
    public void The_win32_adapter_restores_the_kiosk_window_without_activation_and_other_windows_with_it()
    {
        var api = File.ReadAllText(AppFile("Platform", "Window", "Win32WindowApi.cs"));

        // 14.11: SW_RESTORE activates from the Edge thread and uncovers the taskbar; the mapping must not drift back to it.
        Assert.Contains("WindowShow.RestoreNoActivate => SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE,", api, StringComparison.Ordinal);
        Assert.Contains("WindowShow.Restore => SHOW_WINDOW_CMD.SW_RESTORE,", api, StringComparison.Ordinal);
    }
}
