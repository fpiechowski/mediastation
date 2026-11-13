using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace OskOverlayProbe;

// Spike 8.1 (epic-osk): OSK overlay prototype over Edge in --kiosk. Not product code.
// Usage:
//   osk-overlay-probe.exe --technique wpf|webview2 --data <dir> [--font <roboto-flex.woff2>]
//   osk-overlay-probe.exe --unclip      ClipCursor(NULL), prints the clip and screen rectangles, exits.
// Protocol: one JSON command per stdin line ({"cmd":"show"}, {"cmd":"move","x":1,"y":2}, ...), one JSON reply per stdout line.
// The first stdout line is {"event":"ready",...}. SendInput runs on the stdin thread, the WH_MOUSE_LL hook on the UI thread.
// Exit codes: 0 = quit or stdin closed, 1 = startup failed, 3 = bad arguments.
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--unclip"))
        {
            return Probe.Unclip();
        }

        string? technique = null;
        string? data = null;
        string? font = null;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--technique" when i + 1 < args.Length:
                    technique = args[++i];
                    break;
                case "--data" when i + 1 < args.Length:
                    data = args[++i];
                    break;
                case "--font" when i + 1 < args.Length:
                    font = args[++i];
                    break;
                default:
                    Console.Error.WriteLine($"unknown argument: {args[i]}");
                    return 3;
            }
        }

        if (technique is not ("wpf" or "webview2") || data is null)
        {
            Console.Error.WriteLine("usage: osk-overlay-probe.exe --technique wpf|webview2 --data <dir> [--font <woff2>] | --unclip");
            return 3;
        }

        Directory.CreateDirectory(data);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var probe = new Probe(technique, data, font, app);
        app.Startup += async (_, _) => await probe.StartAsync();
        app.Run();
        return probe.ExitCode;
    }
}

internal sealed class Probe
{
    private static readonly object OutputLock = new();

    // UTF-8 both ways: the console code page would mangle non-ASCII paths (the user profile folder has one).
    private static readonly TextWriter Output = new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false)) { AutoFlush = true };
    private readonly string _technique;
    private readonly string _data;
    private readonly string? _font;
    private readonly Application _app;
    private readonly Dispatcher _ui;
    private readonly List<double> _showToPaintMs = [];
    private OverlayWindow _overlay = null!;
    private StandinWindow _standin = null!;
    private Native.HookProc? _hookProc;
    private nint _hook;
    private Native.Point _hookPt;
    private int _hookEvents;
    private bool _hookInjected;
    private double _startupMs;

    public Probe(string technique, string data, string? font, Application app)
    {
        _technique = technique;
        _data = data;
        _font = font;
        _app = app;
        _ui = app.Dispatcher;
    }

    public int ExitCode { get; private set; }

    public static int Unclip()
    {
        // Same coordinate space as the prototype (system aware), so the rectangles read in physical pixels.
        Native.SetProcessDPIAware();
        var cleared = Native.ClipCursorNone(0);
        Native.GetClipCursor(out var clip);
        var (width, height) = Native.Screen();
        var full = clip.Left <= 0 && clip.Top <= 0 && clip.Right >= width && clip.Bottom >= height;
        Output.WriteLine(JsonSerializer.Serialize(new { unclipped = cleared, clip = clip.ToJson(), screen = new { width, height }, fullScreen = full }));
        return full ? 0 : 1;
    }

    public async Task StartAsync()
    {
        var clock = Stopwatch.StartNew();
        try
        {
            _overlay = new OverlayWindow(_technique, _data);
            new System.Windows.Interop.WindowInteropHelper(_overlay).EnsureHandle();
            _standin = new StandinWindow();
            new System.Windows.Interop.WindowInteropHelper(_standin).EnsureHandle();
            if (_technique == "webview2")
            {
                await _overlay.InitWebViewAsync(PrepareSite());
            }

            _hookProc = HookCallback;
            _hook = Native.SetWindowsHookEx(Native.WhMouseLl, _hookProc, Native.GetModuleHandle(null), 0);
            _startupMs = clock.Elapsed.TotalMilliseconds;
            Write(new { @event = "ready", technique = _technique, pid = Environment.ProcessId, overlay = (long)_overlay.Handle, standin = (long)_standin.Handle, hook = _hook != 0, startupMs = Math.Round(_startupMs, 1), font = _overlay.Font });
            new Thread(ReadCommands) { IsBackground = true, Name = "stdin" }.Start();
        }
        catch (Exception error)
        {
            Write(new { @event = "error", error = error.Message });
            ExitCode = 1;
            _app.Shutdown();
        }
    }

    private string PrepareSite()
    {
        var site = Path.Combine(_data, "panel-site");
        Directory.CreateDirectory(site);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "panel.html"), Path.Combine(site, "panel.html"), true);
        if (_font is not null && File.Exists(_font))
        {
            File.Copy(_font, Path.Combine(site, "roboto-flex.woff2"), true);
        }

        return site;
    }

    private nint HookCallback(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            var data = System.Runtime.InteropServices.Marshal.PtrToStructure<Native.MsLlHookStruct>(lParam);
            _hookPt = data.Pt;
            _hookInjected = (data.Flags & Native.LlmhfInjected) != 0;
            Interlocked.Increment(ref _hookEvents);
        }

        return Native.CallNextHookEx(_hook, code, wParam, lParam);
    }

    private void ReadCommands()
    {
        string? line;
        using var input = new StreamReader(Console.OpenStandardInput(), new System.Text.UTF8Encoding(false));
        while ((line = input.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            string cmd = "?";
            try
            {
                var command = JsonNode.Parse(line)!.AsObject();
                cmd = command["cmd"]?.GetValue<string>() ?? "?";
                var reply = Handle(cmd, command);
                reply["ok"] = true;
                reply["cmd"] = cmd;
                Write(reply);
                if (cmd == "quit")
                {
                    Shutdown();
                    return;
                }
            }
            catch (Exception error)
            {
                Write(new { ok = false, cmd, error = error.Message });
            }
        }

        Shutdown();
    }

    private JsonObject Handle(string cmd, JsonObject command)
    {
        switch (cmd)
        {
            case "show":
                {
                    var paint = _ui.Invoke(() => _overlay.ShowPanel());
                    var painted = paint.Wait(TimeSpan.FromSeconds(5));
                    double? ms = painted ? Math.Round(paint.Result, 1) : null;
                    if (ms is not null)
                    {
                        lock (_showToPaintMs)
                        {
                            _showToPaintMs.Add(ms.Value);
                        }
                    }

                    return new JsonObject { ["showToPaintMs"] = ms, ["painted"] = painted };
                }

            case "hide":
                _ui.Invoke(() => _overlay.HidePanel());
                return [];
            case "state":
                return State();
            case "move":
                {
                    var (x, y) = (Int(command, "x"), Int(command, "y"));
                    var sent = Native.MoveCursor(x, y);
                    Thread.Sleep(80);
                    return Cursor(sent);
                }

            case "click":
                {
                    var (x, y) = (Int(command, "x"), Int(command, "y"));
                    var moved = Native.MoveCursor(x, y);
                    Thread.Sleep(80);
                    var sent = moved && Native.MoveCursor(x, y, leftClick: true);
                    Thread.Sleep(150);
                    return Cursor(sent);
                }

            case "clip":
                {
                    Native.GetWindowRect(_overlay.Handle, out var rect);
                    var clipped = Native.ClipCursor(ref rect);
                    Native.GetClipCursor(out var clip);
                    return new JsonObject { ["clipped"] = clipped, ["rect"] = Json(rect.ToJson()), ["clip"] = Json(clip.ToJson()) };
                }

            case "unclip":
                {
                    var cleared = Native.ClipCursorNone(0);
                    Native.GetClipCursor(out var clip);
                    return new JsonObject { ["unclipped"] = cleared, ["clip"] = Json(clip.ToJson()) };
                }

            case "hit":
                {
                    var root = Native.Root(Native.WindowFromPoint(new Native.Point { X = Int(command, "x"), Y = Int(command, "y") }));
                    return new JsonObject { ["root"] = (long)root, ["isOverlay"] = root == _overlay.Handle };
                }

            case "find":
                {
                    var hwnd = Native.FindBrowserWindow((uint)Int(command, "pid"));
                    return new JsonObject { ["hwnd"] = (long)hwnd };
                }

            case "fg":
                {
                    var (foreground, method) = Native.BringToFront(Hwnd(command));
                    return new JsonObject { ["foreground"] = foreground, ["method"] = method, ["state"] = Foreground() };
                }

            case "minimize":
                {
                    var hwnd = Hwnd(command);
                    var sent = Native.ShowWindowAsync(hwnd, Native.SwShowMinNoActive);
                    var iconic = WaitIconic(hwnd, true);
                    return new JsonObject { ["sent"] = sent, ["iconic"] = iconic, ["state"] = Foreground() };
                }

            case "restore":
                {
                    var hwnd = Hwnd(command);
                    var sent = Native.ShowWindowAsync(hwnd, Native.SwRestore);
                    var iconic = WaitIconic(hwnd, false);
                    return new JsonObject { ["sent"] = sent, ["iconic"] = iconic, ["state"] = Foreground() };
                }

            case "standin":
                {
                    var show = command["show"]?.GetValue<bool>() ?? false;
                    if (!show)
                    {
                        _ui.Invoke(() => _standin.Hide());
                        return new JsonObject { ["state"] = Foreground() };
                    }

                    _ui.Invoke(() => _standin.Show());
                    Thread.Sleep(300);
                    var (foreground, method) = Native.BringToFront(_standin.Handle);
                    return new JsonObject { ["foreground"] = foreground, ["method"] = method, ["state"] = Foreground() };
                }

            case "shot":
                return Shot(command["path"]!.GetValue<string>());
            case "quit":
                return [];
            default:
                throw new InvalidOperationException($"unknown command {cmd}");
        }
    }

    private static int Int(JsonObject command, string name) => command[name]!.GetValue<int>();

    private static nint Hwnd(JsonObject command) => (nint)command["hwnd"]!.GetValue<long>();

    private static JsonNode? Json(object value) => JsonSerializer.SerializeToNode(value);

    private static bool WaitIconic(nint hwnd, bool iconic)
    {
        for (var i = 0; i < 60; i++)
        {
            if (Native.IsIconic(hwnd) == iconic)
            {
                Thread.Sleep(300);
                return Native.IsIconic(hwnd);
            }

            Thread.Sleep(50);
        }

        return Native.IsIconic(hwnd);
    }

    private JsonObject Cursor(bool sent)
    {
        Native.GetCursorPos(out var cursor);
        return new JsonObject
        {
            ["sent"] = sent,
            ["cursor"] = Json(new { x = cursor.X, y = cursor.Y }),
            ["hook"] = Json(new { x = _hookPt.X, y = _hookPt.Y, events = _hookEvents, injected = _hookInjected }),
        };
    }

    private static JsonObject Foreground()
    {
        var foreground = Native.GetForegroundWindow();
        var root = Native.Root(foreground);
        return new JsonObject { ["hwnd"] = (long)foreground, ["root"] = (long)root, ["pid"] = Native.ProcessOf(root), ["class"] = Native.ClassName(root) };
    }

    private JsonObject State()
    {
        var overlay = _overlay.Handle;
        Native.GetWindowRect(overlay, out var rect);
        var inset = Math.Min(60, Math.Min((rect.Right - rect.Left) / 4, (rect.Bottom - rect.Top) / 4));
        var probes = new (string Name, int X, int Y)[]
        {
            ("center", (rect.Left + rect.Right) / 2, (rect.Top + rect.Bottom) / 2),
            ("topLeft", rect.Left + inset, rect.Top + inset),
            ("topRight", rect.Right - 1 - inset, rect.Top + inset),
            ("bottomLeft", rect.Left + inset, rect.Bottom - 1 - inset),
            ("bottomRight", rect.Right - 1 - inset, rect.Bottom - 1 - inset),
        };
        var points = new JsonArray();
        foreach (var (name, x, y) in probes)
        {
            var hit = Native.WindowFromPoint(new Native.Point { X = x, Y = y });
            var root = Native.Root(hit);
            points.Add(Json(new { name, x, y, hwnd = (long)hit, root = (long)root, rootIsOverlay = root == overlay, @class = Native.ClassName(hit), pid = Native.ProcessOf(hit) }));
        }

        var (keys, threadAwareness, visible) = _ui.Invoke(() => (_overlay.KeyRects(), Native.GetAwarenessFromDpiAwarenessContext(Native.GetThreadDpiAwarenessContext()), _overlay.IsVisible));
        Native.GetProcessDpiAwareness(0, out var processAwareness);
        Native.GetCursorPos(out var cursor);
        Native.GetClipCursor(out var clip);
        var (width, height) = Native.Screen();
        double[] times;
        lock (_showToPaintMs)
        {
            times = [.. _showToPaintMs];
        }

        return new JsonObject
        {
            ["technique"] = _technique,
            ["overlay"] = Json(new { hwnd = (long)overlay, visible, win32Visible = Native.IsWindowVisible(overlay), rect = rect.ToJson(), exStyle = (long)Native.GetWindowLongPtr(overlay, Native.GwlExStyle) }),
            ["points"] = points,
            ["foreground"] = Foreground(),
            ["dpi"] = Json(new { window = Native.GetDpiForWindow(overlay), system = Native.GetDpiForSystem(), processAwareness, threadAwareness }),
            ["screen"] = Json(new { width, height }),
            ["cursor"] = Json(new { x = cursor.X, y = cursor.Y }),
            ["clip"] = Json(clip.ToJson()),
            ["hook"] = Json(new { installed = _hook != 0, x = _hookPt.X, y = _hookPt.Y, events = _hookEvents, injected = _hookInjected }),
            ["activation"] = Json(new
            {
                activated = _overlay.ActivatedCount,
                ncActivated = _overlay.NcActivated,
                setFocus = _overlay.SetFocusCount,
                deactivated = _overlay.DeactivatedCount,
                mouseActivate = _overlay.MouseActivate,
                webViewGotFocus = _overlay.WebViewGotFocus,
            }),
            ["panel"] = Json(new { hover = _overlay.Hover, lastHover = _overlay.LastHover, click = _overlay.Click, clicks = _overlay.Clicks, font = _overlay.Font }),
            ["showToPaintMs"] = Json(times),
            ["startupMs"] = Math.Round(_startupMs, 1),
            ["memory"] = Memory(),
            ["keys"] = Json(keys.Select(k => new { key = k.Key, x = k.X, y = k.Y, width = k.Width, height = k.Height })),
        };
    }

    private static JsonObject Memory()
    {
        using var self = Process.GetCurrentProcess();
        var children = new JsonArray();
        long totalPrivate = self.PrivateMemorySize64;
        long totalWorkingSet = self.WorkingSet64;
        foreach (var (pid, name) in Native.Descendants(Environment.ProcessId))
        {
            try
            {
                using var child = Process.GetProcessById(pid);
                totalPrivate += child.PrivateMemorySize64;
                totalWorkingSet += child.WorkingSet64;
                children.Add(Json(new { pid, name, privateMb = Mb(child.PrivateMemorySize64), workingSetMb = Mb(child.WorkingSet64) }));
            }
            catch (ArgumentException)
            {
                // The child exited between the snapshot and the read.
            }
        }

        return new JsonObject
        {
            ["selfPrivateMb"] = Mb(self.PrivateMemorySize64),
            ["selfWorkingSetMb"] = Mb(self.WorkingSet64),
            ["children"] = children,
            ["totalPrivateMb"] = Mb(totalPrivate),
            ["totalWorkingSetMb"] = Mb(totalWorkingSet),
        };
    }

    private static double Mb(long bytes) => Math.Round(bytes / 1048576.0, 1);

    /// <summary>Full primary screen in this process's coordinates, scaled down to at most 1920 px wide.</summary>
    private static JsonObject Shot(string path)
    {
        var (width, height) = Native.Screen();
        using var full = new System.Drawing.Bitmap(width, height);
        using (var graphics = System.Drawing.Graphics.FromImage(full))
        {
            graphics.CopyFromScreen(0, 0, 0, 0, full.Size, System.Drawing.CopyPixelOperation.SourceCopy);
        }

        var scale = Math.Min(1.0, 1920.0 / width);
        using var small = new System.Drawing.Bitmap(full, (int)(width * scale), (int)(height * scale));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        small.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        return new JsonObject { ["path"] = path, ["width"] = small.Width, ["height"] = small.Height };
    }

    private void Shutdown()
    {
        Native.ClipCursorNone(0);
        _ui.Invoke(() =>
        {
            if (_hook != 0)
            {
                Native.UnhookWindowsHookEx(_hook);
                _hook = 0;
            }

            _overlay.Close();
            _standin.Close();
            _app.Shutdown();
        });
    }

    private static void Write(object message)
    {
        var line = message is JsonNode node ? node.ToJsonString() : JsonSerializer.Serialize(message);
        lock (OutputLock)
        {
            Output.WriteLine(line);
        }
    }
}
