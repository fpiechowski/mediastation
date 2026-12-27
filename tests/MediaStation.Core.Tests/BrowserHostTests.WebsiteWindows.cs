using System.Collections.Concurrent;
using System.Text.Json;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.8 (AD-31): the pages that a website tile opens, in the BrowserHost: the target list, the windows and their handles, full
/// screen, Back, the keyboard, the close and the log.
/// </summary>
public partial class BrowserHostTests
{
    private const long MainHandle = 0x1234;
    private const long PopupHandle = 0x2222;
    private const long SecondHandle = 0x3333;
    private const long MainWindow = 1;
    private const long PopupWindow = 4294967301;

    private const string OnePage = """{"currentIndex":0,"entries":[{"id":1,"url":"https://login.example/"}]}""";
    private const string BlankAndOnePage = """{"currentIndex":1,"entries":[{"id":1,"url":"about:blank"},{"id":2,"url":"https://login.example/"}]}""";
    private const string TwoPages = """{"currentIndex":1,"entries":[{"id":1,"url":"https://login.example/"},{"id":2,"url":"https://login.example/two"}]}""";

    private static Uri PageUri(string id, int port = 9220) => new($"ws://127.0.0.1:{port}/devtools/page/{id}");

    private static readonly Uri MainPage = PageUri(FakeTransport.TargetId);

    private static string WindowReply(long windowId, string state) =>
        "{\"windowId\":" + windowId + ",\"bounds\":{\"left\":0,\"top\":0,\"width\":100,\"height\":100,\"windowState\":\"" + state + "\"}}";

    /// <summary>One page that the tile opened: each connection to it gets a new transport with the settings of the page.</summary>
    private sealed class Popup(string id, long windowId = PopupWindow, string state = "normal")
    {
        public Uri Uri { get; } = PageUri(id);

        public ConcurrentQueue<FakeTransport> Opened { get; } = new();

        public volatile bool NoConnect;

        public volatile string State = state;

        public volatile string History = OnePage;

        public Action<FakeTransport>? Prepare { get; set; }

        public FakeTransport Transport => Opened.Last();

        public FakeTransport? Connect()
        {
            if (NoConnect)
            {
                return null;
            }

            var transport = new FakeTransport { Endpoint = Uri, WindowResult = WindowReply(windowId, State), HistoryResult = History };
            Prepare?.Invoke(transport);
            Opened.Enqueue(transport);
            return transport;
        }
    }

    /// <summary>A started website tile whose page list, browser windows and pages the test moves.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly ConcurrentDictionary<Uri, Popup> _popups = new();
        private readonly ConcurrentQueue<Uri> _connects = new();

        public Scene()
        {
            Main = SiteTransport();
            H = new Harness(
                connect: (_, _) => Task.FromResult<ICdpTransport?>(Main),
                reconnect: (uri, _) =>
                {
                    _connects.Enqueue(uri);
                    return Task.FromResult<ICdpTransport?>(_popups.TryGetValue(uri, out var popup) ? popup.Connect() : null);
                },
                apps: [Site]);
            H.Pages = _ => Targets;
            H.Windows = _ => Handles;
        }

        public Harness H { get; }

        public FakeTransport Main { get; }

        /// <summary>The page list, the newest target first; <c>null</c> is a failed read.</summary>
        public volatile IReadOnlyList<Uri>? Targets = [MainPage];

        /// <summary>The browser windows, the topmost first.</summary>
        public volatile IReadOnlyList<long> Handles = [MainHandle];

        /// <summary>The connections to other pages than the main one, in order.</summary>
        public IReadOnlyList<Uri> Connects => _connects.ToArray();

        public static async Task<Scene> Started()
        {
            var scene = new Scene();
            scene.H.Host.Start(new StartApp(1, SiteId));
            await scene.H.WaitPosted(2);
            return scene;
        }

        public void Add(Popup popup) => _popups[popup.Uri] = popup;

        /// <summary>One read of the observer (<see cref="ReadOnce"/>).</summary>
        public Task Tick() => ReadOnce(H);

        /// <summary>
        /// The page opens <paramref name="popup"/> in a window with <paramref name="handle"/> (0: a tab, without a window of its own) and the
        /// observer reads twice. The new window is the topmost one and the new target the first one.
        /// </summary>
        public async Task Open(Popup popup, long handle)
        {
            Add(popup);
            Targets = [popup.Uri, .. Targets!];
            if (handle != 0)
            {
                Handles = [handle, .. Handles];
            }

            await Tick();
            if (!popup.NoConnect)
            {
                await Eventually(() => popup.Opened.Count > 0 && popup.Transport.Methods().Contains("Browser.getWindowForTarget"));
                if (popup.State == "normal" && popup.Transport.WindowResult.Contains(PopupWindow.ToString(), StringComparison.Ordinal))
                {
                    await Eventually(() => popup.Transport.Methods().Contains("Browser.setWindowBounds"));
                }
            }

            await Task.Delay(30, Ct);
            await Tick();
        }

        public void Remove(Popup popup, long handle = 0)
        {
            Targets = Targets!.Where(target => target != popup.Uri).ToArray();
            Handles = Handles.Where(other => other != handle).ToArray();
        }

        public IReadOnlyList<AppWindowAttached> Attached => H.Posted.OfType<AppWindowAttached>().ToArray();

        public AppWindowAttached Last => Attached[^1];

        public void Dispose() => H.Dispose();
    }

    /// <summary>One read of the observer: waits for its timer, moves the clock 500 ms and waits for the next timer.</summary>
    private static async Task ReadOnce(Harness h)
    {
        var step = TimeSpan.FromMilliseconds(500);
        await Eventually(() => h.Time.HasActiveTimerDueAt(h.Time.GetUtcNow() + step));
        var reads = h.PageReads;
        h.Time.Advance(step);
        await Eventually(() => h.PageReads > reads && h.Time.HasActiveTimerDueAt(h.Time.GetUtcNow() + step));
    }

    private static void AssertWindows(AppWindowAttached attached, long hwnd, params long[] others)
    {
        Assert.Equal((SiteId, hwnd, 4242, false), (attached.AppId, attached.Hwnd, attached.RootPid, attached.Adopted));
        if (others.Length == 0)
        {
            Assert.Null(attached.OtherHwnds);
        }
        else
        {
            Assert.Equal(others, attached.OtherHwnds);
        }
    }

    private static JsonElement[] Sent(FakeTransport transport, string method) =>
        transport.Sent.Where(message => message.GetProperty("method").GetString() == method).ToArray();

    private static async Task<PageBackAnswered> Back(Scene scene, long cmdId)
    {
        scene.H.Host.NavigateBack(new NavigateBack(cmdId, SiteId));
        await Eventually(() => scene.H.Posted.OfType<PageBackAnswered>().Any(answer => answer.CmdId == cmdId));
        return scene.H.Posted.OfType<PageBackAnswered>().Single(answer => answer.CmdId == cmdId);
    }

    // E02-REQ-11, a window of its own, and E02-REQ-07: the facts that the Orchestrator gets.
    [Fact]
    public async Task A_window_that_the_page_opens_goes_to_full_screen_and_becomes_the_current_window_within_2_seconds()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1");
        var opened = scene.H.Time.GetUtcNow();

        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        Assert.True(scene.H.Time.GetUtcNow() - opened <= TimeSpan.FromSeconds(2));
        Assert.True(scene.H.ConnectedWebsite);
        var transport = popup.Transport;
        Assert.Equal(
            ["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument", "Browser.getWindowForTarget", "Browser.setWindowBounds"],
            transport.Methods());
        AssertWebsiteBinding(transport.Sent[0]);
        AssertWebsiteScript(transport.Sent[2]);
        var bounds = transport.Sent[^1].GetProperty("params");
        Assert.Equal(PopupWindow, bounds.GetProperty("windowId").GetInt64());
        Assert.Equal("fullscreen", bounds.GetProperty("bounds").GetProperty("windowState").GetString());
        Assert.Single(Sent(scene.Main, "Browser.getWindowForTarget"));
        Assert.Empty(Sent(scene.Main, "Browser.setWindowBounds"));
        Assert.Equal(
            [typeof(AppWindowAttached), typeof(CommandCompleted), typeof(PageTextFocusReported), typeof(AppWindowAttached)],
            scene.H.Posted.Select(message => message.GetType()));
        Assert.Equal(new PageTextFocusReported(SiteId, false), scene.H.Posted[2]);
        AssertWindows(scene.Last, PopupHandle, MainHandle);
        var entry = scene.H.Log.Entries.Single(e => e.Msg == "pageWindowOpened");
        Assert.Equal(["appId", "hwnd"], entry.Data!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(PopupHandle, entry.Data["hwnd"]);

        // Later reads change nothing.
        await scene.Tick();
        Assert.Equal(4, scene.H.Posted.Count);
        Assert.Equal(5, transport.Methods().Length);
    }

    // E02-REQ-11, a tab: no window command, Back acts on the tab and the handle stays.
    [Fact]
    public async Task A_new_tab_gets_no_window_command_keeps_the_handle_and_takes_Back()
    {
        using var scene = await Scene.Started();
        var tab = new Popup("T1", MainWindow, "fullscreen") { History = TwoPages };

        await scene.Open(tab, 0);
        await Eventually(() => scene.Attached.Count == 2);

        AssertWindows(scene.Last, MainHandle);
        Assert.Contains(new PageTextFocusReported(SiteId, false), scene.H.Posted);
        Assert.Empty(Sent(tab.Transport, "Browser.setWindowBounds"));

        var answer = await Back(scene, 9);

        Assert.True(answer.Handled);
        Assert.Single(Sent(tab.Transport, "Page.navigateToHistoryEntry"));
        Assert.Empty(Sent(scene.Main, "Page.getNavigationHistory"));
    }

    // E02-REQ-11: only `page` targets of the site are windows of the tile; devtools, edge and workers are not.
    [Fact]
    public void The_pages_of_a_website_are_the_page_targets_but_devtools_and_edge_ones()
    {
        static string Target(string type, string url, string id) =>
            $$"""{"type":"{{type}}","url":"{{url}}","webSocketDebuggerUrl":"ws://127.0.0.1:9220/devtools/page/{{id}}"}""";

        var json = "[" + string.Join(',',
            Target("page", "https://login.example/", "N"),
            Target("page", "edge://sync-confirmation-dialog/", "E"),
            Target("page", "devtools://devtools/", "D"),
            Target("background_page", "https://ext.example/", "B"),
            Target("service_worker", "https://login.example/sw.js", "S"),
            """{"type":"page","url":"https://other.example/","webSocketDebuggerUrl":"ws://10.0.0.1:9220/devtools/page/X"}""",
            Target("page", "about:blank", "M")) + "]";

        Assert.Equal([PageUri("N"), PageUri("M")], CdpTargets.WebsitePages(json, 9220));
        Assert.Equal(PageUri("N"), CdpTargets.PageWebSocketUrl(json, 9220, website: true));
        var dialogFirst = "[" + Target("page", "edge://sync-confirmation-dialog/", "E") + "," + Target("page", "about:blank", "M") + "]";
        Assert.Equal(PageUri("M"), CdpTargets.PageWebSocketUrl(dialogFirst, 9220, website: true));
        Assert.Equal(PageUri("E"), CdpTargets.PageWebSocketUrl(dialogFirst, 9220));
        Assert.Null(CdpTargets.WebsitePages("{}", 9220));
        Assert.Null(CdpTargets.WebsitePages("[", 9220));
        Assert.Null(CdpTargets.WebsitePages(null, 9220));
    }

    // E02-REQ-11, Back on the first page of a new window: it closes and the tile stays.
    [Theory]
    [InlineData(OnePage, false)]
    [InlineData(BlankAndOnePage, false)]
    [InlineData(OnePage, true)]
    public async Task Back_on_the_first_page_of_a_new_window_closes_it(string history, bool channelCloses)
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { History = history, Prepare = t => t.CloseMethod = channelCloses ? "Page.close" : null };
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        var answer = await Back(scene, 9);

        Assert.True(answer.Handled);
        Assert.Single(Sent(popup.Transport, "Page.close"));
        Assert.Empty(Sent(popup.Transport, "Page.navigateToHistoryEntry"));
        Assert.DoesNotContain(scene.H.Log.Entries, e => e.Msg == "navigateBackDropped");
        AssertWindows(scene.Last, MainHandle, PopupHandle);
        Assert.Empty(Sent(scene.Main, "Page.getNavigationHistory"));

        scene.Remove(popup, PopupHandle);
        await scene.Tick();
        AssertWindows(scene.Last, MainHandle);
        Assert.DoesNotContain(scene.H.Posted, message => message is CdpLost or ProcessExited);
        Assert.Equal(PopupHandle, scene.H.Log.Entries.Single(e => e.Msg == "pageWindowClosed").Data!["hwnd"]);
    }

    // E02-REQ-11, Back on a later page of a new window goes back in that window, with the deadline of the main one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Back_on_a_later_page_of_a_new_window_goes_back_in_it(bool hangs)
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { History = TwoPages };
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);
        if (hangs)
        {
            popup.Transport.HoldMethod = "Page.getNavigationHistory";
            scene.H.Host.NavigateBack(new NavigateBack(9, SiteId));
            await Eventually(() => popup.Transport.HeldCount == 1);
            scene.H.Time.Advance(TimeSpan.FromMilliseconds(500));
            Assert.Equal("timeout", (await scene.H.WaitLog("navigateBackDropped")).Data!["reason"]);
            return;
        }

        var answer = await Back(scene, 9);

        Assert.True(answer.Handled);
        Assert.Equal(1, Assert.Single(Sent(popup.Transport, "Page.navigateToHistoryEntry")).GetProperty("params").GetProperty("entryId").GetInt32());
        Assert.Empty(Sent(popup.Transport, "Page.close"));
    }

    // E02-REQ-11, two quick Backs: the second acts on the window below, and a window that stays open is current again after 2 s.
    [Fact]
    public async Task A_second_Back_acts_on_the_window_below_and_a_window_that_stays_open_is_current_again()
    {
        using var scene = await Scene.Started();
        scene.Main.HistoryResult = TwoPages;
        var popup = new Popup("P1");
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        await Back(scene, 9);
        var second = await Back(scene, 10);

        Assert.True(second.Handled);
        Assert.Single(Sent(popup.Transport, "Page.close"));
        Assert.Single(Sent(scene.Main, "Page.navigateToHistoryEntry"));
        AssertWindows(scene.Last, MainHandle, PopupHandle);

        for (var i = 0; i < 4; i++)
        {
            await scene.Tick();
        }

        await Eventually(() => scene.Attached.Count == 4);
        AssertWindows(scene.Last, PopupHandle, MainHandle);
        Assert.Equal(new PageTextFocusReported(SiteId, false), scene.H.Posted[^2]);
    }

    // E02-REQ-11, the page closes its window: the one before is current again, without CdpLost and without Home.
    [Fact]
    public async Task A_window_that_the_page_closes_gives_the_role_back_to_the_one_before()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1");
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        scene.Remove(popup, PopupHandle);
        popup.Transport.Close();
        await scene.Tick();

        await Eventually(() => scene.Attached.Count == 3);
        AssertWindows(scene.Last, MainHandle);
        Assert.Equal(new PageTextFocusReported(SiteId, false), scene.H.Posted[^2]);
        Assert.DoesNotContain(scene.H.Posted, message => message is CdpLost or ProcessExited or PageBackAnswered);
        Assert.Single(scene.H.Log.Entries, e => e.Msg == "pageWindowClosed");
    }

    // E02-REQ-11: after Home and a return the main window is minimized, so the shell takes the foreground when the page closes its
    // window. The close of the channel reads at once, before the foreground settles; the clock does not move here.
    [Fact]
    public async Task A_closed_channel_of_the_current_window_reads_at_once()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1");
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);
        var now = scene.H.Time.GetUtcNow();

        scene.Remove(popup, PopupHandle);
        popup.Transport.Close();
        await Eventually(() => scene.Attached.Count == 3);

        Assert.Equal(now, scene.H.Time.GetUtcNow());
        AssertWindows(scene.Last, MainHandle);
    }

    /// <summary>Closes the channel of the current page and moves the clock past the reads that follow the early one (4 of them, 100 ms apart).</summary>
    private static async Task CloseAndFollow(Scene scene, Popup popup)
    {
        var step = TimeSpan.FromMilliseconds(100);
        popup.Transport.Close();
        for (var i = 0; i < 4; i++)
        {
            Assert.Single(popup.Opened);
            await Eventually(() => scene.H.Time.HasActiveTimerDueAt(scene.H.Time.GetUtcNow() + step));
            scene.H.Time.Advance(step);
        }
    }

    // E02-REQ-11: the page is still on the list at the early read; the next read comes before the foreground settles (300 ms).
    [Fact]
    public async Task A_page_that_leaves_the_list_after_its_channel_closed_is_seen_before_the_foreground_settles()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1");
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);
        var step = TimeSpan.FromMilliseconds(100);

        popup.Transport.Close();
        await Eventually(() => scene.H.Time.HasActiveTimerDueAt(scene.H.Time.GetUtcNow() + step));
        Assert.Equal(2, scene.Attached.Count);
        scene.Remove(popup, PopupHandle);
        scene.H.Time.Advance(step);
        await Eventually(() => scene.Attached.Count == 3);

        AssertWindows(scene.Last, MainHandle);
        Assert.Single(popup.Opened);
        Assert.DoesNotContain(scene.H.Log.Entries, e => e.Msg == "pageWindowFailed");
    }

    // AD-31: a current page whose channel closes again and again gives no loop of reads and connections without a wait.
    [Fact]
    public async Task A_page_whose_channel_closes_again_gives_no_early_read_within_the_poll_interval()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { State = "fullscreen" };
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);
        popup.Prepare = t => t.CloseMethod = "Page.enable";
        var before = scene.H.PageReads;

        await CloseAndFollow(scene, popup);
        await scene.H.WaitLog("pageWindowFailed");
        await Task.Delay(100, Ct);

        Assert.Equal(before + 5, scene.H.PageReads);
        Assert.Equal(2, popup.Opened.Count);
    }

    // E02-REQ-11: the page closes its window while Back asks for its history: the tile stays.
    [Fact]
    public async Task Back_on_a_window_that_closes_itself_stays_on_the_tile()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { Prepare = t => t.CloseMethod = "Page.getNavigationHistory" };
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        var answer = await Back(scene, 9);

        Assert.True(answer.Handled);
        Assert.DoesNotContain(scene.H.Log.Entries, e => e.Msg == "navigateBackDropped");
    }

    // E02-REQ-08: a window without a page target counts after two equal reads, and one that only one read saw never does.
    [Fact]
    public async Task A_window_counts_only_after_two_equal_reads()
    {
        using var scene = await Scene.Started();
        scene.Handles = [SecondHandle, MainHandle];
        await scene.Tick();
        scene.Handles = [MainHandle];
        await scene.Tick();
        await scene.Tick();
        Assert.Single(scene.Attached);

        scene.Handles = [SecondHandle, MainHandle];
        await scene.Tick();
        Assert.Single(scene.Attached);
        await scene.Tick();
        await Eventually(() => scene.Attached.Count == 2);

        AssertWindows(scene.Last, MainHandle, SecondHandle);
    }

    // AD-31: a tab whose set-up runs takes no handle, so the new window that came with it is not paired yet; then the window gets it.
    [Fact]
    public async Task A_new_tab_in_its_set_up_does_not_take_the_handle_of_a_new_window()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { State = "fullscreen" };
        var tab = new Popup("T1", MainWindow, "fullscreen") { Prepare = t => t.HoldMethod = "Browser.getWindowForTarget" };
        scene.Add(popup);
        scene.Add(tab);
        scene.Targets = [tab.Uri, popup.Uri, MainPage];
        scene.Handles = [PopupHandle, MainHandle];
        await scene.Tick();
        await Eventually(() => tab.Opened.Count == 1 && tab.Transport.HeldCount == 1);
        await scene.Tick();
        Assert.DoesNotContain(scene.H.Log.Entries, e => e.Msg == "pageWindowOpened");

        tab.Transport.ReleaseHeld();
        await Eventually(() => scene.H.Log.Entries.Count(e => e.Msg == "pageWindowOpened") == 2);
        scene.Remove(tab);
        await scene.Tick();
        await Eventually(() => scene.Last.Hwnd == PopupHandle);

        await Back(scene, 9);
        Assert.Single(Sent(popup.Transport, "Page.close"));
    }

    // E02-REQ-11: a tab of a new window keeps its handle, takes Back, and takes the window over when the first page of it goes.
    [Fact]
    public async Task A_tab_of_a_new_window_shares_its_handle_and_takes_Back()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { State = "fullscreen" };
        var tab = new Popup("T1", PopupWindow, "fullscreen");
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        await scene.Open(tab, 0);
        await Eventually(() => scene.Attached.Count == 3);
        AssertWindows(scene.Last, PopupHandle, MainHandle);

        scene.Remove(popup);
        await scene.Tick();
        await scene.Tick();
        AssertWindows(scene.Last, PopupHandle, MainHandle);

        await Back(scene, 9);
        Assert.Single(Sent(tab.Transport, "Page.close"));
        Assert.Empty(Sent(popup.Transport, "Page.close"));
    }

    // E02-REQ-11: a window that refuses to close stays current, and the next Back tries it again.
    [Fact]
    public async Task A_window_that_refuses_to_close_gets_Page_close_again_with_the_next_Back()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { State = "fullscreen" };
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);
        popup.Transport.FailMethod = "Page.close";

        scene.H.Host.NavigateBack(new NavigateBack(9, SiteId));
        await scene.H.WaitLog("navigateBackDropped");
        scene.H.Host.NavigateBack(new NavigateBack(10, SiteId));
        await Eventually(() => Sent(popup.Transport, "Page.close").Length == 2);

        Assert.Equal(2, scene.Attached.Count);
        Assert.Empty(Sent(scene.Main, "Page.getNavigationHistory"));
    }

    // E02-REQ-07: a field of a document that the page left does not open the keyboard when the window becomes current.
    [Fact]
    public async Task A_field_of_an_earlier_document_is_forgotten()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { State = "fullscreen" };
        scene.Add(popup);
        scene.Targets = [popup.Uri, MainPage];
        scene.Handles = [PopupHandle, MainHandle];
        await scene.Tick();
        await Eventually(() => popup.Opened.Count == 1 && popup.Transport.Methods().Contains("Browser.getWindowForTarget"));

        popup.Transport.PushBinding("__msBridge", SiteTextFocus);
        popup.Transport.Push(SiteNavigated);
        await Eventually(() => Sent(popup.Transport, "Runtime.addBinding").Length == 2);
        await scene.Tick();
        await Eventually(() => scene.Attached.Count == 2);

        Assert.DoesNotContain(scene.H.Posted.OfType<PageTextFocusReported>(), fact => fact.Active);
    }

    // E02-REQ-11, the older of two windows goes: the current one stays and only the other windows change.
    [Fact]
    public async Task Closing_the_older_of_two_new_windows_changes_only_the_other_windows()
    {
        using var scene = await Scene.Started();
        var first = new Popup("P1");
        var second = new Popup("P2", PopupWindow + 1) { State = "fullscreen" };
        await scene.Open(first, PopupHandle);
        await scene.Open(second, SecondHandle);
        await Eventually(() => scene.Attached.Count == 3);
        AssertWindows(scene.Last, SecondHandle, MainHandle, PopupHandle);
        var facts = scene.H.Posted.OfType<PageTextFocusReported>().Count();

        scene.Remove(first, PopupHandle);
        await scene.Tick();

        await Eventually(() => scene.Attached.Count == 4);
        AssertWindows(scene.Last, SecondHandle, MainHandle);
        Assert.Equal(facts, scene.H.Posted.OfType<PageTextFocusReported>().Count());
    }

    // E02-REQ-11, a failed read of the list changes nothing; the next one comes 500 ms later.
    [Fact]
    public async Task A_failed_read_of_the_list_changes_nothing()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1");
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);
        var targets = scene.Targets;

        scene.Targets = null;
        scene.Handles = [MainHandle];
        await scene.Tick();
        await scene.Tick();

        Assert.Equal(2, scene.Attached.Count);
        Assert.DoesNotContain(scene.H.Log.Entries, e => e.Msg == "pageWindowClosed");
        Assert.False(popup.Transport.Disposed);
        scene.Targets = targets;
        scene.Handles = [PopupHandle, MainHandle];
        await scene.Tick();
        Assert.Equal(2, scene.Attached.Count);
    }

    // E02-REQ-11, a window without CDP: the tile works, Back goes to the last window with a channel, the host tries again and warns once.
    [Theory]
    [InlineData("noConnection", "notConnected")]
    [InlineData("setupError", "setupFailed")]
    [InlineData("noAnswer", "setupFailed")]
    public async Task A_window_without_cdp_leaves_the_tile_working_and_is_tried_again_with_one_warning(string failure, string reason)
    {
        using var scene = await Scene.Started();
        scene.Main.HistoryResult = TwoPages;
        var popup = new Popup("P1") { NoConnect = failure == "noConnection" };
        popup.Prepare = t =>
        {
            t.FailMethod = failure == "setupError" ? "Page.enable" : null;
            t.HoldMethod = failure == "noAnswer" ? "Page.enable" : null;
        };

        scene.Add(popup);
        scene.Targets = [popup.Uri, MainPage];
        scene.Handles = [PopupHandle, MainHandle];
        // Three attempts, so two failures ended: each takes a read, and the third case also its 2 s without an answer.
        for (var i = 0; i < 100 && scene.Connects.Count < 3; i++)
        {
            await scene.Tick();
            await Task.Delay(10, Ct);
        }

        var warn = Assert.Single(scene.H.Log.Entries, e => e.Msg == "pageWindowFailed");
        Assert.Equal(LogLevel.Warn, warn.Level);
        Assert.Equal(["appId", "reason"], warn.Data!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(reason, warn.Data["reason"]);
        Assert.True(scene.Connects.Count >= 3);
        Assert.DoesNotContain(scene.H.Posted, message => message is CdpLost or CommandFailed);

        var answer = await Back(scene, 9);
        Assert.True(answer.Handled);
        Assert.Single(Sent(scene.Main, "Page.navigateToHistoryEntry"));
    }

    // AD-31: a refused full screen does not stop the window from being current; the host tries the full screen again.
    [Fact]
    public async Task A_window_whose_full_screen_fails_is_still_current_with_one_warning()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { Prepare = t => t.FailMethod = "Browser.setWindowBounds" };

        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);
        await scene.H.WaitLog("pageWindowFailed");
        await scene.Tick();
        await Eventually(() => Sent(popup.Transport, "Browser.setWindowBounds").Length >= 2);

        AssertWindows(scene.Last, PopupHandle, MainHandle);
        Assert.Equal("boundsFailed", Assert.Single(scene.H.Log.Entries, e => e.Msg == "pageWindowFailed").Data!["reason"]);
        Assert.True(Sent(popup.Transport, "Browser.setWindowBounds").Length >= 2);
        Assert.Single(popup.Opened);
    }

    // AD-31: a minimized window waits for the return of the tile; a maximized one needs the normal state first.
    [Theory]
    [InlineData("minimized", new string[0])]
    [InlineData("maximized", new[] { "normal", "fullscreen" })]
    [InlineData("fullscreen", new string[0])]
    public async Task A_window_gets_full_screen_by_its_state(string state, string[] expected)
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1", state: state);

        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        var states = Sent(popup.Transport, "Browser.setWindowBounds")
            .Select(message => message.GetProperty("params").GetProperty("bounds").GetProperty("windowState").GetString()!)
            .ToArray();
        Assert.Equal(expected, states);
        if (state == "minimized")
        {
            popup.Transport.WindowResult = WindowReply(PopupWindow, "normal");
            await scene.Tick();
            await Eventually(() => Sent(popup.Transport, "Browser.setWindowBounds").Length == 1);
        }
    }

    // AD-31: a broken channel of a page that is still on the list comes back, with the binding and without a navigation.
    [Fact]
    public async Task A_broken_channel_of_an_open_window_is_connected_again()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { State = "fullscreen" };
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        await CloseAndFollow(scene, popup);
        await Eventually(() => popup.Opened.Count == 2 && popup.Transport.Methods().Contains("Browser.getWindowForTarget"));

        Assert.Equal(
            ["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument", "Browser.getWindowForTarget"],
            popup.Transport.Methods());
        Assert.Equal(2, scene.Attached.Count);
    }

    // E02-REQ-07: a field of the current page opens the keyboard, a field of another page does not; a fact from before the switch follows it.
    [Fact]
    public async Task Only_the_field_of_the_current_window_reaches_the_orchestrator()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1");
        scene.Add(popup);
        scene.Targets = [popup.Uri, MainPage];
        scene.Handles = [PopupHandle, MainHandle];
        await scene.Tick();
        await Eventually(() => popup.Opened.Count == 1 && popup.Transport.Methods().Contains("Browser.setWindowBounds"));

        // Not current yet: nothing goes, the fact is kept.
        popup.Transport.PushBinding("__msBridge", SiteTextFocus);
        await Task.Delay(50, Ct);
        Assert.Equal(2, scene.H.Posted.Count);
        await scene.Tick();
        await Eventually(() => scene.H.Posted.Count == 5);

        Assert.Equal(new PageTextFocusReported(SiteId, false), scene.H.Posted[2]);
        AssertWindows(Assert.IsType<AppWindowAttached>(scene.H.Posted[3]), PopupHandle, MainHandle);
        Assert.Equal(new PageTextFocusReported(SiteId, true), scene.H.Posted[4]);

        // The main page is not current: no Event, no matter what it says.
        var delivered = scene.Main.Delivered;
        scene.Main.PushBinding("__msBridge", SiteTextFocus);
        scene.Main.PushBinding("__msBridge", SiteHello);
        await Eventually(() => scene.Main.Delivered == delivered + 2);
        await Task.Delay(50, Ct);
        Assert.Equal(5, scene.H.Posted.Count);
        Assert.Equal(0, scene.H.SessionReadyCount);

        popup.Transport.PushBinding("__msBridge", TextFocusEnvelope("""{"active":false}"""));
        popup.Transport.PushBinding("__msBridge", SiteHello);
        await scene.H.WaitSessionReady(1);
        await scene.H.WaitPosted(6);
        Assert.Equal(new PageTextFocusReported(SiteId, false), scene.H.Posted[5]);
    }

    // E02-REQ-07: a window that comes back does not open the keyboard of its old field.
    [Fact]
    public async Task A_window_that_comes_back_does_not_give_its_old_field_again()
    {
        using var scene = await Scene.Started();
        scene.Main.PushBinding("__msBridge", SiteTextFocus);
        await scene.H.WaitPosted(3);
        var popup = new Popup("P1");
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        scene.Remove(popup, PopupHandle);
        await scene.Tick();
        await Eventually(() => scene.Attached.Count == 3);

        Assert.Single(scene.H.Posted.OfType<PageTextFocusReported>(), fact => fact.Active);
        Assert.IsType<AppWindowAttached>(scene.H.Posted[^1]);
    }

    // E02-REQ-06: a new window has the same message rules as the main one.
    [Theory]
    [InlineData("""{"v":1,"type":"trustedKey","id":null,"payload":{"key":"Space"}}""")]
    [InlineData("""{"v":1,"type":"playback","id":null,"payload":{"playing":true}}""")]
    public async Task A_forbidden_message_of_a_new_window_gives_no_event_and_no_command(string payload)
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1");
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);
        var posted = scene.H.PostedAll.Count;
        var sent = popup.Transport.Sent.Count;

        popup.Transport.PushBinding("__msBridge", payload);
        var rejected = await scene.H.WaitLog("pageMessageRejected");

        Assert.Equal(LogLevel.Warn, rejected.Level);
        Assert.Equal("notAllowed", rejected.Data!["reason"]);
        Assert.Equal(posted, scene.H.PostedAll.Count);
        Assert.Equal(sent, popup.Transport.Sent.Count);
    }

    // E02-REQ-07, a document from before the script: no reload and no navigation; the next document gets the binding again.
    [Fact]
    public async Task A_new_window_is_not_reloaded_and_its_next_document_gets_the_binding_again()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { State = "fullscreen" };
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        popup.Transport.Push(SiteNavigated);
        await Eventually(() => Sent(popup.Transport, "Runtime.addBinding").Length == 2);

        Assert.DoesNotContain(popup.Transport.Methods(), method => method is "Page.navigate" or "Page.reload" or "Runtime.enable");
        AssertWebsiteBinding(popup.Transport.Sent[^1]);
    }

    // E02-REQ-13: every window of the tile gets WM_CLOSE, then the wait of 3 s and the kill of the tree.
    [Fact]
    public async Task A_stop_closes_every_window_of_the_tile_and_ends_the_process()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1");
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        scene.H.Host.Stop(new StopApp(8, SiteId));
        await Eventually(() => scene.H.Process.TimedWaits == 1);
        Assert.Equal(new long[] { PopupHandle, MainHandle }, scene.H.ClosedWindows);
        Assert.Equal(0, scene.H.Process.CloseCalls);
        scene.H.Time.Advance(TimeSpan.FromSeconds(3));
        await Eventually(() => scene.H.Posted.OfType<CommandCompleted>().Any(done => done.CmdId == 8));

        Assert.Equal(1, scene.H.Process.KillCalls);
        Assert.Contains(new ProcessExited(SiteId), scene.H.Posted);
        Assert.True(popup.Transport.Disposed);
    }

    // After ProcessExited no window fact of the session goes.
    [Fact]
    public async Task After_the_process_exits_no_window_fact_goes()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1");
        await scene.Open(popup, PopupHandle);
        await Eventually(() => scene.Attached.Count == 2);

        scene.H.Process.Exit(0);
        await Eventually(() => scene.H.Posted.OfType<ProcessExited>().Any());
        var posted = scene.H.Posted.Count;
        scene.Remove(popup, PopupHandle);
        scene.H.Time.Advance(TimeSpan.FromSeconds(10));
        await Task.Delay(100, Ct);

        Assert.Equal(posted, scene.H.Posted.Count);
        Assert.True(popup.Transport.Disposed);
    }

    // E02-REQ-10: the whole run with every error that carries an address writes no address and no title.
    [Fact]
    public async Task The_log_of_the_new_windows_holds_no_address_and_no_title()
    {
        using var scene = await Scene.Started();
        var popup = new Popup("P1") { History = """{"currentIndex":0,"entries":[{"id":1,"url":"https://kino.example/login"}]}""" };
        var broken = new Popup("P2", PopupWindow + 1) { Prepare = _ => throw new InvalidOperationException("https://kino.example/broken") };
        await scene.Open(popup, PopupHandle);
        scene.Add(broken);
        scene.Targets = [broken.Uri, popup.Uri, MainPage];
        scene.Handles = [SecondHandle, PopupHandle, MainHandle];
        await scene.Tick();
        await scene.H.WaitLog("pageWindowFailed");
        await scene.Tick();
        popup.Transport.PushBinding("__msBridge", "https://kino.example/secret");
        await scene.H.WaitLog("pageMessageRejected");
        popup.Transport.FailMethod = "Page.getNavigationHistory";
        scene.H.Host.NavigateBack(new NavigateBack(9, SiteId));
        await Task.Delay(50, Ct);
        scene.Remove(popup, PopupHandle);
        await scene.Tick();
        scene.H.Windows = _ => throw new InvalidOperationException("Kino domowe");
        await scene.Tick();

        AssertNoAddressOrName(scene.H);
    }

    // INV-5: Netflix has no observer: no read of the page list and no new command.
    [Fact]
    public async Task A_web_app_reads_no_page_list_and_sends_no_window_command()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Time.Advance(TimeSpan.FromSeconds(10));
        await Task.Delay(100, Ct);
        h.Host.Stop(new StopApp(9, AppId));
        await h.WaitPosted(4);

        Assert.Equal(0, h.PageReads);
        Assert.Empty(h.ClosedWindows);
        Assert.Equal(1, h.Process.CloseCalls);
        Assert.False(h.ConnectedWebsite);
        Assert.DoesNotContain(h.Transport.Methods(), method => method is "Page.close" or "Browser.getWindowForTarget" or "Browser.setWindowBounds");
    }
}
