using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;

namespace OskOverlayProbe;

internal sealed record KeyRect(string Key, int X, int Y, int Width, int Height);

/// <summary>
/// The OSK overlay: a topmost, non-activating tool window at the bottom of the screen (DESIGN.md osk-panel: full width minus
/// the gutter on each side, bottom at least title-safe-y). The panel is either WPF elements or a WebView2 controller parented
/// straight to this window (no WPF HwndHost, so WPF focus handling does not take part). Hover is focus-pill, a click is logged.
/// </summary>
internal sealed class OverlayWindow : Window
{
    private const double Gutter = 112;
    private const double TitleSafeY = 54;
    private const double PanelHeight = 264;
    private const double PanelRadius = 22;
    private const double KeyWidth = 140;
    private const double KeyHeight = 56;
    private const double KeyGap = 12;
    private const string Host = "osk-probe.local";
    private static readonly string[] Rows = ["qwertyuiop", "asdfghjkl", "zxcvbnm"];

    public static readonly SolidColorBrush Ground = Brush("#0F1012");
    private static readonly SolidColorBrush Surface = Brush("#1E2024");
    private static readonly SolidColorBrush Surface2 = Brush("#26292E");
    private static readonly SolidColorBrush TextBrush = Brush("#FFFFFF");
    private static readonly SolidColorBrush FocusBrush = Brush("#FFFFFF");
    private static readonly SolidColorBrush FocusInk = Brush("#0F1012");

    private readonly string _dataDir;
    private readonly List<(string Key, Border Element)> _wpfKeys = [];
    private readonly List<string> _clicks = [];
    private List<(string Key, double X, double Y, double Width, double Height)> _webKeys = [];
    private double _webInnerWidth;
    private CoreWebView2Controller? _controller;
    private TaskCompletionSource<double>? _paint;
    private Stopwatch _paintClock = new();
    private int _paintSeq;
    private int _renderTicks;

    public int ActivatedCount;
    public int DeactivatedCount;
    public int NcActivated;
    public int SetFocusCount;
    public int MouseActivate;
    public int WebViewGotFocus;
    public int Hover;
    public int Click;
    public string? LastHover;

    public OverlayWindow(string technique, string dataDir)
    {
        Technique = technique;
        _dataDir = dataDir;
        Title = "osk-overlay-probe";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        ShowActivated = false;
        Background = Surface;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = SystemParameters.PrimaryScreenWidth - (2 * Gutter);
        Height = PanelHeight;
        Left = Gutter;
        Top = SystemParameters.PrimaryScreenHeight - TitleSafeY - PanelHeight;
        if (technique == "wpf")
        {
            Content = BuildWpfPanel();
        }

        SourceInitialized += (_, _) =>
        {
            Handle = new WindowInteropHelper(this).Handle;
            var style = (long)Native.GetWindowLongPtr(Handle, Native.GwlExStyle);
            Native.SetWindowLongPtr(Handle, Native.GwlExStyle, (nint)(style | Native.WsExNoActivate | Native.WsExTopmost | Native.WsExToolWindow));
            HwndSource.FromHwnd(Handle)!.AddHook(WndProc);
            ApplyRegion();
        };
        SizeChanged += (_, _) =>
        {
            ApplyRegion();
            UpdateBounds();
        };
    }

    public string Technique { get; }

    public nint Handle { get; private set; }

    public string Font { get; private set; } = "unknown";

    public IReadOnlyList<string> Clicks
    {
        get
        {
            lock (_clicks)
            {
                return [.. _clicks];
            }
        }
    }

    private static SolidColorBrush Brush(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFrom(hex)!;
        brush.Freeze();
        return brush;
    }

    private Border BuildWpfPanel()
    {
        var installed = Fonts.SystemFontFamilies.Any(f => f.Source.Equals("Roboto Flex", StringComparison.OrdinalIgnoreCase));
        Font = installed ? "Roboto Flex (installed)" : "Segoe UI fallback: Roboto Flex is not installed and WPF cannot load the web/shell woff2";
        var family = new FontFamily("Roboto Flex, Segoe UI");
        var rows = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        for (var i = 0; i < Rows.Length; i++)
        {
            var line = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, i == 0 ? 0 : KeyGap, 0, 0),
            };
            for (var j = 0; j < Rows[i].Length; j++)
            {
                var name = Rows[i][j].ToString();
                var label = new TextBlock
                {
                    Text = name,
                    FontFamily = family,
                    FontSize = 30,
                    FontWeight = FontWeights.Medium,
                    Foreground = TextBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                var key = new Border
                {
                    Width = KeyWidth,
                    Height = KeyHeight,
                    CornerRadius = new CornerRadius(KeyHeight / 2),
                    Background = Surface2,
                    Margin = new Thickness(j == 0 ? 0 : KeyGap, 0, 0, 0),
                    Focusable = false,
                    Child = label,
                };
                key.MouseEnter += (_, _) =>
                {
                    key.Background = FocusBrush;
                    label.Foreground = FocusInk;
                    Interlocked.Increment(ref Hover);
                    LastHover = name;
                };
                key.MouseLeave += (_, _) =>
                {
                    key.Background = Surface2;
                    label.Foreground = TextBrush;
                };
                key.MouseLeftButtonDown += (_, e) =>
                {
                    Interlocked.Increment(ref Click);
                    lock (_clicks)
                    {
                        _clicks.Add(name);
                    }

                    e.Handled = true;
                };
                _wpfKeys.Add((name, key));
                line.Children.Add(key);
            }

            rows.Children.Add(line);
        }

        return new Border { Background = Surface, CornerRadius = new CornerRadius(PanelRadius), Child = rows };
    }

    /// <summary>Creates the WebView2 controller on the hidden window and waits for the panel page to report its keys.</summary>
    public async Task InitWebViewAsync(string siteDir)
    {
        var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(_dataDir, $"webview2-{Environment.ProcessId}"));
        _controller = await environment.CreateCoreWebView2ControllerAsync(Handle);
        _controller.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 0x1E, 0x20, 0x24);
        _controller.IsVisible = false;
        UpdateBounds();
        _controller.GotFocus += (_, _) => Interlocked.Increment(ref WebViewGotFocus);
        var core = _controller.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.SetVirtualHostNameToFolderMapping(Host, siteDir, CoreWebView2HostResourceAccessKind.Allow);
        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        core.WebMessageReceived += (_, e) => OnWebMessage(e.WebMessageAsJson, loaded);
        core.Navigate($"https://{Host}/panel.html");
        await loaded.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }

    private void OnWebMessage(string json, TaskCompletionSource loaded)
    {
        using var message = JsonDocument.Parse(json);
        var root = message.RootElement;
        switch (root.GetProperty("type").GetString())
        {
            case "keys":
                _webInnerWidth = root.GetProperty("innerWidth").GetDouble();
                Font = root.GetProperty("font").GetString() ?? "unknown";
                _webKeys = root.GetProperty("keys").EnumerateArray()
                    .Select(k => (k.GetProperty("key").GetString()!, k.GetProperty("x").GetDouble(), k.GetProperty("y").GetDouble(), k.GetProperty("w").GetDouble(), k.GetProperty("h").GetDouble()))
                    .ToList();
                loaded.TrySetResult();
                break;
            case "hover":
                Interlocked.Increment(ref Hover);
                LastHover = root.GetProperty("key").GetString();
                break;
            case "click":
                Interlocked.Increment(ref Click);
                lock (_clicks)
                {
                    _clicks.Add(root.GetProperty("key").GetString() ?? "?");
                }

                break;
            case "painted":
                if (root.GetProperty("seq").GetInt32() == _paintSeq)
                {
                    _paint?.TrySetResult(_paintClock.Elapsed.TotalMilliseconds);
                }

                break;
        }
    }

    /// <summary>Shows without activation; the task ends at the second frame after show (WPF) or a double rAF in the page (WebView2).</summary>
    public Task<double> ShowPanel()
    {
        var paint = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        _paint = paint;
        _paintClock = Stopwatch.StartNew();
        Show();
        Native.SetWindowPos(Handle, Native.HwndTopmost, 0, 0, 0, 0, Native.SwpNoMove | Native.SwpNoSize | Native.SwpNoActivate | Native.SwpShowWindow);
        if (_controller is null)
        {
            _renderTicks = 0;
            CompositionTarget.Rendering += OnRendering;
        }
        else
        {
            _controller.IsVisible = true;
            var seq = ++_paintSeq;
            _controller.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { type = "shown", seq }));
        }

        return paint.Task;
    }

    public void HidePanel()
    {
        if (_controller is not null)
        {
            _controller.IsVisible = false;
        }

        Hide();
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (++_renderTicks < 2)
        {
            return;
        }

        CompositionTarget.Rendering -= OnRendering;
        _paint?.TrySetResult(_paintClock.Elapsed.TotalMilliseconds);
    }

    /// <summary>Key rectangles in screen coordinates of this process (UI thread only).</summary>
    public List<KeyRect> KeyRects()
    {
        var result = new List<KeyRect>();
        if (_controller is null)
        {
            foreach (var (key, element) in _wpfKeys)
            {
                if (PresentationSource.FromVisual(element) is null || !IsVisible)
                {
                    continue;
                }

                var topLeft = element.PointToScreen(new System.Windows.Point(0, 0));
                var bottomRight = element.PointToScreen(new System.Windows.Point(element.ActualWidth, element.ActualHeight));
                result.Add(new KeyRect(key, (int)topLeft.X, (int)topLeft.Y, (int)(bottomRight.X - topLeft.X), (int)(bottomRight.Y - topLeft.Y)));
            }

            return result;
        }

        var origin = default(Native.Point);
        Native.ClientToScreen(Handle, ref origin);
        Native.GetClientRect(Handle, out var client);
        var scale = _webInnerWidth > 0 ? (client.Right - client.Left) / _webInnerWidth : 1;
        foreach (var (key, x, y, width, height) in _webKeys)
        {
            result.Add(new KeyRect(key, origin.X + (int)Math.Round(x * scale), origin.Y + (int)Math.Round(y * scale), (int)Math.Round(width * scale), (int)Math.Round(height * scale)));
        }

        return result;
    }

    private void UpdateBounds()
    {
        if (_controller is null || Handle == 0)
        {
            return;
        }

        Native.GetClientRect(Handle, out var client);
        _controller.Bounds = new System.Drawing.Rectangle(0, 0, client.Right - client.Left, client.Bottom - client.Top);
    }

    /// <summary>Rounded window region (rounded.tile): the window is opaque, so the corners come from the region.</summary>
    private void ApplyRegion()
    {
        if (Handle == 0 || !Native.GetWindowRect(Handle, out var rect))
        {
            return;
        }

        var dpi = Native.GetDpiForWindow(Handle);
        var diameter = (int)Math.Round(2 * PanelRadius * (dpi == 0 ? 96 : dpi) / 96.0);
        var region = Native.CreateRoundRectRgn(0, 0, rect.Right - rect.Left + 1, rect.Bottom - rect.Top + 1, diameter, diameter);
        Native.SetWindowRgn(Handle, region, true);
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        switch (msg)
        {
            case Native.WmMouseActivate:
                Interlocked.Increment(ref MouseActivate);
                handled = true;
                return Native.MaNoActivate;
            case Native.WmActivate:
                if ((wParam & 0xFFFF) != 0)
                {
                    Interlocked.Increment(ref ActivatedCount);
                }
                else
                {
                    Interlocked.Increment(ref DeactivatedCount);
                }

                break;
            case Native.WmNcActivate:
                if (wParam != 0)
                {
                    Interlocked.Increment(ref NcActivated);
                }

                break;
            case Native.WmSetFocus:
                Interlocked.Increment(ref SetFocusCount);
                break;
        }

        return 0;
    }
}

/// <summary>Stand-in for the MediaStation shell on Home: a plain full-screen window of the probe that takes the foreground.</summary>
internal sealed class StandinWindow : Window
{
    public StandinWindow()
    {
        Title = "osk-overlay-probe standin";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;
        Background = OverlayWindow.Ground;
        Content = new TextBlock
        {
            Text = "osk-overlay-probe: shell stand-in (Home)",
            FontSize = 36,
            Foreground = Brushes.White,
            Margin = new Thickness(112, 112, 0, 0),
        };
        SourceInitialized += (_, _) => Handle = new WindowInteropHelper(this).Handle;
    }

    public nint Handle { get; private set; }
}
