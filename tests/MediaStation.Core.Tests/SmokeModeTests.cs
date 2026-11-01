using MediaStation.App.Smoke;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Sekwencja trybu <c>--smoke</c> (AD-13): gałęzie configu, odrzucenia i wyjątku oraz połączenie raportu z kodem wyjścia.
/// Każdy przebieg kończy się jednym wpisem <c>smokeReport</c> i jednym <c>shutdown</c> po nim, z kodem raportu.
/// </summary>
public class SmokeModeTests
{
    private const string AppId = "netflix";

    private static readonly LoadedConfig Valid = new(
        new AppsConfig(
        [
            new WebApp(AppId, AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp("moonlight-pc", AppCategory.Game, "PC", "pc.png", "desktop", "Desktop"),
        ]),
        new InputConfig([], []),
        new Settings());

    private sealed class Run
    {
        public RecordingLog Log { get; } = new();

        public List<int> Shutdowns { get; } = [];

        /// <summary>Liczba wpisów <c>smokeReport</c> w chwili każdego <c>shutdown</c>.</summary>
        public List<int> ReportsAtShutdown { get; } = [];

        public int FactoryCalls { get; private set; }

        public async Task Execute(
            string appId = AppId,
            Func<ConfigResult>? loadConfig = null,
            Func<Action<IOrchestratorMessage>, IAppHostPort>? createHost = null)
        {
            await SmokeMode.RunAsync(
                Log,
                TimeProvider.System,
                appId,
                loadConfig ?? (() => new ConfigResult(Valid, [])),
                (_, post) =>
                {
                    FactoryCalls++;
                    return (createHost ?? AnsweringHost)(post);
                },
                code =>
                {
                    Shutdowns.Add(code);
                    ReportsAtShutdown.Add(Log.Entries.Count(e => e.Msg == "smokeReport"));
                });
        }

        public LogEntry Report => Assert.Single(Log.Entries, e => e.Msg == "smokeReport");
    }

    /// <summary>Host, który przechodzi cały przebieg: okno, <c>hello</c> z danym <c>service</c>, potwierdzenie startu i stopu.</summary>
    private static SmokeTestHost AnsweringHost(Action<IOrchestratorMessage> post) => AnsweringHost(post, "netflix", webdriver: false);

    private static SmokeTestHost AnsweringHost(Action<IOrchestratorMessage> post, string service, bool webdriver) => new(
        start =>
        {
            post(new AppWindowAttached(start.AppId, 0x1234, 4242));
            post(new PageHelloAccepted(start.AppId, new PageHello(service, "0.0.0", webdriver)));
            post(new CommandCompleted(start.CmdId));
        },
        stop => post(new CommandCompleted(stop.CmdId)));

    private static void AssertOneReportBeforeOneShutdown(Run run, int code)
    {
        Assert.Equal([code], run.Shutdowns);
        Assert.Equal([1], run.ReportsAtShutdown);
        Assert.Equal(code, run.Report.Data!["exitCode"]);
    }

    [Fact]
    public async Task Passed_run_logs_an_info_report_and_shuts_down_with_0()
    {
        var run = new Run();

        await run.Execute();

        AssertOneReportBeforeOneShutdown(run, 0);
        Assert.Equal(LogLevel.Info, run.Report.Level);
        Assert.Equal("app", run.Report.Src);
        Assert.Equal(true, run.Report.Data!["passed"]);
        Assert.Equal(new[] { "window", "hello", "stop" }, Assert.IsAssignableFrom<IReadOnlyList<string>>(run.Report.Data["steps"]));
        Assert.Equal(1, run.FactoryCalls);
    }

    [Fact]
    public async Task Invalid_config_reports_without_calling_the_host_factory()
    {
        var run = new Run();

        await run.Execute(loadConfig: () => new ConfigResult(null, [new ConfigError("apps.json", "$", "zły")]));

        AssertOneReportBeforeOneShutdown(run, 6);
        Assert.Equal(LogLevel.Error, run.Report.Level);
        Assert.Equal("configInvalid", run.Report.Data!["failure"]);
        Assert.Equal(0, run.FactoryCalls);
    }

    [Theory]
    [InlineData("disney", "unknownApp")]
    [InlineData("moonlight-pc", "notWebApp")]
    public async Task Rejected_app_reports_without_calling_the_host_factory(string appId, string failure)
    {
        var run = new Run();

        await run.Execute(appId);

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal(LogLevel.Error, run.Report.Level);
        Assert.Equal(failure, run.Report.Data!["failure"]);
        Assert.Equal(appId, run.Report.Data["appId"]);
        Assert.Equal(0, run.FactoryCalls);
    }

    [Fact]
    public async Task Host_factory_exception_reports_unexpected()
    {
        var run = new Run();

        await run.Execute(createHost: _ => throw new InvalidOperationException("boom"));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal(LogLevel.Error, run.Report.Level);
        Assert.Equal("unexpected", run.Report.Data!["failure"]);
        var unexpected = Assert.Single(run.Log.Entries, e => e.Msg == "smokeUnexpected");
        Assert.Equal(LogLevel.Error, unexpected.Level);
        Assert.Equal(AppId, unexpected.Data!["appId"]);
        Assert.True(
            run.Log.Messages().ToList().IndexOf("smokeUnexpected") < run.Log.Messages().ToList().IndexOf("smokeReport"),
            "wpis wyjątku idzie przed raportem");
    }

    [Fact]
    public async Task Config_read_exception_reports_unexpected()
    {
        var run = new Run();

        await run.Execute(loadConfig: () => throw new IOException("boom"));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal("unexpected", run.Report.Data!["failure"]);
        Assert.Equal(0, run.FactoryCalls);
    }

    [Fact]
    public async Task Hello_is_compared_with_the_service_of_the_apps_json_entry()
    {
        var run = new Run();

        await run.Execute(createHost: post => AnsweringHost(post, "plex", webdriver: false));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal(LogLevel.Error, run.Report.Level);
        Assert.Equal("serviceMismatch", run.Report.Data!["failure"]);
    }

    [Theory]
    [InlineData("netflix", true, null)]
    [InlineData("netflix-pl", false, "serviceMismatch")]
    public async Task Hello_is_compared_with_the_service_of_the_target_entry_not_its_id_or_another_app(string helloService, bool passed, string? failure)
    {
        // Cel ma `id` inne niż `service` i stoi za inną aplikacją web, więc liczy się `service` właśnie tego wpisu.
        var config = Valid with
        {
            Apps = new AppsConfig(
            [
                new WebApp("plex", AppCategory.Video, "Plex", "plex.png", "plex", BrowserKind.Edge, 9223),
                new WebApp("netflix-pl", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            ]),
        };
        var run = new Run();

        await run.Execute(
            "netflix-pl",
            () => new ConfigResult(config, []),
            post => AnsweringHost(post, helloService, webdriver: false));

        AssertOneReportBeforeOneShutdown(run, passed ? 0 : 8);
        Assert.Equal(passed, run.Report.Data!["passed"]);
        Assert.Equal(failure, run.Report.Data["failure"]);
    }

    [Fact]
    public async Task Hello_with_webdriver_fails_the_run()
    {
        var run = new Run();

        await run.Execute(createHost: post => AnsweringHost(post, "netflix", webdriver: true));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal("webdriverDetected", run.Report.Data!["failure"]);
    }

    [Fact]
    public async Task Short_stopping_timeout_does_not_abandon_the_closing_browser()
    {
        var log = new RecordingLog();
        var time = new FakeTimeProvider();
        var codes = new List<int>();
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = SmokeMode.RunAsync(
            log,
            time,
            AppId,
            () => new ConfigResult(Valid with { Settings = new Settings { StoppingTimeout = 1 } }, []),
            (_, post) => new SmokeTestHost(
                start =>
                {
                    post(new PageHelloAccepted(start.AppId, new PageHello("netflix", "0.0.0", false)));
                    post(new CommandCompleted(start.CmdId));
                },
                _ => stopped.TrySetResult()),
            codes.Add);
        var ct = TestContext.Current.CancellationToken;
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);

        // Host zamyka do 3 s + 5 s: `stoppingTimeout` 1 s nie może skończyć procesu przed `KillTree`.
        time.Advance(TimeSpan.FromSeconds(10) - TimeSpan.FromMilliseconds(1));
        await Task.Delay(100, ct);
        Assert.False(run.IsCompleted);

        time.Advance(TimeSpan.FromMilliseconds(1));
        await run.WaitAsync(TimeSpan.FromSeconds(10), ct);

        Assert.Equal([8], codes);
        Assert.Equal("stopTimeout", Assert.Single(log.Entries, e => e.Msg == "smokeReport").Data!["stopFailure"]);
    }

    [Fact]
    public async Task Failed_start_reports_the_error_code_in_camel_case()
    {
        var run = new Run();

        await run.Execute(createHost: post => new SmokeTestHost(
            start => post(new CommandFailed(start.CmdId, ErrorCode.ProfileInUse)),
            stop => post(new CommandCompleted(stop.CmdId))));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal("commandFailed", run.Report.Data!["failure"]);
        Assert.Equal("profileInUse", run.Report.Data["errorCode"]);
    }
}

/// <summary>Port hosta do testów trybu <c>--smoke</c>: liczy komendy i odpowiada tak, jak każe test; domyślnie milczy.</summary>
internal sealed class SmokeTestHost(Action<StartApp>? onStart = null, Action<StopApp>? onStop = null) : IAppHostPort
{
    private int _starts;
    private int _stops;

    public int Starts => Volatile.Read(ref _starts);

    public int Stops => Volatile.Read(ref _stops);

    public void Start(StartApp command)
    {
        Interlocked.Increment(ref _starts);
        onStart?.Invoke(command);
    }

    public void Stop(StopApp command)
    {
        Interlocked.Increment(ref _stops);
        onStop?.Invoke(command);
    }

    public void Probe(ProbeExisting command)
    {
    }

    public void Renew(RenewSession command)
    {
    }

    public void SendAction(SendPageAction command)
    {
    }

    public void SendBack(SendPageBack command)
    {
    }

    public void SendPause(SendPagePause command)
    {
    }

    public void SendPrepareClose(SendPagePrepareClose command)
    {
    }
}
