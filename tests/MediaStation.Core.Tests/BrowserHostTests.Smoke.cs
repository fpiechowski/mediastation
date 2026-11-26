using System.Text.Json;
using MediaStation.App.Smoke;
using MediaStation.Core.Cli;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Smoke;
using Microsoft.Extensions.Time.Testing;
using Xunit.Sdk;

namespace MediaStation.Core.Tests;

/// <summary>
/// Stories 7.22 i 7.23 (AD-13): fakt <see cref="PageHelloAccepted"/> i <see cref="SmokeRunner"/> z prawdziwym hostem <see cref="Harness"/>: fakty idą
/// z wątków hosta do runnera, pełny przebieg (profil, odtwarzanie, pauza, Back) przechodzi na komunikatach strony z bindingu, przeglądarka jest
/// zamknięta na końcu, a cudzy profil zostaje nieruszony. Terminy liczy zegar harnessu; termin stopu sprawdza też fake'owy host.
/// </summary>
public partial class BrowserHostTests
{
    private const string WebdriverHelloPayload = """{"v":1,"type":"hello","id":null,"payload":{"service":"netflix","driverVersion":"0.0.0","webdriver":true}}""";

    private const string ForeignServiceHelloPayload = """{"v":1,"type":"hello","id":null,"payload":{"service":"plex","driverVersion":"0.0.0","webdriver":false}}""";

    private const string KeySystem = "com.microsoft.playready.recommendation";

    private static readonly TimeSpan SmokeStopTimeout = TimeSpan.FromSeconds(45);

    private static Task<SmokeReport> StartSmoke(Harness h, SmokeTestWindowManager? windowManager = null, TimeSpan? stopTimeout = null) =>
        StartSmoke(h, out _, windowManager, stopTimeout);

    private static Task<SmokeReport> StartSmoke(Harness h, out SmokeRunner runner, SmokeTestWindowManager? windowManager = null, TimeSpan? stopTimeout = null)
    {
        runner = new SmokeRunner(new SmokeFlow(AppId, "netflix", stopTimeout ?? SmokeStopTimeout), h.Time);
        h.BeforePost = runner.Post;
        return runner.RunAsync(h.Host, windowManager ?? new SmokeTestWindowManager());
    }

    /// <summary>
    /// Czeka, aż runner obsłuży <paramref name="nth"/>-ty fakt ekranu <paramref name="name"/> (DW-155). Nowy ekran daje ten sam tik co OK przed nim,
    /// więc termin z <see cref="AdvanceTo"/> istnieje, zanim runner przeczyta ekran. Fakt jest w <c>PostedAll</c> dopiero po włożeniu do kanału,
    /// a kanał jest kolejką, więc licznik obsłużonych nie mniejszy niż liczba wysłanych faktów znaczy, że ekran też jest obsłużony.
    /// </summary>
    private static Task WaitScreenHandled(Harness h, SmokeRunner runner, PageScreenName name, int nth = 1) =>
        Eventually(() =>
        {
            var posted = h.PostedAll;
            return posted.Count(message => message is PageScreenReported { Screen.Name: var screen } && screen == name) >= nth
                && runner.Handled >= posted.Count;
        });

    private static string ScreenPayload(string name, bool root) =>
        $$$"""{"v":1,"type":"screen","id":null,"payload":{"name":"{{{name}}}","root":{{{(root ? "true" : "false")}}}}}""";

    private static string SmokePlaybackPayload(string state) =>
        $$$"""{"v":1,"type":"playback","id":null,"payload":{"state":"{{{state}}}","position":10,"duration":100,"title":null,"kind":"film","videoId":"1","seriesId":null,"season":null,"episode":null,"lastInSeason":null}}""";

    private static string MediaPayload(int height, string keySystem) =>
        $$$"""{"v":1,"type":"media","id":null,"payload":{"height":{{{height}}},"keySystem":"{{{keySystem}}}"}}""";

    /// <summary>Czeka, aż runner nastawi termin na chwilę <paramref name="sinceStart"/> od startu, i przesuwa do niej zegar.</summary>
    private static async Task AdvanceTo(Harness h, TimeSpan sinceStart)
    {
        var due = Harness.T0 + sinceStart;
        await Eventually(() => h.Time.HasTimerDueAt(due));
        h.Time.Advance(due - h.Time.GetUtcNow());
    }

    /// <summary>
    /// A failed or timed-out wait also names the facts the host sent to the runner, the CDP methods and the replies still held, so a hang
    /// shows how far the run got (retro A25). The original exception stays inner; only the test's own cancellation passes through.
    /// </summary>
    private static async Task<T> Explained<T>(Harness h, Func<Task<T>> wait)
    {
        try
        {
            return await wait();
        }
        catch (Exception e) when (!Ct.IsCancellationRequested)
        {
            throw new XunitException($"{e.Message} {RunState(h)}", e);
        }
    }

    private static Task Explained(Harness h, Func<Task> wait) =>
        Explained(h, async () =>
        {
            await wait();
            return true;
        });

    /// <summary>A failed assertion on the report also names what the run handled before the deadline, not only the differing values (retro A25).</summary>
    private static void Explained(Harness h, SmokeReport report, System.Action asserts)
    {
        try
        {
            asserts();
        }
        catch (XunitException e)
        {
            throw new XunitException(
                $"{e.Message} Report: failure {report.Failure ?? "none"}, lastScreen {report.LastScreen ?? "none"}, profileGate {report.ProfileGate ?? "none"}, "
                + $"steps [{string.Join(", ", report.Steps)}]. {RunState(h)}",
                e);
        }
    }

    private static string RunState(Harness h) =>
        $"Facts sent to the runner: [{string.Join(", ", h.PostedAll.Select(message => message.GetType().Name))}]; "
        + $"CDP methods: [{string.Join(", ", h.Transport.Methods())}]; held replies: {h.Transport.HeldCount}.";

    private static Task WaitActions(Harness h, int count) =>
        Eventually(() => h.Log.Entries.Count(e => e.Msg == "pageActionDelivered") >= count);

    /// <summary><c>id</c> koperty <paramref name="nth"/>-tego <c>back</c> dostarczonego do strony.</summary>
    private static async Task<string> WaitBackId(Harness h, int nth)
    {
        JsonElement[] Backs() => Evaluates(h.Transport).Where(e => EnvelopeOf(e).GetProperty("type").GetString() == "back").ToArray();
        await Eventually(() => Backs().Length >= nth);
        return IdOf(Backs()[nth - 1]);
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
    public async Task Smoke_picks_the_profile_plays_pauses_backs_out_and_closes_the_browser()
    {
        using var h = new Harness();
        var windowManager = new SmokeTestWindowManager();
        var run = StartSmoke(h, out var runner, windowManager);
        await h.WaitPosted(2);
        h.Transport.PushBinding("__msBridge", HelloPayload);

        // Bramka: OK po 3 s wybiera profil, nowy dokument mówi `hello` i `browse`.
        h.Transport.PushBinding("__msBridge", ScreenPayload("profiles", root: true));
        await WaitScreenHandled(h, runner, PageScreenName.Profiles);
        await AdvanceTo(h, SmokeFlow.ActionInterval);
        await WaitActions(h, 1);
        h.Transport.PushBinding("__msBridge", HelloPayload);
        h.Transport.PushBinding("__msBridge", ScreenPayload("browse", root: true));

        // `browse`: pierwsze OK stawia ring, drugie klika kartę; karta: OK gra.
        await WaitScreenHandled(h, runner, PageScreenName.Browse);
        await AdvanceTo(h, 2 * SmokeFlow.ActionInterval);
        await WaitActions(h, 2);
        await AdvanceTo(h, 3 * SmokeFlow.ActionInterval);
        await WaitActions(h, 3);
        h.Transport.PushBinding("__msBridge", ScreenPayload("modal", root: false));
        await WaitScreenHandled(h, runner, PageScreenName.Modal);
        await AdvanceTo(h, 4 * SmokeFlow.ActionInterval);
        await WaitActions(h, 4);

        // `watch`: odtwarzanie w 1080 ze znanym systemem kluczy daje OK pauzy, a pauza pierwszy Back.
        h.Transport.PushBinding("__msBridge", ScreenPayload("watch", root: false));
        h.Transport.PushBinding("__msBridge", SmokePlaybackPayload("playing"));
        h.Transport.PushBinding("__msBridge", MediaPayload(1080, KeySystem));
        await WaitActions(h, 5);
        h.Transport.PushBinding("__msBridge", SmokePlaybackPayload("paused"));

        h.Transport.PushBinding("__msBridge", BackResult(await WaitBackId(h, 1), handled: true));
        h.Transport.PushBinding("__msBridge", ScreenPayload("modal", root: false));
        await AdvanceTo(h, 4 * SmokeFlow.ActionInterval + SmokeFlow.BackSettle);
        h.Transport.PushBinding("__msBridge", BackResult(await WaitBackId(h, 2), handled: true));
        h.Transport.PushBinding("__msBridge", ScreenPayload("browse", root: true));
        await AdvanceTo(h, 4 * SmokeFlow.ActionInterval + 2 * SmokeFlow.BackSettle);
        h.Transport.PushBinding("__msBridge", BackResult(await WaitBackId(h, 3), handled: false));
        var report = await run.WaitAsync(Wait, Ct);

        Assert.True(report.Passed);
        Assert.Equal(ExitCode.Ok, report.ExitCode);
        Assert.Equal(["window", "hello", "profile", "play", "quality", "pause", "back", "stop"], report.Steps);
        Assert.Equal(KeySystem, report.KeySystem);
        Assert.Equal(1080, report.MaxHeight);
        Assert.Equal("browse", report.LastScreen);
        Assert.Equal("shown", report.ProfileGate);
        Assert.Single(h.Launcher.Starts);
        Assert.Equal(1, h.Process.CloseCalls);
        Assert.True(h.Process.HasExited);
        Assert.Equal([new ActivateWindow(3, 0x1234)], windowManager.Commands);

        // Fakt idzie do runnera przed zapisem w `Posted`, więc po raporcie wpis może jeszcze nie istnieć.
        await Eventually(() => h.Posted.Contains(new CommandCompleted(2)));
        Assert.Equal(5, h.Log.Entries.Count(e => e.Msg == "pageActionDelivered"));
        Assert.Equal(3, h.Log.Entries.Count(e => e.Msg == "pageBackDelivered"));
        var media = Assert.Single(h.Log.Entries, e => e.Msg == "pageMedia");
        Assert.Equal(1080, media.Data!["height"]);
        Assert.Equal(KeySystem, media.Data["keySystem"]);
        Assert.All(h.Log.Entries.Where(e => e.Msg == "pageHello"), e => Assert.Equal(false, e.Data!["webdriver"]));
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
        Assert.DoesNotContain(h.Transport.Methods(), method => method is "Runtime.enable");
        Assert.DoesNotContain(Evaluates(h.Transport), e => EnvelopeOf(e).GetProperty("type").GetString() is "pause" or "prepareClose");
    }

    [Fact]
    public async Task Smoke_without_the_gate_plays_pauses_backs_out_and_closes_the_one_browser_without_the_profile_step()
    {
        using var h = new Harness();
        var windowManager = new SmokeTestWindowManager();
        var run = StartSmoke(h, out var runner, windowManager);
        await h.WaitPosted(2);
        h.Transport.PushBinding("__msBridge", HelloPayload);

        // Netflix pomija bramkę: `browse` bez `profiles` dostaje OK jak zwykle, a przebieg gra do Back bez kroku `profile`.
        h.Transport.PushBinding("__msBridge", ScreenPayload("browse", root: true));
        await WaitScreenHandled(h, runner, PageScreenName.Browse);
        await AdvanceTo(h, SmokeFlow.ActionInterval);
        await WaitActions(h, 1);
        await AdvanceTo(h, 2 * SmokeFlow.ActionInterval);
        await WaitActions(h, 2);
        h.Transport.PushBinding("__msBridge", ScreenPayload("modal", root: false));
        await WaitScreenHandled(h, runner, PageScreenName.Modal);
        await AdvanceTo(h, 3 * SmokeFlow.ActionInterval);
        await WaitActions(h, 3);
        h.Transport.PushBinding("__msBridge", ScreenPayload("watch", root: false));
        h.Transport.PushBinding("__msBridge", SmokePlaybackPayload("playing"));
        h.Transport.PushBinding("__msBridge", MediaPayload(1080, KeySystem));
        await WaitActions(h, 4);
        h.Transport.PushBinding("__msBridge", SmokePlaybackPayload("paused"));
        h.Transport.PushBinding("__msBridge", BackResult(await WaitBackId(h, 1), handled: true));
        h.Transport.PushBinding("__msBridge", ScreenPayload("browse", root: true));
        await AdvanceTo(h, 3 * SmokeFlow.ActionInterval + SmokeFlow.BackSettle);

        // Back `handled:false` na `browse`: od razu stop, bez `prepareClose` i bez drugiego startu.
        h.Transport.PushBinding("__msBridge", BackResult(await WaitBackId(h, 2), handled: false));
        var report = await run.WaitAsync(Wait, Ct);

        Assert.True(report.Passed);
        Assert.Equal(ExitCode.Ok, report.ExitCode);
        Assert.Equal(["window", "hello", "play", "quality", "pause", "back", "stop"], report.Steps);
        Assert.Equal("skipped", report.ProfileGate);
        Assert.Equal("skipped", report.ToLogData()["profileGate"]);
        Assert.Equal(KeySystem, report.KeySystem);
        Assert.Equal(1080, report.MaxHeight);
        Assert.Equal("browse", report.LastScreen);
        Assert.Single(h.Launcher.Starts);
        Assert.All(h.Launcher.Processes, process => Assert.True(process.HasExited));
        Assert.Equal(1, h.Process.CloseCalls);
        Assert.Equal([new ActivateWindow(3, 0x1234)], windowManager.Commands);
        string?[] types = Evaluates(h.Transport).Select(e => EnvelopeOf(e).GetProperty("type").GetString()).ToArray();
        Assert.Equal(["action", "action", "action", "action", "back", "back"], types);
        await Eventually(() => h.Posted.Contains(new CommandCompleted(2)));
        Assert.Single(h.Posted, message => message is CommandCompleted { CmdId: 1 });
        Assert.DoesNotContain(h.Log.Entries, e => e.Level is LogLevel.Warn or LogLevel.Error);
    }

    [Fact]
    public async Task Smoke_without_watch_fails_at_the_navigation_deadline_and_closes_the_browser()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Page.navigate";
        var run = StartSmoke(h);
        await Explained(h, () => Eventually(() => h.Transport.HeldCount > 0));
        h.Transport.PushBinding("__msBridge", HelloPayload);
        h.Transport.PushBinding("__msBridge", ScreenPayload("error", root: true));

        // `error` reaches the flow while it still waits for the start confirmation; the flow keeps the screen and takes it into
        // the navigation once the start is confirmed (`error` inside `Navigating` is covered by `SmokeFlowTests.Phases`). The
        // navigation deadline is set only then, and the start confirmation reaches the runner after `hello` and `error` (one
        // channel, in order), so the clock jump below cannot overtake the screen (DW-149). `PostedAll` shows a fact only
        // after `BeforePost` has put it in the runner's channel (Harness).
        await Explained(h, () => Eventually(() => h.PostedAll.Any(message => message is PageHelloAccepted) && h.PostedAll.Any(message => message is PageScreenReported)));
        h.Time.Advance(TimeSpan.FromSeconds(1));
        h.Transport.HoldMethod = null;
        h.Transport.ReleaseHeld();

        // `error` nie dostaje OK, a termin liczy się od pary `hello` i startu.
        await Explained(h, () => AdvanceTo(h, TimeSpan.FromSeconds(1) + SmokeFlow.NavigateTimeout));
        var report = await Explained(h, () => run.WaitAsync(Wait, Ct));

        Explained(h, report, () =>
        {
            Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
            Assert.Equal("errorScreen", report.Failure);
            Assert.Equal("error", report.LastScreen);
            Assert.Null(report.ProfileGate);
            Assert.Equal(["window", "hello", "stop"], report.Steps);
            Assert.True(h.Process.HasExited);
            Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pageActionDelivered");
        });
    }

    [Fact]
    public async Task Smoke_that_fails_on_watch_sends_prepare_close_before_closing_the_browser()
    {
        using var h = new Harness();
        var run = StartSmoke(h);
        await h.WaitPosted(2);
        h.Transport.PushBinding("__msBridge", HelloPayload);
        h.Transport.PushBinding("__msBridge", ScreenPayload("profiles", root: true));
        await AdvanceTo(h, SmokeFlow.ActionInterval);
        await WaitActions(h, 1);
        h.Transport.PushBinding("__msBridge", ScreenPayload("watch", root: false));
        h.Transport.PushBinding("__msBridge", SmokePlaybackPayload("error"));

        // Strona harnessu nie odpowiada `closeReady`, więc stop idzie po terminie `prepareClose`.
        await Eventually(() => h.Log.Entries.Any(e => e.Msg == "pagePrepareCloseDelivered"));
        await Task.Delay(50, Ct);
        Assert.Equal(0, h.Process.CloseCalls);
        await AdvanceTo(h, SmokeFlow.ActionInterval + SmokeFlow.PrepareCloseTimeout);
        var report = await run.WaitAsync(Wait, Ct);

        Assert.Equal("playbackError", report.Failure);
        Assert.Equal("watch", report.LastScreen);
        Assert.Equal("shown", report.ProfileGate);
        Assert.Equal(1, h.Process.CloseCalls);
        Assert.True(h.Process.HasExited);
    }

    [Fact]
    public async Task Hello_before_the_navigate_answer_does_not_interrupt_the_start()
    {
        using var h = new Harness();
        h.Transport.HoldMethod = "Page.navigate";
        var run = StartSmoke(h);
        await Eventually(() => h.Transport.HeldCount > 0);

        h.Transport.PushBinding("__msBridge", HelloPayload);
        await h.WaitLog("pageHello");
        await h.WaitSessionReady(1);

        // Czeka na potwierdzenie startu: stop przerwałby `Page.navigate` i dał fałszywy `warn`.
        await Task.Delay(100, Ct);
        Assert.False(run.IsCompleted);
        Assert.Equal(0, h.Process.CloseCalls);

        // Po potwierdzeniu startu przebieg wchodzi w nawigację z terminem od tej chwili, bez stopu.
        h.Time.Advance(TimeSpan.FromSeconds(1));
        h.Transport.HoldMethod = null;
        h.Transport.ReleaseHeld();
        await AdvanceTo(h, TimeSpan.FromSeconds(1) + SmokeFlow.NavigateTimeout);
        var report = await run.WaitAsync(Wait, Ct);

        Assert.Equal("navigationTimeout", report.Failure);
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

        Assert.Equal(ExitCode.ProfileInUse, report.ExitCode);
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
        var run = StartSmoke(h, stopTimeout: SmokeFlow.StopTimeout(1));
        await h.WaitPosted(2);
        h.Transport.PushBinding("__msBridge", WebdriverHelloPayload);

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
        var runner = new SmokeRunner(new SmokeFlow(AppId, "netflix", SmokeStopTimeout), time);
        var run = runner.RunAsync(host, new SmokeTestWindowManager());

        runner.Post(new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false));
        runner.Post(new PageHelloAccepted(AppId, new PageHello("netflix", "0.0.0", true)));
        await Eventually(() => host.Stops == 1);

        time.Advance(SmokeStopTimeout - TimeSpan.FromMilliseconds(1));
        await Task.Delay(50, Ct);
        Assert.False(run.IsCompleted);

        time.Advance(TimeSpan.FromMilliseconds(1));
        var report = await run.WaitAsync(Wait, Ct);

        Assert.False(report.Passed);
        Assert.Equal(ExitCode.SmokeFailed, report.ExitCode);
        Assert.Equal("webdriverDetected", report.Failure);
        Assert.Equal("stopTimeout", report.StopFailure);
        Assert.Equal(["window"], report.Steps);
        Assert.Equal(1, host.Starts);
    }
}
