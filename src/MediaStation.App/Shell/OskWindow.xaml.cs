using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MediaStation.App.Platform.Input;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;

namespace MediaStation.App.Shell;

/// <summary>
/// The window of the on-screen keyboard (AD-2 exception, AD-9; tickets 8.4 and 8.5): one WPF window created once at the start of App and living to its end. It has
/// no <c>Owner</c>, no child windows (no WebView2, <c>HwndHost</c>, <c>Popup</c>, <c>ToolTip</c>, <c>ContextMenu</c>) and no <c>Button</c>: the keys are
/// <c>Border</c> + <c>TextBlock</c> with <c>Focusable=false</c>, and the key focus, the "123" layer and the variants row are panel state (<see cref="OskPanelModel"/>)
/// that this class only draws (the <c>focus-pill</c>, the two layers, the row above the keys). The style that keeps the window from the foreground lives in
/// <see cref="OskWindowChrome"/>; visibility is the WindowManager's (AD-15), so this class never shows, hides or raises itself, and every color and size comes
/// from <c>OskResources.xaml</c>. The panel is laid out in stage pixels and scaled with the window, which sits where the stage of the shell puts the bottom of its
/// 1920x1080 area (scale and centering as <c>fitStage</c>, in DIPs); an open variants row makes the window taller upward, so the panel does not move down.
/// The cursor is visible over the panel (DW-232), and the window hands its own mouse messages to the panel with the key under the cursor (<see cref="Pointer"/>,
/// ticket 8.6); what they mean is the panel's decision, not the window's. The window also owns the one-shot <see cref="DispatcherTimer"/> that measures the hold of
/// the left button for the port (<see cref="IOskHoldTimer"/>, ticket 8.16): it only elapses when the panel asked for a term, and the panel decides what the term means.
/// At a term the port also asks the window where the cursor is (<see cref="ReadPointer"/>, DW-339), because a held button that leaves the window gets no message that could end the hold.
/// </summary>
internal sealed partial class OskWindow : Window, IOskSurface, IOskHoldTimer
{
    private readonly ILog _log;
    private readonly DispatcherTimer _holdTimer = new(DispatcherPriority.Normal);
    private readonly Dictionary<OskKey, KeyVisual> _keys = [];
    private readonly Dictionary<OskLayer, List<StackPanel>> _layerRows = [];
    private readonly Dictionary<Border, OskKey> _keyOfRoot = [];
    private OskWindowChrome? _chrome;
    private OskLayer _layer = OskLayer.Letters;
    private bool _topSlotOpen;
    private OskKey? _focused;
    private OskKey? _source;
    private bool _monitorUnavailable;
    private OskPointerEvent? _releasedMove;
    private bool _releasedMoveFlushQueued;

    public OskWindow(ILog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        _log = log;
        InitializeComponent();
        BuildKeys();
        PreviewMouseMove += (_, e) => RaisePointer(OskPointerKind.Move, e);
        PreviewMouseLeftButtonDown += (_, e) => RaisePointer(OskPointerKind.Down, e);
        PreviewMouseLeftButtonUp += (_, e) => RaisePointer(OskPointerKind.Up, e);
        MouseLeave += (_, e) => RaisePointer(OskPointerKind.Leave, e);
        _holdTimer.Tick += (_, _) =>
        {
            // One-shot: the port arms the next term itself after it has handled this one. A move with the button up that still waits goes first: the panel must
            // know the press is over before it measures the hold (Review 11.16).
            _holdTimer.Stop();
            FlushReleasedMove();
            Elapsed?.Invoke();
        };
    }

    /// <inheritdoc />
    public event Action<OskPointerEvent>? Pointer;

    /// <inheritdoc />
    public event global::System.Action? Elapsed;

    /// <inheritdoc />
    public void Arm(TimeSpan delay)
    {
        _holdTimer.Stop();
        _holdTimer.Interval = delay;
        _holdTimer.Start();
    }

    /// <inheritdoc />
    public void Cancel() => _holdTimer.Stop();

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
        // The variants row, or the hint of a keyboard without a field in its place, is above the keys, so the panel is taller by its height and the window grows
        // upward from the same bottom edge.
        var panelHeight = Number("OskPanelHeight") + (_topSlotOpen ? Number("OskVariantsRowHeight") : 0);
        Panel.Height = panelHeight;

        // The monitor of the shell and its scale (DW-236), read at every placement because the shell may have moved between two shows; without one the primary screen
        // and the scale of this window, as before.
        var monitor = ReadShellMonitor();
        var placement = monitor is { } onMonitor
            ? OskPlacement.OnMonitor(
                onMonitor,
                Number("OskStageWidth"),
                Number("OskStageHeight"),
                Number("OskGutter"),
                Number("OskSafeY"),
                Number("OskPanelWidth"),
                panelHeight)
            : OskPlacement.Compute(
                SystemParameters.PrimaryScreenWidth,
                SystemParameters.PrimaryScreenHeight,
                Number("OskStageWidth"),
                Number("OskStageHeight"),
                Number("OskGutter"),
                Number("OskSafeY"),
                Number("OskPanelWidth"),
                panelHeight);

        Left = placement.Left;
        Top = placement.Top;
        Width = placement.Width;
        Height = placement.Height;
        RoundCorners(placement, monitor?.DpiScale ?? VisualTreeHelper.GetDpi(this).DpiScaleX);
    }

    /// <summary>
    /// The monitor the panel is placed on and the scale of its pixels, or <c>null</c> for "unknown" (ticket 11.16, DW-236): the seam of the composition root, which asks
    /// the window of the shell, and of the harness tests, which cannot move a real window to another monitor. A window with no seam takes the primary screen without
    /// a log entry; a seam that answers <c>null</c> does the same and logs <c>oskMonitorUnavailable</c> once for each change into that state.
    /// </summary>
    internal Func<OskMonitor?>? ShellMonitor { get; set; }

    private OskMonitor? ReadShellMonitor()
    {
        if (ShellMonitor is not { } read)
        {
            return null;
        }

        OskMonitor? monitor;
        Exception? failure = null;
        try
        {
            monitor = read();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // AD-4: the seam is the caller's; an exception must not stop a show. The entry below carries it.
            monitor = null;
            failure = ex;
        }

        if (monitor is null && !_monitorUnavailable)
        {
            _log.Warn(OskWindowChrome.Src, "oskMonitorUnavailable", error: failure);
        }

        _monitorUnavailable = monitor is null;
        return monitor;
    }

    /// <inheritdoc />
    public void Present(OskView view)
    {
        ArgumentNullException.ThrowIfNull(view);

        var previousFocus = _focused;
        var previousSource = _source;
        if (view.Layer != _layer)
        {
            ShowLayer(view.Layer);
        }

        ShowVariants(view);
        _focused = view.Focus;
        _source = view.Source;
        foreach (var key in new[] { previousFocus, previousSource, _focused, _source })
        {
            if (key is not null && _keys.TryGetValue(key, out var visual))
            {
                visual.Apply(this, focused: key == _focused, source: key == _source);
            }
        }
    }

    /// <inheritdoc />
    public string? LoadedFontFamily() => LoadedFamilyOf("OskFontFamily", "OskFontWeight");

    /// <inheritdoc />
    public string? LoadedBodyFontFamily() => LoadedFamilyOf("OskBodyFontFamily", "OskBodyFontWeight");

    private string? LoadedFamilyOf(string familyKey, string weightKey)
    {
        var typeface = new Typeface((FontFamily)FindResource(familyKey), FontStyles.Normal, (FontWeight)FindResource(weightKey), FontStretches.Normal);
        if (!typeface.TryGetGlyphTypeface(out var glyphs))
        {
            return null;
        }

        var english = CultureInfo.GetCultureInfo("en-US");
        var family = glyphs.FamilyNames.TryGetValue(english, out var name) ? name : glyphs.FamilyNames.Values.FirstOrDefault();

        // The two faces of the panel share one family name (ticket 8.25), so the name alone cannot tell them apart: a face at another weight than asked for is
        // reported with it, and the live check, which wants the plain family, then fails.
        var asked = (FontWeight)FindResource(weightKey);
        return glyphs.Weight == asked ? family : $"{family} (weight {glyphs.Weight.ToOpenTypeWeight()})";
    }

    /// <summary>
    /// The position of the mouse on the screen in physical pixels, as the system holds it (<c>GetCursorPos</c>); <c>null</c> when it cannot be read. A seam of the
    /// harness tests, which cannot move the real mouse.
    /// </summary>
    internal Func<ScreenPoint?> ReadMouse { get; set; } = PointerInput.ReadCursor;

    /// <summary>
    /// Hands a mouse message to the panel: the position on the screen in pixels (only compared with the previous one) and the key under the cursor. The hit test
    /// goes through the visual tree, where the hidden layer and a closed variants row are not, so it only ever finds a key that is drawn.
    /// <para>
    /// The position is the one the system holds for the mouse, not the one derived from the message (ticket 10.10). When the window changes its height under a
    /// still mouse (the variants row opens or closes), WPF raises a move whose derived position differs from the previous one, and the panel took it for a move of
    /// the mouse and put the focus on the key under it. Measured on UM760 (2026-11-25): with the mouse left over <c>q</c>, OK on a variant of c l o s z left the focus
    /// on <c>q</c> instead of on the key the row came from; with the position read from the system it came back to the base key for all eight letters.
    /// </para>
    /// </summary>
    private void RaisePointer(OskPointerKind kind, MouseEventArgs e)
    {
        // Without a presentation source (the window being torn down) PointToScreen throws, and an exception must not escape a WPF handler (AD-4).
        if (Pointer is not { } handler || PresentationSource.FromVisual(this) is null)
        {
            return;
        }

        var inWindow = e.GetPosition(this);
        var onScreen = PointToScreen(inWindow);
        var at = ReadMouse() ?? new ScreenPoint((int)Math.Round(onScreen.X), (int)Math.Round(onScreen.Y));
        var pointer = new OskPointerEvent(kind, at.X, at.Y, KeyAt(inWindow), e.LeftButton == MouseButtonState.Pressed);

        // Review 11.16: WPF raises the move of a release whose position changed (an air mouse that drifts while the button goes up) before the release itself, and
        // inside that release message the button already reads up. Handed on at once, that move would end the press (DW-246) and the release right after it would
        // be no click. So a move with the button up waits until the current input pass ends: a release in the same pass makes it a move of the press, and anything
        // else hands it on as it was.
        if (kind == OskPointerKind.Move && !pointer.LeftButtonDown)
        {
            FlushReleasedMove();
            _releasedMove = pointer;
            if (!_releasedMoveFlushQueued)
            {
                _releasedMoveFlushQueued = true;
                Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                {
                    _releasedMoveFlushQueued = false;
                    FlushReleasedMove();
                });
            }

            return;
        }

        if (_releasedMove is { } waiting)
        {
            _releasedMove = null;
            handler(kind == OskPointerKind.Up ? waiting with { LeftButtonDown = true } : waiting);
        }

        handler(pointer);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The position is the one the system holds (<see cref="ReadMouse"/>) in window coordinates; outside the window's own bounds the key is <c>null</c>, inside it is
    /// <see cref="KeyAt"/>. The message says the button is down on purpose: the read does not judge the button, because a release inside the window has its own
    /// <see cref="OskPointerKind.Up"/> in the queue, and a read of the state that raced it could lose a click. A press that ended outside the window is ended by the
    /// cursor that is no longer over the held key.
    /// </remarks>
    public OskPointerEvent? ReadPointer()
    {
        // Without a presentation source (the window being torn down) PointFromScreen throws (AD-4).
        if (PresentationSource.FromVisual(this) is null || ReadMouse() is not { } at)
        {
            return null;
        }

        var inWindow = PointFromScreen(new Point(at.X, at.Y));
        var inside = inWindow.X >= 0 && inWindow.X < ActualWidth && inWindow.Y >= 0 && inWindow.Y < ActualHeight;
        return new OskPointerEvent(OskPointerKind.Move, at.X, at.Y, inside ? KeyAt(inWindow) : null, LeftButtonDown: true);
    }

    /// <summary>Hands on the move with the button up that waits for the end of its input pass (<see cref="RaisePointer"/>), if there is one, as it was raised.</summary>
    private void FlushReleasedMove()
    {
        if (_releasedMove is not { } waiting)
        {
            return;
        }

        _releasedMove = null;
        if (Pointer is { } handler && PresentationSource.FromVisual(this) is not null)
        {
            handler(waiting);
        }
    }

    /// <summary>The key drawn under <paramref name="inWindow"/> (window coordinates), or <c>null</c> over a gap, the padding or the separator; internal for the harness tests.</summary>
    internal OskKey? KeyAt(Point inWindow)
    {
        for (var node = VisualTreeHelper.HitTest(this, inWindow)?.VisualHit; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is Border border && _keyOfRoot.TryGetValue(border, out var key))
            {
                return key;
            }
        }

        return null;
    }

    /// <summary>Center of the drawn <paramref name="key"/> in window coordinates, or <c>null</c> when it is not in the visual tree (the hidden layer, a closed row); for the harness tests.</summary>
    internal Point? CenterOf(OskKey key)
    {
        if (!_keys.TryGetValue(key, out var visual) || !visual.Root.IsDescendantOf(this))
        {
            return null;
        }

        return visual.Root.TransformToAncestor(this).Transform(new Point(visual.Root.ActualWidth / 2, visual.Root.ActualHeight / 2));
    }

    /// <summary>The element the window really draws for <paramref name="key"/>, or <c>null</c> when it is not in the visual tree (the hidden layer, a closed row); for the harness tests.</summary>
    internal Border? DrawnKey(OskKey key) =>
        _keys.TryGetValue(key, out var visual) && visual.Root.IsDescendantOf(this) ? visual.Root : null;

    /// <summary>The window is parked beyond the left edge of every screen until the WindowManager hides it, so the one <c>Show()</c> never flashes it.</summary>
    private void ParkOffscreen() => Left = SystemParameters.VirtualScreenLeft - Width - Width;

    /// <summary>
    /// The rounded region in the pixels of <paramref name="dpiScale"/>, the scale of the shell window (<see cref="Reposition"/>), not of the place the keyboard window is
    /// parked at (DW-236). App is <c>SYSTEM_AWARE</c> (AD-2), so today that scale is the system DPI on every monitor, the same value the window's own DPI gives; it
    /// only differs from it if the process becomes per-monitor aware (Review 11.16). The arithmetic is <see cref="OskPlacement.RegionPx"/>.
    /// </summary>
    private void RoundCorners(OskPlacement placement, double dpiScale)
    {
        if (_chrome is null)
        {
            return;
        }

        var region = OskPlacement.RegionPx(placement, ((CornerRadius)FindResource("OskPanelRadius")).TopLeft, dpiScale);
        _chrome.RoundCorners(region.Width, region.Height, region.Radius);
    }

    private double Number(string key) => (double)FindResource(key);

    /// <summary>Builds the keys of both layers once; the variants row is built when it opens. Only the letters layer is in the panel until "123".</summary>
    private void BuildKeys()
    {
        foreach (var layer in new[] { OskLayer.Letters, OskLayer.Symbols })
        {
            var rows = OskPanelModel.RowsOf(layer);
            var panels = new List<StackPanel>();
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

                panels.Add(row);
            }

            _layerRows.Add(layer, panels);
        }

        ShowLayer(OskLayer.Letters);
    }

    /// <summary>Puts the rows of <paramref name="layer"/> under the variants row; the layers have the same number of rows, so the panel keeps its height.</summary>
    private void ShowLayer(OskLayer layer)
    {
        while (Rows.Children.Count > 1)
        {
            Rows.Children.RemoveAt(1);
        }

        foreach (var row in _layerRows[layer])
        {
            Rows.Children.Add(row);
        }

        _layer = layer;
    }

    /// <summary>Opens, fills or closes the variants row and the hint as <paramref name="view"/> says; the window changes height when the slot above the keys opens or closes.</summary>
    private void ShowVariants(OskView view)
    {
        var open = view.VariantsOpen;
        VariantsCanvas.Children.Clear();
        if (open)
        {
            // Every variant stands in the column of its source key: the center of the key is the center of the panel plus its offset from the model.
            var margin = (Thickness)FindResource("OskKeyGapMargin");
            var slot = Number("OskKeyWidth") + margin.Left + margin.Right;
            var padding = (Thickness)FindResource("OskPanelPadding");
            var inner = Number("OskPanelWidth") - padding.Left - padding.Right;
            foreach (var key in view.Variants)
            {
                if (!_keys.TryGetValue(key, out var visual))
                {
                    visual = new KeyVisual(this, key);
                    _keys.Add(key, visual);
                }

                Canvas.SetLeft(visual.Root, ((inner - slot) / 2) + key.CenterX);
                VariantsCanvas.Children.Add(visual.Root);
            }
        }

        VariantsHost.Visibility = open ? Visibility.Visible : Visibility.Collapsed;

        // The hint (AD-9, "Wskazówka bez pola") sits in the slot of the variants row and gives way to it; both are the same height, so opening a row over the hint
        // or closing it back does not move the window. The slot stays open after the hint went (a late target, DW-300): the window keeps its height and the cursor
        // clip, a rectangle inside it, does not shrink under the cursor; the strip is empty then, and the variants row opens in it as it does over the hint.
        HintText.Visibility = view.Hint && !open ? Visibility.Visible : Visibility.Collapsed;
        var slotOpen = open || view.Hint || view.HintSlot;
        if (slotOpen != _topSlotOpen)
        {
            _topSlotOpen = slotOpen;
            Reposition();
        }
    }

    /// <summary>
    /// One key: a <c>Border</c> with a <c>Grid</c> of the label (and the icon of "Usuń", "Spacja" and "Gotowe") and the variants mark; never focusable, so the keyboard
    /// focus can never leave the page.
    /// </summary>
    private sealed class KeyVisual
    {
        private readonly Border _border;
        private readonly TextBlock _label;
        private readonly Path? _icon;
        private readonly Ellipse? _mark;
        private readonly OskKeyKind _kind;
        private readonly bool _special;
        private readonly bool _strokeIcon;

        public KeyVisual(OskWindow owner, OskKey key)
        {
            _kind = key.Kind;
            _special = key.Kind is OskKeyKind.Delete or OskKeyKind.Space or OskKeyKind.Layer or OskKeyKind.Done;
            _strokeIcon = key.Kind is OskKeyKind.Delete or OskKeyKind.Space;
            _label = new TextBlock { Focusable = false, Text = LabelOf(key) };
            var content = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (IconOf(key.Kind) is { } iconKey)
            {
                _icon = new Path { Focusable = false, Data = (Geometry)owner.FindResource(iconKey) };
                var size = owner.Number("OskIconSize");
                var box = owner.Number(_strokeIcon ? "OskStrokeIconViewBox" : "OskIconViewBox");
                content.Children.Add(new Viewbox
                {
                    Width = size,
                    Height = size,
                    Margin = (Thickness)owner.FindResource("OskIconGap"),
                    Child = new Canvas { Width = box, Height = box, Children = { _icon } },
                });
            }

            content.Children.Add(_label);
            var grid = new Grid { Children = { content } };
            if (key.HasVariants)
            {
                _mark = new Ellipse { Focusable = false };
                grid.Children.Add(_mark);
            }

            _border = new Border
            {
                Width = owner.Number(WidthKey(key.Kind)),
                Child = grid,
                Focusable = false,
            };
            owner._keyOfRoot[_border] = key;
            Apply(owner, focused: false, source: false);
        }

        public Border Root => _border;

        public void Apply(OskWindow owner, bool focused, bool source)
        {
            _border.Style = (Style)owner.FindResource(focused ? "OskKeyFocusedStyle" : source ? "OskKeySourceStyle" : "OskKeyStyle");
            _label.Style = (Style)owner.FindResource(_special
                ? (focused ? "OskSpecialLabelFocusedStyle" : _kind == OskKeyKind.Space ? "OskMutedLabelStyle" : "OskSpecialLabelStyle")
                : (focused ? "OskLabelFocusedStyle" : "OskLabelStyle"));
            if (_icon is not null)
            {
                _icon.Style = (Style)owner.FindResource(_strokeIcon
                    ? (focused ? "OskStrokeIconFocusedStyle" : _kind == OskKeyKind.Space ? "OskStrokeIconMutedStyle" : "OskStrokeIconStyle")
                    : (focused ? "OskIconFocusedStyle" : "OskIconStyle"));
            }

            _mark?.Style = (Style)owner.FindResource(focused ? "OskVariantMarkFocusedStyle" : "OskVariantMarkStyle");
        }

        private static string? LabelOf(OskKey key) => key.Kind switch
        {
            OskKeyKind.Delete => "Usuń",
            OskKeyKind.Space => "Spacja",
            OskKeyKind.Done => "Gotowe",
            OskKeyKind.Layer => key.Layer == OskLayer.Letters ? "123" : "abc",
            _ => key.Text,
        };

        private static string? IconOf(OskKeyKind kind) => kind switch
        {
            OskKeyKind.Delete => "OskIconBackspace",
            OskKeyKind.Space => "OskIconSpace",
            OskKeyKind.Done => "OskIconCheck",
            _ => null,
        };

        private static string WidthKey(OskKeyKind kind) => kind switch
        {
            OskKeyKind.Delete or OskKeyKind.Layer => "OskActionKeyWidth",
            OskKeyKind.Space => "OskSpaceKeyWidth",
            OskKeyKind.Done => "OskDoneKeyWidth",
            _ => "OskKeyWidth",
        };
    }
}
