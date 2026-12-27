using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts.Browser;

/// <summary>
/// The windows that the page of a website tile opens (AD-31): a new <c>page</c> target, in a window of its own or in a tab of the main one.
/// An observer reads the target list and the browser windows of the process every <see cref="WindowPoll"/>, connects each new target with
/// the script and the binding of the tile, puts its window in full screen, pairs it with its window handle and tells the Orchestrator the
/// current window (the newest one that is open, or else the main one) with the other windows. No entry of this part carries an address, a
/// title, a target id or an exception text. Every field of the window state is read and written under the host's <c>_gate</c>.
/// </summary>
internal sealed partial class BrowserHost
{
    private static readonly TimeSpan WindowPoll = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan WindowCommandTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The interval of the reads that follow the early one after the channel of the current page closed: the browser can still have the page
    /// on its list then. It is shorter than the default of <c>foregroundSettleMs</c> (300 ms).
    /// </summary>
    private static readonly TimeSpan FollowUpPoll = TimeSpan.FromMilliseconds(100);

    /// <summary>How many reads follow the early one; the last of them also connects a page that is still open again.</summary>
    private const int FollowUpReads = 4;

    /// <summary>How long a window that Back closed is not current; after it a window that stayed open (<c>beforeunload</c>) is current again.</summary>
    private static readonly TimeSpan CloseWindowGrace = TimeSpan.FromSeconds(2);

    /// <summary>One page that the tile opened, identified by the WebSocket address of its target.</summary>
    private sealed class SiteWindow(Uri target, bool awaitsDocument)
    {
        public Uri Target { get; } = target;

        public CdpSession? Channel { get; set; }

        /// <summary>The channel on which the script of the tile is installed; Back acts on the page only through it.</summary>
        public CdpSession? Installed { get; set; }

        /// <summary>A set-up or a window command of this page runs.</summary>
        public bool Busy { get; set; }

        /// <summary>The first set-up ended, also with a failure: from now on the page can take a window handle.</summary>
        public bool Known { get; set; }

        /// <summary>The window of the page still needs its id or its full screen (also while it is minimized).</summary>
        public bool WindowPending { get; set; }

        public long? WindowId { get; set; }

        /// <summary>The handle of the own window; 0 for a tab, which has the handle of the window it is in.</summary>
        public long OwnHwnd { get; set; }

        /// <summary>The page ran before this host loaded it (the first read after an adoption): no binding until its next document.</summary>
        public bool AwaitsDocument { get; set; } = awaitsDocument;

        /// <summary>The handle of the <c>pageWindowOpened</c> entry, or 0 before it.</summary>
        public long OpenedHwnd { get; set; }

        /// <summary>The one <c>pageWindowFailed</c> entry of this page was written.</summary>
        public bool Warned { get; set; }

        public bool Gone { get; set; }

        public DateTimeOffset ClosingUntil { get; set; }

        /// <summary>The last <c>textFocus</c> of the page, given to the Orchestrator when it becomes current for the first time.</summary>
        public bool? TextFocus { get; set; }

        public bool WasCurrent { get; set; }

        /// <summary>The time of the last early read for this page; at most one comes in each poll interval.</summary>
        public DateTimeOffset WokenAt { get; set; }
    }

    /// <summary>The window state of one website session; every member is used under the host's <c>_gate</c>.</summary>
    private sealed class SiteWindows
    {
        /// <summary>The window handles of the last read with the read in which each was first seen and its Z-order then.</summary>
        private readonly Dictionary<long, (int Read, int Z)> _handles = [];

        /// <summary>The handles that two reads in a row saw, less those that are gone.</summary>
        private readonly HashSet<long> _confirmed = [];

        private int _reads;

        /// <summary>The last read saw the same handles as the one before, so the newest handle without a page is really the newest.</summary>
        private bool _stable;

        private bool _listRead;

        /// <summary>The pages that the tile opened, the oldest first.</summary>
        public List<SiteWindow> Pages { get; } = [];

        public long? MainWindowId { get; set; }

        /// <summary>The handle of the main window; 0 after an adoption with several windows, until it takes the one that is left.</summary>
        public long MainHwnd { get; private set; }

        /// <summary>The current page of the last report; <c>null</c> for the main one.</summary>
        public SiteWindow? ReportedPage { get; set; }

        public long ReportedHwnd { get; set; }

        public IReadOnlyList<long> ReportedOthers { get; set; } = [];

        /// <summary>Completes when the channel of the current page closes, so the next read comes at once.</summary>
        public TaskCompletionSource Wake { get; set; } = NewWake();

        /// <summary>The reads that still follow the early one, <see cref="FollowUpPoll"/> apart.</summary>
        public int FollowUps { get; set; }

        public static TaskCompletionSource NewWake() => new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>A started browser: its one window is the main one.</summary>
        public void Start(long hwnd)
        {
            Read([hwnd]);
            _confirmed.Add(hwnd);
            MainHwnd = hwnd;
            ReportedHwnd = hwnd;
        }

        /// <summary>
        /// An adopted browser, from one read of its windows: all of them count at once, because without CDP nothing reads again. With one
        /// window it is the main one; with several the pages of the first observer read take the newest and the main page the one left.
        /// </summary>
        public void Adopt(long hwnd, IReadOnlyList<long> handles)
        {
            Read(handles.Contains(hwnd) ? handles : [hwnd, .. handles]);
            _confirmed.UnionWith(_handles.Keys);
            _stable = true;
            MainHwnd = _handles.Count == 1 ? hwnd : 0;
            ReportedHwnd = hwnd;
            ReportedOthers = Others(hwnd);
        }

        /// <summary>Takes a read of the window handles, in Z-order with the topmost first.</summary>
        public void Read(IReadOnlyList<long> handles)
        {
            var seen = handles.ToHashSet();
            _stable = seen.SetEquals(_handles.Keys);
            for (var z = 0; z < handles.Count; z++)
            {
                _handles.TryAdd(handles[z], (_reads, z));
            }

            _reads++;
            foreach (var gone in _handles.Keys.Where(handle => !seen.Contains(handle)).ToArray())
            {
                _handles.Remove(gone);
            }

            _confirmed.IntersectWith(seen);
            if (_stable)
            {
                _confirmed.UnionWith(seen);
            }

            if (MainHwnd != 0 && !seen.Contains(MainHwnd))
            {
                MainHwnd = 0;
            }

            foreach (var page in Pages.Where(page => page.OwnHwnd != 0 && !seen.Contains(page.OwnHwnd)))
            {
                page.OwnHwnd = 0;
            }
        }

        /// <summary>
        /// Takes a read of the page targets: a target that is not on the list any more goes, a new one comes, the newest last. Returns the
        /// pages that went. The pages of the first read of an adopted tile wait for their next document.
        /// </summary>
        public IReadOnlyList<SiteWindow> List(IReadOnlyList<Uri> targets, Uri main, bool adopted)
        {
            var awaits = adopted && !_listRead;
            _listRead = true;
            var gone = Pages.Where(page => !targets.Contains(page.Target)).ToArray();
            foreach (var page in gone)
            {
                page.Gone = true;
                Pages.Remove(page);
            }

            // The list has the newest target first.
            for (var i = targets.Count - 1; i >= 0; i--)
            {
                var target = targets[i];
                if (target != main && !Pages.Exists(page => page.Target == target))
                {
                    Pages.Add(new SiteWindow(target, awaits));
                }
            }

            return gone;
        }

        /// <summary>The window handle of <paramref name="page"/>: its own, or the one of the window it is a tab of; 0 while unknown.</summary>
        public long HwndOf(SiteWindow page)
        {
            if (page.WindowId is not { } id)
            {
                return page.OwnHwnd;
            }

            return id == MainWindowId ? MainHwnd : Pages.First(other => other.WindowId == id).OwnHwnd;
        }

        /// <summary>
        /// Gives the handles without a page to the pages without one, the newest to the newest, and the main window the one left. Only after
        /// two equal reads, and only past pages whose first set-up ended, because a tab takes no handle.
        /// </summary>
        public void Pair()
        {
            if (!_stable)
            {
                return;
            }

            var used = Pages.Select(page => page.OwnHwnd).Append(MainHwnd).ToHashSet();
            var free = new Queue<long>(_confirmed
                .Where(handle => !used.Contains(handle))
                .OrderByDescending(handle => _handles[handle].Read)
                .ThenBy(handle => _handles[handle].Z));
            for (var i = Pages.Count - 1; i >= 0; i--)
            {
                var page = Pages[i];
                if (!page.Known)
                {
                    return;
                }

                var tab = page.WindowId is { } id && (id == MainWindowId || !ReferenceEquals(Pages.First(other => other.WindowId == id), page));
                if (tab)
                {
                    page.OwnHwnd = 0;
                }
                else if (page.OwnHwnd == 0 && free.Count > 0)
                {
                    page.OwnHwnd = free.Dequeue();
                }
            }

            if (MainHwnd == 0 && free.Count > 0)
            {
                MainHwnd = free.Last();
            }
        }

        /// <summary>The newest open page that has a window handle and that Back does not close now; <c>null</c> for the main one.</summary>
        public SiteWindow? Current(DateTimeOffset now) => Pages.LastOrDefault(page => page.ClosingUntil <= now && HwndOf(page) != 0);

        /// <summary>The other windows of the tile besides <paramref name="current"/>, the oldest first.</summary>
        public IReadOnlyList<long> Others(long current) => _confirmed
            .Where(handle => handle != current)
            .OrderBy(handle => _handles[handle].Read)
            .ThenByDescending(handle => _handles[handle].Z)
            .ToArray();
    }

    /// <summary>The session is the registered one of its app and is not closing; under <c>_gate</c>.</summary>
    private bool IsLive(Session session) =>
        !session.Stopping && _sessions.TryGetValue(session.AppId, out var current) && ReferenceEquals(current, session);

    /// <summary>The observer of a website tile, from the ready session to its end.</summary>
    private async Task ObserveSiteWindowsAsync(Session session)
    {
        if (session.Endpoint is not { } main || session.Process is not { } process)
        {
            return;
        }

        try
        {
            var token = session.StopToken;
            while (!session.Stopping)
            {
                await WaitForReadAsync(session, token).ConfigureAwait(false);
                if (await _listPages(session.CdpPort, token).ConfigureAwait(false) is not { } targets
                    || ReadWindows(process.Id) is not { } handles)
                {
                    continue;
                }

                var closed = new List<CdpSession>();
                var due = new List<SiteWindow>();
                lock (_gate)
                {
                    if (!IsLive(session))
                    {
                        return;
                    }

                    var windows = session.Windows;
                    foreach (var page in windows.List(targets, main, session.Adopted))
                    {
                        if (page.Channel is { } channel)
                        {
                            closed.Add(channel);
                            page.Channel = null;
                        }

                        if (page.OpenedHwnd != 0)
                        {
                            _log.Info(Src, "pageWindowClosed", new Dictionary<string, object?> { ["appId"] = session.AppId, ["hwnd"] = page.OpenedHwnd });
                        }
                    }

                    windows.Read(handles);
                    if (!windows.Pages.Exists(page => page.Channel is { } channel && channel.Closed.IsCompleted))
                    {
                        windows.FollowUps = 0;
                    }

                    var now = _time.GetUtcNow();
                    foreach (var page in windows.Pages.Where(page => !page.Busy && page.ClosingUntil <= now))
                    {
                        if (page.Channel is { } channel && channel.Closed.IsCompleted)
                        {
                            // The page probably closes: no new connection until the follow-up reads end.
                            if (windows.FollowUps > 0)
                            {
                                continue;
                            }

                            closed.Add(channel);
                            page.Channel = null;
                        }

                        if (page.Channel is null || page.WindowPending)
                        {
                            page.Busy = true;
                            due.Add(page);
                        }
                    }

                    ReconcileWindows(session);
                }

                closed.ForEach(channel => channel.Dispose());
                foreach (var page in due)
                {
                    _ = SetUpWindowAsync(session, page);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The session ends.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Only the type of the error: its text could hold the address (AD-31).
            _log.Warn(Src, "browserWatchFailed", new Dictionary<string, object?> { ["appId"] = session.AppId, ["error"] = ex.GetType().Name });
        }
    }

    /// <summary>
    /// The wait before the next read: <see cref="WindowPoll"/>, or less when <see cref="WakeObserver"/> ends it, and then
    /// <see cref="FollowUpPoll"/> for the reads that follow.
    /// </summary>
    private async Task WaitForReadAsync(Session session, CancellationToken token)
    {
        Task woken;
        var interval = WindowPoll;
        lock (_gate)
        {
            woken = session.Windows.Wake.Task;
            if (session.Windows.FollowUps > 0)
            {
                session.Windows.FollowUps--;
                interval = FollowUpPoll;
            }
        }

        using var nap = CancellationTokenSource.CreateLinkedTokenSource(token);
        await Task.WhenAny(Task.Delay(interval, _time, nap.Token), woken).ConfigureAwait(false);
        await nap.CancelAsync().ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (woken.IsCompleted)
        {
            lock (_gate)
            {
                session.Windows.Wake = SiteWindows.NewWake();
                session.Windows.FollowUps = FollowUpReads;
            }
        }
    }

    /// <summary>
    /// The channel of a page closed. For the current page the read comes at once: after Home and a return the main window is minimized, so
    /// the shell takes the foreground when the page closes its window, and the Orchestrator must get the current window before the
    /// foreground settles (AD-15, AD-31). A channel that the host released, or that Back closes, needs no early read.
    /// </summary>
    private void WakeObserver(Session session, SiteWindow page, CdpSession cdp)
    {
        lock (_gate)
        {
            var windows = session.Windows;
            var now = _time.GetUtcNow();
            if (ReferenceEquals(windows.ReportedPage, page)
                && ReferenceEquals(page.Channel, cdp)
                && page.ClosingUntil <= now
                && now - page.WokenAt >= WindowPoll)
            {
                page.WokenAt = now;
                windows.Wake.TrySetResult();
            }
        }
    }

    /// <summary>The browser windows of the process tree, or <c>null</c> when the read failed.</summary>
    private IReadOnlyList<long>? ReadWindows(int rootPid)
    {
        try
        {
            return _listWindows(rootPid);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>Pairs the pages with the handles and tells a change of the current window or of the others; under <c>_gate</c>.</summary>
    private void ReconcileWindows(Session session)
    {
        if (!IsLive(session) || session.Process is not { } process)
        {
            return;
        }

        var windows = session.Windows;
        windows.Pair();
        foreach (var opened in windows.Pages.Where(page => page.OpenedHwnd == 0))
        {
            if (windows.HwndOf(opened) is var handle and not 0)
            {
                opened.OpenedHwnd = handle;
                _log.Info(Src, "pageWindowOpened", new Dictionary<string, object?> { ["appId"] = session.AppId, ["hwnd"] = handle });
            }
        }

        var current = windows.Current(_time.GetUtcNow());
        var hwnd = current is null ? windows.MainHwnd : windows.HwndOf(current);
        if (hwnd == 0)
        {
            return;
        }

        var others = windows.Others(hwnd);
        var switched = !ReferenceEquals(current, windows.ReportedPage);
        if (!switched && hwnd == windows.ReportedHwnd && others.SequenceEqual(windows.ReportedOthers))
        {
            return;
        }

        windows.ReportedPage = current;
        windows.ReportedHwnd = hwnd;
        windows.ReportedOthers = others;

        // The keyboard of the earlier window closes, also over a tab, where the handle does not change (AD-31).
        if (switched)
        {
            _post(new PageTextFocusReported(session.AppId, false));
        }

        _post(new AppWindowAttached(session.AppId, hwnd, process.Id, session.Adopted, OtherHwnds: others.Count == 0 ? null : others));
        if (current is not null)
        {
            // A field that got the focus before the window was current. A window that comes back keeps the keyboard closed.
            if (!current.WasCurrent && current.TextFocus == true)
            {
                ReportTextFocus(session, true);
            }

            current.WasCurrent = true;
        }
    }

    /// <summary>
    /// The set-up of a new page (AD-31): a channel to its target, the script and the binding, then its window: a tab of the main window
    /// stays as it is, another window goes to full screen. A minimized window waits for the return of the tile. A failure leaves the tile
    /// working, writes one <c>pageWindowFailed</c> for the page and is tried again at the next read.
    /// </summary>
    private async Task SetUpWindowAsync(Session session, SiteWindow page)
    {
        var step = "notConnected";
        try
        {
            CdpSession? cdp;
            lock (_gate)
            {
                cdp = page.Channel;
            }

            if (cdp is null)
            {
                if (await ConnectWindowAsync(session, page).ConfigureAwait(false) is not { } opened)
                {
                    WindowFailed(session, page, step);
                    return;
                }

                cdp = opened;
                step = "setupFailed";
                bool addBinding;
                lock (_gate)
                {
                    addBinding = !page.AwaitsDocument;
                }

                try
                {
                    using var deadline = new CancellationTokenSource(WindowCommandTimeout, _time);
                    using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, session.StopToken);
                    await InstallWebsiteAsync(cdp, session.InitScript!, addBinding, linked.Token).ConfigureAwait(false);
                }
                catch
                {
                    // Without the script the channel is of no use: the next read connects the page again.
                    lock (_gate)
                    {
                        page.Channel = null;
                    }

                    cdp.Dispose();
                    throw;
                }

                lock (_gate)
                {
                    page.Installed = cdp;
                    page.WindowPending = true;
                }
            }

            step = "setupFailed";
            if (await MainWindowIdAsync(session).ConfigureAwait(false) is not { } mainId)
            {
                WindowFailed(session, page, step);
                return;
            }

            var reply = await SendWindowCommandAsync(session, cdp, "Browser.getWindowForTarget", null).ConfigureAwait(false);
            if (ReadWindow(reply) is not { } window)
            {
                WindowFailed(session, page, step);
                return;
            }

            lock (_gate)
            {
                page.WindowId = window.Id;
            }

            // The main window gets no command, also when it is the window of this tab.
            if (window.Id != mainId && window.State != "fullscreen")
            {
                if (window.State == "minimized")
                {
                    return;
                }

                step = "boundsFailed";

                // The browser refuses full screen for a maximized window.
                if (window.State == "maximized")
                {
                    await SetWindowStateAsync(session, cdp, window.Id, "normal").ConfigureAwait(false);
                }

                await SetWindowStateAsync(session, cdp, window.Id, "fullscreen").ConfigureAwait(false);
            }

            lock (_gate)
            {
                page.WindowPending = false;
            }
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            WindowFailed(session, page, step);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Warn(Src, "browserWatchFailed", new Dictionary<string, object?> { ["appId"] = session.AppId, ["error"] = ex.GetType().Name });
        }
        finally
        {
            lock (_gate)
            {
                page.Busy = false;
                page.Known = true;
                ReconcileWindows(session);
            }
        }
    }

    private async Task<CdpSession?> ConnectWindowAsync(Session session, SiteWindow page)
    {
        ICdpTransport? transport;
        try
        {
            using var deadline = new CancellationTokenSource(WindowCommandTimeout, _time);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, session.StopToken);
            transport = await _reconnect(page.Target, linked.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            transport = null;
        }

        if (transport is null)
        {
            return null;
        }

        CdpSession? cdp = null;
        cdp = new CdpSession(transport, CdpMethods.Website, (method, parameters) => OnWindowEvent(session, page, cdp!, method, parameters));
        lock (_gate)
        {
            if (!IsLive(session) || page.Gone)
            {
                cdp.Dispose();
                return null;
            }

            page.Channel = cdp;
        }

        cdp.Start();
        _ = cdp.Closed.ContinueWith(_ => WakeObserver(session, page, cdp), TaskScheduler.Default);
        return cdp;
    }

    /// <summary>The window id of the main page, read once through the main channel; <c>null</c> while it cannot be read.</summary>
    private async Task<long?> MainWindowIdAsync(Session session)
    {
        lock (_gate)
        {
            if (session.Windows.MainWindowId is { } known)
            {
                return known;
            }
        }

        if (session.Channel is not { } main
            || ReadWindow(await SendWindowCommandAsync(session, main, "Browser.getWindowForTarget", null).ConfigureAwait(false)) is not { } window)
        {
            return null;
        }

        lock (_gate)
        {
            session.Windows.MainWindowId = window.Id;
        }

        return window.Id;
    }

    private async Task<JsonElement> SendWindowCommandAsync(Session session, CdpSession cdp, string method, object? parameters)
    {
        using var deadline = new CancellationTokenSource(WindowCommandTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, session.StopToken);
        return await cdp.SendAsync(method, parameters, linked.Token).ConfigureAwait(false);
    }

    private Task SetWindowStateAsync(Session session, CdpSession cdp, long windowId, string state) =>
        SendWindowCommandAsync(session, cdp, "Browser.setWindowBounds", new Dictionary<string, object?>
        {
            ["windowId"] = windowId,
            ["bounds"] = new Dictionary<string, object?> { ["windowState"] = state },
        });

    /// <summary>The window id and state of a <c>Browser.getWindowForTarget</c> reply, or <c>null</c> for another shape.</summary>
    private static (long Id, string State)? ReadWindow(JsonElement reply) =>
        reply.ValueKind == JsonValueKind.Object
        && reply.TryGetProperty("windowId", out var id)
        && id.ValueKind == JsonValueKind.Number
        && id.TryGetInt64(out var windowId)
        && reply.TryGetProperty("bounds", out var bounds)
        && bounds.ValueKind == JsonValueKind.Object
        && bounds.TryGetProperty("windowState", out var state)
        && state.ValueKind == JsonValueKind.String
            ? (windowId, state.GetString()!)
            : null;

    private void WindowFailed(Session session, SiteWindow page, string reason)
    {
        lock (_gate)
        {
            if (page.Warned || page.Gone || !IsLive(session))
            {
                return;
            }

            page.Warned = true;
        }

        _log.Warn(Src, "pageWindowFailed", new Dictionary<string, object?> { ["appId"] = session.AppId, ["reason"] = reason });
    }

    /// <summary>The events of a page that the tile opened: the same rules as for the main page.</summary>
    private void OnWindowEvent(Session session, SiteWindow page, CdpSession cdp, string method, JsonElement parameters)
    {
        bool awaitsDocument;
        lock (_gate)
        {
            if (!IsLive(session) || !ReferenceEquals(page.Channel, cdp))
            {
                return;
            }

            if (method == "Page.frameNavigated" && IsMainFrame(parameters))
            {
                page.AwaitsDocument = false;

                // The field of the earlier document is gone with it.
                page.TextFocus = null;
            }

            awaitsDocument = page.AwaitsDocument;
        }

        switch (method)
        {
            case "Page.frameNavigated":
                if (IsMainFrame(parameters))
                {
                    _ = RefreshWindowBindingAsync(session, cdp);
                }

                break;

            case "Runtime.bindingCalled":
                OnWebsiteBindingCalled(session, page, awaitsDocument, parameters);
                break;
        }
    }

    private async Task RefreshWindowBindingAsync(Session session, CdpSession cdp)
    {
        try
        {
            await AddBindingAsync(cdp, website: true, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A closed channel is not a failure of the refresh: the observer connects the page again.
            if (!cdp.Closed.IsCompleted)
            {
                _log.Warn(Src, "bindingRefreshFailed", new Dictionary<string, object?> { ["appId"] = session.AppId });
            }
        }
    }

    /// <summary>
    /// A fact of a field of a website page: only the current page reaches the Orchestrator (AD-31). <paramref name="page"/> is <c>null</c> for
    /// the main one.
    /// </summary>
    private void ReportWindowTextFocus(Session session, SiteWindow? page, bool active)
    {
        lock (_gate)
        {
            if (page is not null)
            {
                page.TextFocus = active;
            }

            if (ReferenceEquals(session.Windows.ReportedPage, page))
            {
                ReportTextFocus(session, active);
            }
        }
    }

    private bool IsCurrentPage(Session session, SiteWindow? page)
    {
        lock (_gate)
        {
            return ReferenceEquals(session.Windows.ReportedPage, page);
        }
    }

    /// <summary>
    /// The page that Back acts on (AD-31): the newest open page with a handle and a live channel that has the script, or else the main one with
    /// its channel.
    /// </summary>
    private (SiteWindow? Page, CdpSession? Channel) BackTarget(Session session)
    {
        lock (_gate)
        {
            var windows = session.Windows;
            var now = _time.GetUtcNow();
            var page = windows.Pages.LastOrDefault(other =>
                other.ClosingUntil <= now
                && windows.HwndOf(other) != 0
                && other.Installed is { } channel
                && ReferenceEquals(channel, other.Channel)
                && !channel.Closed.IsCompleted);
            return page is null ? (null, session.Channel) : (page, page.Channel);
        }
    }

    /// <summary>Closes a page that the tile opened; a channel that closes before the answer is a success.</summary>
    private async Task ClosePageAsync(Session session, SiteWindow page, CdpSession cdp, CancellationToken token)
    {
        lock (_gate)
        {
            // Before the command, so a second Back that comes at once acts on the page below.
            page.ClosingUntil = _time.GetUtcNow() + CloseWindowGrace;
        }

        try
        {
            await cdp.SendAsync("Page.close", null, token).ConfigureAwait(false);
        }
        catch (CdpException) when (cdp.Closed.IsCompleted)
        {
            // The page closed its channel before the answer.
        }
        catch
        {
            lock (_gate)
            {
                page.ClosingUntil = default;
            }

            throw;
        }

        lock (_gate)
        {
            ReconcileWindows(session);
        }
    }

    /// <summary>Releases the channels of the pages of a session that ends.</summary>
    private void ReleaseWindows(Session session)
    {
        CdpSession[] channels;
        lock (_gate)
        {
            channels = session.Windows.Pages.Select(page => page.Channel).OfType<CdpSession>().ToArray();
            session.Windows.Pages.ForEach(page => page.Channel = null);
        }

        foreach (var channel in channels)
        {
            channel.Dispose();
        }
    }
}
