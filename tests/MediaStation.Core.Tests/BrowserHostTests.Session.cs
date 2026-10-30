using System.Collections.Concurrent;
using MediaStation.App.Hosts.Browser;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    [Fact]
    public async Task Other_major_version_after_stop_posts_nothing()
    {
        using var h = new Harness();
        h.Transport.DeliverAfterDispose = true;
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        h.Host.Stop(new StopApp(8, AppId));
        await h.WaitPosted(4);

        var delivered = h.Transport.Delivered;
        h.Transport.PushBinding("__msBridge", HelloV2);
        await Eventually(() => h.Transport.Delivered > delivered);
        await Task.Delay(200, Ct);

        Assert.DoesNotContain(h.Posted, message => message is PageVersionRejected);
        Assert.Equal(4, h.Posted.Count);
        h.Transport.Close();
    }

    [Fact]
    public async Task Other_major_version_from_a_replaced_session_posts_nothing_and_the_new_session_still_posts_once()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: (_, _) =>
        {
            var transport = new FakeTransport { DeliverAfterDispose = true };
            transports.Enqueue(transport);
            return Task.FromResult<ICdpTransport?>(transport);
        });
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        h.Host.Start(new StartApp(8, AppId));
        await h.WaitPosted(4);
        var (stale, current) = (transports.First(), transports.Last());

        var delivered = stale.Delivered;
        stale.PushBinding("__msBridge", HelloV2);
        await Eventually(() => stale.Delivered > delivered);
        await Task.Delay(200, Ct);
        Assert.Equal(4, h.Posted.Count);

        current.PushBinding("__msBridge", HelloV2);
        await h.WaitPosted(5);
        Assert.Equal(new PageVersionRejected(AppId, 2), h.Posted[4]);
        stale.Close();
    }

    [Fact]
    public async Task Second_start_closes_the_previous_session_silently_and_reports_its_own_window()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: (_, _) =>
        {
            var transport = new FakeTransport();
            transports.Enqueue(transport);
            return Task.FromResult<ICdpTransport?>(transport);
        });
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Host.Start(new StartApp(8, AppId));
        await h.WaitPosted(4);
        await Task.Delay(100, Ct);

        Assert.Equal(
            [
                new AppWindowAttached(AppId, 0x1234, 4242),
                new CommandCompleted(7),
                new AppWindowAttached(AppId, 0x1235, 4243),
                new CommandCompleted(8),
            ],
            h.Posted);
        Assert.Equal(2, h.Launcher.Starts.Count);
        Assert.Equal(1, h.Process.CloseCalls);
        Assert.Equal(1, h.Process.KillCalls);
        Assert.True(transports.First().Disposed);
        Assert.Equal(0, h.Launcher.Processes[1].KillCalls);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "processExited");
    }

    [Fact]
    public async Task Stale_session_traffic_after_replacement_is_ignored()
    {
        using var h = new Harness();
        // Sesja z nieudanym setupem zostaje zwolniona, ale jej pętla odbioru dalej dostarcza zdarzenia.
        var stale = new FakeTransport { FailMethod = "Page.enable", DeliverAfterDispose = true };
        var current = new FakeTransport();
        h.Reconnects.Enqueue(stale);
        h.Reconnects.Enqueue(current);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var closedAt = await Drop(h, h.Transport);
        await StepToAttempt(h, closedAt, 250, 1);
        await Eventually(() => stale.Disposed);
        await StepToAttempt(h, closedAt, 750, 2);
        await h.WaitLog("cdpReconnected");

        // Stara sesja po podmianie: nawigacja głównej ramki i hello nie mają skutku.
        var delivered = stale.Delivered;
        stale.Push("""{"method":"Page.frameNavigated","params":{"frame":{"id":"main","url":"https://x/"}}}""");
        stale.PushBinding("__msBridge", """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0.0.0","webdriver":false}}""");
        stale.Push("""{"id":1,"result":{}}""");
        await Eventually(() => stale.Delivered >= delivered + 3);
        await Task.Delay(200, Ct);

        Assert.Equal(["Runtime.addBinding", "Page.enable"], stale.Methods());
        Assert.Equal(["Runtime.addBinding", "Page.enable", "Page.addScriptToEvaluateOnNewDocument"], current.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageHello" or "pageMessageRejected" or "bindingRefreshFailed");
        Assert.Equal(2, h.Posted.Count);
        stale.Close();
    }

    [Fact]
    public async Task Stale_traffic_from_the_channel_replaced_by_renew_is_ignored()
    {
        using var h = new Harness();
        // Zwolniony stary kanał dalej dostarcza zdarzenia (wiadomość w drodze w chwili odświeżenia).
        h.Transport.DeliverAfterDispose = true;
        var second = new FakeTransport();
        h.Reconnects.Enqueue(second);
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        var renewedAt = h.Time.GetUtcNow();
        h.Host.Renew(new RenewSession(2, AppId));
        await h.WaitLog("renewSession");
        Assert.True(h.Transport.Disposed);
        await StepToAttempt(h, renewedAt, 250, 1);
        await h.WaitLog("cdpReconnected");

        var delivered = h.Transport.Delivered;
        h.Transport.Push(MainFrameNavigated);
        h.Transport.PushBinding("__msBridge", HelloPayload);
        await Eventually(() => h.Transport.Delivered >= delivered + 2);
        await Task.Delay(200, Ct);

        Assert.Equal(StartSetup, h.Transport.Methods());
        Assert.Equal(InstallSetup, second.Methods());
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg is "pageHello" or "pageMessageRejected" or "bindingRefreshFailed" or "cdpClosed");
        Assert.Equal(2, h.Posted.Count);
        h.Transport.Close();
        await Task.Delay(100, Ct);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "cdpClosed");
    }

    [Fact]
    public async Task Stop_of_a_new_session_after_a_reported_exit_reports_its_exit_again()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);
        h.Process.Exit(0);
        await h.WaitPosted(3);

        h.Host.Start(new StartApp(9, AppId));
        await h.WaitPosted(5);
        Assert.Equal([new AppWindowAttached(AppId, 0x1235, 4243), new CommandCompleted(9)], h.Posted.Skip(3));

        h.Host.Stop(new StopApp(10, AppId));
        await h.WaitPosted(7);
        await Task.Delay(100, Ct);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(10)], h.Posted.Skip(5));
        Assert.Equal(7, h.Posted.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "exitAlreadyReported");
        Assert.True(h.Launcher.Processes[1].HasExited);
    }
}
