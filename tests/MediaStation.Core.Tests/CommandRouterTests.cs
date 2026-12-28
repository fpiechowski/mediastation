using MediaStation.App.Orchestrator;
using MediaStation.App.Platform.Window;
using MediaStation.App.Shell;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>
/// Jedno wyjście Orchestratora: komenda trafia do portu po typie, a <c>StartApp</c>, <c>StopApp</c>,
/// <c>ProbeExisting</c> i <c>RenewSession</c> do hosta po <see cref="AppType"/> z mapy <c>appId → AppType</c>.
/// Brak portu i nieznana aplikacja to <c>warn</c>, nie wyjątek.
/// </summary>
public class CommandRouterTests
{
    [Fact]
    public void Start_app_goes_to_host_of_its_app_type()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([new StartApp(1, "netflix"), new StartApp(2, "plex"), new StartApp(3, "moonlight-pc")]);

        Assert.Equal([new StartApp(1, "netflix")], hosts[AppType.Web].Started);
        Assert.Equal([new StartApp(2, "plex")], hosts[AppType.Native].Started);
        Assert.Equal([new StartApp(3, "moonlight-pc")], hosts[AppType.Moonlight].Started);
    }

    [Fact]
    public void Stop_app_goes_to_host_of_its_app_type()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([new StopApp(1, "netflix"), new StopApp(2, "plex"), new StopApp(3, "moonlight-pc")]);

        Assert.Equal([new StopApp(1, "netflix")], hosts[AppType.Web].Stopped);
        Assert.Equal([new StopApp(2, "plex")], hosts[AppType.Native].Stopped);
        Assert.Equal([new StopApp(3, "moonlight-pc")], hosts[AppType.Moonlight].Stopped);
    }

    // Ticket 3.7: `quit` goes to the host of the entry of the session (AD-30).
    [Fact]
    public void Quit_game_goes_to_host_of_its_app_type()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([new QuitGame(1, "moonlight-pc", "00000000-0000-4000-8000-000000000001")]);

        Assert.Equal([new QuitGame(1, "moonlight-pc", "00000000-0000-4000-8000-000000000001")], hosts[AppType.Moonlight].Quits);
        Assert.Empty(hosts[AppType.Web].Quits);
    }

    [Fact]
    public void Probe_existing_goes_to_host_of_its_app_type()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([
            new ProbeExisting(1, "netflix"),
            new ProbeExisting(2, "plex"),
            new ProbeExisting(3, "moonlight-pc"),
        ]);

        Assert.Equal([new ProbeExisting(1, "netflix")], hosts[AppType.Web].Probed);
        Assert.Equal([new ProbeExisting(2, "plex")], hosts[AppType.Native].Probed);
        Assert.Equal([new ProbeExisting(3, "moonlight-pc")], hosts[AppType.Moonlight].Probed);
    }

    [Fact]
    public void Probe_existing_for_unknown_app_logs_warn_without_throwing()
    {
        var (router, hosts, _, _, _, _, log, _) = CreateRouter();

        var exception = Record.Exception(() => router.Dispatch([new ProbeExisting(13, "nope")]));

        Assert.Null(exception);
        Assert.All(hosts.Values, host => Assert.Empty(host.Probed));
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandForUnknownApp", entry.Msg);
        Assert.Equal(13L, entry.Data!["cmdId"]);
        Assert.Equal("nope", entry.Data["appId"]);
    }

    [Fact]
    public void Renew_session_goes_to_host_of_its_app_type()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([
            new RenewSession(1, "netflix"),
            new RenewSession(2, "plex"),
            new RenewSession(3, "moonlight-pc"),
        ]);

        Assert.Equal([new RenewSession(1, "netflix")], hosts[AppType.Web].Renewed);
        Assert.Equal([new RenewSession(2, "plex")], hosts[AppType.Native].Renewed);
        Assert.Equal([new RenewSession(3, "moonlight-pc")], hosts[AppType.Moonlight].Renewed);
    }

    [Fact]
    public void Renew_session_for_unknown_app_logs_warn_without_throwing()
    {
        var (router, hosts, _, _, _, _, log, _) = CreateRouter();

        var exception = Record.Exception(() => router.Dispatch([new RenewSession(14, "nope")]));

        Assert.Null(exception);
        Assert.All(hosts.Values, host => Assert.Empty(host.Renewed));
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandForUnknownApp", entry.Msg);
        Assert.Equal(14L, entry.Data!["cmdId"]);
        Assert.Equal("nope", entry.Data["appId"]);
    }

    [Fact]
    public void Send_page_action_goes_to_host_of_its_app_type()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([new SendPageAction(1, "netflix", PageActionKey.Up, Repeat: false, AdoptionPending: false)]);

        Assert.Equal([new SendPageAction(1, "netflix", PageActionKey.Up, Repeat: false, AdoptionPending: false)], hosts[AppType.Web].Sent);
        Assert.Empty(hosts[AppType.Native].Sent);
        Assert.Empty(hosts[AppType.Moonlight].Sent);
    }

    [Fact]
    public void Send_page_action_for_unknown_app_logs_warn_without_throwing()
    {
        var (router, hosts, _, _, _, _, log, _) = CreateRouter();

        var exception = Record.Exception(() => router.Dispatch([new SendPageAction(15, "nope", PageActionKey.Ok, Repeat: false, AdoptionPending: false)]));

        Assert.Null(exception);
        Assert.All(hosts.Values, host => Assert.Empty(host.Sent));
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandForUnknownApp", entry.Msg);
        Assert.Equal(15L, entry.Data!["cmdId"]);
    }

    [Fact]
    public void Send_page_back_goes_to_host_of_its_app_type()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([new SendPageBack(1, "netflix", AdoptionPending: false)]);

        Assert.Equal([new SendPageBack(1, "netflix", AdoptionPending: false)], hosts[AppType.Web].Backs);
        Assert.Empty(hosts[AppType.Native].Backs);
        Assert.Empty(hosts[AppType.Moonlight].Backs);
    }

    [Fact]
    public void Navigate_back_goes_to_the_host_of_a_website()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([new NavigateBack(1, "site-0a1b2c3d")]);

        Assert.Equal([new NavigateBack(1, "site-0a1b2c3d")], hosts[AppType.Website].Navigations);
        Assert.Empty(hosts[AppType.Web].Navigations);
        Assert.Empty(hosts[AppType.Web].Backs);
    }

    [Fact]
    public void Send_page_pause_goes_to_host_of_its_app_type()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([new SendPagePause(1, "netflix", AdoptionPending: false)]);

        Assert.Equal([new SendPagePause(1, "netflix", AdoptionPending: false)], hosts[AppType.Web].Pauses);
        Assert.Empty(hosts[AppType.Native].Pauses);
        Assert.Empty(hosts[AppType.Moonlight].Pauses);
    }

    [Fact]
    public void Send_page_pause_for_unknown_app_logs_warn_without_throwing()
    {
        var (router, hosts, _, _, _, _, log, _) = CreateRouter();

        var exception = Record.Exception(() => router.Dispatch([new SendPagePause(15, "nope", AdoptionPending: false)]));

        Assert.Null(exception);
        Assert.All(hosts.Values, host => Assert.Empty(host.Pauses));
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandForUnknownApp", entry.Msg);
        Assert.Equal(15L, entry.Data!["cmdId"]);
    }

    [Fact]
    public void Send_page_prepare_close_goes_to_host_of_its_app_type()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([new SendPagePrepareClose(1, "netflix", AppFailed: false, AdoptionPending: false)]);

        Assert.Equal([new SendPagePrepareClose(1, "netflix", AppFailed: false, AdoptionPending: false)], hosts[AppType.Web].PrepareCloses);
        Assert.Empty(hosts[AppType.Native].PrepareCloses);
        Assert.Empty(hosts[AppType.Moonlight].PrepareCloses);
    }

    [Fact]
    public void Send_page_prepare_close_for_unknown_app_logs_warn_without_throwing()
    {
        var (router, hosts, _, _, _, _, log, _) = CreateRouter();

        var exception = Record.Exception(() => router.Dispatch([new SendPagePrepareClose(15, "nope", AppFailed: false, AdoptionPending: false)]));

        Assert.Null(exception);
        Assert.All(hosts.Values, host => Assert.Empty(host.PrepareCloses));
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandForUnknownApp", entry.Msg);
        Assert.Equal(15L, entry.Data!["cmdId"]);
    }

    [Fact]
    public void Send_page_osk_goes_to_host_of_its_app_type()
    {
        var (router, hosts, _, _, _, _, _, _) = CreateRouter();

        router.Dispatch([new SendPageOsk(1, "netflix", Active: true, AdoptionPending: false)]);

        Assert.Equal([new SendPageOsk(1, "netflix", Active: true, AdoptionPending: false)], hosts[AppType.Web].Osks);
        Assert.Empty(hosts[AppType.Native].Osks);
        Assert.Empty(hosts[AppType.Moonlight].Osks);
    }

    [Fact]
    public void Send_page_osk_for_unknown_app_logs_warn_without_throwing()
    {
        var (router, hosts, _, _, _, _, log, _) = CreateRouter();

        var exception = Record.Exception(() => router.Dispatch([new SendPageOsk(15, "nope", Active: false, AdoptionPending: true)]));

        Assert.Null(exception);
        Assert.All(hosts.Values, host => Assert.Empty(host.Osks));
        var entry = Assert.Single(log.Entries);
        Assert.Equal("commandForUnknownApp", entry.Msg);
    }

    [Fact]
    public void Send_page_back_for_unknown_app_logs_warn_without_throwing()
    {
        var (router, hosts, _, _, _, _, log, _) = CreateRouter();

        var exception = Record.Exception(() => router.Dispatch([new SendPageBack(15, "nope", AdoptionPending: false)]));

        Assert.Null(exception);
        Assert.All(hosts.Values, host => Assert.Empty(host.Backs));
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandForUnknownApp", entry.Msg);
        Assert.Equal(15L, entry.Data!["cmdId"]);
    }

    [Fact]
    public void Window_commands_go_to_window_manager()
    {
        var (router, _, window, _, _, _, _, _) = CreateRouter();

        router.Dispatch([new ActivateWindow(4, 6699), new MinimizeWindow(5, 6699), new ShowShell(6)]);

        Assert.Equal<WindowCommand>(
            [new ActivateWindow(4, 6699), new MinimizeWindow(5, 6699), new ShowShell(6)],
            window.Executed);
    }

    [Fact]
    public void Audio_commands_go_to_audio_router_only()
    {
        var (router, _, window, input, _, timers, log, audio) = CreateRouter();

        router.Dispatch([new MuteProcessTree(20, 4321), new UnmuteProcessTree(21, 4321), new ForgetProcessTree(22, 4321)]);

        Assert.Equal<AudioCommand>([new MuteProcessTree(20, 4321), new UnmuteProcessTree(21, 4321), new ForgetProcessTree(22, 4321)], audio.Executed);
        Assert.Empty(window.Executed);
        Assert.Empty(input.Executed);
        Assert.Empty(timers.Executed);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Input_routing_goes_to_input_port()
    {
        var (router, _, _, input, _, _, _, _) = CreateRouter();
        var routing = new SetInputRouting(7, InputMode.App, AppType.Web, PointerPolicy.Blocked, 2);

        router.Dispatch([routing]);

        Assert.Equal([routing], input.Executed);
    }

    [Fact]
    public void The_input_map_goes_to_input_port()
    {
        var (router, _, window, input, _, _, _, _) = CreateRouter();
        var map = new SetInputMap(8) { Learned = [new LearnedButton(ActionKind.Home, ButtonSource.Key, 0xB3)] };

        router.Dispatch([map]);

        Assert.Equal([map], input.Maps);
        Assert.Empty(input.Executed);
        Assert.Empty(window.Executed);
    }

    [Fact]
    public void Managed_windows_go_to_input_port()
    {
        var (router, _, window, input, _, _, _, _) = CreateRouter();
        var managed = new SetManagedWindows(8, null, [new ManagedWindow(6699, 4321)], 3);

        router.Dispatch([managed]);

        Assert.Equal([managed], input.Managed);
        Assert.Empty(input.Executed);
        Assert.Empty(window.Executed);
    }

    [Fact]
    public void Send_key_goes_to_key_injection_port()
    {
        var (router, _, window, input, keyInjection, timers, log, _) = CreateRouter();
        var command = new SendKey(15, 172);

        router.Dispatch([command]);

        Assert.Equal([command], keyInjection.Executed);
        Assert.Empty(window.Executed);
        Assert.Empty(input.Executed);
        Assert.Empty(timers.Executed);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Timer_commands_go_to_timer_port()
    {
        var (router, _, _, _, _, timers, _, _) = CreateRouter();
        var schedule = new ScheduleTimer(13, 42, "netflix", new DateTimeOffset(2026, 10, 22, 12, 0, 30, TimeSpan.Zero));
        var cancel = new CancelTimer(14, 42);

        router.Dispatch([schedule, cancel]);

        Assert.Equal<TimerCommand>([schedule, cancel], timers.Executed);
    }

    [Fact]
    public void Start_app_for_unknown_app_logs_warn_without_throwing()
    {
        var (router, hosts, _, _, _, _, log, _) = CreateRouter();

        router.Dispatch([new StartApp(8, "nope")]);

        Assert.All(hosts.Values, host => Assert.Empty(host.Started));
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandForUnknownApp", entry.Msg);
        Assert.Equal(8L, entry.Data!["cmdId"]);
        Assert.Equal("nope", entry.Data["appId"]);
    }

    [Fact]
    public void Start_app_for_known_app_without_host_logs_warn_without_throwing()
    {
        var log = new RecordingLog();
        var web = new FakeHost();
        var router = new CommandRouter(
            new Dictionary<AppType, IAppHostPort> { [AppType.Web] = web },
            new FakeWindowManager(),
            new FakeAudioRouter(),
            new FakeInputRouting(),
            new FakeKeyInjection(),
            new FakeTimerPort(),
            new FakeOskPort(),
            log);
        router.Dispatch([Registry(new Dictionary<string, AppType> { ["netflix"] = AppType.Web, ["plex"] = AppType.Native })]);

        router.Dispatch([new StartApp(9, "plex")]);

        Assert.Empty(web.Started);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandWithoutPort", entry.Msg);
        Assert.Equal(9L, entry.Data!["cmdId"]);
        Assert.Equal("plex", entry.Data["appId"]);
        Assert.Equal(AppType.Native, entry.Data["appType"]);
    }

    [Fact]
    public void Stop_app_for_unknown_app_logs_warn_without_throwing()
    {
        var (router, hosts, _, _, _, _, log, _) = CreateRouter();

        router.Dispatch([new StopApp(11, "nope")]);

        Assert.All(hosts.Values, host => Assert.Empty(host.Stopped));
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandForUnknownApp", entry.Msg);
        Assert.Equal(11L, entry.Data!["cmdId"]);
        Assert.Equal("nope", entry.Data["appId"]);
    }

    [Fact]
    public void Stop_app_for_known_app_without_host_logs_warn_without_throwing()
    {
        var log = new RecordingLog();
        var web = new FakeHost();
        var router = new CommandRouter(
            new Dictionary<AppType, IAppHostPort> { [AppType.Web] = web },
            new FakeWindowManager(),
            new FakeAudioRouter(),
            new FakeInputRouting(),
            new FakeKeyInjection(),
            new FakeTimerPort(),
            new FakeOskPort(),
            log);
        router.Dispatch([Registry(new Dictionary<string, AppType> { ["netflix"] = AppType.Web, ["plex"] = AppType.Native })]);

        router.Dispatch([new StopApp(12, "plex")]);

        Assert.Empty(web.Stopped);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandWithoutPort", entry.Msg);
        Assert.Equal(12L, entry.Data!["cmdId"]);
        Assert.Equal("plex", entry.Data["appId"]);
        Assert.Equal(AppType.Native, entry.Data["appType"]);
    }

    [Fact]
    public void Osk_commands_go_to_the_osk_port_in_order_and_to_no_other_port()
    {
        var osk = new FakeOskPort();
        var (router, hosts, window, input, keyInjection, timers, log, audio) = CreateRouter(osk);
        var action = new Contracts.Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 5);
        Command[] commands = [new ShowOsk(1, OskTarget.Web("netflix"), 1), new SendOskAction(2, 1, action), new FocusOskDone(3, 1), new SetLanguage(5, SettingsLanguage.En), new HideOsk(4, 1)];

        router.Dispatch(commands);

        Assert.Equal(commands, osk.Executed);
        Assert.All(hosts.Values, host => Assert.Empty(host.Started));
        Assert.Empty(window.Executed);
        Assert.Empty(input.Executed);
        Assert.Empty(input.Managed);
        Assert.Empty(keyInjection.Executed);
        Assert.Empty(timers.Executed);
        Assert.Empty(audio.Executed);
        Assert.Empty(log.Entries);
    }

    // The window thread is busy (it has queued work and has not run it); the router sends [HideOsk, ShowShell] from one step (ticket 8.8, DW-231).
    [Fact]
    public void Hide_osk_reaches_the_window_manager_before_show_shell_while_the_window_thread_has_not_run()
    {
        var window = new FakeWindowManager();
        var sink = new IdleTextSink();
        var scheduled = new Queue<global::System.Action>();
        var oskLog = new RecordingLog();
        var osk = new WindowOskPort(new IdleSurface(), window, sink, sink, _ => { }, () => 0, scheduled.Enqueue, oskLog);
        var (router, _, _, _, _, _, _, _) = CreateRouter(osk, window);
        osk.Show(new ShowOsk(1, OskTarget.Web("netflix"), 1));
        while (scheduled.TryDequeue(out var work))
        {
            work();
        }

        window.Order.Clear();
        var action = new Contracts.Action(ActionKind.Ok, ActionPhase.Press, ActionSource.Remote, 0);
        osk.Deliver(new SendOskAction(2, 1, action));
        router.Dispatch([new HideOsk(3, 1), new ShowShell(4)]);

        Assert.Equal(["osk:hide:1", "window:ShowShell"], window.Order);
        Assert.Single(scheduled);

        // The window thread then takes the Action of the closed show: nothing is typed and the WindowManager hears nothing more.
        while (scheduled.TryDequeue(out var work))
        {
            work();
        }

        Assert.Equal(["osk:hide:1", "window:ShowShell"], window.Order);
        Assert.Empty(sink.Typed);
        Assert.Contains(oskLog.Entries, entry => entry.Msg == "oskActionDropped");
    }

    [Fact]
    public void Hide_osk_of_a_show_the_window_thread_has_not_taken_yet_still_goes_before_show_shell_and_the_show_never_reaches_the_window_manager()
    {
        var window = new FakeWindowManager();
        var sink = new IdleTextSink();
        var scheduled = new Queue<global::System.Action>();
        var osk = new WindowOskPort(new IdleSurface(), window, sink, sink, _ => { }, () => 0, scheduled.Enqueue, new RecordingLog());
        var (router, _, _, _, _, _, _, _) = CreateRouter(osk, window);

        router.Dispatch([new ShowOsk(1, OskTarget.Web("netflix"), 1), new HideOsk(2, 1), new ShowShell(3)]);
        while (scheduled.TryDequeue(out var work))
        {
            work();
        }

        Assert.Equal(["osk:hide:1", "window:ShowShell"], window.Order);
    }

    [Fact]
    public void Command_without_port_logs_warn_without_throwing()
    {
        var (router, hosts, window, input, _, _, log, _) = CreateRouter();

        var exception = Record.Exception(() => router.Dispatch([new UnknownCommand(10)]));

        Assert.Null(exception);
        Assert.All(hosts.Values, host => Assert.Empty(host.Started));
        Assert.Empty(window.Executed);
        Assert.Empty(input.Executed);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("commandWithoutPort", entry.Msg);
        Assert.Equal(10L, entry.Data!["cmdId"]);
        Assert.Equal(nameof(UnknownCommand), entry.Data["type"]);
    }

    private static (CommandRouter Router, Dictionary<AppType, FakeHost> Hosts, FakeWindowManager Window, FakeInputRouting Input, FakeKeyInjection KeyInjection, FakeTimerPort Timers, RecordingLog Log, FakeAudioRouter Audio) CreateRouter(IOskPort? osk = null, FakeWindowManager? windowManager = null, IUpdatePort? update = null, IUpdaterPort? updater = null, IPreferencesPort? preferences = null, IAutostartPort? autostart = null, IAvailabilityPort? availability = null, IProgramListPort? programs = null, IConfigRecoveryPort? configRecovery = null)
    {
        var hosts = new Dictionary<AppType, FakeHost>
        {
            [AppType.Web] = new FakeHost(),
            [AppType.Moonlight] = new FakeHost(),
            [AppType.Native] = new FakeHost(),
            [AppType.Website] = new FakeHost(),
        };
        var window = windowManager ?? new FakeWindowManager();
        var audio = new FakeAudioRouter();
        var input = new FakeInputRouting();
        var keyInjection = new FakeKeyInjection();
        var timers = new FakeTimerPort();
        var log = new RecordingLog();
        var router = new CommandRouter(
            hosts.ToDictionary(entry => entry.Key, entry => (IAppHostPort)entry.Value),
            window,
            audio,
            input,
            keyInjection,
            timers,
            osk ?? new FakeOskPort(),
            log,
            update,
            updater,
            preferences,
            autostart,
            availability: availability,
            programs: programs,
            configRecovery: configRecovery);
        router.Dispatch([Registry(new Dictionary<string, AppType>
        {
            ["netflix"] = AppType.Web,
            ["moonlight-pc"] = AppType.Moonlight,
            ["plex"] = AppType.Native,
            ["site-0a1b2c3d"] = AppType.Website,
        })]);
        return (router, hosts, window, input, keyInjection, timers, log, audio);
    }

    // AD-25: the router knows the apps only from the registry, and each host gets the registry once.
    [Fact]
    public void The_registry_goes_once_to_each_host_and_an_app_outside_it_gives_app_not_registered()
    {
        var web = new FakeHost();
        var posted = new List<IOrchestratorMessage>();
        var log = new RecordingLog();
        var router = new CommandRouter(
            new Dictionary<AppType, IAppHostPort> { [AppType.Web] = web, [AppType.Website] = web },
            new FakeWindowManager(),
            new FakeAudioRouter(),
            new FakeInputRouting(),
            new FakeKeyInjection(),
            new FakeTimerPort(),
            new FakeOskPort(),
            log,
            post: posted.Add);
        var registry = Registry(new Dictionary<string, AppType> { ["netflix"] = AppType.Web });

        router.Dispatch([registry, new StartApp(1, "site-0a1b2c3d")]);

        Assert.Equal([registry], web.Registries);
        Assert.Empty(web.Started);
        Assert.Equal([new CommandFailed(1, ErrorCode.AppNotRegistered)], posted);
        var warn = Assert.Single(log.Entries);
        Assert.Equal(("commandForUnknownApp", "site-0a1b2c3d"), (warn.Msg, warn.Data!["appId"]));

        router.Dispatch([Registry(new Dictionary<string, AppType> { ["site-0a1b2c3d"] = AppType.Website }), new StartApp(2, "site-0a1b2c3d")]);

        Assert.Equal([new StartApp(2, "site-0a1b2c3d")], web.Started);
    }

    [Fact]
    public void An_apply_update_goes_to_the_update_port()
    {
        var update = new FakeUpdatePort();
        var (router, _, _, _, _, _, log, _) = CreateRouter(update: update);

        router.Dispatch([new ApplyUpdate(7, @"C:\i\1.0.1")]);

        Assert.Equal([new ApplyUpdate(7, @"C:\i\1.0.1")], update.Applied);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void An_apply_update_without_an_update_port_is_a_warning_not_an_exception()
    {
        var (router, _, _, _, _, _, log, _) = CreateRouter();

        router.Dispatch([new ApplyUpdate(7, @"C:\i\1.0.1")]);

        var entry = Assert.Single(log.Entries);
        Assert.Equal("commandWithoutPort", entry.Msg);
        Assert.Equal("ApplyUpdate", entry.Data!["type"]);
    }

    [Fact]
    public void Check_and_download_go_to_the_updater_port()
    {
        var updater = new FakeUpdaterPort();
        var (router, _, _, _, _, _, log, _) = CreateRouter(updater: updater);

        router.Dispatch([new CheckForUpdate(0), new DownloadUpdate(8, "0.0.1")]);

        Assert.Equal([new CheckForUpdate(0)], updater.Checked);
        Assert.Equal([new DownloadUpdate(8, "0.0.1")], updater.Downloaded);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void Check_and_download_without_an_updater_port_are_warnings_not_exceptions()
    {
        var (router, _, _, _, _, _, log, _) = CreateRouter();

        router.Dispatch([new CheckForUpdate(0), new DownloadUpdate(8, "0.0.1")]);

        Assert.Equal(["CheckForUpdate", "DownloadUpdate"], log.Entries.Select(entry => (string)entry.Data!["type"]!).ToArray());
        Assert.All(log.Entries, entry => Assert.Equal("commandWithoutPort", entry.Msg));
    }

    [Fact]
    public void A_preference_change_goes_to_the_preferences_port_and_without_it_is_a_warning()
    {
        var preferences = new FakePreferencesPort();
        var change = new ApplyPreferenceChange(9, new MediaStation.Core.Config.InitializePreferences(MediaStation.Core.Config.Preferences.NewInstall));

        CreateRouter(preferences: preferences).Router.Dispatch([change]);
        var bare = CreateRouter();
        bare.Router.Dispatch([change]);

        Assert.Equal([change], preferences.Applied);
        Assert.Equal("commandWithoutPort", Assert.Single(bare.Log.Entries).Msg);
    }

    [Fact]
    public void The_config_recovery_commands_go_to_their_port_and_without_it_are_warnings()
    {
        var recovery = new FakeConfigRecoveryPort();
        Command[] commands = [new RepairConfig(1, ConfigRecoveryAction.StartOver), new RequestRestart(2)];

        var wired = CreateRouter(configRecovery: recovery);
        wired.Router.Dispatch(commands);
        var bare = CreateRouter();
        bare.Router.Dispatch(commands);

        Assert.Equal(commands, recovery.Executed);
        Assert.Empty(wired.Log.Entries);
        Assert.Equal(["commandWithoutPort", "commandWithoutPort"], bare.Log.Messages());
    }

    [Fact]
    public void The_autostart_commands_go_to_the_autostart_port_and_without_it_are_warnings()
    {
        var autostart = new FakeAutostartPort();
        Command[] commands = [new ReadAutostart(1), new SetAutostart(2, false)];

        var wired = CreateRouter(autostart: autostart);
        wired.Router.Dispatch(commands);
        var bare = CreateRouter();
        bare.Router.Dispatch(commands);

        Assert.Equal(commands, autostart.Executed);
        Assert.Empty(wired.Log.Entries);
        Assert.Equal(["ReadAutostart", "SetAutostart"], bare.Log.Entries.Select(entry => (string)entry.Data!["type"]!).ToArray());
        Assert.All(bare.Log.Entries, entry => Assert.Equal("commandWithoutPort", entry.Msg));
    }

    [Fact]
    public void The_availability_check_and_the_registry_go_to_the_availability_port()
    {
        var availability = new FakeAvailabilityPort();
        var wired = CreateRouter(availability: availability);
        var bare = CreateRouter();

        wired.Router.Dispatch([new CheckAvailability(3)]);
        bare.Router.Dispatch([new CheckAvailability(3)]);

        Assert.Single(availability.Registries);
        Assert.Equal([new CheckAvailability(3)], availability.Checks);
        Assert.Empty(wired.Log.Entries);
        Assert.Equal("commandWithoutPort", Assert.Single(bare.Log.Entries).Msg);
    }

    [Fact]
    public void The_read_of_the_programs_goes_to_the_program_list_port()
    {
        var programs = new FakeProgramListPort();
        var wired = CreateRouter(programs: programs);
        var bare = CreateRouter();

        wired.Router.Dispatch([new ReadPrograms(4)]);
        bare.Router.Dispatch([new ReadPrograms(4)]);

        Assert.Equal([new ReadPrograms(4)], programs.Reads);
        Assert.Empty(wired.Log.Entries);
        Assert.Equal("commandWithoutPort", Assert.Single(bare.Log.Entries).Msg);
    }

    private sealed class FakeProgramListPort : IProgramListPort
    {
        public List<ReadPrograms> Reads { get; } = [];

        public void Read(ReadPrograms command) => Reads.Add(command);
    }

    // AD-29: the two commands of the catalog have no app, so they go to the port also with an empty registry.
    [Fact]
    public void The_moonlight_commands_go_to_the_catalog_and_without_it_are_warnings()
    {
        var catalog = new FakeMoonlightCatalog();
        var log = new RecordingLog();
        CommandRouter Router(IMoonlightCatalog? moonlight) => new(
            new Dictionary<AppType, IAppHostPort>(),
            new FakeWindowManager(),
            new FakeAudioRouter(),
            new FakeInputRouting(),
            new FakeKeyInjection(),
            new FakeTimerPort(),
            new FakeOskPort(),
            log,
            moonlight: moonlight);
        var read = new ReadMoonlightStore(3);
        var ask = new AskMoonlightComputers(4, ["host-00000000-0000-4000-8000-000000000001"]);
        var games = new ReadMoonlightGames(5, "host-00000000-0000-4000-8000-000000000001");

        Router(catalog).Dispatch([read, ask, games]);

        Assert.Equal([games], catalog.GameReads);
        Assert.Equal([read], catalog.StoreReads);
        Assert.Same(ask, Assert.Single(catalog.Asked));
        Assert.Empty(log.Entries);

        Router(null).Dispatch([read, ask, games]);

        Assert.Equal(["ReadMoonlightStore", "AskMoonlightComputers", "ReadMoonlightGames"], log.Entries.Select(entry => (string)entry.Data!["type"]!).ToArray());
        Assert.All(log.Entries, entry => Assert.Equal("commandWithoutPort", entry.Msg));
    }

    // AD-29: the commands of the Moonlight program have no app, so they go to the port also with an empty registry.
    [Fact]
    public void The_program_commands_go_to_the_moonlight_program_port_and_without_it_are_warnings()
    {
        var port = new FakeMoonlightProgramPort();
        var log = new RecordingLog();
        CommandRouter Router(IMoonlightProgramPort? program) => new(
            new Dictionary<AppType, IAppHostPort>(),
            new FakeWindowManager(),
            new FakeAudioRouter(),
            new FakeInputRouting(),
            new FakeKeyInjection(),
            new FakeTimerPort(),
            new FakeOskPort(),
            log,
            moonlightProgram: program);
        var find = new FindMoonlightProgram(3);
        var inspect = new InspectMoonlightProgram(4) { Exe = @"C:\Test\Moonlight.exe" };
        var use = new UseMoonlightProgram(5);

        Router(port).Dispatch([find, inspect, use]);

        Assert.Equal<Command>([find, inspect, use], port.Commands);
        Assert.Empty(log.Entries);

        Router(null).Dispatch([find, inspect, use]);

        Assert.Equal(3, log.Entries.Count);
        Assert.All(log.Entries, entry => Assert.Equal("commandWithoutPort", entry.Msg));
    }

    private sealed class FakeMoonlightProgramPort : IMoonlightProgramPort
    {
        public List<Command> Commands { get; } = [];

        public void Find(FindMoonlightProgram command) => Commands.Add(command);

        public void Inspect(InspectMoonlightProgram command) => Commands.Add(command);

        public void Use(UseMoonlightProgram command) => Commands.Add(command);
    }

    private sealed class FakeMoonlightCatalog : IMoonlightCatalog
    {
        public List<ReadMoonlightStore> StoreReads { get; } = [];

        public List<AskMoonlightComputers> Asked { get; } = [];

        public void ReadStore(ReadMoonlightStore command) => StoreReads.Add(command);

        public void Ask(AskMoonlightComputers command) => Asked.Add(command);

        public List<ReadMoonlightGames> GameReads { get; } = [];

        public void ReadGames(ReadMoonlightGames command) => GameReads.Add(command);
    }

    private sealed class FakeAvailabilityPort : IAvailabilityPort
    {
        public List<SetAppRegistry> Registries { get; } = [];

        public List<CheckAvailability> Checks { get; } = [];

        public void SetRegistry(SetAppRegistry command) => Registries.Add(command);

        public void Check(CheckAvailability command) => Checks.Add(command);
    }

    private sealed class FakeConfigRecoveryPort : IConfigRecoveryPort
    {
        public List<Command> Executed { get; } = [];

        public void Repair(RepairConfig command) => Executed.Add(command);

        public void Restart(RequestRestart command) => Executed.Add(command);
    }

    private sealed class FakePreferencesPort : IPreferencesPort
    {
        public List<ApplyPreferenceChange> Applied { get; } = [];

        public void Apply(ApplyPreferenceChange command) => Applied.Add(command);
    }

    private sealed class FakeUpdaterPort : IUpdaterPort
    {
        public List<CheckForUpdate> Checked { get; } = [];

        public List<DownloadUpdate> Downloaded { get; } = [];

        public void Check(CheckForUpdate command) => Checked.Add(command);

        public void Download(DownloadUpdate command) => Downloaded.Add(command);
    }

    private sealed class FakeUpdatePort : IUpdatePort
    {
        public List<ApplyUpdate> Applied { get; } = [];

        public void Apply(ApplyUpdate command) => Applied.Add(command);
    }

    /// <summary>The registry of one entry per id, of the type that the map gives; the router learns its apps only from it (AD-25).</summary>
    private static SetAppRegistry Registry(Dictionary<string, AppType> types) => new(0)
    {
        Entries = [.. types.Select(static app => Entry(app.Key, app.Value))],
    };

    private static AppEntry Entry(string id, AppType type) => type switch
    {
        AppType.Web => new WebApp(id, AppCategory.Video, id, "icon.png", "netflix", BrowserKind.Edge, 9222),
        AppType.Moonlight => new MoonlightApp(id, AppCategory.Game, id, "icon.png"),
        AppType.Native => new NativeApp(id, AppCategory.Video, id, "icon.png", "app.exe"),
        _ => new WebsiteApp(id, AppCategory.Video, id, "https://example.com"),
    };

    private sealed record UnknownCommand(long CmdId) : Command(CmdId);

    private sealed class FakeHost : IAppHostPort
    {
        public List<StartApp> Started { get; } = [];

        public List<StopApp> Stopped { get; } = [];

        public List<ProbeExisting> Probed { get; } = [];

        public List<RenewSession> Renewed { get; } = [];

        public List<SendPageAction> Sent { get; } = [];

        public List<SendPageBack> Backs { get; } = [];

        public List<NavigateBack> Navigations { get; } = [];

        public List<SendPagePause> Pauses { get; } = [];

        public List<SendPagePrepareClose> PrepareCloses { get; } = [];

        public List<SendPageOsk> Osks { get; } = [];

        public List<SetAppRegistry> Registries { get; } = [];

        public void SetRegistry(SetAppRegistry command) => Registries.Add(command);

        public void Start(StartApp command) => Started.Add(command);

        public void Stop(StopApp command) => Stopped.Add(command);

        public List<QuitGame> Quits { get; } = [];

        public void QuitGame(QuitGame command) => Quits.Add(command);

        public void Probe(ProbeExisting command) => Probed.Add(command);

        public void Renew(RenewSession command) => Renewed.Add(command);

        public void SendAction(SendPageAction command) => Sent.Add(command);

        public void SendBack(SendPageBack command) => Backs.Add(command);

        public void NavigateBack(NavigateBack command) => Navigations.Add(command);

        public void SendPause(SendPagePause command) => Pauses.Add(command);

        public void SendPrepareClose(SendPagePrepareClose command) => PrepareCloses.Add(command);

        public void SendOsk(SendPageOsk command) => Osks.Add(command);
    }

    /// <summary>The WindowManager and its keyboard visibility in one FIFO, as the real one has them (ticket 8.8, DW-231): <see cref="Order"/> is what it would execute.</summary>
    private sealed class FakeWindowManager : IWindowManagerPort, IOskWindowVisibility
    {
        public List<WindowCommand> Executed { get; } = [];

        public List<string> Order { get; } = [];

        public event global::System.Action<long>? OskShowFailed
        {
            add { }
            remove { }
        }

        public void Execute(WindowCommand command)
        {
            Executed.Add(command);
            Order.Add("window:" + command.GetType().Name);
        }

        public void ShowOsk(long hwnd, long showId) => Order.Add("osk:show:" + showId);

        public void HideOsk(long hwnd, long showId) => Order.Add("osk:hide:" + showId);
    }

    private sealed class IdleSurface : IOskSurface
    {
        public long Hwnd => 0x7777;

        public void Reposition()
        {
        }

        public void Present(OskView view)
        {
        }

        public string? LoadedFontFamily() => null;

        public string? LoadedBodyFontFamily() => null;

        public event global::System.Action<OskPointerEvent>? Pointer
        {
            add { }
            remove { }
        }
    }

    private sealed class IdleTextSink : IWebTextSink, IForegroundTextSink
    {
        public List<string> Typed { get; } = [];

        public void InsertText(string appId, string text) => Typed.Add(text);

        public void DeleteBackward(string appId) => Typed.Add("<delete>");

        public void TypeText(long hwnd, string text) => Typed.Add(text);

        public void EraseBackward(long hwnd) => Typed.Add("<erase>");
    }

    private sealed class FakeAudioRouter : IAudioRouterPort
    {
        public List<AudioCommand> Executed { get; } = [];

        public void Execute(AudioCommand command) => Executed.Add(command);
    }

    private sealed class FakeInputRouting : IInputRoutingPort
    {
        public List<SetInputRouting> Executed { get; } = [];

        public List<SetManagedWindows> Managed { get; } = [];

        public List<SetInputMap> Maps { get; } = [];

        public void Execute(SetInputMap command) => Maps.Add(command);

        public void Execute(SetInputRouting command) => Executed.Add(command);

        public void Execute(SetManagedWindows command) => Managed.Add(command);
    }

    private sealed class FakeKeyInjection : IKeyInjectionPort
    {
        public List<SendKey> Executed { get; } = [];

        public void Execute(SendKey command) => Executed.Add(command);
    }

    private sealed class FakeOskPort : IOskPort
    {
        public List<Command> Executed { get; } = [];

        public void Show(ShowOsk command) => Executed.Add(command);

        public void Hide(HideOsk command) => Executed.Add(command);

        public void SetTarget(SetOskTarget command) => Executed.Add(command);

        public void Deliver(SendOskAction command) => Executed.Add(command);

        public void FocusDone(FocusOskDone command) => Executed.Add(command);

        public void SetLanguage(SetLanguage command) => Executed.Add(command);
    }

    private sealed class FakeAutostartPort : IAutostartPort
    {
        public List<Command> Executed { get; } = [];

        public void Read(ReadAutostart command) => Executed.Add(command);

        public void Set(SetAutostart command) => Executed.Add(command);
    }

    private sealed class FakeTimerPort : ITimerPort
    {
        public List<TimerCommand> Executed { get; } = [];

        public void Execute(TimerCommand command) => Executed.Add(command);
    }
}
