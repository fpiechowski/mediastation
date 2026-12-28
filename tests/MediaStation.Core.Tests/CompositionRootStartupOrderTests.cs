namespace MediaStation.Core.Tests;

/// <summary>
/// Strażnik kolejności startu (DW-60). Composition root tworzy WPF i Win32, więc nie jest wykonywalny w teście, a
/// zgubiony raport startowy wraca, gdy adapter znów powstanie przed pętlą albo dostanie leniwy delegat.
/// </summary>
public class CompositionRootStartupOrderTests
{
    [Fact]
    public void The_loop_exists_before_the_window_manager_starts_reporting()
    {
        var source = ReadCompositionRoot();

        var loop = source.IndexOf("new OrchestratorLoop(", StringComparison.Ordinal);
        var windowManager = source.IndexOf("new Win32WindowManagerPort(", StringComparison.Ordinal);

        Assert.True(loop >= 0, "brak new OrchestratorLoop(");
        Assert.True(windowManager >= 0, "brak new Win32WindowManagerPort(");
        Assert.True(loop < windowManager, "pętla musi powstać przed WindowManagerem");
    }

    /// <summary>
    /// Ticket 11.13 (AD-17): the Updater is built only from the endpoint that <c>UpdaterSetup.Resolve</c> approved (the gate: an installed, non-dev build with a valid
    /// override), receives the loop's <c>Post</c>, goes into the router as its last argument and is disposed at exit; the Orchestrator learns the same fact as
    /// <c>updateChecks</c>. The root is not executable in a test, so this pins the wiring.
    /// </summary>
    [Fact]
    public void The_updater_is_built_only_from_the_approved_endpoint_and_wired_to_the_loop_the_router_and_the_exit()
    {
        var source = ReadCompositionRoot();

        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, @"UpdaterSetup\.Resolve\("));
        Assert.Matches(@"UpdaterSetup\.Resolve\(\s+_install,\s+ShellOrigin\.IsDevServer,\s+config\.Settings\.Update\.Repo,\s+Environment\.GetEnvironmentVariable\(UpdateEndpoint\.OverrideVariable\),\s+log\)", source);
        Assert.Contains("if (updateEndpoint is not null && _install is not null)", source, StringComparison.Ordinal);
        Assert.Matches(@"new Updater\(\s+updateEndpoint,\s+_install\.CurrentVersion,\s+_install\.InstallRoot,\s+Paths\.Staging,\s+new RejectedVersionsFile\(Paths\.RejectedVersions\)\.Read,\s+transport,\s+loop\.Post,\s+log,\s+channel: config\.Settings\.Update\.Channel\)", source);
        Assert.Matches(@"log\),\s+updater,\s+preferences,\s+autostart,\s+loop\.Post,\s+availability,\s+programList,\s+moonlightCatalog,\s+recovery is null", source);
        Assert.Contains("updater.Dispose();", source, StringComparison.Ordinal);

        var gate = source.IndexOf("UpdaterSetup.Resolve(", StringComparison.Ordinal);
        var loop = source.IndexOf("new OrchestratorLoop(", StringComparison.Ordinal);
        var created = source.IndexOf("new Updater(", StringComparison.Ordinal);
        var router = source.IndexOf("router = new CommandRouter(", StringComparison.Ordinal);
        Assert.True(gate >= 0 && gate < loop, "the gate is decided before the Orchestrator is built");
        Assert.True(loop < created && created < router, "the Updater comes after the loop (it posts to it) and before the router that takes it");
    }

    /// <summary>
    /// AD-26, AD-27: the loop gets the ways of the settings screens and of the text field to the Shell, and the keyboard port gets the field
    /// as its sink. The parameters are optional, so a compiler does not see a lost one.
    /// </summary>
    [Fact]
    public void The_loop_publishes_the_settings_and_their_results_through_the_bridge()
    {
        var source = ReadCompositionRoot();

        Assert.Matches(@"bridge\.PublishAction,\s+log,\s+bridge\.PublishSettings,\s+bridge\.PublishSettingResult,\s+bridge\.PublishText,\s+bridge\.PublishPrograms,\s+bridge\.PublishMoonlight,\s+bridge\.PublishGameResult,\s+bridge\.PublishLearning\);", source);
        Assert.Matches(@"new WindowOskPort\([^;]*shellSink: bridge", source);
    }

    /// <summary>
    /// Ticket 6.2 (AD-32): the setup modes end before the data root, the log and the mutex of the start, so <c>--register</c> repairs a bad
    /// <c>install.json</c>. The listener of the shutdown event starts with the app, after the <c>stop</c> entry is registered.
    /// </summary>
    [Fact]
    public void The_setup_modes_end_before_the_data_root_and_the_app_listens_for_shutdown()
    {
        var source = ReadCompositionRoot();

        var setup = source.IndexOf("SetupMode.Run(setup, AppContext.BaseDirectory, AppVersion(), ResolveDataRoot)", StringComparison.Ordinal);
        var dataRoot = source.IndexOf("var resolution = ResolveDataRoot();", StringComparison.Ordinal);
        var startRun = source.IndexOf("StartRun(app, log, time);", StringComparison.Ordinal);
        var listener = source.IndexOf("new ShutdownListener(", StringComparison.Ordinal);

        Assert.True(setup >= 0 && setup < dataRoot, "the setup modes come before the data root of the start");
        Assert.True(startRun >= 0 && listener > startRun, "only the app listens for the shutdown event");
        Assert.Matches(@"new ShutdownListener\(\s+InstallDefaults\.ShutdownEventName,\s+\(\) => app\.Dispatcher\.BeginInvoke\(\(\) => app\.Shutdown\(\(int\)ExitCode\.Ok\)\),", source);
        Assert.Matches(@"_install is \{ \} installed && supervisorPid is not null \? \(\) => SetupMode\.RefreshInstallEntry\(installed, log\) : null\);", source);
    }

    [Fact]
    public void The_window_manager_posts_directly_to_the_loop()
    {
        Assert.Contains("new Win32WindowManagerPort(log, loop.Post)", ReadCompositionRoot(), StringComparison.Ordinal);
    }

    [Fact]
    public void Only_the_shell_bridge_reads_the_loop_lazily()
    {
        var source = ReadCompositionRoot();

        var first = source.IndexOf("postsTo?.Post", StringComparison.Ordinal);

        Assert.True(first >= 0, "brak leniwego delegata ShellBridge");
        Assert.Equal(-1, source.IndexOf("postsTo?.Post", first + 1, StringComparison.Ordinal));
    }

    [Fact]
    public void The_router_is_assigned_before_the_loop_starts()
    {
        var source = ReadCompositionRoot();

        // Dispatch czyta router przez `router!`, a null przy pierwszym komunikacie gubi pierwszy snapshot.
        var router = source.IndexOf("router = new CommandRouter(", StringComparison.Ordinal);

        // Ze średnikiem, bo komentarz nad pętlą też wspomina to wywołanie.
        var start = source.IndexOf("loop.Start();", StringComparison.Ordinal);

        Assert.True(router >= 0, "brak router = new CommandRouter(");
        Assert.True(start >= 0, "brak loop.Start();");
        Assert.True(router < start, "router musi być przypisany przed loop.Start()");
    }

    /// <summary>
    /// Ticket 8.4 (DW-226), reshaped by 11.16 (DW-235): the keyboard window is built, gets its handle and its one <c>Show()</c> inside the guard
    /// (<c>OskWindowStartup.Create</c>), and the handle is in the lookup, only when the window exists, before the Orchestrator can take its first step.
    /// </summary>
    [Fact]
    public void The_osk_window_handle_is_known_before_the_loop_exists()
    {
        var source = ReadCompositionRoot();

        var guard = source.IndexOf("OskWindowStartup.Create(", StringComparison.Ordinal);
        var window = source.IndexOf("new OskWindow(", StringComparison.Ordinal);
        var handle = source.IndexOf("created.CreateHandle()", StringComparison.Ordinal);
        var show = source.IndexOf("created.Show();", StringComparison.Ordinal);
        var known = source.IndexOf("foregroundLookup.SetOskHwnd(", StringComparison.Ordinal);
        var orchestrator = source.IndexOf("HostSelection.CreateOrchestrator(", StringComparison.Ordinal);

        Assert.True(guard >= 0 && window > guard, "okno OSK powstaje w osłonie");
        Assert.True(handle > window, "okno OSK powstaje, potem dostaje uchwyt");
        Assert.True(show > handle, "jedyny Show() po uchwycie, w osłonie");
        Assert.True(known > show, "uchwyt trafia do lookupu po osłonie, gdy okno istnieje");
        Assert.True(orchestrator > known, "Orchestrator dostaje lookup z uchwytem okna");
        Assert.Matches(@"if \(oskWindow is not null\)\s+\{\s+foregroundLookup\.SetOskHwnd\(oskHwnd\);", source);
        Assert.Matches(@"if \(oskWindow is not null\)\s+\{\s+windowManager\.HideOsk\(oskHwnd, 0\);", source);
        Assert.Contains("created => created.Close(),", source, StringComparison.Ordinal);

        // The window finds the monitor of the shell window, not of itself or of handle 0 (DW-236): without the seam it falls back to the primary screen with no entry.
        Assert.Contains("ShellMonitor = () => Win32MonitorLookup.MonitorOf(shellHwnd)", source, StringComparison.Ordinal);
    }

    /// <summary>
    /// Ticket 10.3 (DW-282): the Orchestrator comes from the one factory whose hosted set is the host map's, the Moonlight host is the production one, and nothing
    /// reads the dev harness variable. The behaviour of the factory is tested in <c>HostSelectionTests</c>; this only pins that the root calls it.
    /// </summary>
    [Fact]
    public void The_orchestrator_comes_from_the_host_selection_factory_and_moonlight_gets_its_production_host()
    {
        var source = ReadCompositionRoot();

        // Ticket 2.2: `--smoke` has no Orchestrator, so its web host gets the registry in the factory.
        Assert.Matches(@"var host = CreateWebHost\(log, config, time, post\);\s+host\.SetRegistry\(new SetAppRegistry\(0\) \{ Entries = config\.Apps\.Apps \}\);\s+return host;", source);

        // Ticket 2.2: the manifests of the built-in services reach the Orchestrator, for the question about a built-in tile.
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, @"HostSelection\.CreateOrchestrator\(\s*config,\s*time,\s*foregroundLookup,\s*updateEndpoint is not null,\s*result\.Errors,\s*WindowsClockFormat\.Current\(\),\s*HostSelection\.ReadServiceManifests\("));
        Assert.DoesNotContain("new CoreOrchestrator(", source, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateHarnessHost", source, StringComparison.Ordinal);
        Assert.DoesNotContain("DEV_HARNESS", source, StringComparison.Ordinal);
        // The configured client path reaches the host: a seam that read `() => null` would pass every unit test and ignore `moonlightExe`.
        // Ticket 3.8: the path is the one that the Orchestrator gave to the Moonlight program port, and without it the configured one.
        Assert.Contains("Func<string?> moonlightExe = () => moonlightProgram.Effective ?? config.Preferences.MoonlightProgram ?? config.Settings.MoonlightExe;", source, StringComparison.Ordinal);
        // Ticket 10.4: the window wait follows `startingTimeout`; a constant or another setting would pass every unit test and bring back TimerElapsed on a short deadline.
        Assert.Contains("MoonlightCli.WindowTimeout(config.Settings.StartingTimeout)", source, StringComparison.Ordinal);
        // Ticket 11.20 (F2): the native host takes the same limit; a constant would bring back the fixed 20 s and TimerElapsed after a restart.
        Assert.Contains("HostWindow.Timeout(config.Settings.StartingTimeout)", source, StringComparison.Ordinal);
        // Ticket 3.5 (DW-385): each process host gets the Stopping deadline, right after its window limit; a constant would let a stop lose to a short one.
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(
            source,
            @"(MoonlightCli\.WindowTimeout|HostWindow\.Timeout)\(config\.Settings\.StartingTimeout\),\s+TimeSpan\.FromSeconds\(config\.Settings\.StoppingTimeout\)"));
        Assert.Matches(@"BuildHosts<IAppHostPort>\(\s+\(\) => CreateWebHost\(log, config, time, loop\.Post\),\s+\(\) => CreateMoonlightHost\(log, config, time, loop\.Post, moonlightExe\),\s+\(\) => CreateNativeHost\(log, config, time, loop\.Post, moonlightExe\),\s+\(\) => new MissingHostPort", source);
    }

    /// <summary>
    /// Ticket 1.4 (E01-REQ-15): a config error does not stop the start. The run goes on with the config of the error screen, and only the Updater and the
    /// <c>--apply-version</c> watcher stay off: the built-in settings would name the built-in repository.
    /// </summary>
    [Fact]
    public void A_config_error_keeps_the_loop_and_the_input_and_leaves_the_updates_off()
    {
        var source = ReadCompositionRoot();

        Assert.Contains("var config = result.Config ?? BuiltInConfig.ErrorScreen;", source, StringComparison.Ordinal);
        Assert.Matches(@"var updateEndpoint = configError\s+\? null\s+: UpdaterSetup\.Resolve\(", source);
        Assert.Contains("if (!configError && _install is not null && supervisorPid is not null)", source, StringComparison.Ordinal);

        // Between the choice of the config and the start of the input there is no way out, and the only condition on a config error is the watcher.
        var choice = source.IndexOf("var configError = result.Config is null;", StringComparison.Ordinal);
        var input = source.IndexOf("inputHub.Start();", StringComparison.Ordinal);
        Assert.True(choice >= 0 && input > choice, "the choice of the config comes before the start of the input");
        var span = source[choice..input];
        Assert.DoesNotContain("return;", span, StringComparison.Ordinal);
        Assert.Contains("loop.Start();", span, StringComparison.Ordinal);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(span, @"if \(!?configError"));
        Assert.Equal(0, System.Text.RegularExpressions.Regex.Count(span, @"if \(result\.Config"));
    }

    /// <summary>The keyboard port goes after the loop (it posts <c>OskCloseRequested</c> to it) and the window manager (visibility is its job), and the router gets the real one.</summary>
    [Fact]
    public void The_real_osk_port_replaces_the_log_adapter_and_comes_after_the_loop_and_the_window_manager()
    {
        var source = ReadCompositionRoot();

        var loop = source.IndexOf("new OrchestratorLoop(", StringComparison.Ordinal);
        var manager = source.IndexOf("windowManager.Start();", StringComparison.Ordinal);
        var hide = source.IndexOf("windowManager.HideOsk(oskHwnd, 0);", StringComparison.Ordinal);
        var port = source.IndexOf("new WindowOskPort(", StringComparison.Ordinal);
        var windowless = source.IndexOf("new WindowlessOskPort(loop.Post, log)", StringComparison.Ordinal);
        var router = source.IndexOf("router = new CommandRouter(", StringComparison.Ordinal);

        Assert.True(windowless > hide && windowless < router, "port bez okna (DW-235) tak samo po schowaniu okna i przed routerem");
        Assert.True(loop >= 0 && manager > loop, "WindowManager po pętli");
        Assert.True(hide > manager, "okno OSK jest chowane przez WindowManagera po jego starcie");
        Assert.True(port > hide && port < router, "port OSK po schowaniu okna, przed routerem");
        Assert.Contains("loop.Post,", source[port..router], StringComparison.Ordinal);
        Assert.Contains("            oskPort,", source[router..], StringComparison.Ordinal);
        Assert.DoesNotContain("LogOskPort", source, StringComparison.Ordinal);
        Assert.Matches(@"oskPort as IDisposable,\s+foregroundText,\s+inputQueue,\s+preferences,\s+regionSource,\s+autostart,\s+availability,\s+programList,\s+moonlightCatalog\)\.Dispose\(\);", source);
    }

    /// <summary>
    /// AD-24: the buttons of the config error screen work only with these four links. Each parameter is optional or a delegate, so a compiler does
    /// not see a lost or a wrong one.
    /// </summary>
    [Fact]
    public void The_config_error_screen_gets_the_probation_the_context_and_the_end_of_the_process()
    {
        var source = ReadCompositionRoot();

        Assert.Matches(@"ConfigRecoverySource\.Read\(ConfigDir, load, _install\?\.CurrentVersion, new ProbationFileStore\(Paths\.Probation\)\.Read, CultureInfo\.CurrentUICulture\.Name\)", source);
        Assert.Matches(@"ShellSnapshotFactory\.FromConfig\(result, rev: 0, recovery\?\.Context\.Snapshot\(restarting: false\)\);", source);
        Assert.Matches(@"HostSelection\.ReadServiceManifests\([^\r\n]*\),\s+recovery\?\.Context\),", source);
        Assert.Matches(@"new ConfigRecoveryExecutor\(\s+new ConfigRepair\(ConfigDir, time\),\s+recovery\.Plan,\s+recovery\.Copies,\s+loop\.Post,\s+code => app\.Dispatcher\.BeginInvoke\(\(\) => app\.Shutdown\(code\)\),\s+log\)", source);
    }

    /// <summary>
    /// Ticket 2.11: the adoption of a native program needs the real process list, the split of a command line and what belongs to somebody else. A test
    /// cannot run the root, and a wrong value here compiles and passes every host test, so this pins the four sources. Ticket 2.7 adds the three sources
    /// of a program of the Store.
    /// </summary>
    [Fact]
    public void The_native_host_gets_the_real_sources_of_its_adoption()
    {
        var source = ReadCompositionRoot();

        var host = source.IndexOf("new NativeAppHost(", StringComparison.Ordinal);
        Assert.True(host >= 0, "brak new NativeAppHost(");
        const string last = "pid => new Win32ProcessIdentity().TryGet(pid)?.Exe);";
        var end = source.IndexOf(last, host, StringComparison.Ordinal);
        Assert.True(end >= 0, "brak " + last);
        var span = source[host..(end + last.Length)];

        Assert.Matches(@"ProcessElevation\.Read,\s+StoreApps\.Activate,\s+StoreApps\.IsMissing,", span);
        Assert.Matches(@"Win32ProcessSnapshot\.ParentMap,\s+ProcessCommandLines\.All,", span);
        Assert.Matches(@"WindowsCommandLine\.Arguments,", span);
        Assert.Matches(
            @"new ForeignProcesses\(Paths\.Profiles, \(\) => moonlightExe\(\) \?\? MoonlightCli\.DefaultExecutable\(programFiles\), Environment\.ProcessId, DesktopShell\.ProcessId\),",
            span);
    }

    /// <summary>
    /// Ticket 2.5 (AD-31): the port of the availability check reads Edge and the program files as the hosts do, posts to the loop and goes into the router; the
    /// Orchestrator of production asks it (<c>HostSelectionTests</c>). The root is not executable in a test, so this pins the wiring.
    /// </summary>
    [Fact]
    public void The_availability_port_is_built_from_the_search_of_the_hosts_and_wired_to_the_router()
    {
        var source = ReadCompositionRoot();

        Assert.Matches(@"new AvailabilityPort\(\(\) => BrowserPlatform\.ResolveBrowser\(BrowserKind\.Edge\), NativeExe\.Find, loop\.Post, log, StoreApps\.IsMissing\);", source);
        var port = source.IndexOf("new AvailabilityPort(", StringComparison.Ordinal);
        var router = source.IndexOf("router = new CommandRouter(", StringComparison.Ordinal);
        Assert.True(port >= 0 && port < router, "the port is built before the router that takes it");
        Assert.Matches(@"CreateNativeHost\(log, config, time, loop\.Post, moonlightExe\)", source);
        Assert.Matches(@"NativeExe\.Find,\s+ProcessElevation\.Read,\s+StoreApps\.Activate,", source);
    }

    /// <summary>
    /// Ticket 8.16 (review): the hold settings of the port are optional (a port without them has no long click), so a dropped argument would compile and pass every
    /// unit test while the mouse hold shipped dead. The composition root must hand the port the thresholds of the loaded <c>input.json</c> (the ones InputHub gets)
    /// and the window as its timer.
    /// </summary>
    [Fact]
    public void The_osk_port_gets_the_thresholds_of_the_loaded_input_config_and_the_window_as_its_hold_timer()
    {
        var source = ReadCompositionRoot();

        var port = source.IndexOf("new WindowOskPort(", StringComparison.Ordinal);
        var router = source.IndexOf("router = new CommandRouter(", StringComparison.Ordinal);
        Assert.True(port >= 0 && router > port, "the port is built before the router");
        var span = source[port..router];

        // Named arguments: both thresholds are int, so only the names keep a reordered record from swapping them (review of 8.16).
        Assert.Matches(
            @"new OskHoldSettings\(\s*LongPressMs:\s*config\.Input\.Timing\.LongPressMs,\s*RepeatIntervalMs:\s*config\.Input\.Timing\.RepeatIntervalMs,\s*Timer:\s*oskWindow\)",
            span);
    }

    /// <summary>
    /// Tickets 8.7 and 10.9: the shared <c>SendInput</c> queue is built and started before the pump and the sink that queue on it, both get the same
    /// variable, the sink is built before the keyboard port that feeds it, and the port gets it and the window-owner lookup of DW-250.
    /// </summary>
    [Fact]
    public void The_input_queue_is_started_before_both_producers_and_given_to_them_and_the_sink_goes_to_the_osk_port()
    {
        var source = ReadCompositionRoot();

        var queue = source.IndexOf("new InputInjectionQueue(", StringComparison.Ordinal);
        var start = source.IndexOf("inputQueue.Start();", StringComparison.Ordinal);
        var pump = source.IndexOf("new KeyInjectionPump(", StringComparison.Ordinal);
        var sink = source.IndexOf("new ForegroundTextSink(", StringComparison.Ordinal);
        var port = source.IndexOf("new WindowOskPort(", StringComparison.Ordinal);
        var router = source.IndexOf("router = new CommandRouter(", StringComparison.Ordinal);

        Assert.True(queue >= 0 && start > queue, "the queue starts right after it is built");
        Assert.True(pump > start, "the pump comes after the started queue");
        Assert.True(sink > start, "the sink comes after the started queue");
        Assert.True(port > sink && port < router, "the port comes after the sink and before the router");
        Assert.Contains("new KeyInjectionPump(inputQueue, KeyInjector.TrySendKey, log)", source, StringComparison.Ordinal);
        Assert.Contains("new ForegroundTextSink(inputQueue, Win32ForegroundTarget.IsForeground, KeyInjector.TrySendUnicode, KeyInjector.TrySendKey, log)", source, StringComparison.Ordinal);
        Assert.Contains("foregroundText,", source[port..router], StringComparison.Ordinal);
        Assert.Contains("windowOwner: Win32ForegroundTarget.OwnerOf", source[port..router], StringComparison.Ordinal);

        // The GA_ROOT check of the port is optional in its constructor, so dropping this argument would switch DW-250 off with every other test green (ticket 11.7).
        Assert.Contains("isForeground: Win32ForegroundTarget.IsForeground", source[port..router], StringComparison.Ordinal);

        // Neither producer starts a thread of its own any more.
        Assert.DoesNotContain("foregroundText.Start();", source, StringComparison.Ordinal);
        Assert.DoesNotContain("keyInjection.Start();", source, StringComparison.Ordinal);
    }

    /// <summary>
    /// Ticket 8.13 (independent review): the action sink and the input trace read the same routing copy that the routing port applies, so in the <c>osk</c>
    /// mode they stay silent. A fresh copy would stay in <c>shell</c> for ever and every panel key would be logged again, with no unit test noticing.
    /// </summary>
    [Fact]
    public void The_action_sink_and_the_input_trace_read_the_routing_that_the_routing_port_applies()
    {
        var source = ReadCompositionRoot();

        const string Shared = "var routing = new InputRoutingState();";
        var routing = source.IndexOf(Shared, StringComparison.Ordinal);
        var port = source.IndexOf("new InputHubRoutingPort(routing, log, managedWindows, inputMap)", StringComparison.Ordinal);
        var sink = source.IndexOf("new OrchestratorActionSink(log, loop.Post, routing)", StringComparison.Ordinal);
        var trace = source.IndexOf("new TracingInputTarget(inputPolicy, log, routing)", StringComparison.Ordinal);
        var hub = source.IndexOf("inputHub = new InputHub(", StringComparison.Ordinal);

        Assert.True(routing >= 0, "no shared `var routing = new InputRoutingState();`");
        Assert.True(port > routing, "the routing port applies the shared routing");
        Assert.True(sink > port, "the action sink reads the shared routing");
        Assert.True(trace > sink, "the input trace reads the shared routing");
        Assert.True(hub > trace, "the hub comes after the trace");

        // No other routing copy between the shared one and the hub (the calibration mode builds its own, before it).
        var afterShared = routing + Shared.Length;
        Assert.Equal(-1, source.IndexOf("new InputRoutingState()", afterShared, hub - afterShared, StringComparison.Ordinal));
    }

    /// <summary>
    /// Ticket 4.1 (AD-28): the routing port swaps the learned buttons of the one map that the policy reads, so a learned button works at the next key. A
    /// second map would keep the old buttons for ever. The map starts from the saved buttons, also on the config error screen.
    /// </summary>
    [Fact]
    public void The_policy_reads_the_input_map_that_the_routing_port_applies()
    {
        var source = ReadCompositionRoot();

        const string Shared = "var inputMap = new InputMapState(config.Input, configError ? load.FileLearned : config.Preferences.Learned);";
        var map = source.IndexOf(Shared, StringComparison.Ordinal);
        var port = source.IndexOf("new InputHubRoutingPort(routing, log, managedWindows, inputMap)", StringComparison.Ordinal);
        var policy = source.IndexOf("new InputPolicy(config.Input, time, routing, foregroundProbe, inputMap)", StringComparison.Ordinal);

        Assert.True(map >= 0, "no map from the saved buttons");
        Assert.True(port > map, "the routing port applies the shared map");
        Assert.True(policy > port, "the policy reads the shared map");
        Assert.Equal(-1, source.IndexOf("new InputMapState(", map + Shared.Length, StringComparison.Ordinal));
    }

    /// <summary>
    /// Ticket 11.2 (AD-17): the data root is resolved from <c>install.json</c> before the first log entry exists, an invalid file ends the
    /// process with <c>InstallInvalid</c> before the log (so no entry and no mutex), and nothing else asks the OS for the local data folder.
    /// </summary>
    [Fact]
    public void The_data_root_is_resolved_before_the_log_and_an_invalid_install_file_ends_the_process_before_it()
    {
        var source = ReadCompositionRoot();

        // Backlog-34: the read and the resolution live in one helper, `ResolveDataRoot()`, which the regular start and `--check-config` both call, so
        // there is one reader of install.json and one `SpecialFolder.LocalApplicationData`. The regular start calls it as `var resolution = ResolveDataRoot();`.
        var helper = source.IndexOf("DataRootResolution ResolveDataRoot()", StringComparison.Ordinal);
        var read = source.IndexOf("InstallFileReader.Read(", StringComparison.Ordinal);
        var resolve = source.IndexOf("DataRootResolution.Resolve(", StringComparison.Ordinal);
        var call = source.IndexOf("var resolution = ResolveDataRoot();", StringComparison.Ordinal);
        var invalid = source.IndexOf("ExitCode.InstallInvalid", StringComparison.Ordinal);
        var paths = source.IndexOf("_paths = new DataPaths(", StringComparison.Ordinal);
        var log = source.IndexOf("new JsonLinesLog(", StringComparison.Ordinal);
        var mutex = source.IndexOf("SingleInstance.TryAcquire(", StringComparison.Ordinal);

        Assert.True(helper >= 0 && read > helper && resolve > read, "the helper reads the file, then resolves it");
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, @"InstallFileReader\.Read\("));
        Assert.True(call >= 0 && invalid > call, "the regular start takes the resolution from the helper, then checks it");
        Assert.True(paths > invalid, "the paths are set only for a valid resolution");
        Assert.True(log > paths, "the log is created after the data root is known");
        Assert.True(mutex > log, "the mutex comes after the log");
        Assert.True(helper > mutex, "the helper stands after Start, so the order above is the order of the calls in Start");
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, @"SpecialFolder\.LocalApplicationData"));
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, @"new JsonLinesLog\("));
    }

    /// <summary>
    /// Ticket 11.2 (review): the shell learns that it runs under a supervisor from the one variable the supervisor sets, read through the one parser.
    /// A dropped argument would compile, and the dialog under a supervisor would come back with no unit test noticing.
    /// </summary>
    [Fact]
    public void The_shell_window_is_told_whether_it_runs_under_a_supervisor_from_the_supervisor_variable()
    {
        var source = ReadCompositionRoot();

        Assert.Contains("SupervisedChild.IsSupervised(Environment.GetEnvironmentVariable(SupervisedChild.EnvironmentVariable))", source, StringComparison.Ordinal);
        Assert.Contains("new ShellWindow(bridge, new ShellRecovery(time), WebView2UserDataDir, IconsDir, Paths.Images, log, supervised)", source, StringComparison.Ordinal);
    }

    /// <summary>
    /// Ticket 11.3 (AD-5): the AudioRouter gets the journal path of the data root, the last-chance hook unmutes through that router with the budget constant, and both
    /// unhandled-exception handlers call it after their log entry (the AppDomain one only when the process is ending). The live check of the crash relies on all of this.
    /// </summary>
    [Fact]
    public void The_audio_router_gets_the_journal_and_both_unhandled_exception_handlers_call_the_last_chance_unmute()
    {
        var source = ReadCompositionRoot();

        Assert.Contains("new Win32AudioRouterPort(log, loop.Post, Paths.AudioMuteJournal)", source, StringComparison.Ordinal);
        Assert.Contains("new LastChanceUnmute(() => audioRouter.UnmuteAllBeforeExit(LastChanceUnmute.Budget), log)", source, StringComparison.Ordinal);

        var domain = source.IndexOf("AppDomain.CurrentDomain.UnhandledException +=", StringComparison.Ordinal);
        var dispatcher = source.IndexOf("app.DispatcherUnhandledException +=", StringComparison.Ordinal);
        var end = source.IndexOf("TaskScheduler.UnobservedTaskException", StringComparison.Ordinal);
        Assert.True(domain >= 0 && dispatcher > domain && end > dispatcher, "both handlers sit in AttachLifecycleLogging");

        var domainSpan = source[domain..dispatcher];
        var logged = domainSpan.IndexOf("log.Error(Src, \"unhandledException\"", StringComparison.Ordinal);
        var chance = domainSpan.IndexOf("_lastChanceUnmute?.Run();", StringComparison.Ordinal);
        Assert.True(logged >= 0 && chance > logged, "the AppDomain handler unmutes after its entry");
        Assert.Matches(@"if \(e\.IsTerminating\)\s+\{\s+_lastChanceUnmute\?\.Run\(\);", domainSpan);

        var dispatcherSpan = source[dispatcher..end];
        var dispatcherLogged = dispatcherSpan.IndexOf("log.Error(Src, \"dispatcherUnhandledException\"", StringComparison.Ordinal);
        var dispatcherChance = dispatcherSpan.IndexOf("_lastChanceUnmute?.Run();", StringComparison.Ordinal);
        Assert.True(dispatcherLogged >= 0 && dispatcherChance > dispatcherLogged, "the dispatcher handler unmutes after its entry");

        // The exception stays unhandled: a `Handled = true` would turn the last chance into a continued run with every rule gone.
        Assert.DoesNotContain("Handled = true", dispatcherSpan, StringComparison.Ordinal);
    }

    /// <summary>Ticket 11.3 (AD-5): the crash switch is read once, in the main mode only, after <c>StartRun</c>, and nothing else plans an exception.</summary>
    [Fact]
    public void The_debug_crash_switch_is_read_once_after_the_main_mode_starts()
    {
        var source = ReadCompositionRoot();

        var run = source.IndexOf("StartRun(app, log, time);", StringComparison.Ordinal);
        var read = source.IndexOf("DebugCrash.Parse(Environment.GetEnvironmentVariable(DebugCrash.EnvVarName))", StringComparison.Ordinal);

        Assert.True(run >= 0, "the main mode calls StartRun");
        Assert.True(read > run, "the switch is read after StartRun");
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, "DebugCrash.EnvVarName"));
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, @"DebugCrashSchedule\.Schedule\("));
        Assert.DoesNotContain("MEDIASTATION_DEBUG_CRASH", source, StringComparison.Ordinal);
    }

    /// <summary>Ticket 2.6 (AD-31): the check of the icons at the start and the program list use the one images folder.</summary>
    [Fact]
    public void The_images_folder_goes_to_the_config_check_and_to_the_program_list()
    {
        var source = ReadCompositionRoot();

        Assert.Contains("ConfigLoader.Load(ConfigDir, log, checkIcons ? IconsDir : null, calibration, Paths.Images)", source, StringComparison.Ordinal);
        Assert.Contains("new ProgramListPort(AppsFolderReader.Read, File.Exists, Paths.Images, loop.Post, log, time)", source, StringComparison.Ordinal);
    }

    /// <summary>
    /// Ticket 2.6 (AD-26, E02-REQ-16-G): the window makes the folder of each image host and maps it with <c>DenyCors</c>, in Debug and in Release.
    /// </summary>
    [Fact]
    public void The_shell_window_maps_both_image_hosts_to_their_folders_in_every_build()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "MediaStation.App", "Shell", "ShellWindow.xaml.cs"));
        // The mapping of the files of the Shell is the one that the dev server build does not have.
        var release = source.IndexOf("#if", StringComparison.Ordinal);

        foreach (var (host, folder) in new[] { ("IconsHost", "_iconsDir"), ("ImagesHost", "_imagesDir") })
        {
            var created = source.IndexOf($"Directory.CreateDirectory({folder});", StringComparison.Ordinal);
            var mapped = source.IndexOf($"core.SetVirtualHostNameToFolderMapping(ShellOrigin.{host}, {folder}, CoreWebView2HostResourceAccessKind.DenyCors);", StringComparison.Ordinal);
            Assert.True(created >= 0 && mapped > created, $"{host}: the folder is made, then mapped");
            Assert.True(release < 0 || mapped < release, $"{host}: mapped outside the conditional code");
        }
    }

    /// <summary>
    /// Ticket 11.4 (DW-114): the window has one handler per navigation event and both ask the bridge, which owns the ready state. A second subscription
    /// that marked a navigation itself (as the one before 11.4 did, also for a cancelled one) would leave the shell without <c>ready</c> again.
    /// </summary>
    [Fact]
    public void The_shell_window_subscribes_navigation_once_per_event_through_the_bridge()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "MediaStation.App", "Shell", "ShellWindow.xaml.cs"));

        Assert.Equal(1, CountOf(source, "core.NavigationStarting +="));
        Assert.Equal(1, CountOf(source, "core.FrameNavigationStarting +="));
        Assert.Contains("core.NavigationStarting += (_, args) => args.Cancel = _bridge.OnNavigationStarting(args.Uri, isMainFrame: true);", source, StringComparison.Ordinal);
        Assert.Contains("core.FrameNavigationStarting += (_, args) => args.Cancel = _bridge.OnNavigationStarting(args.Uri, isMainFrame: false);", source, StringComparison.Ordinal);
        Assert.DoesNotContain("MarkNavigated", source, StringComparison.Ordinal);
        Assert.Contains("_bridge.Attach(new CoreWebView2ShellView(core, () => WebView.Focus()));", source, StringComparison.Ordinal);
        Assert.Contains("core.WebMessageReceived += (_, args) => _bridge.OnWebMessage(() => args.WebMessageAsJson, args.Source);", source, StringComparison.Ordinal);
        Assert.Contains("ShellRecovery.Classify(e.ProcessFailedKind.ToString())", source, StringComparison.Ordinal);
        Assert.Contains("_recovery.OnNavigationCompleted(e.IsSuccess, e.HttpStatusCode, canceled)", source, StringComparison.Ordinal);
        Assert.Contains("Closing += (_, _) => _exiting = true;", source, StringComparison.Ordinal);
    }

    /// <summary>Ticket 11.10: `--version` has no side effect, so its check runs in <c>Start</c> before install.json is read (and so before the log and the mutex).</summary>
    [Fact]
    public void The_version_request_is_answered_before_install_json_is_read()
    {
        var source = ReadCompositionRoot();

        var start = source.IndexOf("public static void Start(", StringComparison.Ordinal);
        Assert.True(start >= 0, "no Start method");
        var versionRequest = source.IndexOf("if (StartDecision.IsVersionRequest(", start, StringComparison.Ordinal);
        var installRead = source.IndexOf("var resolution = ResolveDataRoot();", start, StringComparison.Ordinal);

        Assert.True(versionRequest >= 0, "no `if (StartDecision.IsVersionRequest(` in Start");
        Assert.True(installRead >= 0, "no `var resolution = ResolveDataRoot();` in Start (the one reader of install.json)");
        Assert.True(versionRequest < installRead, "the version request must be answered before install.json is read");

        // The block must print, shut down and return, with no log, mutex or install.json inside it.
        var report = source.IndexOf("ReportVersion(app);", versionRequest, StringComparison.Ordinal);
        var returns = source.IndexOf("return;", versionRequest, StringComparison.Ordinal);
        Assert.True(report > versionRequest, "the version block does not call ReportVersion(app);");
        Assert.True(returns > report, "return; must follow ReportVersion(app); in the version block");
        Assert.True(string.IsNullOrWhiteSpace(source.Substring(report + "ReportVersion(app);".Length, returns - report - "ReportVersion(app);".Length)), "nothing may run between the report and return;");
        var block = source.Substring(versionRequest, returns - versionRequest);
        foreach (var forbidden in new[] { "InstallFileReader", "JsonLinesLog", "SingleInstance", "log." })
        {
            Assert.DoesNotContain(forbidden, block, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Backlog-34: <c>--check-config</c> has no side effect. Its branch in <c>Start</c> stands before the regular start reads <c>install.json</c>,
    /// creates the log and takes the mutex, so it works while MediaStation runs and writes no log entry. The folder form never touches
    /// <c>install.json</c>; the form without a folder gets the data root only through the one <c>ResolveDataRoot</c> helper that the regular start
    /// also uses (plan D1, D2), so there is still one place that reads <c>install.json</c> and asks for the local data folder.
    /// </summary>
    [Fact]
    public void The_check_config_request_is_answered_before_the_regular_start_reads_install_json_opens_the_log_or_takes_the_mutex()
    {
        var source = ReadCompositionRoot();

        var start = source.IndexOf("public static void Start(", StringComparison.Ordinal);
        Assert.True(start >= 0, "no Start method");
        var request = source.IndexOf("if (StartDecision.TryGetCheckConfig(", start, StringComparison.Ordinal);
        Assert.True(request >= 0, "no `if (StartDecision.TryGetCheckConfig(` in Start");

        var regularResolve = source.IndexOf("var resolution = ResolveDataRoot();", start, StringComparison.Ordinal);
        var log = source.IndexOf("new JsonLinesLog(", start, StringComparison.Ordinal);
        var mutex = source.IndexOf("SingleInstance.TryAcquire(", start, StringComparison.Ordinal);
        Assert.True(regularResolve > request, "the check-config branch must come before the regular start resolves the data root");
        Assert.True(log > request, "the check-config branch must come before the log is created");
        Assert.True(mutex > request, "the check-config branch must come before the mutex");

        // The block runs the mode, shuts down and returns, with no log, mutex, window or install.json read of its own inside it.
        var run = source.IndexOf("CheckConfigMode.Run(", request, StringComparison.Ordinal);
        var shutdown = source.IndexOf("app.Shutdown(", request, StringComparison.Ordinal);
        var returns = source.IndexOf("return;", request, StringComparison.Ordinal);
        Assert.True(run > request, "the check-config block does not call CheckConfigMode.Run(");

        // The wiring that no process test reaches: the folder the parser took, stdout, and the code of the mode become the process exit code.
        Assert.Contains("var checkCode = CheckConfigMode.Run(checkFolder, ResolveDataRoot, Console.Out);", source, StringComparison.Ordinal);
        Assert.Contains("app.Shutdown((int)checkCode);", source, StringComparison.Ordinal);
        Assert.Contains("if (StartDecision.TryGetCheckConfig(args, out var checkFolder))", source, StringComparison.Ordinal);
        Assert.True(shutdown > run, "app.Shutdown( must follow CheckConfigMode.Run( in the check-config block");
        Assert.True(returns > shutdown, "return; must follow app.Shutdown( in the check-config block");
        Assert.True(returns < regularResolve, "the check-config block must end before the regular start");
        Assert.True(
            string.IsNullOrWhiteSpace(source.Substring(shutdown, returns - shutdown).Split(';', 2)[1]),
            "nothing may run between app.Shutdown( and return;");
        var block = source.Substring(request, returns - request);
        foreach (var forbidden in new[]
                 {
                     "InstallFileReader", "DataRootResolution.Resolve", "SpecialFolder", "JsonLinesLog", "SingleInstance", "log.",
                     "AttachStopLogging", "AttachLifecycleLogging", "ShellWindow", "InputHub",
                 })
        {
            Assert.DoesNotContain(forbidden, block, StringComparison.Ordinal);
        }

        // The decision arm keeps the mode out of StartRun, and the helper is the only reader of install.json.
        Assert.Contains("decision is StartDecision.CheckConfig", source, StringComparison.Ordinal);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, @"InstallFileReader\.Read\("));
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, @"DataRootResolution\.Resolve\("));
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, @"SpecialFolder\.LocalApplicationData"));
        var helper = source.IndexOf("DataRootResolution ResolveDataRoot()", StringComparison.Ordinal);
        Assert.True(helper > returns, "no ResolveDataRoot() helper");
        Assert.True(source.IndexOf("InstallFileReader.Read(", StringComparison.Ordinal) > helper, "install.json is read only inside the helper");
    }

    /// <summary>E01-REQ-13 (ticket 1.8): without the start of this source a change of the hour format in Windows never reaches the clock of the Shell.</summary>
    [Fact]
    public void The_region_source_posts_to_the_loop_and_starts_after_it()
    {
        var source = ReadCompositionRoot();

        var create = source.IndexOf("new SystemEventsRegionSource(log, clock => loop.Post(new ClockFormatChanged(clock)));", StringComparison.Ordinal);
        var loop = source.IndexOf("loop.Start();", StringComparison.Ordinal);
        var start = source.IndexOf("regionSource.Start();", StringComparison.Ordinal);
        var failed = source.IndexOf("\"regionSourceFailed\"", StringComparison.Ordinal);

        Assert.True(create >= 0, "the source posts the format to the loop");
        Assert.True(loop >= 0 && start > loop, "the source starts after the loop");
        Assert.True(failed > start, "a source that cannot start is logged as regionSourceFailed");
    }

    /// <summary>
    /// Ticket 14.7 (DW-40): the source of the screen change is created after the keyboard port (its first signal finds the port ready), the reporter hands the signal
    /// to <c>WindowOskPort.DisplayChanged</c> and reads the layout from the shell window, and the source is released in <c>app.Exit</c>. Without it the keyboard would stay
    /// where it was after the TV was turned off and on. The behaviour is in <c>DisplayChangeReporterTests</c>; this pins that the root wires it.
    /// </summary>
    [Fact]
    public void The_display_change_source_comes_after_the_osk_port_and_is_released_on_exit()
    {
        var source = ReadCompositionRoot();

        var port = source.IndexOf("oskPort = new WindowOskPort(", StringComparison.Ordinal);
        var create = source.IndexOf("new SystemEventsDisplayChangeSource(log)", StringComparison.Ordinal);
        var reporter = source.IndexOf("new DisplayChangeReporter(", StringComparison.Ordinal);
        var start = source.IndexOf("displayChangeSource.Start();", StringComparison.Ordinal);
        var failed = source.IndexOf("\"displayChangeSourceFailed\"", StringComparison.Ordinal);
        var exit = source.IndexOf("app.Exit += (_, _) => displayChangeReporter.Dispose();", StringComparison.Ordinal);

        Assert.True(port >= 0, "no keyboard port");
        Assert.True(create > port, "the source comes after the keyboard port");
        Assert.True(reporter > create, "the reporter takes the source");
        Assert.True(start > reporter, "the source starts after the reporter subscribed");
        Assert.True(failed > start, "a source that cannot start is logged as displayChangeSourceFailed");
        Assert.True(exit > reporter, "the reporter (and with it the source) is released in app.Exit");
        Assert.Equal(1, CountOf(source, "new SystemEventsDisplayChangeSource("));
        Assert.Matches(@"windowOskPort\.DisplayChanged\s*:\s*null", source);
        Assert.Contains("Win32DisplayLayoutReader.Read(shellHwnd)", source, StringComparison.Ordinal);
        Assert.Contains("DispatcherPriority.Background", source[reporter..exit], StringComparison.Ordinal);

        // The browser window stays on --kiosk (AD-1): the change of the screen only places the keyboard and writes the entry.
        Assert.DoesNotContain("WM_DISPLAYCHANGE", source, StringComparison.Ordinal);
    }

    private static int CountOf(string text, string needle)
    {
        var count = 0;
        for (var at = text.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    /// <summary>
    /// backlog-4: the root is not executable in a test, so this pins the wiring of <c>--calibrate-input --pick-keyboard</c>. The flag of the decision reaches
    /// <c>StartCalibration</c> and the <c>InputCalibration</c> (an optional parameter that a refactor could drop without a compile error); the start entry
    /// is logged before the hub starts; and the exit code of the pick mode is the one of <c>KeyboardPick.Finish</c> on the real <c>input.json</c>, while the
    /// mode without the flag keeps <c>CalibrationExit</c>.
    /// </summary>
    [Fact]
    public void The_pick_flag_reaches_the_calibration_and_its_result_is_the_exit_code_of_the_pick_mode()
    {
        var source = ReadCompositionRoot();

        Assert.Contains("StartCalibration(app, log, time, calibrate.PickKeyboard)", source, StringComparison.Ordinal);
        Assert.Contains("new InputCalibration(config.Input, time, rawSink, pickKeyboard)", source, StringComparison.Ordinal);
        Assert.Matches(
            @"pickKeyboard\s+\?\s+KeyboardPick\.Finish\(calibration\.Picked, new InputConfigFile\(Path\.Combine\(ConfigDir, ConfigPreflight\.InputFile\)\), log\)\s+:\s+StartDecision\.CalibrationExit\(result\)",
            source);

        var start = source.IndexOf("KeyboardPick.LogStart(log)", StringComparison.Ordinal);
        var hubStart = source.IndexOf("hub.Start()", StringComparison.Ordinal);
        Assert.True(start >= 0 && hubStart >= 0 && start < hubStart, "the pick start entry is logged before the hub starts");
    }

    /// <summary>Ticket 2.4 (AD-25): the argument of the store is optional, so a compiler does not see a lost cleaner; then no profile goes.</summary>
    [Fact]
    public void The_store_of_the_app_deletes_the_profiles_of_removed_tiles()
    {
        var source = ReadCompositionRoot();

        Assert.Contains("new RemovedProfileCleaner(Paths.Profiles, BrowserPreflight.IsProfileInUse, log, time)", source, StringComparison.Ordinal);
        Assert.Matches(@"new PreferencesStore\([^;]*profiles: removedProfiles\);", source);
    }

    /// <summary>E03-REQ-04 (ticket 3.2): the computers of the last run are in the first snapshot, and the catalog starts from the same memory.</summary>
    [Fact]
    public void The_memory_of_the_computers_is_loaded_before_the_first_snapshot_and_given_to_the_catalog()
    {
        var source = ReadCompositionRoot();

        var load = source.IndexOf("MoonlightCatalogFile.Load(Paths.MoonlightCatalog, log)", StringComparison.Ordinal);
        var config = source.IndexOf("Computers = [.. moonlightMemory.Computers.Select(", StringComparison.Ordinal);
        var snapshot = source.IndexOf("ShellSnapshotFactory.FromConfig(result, rev: 0, ", StringComparison.Ordinal);
        Assert.True(load >= 0 && config > load && snapshot > config, "the memory goes into the config before the first snapshot");
        Assert.Contains("computer.ToComputer(Paths.Images)", source, StringComparison.Ordinal);

        // Ticket 3.8: the first search for Moonlight too, and the router gets the port. The compiler does not see a lost one.
        Assert.Contains("MoonlightSeen = moonlightMemory.EverListed,", source, StringComparison.Ordinal);
        var search = source.IndexOf("MoonlightProgramPort.FindNow(", StringComparison.Ordinal);
        var found = source.IndexOf("Config = unsearched with { MoonlightProgram = program }", StringComparison.Ordinal);
        Assert.True(search > config && found > search && snapshot > found, "the first search goes into the config before the first snapshot");
        Assert.Matches(@"new CommandRouter\([^;]*log\),\s+moonlightProgram\);", source);
        // Ticket 3.10: the catalog reads the store of Moonlight of the user.
        Assert.Contains("var moonlightStore = new MoonlightStoreReader(Microsoft.Win32.Registry.CurrentUser, log, time);", source, StringComparison.Ordinal);
        // Ticket 3.11: and the games from `list --csv` of the effective program.
        Assert.Contains("var moonlightGames = new MoonlightListReader(moonlightExe, log);", source, StringComparison.Ordinal);
        Assert.Contains(
            "new MoonlightCatalog(moonlightStore, Paths.MoonlightCatalog, moonlightMemory, loop.Post, log, new MoonlightHttps(moonlightKey), time, games: moonlightGames, images: Paths.Images)",
            source,
            StringComparison.Ordinal);
    }

    /// <summary>
    /// E03-REQ-05 (ticket 3.3): the start deletes the container of the Moonlight key that a crash left, after the instance mutex (<c>StartRun</c> runs
    /// only with it) and before the catalog that can open a connection. The name is the fixed one of the product.
    /// </summary>
    [Fact]
    public void The_container_of_the_moonlight_key_is_swept_before_the_catalog()
    {
        var source = ReadCompositionRoot();

        var run = source.IndexOf("private static void StartRun(", StringComparison.Ordinal);
        var owner = source.IndexOf("new MoonlightClientKey(MoonlightClientKey.ContainerName, log)", StringComparison.Ordinal);
        var sweep = source.IndexOf("moonlightKey.SweepAtStart();", StringComparison.Ordinal);
        var catalog = source.IndexOf("new MoonlightCatalog(", StringComparison.Ordinal);
        Assert.True(run >= 0 && owner > run && sweep > owner && catalog > sweep, "owner, sweep, then catalog, inside StartRun");
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(source, @"new MoonlightClientKey\("));
    }

    private static string ReadCompositionRoot() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "MediaStation.App", "CompositionRoot.cs"));

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Nie znaleziono MediaStation.slnx.");
    }
}
