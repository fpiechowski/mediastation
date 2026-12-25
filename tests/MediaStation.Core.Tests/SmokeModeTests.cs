using System.Collections.Concurrent;
using MediaStation.App.Smoke;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Sekwencja trybu <c>--smoke</c> (AD-13): gałęzie configu, odrzucenia i wyjątku, seam WindowManagera i jego zwolnienie oraz połączenie
/// raportu z kodem wyjścia. Każdy przebieg kończy się jednym wpisem <c>smokeReport</c> i jednym <c>shutdown</c> po nim, z kodem raportu.
/// Zegar jest fałszywy i pchany w krokach, bo pełny przebieg czeka na tiki OK.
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

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Run
    {
        public RecordingLog Log { get; } = new();

        public FakeTimeProvider Time { get; } = new();

        public List<int> Shutdowns { get; } = [];

        /// <summary>Liczba wpisów <c>smokeReport</c> w chwili każdego <c>shutdown</c>.</summary>
        public List<int> ReportsAtShutdown { get; } = [];

        public int FactoryCalls { get; private set; }

        public int WindowManagerCalls { get; private set; }

        /// <summary>Kolejność wywołań fabryk i startu hosta.</summary>
        public ConcurrentQueue<string> Order { get; } = new();

        public SmokeTestWindowManager? WindowManager { get; private set; }

        public async Task Execute(
            string appId = AppId,
            Func<ConfigResult>? loadConfig = null,
            Func<Action<IOrchestratorMessage>, IAppHostPort>? createHost = null,
            Func<Action<IOrchestratorMessage>, IWindowManagerPort>? createWindowManager = null)
        {
            var run = SmokeMode.RunAsync(
                Log,
                Time,
                appId,
                loadConfig ?? (() => new ConfigResult(Valid, [])),
                (_, post) =>
                {
                    FactoryCalls++;
                    Order.Enqueue("host");
                    return new OrderedHost((createHost ?? (p => new SmokeTestPage(p)))(post), Order);
                },
                post =>
                {
                    WindowManagerCalls++;
                    Order.Enqueue("windowManager");
                    if (createWindowManager is not null)
                    {
                        return createWindowManager(post);
                    }

                    WindowManager = new SmokeTestWindowManager(post);
                    return WindowManager;
                },
                code =>
                {
                    Shutdowns.Add(code);
                    ReportsAtShutdown.Add(Log.Entries.Count(e => e.Msg == "smokeReport"));
                });
            await Pump(run, Time);
        }

        public LogEntry Report => Assert.Single(Log.Entries, e => e.Msg == "smokeReport");
    }

    /// <summary>Pcha fałszywy zegar po 250 ms, aż przebieg się skończy; najwyżej 20 min czasu przebiegu.</summary>
    internal static async Task Pump(Task run, FakeTimeProvider time)
    {
        for (var i = 0; i < 4800 && !run.IsCompleted; i++)
        {
            await Task.WhenAny(run, Task.Delay(2, Ct));
            time.Advance(TimeSpan.FromMilliseconds(250));
        }

        await run.WaitAsync(TimeSpan.FromSeconds(10), Ct);
    }

    /// <summary>Notuje start hosta w kolejności fabryk; resztę przekazuje dalej.</summary>
    private sealed class OrderedHost(IAppHostPort inner, ConcurrentQueue<string> order) : IAppHostPort
    {
        public void SetRegistry(SetAppRegistry command) => inner.SetRegistry(command);

        public void Start(StartApp command)
        {
            order.Enqueue("start");
            inner.Start(command);
        }

        public void Stop(StopApp command) => inner.Stop(command);

        public void Probe(ProbeExisting command) => inner.Probe(command);

        public void Renew(RenewSession command) => inner.Renew(command);

        public void SendAction(SendPageAction command) => inner.SendAction(command);

        public void SendBack(SendPageBack command) => inner.SendBack(command);

        public void NavigateBack(NavigateBack command) => inner.NavigateBack(command);

        public void SendPause(SendPagePause command) => inner.SendPause(command);

        public void SendPrepareClose(SendPagePrepareClose command) => inner.SendPrepareClose(command);

        public void SendOsk(SendPageOsk command) => inner.SendOsk(command);
    }

    private static void AssertOneReportBeforeOneShutdown(Run run, int code)
    {
        Assert.Equal([code], run.Shutdowns);
        Assert.Equal([1], run.ReportsAtShutdown);
        Assert.Equal(code, run.Report.Data!["exitCode"]);
    }

    [Fact]
    public async Task Passed_run_logs_an_info_report_with_the_key_system_and_shuts_down_with_0()
    {
        var run = new Run();

        await run.Execute();

        AssertOneReportBeforeOneShutdown(run, 0);
        Assert.Equal(LogLevel.Info, run.Report.Level);
        Assert.Equal("app", run.Report.Src);
        Assert.Equal(true, run.Report.Data!["passed"]);
        Assert.Equal(new[] { "window", "hello", "profile", "play", "quality", "pause", "back", "stop" }, Assert.IsAssignableFrom<IReadOnlyList<string>>(run.Report.Data["steps"]));
        Assert.Equal(SmokeTestPage.KeySystem, run.Report.Data["keySystem"]);
        Assert.Equal(1080, run.Report.Data["maxHeight"]);
        Assert.Equal("browse", run.Report.Data["lastScreen"]);
        Assert.Equal(1, run.FactoryCalls);
        Assert.Equal(1, run.WindowManagerCalls);
    }

    [Fact]
    public async Task Window_manager_is_made_after_the_host_and_before_the_start_and_gets_the_attached_window()
    {
        var run = new Run();

        await run.Execute();

        Assert.Equal(["host", "windowManager", "start"], run.Order);
        var manager = Assert.IsType<SmokeTestWindowManager>(run.WindowManager);
        Assert.Equal([new ActivateWindow(3, SmokeTestPage.Hwnd)], manager.Commands);
        Assert.Equal(1, manager.Disposals);
    }

    [Fact]
    public async Task Window_manager_is_disposed_after_a_failed_run()
    {
        var run = new Run();

        await run.Execute(createHost: post => new SmokeTestPage(post, webdriver: true));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal(1, run.WindowManager!.Disposals);
    }

    [Fact]
    public async Task Window_manager_factory_exception_reports_unexpected_without_starting_the_browser()
    {
        var run = new Run();
        SmokeTestPage? page = null;

        await run.Execute(
            createHost: post => page = new SmokeTestPage(post),
            createWindowManager: _ => throw new InvalidOperationException("boom"));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal("unexpected", run.Report.Data!["failure"]);
        Assert.Equal(0, page!.Starts);
        Assert.DoesNotContain("start", run.Order);
        Assert.Single(run.Log.Entries, e => e.Msg == "smokeUnexpected");
    }

    [Fact]
    public async Task Window_manager_dispose_failure_is_logged_and_keeps_the_report()
    {
        var run = new Run();

        await run.Execute(createWindowManager: post => new SmokeTestWindowManager(post) { DisposeThrows = true });

        AssertOneReportBeforeOneShutdown(run, 0);
        Assert.Single(run.Log.Entries, e => e.Msg == "smokeWindowManagerDisposeFailed");
    }

    [Fact]
    public async Task Invalid_config_reports_without_calling_the_factories()
    {
        var run = new Run();

        await run.Execute(loadConfig: () => new ConfigResult(null, [new ConfigError("apps.json", "$", "zły")]));

        AssertOneReportBeforeOneShutdown(run, 6);
        Assert.Equal(LogLevel.Error, run.Report.Level);
        Assert.Equal("configInvalid", run.Report.Data!["failure"]);
        Assert.Equal(0, run.FactoryCalls);
        Assert.Equal(0, run.WindowManagerCalls);
    }

    // Ticket 1.1 (E01-REQ-08): the smoke mode reads config\\ with ConfigLoader, so a broken preferences.json is exit 6.
    [Fact]
    public async Task A_broken_preferences_file_is_an_invalid_config()
    {
        var folder = Directory.CreateTempSubdirectory("ms-smoke-").FullName;
        try
        {
            // The three technical files are valid, so only preferences.json can give the exit code.
            var repo = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(repo.FullName, "MediaStation.slnx")))
            {
                repo = repo.Parent!;
            }

            foreach (var file in MediaStation.Core.Config.ConfigPreflight.RequiredFiles)
            {
                File.Copy(Path.Combine(repo.FullName, "tests", "fixtures", "config-v0.3.0", file), Path.Combine(folder, file));
            }

            File.WriteAllText(Path.Combine(folder, "preferences.json"), "{");
            var run = new Run();

            await run.Execute(loadConfig: () => MediaStation.App.Config.ConfigLoader.Load(folder, new RecordingLog()).Result);

            AssertOneReportBeforeOneShutdown(run, 6);
            Assert.Equal(0, run.FactoryCalls);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("disney", "unknownApp")]
    [InlineData("moonlight-pc", "notWebApp")]
    public async Task Rejected_app_reports_without_calling_the_factories(string appId, string failure)
    {
        var run = new Run();

        await run.Execute(appId);

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal(LogLevel.Error, run.Report.Level);
        Assert.Equal(failure, run.Report.Data!["failure"]);
        Assert.Equal(appId, run.Report.Data["appId"]);
        Assert.Equal(0, run.FactoryCalls);
        Assert.Equal(0, run.WindowManagerCalls);
    }

    [Fact]
    public async Task Host_factory_exception_reports_unexpected_without_a_window_manager()
    {
        var run = new Run();

        await run.Execute(createHost: _ => throw new InvalidOperationException("boom"));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal(LogLevel.Error, run.Report.Level);
        Assert.Equal("unexpected", run.Report.Data!["failure"]);
        Assert.Equal(0, run.WindowManagerCalls);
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

        await run.Execute(createHost: post => new SmokeTestPage(post, service: "plex"));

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
            post => new SmokeTestPage(post, service: helloService));

        AssertOneReportBeforeOneShutdown(run, passed ? 0 : 8);
        Assert.Equal(passed, run.Report.Data!["passed"]);
        Assert.Equal(failure, run.Report.Data["failure"]);
    }

    [Fact]
    public async Task Hello_with_webdriver_fails_the_run()
    {
        var run = new Run();

        await run.Execute(createHost: post => new SmokeTestPage(post, webdriver: true));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal("webdriverDetected", run.Report.Data!["failure"]);
    }

    [Fact]
    public async Task Run_that_reached_watch_closes_the_page_before_the_stop_and_names_the_last_screen()
    {
        var run = new Run();
        SmokeTestPage? page = null;

        await run.Execute(createHost: post => page = new SmokeTestPage(post, height: 720));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal("resolutionTooLow", run.Report.Data!["failure"]);
        Assert.Equal("watch", run.Report.Data["lastScreen"]);
        Assert.Equal(720, run.Report.Data["maxHeight"]);
        var commands = page!.Commands.ToList();
        Assert.IsType<SendPagePrepareClose>(commands[^2]);
        Assert.IsType<StopApp>(commands[^1]);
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
                    post(new PageHelloAccepted(start.AppId, new PageHello("netflix", "0.0.0", true)));
                    post(new CommandCompleted(start.CmdId));
                },
                _ => stopped.TrySetResult()),
            post => new SmokeTestWindowManager(post),
            codes.Add);
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        // Host zamyka do 3 s + 5 s: `stoppingTimeout` 1 s nie może skończyć procesu przed `KillTree`.
        time.Advance(TimeSpan.FromSeconds(10) - TimeSpan.FromMilliseconds(1));
        await Task.Delay(100, Ct);
        Assert.False(run.IsCompleted);

        time.Advance(TimeSpan.FromMilliseconds(1));
        await run.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        Assert.Equal([8], codes);
        Assert.Equal("stopTimeout", Assert.Single(log.Entries, e => e.Msg == "smokeReport").Data!["stopFailure"]);
    }

    [Theory]
    [InlineData(ErrorCode.CdpUnavailable, 12, "cdpUnavailable")]
    [InlineData(ErrorCode.PortInUse, 13, "portInUse")]
    [InlineData(ErrorCode.ProfileInUse, 14, "profileInUse")]
    [InlineData(ErrorCode.Unexpected, 8, "unexpected")]
    public async Task Failed_start_reports_the_error_code_in_camel_case_and_its_own_exit_code(ErrorCode code, int exitCode, string name)
    {
        var run = new Run();

        await run.Execute(createHost: post => new SmokeTestHost(
            start => post(new CommandFailed(start.CmdId, code)),
            stop => post(new CommandCompleted(stop.CmdId))));

        AssertOneReportBeforeOneShutdown(run, exitCode);
        Assert.Equal("commandFailed", run.Report.Data!["failure"]);
        Assert.Equal(name, run.Report.Data["errorCode"]);
        Assert.Equal(exitCode, run.Report.Data["exitCode"]);
    }

    [Fact]
    public async Task Browser_version_mismatch_fails_the_run_and_the_report_carries_both_versions()
    {
        var run = new Run();

        await run.Execute(createHost: post => new SmokeTestHost(
            start =>
            {
                post(new BrowserVersionConfirmed(start.AppId, "156.0.4314.42", "157.0.1.2", Mismatch: true));
                post(new CommandCompleted(start.CmdId));
            },
            stop => post(new CommandCompleted(stop.CmdId))));

        AssertOneReportBeforeOneShutdown(run, 8);
        Assert.Equal("browserVersionMismatch", run.Report.Data!["failure"]);
        Assert.Equal("156.0.4314.42", run.Report.Data["browserVersionExpected"]);
        Assert.Equal("157.0.1.2", run.Report.Data["browserVersionActual"]);
    }
}

/// <summary>Port hosta do testów trybu <c>--smoke</c>: liczy komendy i odpowiada tak, jak każe test; domyślnie milczy.</summary>
internal sealed class SmokeTestHost(Action<StartApp>? onStart = null, Action<StopApp>? onStop = null) : IAppHostPort
{
    private int _starts;
    private int _stops;

    public int Starts => Volatile.Read(ref _starts);

    public int Stops => Volatile.Read(ref _stops);

    public void SetRegistry(SetAppRegistry command)
    {
    }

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

    public void NavigateBack(NavigateBack command)
    {
    }

    public void SendPause(SendPagePause command)
    {
    }

    public void SendPrepareClose(SendPagePrepareClose command)
    {
    }

    public void SendOsk(SendPageOsk command)
    {
    }
}

/// <summary>
/// Strona Netflixa w pamięci, jak driver: bramka (OK wybiera profil), <c>browse</c> (pierwsze OK stawia ring, drugie klika kartę), karta (OK gra),
/// <c>watch</c> (OK pauzuje) i Back z regułą <c>handled == !root</c>; <c>prepareClose</c> i stop odpowiadają od razu.
/// </summary>
internal sealed class SmokeTestPage(Action<IOrchestratorMessage> post, string service = "netflix", bool webdriver = false, int height = 1080) : IAppHostPort
{
    public const long Hwnd = 0x1234;
    public const string KeySystem = "com.microsoft.playready.recommendation";

    private readonly object _gate = new();
    private readonly ConcurrentQueue<Command> _commands = new();
    private PageScreenName _screen = PageScreenName.Profiles;
    private bool _ring;
    private int _starts;

    public IEnumerable<Command> Commands => _commands;

    public int Starts => Volatile.Read(ref _starts);

    public void SetRegistry(SetAppRegistry command)
    {
    }

    public void Start(StartApp command)
    {
        Interlocked.Increment(ref _starts);
        _commands.Enqueue(command);
        post(new AppWindowAttached(command.AppId, Hwnd, 4242, Adopted: false));
        post(new PageHelloAccepted(command.AppId, new PageHello(service, "0.0.0", webdriver)));
        post(new CommandCompleted(command.CmdId));
        Show(command.AppId, PageScreenName.Profiles);
    }

    public void Stop(StopApp command)
    {
        _commands.Enqueue(command);
        post(new CommandCompleted(command.CmdId));
    }

    public void Probe(ProbeExisting command)
    {
    }

    public void Renew(RenewSession command)
    {
    }

    public void SendAction(SendPageAction command)
    {
        _commands.Enqueue(command);
        lock (_gate)
        {
            switch (_screen)
            {
                case PageScreenName.Profiles:
                    post(new PageHelloAccepted(command.AppId, new PageHello(service, "0.0.0", webdriver)));
                    Show(command.AppId, PageScreenName.Browse);
                    break;
                case PageScreenName.Browse when !_ring:
                    _ring = true;
                    break;
                case PageScreenName.Browse:
                    Show(command.AppId, PageScreenName.Modal);
                    break;
                case PageScreenName.Modal:
                    Show(command.AppId, PageScreenName.Watch);
                    post(new PageMediaReported(command.AppId, new PageMedia(height, KeySystem)));
                    post(Playback(command.AppId, PagePlaybackState.Playing));
                    break;
                case PageScreenName.Watch:
                    post(Playback(command.AppId, PagePlaybackState.Paused));
                    break;
            }
        }
    }

    public void SendBack(SendPageBack command)
    {
        _commands.Enqueue(command);
        lock (_gate)
        {
            var root = _screen == PageScreenName.Browse;
            post(new PageBackAnswered(command.AppId, command.CmdId, !root));
            if (!root)
            {
                Show(command.AppId, _screen == PageScreenName.Watch ? PageScreenName.Modal : PageScreenName.Browse);
            }
        }
    }

    public void NavigateBack(NavigateBack command)
    {
        _commands.Enqueue(command);
    }

    public void SendPause(SendPagePause command)
    {
        _commands.Enqueue(command);
    }

    public void SendPrepareClose(SendPagePrepareClose command)
    {
        _commands.Enqueue(command);
        post(new PageCloseReady(command.AppId, command.CmdId));
    }

    public void SendOsk(SendPageOsk command)
    {
        _commands.Enqueue(command);
    }

    private void Show(string appId, PageScreenName screen)
    {
        _screen = screen;
        post(new PageScreenReported(appId, new PageScreen(screen, screen is PageScreenName.Browse or PageScreenName.Profiles)));
    }

    private static PagePlaybackReported Playback(string appId, PagePlaybackState state) =>
        new(appId, new PagePlayback(state, 10, 100, null, PagePlaybackKind.Film, "1", null, null, null, null));
}

/// <summary>WindowManager do testów trybu <c>--smoke</c>: zapisuje komendy, odpowiada <see cref="CommandCompleted"/> i liczy zwolnienia.</summary>
internal sealed class SmokeTestWindowManager(Action<IOrchestratorMessage>? post = null) : IWindowManagerPort, IDisposable
{
    private readonly ConcurrentQueue<WindowCommand> _commands = new();
    private int _disposals;

    public bool DisposeThrows { get; init; }

    public IReadOnlyList<WindowCommand> Commands => _commands.ToArray();

    public int Disposals => Volatile.Read(ref _disposals);

    public void Execute(WindowCommand command)
    {
        _commands.Enqueue(command);
        post?.Invoke(new CommandCompleted(command.CmdId));
    }

    public void Dispose()
    {
        Interlocked.Increment(ref _disposals);
        if (DisposeThrows)
        {
            throw new InvalidOperationException("dispose");
        }
    }
}
