using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Logging;

namespace MediaStation.App.Shell;

/// <summary>
/// The window of the on-screen keyboard (AD-2 exception, AD-9; ticket 8.4): one WPF window created once at the start of App and living to its end. It has
/// no <c>Owner</c>, no child windows (no WebView2, <c>HwndHost</c>, <c>Popup</c>, <c>ToolTip</c>, <c>ContextMenu</c>) and no <c>Button</c>: the keys are
/// <c>Border</c> + <c>TextBlock</c> with <c>Focusable=false</c>, and the key focus is panel state drawn as the <c>focus-pill</c>. The style that keeps it from the
/// foreground lives in <see cref="OskWindowChrome"/>; visibility is the WindowManager's (AD-15), so this class never shows, hides or raises itself, and
/// every color and size comes from <c>OskResources.xaml</c>. The panel is laid out in stage pixels and scaled with the window, which sits where the stage of
/// the shell puts the bottom of its 1920x1080 area (scale and centering as <c>fitStage</c>, in DIPs).
/// </summary>
internal sealed partial class OskWindow : Window, IOskSurface
{
    private readonly ILog _log;
    private readonly Dictionary<OskKey, KeyVisual> _keys = [];
    private OskWindowChrome? _chrome;
    private OskKey? _focused;

    public OskWindow(ILog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        _log = log;
        InitializeComponent();
        BuildKeys();
    }

    /// <summary>How many times the system reported an activation of the window (the check wants zero, DW-222).</summary>
    public int Activations => _chrome?.Activations ?? 0;

    /// <inheritdoc />
    public long Hwnd => new WindowInteropHelper(this).Handle.ToInt64();

    /// <summary>
    /// Creates the native window without showing it and applies its style (<see cref="OskWindowChrome"/>), so the handle is known from now on and the window
    /// is parked off every screen before the single <c>Show()</c> of the composition root (AD-9). Returns the handle.
    /// </summary>
    public long CreateHandle()
    {
        var helper = new WindowInteropHelper(this);
        var hwnd = helper.EnsureHandle();
        _chrome = new OskWindowChrome(HwndSource.FromHwnd(hwnd), _log);
        _chrome.Attach();
        Reposition();
        ParkOffscreen();
        return hwnd.ToInt64();
    }

    /// <inheritdoc />
    public void Reposition()
    {
        var placement = OskPlacement.Compute(
            SystemParameters.PrimaryScreenWidth,
            SystemParameters.PrimaryScreenHeight,
            Number("OskStageWidth"),
            Number("OskStageHeight"),
            Number("OskGutter"),
            Number("OskSafeY"),
            Number("OskPanelWidth"),
            Number("OskPanelHeight"));

        Left = placement.Left;
        Top = placement.Top;
        Width = placement.Width;
        Height = placement.Height;
        RoundCorners(placement.Scale);
    }

    /// <inheritdoc />
    public void Present(OskKey focus)
    {
        if (_focused is { } previous && _keys.TryGetValue(previous, out var old))
        {
            old.Apply(this, focused: false);
        }

        _focused = focus;
        if (_keys.TryGetValue(focus, out var next))
        {
            next.Apply(this, focused: true);
        }
    }

    /// <inheritdoc />
    public string? LoadedFontFamily()
    {
        var typeface = new Typeface((FontFamily)FindResource("OskFontFamily"), FontStyles.Normal, (FontWeight)FindResource("OskFontWeight"), FontStretches.Normal);
        if (!typeface.TryGetGlyphTypeface(out var glyphs))
        {
            return null;
        }

        var english = CultureInfo.GetCultureInfo("en-US");
        return glyphs.FamilyNames.TryGetValue(english, out var name) ? name : glyphs.FamilyNames.Values.FirstOrDefault();
    }

    /// <summary>The window is parked beyond the left edge of every screen until the WindowManager hides it, so the one <c>Show()</c> never flashes it.</summary>
    private void ParkOffscreen() => Left = SystemParameters.VirtualScreenLeft - Width - Width;

    private void RoundCorners(double stageScale)
    {
        if (_chrome is null)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var radius = ((CornerRadius)FindResource("OskPanelRadius")).TopLeft * stageScale * dpi.DpiScaleX;
        _chrome.RoundCorners(
            (int)Math.Round(Width * dpi.DpiScaleX),
            (int)Math.Round(Height * dpi.DpiScaleY),
            (int)Math.Round(radius));
    }

    private double Number(string key) => (double)FindResource(key);

    private void BuildKeys()
    {
        var rows = OskPanelModel.Rows;
        for (var r = 0; r < rows.Count; r++)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            if (r < rows.Count - 1)
            {
                row.Margin = (Thickness)FindResource("OskRowGap");
            }

            foreach (var key in rows[r])
            {
                var visual = new KeyVisual(this, key);
                _keys.Add(key, visual);
                row.Children.Add(visual.Root);
            }

            Rows.Children.Add(row);
        }
    }

    /// <summary>One key: a <c>Border</c> with a <c>TextBlock</c> (and, for "Gotowe", the check icon); never focusable, so the keyboard focus can never leave the page.</summary>
    private sealed class KeyVisual
    {
        private readonly Border _border;
        private readonly TextBlock _label;
        private readonly Path? _icon;
        private readonly bool _special;

        public KeyVisual(OskWindow owner, OskKey key)
        {
            _special = key.Kind == OskKeyKind.Done;
            _label = new TextBlock { Focusable = false };
            var content = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (_special)
            {
                _label.Text = "Gotowe";
                _icon = new Path { Focusable = false };
                var size = owner.Number("OskIconSize");
                var box = owner.Number("OskIconViewBox");
                content.Children.Add(new Viewbox
                {
                    Width = size,
                    Height = size,
                    Margin = (Thickness)owner.FindResource("OskIconGap"),
                    Child = new Canvas { Width = box, Height = box, Children = { _icon } },
                });
            }
            else
            {
                _label.Text = key.Text;
            }

            content.Children.Add(_label);
            _border = new Border
            {
                Width = owner.Number(_special ? "OskDoneKeyWidth" : "OskKeyWidth"),
                Child = content,
                Focusable = false,
            };
            Apply(owner, focused: false);
        }

        public Border Root => _border;

        public void Apply(OskWindow owner, bool focused)
        {
            _border.Style = (Style)owner.FindResource(focused ? "OskKeyFocusedStyle" : "OskKeyStyle");
            _label.Style = (Style)owner.FindResource(_special
                ? (focused ? "OskSpecialLabelFocusedStyle" : "OskSpecialLabelStyle")
                : (focused ? "OskLabelFocusedStyle" : "OskLabelStyle"));
            if (_icon is not null)
            {
                _icon.Style = (Style)owner.FindResource(focused ? "OskIconFocusedStyle" : "OskIconStyle");
            }
        }
    }
}
