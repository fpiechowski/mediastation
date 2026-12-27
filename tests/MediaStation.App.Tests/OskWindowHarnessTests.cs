using System.Windows;
using System.Windows.Interop;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.4 (AD-9, AD-15): the Win32 side of the keyboard window on a real WPF window and a real WindowManager thread. The extended style, the answer to
/// <c>WM_MOUSEACTIVATE</c>, the <c>oskWindowActivated</c> entries, the rounded region, and that showing and hiding through the WindowManager neither
/// activates the window nor moves the foreground. The panel itself (XAML) needs the application's resources and is exercised by the live check.
/// It reads the foreground, so it shares the collection of the tests that move it (the Notepad test of ticket 8.7) and never runs beside them.
/// </summary>
[Collection("ForegroundHarness")]
[Trait("Category", "Desktop")]
public class OskWindowHarnessTests
{
    private const uint ChromeStyle = (uint)(WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW);

    private const uint Topmost = (uint)WINDOW_EX_STYLE.WS_EX_TOPMOST;

    /// <summary>A window like the keyboard's, off every screen: no frame, not in the taskbar, never activated by being shown.</summary>
    private static Window MakeWindow() => new()
    {
        WindowStyle = WindowStyle.None,
        ResizeMode = ResizeMode.NoResize,
        ShowInTaskbar = false,
        ShowActivated = false,
        AllowsTransparency = false,
        Width = 400,
        Height = 120,
        Left = SystemParameters.VirtualScreenLeft - 2000,
        Top = 0,
    };

    private static (Window Window, OskWindowChrome Chrome, RecordingLog Log, long Hwnd) Attached()
    {
        var window = MakeWindow();
        var hwnd = new WindowInteropHelper(window).EnsureHandle();
        var log = new RecordingLog();
        var chrome = new OskWindowChrome(HwndSource.FromHwnd(hwnd)!, log);
        chrome.Attach();
        return (window, chrome, log, hwnd.ToInt64());
    }

    private static nint Send(long hwnd, uint message, nuint wParam = 0, nint lParam = 0) =>
        (nint)(nuint)PInvoke.SendMessage(new HWND((nint)hwnd), message, (WPARAM)wParam, (LPARAM)lParam).Value;

    [Fact]
    public void The_window_gets_the_noactivate_and_toolwindow_style_and_is_not_topmost_before_its_first_show()
    {
        StaThread.Run(() =>
        {
            var (window, chrome, _, hwnd) = Attached();
            using (chrome)
            {
                var style = (uint)PInvoke.GetWindowLong(new HWND((nint)hwnd), WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);

                Assert.Equal(ChromeStyle, style & ChromeStyle);
                Assert.Equal(0u, style & Topmost);
                window.Close();
            }
        });
    }

    [Fact]
    public void A_click_on_the_window_is_answered_with_no_activate()
    {
        StaThread.Run(() =>
        {
            var (window, chrome, log, hwnd) = Attached();
            using (chrome)
            {
                var answer = Send(hwnd, PInvoke.WM_MOUSEACTIVATE);

                Assert.Equal(3, answer);
                Assert.Empty(log.Entries);
                window.Close();
            }
        });
    }

    [Fact]
    public void Every_sign_of_an_activation_is_one_warn_with_the_message_name_and_nothing_else()
    {
        StaThread.Run(() =>
        {
            var (window, chrome, log, hwnd) = Attached();
            using (chrome)
            {
                // Each message may bring others along (WPF's own handling of an activation sets the focus), so the entries are checked by name.
                foreach (var (message, name) in new (uint, string)[] { (PInvoke.WM_ACTIVATE, "WM_ACTIVATE"), (PInvoke.WM_NCACTIVATE, "WM_NCACTIVATE"), (PInvoke.WM_SETFOCUS, "WM_SETFOCUS") })
                {
                    var before = log.Entries.Count(entry => (string)entry.Data!["message"]! == name);
                    Send(hwnd, message, message == PInvoke.WM_SETFOCUS ? 0 : (nuint)1);
                    Assert.True(log.Entries.Count(entry => (string)entry.Data!["message"]! == name) > before, name);
                }

                Assert.All(log.Entries, entry =>
                {
                    Assert.Equal(LogLevel.Warn, entry.Level);
                    Assert.Equal("osk", entry.Src);
                    Assert.Equal("oskWindowActivated", entry.Msg);
                    Assert.Equal(["message"], entry.Data!.Keys);
                });
                Assert.Equal(log.Entries.Count, chrome.Activations);
                window.Close();
            }
        });
    }

    [Fact]
    public void A_deactivation_is_not_an_activation()
    {
        StaThread.Run(() =>
        {
            var (window, chrome, log, hwnd) = Attached();
            using (chrome)
            {
                Send(hwnd, PInvoke.WM_ACTIVATE, 0);
                Send(hwnd, PInvoke.WM_NCACTIVATE, 0);

                Assert.Empty(log.Entries);
                Assert.Equal(0, chrome.Activations);
                window.Close();
            }
        });
    }

    [Fact]
    public void The_corners_are_a_region_of_the_window_size()
    {
        StaThread.Run(() =>
        {
            var (window, chrome, _, hwnd) = Attached();
            using (chrome)
            {
                chrome.RoundCorners(400, 120, 22);

                var kind = PInvoke.GetWindowRgnBox(new HWND((nint)hwnd), out var box);

                Assert.NotEqual(0, (int)kind);
                Assert.InRange(box.right - box.left, 400, 401);
                Assert.InRange(box.bottom - box.top, 120, 121);
                window.Close();
            }
        });
    }

    /// <summary>
    /// The path of a show: the window is shown once by WPF (off every screen, no activation), hidden by the WindowManager, then shown and hidden again by it. The
    /// foreground stays where it was, and the chrome sees no activation at all.
    /// </summary>
    [Fact]
    public void Showing_and_hiding_through_the_window_manager_neither_activates_the_window_nor_moves_the_foreground()
    {
        StaThread.Run(() =>
        {
            var (window, chrome, chromeLog, hwnd) = Attached();
            using (chrome)
            {
                var managerLog = new RecordingLog();
                using var port = new Win32WindowManagerPort(managerLog, static _ => { });
                port.Start();
                var handle = new HWND((nint)hwnd);

                window.Show();
                var foregroundBefore = PInvoke.GetForegroundWindow();
                port.HideOsk(hwnd, 0);
                WaitFor(() => !PInvoke.IsWindowVisible(handle), "hidden after the first show");

                port.ShowOsk(hwnd, 1);
                WaitFor(() => PInvoke.IsWindowVisible(handle), "shown by the window manager");
                Assert.Equal(foregroundBefore, PInvoke.GetForegroundWindow());

                port.HideOsk(hwnd, 1);
                WaitFor(() => !PInvoke.IsWindowVisible(handle), "hidden by the window manager");

                // A second show after a hide: WPF keeps the window alive, only the system's visibility changes.
                port.ShowOsk(hwnd, 2);
                WaitFor(() => PInvoke.IsWindowVisible(handle), "shown again");
                port.HideOsk(hwnd, 2);
                WaitFor(() => !PInvoke.IsWindowVisible(handle), "hidden again");

                Assert.Equal(foregroundBefore, PInvoke.GetForegroundWindow());
                Assert.Equal(Topmost, (uint)PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE) & Topmost);
                Assert.Equal(0, chrome.Activations);
                Assert.Empty(chromeLog.Entries);
                var shown = managerLog.Entries.Where(entry => entry.Msg == "oskWindowShown").ToList();
                Assert.Equal(2, shown.Count);
                Assert.All(shown, entry => Assert.Equal("completed", entry.Data!["result"]));
                Assert.All(shown, entry => Assert.True((long)entry.Data!["visibleMs"]! < 1000));
                Assert.Equal(3, managerLog.Entries.Count(entry => entry.Msg == "oskWindowHidden"));
                window.Close();
            }
        });
    }

    /// <summary>A request the window manager will never run is an entry with <c>Unexpected</c>, never silence (the same rule as a window command).</summary>
    [Fact]
    public void A_keyboard_request_to_a_stopped_window_manager_is_an_unexpected_entry()
    {
        var managerLog = new RecordingLog();
        var port = new Win32WindowManagerPort(managerLog, static _ => { });
        var failed = new List<long>();
        port.OskShowFailed += failed.Add;
        port.Start();
        port.Dispose();

        port.ShowOsk(0x1234, 1);
        port.HideOsk(0x1234, 1);

        Assert.Equal("Unexpected", Assert.Single(managerLog.Entries, entry => entry.Msg == "oskWindowShown").Data!["result"]);
        Assert.Equal("Unexpected", Assert.Single(managerLog.Entries, entry => entry.Msg == "oskWindowHidden").Data!["result"]);

        // Raised on the caller's thread for the show of the dead port (ticket 8.8, DW-233); a hide has no failure event.
        Assert.Equal([1L], failed);
    }

    /// <summary>The <c>ExecuteOsk</c> path of a started port: a show that returns <c>false</c> (no such window) raises <c>OskShowFailed</c> once with its <c>showId</c>; a hide raises nothing.</summary>
    [Fact]
    public void A_show_of_a_window_that_does_not_exist_raises_osk_show_failed_once_with_its_show_id()
    {
        var managerLog = new RecordingLog();
        using var port = new Win32WindowManagerPort(managerLog, static _ => { });
        var failed = new List<long>();
        port.OskShowFailed += showId =>
        {
            lock (failed)
            {
                failed.Add(showId);
            }
        };
        port.Start();

        port.ShowOsk(0x7FFF0001, 7);
        port.HideOsk(0x7FFF0001, 7);
        Poll(() => managerLog.Entries.Any(entry => entry.Msg == "oskWindowHidden"), "both requests executed");

        lock (failed)
        {
            Assert.Equal([7L], failed);
        }

        Assert.Equal("WindowNotFound", Assert.Single(managerLog.Entries, entry => entry.Msg == "oskWindowShown").Data!["result"]);
    }

    /// <summary>The single FIFO on the real port (ticket 8.8, DW-231): a hide queued before a window command is executed before it. No shell handle is set, so <c>ShowShell</c> ends in its entry with <c>WindowNotFound</c>; the order of the entries is the order of execution.</summary>
    [Fact]
    public void A_hide_queued_before_show_shell_is_executed_before_it_on_the_real_port()
    {
        var managerLog = new RecordingLog();
        using var port = new Win32WindowManagerPort(managerLog, static _ => { });
        port.Start();

        port.HideOsk(0x7FFF0001, 3);
        port.Execute(new MediaStation.Core.Contracts.ShowShell(9));
        Poll(() => managerLog.Entries.Any(entry => entry.Msg == "windowCommand" && Equals(entry.Data!["type"], "ShowShell")), "ShowShell executed");

        var entries = managerLog.Entries.ToList();
        var hidden = entries.FindIndex(entry => entry.Msg == "oskWindowHidden");
        var shell = entries.FindIndex(entry => entry.Msg == "windowCommand" && Equals(entry.Data!["type"], "ShowShell"));
        Assert.True(hidden >= 0 && hidden < shell, $"oskWindowHidden at {hidden}, ShowShell at {shell}");
    }

    /// <summary>
    /// Thread-safe fake of <see cref="IWindowApi"/> for the race below: the WindowManager thread and the test thread both touch it, so every call is
    /// recorded under a lock, in the order it arrived (a copy of the single-threaded <c>OskWindowExecutorTests.Api</c> with the lock; DW-253).
    /// </summary>
    private sealed class LockedWindowApi : IWindowApi
    {
        private readonly object _gate = new();
        private readonly List<string> _calls = [];

        public List<string> Calls
        {
            get
            {
                lock (_gate)
                {
                    return [.. _calls];
                }
            }
        }

        private bool Record(string call)
        {
            lock (_gate)
            {
                _calls.Add(call);
            }

            return true;
        }

        public bool IsWindow(long hwnd) => true;

        public bool IsIconic(long hwnd) => false;

        public bool IsVisible(long hwnd) => Calls.Contains("showOsk");

        public string? AppUserModelId(long hwnd) => null;

        public bool IsCloaked(long hwnd) => false;

        public bool IsChromiumKiosk(long hwnd) => false;

        public bool ShowAsync(long hwnd, WindowShow show) => Record($"show:{show}");

        public bool RaiseAsync(long hwnd) => Record("raise");

        public bool ShowOskWindow(long hwnd) => Record("showOsk");

        public bool SetForeground(long hwnd) => Record("setForeground");

        public bool SimulateAlt() => Record("alt");

        public bool SetForegroundAttached(long hwnd) => Record("attach");

        public ForegroundWindow GetForeground() => new(0, 0);

        public IReadOnlyList<WindowInfo> EnumerateTopLevel() => [];
    }

    /// <summary>A keyboard window whose <c>Present</c> waits for the test: the show is "drawn" on the window thread while the hide comes from another one.</summary>
    private sealed class BlockedSurface : IOskSurface
    {
        public ManualResetEventSlim InPresent { get; } = new(false);

        public ManualResetEventSlim Release { get; } = new(false);

        public long Hwnd => 0x7777;

        public void Reposition()
        {
        }

        public void Present(MediaStation.App.Shell.OskView view)
        {
            InPresent.Set();
            Release.Wait(TimeSpan.FromSeconds(10));
        }

        public string? LoadedFontFamily() => null;

        public string? LoadedBodyFontFamily() => null;

        public event Action<MediaStation.App.Shell.OskPointerEvent>? Pointer
        {
            add { }
            remove { }
        }
    }

    private sealed class NoSink : MediaStation.Core.Ports.IWebTextSink, MediaStation.Core.Ports.IForegroundTextSink
    {
        public void InsertText(string appId, string text)
        {
        }

        public void DeleteBackward(string appId)
        {
        }

        public void TypeText(long hwnd, string text)
        {
        }

        public void EraseBackward(long hwnd)
        {
        }
    }

    /// <summary>
    /// The race of <c>Hide(n)</c> with <c>OnShow(n)</c> on two threads, on the real port and the real WindowManager thread over a fake <see cref="IWindowApi"/> (DW-253):
    /// <c>Show(n)</c> is stuck in <c>Present</c> on the window thread, <c>Hide(n)</c> and then <c>ShowShell</c> come from another thread. The hide reaches the
    /// WindowManager first (<c>SW_HIDE</c> before the shell is brought back), and the show that comes out of <c>Present</c> sees <c>closedThrough</c> and never
    /// asks for <c>SetWindowPos(SHOW)</c>.
    /// </summary>
    [Fact]
    public void A_hide_that_overtakes_a_show_stuck_in_present_reaches_the_window_before_the_shell_and_the_show_never_does()
    {
        var api = new LockedWindowApi();
        var managerLog = new RecordingLog();
        var oskLog = new RecordingLog();
        using var manager = new Win32WindowManagerPort(managerLog, static _ => { }, api);
        manager.SetShellHandle(0x5555);
        manager.Start();
        var surface = new BlockedSurface();
        var sink = new NoSink();
        using var osk = new WindowOskPort(
            surface,
            manager,
            sink,
            sink,
            static _ => { },
            static () => 0,
            work => new Thread(() => work()) { IsBackground = true, Name = "test-window-thread" }.Start(),
            oskLog);

        osk.Show(new MediaStation.Core.Contracts.ShowOsk(1, MediaStation.Core.Contracts.OskTarget.Web("netflix"), 7));
        Assert.True(surface.InPresent.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken), "Present entered");

        osk.Hide(new MediaStation.Core.Contracts.HideOsk(2, 7));
        manager.Execute(new MediaStation.Core.Contracts.ShowShell(9));
        Poll(() => api.Calls.Contains("setForeground"), "ShowShell executed");
        surface.Release.Set();
        Poll(() => oskLog.Entries.Any(entry => entry.Msg == "oskShowSkipped"), "the show was skipped");

        var calls = api.Calls;
        var hide = calls.IndexOf($"show:{WindowShow.HideOsk}");
        var shell = calls.IndexOf($"show:{WindowShow.Show}");
        Assert.True(hide >= 0 && hide < shell, $"SW_HIDE at {hide}, shell Show at {shell}: {string.Join(", ", calls)}");
        Assert.DoesNotContain("showOsk", calls);
    }

    private static void Poll(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            Thread.Sleep(20);
        }

        Assert.Fail($"Timed out: {what}.");
    }

    private static void WaitFor(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            // The window's thread has to pump for the asynchronous calls to land on it.
            MessageOnlyWindow.Pump(TimeSpan.FromMilliseconds(20));
            if (condition())
            {
                return;
            }
        }

        Assert.Fail($"Timed out: {what}.");
    }
}
