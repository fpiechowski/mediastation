using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>
/// DW-40 (ticket 14.7, AD-9, AD-4): a change of the screen under an open keyboard puts the keyboard again on the monitor of the shell, a closed keyboard is left alone,
/// and one <c>displayChanged</c> entry says whether the shell and the window in front cover the new screen. The source, the window, the read of the layout and the
/// window thread are fakes: no real window opens.
/// </summary>
public class DisplayChangeReporterTests
{
    private const long OskHwnd = 0x7777;
    private const double StageWidth = 1920;
    private const double StageHeight = 1080;
    private const double Gutter = 112;
    private const double SafeY = 54;
    private const double PanelWidth = 1696;
    private const double PanelHeight = 332;

    private sealed class FakeSource : IDisplayChangeSource
    {
        public int Starts { get; private set; }

        public bool Disposed { get; private set; }

        public bool Subscribed => Changed is not null;

        public event global::System.Action? Changed;

        public void Start() => Starts++;

        public void Dispose() => Disposed = true;

        /// <summary>The system says the screen changed.</summary>
        public void Raise() => Changed?.Invoke();
    }

    /// <summary>A keyboard window that places itself on the fake monitor of the shell each time it is asked, as <c>OskWindow.Reposition</c> does.</summary>
    private sealed class PlacingSurface(Func<OskMonitor> monitor) : IOskSurface
    {
        public long Hwnd => OskHwnd;

        /// <summary>The placement of every <c>Reposition</c>, in order.</summary>
        public List<OskPlacement> Placements { get; } = [];

        public bool RepositionThrows { get; set; }

        public void Reposition()
        {
            if (RepositionThrows)
            {
                throw new InvalidOperationException("boom");
            }

            Placements.Add(OskPlacement.OnMonitor(monitor(), StageWidth, StageHeight, Gutter, SafeY, PanelWidth, PanelHeight));
        }

        public void Present(OskView view)
        {
        }

        public string? LoadedFontFamily() => "Roboto Flex";

        public string? LoadedBodyFontFamily() => "Roboto Flex";

        public event global::System.Action<OskPointerEvent>? Pointer
        {
            add { }
            remove { }
        }
    }

    private sealed class NoVisibility : IOskWindowVisibility
    {
        public event global::System.Action<long>? OskShowFailed;

        public void RaiseShowFailed(long showId) => OskShowFailed?.Invoke(showId);

        public void ShowOsk(long hwnd, long showId)
        {
        }

        public void HideOsk(long hwnd, long showId)
        {
        }
    }

    private sealed class NoSink : IWebTextSink, IForegroundTextSink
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

    private static readonly DisplayRect Uhd = new(0, 0, 3840, 2160);

    private static DisplayLayout CoveringLayout() =>
        new(Uhd, 192, new DisplayRect(-8, -8, 3856, 2176), new DisplayForeground(0x1234, 4321, new DisplayRect(0, 0, 3840, 2160)));

    private sealed class Rig
    {
        public Rig()
        {
            Surface = new PlacingSurface(() => Monitor);
            Visibility = new NoVisibility();
            var sink = new NoSink();
            Port = new WindowOskPort(Surface, Visibility, sink, sink, Posted.Add, () => 10_000, work => Scheduled.Enqueue(work), Log);
            Reporter = new DisplayChangeReporter(Source, () => Read(), Port.DisplayChanged, work => Scheduled.Enqueue(work), Log);
        }

        /// <summary>The fake monitor of the shell; the test changes it as the screen changes.</summary>
        public OskMonitor Monitor { get; set; } = new(0, 0, 1920, 1080, 1.0);

        public Func<DisplayLayout> Read { get; set; } = CoveringLayout;

        public FakeSource Source { get; } = new();

        public PlacingSurface Surface { get; }

        public NoVisibility Visibility { get; }

        public WindowOskPort Port { get; }

        public DisplayChangeReporter Reporter { get; }

        public RecordingLog Log { get; } = new();

        public List<IOrchestratorMessage> Posted { get; } = [];

        public Queue<global::System.Action> Scheduled { get; } = new();

        /// <summary>The window thread: runs what was scheduled; nothing may have run inline.</summary>
        public void RunWindowThread()
        {
            while (Scheduled.TryDequeue(out var work))
            {
                work();
            }
        }

        public void Open(long showId = 1)
        {
            Port.Show(new ShowOsk(100 + showId, OskTarget.Web("netflix"), showId));
            RunWindowThread();
        }

        public LogEntry[] Entries(string msg) => Log.Entries.Where(entry => entry.Msg == msg).ToArray();
    }

    // ── Rows of the matrix ───────────────────────────────────────────────────

    [Fact]
    public void An_open_keyboard_is_placed_again_on_the_new_monitor_and_the_log_says_which_show()
    {
        var rig = new Rig();
        rig.Open(3);
        var placed = rig.Surface.Placements.Count;
        rig.Monitor = new OskMonitor(0, 0, 1280, 720, 1.0);

        rig.Source.Raise();

        // Nothing ran on the thread of the source: the port and the reporter only queued.
        Assert.Equal(placed, rig.Surface.Placements.Count);
        rig.RunWindowThread();

        Assert.Equal(placed + 1, rig.Surface.Placements.Count);
        var now = rig.Surface.Placements[^1];
        Assert.True(now.Left >= 0 && now.Left + now.Width <= 1280);
        Assert.True(now.Top >= 0 && now.Top + now.Height <= 720);
        var repositioned = Assert.Single(rig.Entries("oskRepositioned"));
        Assert.Equal(LogLevel.Info, repositioned.Level);
        Assert.Equal(3L, repositioned.Data!["showId"]);
    }

    [Fact]
    public void A_closed_keyboard_gets_no_reposition_and_the_log_has_only_displayChanged()
    {
        var rig = new Rig();
        rig.Open(1);
        rig.Port.Hide(new HideOsk(300, 1));
        rig.RunWindowThread();
        var placed = rig.Surface.Placements.Count;

        rig.Source.Raise();
        rig.RunWindowThread();

        Assert.Equal(placed, rig.Surface.Placements.Count);
        Assert.Empty(rig.Entries("oskRepositioned"));
        Assert.Single(rig.Entries("displayChanged"));
    }

    [Fact]
    public void A_keyboard_that_was_never_shown_gets_no_reposition()
    {
        var rig = new Rig();

        rig.Source.Raise();
        rig.RunWindowThread();

        Assert.Empty(rig.Surface.Placements);
        Assert.Empty(rig.Entries("oskRepositioned"));
        Assert.Single(rig.Entries("displayChanged"));
    }

    [Fact]
    public void A_show_that_the_window_manager_did_not_make_visible_is_not_placed_again()
    {
        var rig = new Rig();
        rig.Open(2);
        rig.Visibility.RaiseShowFailed(2);
        var placed = rig.Surface.Placements.Count;

        rig.Source.Raise();
        rig.RunWindowThread();

        Assert.Equal(placed, rig.Surface.Placements.Count);
        Assert.Empty(rig.Entries("oskRepositioned"));
    }

    [Fact]
    public void A_series_of_changes_places_the_keyboard_each_time_and_numbers_the_entries_in_order()
    {
        var rig = new Rig();
        rig.Open(1);
        var placed = rig.Surface.Placements.Count;

        // TV off, then TV on.
        rig.Source.Raise();
        rig.Source.Raise();
        rig.RunWindowThread();

        Assert.Equal(placed + 2, rig.Surface.Placements.Count);
        Assert.Equal(2, rig.Entries("oskRepositioned").Length);
        Assert.Equal([1L, 2L], rig.Entries("displayChanged").Select(entry => entry.Data!["seq"]).ToArray());
    }

    [Fact]
    public void The_entry_has_the_monitor_the_shell_the_foreground_and_the_two_covers_flags_in_pixels()
    {
        var rig = new Rig();

        rig.Source.Raise();
        rig.RunWindowThread();

        var entry = Assert.Single(rig.Entries("displayChanged"));
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal(DisplayChangeReporter.Src, entry.Src);
        var data = entry.Data!;
        Assert.Equal(1L, data["seq"]);
        Assert.Equal(192, data["shellDpi"]);
        Assert.Equal(Rect(0, 0, 3840, 2160), (IReadOnlyDictionary<string, object?>)data["monitor"]!, new RectComparer());
        Assert.Equal(Rect(-8, -8, 3856, 2176), (IReadOnlyDictionary<string, object?>)data["shell"]!, new RectComparer());
        var foreground = (IReadOnlyDictionary<string, object?>)data["foreground"]!;
        Assert.Equal(0x1234L, foreground["hwnd"]);
        Assert.Equal(4321, foreground["pid"]);
        Assert.Equal(3840, foreground["width"]);
        Assert.Equal(true, data["shellCovers"]);
        Assert.Equal(true, data["foregroundCovers"]);
        Assert.False(data.ContainsKey("error"));
    }

    [Fact]
    public void At_300_percent_the_entry_carries_the_dpi_of_the_monitor_of_the_shell_and_the_shell_still_covers_it()
    {
        // AD-8, AD-15: shellDpi is the DPI of the monitor of the shell at the time of the read (288 at 300%), and in a PerMonitorV2 process the rectangles are physical
        // pixels, so the shell window of the whole 3840x2160 monitor covers it at every scale.
        var rig = new Rig { Read = () => new DisplayLayout(Uhd, 288, new DisplayRect(0, 0, 3840, 2160), new DisplayForeground(0x1234, 4321, new DisplayRect(0, 0, 3840, 2160))) };

        rig.Source.Raise();
        rig.RunWindowThread();

        var data = Assert.Single(rig.Entries("displayChanged")).Data!;
        Assert.Equal(288, data["shellDpi"]);
        Assert.Equal(true, data["shellCovers"]);
        Assert.Equal(true, data["foregroundCovers"]);
    }

    [Fact]
    public void A_foreground_window_that_does_not_cover_the_monitor_is_told_apart_from_the_shell_that_does()
    {
        var rig = new Rig
        {
            Read = () => new DisplayLayout(Uhd, 192, new DisplayRect(-8, -8, 3856, 2176), new DisplayForeground(0x1234, 4321, new DisplayRect(0, 0, 1920, 1080))),
        };

        rig.Source.Raise();
        rig.RunWindowThread();

        var data = Assert.Single(rig.Entries("displayChanged")).Data!;
        Assert.Equal(true, data["shellCovers"]);
        Assert.Equal(false, data["foregroundCovers"]);
    }

    [Fact]
    public void No_window_in_front_gives_a_null_foreground_and_foregroundCovers_false()
    {
        var rig = new Rig { Read = () => new DisplayLayout(Uhd, 192, new DisplayRect(-8, -8, 3856, 2176), null) };

        rig.Source.Raise();
        rig.RunWindowThread();

        var data = Assert.Single(rig.Entries("displayChanged")).Data!;
        Assert.Null(data["foreground"]);
        Assert.Equal(false, data["foregroundCovers"]);
        Assert.Equal(true, data["shellCovers"]);
    }

    [Fact]
    public void A_read_that_throws_leaves_an_entry_with_null_fields_and_the_error_and_the_keyboard_is_still_placed_again()
    {
        var rig = new Rig { Read = () => throw new InvalidOperationException("boom") };
        rig.Open(1);
        var placed = rig.Surface.Placements.Count;

        rig.Source.Raise();
        rig.RunWindowThread();

        var data = Assert.Single(rig.Entries("displayChanged")).Data!;
        Assert.Equal(nameof(InvalidOperationException), data["error"]);
        Assert.Null(data["monitor"]);
        Assert.Null(data["shell"]);
        Assert.Null(data["foreground"]);
        Assert.Null(data["shellDpi"]);
        Assert.Equal(false, data["shellCovers"]);
        Assert.Equal(false, data["foregroundCovers"]);
        Assert.Equal(placed + 1, rig.Surface.Placements.Count);
    }

    [Fact]
    public void A_reposition_that_throws_costs_only_that_item_and_the_next_one_still_runs()
    {
        var rig = new Rig();
        rig.Open(1);
        rig.Surface.RepositionThrows = true;

        rig.Source.Raise();
        rig.RunWindowThread();
        rig.Surface.RepositionThrows = false;
        var placed = rig.Surface.Placements.Count;
        rig.Source.Raise();
        rig.RunWindowThread();

        Assert.Single(rig.Entries("oskCommandFailed"));
        Assert.Equal(placed + 1, rig.Surface.Placements.Count);
        Assert.Equal(2, rig.Entries("displayChanged").Length);
    }

    [Fact]
    public void Without_a_keyboard_window_there_is_only_the_displayChanged_entry()
    {
        var log = new RecordingLog();
        var source = new FakeSource();
        var scheduled = new Queue<global::System.Action>();
        using var reporter = new DisplayChangeReporter(source, CoveringLayout, null, scheduled.Enqueue, log);

        source.Raise();
        while (scheduled.TryDequeue(out var work))
        {
            work();
        }

        Assert.Equal(["displayChanged"], log.Messages());
    }

    // ── The edges of the reporter ────────────────────────────────────────────

    [Fact]
    public void A_keyboard_callback_that_throws_does_not_stop_the_entry_and_does_not_reach_the_source()
    {
        var log = new RecordingLog();
        var source = new FakeSource();
        var scheduled = new Queue<global::System.Action>();
        using var reporter = new DisplayChangeReporter(source, CoveringLayout, () => throw new InvalidOperationException("boom"), scheduled.Enqueue, log);

        source.Raise();
        while (scheduled.TryDequeue(out var work))
        {
            work();
        }

        Assert.Equal(["displayChangeKeyboardFailed", "displayChanged"], log.Messages());
    }

    [Fact]
    public void A_window_thread_that_is_gone_is_logged_and_does_not_reach_the_source()
    {
        var log = new RecordingLog();
        var source = new FakeSource();
        using var reporter = new DisplayChangeReporter(source, CoveringLayout, null, _ => throw new InvalidOperationException("gone"), log);

        source.Raise();

        var entry = Assert.Single(log.Entries);
        Assert.Equal("displayChangeReportFailed", entry.Msg);
        Assert.Equal(LogLevel.Warn, entry.Level);
    }

    [Fact]
    public void Dispose_unsubscribes_from_the_source_and_releases_it()
    {
        var rig = new Rig();
        Assert.True(rig.Source.Subscribed);

        rig.Reporter.Dispose();

        Assert.False(rig.Source.Subscribed);
        Assert.True(rig.Source.Disposed);
        rig.Source.Raise();
        rig.RunWindowThread();
        Assert.Empty(rig.Entries("displayChanged"));
    }

    // ── DisplayLayout: pure rules ────────────────────────────────────────────

    [Theory]
    [InlineData(0, 0, 3840, 2160, true)]
    [InlineData(-8, -8, 3856, 2176, true)]
    [InlineData(0, 0, 1920, 1080, false)]
    [InlineData(1, 0, 3840, 2160, false)]
    [InlineData(0, 0, 3840, 2159, false)]
    public void A_rectangle_covers_a_monitor_when_it_contains_it(int left, int top, int width, int height, bool covers)
    {
        Assert.Equal(covers, DisplayLayout.Covers(new DisplayRect(left, top, width, height), Uhd));
    }

    [Fact]
    public void A_missing_rectangle_or_monitor_never_covers()
    {
        Assert.False(DisplayLayout.Covers(null, Uhd));
        Assert.False(DisplayLayout.Covers(Uhd, null));
    }

    private static IReadOnlyDictionary<string, object?> Rect(int left, int top, int width, int height) =>
        new Dictionary<string, object?> { ["left"] = left, ["top"] = top, ["width"] = width, ["height"] = height };

    private sealed class RectComparer : IEqualityComparer<IReadOnlyDictionary<string, object?>>
    {
        public bool Equals(IReadOnlyDictionary<string, object?>? x, IReadOnlyDictionary<string, object?>? y) =>
            x is not null && y is not null && x.Count == y.Count && x.All(pair => y.TryGetValue(pair.Key, out var value) && Equals(pair.Value, value));

        public int GetHashCode(IReadOnlyDictionary<string, object?> obj) => obj.Count;
    }
}
