using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using MediaStation.App.Hosts;
using MediaStation.App.Hosts.Browser;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using Microsoft.Extensions.Time.Testing;
using CloseResolved = MediaStation.Core.Orchestrator.CloseResolved;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using OrchestratorResult = MediaStation.Core.Orchestrator.OrchestratorResult;
using PauseResolved = MediaStation.Core.Orchestrator.PauseResolved;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    /// <summary>Zegar testu, który pamięta chwile zarejestrowanych timerów, żeby krok zegara nie wyprzedził <c>Task.Delay</c> pętli.</summary>
    private sealed class TimerRecordingTime(DateTimeOffset start) : FakeTimeProvider(start)
    {
        private readonly ConcurrentDictionary<DateTimeOffset, byte> _due = new();
        private readonly ConcurrentDictionary<RecordedTimer, DateTimeOffset> _active = new();

        public bool HasTimerDueAt(DateTimeOffset at) => _due.ContainsKey(at);

        /// <summary>
        /// A timer that was created with this due time is not disposed. A later <c>Change</c> is not tracked, and a timer that fired stays here until
        /// its disposal. The host waits create one timer for each deadline and dispose it when the wait ends (DW-583).
        /// </summary>
        public bool HasActiveTimerDueAt(DateTimeOffset at) => _active.Any(timer => timer.Value == at);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var due = GetUtcNow() + dueTime;
            var timer = new RecordedTimer(this, base.CreateTimer(callback, state, dueTime, period));
            _active[timer] = due;
            _due[due] = 0;
            return timer;
        }

        /// <summary>The timer of the fake clock; its disposal ends its entry in <see cref="HasActiveTimerDueAt"/>.</summary>
        private sealed class RecordedTimer(TimerRecordingTime time, ITimer inner) : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => inner.Change(dueTime, period);

            public void Dispose()
            {
                inner.Dispose();
                time._active.TryRemove(this, out _);
            }

            public async ValueTask DisposeAsync()
            {
                await inner.DisposeAsync();
                time._active.TryRemove(this, out _);
            }
        }
    }

    private sealed class Harness : IDisposable
    {
        public static readonly DateTimeOffset T0 = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);
        private readonly ConcurrentQueue<IOrchestratorMessage> _posted = new();
        private readonly ConcurrentQueue<Uri> _reconnectEndpoints = new();
        private readonly ConcurrentQueue<DateTimeOffset> _reconnectAt = new();
        private readonly ConcurrentQueue<(string, bool)> _profileChecks = new();
        private readonly ConcurrentQueue<int> _portChecks = new();
        private readonly ConcurrentQueue<string> _versionReads = new();
        private readonly ConcurrentQueue<KeyValuePair<int, string>> _commandLines = new();
        private readonly ConcurrentDictionary<int, bool> _windowless = new();
        private readonly ConcurrentQueue<int> _opened = new();
        private readonly ConcurrentQueue<long> _closedWindows = new();
        private int _connectCalls;
        private int _pageReads;
        private int _commandLineScans;

        /// <summary>The page targets of a website tile per port; <c>null</c> is a read that failed. By default the one target of the main page.</summary>
        public volatile Func<int, IReadOnlyList<Uri>?> Pages;

        /// <summary>The browser windows of a process tree, the topmost first; <c>null</c> (also from the func) gives the one window of the harness.</summary>
        public volatile Func<int, IReadOnlyList<long>?>? Windows;

        /// <summary>The handles that got <c>WM_CLOSE</c>.</summary>
        public IReadOnlyList<long> ClosedWindows => _closedWindows.ToArray();

        public int PageReads => Volatile.Read(ref _pageReads);

        public bool ConnectedWebsite { get; private set; }

        public Harness(
            Func<BrowserKind, string?>? resolve = null,
            Func<int, WindowInfo?>? findWindow = null,
            Func<int, CancellationToken, Task<ICdpTransport?>>? connect = null,
            Func<Uri, CancellationToken, Task<ICdpTransport?>>? reconnect = null,
            WebApp? app = null,
            IBrowserProcessLauncher? launcher = null,
            IReadOnlyList<AppEntry>? apps = null)
        {
            Pages = port => [new Uri($"ws://127.0.0.1:{port}/devtools/page/{FakeTransport.TargetId}")];
            Files[RuntimePath] = "(config) => {}";
            Files[WebsiteScriptPath] = "(config) => {}";
            Files[ManifestPath] = ManifestJson;
            Launcher = new FakeLauncher(Process);
            bool HasWindow(int pid) =>
                Launcher.Processes.Any(p => p.Id == pid) || (Orphans.ContainsKey(pid) && !_windowless.ContainsKey(pid));
            Host = new BrowserHost(
                Log,
                message =>
                {
                    // Runner first, then `PostedAll`: smoke tests read a fact in `PostedAll` as already in the runner's channel (DW-149).
                    BeforePost?.Invoke(message);
                    _posted.Enqueue(message);
                },
                ProfilesDir,
                PageDir,
                TimeSpan.FromSeconds(15),
                // Jak domyślne `cdpReconnectTimeout` z Settings.
                TimeSpan.FromSeconds(30),
                resolve ?? (_ => Exe),
                launcher ?? Launcher,
                // Każdy uruchomiony (i osierocony z oknem) proces ma własne okno: 4242 → 0x1234, 4243 → 0x1235…
                findWindow ?? (pid => HasWindow(pid) ? Window with { Hwnd = Window.Hwnd + pid - Process.Id, Pid = pid } : null),
                (port, website, token) =>
                {
                    Interlocked.Increment(ref _connectCalls);
                    ConnectedPort = port;
                    ConnectedWebsite = website;
                    return connect is null ? Task.FromResult<ICdpTransport?>(Transport) : connect(port, token);
                },
                (endpoint, token) =>
                {
                    // Próba jest liczona przed powrotem: test może przesunąć zegar, gdy tylko widzi jej numer.
                    _reconnectEndpoints.Enqueue(endpoint);
                    _reconnectAt.Enqueue(Time.GetUtcNow());
                    if (reconnect is not null)
                    {
                        return reconnect(endpoint, token);
                    }

                    return Task.FromResult<ICdpTransport?>(Reconnects.TryDequeue(out var next) ? next : null);
                },
                (port, token) =>
                {
                    Interlocked.Increment(ref _pageReads);
                    return Task.FromResult(Pages(port));
                },
                pid => Windows?.Invoke(pid)
                    ?? (HasWindow(pid) ? [Window.Hwnd + pid - Process.Id] : []),
                hwnd =>
                {
                    _closedWindows.Enqueue(hwnd);
                    return true;
                },
                path => Files.TryGetValue(path, out var text) ? text : null,
                path =>
                {
                    _versionReads.Enqueue(path);
                    return ExeVersion;
                },
                dir =>
                {
                    _profileChecks.Enqueue((dir, Process.HasExited));
                    return ProfileHeld;
                },
                port =>
                {
                    _portChecks.Enqueue(port);
                    return PortHeld || BusyPorts.ContainsKey(port);
                },
                () =>
                {
                    Interlocked.Increment(ref _commandLineScans);
                    return CommandLinesThrow is { } thrown ? throw thrown : _commandLines.ToArray();
                },
                pid =>
                {
                    _opened.Enqueue(pid);
                    return Orphans.TryGetValue(pid, out var orphan) && !orphan.HasExited ? orphan : null;
                },
                Time);
            Host.SetRegistry(new SetAppRegistry(0) { Entries = [.. apps ?? [app ?? Netflix]] });
        }

        /// <summary>PID korzenia przeglądarki, która przeżyła restart MediaStation (domyślnie: brak takich procesów).</summary>
        public const int OrphanPid = 7000;

        /// <summary>Okno osieroconego korzenia według reguły okien harnessu (0x1234 dla PID 4242); stała, bo pola statyczne obu klas odwołują się do siebie.</summary>
        public const long OrphanHwnd = 0x1234 + OrphanPid - 4242;

        /// <summary>Linia poleceń przeglądarki uruchomionej przez BrowserHost (AD-1) z danym portem CDP i profilem.</summary>
        public static string BrowserLine(int? cdpPort = 9222, string? profileDir = null) =>
            $"\"{Exe}\" \"--user-data-dir={profileDir ?? ProfileDir}\""
            + (cdpPort is { } port ? $" --remote-debugging-port={port}" : string.Empty)
            + " --no-first-run --no-default-browser-check --autoplay-policy=no-user-gesture-required --kiosk about:blank";

        /// <summary>Żywe procesy widoczne dla seamu otwierania procesu (adopcja).</summary>
        public ConcurrentDictionary<int, FakeProcess> Orphans { get; } = new();

        /// <summary>Wyjątek rzucany przez seam linii poleceń (padnięte WMI).</summary>
        public volatile Exception? CommandLinesThrow;

        /// <summary>Liczba odczytów linii poleceń (sonda nie jest ponawiana).</summary>
        public int CommandLineScans => Volatile.Read(ref _commandLineScans);

        public IReadOnlyList<int> Opened => _opened.ToArray();

        /// <summary>Dodaje żywy proces z linią poleceń (domyślnie korzeń z profilem i portem aplikacji) i oknem.</summary>
        public FakeProcess AddOrphan(int pid = OrphanPid, string? commandLine = null, bool window = true)
        {
            var process = new FakeProcess(pid);
            Orphans[pid] = process;
            if (!window)
            {
                _windowless[pid] = true;
            }

            _commandLines.Enqueue(new KeyValuePair<int, string>(pid, commandLine ?? BrowserLine()));
            return process;
        }

        /// <summary>Linia poleceń procesu bez obiektu procesu (np. cudzy profil).</summary>
        public void AddCommandLine(int pid, string commandLine) =>
            _commandLines.Enqueue(new KeyValuePair<int, string>(pid, commandLine));

        /// <summary><c>FileVersion</c> binarki zwracane przez seam (domyślnie zgodne z <c>product</c> transportu).</summary>
        public volatile string? ExeVersion = CurrentVersion;

        /// <summary>Profil trzymany przez inny proces (<c>lockfile</c>).</summary>
        public volatile bool ProfileHeld;

        /// <summary>Port CDP zajęty przez inny nasłuch.</summary>
        public volatile bool PortHeld;

        /// <summary>The ports with a listener, besides <see cref="PortHeld"/> for all of them.</summary>
        public ConcurrentDictionary<int, bool> BusyPorts { get; } = new();

        /// <summary>Kontrole profilu: katalog i to, czy pierwszy proces przeglądarki już się zakończył.</summary>
        public IReadOnlyList<(string Dir, bool FirstExited)> ProfileChecks => _profileChecks.ToArray();

        public IReadOnlyList<int> PortChecks => _portChecks.ToArray();

        public IReadOnlyList<string> VersionReads => _versionReads.ToArray();

        public TimerRecordingTime Time { get; } = new(T0);

        public RecordingLog Log { get; } = new();

        public ConcurrentDictionary<string, string> Files { get; } = new(StringComparer.Ordinal);

        public FakeProcess Process { get; } = new();

        public FakeLauncher Launcher { get; }

        public FakeTransport Transport { get; } = new();

        public BrowserHost Host { get; }

        public int ConnectedPort { get; private set; }

        public int ConnectCalls => Volatile.Read(ref _connectCalls);

        /// <summary>Kolejne odpowiedzi seamu reconnectu: transport albo <c>null</c> (nieudana próba); pusta = <c>null</c>.</summary>
        public ConcurrentQueue<FakeTransport?> Reconnects { get; } = new();

        public IReadOnlyList<Uri> ReconnectEndpoints => _reconnectEndpoints.ToArray();

        public int ReconnectAttempts => _reconnectAt.Count;

        /// <summary>Chwile prób reconnectu na zegarze testu.</summary>
        public IReadOnlyList<DateTimeOffset> ReconnectAt => _reconnectAt.ToArray();

        /// <summary>
        /// Fakty hosta bez <see cref="PageSessionReady"/>, <see cref="PageHelloAccepted"/>, <see cref="PageScreenReported"/>, <see cref="PageMediaReported"/>, <see cref="BrowserVersionConfirmed"/> i <see cref="PageActionAnswered"/>, które liczą testy
        /// cyklu życia; gotowość sesji sprawdza <see cref="SessionReadyCount"/> i <see cref="PostedWithSessionReady"/>, a fakty trybu <c>--smoke</c> <see cref="PostedAll"/>.
        /// </summary>
        public IReadOnlyList<IOrchestratorMessage> Posted => _posted.Where(message => message is not (PageSessionReady or PageHelloAccepted or PageScreenReported or PageMediaReported or BrowserVersionConfirmed or PageActionAnswered)).ToArray();

        /// <summary>Fakty hosta bez <see cref="PageHelloAccepted"/>, <see cref="PageScreenReported"/>, <see cref="PageMediaReported"/>, <see cref="BrowserVersionConfirmed"/> i <see cref="PageActionAnswered"/>, w kolejności wysłania.</summary>
        public IReadOnlyList<IOrchestratorMessage> PostedWithSessionReady => _posted.Where(message => message is not (PageHelloAccepted or PageScreenReported or PageMediaReported or BrowserVersionConfirmed or PageActionAnswered)).ToArray();

        /// <summary>Wszystkie fakty hosta w kolejności wysłania.</summary>
        public IReadOnlyList<IOrchestratorMessage> PostedAll => _posted.ToArray();

        /// <summary>Liczba <see cref="PageSessionReady"/> wysłanych przez hosta.</summary>
        public int SessionReadyCount => _posted.Count(message => message is PageSessionReady);

        /// <summary>Wołane na wątku hosta przed zapisem faktu (np. żeby zatrzymać wysyłkę i zbadać wyścig).</summary>
        public volatile Action<IOrchestratorMessage>? BeforePost;

        public Task WaitPosted(int count) => Eventually(() => Posted.Count >= count);

        public Task WaitSessionReady(int count) => Eventually(() => SessionReadyCount >= count);

        public async Task<LogEntry> WaitLog(string msg)
        {
            await Eventually(() => Log.Entries.Any(e => e.Msg == msg));
            return Log.Entries.First(e => e.Msg == msg);
        }

        public void Dispose()
        {
            Process.Exit(0);
            foreach (var process in Launcher.Processes)
            {
                process.Exit(0);
            }

            foreach (var orphan in Orphans.Values)
            {
                orphan.Exit(0);
            }

            Transport.Dispose();
            foreach (var transport in Reconnects)
            {
                transport?.Dispose();
            }
        }
    }

    /// <summary>
    /// Pompa J4 (story 6.7): prawdziwy Orchestrator i prawdziwy BrowserHost harnessu w jednej pętli testu. Wynik kroku
    /// wysyła <see cref="StartApp"/>, <see cref="StopApp"/> i <see cref="SendPageAction"/> do hosta (pozostałe komendy nie mają tu wykonawcy), a fakty
    /// hosta wracają do Orchestratora w kolejności wysłania. Stan kafelka jest zbierany po każdej zmianie, tak jak
    /// <c>appStateChanged</c> w pętli App. <see cref="SendPagePrepareClose"/> od razu dostaje <see cref="PageCloseReady"/>, bo strona harnessu nie odpowiada,
    /// a te testy dotyczą stopu; dostarczenie sprawdza <c>BrowserHostTests.Transport</c>.
    /// </summary>
    private sealed class J4Pump(Harness h, CoreOrchestrator? orchestrator = null)
    {
        private readonly CoreOrchestrator _orchestrator = orchestrator ?? OrchestratorTestSupport.Started().Orchestrator;

        /// <summary>Kolejne różne stany kafelka z wyników kroków (bez stanu z zimnego startu).</summary>
        public List<AppLifecycleState> States { get; } = [];

        public AppLifecycleState State => States[^1];

        /// <summary>Komendy stopu wysłane do hosta, w kolejności.</summary>
        public List<StopApp> Stops { get; } = [];

        /// <summary>Liczba faktów hosta podanych już Orchestratorowi.</summary>
        public int Fed { get; private set; }

        /// <summary>
        /// <c>prepareClose</c> goes to the real host (its result is a host fact to feed) instead of an immediate <see cref="PageCloseReady"/>,
        /// so a test sees the host's <c>pagePrepareCloseDropped</c> entry and the Orchestrator's release by that fact.
        /// </summary>
        public bool RealPrepareClose { get; init; }

        /// <summary><c>prepareClose</c> commands sent by the Orchestrator, in order.</summary>
        public List<SendPagePrepareClose> Prepares { get; } = [];

        /// <summary>Keys for the page sent by the Orchestrator, in order; each goes to the real host like in the App loop.</summary>
        public List<SendPageAction> Actions { get; } = [];

        /// <summary>The Orchestrator's <see cref="CloseResolved"/> of each step, in order (the loop logs them as <c>closeResolved</c>).</summary>
        public List<CloseResolved> Closes { get; } = [];

        /// <summary>
        /// <c>pause</c> and <c>back</c> go to the real host like in the App loop (DW-189); without it they have no executor here and
        /// the leave waits for its deadline.
        /// </summary>
        public bool RealPauseAndBack { get; init; }

        /// <summary><c>pause</c> and <c>back</c> commands sent by the Orchestrator, in order.</summary>
        public List<Command> PausesAndBacks { get; } = [];

        /// <summary>The Orchestrator's <see cref="PauseResolved"/> of each step, in order (the loop logs them as <c>pauseResolved</c>).</summary>
        public List<PauseResolved> PauseResolutions { get; } = [];

        public OrchestratorResult Handle(IOrchestratorMessage message)
        {
            var result = _orchestrator.Handle(message);
            if (result.Snapshot is { } snapshot)
            {
                var state = OrchestratorTestSupport.StateOf(snapshot, AppId);
                if (States.Count == 0 || States[^1] != state)
                {
                    States.Add(state);
                }
            }

            if (result.CloseResolved is { } close)
            {
                Closes.Add(close);
            }

            if (result.PauseResolved is { } pauseResolved)
            {
                PauseResolutions.Add(pauseResolved);
            }

            foreach (var command in result.Commands)
            {
                switch (command)
                {
                    case StartApp start:
                        h.Host.Start(start);
                        break;
                    case StopApp stop:
                        Stops.Add(stop);
                        h.Host.Stop(stop);
                        break;
                    case SendPageAction action:
                        Actions.Add(action);
                        h.Host.SendAction(action);
                        break;
                    case SendPagePause pause when RealPauseAndBack:
                        PausesAndBacks.Add(pause);
                        h.Host.SendPause(pause);
                        break;
                    case SendPageBack back when RealPauseAndBack:
                        PausesAndBacks.Add(back);
                        h.Host.SendBack(back);
                        break;
                    case SendPagePrepareClose prepare:
                        Prepares.Add(prepare);
                        if (RealPrepareClose)
                        {
                            h.Host.SendPrepareClose(prepare);
                        }
                        else
                        {
                            Handle(new PageCloseReady(prepare.AppId, prepare.CmdId));
                        }

                        break;
                }
            }

            return result;
        }

        /// <summary>
        /// Podaje Orchestratorowi fakty hosta po kolei, aż łącznie <paramref name="total"/>; każdy czeka na swoje wysłanie,
        /// bo dopiero podany fakt (np. <see cref="ProcessExited"/> stopu) może zlecić hostowi następną komendę.
        /// </summary>
        public async Task<IReadOnlyList<OrchestratorResult>> Feed(int total)
        {
            var results = new List<OrchestratorResult>();
            while (Fed < total)
            {
                await h.WaitPosted(Fed + 1);
                results.Add(Handle(h.Posted[Fed]));
                Fed++;
            }

            return results;
        }

        /// <summary>LaunchApp z kafelka i dwa fakty startu (okno, potwierdzenie): kafelek w <c>Foreground</c>.</summary>
        public async Task Launch()
        {
            Handle(new LaunchApp(AppId));
            await Feed(Fed + 2);
            Assert.Equal(AppLifecycleState.Foreground, State);
        }

        /// <summary>
        /// Host nie wysyła już nic poza podanymi faktami (żadnego drugiego stopu, startu ani awarii). Zegar testu idzie
        /// najpierw 60 s naprzód, za każdy termin hosta (reconnect 30 s, łączenie CDP 15 s, czekanie stopu 3 s i 5 s),
        /// żeby spóźniony fakt na fałszywym czasie też został zauważony.
        /// </summary>
        public async Task AssertQuiet()
        {
            h.Time.Advance(TimeSpan.FromSeconds(60));
            await Task.Delay(200, Ct);
            Assert.Equal(Fed, h.Posted.Count);
        }
    }

    /// <summary>Pierwszy start dostaje <see cref="Harness.Process"/>, każdy kolejny świeży proces z następnym PID.</summary>
    private sealed class FakeLauncher(FakeProcess first) : IBrowserProcessLauncher
    {
        private readonly object _gate = new();
        private readonly List<(string Exe, IReadOnlyList<string> Args)> _starts = [];
        private readonly List<FakeProcess> _processes = [];

        public volatile bool ReturnNull;

        public IReadOnlyList<(string Exe, IReadOnlyList<string> Args)> Starts
        {
            get { lock (_gate) { return _starts.ToArray(); } }
        }

        public IReadOnlyList<FakeProcess> Processes
        {
            get { lock (_gate) { return _processes.ToArray(); } }
        }

        public IHostProcess? Start(string executable, IReadOnlyList<string> arguments)
        {
            lock (_gate)
            {
                _starts.Add((executable, arguments));
                if (ReturnNull)
                {
                    return null;
                }

                var process = _processes.Count == 0 ? first : new FakeProcess(first.Id + _processes.Count);
                _processes.Add(process);
                return process;
            }
        }
    }

    private sealed class FakeProcess(int id = 4242) : IHostProcess
    {
        private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _closeCalls;
        private int _killCalls;
        private int _timedWaits;
        private int? _exitCode;

        /// <summary>Okno ignoruje łagodne zamknięcie (zawieszony renderer, dialog <c>beforeunload</c>).</summary>
        public volatile bool IgnoreClose;

        /// <summary>Zabicie drzewa nie kończy korzenia od razu (wyjście dopiero przez <see cref="Exit"/>).</summary>
        public volatile bool IgnoreKill;

        /// <summary>Proces już nie żyje, ale watcher wyjścia jeszcze tego nie widział (okno tuż przed <see cref="ProcessExited"/>).</summary>
        public volatile bool ExitedUnseen;

        public int Id => id;

        public void Dispose()
        {
        }

        public bool HasExited => ExitedUnseen || _exited.Task.IsCompleted;

        public int? ExitCode => HasExited ? _exitCode : null;

        public int CloseCalls => Volatile.Read(ref _closeCalls);

        public int KillCalls => Volatile.Read(ref _killCalls);

        /// <summary>Oczekiwania z tokenem, który da się anulować (okno łaski Stopu, nie watcher wyjścia).</summary>
        public int TimedWaits => Volatile.Read(ref _timedWaits);

        public Task WaitForExitAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.CanBeCanceled)
            {
                Interlocked.Increment(ref _timedWaits);
            }

            return _exited.Task.WaitAsync(cancellationToken);
        }

        public void CloseMainWindow()
        {
            Interlocked.Increment(ref _closeCalls);
            if (!IgnoreClose)
            {
                Exit(0);
            }
        }

        public void KillTree()
        {
            Interlocked.Increment(ref _killCalls);
            if (!IgnoreKill)
            {
                Exit(1);
            }
        }

        public void Exit(int code)
        {
            if (!_exited.Task.IsCompleted)
            {
                _exitCode = code;
                _exited.TrySetResult();
            }
        }
    }

    /// <summary>Transport CDP w pamięci: zapisuje wysłane wiadomości i sam odpowiada na każde żądanie.</summary>
    private sealed class FakeTransport : ICdpTransport
    {
        public const string TargetId = "5F1C0A";

        private readonly Channel<string> _incoming = Channel.CreateUnbounded<string>();
        private readonly ConcurrentQueue<JsonElement> _sent = new();
        private readonly ConcurrentQueue<string> _held = new();
        private int _delivered;

        public volatile string? FailMethod;

        /// <summary>Metoda, na którą odpowiedź czeka na <see cref="ReleaseHeld"/> (zawieszony cel albo wolna sieć).</summary>
        public volatile string? HoldMethod;

        /// <summary>The method whose reply is pushed only after <see cref="ReplyDelay"/> of real time: the receive loop answers late, as it does under load, with no artificial clock involved (backlog-44, DW-520).</summary>
        public volatile string? DelayMethod;

        /// <summary>Real time that passes before the reply of <see cref="DelayMethod"/> is pushed.</summary>
        public TimeSpan ReplyDelay = TimeSpan.FromMilliseconds(200);

        /// <summary>Replies waiting for <see cref="ReleaseHeld"/>; a request shows in <see cref="Sent"/> before its reply is held, so wait on this before releasing.</summary>
        public int HeldCount => _held.Count;

        /// <summary>Wyjątek rzucany przez wysyłkę (zamknięty socket), zanim cokolwiek zostanie zapisane.</summary>
        public volatile Exception? SendThrows;

        /// <summary>Zapis kończy się dopiero z tym zadaniem (wolny socket), więc <c>_sendGate</c> sesji zostaje zajęty.</summary>
        public volatile Task? PendingWrite;

        public volatile string NavigateResult = "{\"frameId\":\"F1\",\"loaderId\":\"L1\"}";

        /// <summary><c>loaderId</c> głównej ramki w odpowiedzi na <c>Page.getFrameTree</c>, ustalany w chwili wysłania żądania.</summary>
        public volatile string FrameLoaderId = "L1";

        /// <summary>The main frame <c>url</c> in the <c>Page.getFrameTree</c> reply (by default a page of the app, AD-10), read when the request is sent.</summary>
        public volatile string FrameUrl = "https://www.netflix.com/browse";

        /// <summary>The main frame <c>unreachableUrl</c> in the <c>Page.getFrameTree</c> reply (a network error page, DW-204); absent when <c>null</c>.</summary>
        public volatile string? FrameUnreachableUrl;

        /// <summary>Cały wynik <c>Page.getFrameTree</c> (zły kształt odpowiedzi) zamiast drzewa z <see cref="FrameLoaderId"/>.</summary>
        public volatile string? FrameTreeResult;

        /// <summary>The result of <c>Page.getNavigationHistory</c>, read when the request is sent.</summary>
        public volatile string HistoryResult = "{\"currentIndex\":0,\"entries\":[]}";

        /// <summary>The result of <c>Browser.getWindowForTarget</c>: by default the window 1 in full screen.</summary>
        public volatile string WindowResult = "{\"windowId\":1,\"bounds\":{\"windowState\":\"fullscreen\"}}";

        /// <summary>The method that closes the channel instead of an answer (a page that goes while it handles <c>Page.close</c>).</summary>
        public volatile string? CloseMethod;

        /// <summary>Wynik <c>Browser.getVersion</c> (jak z Edge 156 na UM760).</summary>
        public volatile string VersionResult = "{\"protocolVersion\":\"1.3\",\"product\":\"Edg/" + CurrentVersion + "\",\"revision\":\"@x\",\"userAgent\":\"Mozilla/5.0\",\"jsVersion\":\"15.6\"}";

        /// <summary>Wynik <c>Runtime.evaluate</c>: domyślnie strona odpowiada <c>handled</c>.</summary>
        public volatile string EvaluateResult = "{\"result\":{\"type\":\"string\",\"value\":\"handled\"}}";

        /// <summary>Wyniki kolejnych <c>Runtime.evaluate</c> przed <see cref="EvaluateResult"/> (np. pytanie adopcji, potem akcja).</summary>
        public ConcurrentQueue<string> EvaluateResults { get; } = new();

        /// <summary>Odpowiedź tylko na pierwsze <c>Runtime.evaluate</c> czeka na <see cref="ReleaseFirstEvaluate"/>; kolejne idą od razu.</summary>
        public volatile bool HoldFirstEvaluate;

        private string? _heldEvaluate;
        private int _evaluates;

        public Uri Endpoint { get; init; } = new($"ws://127.0.0.1:9222/devtools/page/{TargetId}");

        /// <summary>
        /// Dispose nie kończy kanału: pętla odbioru starej sesji dalej dostarcza zdarzenia (wyścig zwolnienia z
        /// wiadomością w drodze). Kanał kończy dopiero <see cref="Close"/>.
        /// </summary>
        public volatile bool DeliverAfterDispose;

        public bool Disposed { get; private set; }

        public IReadOnlyList<JsonElement> Sent => _sent.ToArray();

        public string[] Methods() => Sent.Select(m => m.GetProperty("method").GetString()!).ToArray();

        public Task SendAsync(string message, CancellationToken cancellationToken)
        {
            if (SendThrows is { } thrown)
            {
                throw thrown;
            }

            using var document = JsonDocument.Parse(message);
            var root = document.RootElement.Clone();
            _sent.Enqueue(root);
            var id = root.GetProperty("id").GetInt64();
            var method = root.GetProperty("method").GetString();
            var reply = method == FailMethod
                ? "\"error\":{\"code\":-32000,\"message\":\"nope\"}"
                : method == "Page.navigate"
                    ? "\"result\":" + NavigateResult
                    : method == "Browser.getVersion"
                        ? "\"result\":" + VersionResult
                        : method == "Page.getFrameTree"
                            ? "\"result\":" + (FrameTreeResult ?? "{\"frameTree\":{\"frame\":{\"id\":\"main\",\"loaderId\":\"" + FrameLoaderId + "\",\"url\":" + JsonSerializer.Serialize(FrameUrl) + (FrameUnreachableUrl is { } unreachable ? ",\"unreachableUrl\":" + JsonSerializer.Serialize(unreachable) : string.Empty) + "}}}")
                            : method == "Runtime.evaluate"
                                ? (EvaluateResults.TryDequeue(out var queued) && queued.StartsWith("\"error\"", StringComparison.Ordinal)
                                    ? queued
                                    : "\"result\":" + (queued ?? EvaluateResult))
                                : method == "Page.getNavigationHistory"
                                    ? "\"result\":" + HistoryResult
                                    : method == "Browser.getWindowForTarget"
                                        ? "\"result\":" + WindowResult
                                        : "\"result\":{}";
            var response = "{\"id\":" + id + "," + reply + "}";
            if (method == CloseMethod)
            {
                Close();
            }
            else if (method == "Runtime.evaluate" && Interlocked.Increment(ref _evaluates) == 1 && HoldFirstEvaluate)
            {
                Volatile.Write(ref _heldEvaluate, response);
            }
            else if (method == HoldMethod)
            {
                _held.Enqueue(response);
            }
            else if (method == DelayMethod)
            {
                _ = Task.Delay(ReplyDelay).ContinueWith(_ => Push(response), TaskScheduler.Default);
            }
            else
            {
                Push(response);
            }

            return PendingWrite ?? Task.CompletedTask;
        }

        /// <summary>Wysyła wstrzymane odpowiedzi na <see cref="HoldMethod"/>, w kolejności żądań.</summary>
        public void ReleaseHeld()
        {
            while (_held.TryDequeue(out var response))
            {
                Push(response);
            }
        }

        /// <summary>Wysyła wstrzymaną odpowiedź na pierwsze <c>Runtime.evaluate</c> (<see cref="HoldFirstEvaluate"/>).</summary>
        public void ReleaseFirstEvaluate()
        {
            if (Interlocked.Exchange(ref _heldEvaluate, null) is { } response)
            {
                Push(response);
            }
        }

        /// <summary>Wiadomości oddane pętli odbioru (po każdej poprzednia jest już w pełni obsłużona).</summary>
        public int Delivered => Volatile.Read(ref _delivered);

        public async Task<string?> ReceiveAsync()
        {
            while (await _incoming.Reader.WaitToReadAsync())
            {
                if (_incoming.Reader.TryRead(out var message))
                {
                    Interlocked.Increment(ref _delivered);
                    return message;
                }
            }

            return null;
        }

        public void Push(string json) => _incoming.Writer.TryWrite(json);

        public void PushBinding(string name, string payload) =>
            Push(JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["method"] = "Runtime.bindingCalled",
                ["params"] = new Dictionary<string, object> { ["name"] = name, ["payload"] = payload, ["executionContextId"] = 1 },
            }));

        public void Close() => _incoming.Writer.TryComplete();

        public void Dispose()
        {
            Disposed = true;
            if (!DeliverAfterDispose)
            {
                Close();
            }
        }
    }
}
