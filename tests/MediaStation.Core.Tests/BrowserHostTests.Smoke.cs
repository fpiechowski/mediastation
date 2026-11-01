using MediaStation.App.Smoke;
using MediaStation.Core.Cli;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Smoke;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Story 7.22 (AD-13): fakt <see cref="PageHelloAccepted"/> i <see cref="SmokeRunner"/> z prawdziwym hostem <see cref="Harness"/>: fakty idą
/// z wątków hosta do runnera, przeglądarka jest zamknięta na końcu, a cudzy profil zostaje nieruszony. Termin stopu sprawdza fake'owy host.
/// </summary>
public partial class BrowserHostTests
{
    private const string WebdriverHelloPayload = """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0.0.0","webdriver":true}}""";

    private const string ForeignServiceHelloPayload = """{"v":1,"type":"hello","id":null,"payload":{"service":"plex","driverVersion":"0.0.0","webdriver":false}}""";

    private static readonly TimeSpan SmokeStopTimeout = TimeSpan.FromSeconds(45);

    private static Task<SmokeReport> StartSmoke(Harness h)
    {
        var runner = new SmokeRunner(new SmokeFlow(AppId, "netflix"), SmokeStopTimeout, h.Time);
        h.BeforePost = runner.Post;
        return runner.RunAsync(h.Host);
    }

    // ── Fakt hello ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Accepted_hello_reports_its_data_right_before_the_ready_session()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitSessionReady(1);

        IOrchestratorMessage[] expected = [new PageHelloAccepted(AppId, new PageHello("netflix", "0.0.0", false)), new PageSessionReady(AppId)];
        Assert.Equal(expected, h.PostedAll.TakeLast(2));
    }

    [Fact]
    public async Task Hello_with_another_major_version_is_not_an_accepted_hello()
    {
        using var h = new Harness();
        h.Host.Start(new StartApp(7, AppId));
        await h.WaitPosted(2);

        h.Transport.PushBinding("__msBridge", """{"v":2,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0.0.0","webdriver":false}}""");
        await h.WaitPosted(3);

        Assert.IsType<PageVersionRejected>(h.Posted[2]);
        Assert.DoesNotContain(h.PostedAll, message => message is PageHelloAccepted);
    }

    // ── Przebieg ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Smoke_passes_at_hello_and_closes_the_browser()
    {
        using var h = new Harness();
        var run = StartSmoke(h);

        await h.WaitPosted(2);
        Assert.False(run.IsCompleted);
        h.Transport.PushBinding("__msBridge", HelloPayload);
        var report = await run.WaitAsync(Wait, Ct);

        Assert.True(report.Passed);
        Assert.Equal(ExitCode.Ok, report.ExitCode);
        Assert.Equal(["window", "hello", "stop"], report.Steps);
        Assert.Single(h.Launcher.Starts);
        Assert.Equal(1, h.Process.CloseCalls);
        Assert.True(h.Process.HasExited);

        // Fakt idzie do runnera przed zapisem w `Posted`, więc po raporcie wpis może jeszcze nie istnieć.
        await Eventually(() => h.Posted.Contains(new CommandCompleted(2)));
        Assert.False(h.Log.Entries.Single(e => e.Msg == "pageHello").Data!["webdriver"] as bool? ?? true);
        Assert.DoesNotContain("Runtime.evaluate", h.Transport.Methods());
    }

    [Fact]
    public async Task Hello_before_the_navigate_answer_does_not_interrupt_the_start()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Page.navigate";
        var run = StartSmoke(h);
        await Eventually(() => h.Transport.Methods().Contains("Page.navigate"));

        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitLog("pageHello");
        await h.WaitSessionReady(1);

        // Czeka na potwierdzenie startu: stop przerwałby `Page.navigate` i dał fałszywy `warn`.
        await Task.Delay(100, Ct);
        Assert.False(run.IsCompleted);
        Assert.Equal(0, h.Process.CloseCalls);

        h.Transport.ReleaseHeld();
        var report = await run.WaitAsync(Wait, Ct);

        Assert.True(report.Passed);
        Assert.Equal(["window", "hello", "stop"], report.Steps);
        Assert.True(h.Process.HasExited);
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
    }

    [Theory]
    [InlineData(WebdriverHelloPayload, "webdriverDetected")]
    [InlineData(ForeignServiceHelloPayload, "serviceMismatch")]
    public async Task Bad_hello_fails_the_run_and_closes_the_browser(string payload, string failure)
    {
        using var h = new Harness();
        var run = StartSmoke(h);
        await h.WaitPosted(2);

        h.Transport.PushBinding("__msBridge", payload);
        var report = await run.WaitAsync(Wait, Ct);

        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal(failure, report.Failure);
        Assert.Equal(["window", "stop"], report.Steps);
        Assert.True(h.Process.HasExited);
    }

    [Fact]
    public async Task Reconnect_to_the_same_document_without_hello_does_not_pass_the_run()
    {
        using var h = new Harness();
        h.Reconnects.Enqueue(new FakeTransport { FrameTreeResult = """{"frameTree":{"frame":{"id":"main","loaderId":"L1","url":"https://www.netflix.com/browse"}}}""" });
        var run = StartSmoke(h);
        await h.WaitPosted(2);
        await NavigateAndSettle(h.Transport, "L1");

        await Reconnect(h, h.Transport);
        await h.WaitSessionReady(1);

        await Task.Delay(100, Ct);
        Assert.False(run.IsCompleted);
        Assert.Equal(0, h.Process.CloseCalls);
        Assert.DoesNotContain(h.PostedAll, message => message is PageHelloAccepted);

        var due = Harness.T0 + SmokeFlow.HelloTimeout;
        await Eventually(() => h.Time.HasTimerDueAt(due));
        h.Time.Advance(due - h.Time.GetUtcNow());
        var report = await run.WaitAsync(Wait, Ct);

        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("helloTimeout", report.Failure);
        Assert.Equal(["window", "stop"], report.Steps);
        Assert.True(h.Process.HasExited);
    }

    [Fact]
    public async Task Smoke_on_a_profile_in_use_starts_nothing_and_kills_nothing()
    {
        using var h = new Harness();
        h.ProfileHeld = true;

        var report = await StartSmoke(h).WaitAsync(Wait, Ct);

        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("commandFailed", report.Failure);
        Assert.Equal(ErrorCode.ProfileInUse, report.ErrorCode);
        Assert.Null(report.StopFailure);
        Assert.Equal(["stop"], report.Steps);
        Assert.Empty(h.Launcher.Starts);
        Assert.Equal(0, h.Process.CloseCalls);
        Assert.Equal(0, h.Process.KillCalls);
    }

    [Fact]
    public async Task Smoke_without_hello_closes_the_browser_at_the_deadline_that_events_do_not_extend()
    {
        using var h = new Harness();
        var run = StartSmoke(h);
        await h.WaitPosted(2);
        var due = Harness.T0 + SmokeFlow.HelloTimeout;
        await Eventually(() => h.Time.HasTimerDueAt(due));

        // Fakt w połowie terminu nie może go przesunąć, a tuż przed końcem przeglądarka jeszcze żyje.
        h.Time.Advance(TimeSpan.FromSeconds(30));
        h.BeforePost!(new CommandCompleted(99));
        await Task.Delay(50, Ct);
        h.Time.Advance(TimeSpan.FromSeconds(30) - TimeSpan.FromMilliseconds(1));
        await Task.Delay(50, Ct);
        Assert.False(run.IsCompleted);
        Assert.False(h.Process.HasExited);

        h.Time.Advance(TimeSpan.FromMilliseconds(1));
        var report = await run.WaitAsync(Wait, Ct);

        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("helloTimeout", report.Failure);
        Assert.Equal(["window", "stop"], report.Steps);
        Assert.True(h.Process.HasExited);
    }

    [Fact]
    public async Task Smoke_stop_floor_outlasts_the_real_hosts_close_budget()
    {
        using var h = new Harness();
        h.Process.IgnoreClose = true;
        h.Process.IgnoreKill = true;
        var runner = new SmokeRunner(new SmokeFlow(AppId, "netflix"), SmokeFlow.StopTimeout(1), h.Time);
        h.BeforePost = runner.Post;
        var run = runner.RunAsync(h.Host);
        await h.WaitPosted(2);
        h.Transport.PushBinding("__msBridge", HelloPayload);

        // Budżet hosta: 3 s na łagodne zamknięcie i 5 s po KillTree, razem mniej niż termin stopu.
        await Eventually(() => h.Process.TimedWaits == 1);
        h.Time.Advance(TimeSpan.FromSeconds(3));
        await Eventually(() => h.Process.TimedWaits == 2);
        h.Time.Advance(TimeSpan.FromSeconds(5));
        var report = await run.WaitAsync(Wait, Ct);

        Assert.Equal(1, h.Process.KillCalls);
        Assert.Null(report.StopFailure);
    }

    [Fact]
    public async Task Smoke_without_a_stop_result_fails_at_the_stopping_timeout()
    {
        var time = new FakeTimeProvider(Harness.T0);
        var host = new SmokeTestHost();
        var runner = new SmokeRunner(new SmokeFlow(AppId, "netflix"), SmokeStopTimeout, time);
        var run = runner.RunAsync(host);

        runner.Post(new AppWindowAttached(AppId, 0x1234, 4242));
        runner.Post(new PageHelloAccepted(AppId, new PageHello("netflix", "0.0.0", false)));
        runner.Post(new CommandCompleted(1));
        await Eventually(() => host.Stops == 1);

        time.Advance(SmokeStopTimeout - TimeSpan.FromMilliseconds(1));
        await Task.Delay(50, Ct);
        Assert.False(run.IsCompleted);

        time.Advance(TimeSpan.FromMilliseconds(1));
        var report = await run.WaitAsync(Wait, Ct);

        Assert.False(report.Passed);
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Null(report.Failure);
        Assert.Equal("stopTimeout", report.StopFailure);
        Assert.Equal(["window", "hello"], report.Steps);
        Assert.Equal(1, host.Starts);
    }
}
