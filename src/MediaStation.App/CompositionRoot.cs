using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using MediaStation.App.Calibration;
using MediaStation.App.Config;
using MediaStation.App.Diagnostics;
using MediaStation.App.Hosts;
using MediaStation.App.Hosts.Browser;
using MediaStation.App.Hosts.Catalog;
using MediaStation.App.Hosts.Moonlight;
using MediaStation.App.Hosts.Native;
using MediaStation.App.Hosts.Programs;
using MediaStation.App.Logging;
using MediaStation.App.Orchestrator;
using MediaStation.App.Platform.Audio;
using MediaStation.App.Platform.Input;
using MediaStation.App.Platform.System;
using MediaStation.App.Platform.Window;
using MediaStation.App.Setup;
using MediaStation.App.Shell;
using MediaStation.App.Smoke;
using MediaStation.App.Supervise;
using MediaStation.App.Update;
using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Diagnostics;
using MediaStation.Core.Input;
using MediaStation.Core.Install;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Orchestrator;
using MediaStation.Core.Ports;
using MediaStation.Core.Supervise;
using MediaStation.Core.Update;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.App;

/// <summary>
/// Składa aplikację: log (pierwszy), odczyt configu (I/O tylko w App), walidacja w Core (każdy błąd w logu),
/// snapshot startowy dla shella, okno shella i pętla Orchestratora.
/// </summary>
public static class CompositionRoot
{
    private const string Src = "app";

    private const string SystemSrc = "system";

    private static ILog? _log;

    private static readonly DispatcherExceptionLog DispatcherExceptions = new();

    // Resolved as the first step of Start (AD-17): before the log, which already writes under this data root.
    private static DataPaths? _paths;

    // What the exe knows about its installation (AD-17): null without install.json. The handoff and the version switch need it.
    private static InstallContext? _install;

    private static DataPaths Paths => _paths ?? throw new InvalidOperationException("The data root is resolved in CompositionRoot.Start.");

    public static string DataRoot => Paths.Root;

    public static string ConfigDir => Paths.Config;

    /// <summary>Ikony kafelków (<c>icon</c> z <c>apps.json</c> to nazwa pliku tutaj); shell czyta je przez <see cref="ShellOrigin.IconsHost"/>.</summary>
    public static string IconsDir => Paths.Icons;

    public static string LogsDir => Paths.Logs;

    public static string WebView2UserDataDir => Paths.WebView2;

    /// <summary>
    /// Config po walidacji (AD-11) dla kolejnych epik; <c>null</c>, gdy start pokazał ekran błędu konfiguracji.
    /// </summary>
    public static LoadedConfig? Config { get; private set; }

    /// <summary>Log aplikacji (AD-13); dostępny od pierwszego kroku <see cref="Start"/>.</summary>
    public static ILog Log => _log ?? throw new InvalidOperationException("Log jest tworzony w CompositionRoot.Start.");

    public static void Start(Application app, string[] args)
    {
        // Ticket 11.10: `--version` prints the version and exits with Ok before anything else: no install.json, no log entry,
        // no mutex, no WebView2, no window. It is the first statement so a running MediaStation does not matter.
        if (StartDecision.IsVersionRequest(args))
        {
            ReportVersion(app);
            return;
        }

        // Backlog-34: `--check-config [<folder>]` reads the config files, prints the errors and exits with Ok or ConfigInvalid.
        // Like `--version` it stands before the regular start: no mutex, no window, no entry in the application journal, nothing written
        // in the folder. The form with no folder resolves the data root through the same helper as the regular start; a folder is read as it is.
        if (StartDecision.TryGetCheckConfig(args, out var checkFolder))
        {
            var checkCode = CheckConfigMode.Run(checkFolder, ResolveDataRoot, Console.Out);
            app.Shutdown((int)checkCode);
            return;
        }

        // AD-32: the setup modes work on an installation, also on a running one, and end here: no mutex, no window, no start of the app.
        // `--register` does not ask for the data root, so it can repair a bad install.json.
        if (StartDecision.TryGetSetup(args, out var setup))
        {
            app.Shutdown(SetupMode.Run(setup, AppContext.BaseDirectory, AppVersion(), ResolveDataRoot));
            return;
        }

        // AD-17: install.json beside the version folder is the only source of a data root other than the default. An invalid
        // file ends the process before any log entry or mutex (there is no data root to write to), and the supervisor does
        // not restart it. Supervisor and child both go through this path.
        var resolution = ResolveDataRoot();
        if (resolution is not DataRootResolution.Resolved resolved)
        {
            app.Shutdown((int)ExitCode.InstallInvalid);
            return;
        }

        _paths = new DataPaths(resolved.DataRoot);
        _install = InstallContextFor(resolved, AppContext.BaseDirectory);

        var time = TimeProvider.System;
        var log = new JsonLinesLog(time, new FileLogSink(LogsDir));
        _log = log;
        AttachLifecycleLogging(app, log, DispatcherExceptions);
        log.Info(Src, "start", new Dictionary<string, object?>
        {
            ["version"] = AppVersion(),
            ["pid"] = Environment.ProcessId,
            ["args"] = args,
        });

        var decision = StartDecision.Decide(args, () => SingleInstance.TryAcquire(log));
        if (decision is StartDecision.Exit exit)
        {
            log.Write(exit.Level, Src, exit.Msg, exit.Data);
            AttachStopLogging(app, log);
            app.Shutdown((int)exit.Code);
            return;
        }

        if (decision is StartDecision.ReportVersion)
        {
            // Not reached in practice: IsVersionRequest ends `--version` at the top of Start. The arm keeps the mode out of StartRun.
            ReportVersion(app);
            return;
        }

        if (decision is StartDecision.CheckConfig)
        {
            // Not reached in practice: TryGetCheckConfig ends `--check-config` before the data root is resolved. The arm keeps the mode out of StartRun.
            app.Shutdown((int)ExitCode.InvalidArguments);
            return;
        }

        if (decision is StartDecision.Register or StartDecision.Shutdown or StartDecision.Launch)
        {
            // Not reached in practice: TryGetSetup ends these modes before the data root is resolved. The arm keeps them out of StartRun.
            app.Shutdown((int)ExitCode.InvalidArguments);
            return;
        }

        if (decision is StartDecision.Supervise supervise)
        {
            // Supervisor (AD-2): no mutex, no config, no window; the stop entry is registered before the child starts.
            AttachStopLogging(app, log);
            SuperviseMode.Start(app, log, _install, Paths.Staging, supervise.RollbackTo, Paths.RejectedVersions, Paths.Probation, Paths.Config);
            return;
        }

        if (decision is StartDecision.ApplyVersion applyVersion)
        {
            // `--apply-version` (ticket 11.11): leaves the request for the running child and waits for it. No mutex, no window and no `stop` entry:
            // the `start` entry above stays, and the entries of the mode use the source `applyVersion`.
            ApplyVersionMode.Start(app, log, _install, Paths.Staging, applyVersion.Path);
            return;
        }

        if (decision is StartDecision.CalibrateInput calibrate)
        {
            // Tryb bez okna i bez UI: AttachStopLogging rejestruje stop przed startem huba, więc ostatni wpis
            // logu to stop także na ścieżce złego configu i porażki huba.
            var code = StartCalibration(app, log, time, calibrate.PickKeyboard);
            app.Shutdown((int)code);
            return;
        }

        if (decision is StartDecision.Smoke smoke)
        {
            StartSmoke(app, log, time, smoke.AppId);
            return;
        }

        StartRun(app, log, time);
        AttachStopLogging(app, log);

        // AD-32: `--shutdown` ends the running app through this event, with or without a supervisor.
        var shutdownListener = new ShutdownListener(
            InstallDefaults.ShutdownEventName,
            () => app.Dispatcher.BeginInvoke(() => app.Shutdown((int)ExitCode.Ok)),
            log);
        app.Exit += (_, _) => shutdownListener.Dispose();

        // Zawieszenie UI na żądanie (S10) dopiero po pierwszym renderze: ApplicationIdle jest niżej niż Render,
        // więc okno istnieje i jest widoczne, a blokada nie zatrzymuje InputHubu ani pompy Actions.
        if (DebugHangUi.Parse(Environment.GetEnvironmentVariable(DebugHangUi.EnvVarName)) is { } hang)
        {
            UiHang.Schedule(hang, log, action => app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, action));
        }

        // The unhandled exception on demand for the live check of the last chance (AD-5); only a set environment variable plans it.
        // With a `@<version>` suffix only the exe of that version folder crashes (ticket 11.12), so a check can break one version of a pair.
        if (DebugCrash.Parse(Environment.GetEnvironmentVariable(DebugCrash.EnvVarName)) is { } crash && DebugCrash.AppliesTo(crash, _install?.CurrentVersion))
        {
            DebugCrashSchedule.Schedule(crash, log, action => app.Dispatcher.BeginInvoke(DispatcherPriority.Normal, action));
        }
    }

    /// <summary>
    /// Odczyt configu i walidacja (AD-11) wspólne dla trybów: <see cref="ConfigLoader"/> czyta pliki, Core waliduje,
    /// a każdy błąd zostaje w logu jako <c>configError</c>. Ustawia też <see cref="Config"/> dla pozostałych epik.
    /// </summary>
    private static ConfigLoad LoadConfig(ILog log, bool checkIcons = false, bool calibration = false)
    {
        var load = ConfigLoader.Load(ConfigDir, log, checkIcons ? IconsDir : null, calibration, Paths.Images);
        Config = load.Result.Config;
        return load;
    }

    /// <summary>
    /// Tryb <c>--calibrate-input</c> (AD-13): sam InputHub z <see cref="InputCalibration"/> zamiast
    /// <see cref="InputPolicy"/>, bez okna i UI. Kalibracja nie mapuje i nie połyka klawiszy, a wpisy
    /// <c>rawInput</c> powstają wyłącznie dla urządzeń <c>source: remote</c>. App czeka na <c>Completed</c>
    /// z ograniczeniem <see cref="InputCalibration.DurationSeconds"/> + 10 s, bo tryb nie ma pętli UI, a martwy
    /// hub nie może zawiesić procesu; zwraca kod, którym <see cref="Start"/> kończy aplikację. With <paramref name="pickKeyboard"/>
    /// (<c>--pick-keyboard</c>) the mode ends on the first remote button that comes as an HID Consumer report, and <see cref="KeyboardPick"/> saves it
    /// to <c>input.json</c> as the Keyboard button and gives the code (saved, no press, refused); the message to the person at the remote is log entries.
    /// </summary>
    private static ExitCode StartCalibration(Application app, ILog log, TimeProvider time, bool pickKeyboard)
    {
        AttachStopLogging(app, log);

        var result = LoadConfig(log, calibration: true).Result;
        if (result.Config is not { } config)
        {
            // Bez ekranu błędu configu: tryb nie ma okna, więc samo configError i kod z decyzji Core.
            return StartDecision.CalibrationExit(result);
        }

        var rawSink = new LogRawInputSink(log);
        var calibration = new InputCalibration(config.Input, time, rawSink, pickKeyboard);
        using var completed = new ManualResetEventSlim(initialState: false);
        calibration.Completed += completed.Set;

        InputHub? hub = null;
        try
        {
            // Kalibracja nie emituje Actions, więc kolejka nie ma czytelnika i budzik jest pusty. Świeża kopia
            // routingu (bez zmian `epoch`) znaczy, że clip kursora nigdy nie obowiązuje w tym trybie.
            var traceInput = Environment.GetEnvironmentVariable("MS_INPUT_TRACE") == "1";
            hub = new InputHub(
                calibration,
                new ActionQueue(static () => { }),
                rawSink,
                time,
                new InputRoutingState(),
                traceInput ? log : null,
                // Calibration has no foreground probe and no clip: the routing copy stays at its initial row.
                foreground: null,
                log: log);
            if (pickKeyboard)
            {
                KeyboardPick.LogStart(log);
            }

            hub.Start();

            // Termin kalibracji to 60 s; zapas 10 s pokrywa start wątku Input i rotację timera. Przekroczenie
            // znaczy, że hub nie domknął trybu, a całą pracą tego trybu jest wejście.
            if (!completed.Wait(TimeSpan.FromSeconds(InputCalibration.DurationSeconds + 10)))
            {
                return ExitCode.InputHubFailed;
            }

            return pickKeyboard
                ? KeyboardPick.Finish(calibration.Picked, new InputConfigFile(Path.Combine(ConfigDir, ConfigPreflight.InputFile)), log)
                : StartDecision.CalibrationExit(result);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Padnięty hub w trybie, którego całą pracą jest wejście, nie może udawać sukcesu.
            log.Error(LogRawInputSink.Src, "inputHubStartFailed", ex);
            return ExitCode.InputHubFailed;
        }
        finally
        {
            hub?.Dispose();
        }
    }

    /// <summary>
    /// Tryb <c>--smoke</c> (AD-13): prawdziwy BrowserHost i WindowManager bez shella i Orchestratora. Praca idzie w tle, a wątek UI wraca
    /// do pompy, bo proces bez okna żyje do jawnego <c>Shutdown</c>. Każdy przebieg kończy się jednym wpisem
    /// <c>smokeReport</c>, a po nim <c>stop</c> z tym samym kodem.
    /// </summary>
    private static void StartSmoke(Application app, ILog log, TimeProvider time, string appId)
    {
        AttachStopLogging(app, log);

        _ = Task.Run(() => SmokeMode.RunAsync(
            log,
            time,
            appId,
            () => LoadConfig(log).Result,
            (config, post) =>
            {
                // `--smoke` has no Orchestrator, so the host gets the app registry here (AD-25).
                var host = CreateWebHost(log, config, time, post);
                host.SetRegistry(new SetAppRegistry(0) { Entries = config.Apps.Apps });
                return host;
            },
            post => SmokeWindowManager.Create(log, post),
            code => app.Dispatcher.BeginInvoke(() => app.Shutdown(code))));
    }

    /// <summary>Tryb główny: config (I/O tylko w App), walidacja w Core, snapshot i okno shella.</summary>
    private static void StartRun(Application app, ILog log, TimeProvider time)
    {
        var load = LoadConfig(log, checkIcons: true);
        var result = load.Result;

        // AD-29: the computers of the last run are in the first snapshot, before any read of the store and any question to the network.
        var moonlightMemory = result.Config is null ? CatalogMemory.Empty : MoonlightCatalogFile.Load(Paths.MoonlightCatalog, log);
        if (result.Config is { } withoutComputers)
        {
            result = result with
            {
                Config = withoutComputers with
                {
                    Computers = [.. moonlightMemory.Computers.Select(static computer => computer.ToComputer(Paths.Images))],
                    MoonlightSeen = moonlightMemory.EverListed,
                },
            };
            Config = result.Config;
        }

        // AD-29: the search for Moonlight starts before the first snapshot, so a missing program does not show as ready. It waits one second at most (INV-4).
        var moonlightFiles = new WindowsMoonlightFiles();
        var defaultMoonlight = MoonlightCli.DefaultExecutable(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        if (result.Config is { } unsearched
            && MoonlightProgramPort.FindNow(
                moonlightFiles,
                unsearched.Settings.MoonlightExe,
                defaultMoonlight,
                unsearched.Preferences.MoonlightProgram,
                log,
                MoonlightProgramRules.FirstReadLimit) is { } program)
        {
            result = result with { Config = unsearched with { MoonlightProgram = program } };
            Config = result.Config;
        }

        // AD-24: only a start with config errors reads the copies in last-good\ and the probation file, for the buttons of the error screen.
        var recovery = result.Config is null
            ? ConfigRecoverySource.Read(ConfigDir, load, _install?.CurrentVersion, new ProbationFileStore(Paths.Probation).Read, CultureInfo.CurrentUICulture.Name)
            : null;

        // Bootstrap ma rev 0 i nie jest logowany: pierwszy snapshot z Orchestratora ma rev 1.
        var snapshot = ShellSnapshotFactory.FromConfig(result, rev: 0, recovery?.Context.Snapshot(restarting: false));

        // Most powstaje przed pętlą, więc tylko ten delegat czyta ją leniwie. Zegar mostu ma skalę Action.TsMono (ms od startu systemu, jak `time` hooka LL), żeby próg świeżości był spójny.
        OrchestratorLoop? postsTo = null;

        // Readiness (AD-17, ticket 11.11): the first snapshot of the home screen that reached the page sets the event of the supervisor.
        var supervisorPid = SupervisedChild.SupervisorPid(Environment.GetEnvironmentVariable(SupervisedChild.EnvironmentVariable));
        var readiness = new ReadinessSignal(supervisorPid, ReadinessSignal.OpenNamedEvent, log);

        // AD-24: the writes in config\ open only after the readiness signal. After a failed signal the gate reads the probation file, and never writes it (AD-17).
        var readinessGate = new ReadinessGate(readiness.Signal, _install?.CurrentVersion, new ProbationFileStore(Paths.Probation).Read, log);

        var bridge = new ShellBridge(snapshot, log, work => app.Dispatcher.BeginInvoke(work), static () => Environment.TickCount64, intent => postsTo?.Post(intent), readinessGate.OnHomeScreen, readiness.SignalConfigBlocked);
        var supervised = SupervisedChild.IsSupervised(Environment.GetEnvironmentVariable(SupervisedChild.EnvironmentVariable));
        var window = new ShellWindow(bridge, new ShellRecovery(time), WebView2UserDataDir, IconsDir, Paths.Images, log, supervised);
        app.MainWindow = window;
        // Jedyny wyjątek od R4 (AD-14, AD-15): pierwsze pokazanie shella przy starcie, bez Activate i Topmost;
        // każde późniejsze wyniesienie shella robi WindowManager (`ShowShell`), a przed nim nie ma jeszcze uchwytu do wpisania.
#pragma warning disable RS0030
        window.Show();
#pragma warning restore RS0030

        // A config error keeps the run going (AD-24, E01-REQ-15): the loop and the input work on the built-in values with no app at all,
        // the shell shows the errors, and nothing starts, is probed or writes in config\.
        var configError = result.Config is null;
        var config = result.Config ?? BuiltInConfig.ErrorScreen;

        // Zbiór okien MediaStation dla bramki foreground (AD-8): shell wpisuje się tu sam (Core nie zna jego uchwytu),
        // resztę publikuje Orchestrator komendą `SetManagedWindows`.
        var managedWindows = new ManagedWindows();
        var shellHwnd = new WindowInteropHelper(window).Handle.ToInt64();
        managedWindows.SetShell(shellHwnd);
        log.Info("input", "managedShell", new Dictionary<string, object?> { ["hwnd"] = shellHwnd });

        // The on-screen keyboard window (AD-9, ticket 8.4): created once, here, and alive to the end of App (unless the guard below fails: then it is closed best-effort, and a close that fails is logged), so its handle is known to the
        // Orchestrator from the first step (AD-8, DW-226) and never learned late. The window is parked off every screen until the WindowManager hides it after its own start below.
        var foregroundLookup = new Win32ForegroundLookup(managedWindows);
        // A window that cannot be built, get its handle or be shown does not stop the start (DW-235): the shell is already on the screen, and without the loop it would
        // have no apps and no input. The failure is the `oskWindowCreateFailed` entry, `oskWindow` is `null` and the keyboard port below has no window (AD-9). The window
        // places itself on the monitor of the shell, which the seam reads from the shell window at every show (DW-236).
        //
        // The second and last exception from R4 (AD-14, AD-15): WPF draws a window only after its first Show(), so the keyboard gets one at creation, with no
        // activation (ShowActivated=false, WS_EX_NOACTIVATE) and off every screen; from then on only the WindowManager shows and hides it.
        var (oskWindow, oskHwnd) = OskWindowStartup.Create(
            () => new OskWindow(log) { ShellMonitor = () => Win32MonitorLookup.MonitorOf(shellHwnd) },
            created => created.CreateHandle(),
            created =>
            {
#pragma warning disable RS0030
                created.Show();
#pragma warning restore RS0030
            },
            created => created.Close(),
            log);
        if (oskWindow is not null)
        {
            foregroundLookup.SetOskHwnd(oskHwnd);
            log.Info(WindowOskPort.Src, "oskWindowCreated", new Dictionary<string, object?> { ["hwnd"] = oskHwnd });
        }

        // Pętla przed adapterami (DW-60): każdy dostaje `loop.Post`, a kolejka przyjmuje komunikaty od konstruktora,
        // więc adapter nie ma jak zgubić raportu ani wyprzedzić `OrchestratorStarted`. Pętla potrzebuje routera, a router
        // adapterów, stąd dispatch czyta go leniwie; pierwszy dispatch jest dopiero po `loop.Start()`.
        CommandRouter? router = null;

        // The Orchestrator comes from the one factory whose hosted set is the host map below (DW-282); nothing in the environment changes it.
        // The Updater runs only in an installed, non-dev build with a valid endpoint (AD-17, ticket 11.13); the Orchestrator learns it as `updateChecks`.
        // Not on the config error screen: the built-in settings would name the built-in repository, not the one of the user.
        var updateEndpoint = configError
            ? null
            : UpdaterSetup.Resolve(
                _install,
                ShellOrigin.IsDevServer,
                config.Settings.Update.Repo,
                Environment.GetEnvironmentVariable(UpdateEndpoint.OverrideVariable),
                log);
        var loop = new OrchestratorLoop(
            HostSelection.CreateOrchestrator(
                config,
                time,
                foregroundLookup,
                updateEndpoint is not null,
                result.Errors,
                WindowsClockFormat.Current(),
                HostSelection.ReadServiceManifests(config.Apps, Path.Combine(AppContext.BaseDirectory, "page"), BrowserPlatform.ReadFile, log),
                recovery?.Context),
            commands => router!.Dispatch(commands),
            bridge.Publish,
            bridge.PublishAction,
            log,
            bridge.PublishSettings,
            bridge.PublishSettingResult,
            bridge.PublishText,
            bridge.PublishPrograms,
            bridge.PublishMoonlight,
            bridge.PublishGameResult,
            bridge.PublishLearning);
        postsTo = loop;

        // AD-29: the program of the Moonlight hosts is the one that the Orchestrator gave to the port, else the one of settings.json or of the default folder.
        var moonlightProgram = new MoonlightProgramPort(moonlightFiles, config.Settings.MoonlightExe, defaultMoonlight, loop.Post, log);
        app.Exit += (_, _) => moonlightProgram.Dispose();
        Func<string?> moonlightExe = () => moonlightProgram.Effective ?? config.Preferences.MoonlightProgram ?? config.Settings.MoonlightExe;

        var hosts = HostSelection.BuildHosts<IAppHostPort>(
            () => CreateWebHost(log, config, time, loop.Post),
            () => CreateMoonlightHost(log, config, time, loop.Post, moonlightExe),
            () => CreateNativeHost(log, config, time, loop.Post, moonlightExe),
            () => new MissingHostPort(log, loop.Post));

        // Scheduler timerów liczy termin na tym samym zegarze co log i power.
        var timers = new TimerScheduler(time, loop.Post);

        // Jedna kopia routingu dla portu (wątek Orchestratora) i polityki (wątek Input): key-down czyta ją bez
        // czekania na Orchestrator (AD-8), a port odrzuca `epoch` równy i starszy.
        var routing = new InputRoutingState();

        // The start map with the learned buttons, so the first key needs no command (AD-28). On the config error screen they come from a readable
        // preferences.json; the built-in values have none.
        var inputMap = new InputMapState(config.Input, configError ? load.FileLearned : config.Preferences.Learned);

        // One queue and one thread (input-injection) call SendInput for both keyboard routes (ticket 10.9, DW-247, DW-251): a SendKey of the Orchestrator and a
        // character of the on-screen keyboard leave in the order of the calls, at least a gap apart. It is built and started before its two producers.
        var inputQueue = new InputInjectionQueue(log);
        inputQueue.Start();

        // Wstrzyknięcia klawiszy idą przez wspólną kolejkę (AD-14): router tylko kolejkuje, więc pętla Orchestratora
        // nie woła Win32 i Home nie czeka na SendInput. Pompa powstaje przed routerem.
        var keyInjection = new KeyInjectionPump(inputQueue, KeyInjector.TrySendKey, log);

        // Prawdziwy WindowManager na własnym wątku (AD-15); uchwyt shella znamy po `window.Show()`.
        var windowManager = new Win32WindowManagerPort(log, loop.Post);
        windowManager.SetShellHandle(shellHwnd);
        windowManager.Start();

        // The keyboard window starts hidden: the one Show() above left it off-screen, and from here visibility is the WindowManager's. Without a window there is
        // nothing to hide (DW-235).
        if (oskWindow is not null)
        {
            windowManager.HideOsk(oskHwnd, 0);
        }

        // The foreground text route of the keyboard (AD-9, ticket 8.7): it queues on the shared input queue, whose thread makes the foreground check right
        // before every SendInput.
        var foregroundText = new ForegroundTextSink(inputQueue, Win32ForegroundTarget.IsForeground, KeyInjector.TrySendUnicode, KeyInjector.TrySendKey, log);

        // The keyboard port: the window, its visibility through the WindowManager, the text sinks (web host and foreground) and the loop for OskCloseRequested.
        // Without a window (DW-235) the port closes every show at once, so the `osk` mode is never left open over no panel.
        IOskPort oskPort;
        if (oskWindow is null)
        {
            oskPort = new WindowlessOskPort(loop.Post, log);
        }
        else
        {
            oskPort = new WindowOskPort(
                oskWindow,
                windowManager,
                hosts.TryGetValue(AppType.Web, out var webHost) && webHost is IWebTextSink webSink ? webSink : new MissingWebTextSink(log),
                foregroundText,
                loop.Post,
                static () => Environment.TickCount64,
                work => app.Dispatcher.BeginInvoke(work, DispatcherPriority.Normal),
                log,

                // The same thresholds InputHub gets from the loaded input.json: the panel measures the hold of the left button with them (AD-8, ticket 8.16).
                // Named, because both are int: a reordered record must not swap the threshold and the step of the series.
                new OskHoldSettings(
                    LongPressMs: config.Input.Timing.LongPressMs,
                    RepeatIntervalMs: config.Input.Timing.RepeatIntervalMs,
                    Timer: oskWindow),

                // The owner of the target window as it was at the show (DW-250, ticket 10.9): a handle that names another window later gets no character.
                windowOwner: Win32ForegroundTarget.OwnerOf,

                // The same GA_ROOT check the sink makes, asked before every character (ticket 11.7, DW-250): a foreign window in front closes the keyboard with targetLost.
                isForeground: Win32ForegroundTarget.IsForeground,

                // The field of the Shell gets its characters over the bridge (AD-27).
                shellSink: bridge);
        }

        // A change of the screen (a TV turned off and on, another resolution; DW-40): an open keyboard is put again on the monitor of the shell through the queue of its
        // port, and one `displayChanged` entry says whether the shell and the window in front cover the new screen. Nothing here changes the browser window (`--kiosk`, AD-1).
        // The source starts after the port, so its first signal finds the port ready; a source that cannot start is logged and the run goes on (AD-4).
        var displayChangeSource = new SystemEventsDisplayChangeSource(log);
        var displayChangeReporter = new DisplayChangeReporter(
            displayChangeSource,
            () => Win32DisplayLayoutReader.Read(shellHwnd),
            (oskPort as WindowOskPort) is { } windowOskPort ? windowOskPort.DisplayChanged : null,
            work => app.Dispatcher.BeginInvoke(work, DispatcherPriority.Background),
            log);
        app.Exit += (_, _) => displayChangeReporter.Dispose();
        try
        {
            displayChangeSource.Start();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Error(Src, "displayChangeSourceFailed", ex);
        }

        // AudioRouter na własnym wątku MTA (AD-14, AD-15): wycisza drzewo procesów od `rootPid` z komendy.
        var audioRouter = new Win32AudioRouterPort(log, loop.Post, Paths.AudioMuteJournal);
        audioRouter.Start();

        // The last chance of an unhandled exception (AD-5): both handlers of AttachLifecycleLogging call it, so a crash does not leave a mute behind in Windows.
        _lastChanceUnmute = new LastChanceUnmute(() => audioRouter.UnmuteAllBeforeExit(LastChanceUnmute.Budget), log);

        Updater? updater = null;
        if (updateEndpoint is not null && _install is not null)
        {
            var transport = new HttpUpdateTransport(_install.CurrentVersion);
            updater = new Updater(
                updateEndpoint,
                _install.CurrentVersion,
                _install.InstallRoot,
                Paths.Staging,
                new RejectedVersionsFile(Paths.RejectedVersions).Read,
                transport,
                loop.Post,
                log,
                channel: config.Settings.Update.Channel);
            app.Exit += (_, _) =>
            {
                updater.Dispose();
                transport.Dispose();
            };
        }

        var removedProfiles = new RemovedProfileCleaner(Paths.Profiles, BrowserPreflight.IsProfileInUse, log, time);
        var preferences = new PreferencesStore(ConfigDir, load.HasTechnicalFile, load.Loaded, loop.Post, log, time, profiles: removedProfiles);

        // E01-REQ-11: the start with Windows is the trigger of the task of install.json; without that file the port never calls the scheduler.
        var autostart = new AutostartPort(_install?.TaskName, loop.Post, log);

        // AD-31: the tiles say at once that a program or Edge is missing; the checks run on a thread of their own.
        var availability = new AvailabilityPort(() => BrowserPlatform.ResolveBrowser(BrowserKind.Edge), NativeExe.Find, loop.Post, log, StoreApps.IsMissing);

        // AD-31: the program list and its icons are read on a thread of their own.
        var programList = new ProgramListPort(AppsFolderReader.Read, File.Exists, Paths.Images, loop.Post, log, time);

        // AD-29: the computers of Moonlight, from its store in HKCU, which MediaStation only reads.
        // The key of Moonlight stands in one named container while a connection runs. A crash can leave it, so it goes here: after the instance mutex
        // and before the first connection.
        var moonlightKey = new MoonlightClientKey(MoonlightClientKey.ContainerName, log);
        moonlightKey.SweepAtStart();
        var moonlightStore = new MoonlightStoreReader(Microsoft.Win32.Registry.CurrentUser, log, time);
        var moonlightGames = new MoonlightListReader(moonlightExe, log);
        var moonlightCatalog = new MoonlightCatalog(moonlightStore, Paths.MoonlightCatalog, moonlightMemory, loop.Post, log, new MoonlightHttps(moonlightKey), time, games: moonlightGames, images: Paths.Images);

        // E01-REQ-13: a change of the hour format in Windows reaches the clock of the Shell without a restart.
        var regionSource = new SystemEventsRegionSource(log, clock => loop.Post(new ClockFormatChanged(clock)));

        router = new CommandRouter(
            hosts,
            windowManager,
            audioRouter,
            new InputHubRoutingPort(routing, log, managedWindows, inputMap),
            keyInjection,
            timers,
            oskPort,
            log,
            new ApplyUpdateExecutor(
                _install,
                supervisorPid,
                Paths.Staging,
                File.Exists,
                loop.Post,
                code => app.Dispatcher.BeginInvoke(() => app.Shutdown(code)),
                log),
            updater,
            preferences,
            autostart,
            loop.Post,
            availability,
            programList,
            moonlightCatalog,
            recovery is null
                ? null
                : new ConfigRecoveryExecutor(
                    new ConfigRepair(ConfigDir, time),
                    recovery.Plan,
                    recovery.Copies,
                    loop.Post,
                    code => app.Dispatcher.BeginInvoke(() => app.Shutdown(code)),
                    log),
            moonlightProgram);

        loop.Start();
        readinessGate.Attach(
            preferences.OpenWrites,
            loop.Post,
            // AD-32: after a self-update the "Apps" entry and the shortcut still name the old version folder. Only an installed child of a
            // supervisor repairs them, after it is ready.
            _install is { } installed && supervisorPid is not null ? () => SetupMode.RefreshInstallEntry(installed, log) : null);

        // `--apply-version` reaches the child as a file in staging\ (ticket 11.11); only an installed child under a supervisor can act on it.
        if (!configError && _install is not null && supervisorPid is not null)
        {
            var versionRequests = new ApplyVersionRequestWatcher(Paths.Staging, loop.Post, log);
            try
            {
                versionRequests.Start();
                app.Exit += (_, _) => versionRequests.Dispose();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                log.Error("update", "applyVersionWatcherFailed", ex);
                versionRequests.Dispose();
            }
        }

        try
        {
            regionSource.Start();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Error(SystemSrc, "regionSourceFailed", ex);
        }

        PowerSignalReporter? reporter = null;
        PowerNotifications? notifications = null;
        InputHub? inputHub = null;
        ActionPump? actionPump = null;

        // Handler przed startem adapterów: wyjątek w konstrukcji nie może zostawić pętli bez zwolnienia.
        // Sekwencję buduje się w chwili wyjścia, bo część slotów jest `null` przy rejestracji; kolejność zna
        // TeardownSequence: najpierw hub wejścia (żadnych nowych Actions), potem pompa Actions (domyka kolejkę),
        // pompa wstrzyknięć (porzuca niewstrzyknięte komendy), ujście tekstu foreground, wspólna kolejka SendInput (jedno czekanie na wątek),
        // dalej adapter power, scheduler timerów i na końcu pętla.
        app.Exit += (_, _) => new TeardownSequence(
            inputHub,
            actionPump,
            keyInjection,
            notifications,
            reporter,
            timers,
            loop,
            windowManager,
            audioRouter,
            oskPort as IDisposable,
            foregroundText,
            inputQueue,
            preferences,
            regionSource,
            autostart,
            availability,
            programList,
            moonlightCatalog).Dispose();

        try
        {
            // Adapter po starcie pętli: pierwszy komunikat kolejki to zawsze OrchestratorStarted, a każdy
            // sygnał wybudzenia trafia już do żywej kolejki. Hook idzie na top-level HWND shella, bo
            // broadcast nie dociera do okien message-only.
            reporter = new PowerSignalReporter(log, new WakeSignalGate(time), loop.Post);
            notifications = PowerNotifications.Start(new WindowInteropHelper(window).Handle, reporter, time);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Padnięty adapter power nie może zabić startu: aplikacja żyje bez sygnałów wybudzenia.
            log.Error(SystemSrc, "powerNotificationsStartFailed", ex);
        }

        try
        {
            // InputHub po pętli i oknie: callback hooka wkłada Actions do kolejki Core, a pompa opróżnia ją
            // poza wątkiem Input (AD-2, AD-8). Sink loguje Action (poza kluczami panelu w trybie osk, ticket 8.13) i wkłada ją do kolejki Orchestratora bez czekania.
            var actionSink = new OrchestratorActionSink(log, loop.Post, routing);
            actionPump = new ActionPump(actionSink, actionSink);
            actionPump.Start();

            IForegroundProbe foregroundProbe = new ManagedForegroundProbe(new Win32ForegroundWindow(), managedWindows, (window, managed) =>
                log.Info("input", "foregroundGate", new Dictionary<string, object?>
                {
                    ["hwnd"] = window?.Hwnd,
                    ["pid"] = window?.Pid,
                    ["managed"] = managed,
                }));
            var inputPolicy = new InputPolicy(config.Input, time, routing, foregroundProbe, inputMap);
            var traceInput = Environment.GetEnvironmentVariable("MS_INPUT_TRACE") == "1";
            IInputTarget inputTarget = traceInput ? new TracingInputTarget(inputPolicy, log, routing) : inputPolicy;
            inputHub = new InputHub(inputTarget, actionPump.Queue, actionSink, time, routing, traceInput ? log : null, foregroundProbe, log);
            inputHub.Start();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Padnięty InputHub nie może zabić startu: aplikacja żyje bez pilota i klawiatury.
            log.Error(LogActionSink.Src, "inputHubStartFailed", ex);
        }
    }

    /// <summary>
    /// Host aplikacji <c>web</c> (<see cref="HostSelection"/>):
    /// <see cref="BrowserHost"/> (AD-1), czyli Edge/Chrome z CDP na loopbacku i zasoby strony z <c>page\</c> obok exe
    /// czytane przy każdym starcie (AD-13).
    /// </summary>
    private static IAppHostPort CreateWebHost(ILog log, LoadedConfig config, TimeProvider time, Action<IOrchestratorMessage> post)
    {
        log.Info(Src, "browserHostEnabled", new Dictionary<string, object?> { ["apps"] = HostSelection.BrowserApps(config.Apps).Count });
        return new BrowserHost(
            log,
            post,
            Paths.Profiles,
            Path.Combine(AppContext.BaseDirectory, "page"),
            TimeSpan.FromSeconds(config.Settings.CdpConnectTimeout),
            TimeSpan.FromSeconds(config.Settings.CdpReconnectTimeout),
            BrowserPlatform.ResolveBrowser,
            new ProcessBrowserLauncher(),
            BrowserPlatform.WindowFinder(new Win32WindowApi()),
            CdpConnector.ConnectAsync,
            // Port celu jest już sprawdzony przez BrowserHost (port aplikacji); konektor ponownie pilnuje loopbacku.
            (endpoint, token) => CdpConnector.ReconnectAsync(endpoint, endpoint.Port, token),
            CdpConnector.ListPagesAsync,
            BrowserPlatform.WindowLister(new Win32WindowApi()),
            WindowClose.Post,
            BrowserPlatform.ReadFile,
            BrowserPreflight.ReadFileVersion,
            BrowserPreflight.IsProfileInUse,
            BrowserPreflight.IsPortInUse,
            // Adopcja po restarcie (story 6.5): WMI jest wolne, BrowserHost woła je tylko w tle.
            ProcessCommandLines.Browsers,
            SystemHostProcess.Open,
            time);
    }

    /// <summary>
    /// Host of <c>moonlight</c> apps (ticket 10.3): <c>Moonlight.exe stream</c> from <c>settings.json</c> <c>moonlightExe</c> or the default installation,
    /// the SDL stream window from the process tree, <c>Moonlight.exe quit</c> on stop (then <c>WM_CLOSE</c> and a kill after the limit, AD-10). The info entry says which client the run would start.
    /// A client that still streams after a MediaStation restart is adopted by path and command line (ticket 10.7): the WMI list and
    /// <see cref="SystemHostProcess.Open"/> are the seams of that search.
    /// </summary>
    private static IAppHostPort CreateMoonlightHost(ILog log, LoadedConfig config, TimeProvider time, Action<IOrchestratorMessage> post, Func<string?> moonlightExe)
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        log.Info(Src, "moonlightHostEnabled", MoonlightCli.HostEnabledFields(config.Apps.Apps.OfType<MoonlightApp>().Count(), config.Preferences.MoonlightProgram, config.Settings.MoonlightExe, programFiles, File.Exists));
        return new MoonlightHost(
            log,
            post,
            new Win32WindowApi(),
            Win32ProcessSnapshot.ParentMap,
            moonlightExe,
            programFiles,
            File.Exists,
            () => Environment.GetEnvironmentVariables().Keys.Cast<string>().ToList(),
            SystemHostProcess.Start,
            ProcessCommandLines.All,
            SystemHostProcess.Open,
            WindowClose.Post,
            MoonlightCli.ReadClientLogLines,
            MoonlightCli.ReadClientLogLinesSince,
            time,
            MoonlightCli.WindowTimeout(config.Settings.StartingTimeout),
            TimeSpan.FromSeconds(config.Settings.StoppingTimeout));
    }

    /// <summary>
    /// Host of <c>native</c> apps (ticket 10.1): <c>Process.Start</c> of the entry's <c>exe</c>, the window from the process tree, <c>WM_CLOSE</c> on stop; <see cref="NativeExe"/> finds the file of a live process (DW-390).
    /// A live process is adopted by path and arguments, and never when it belongs to somebody else (ticket 2.11): the WMI list, the split of its command line
    /// and <see cref="ForeignProcesses"/> are the seams of that search.
    /// </summary>
    private static IAppHostPort CreateNativeHost(ILog log, LoadedConfig config, TimeProvider time, Action<IOrchestratorMessage> post, Func<string?> moonlightExe)
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return new NativeAppHost(
            log,
            post,
            new Win32WindowApi(),
            Win32ProcessSnapshot.ParentMap,
            ProcessCommandLines.All,
            SystemHostProcess.Start,
            SystemHostProcess.Open,
            WindowClose.Post,
            time,
            HostWindow.Timeout(config.Settings.StartingTimeout),
            TimeSpan.FromSeconds(config.Settings.StoppingTimeout),
            WindowsCommandLine.Arguments,
            new ForeignProcesses(Paths.Profiles, () => moonlightExe() ?? MoonlightCli.DefaultExecutable(programFiles), Environment.ProcessId, DesktopShell.ProcessId),
            NativeExe.Find,
            ProcessElevation.Read,
            StoreApps.Activate,
            StoreApps.IsMissing,
            pid => new Win32ProcessIdentity().TryGet(pid)?.Exe);
    }

    // Set once the AudioRouter exists; a crash before that has nothing muted to undo.
    private static volatile LastChanceUnmute? _lastChanceUnmute;

    private static void AttachLifecycleLogging(Application app, ILog log, DispatcherExceptionLog dispatcherExceptions)
    {
        AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
        {
            // A dying process must not leave the cursor confined to the keyboard window (AD-8, ticket 8.6); this runs before any early return below.
            if (e.IsTerminating)
            {
                MediaStation.App.Platform.Input.PointerInput.ReleaseOnCrash();
            }

            // Wyjątek z Dispatchera jest już zalogowany: AppDomain nie dopisuje drugiego wpisu dla tego samego obiektu.
            if (e.ExceptionObject is Exception logged && dispatcherExceptions.TryConsume(logged))
            {
                return;
            }

            var data = new Dictionary<string, object?> { ["isTerminating"] = e.IsTerminating };
            if (e.ExceptionObject is not Exception)
            {
                data["exceptionObject"] = e.ExceptionObject?.ToString();
            }

            log.Error(Src, "unhandledException", e.ExceptionObject as Exception, data);

            // After the entry, so a log that gets stuck cannot take the unmuting with it; the budget bounds the wait (a dispatcher exception already ran it).
            if (e.IsTerminating)
            {
                _lastChanceUnmute?.Run();
            }
        };

        // Bez `Handled = true`: logujemy i zostawiamy domyślne zachowanie WPF (crash, restart przez --supervise).
        app.DispatcherUnhandledException += (_, e) =>
        {
            dispatcherExceptions.Mark(e.Exception);
            log.Error(Src, "dispatcherUnhandledException", e.Exception);

            // The exception stays unhandled and ends the process, so this is the last moment to unmute (AD-5).
            _lastChanceUnmute?.Run();
        };

        TaskScheduler.UnobservedTaskException += (_, e) => log.Error(Src, "unobservedTaskException", e.Exception);
    }

    /// <summary>
    /// Wpis <c>stop</c> rejestrujemy po <see cref="StartRun"/> (i po handlerze teardownu wejścia), bo .NET woła
    /// <c>Application.Exit</c> w kolejności subskrypcji: pompa domyka wtedy kolejkę Actions przed <c>stop</c>.
    /// Ścieżka wczesnego wyjścia nie ma łańcucha wejścia, więc rejestruje go tuż przed <c>Shutdown</c>.
    /// </summary>
    private static void AttachStopLogging(Application app, ILog log)
    {
        app.Exit += (_, e) => log.Info(Src, "stop", new Dictionary<string, object?> { ["exitCode"] = e.ApplicationExitCode });
    }

    /// <summary>
    /// The installation of the running exe (AD-17): the folder it runs from is the version folder, its parent is the install root. <c>null</c> when
    /// <c>install.json</c> is missing, so such an exe never switches versions.
    /// </summary>
    private static InstallContext? InstallContextFor(DataRootResolution.Resolved resolved, string baseDirectory)
    {
        if (resolved.Install is not { } info)
        {
            return null;
        }

        var versionDir = baseDirectory.TrimEnd('\\', '/');
        var installRoot = Path.GetDirectoryName(versionDir);
        return installRoot is null ? null : new InstallContext(installRoot, Path.GetFileName(versionDir), info.TaskName);
    }

    /// <summary>
    /// The data root of this process (AD-17): <c>install.json</c> beside the version folder, read once and resolved with the local data folder.
    /// The regular start and `--check-config` without a folder both call it, so there is one place that reads <c>install.json</c>.
    /// </summary>
    private static DataRootResolution ResolveDataRoot()
    {
        var installFile = InstallFileReader.Read(InstallFileReader.PathBesideVersionFolder(AppContext.BaseDirectory));
        return DataRootResolution.Resolve(installFile, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    }

    private static void ReportVersion(Application app)
    {
        Console.Out.WriteLine(AppVersion() ?? "unknown");
        Console.Out.Flush();
        app.Shutdown((int)ExitCode.Ok);
    }

    private static string? AppVersion()
    {
        var assembly = typeof(CompositionRoot).Assembly;
        return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString();
    }
}
