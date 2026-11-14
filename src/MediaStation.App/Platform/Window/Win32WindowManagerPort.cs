using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Prawdziwy WindowManager (AD-15): jedyny kod zmieniający widoczność, Z-order i foreground okien. <see cref="Execute"/>
/// tylko kolejkuje komendę i budzi wątek <c>window-manager</c> przez <c>PostThreadMessage</c>, więc pętla Orchestratora
/// nigdy nie woła Win32. Wątek ma własną pętlę komunikatów (kolejka wątku jest potrzebna do <c>AttachThreadInput</c>)
/// i wykonuje komendy przez <see cref="WindowCommandExecutor"/>. Wyjątki są łapane na granicy (AD-4).
/// </summary>
internal sealed class Win32WindowManagerPort : IWindowManagerPort, IOskWindowVisibility, IDisposable
{
    /// <summary>
    /// Okres sondy foreground (DW-61). Na bezczynnym wątku WindowManagera i bez blokady oceny cicha zmiana jest oceniona po
    /// najwyżej tej wartości plus <c>foregroundSettleMs</c>. To nie jest granica ogólna: <c>WM_TIMER</c> czeka na kolejkę
    /// wątku i <c>Drain</c>, a ocena jest odroczona, gdy komenda okienna nie ma wyniku albo aplikacja jest w <c>Starting</c>.
    /// Odczyt <c>GetForegroundWindow</c> jest tani, a Home nie czeka na sondę, bo idzie komendami.
    /// </summary>
    private const uint ReconcileIntervalMs = 500;

    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(5);

    private readonly ILog _log;
    private readonly WindowCommandExecutor _executor;
    private readonly OskWindowExecutor _oskExecutor;

    // One FIFO for window commands and keyboard visibility requests (ticket 8.8, DW-231).
    private readonly WindowManagerQueue _queue = new();
    private readonly ManualResetEventSlim _threadReady = new(initialState: false);
    private readonly Thread _thread;
    private long _shellHwnd;
    private uint _threadId;
    private readonly Action<IOrchestratorMessage> _post;
    private volatile bool _ready;
    private volatile bool _disposed;

    /// <summary>Wątek nie przyjmie już komend (padł, skończył pętlę albo port został zwolniony).</summary>
    private volatile bool _dead;
    private volatile bool _started;

    public Win32WindowManagerPort(ILog log, Action<IOrchestratorMessage> post)
        : this(log, post, new Win32WindowApi())
    {
    }

    /// <summary>The same port over another <see cref="IWindowApi"/>: the thread, the one FIFO and the executors are real, so a test can fake Win32 only (DW-253).</summary>
    internal Win32WindowManagerPort(ILog log, Action<IOrchestratorMessage> post, IWindowApi api)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(api);

        _log = log;
        _post = post;
        _oskExecutor = new OskWindowExecutor(api, log);
        _executor = new WindowCommandExecutor(
            api,
            log,
            post,
            () => Interlocked.Read(ref _shellHwnd) is var shell and not 0 ? shell : null);
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "window-manager",
        };
    }

    /// <inheritdoc />
    public event Action<long>? OskShowFailed;

    /// <summary>Wpisuje uchwyt okna shella (znany dopiero po <c>Show()</c>); <see cref="ShowShell"/> bez niego daje <c>WindowNotFound</c>.</summary>
    public void SetShellHandle(long hwnd) => Interlocked.Exchange(ref _shellHwnd, hwnd);

    /// <summary>Startuje wątek WindowManagera; kolejne wywołanie jest błędem wołającego.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started)
        {
            throw new InvalidOperationException("WindowManager został już wystartowany.");
        }

        _started = true;
        _thread.Start();
    }

    /// <summary>
    /// Kolejkuje komendę i budzi wątek; nie blokuje się na Win32 i nie rzuca. Martwy, niewystartowany albo zwolniony
    /// port odpowiada <see cref="CommandFailed"/> (<see cref="ErrorCode.Unexpected"/>), nigdy ciszą.
    /// </summary>
    public void Execute(WindowCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            if (_dead || _disposed || !_started)
            {
                Fail(command);
                return;
            }

            // Przed gotowością kolejki wątku komendy opróżnia pierwszy przebieg wątku po ustawieniu znacznika.
            _queue.Enqueue(command);
            if (_dead)
            {
                // Wątek zdążył skończyć między sprawdzeniem a kolejką: nikt już nie opróżni kolejki.
                FailQueued();
            }
            else if (_ready)
            {
                PInvoke.PostThreadMessage(_threadId, PInvoke.WM_APP, default, default);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(WindowCommandExecutor.Src, "windowCommandQueueFailed", ex);
        }
    }

    /// <summary>
    /// Queues showing the keyboard window (AD-9, AD-15): the <c>window-manager</c> thread runs <see cref="OskWindowExecutor.Show"/>. Does not block on Win32
    /// and does not throw; a dead or not started port logs a warning (the keyboard commands have no <see cref="CommandFailed"/>, AD-4).
    /// </summary>
    public void ShowOsk(long hwnd, long showId) => EnqueueOsk(new OskVisibilityRequest(true, hwnd, showId, Stopwatch.GetTimestamp()));

    /// <summary>Queues hiding the keyboard window; see <see cref="ShowOsk"/>.</summary>
    public void HideOsk(long hwnd, long showId) => EnqueueOsk(new OskVisibilityRequest(false, hwnd, showId, Stopwatch.GetTimestamp()));

    private void EnqueueOsk(OskVisibilityRequest request)
    {
        try
        {
            if (_dead || _disposed || !_started)
            {
                FailOsk(request);
                return;
            }

            _queue.Enqueue(request);
            if (_dead)
            {
                // As in Execute: the thread ended between the check and the queue, so nobody will drain it.
                FailQueued();
            }
            else if (_ready)
            {
                PInvoke.PostThreadMessage(_threadId, PInvoke.WM_APP, default, default);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(WindowCommandExecutor.Src, "windowCommandQueueFailed", ex);
        }
    }

    /// <summary>Kończy pętlę komunikatów przez <c>WM_QUIT</c> i czeka na wątek; nieodebrane komendy są logowane.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (!_started)
        {
            return;
        }

        if (_threadReady.Wait(ShutdownTimeout))
        {
            PInvoke.PostThreadMessage(_threadId, PInvoke.WM_QUIT, default, default);
            if (_thread.Join(ShutdownTimeout))
            {
                return;
            }
        }

        // Window commands only, as before the one queue (ticket 8.8); the keyboard visibility requests have their own count.
        var (commands, oskRequests) = _queue.CountByKind();
        _log.Warn(WindowCommandExecutor.Src, "windowManagerShutdownTimeout", new Dictionary<string, object?>
        {
            ["droppedCommands"] = commands,
            ["droppedOskRequests"] = oskRequests,
        });
    }

    private void Fail(WindowCommand command)
    {
        _log.Warn(WindowCommandExecutor.Src, "windowCommand", new Dictionary<string, object?>
        {
            ["type"] = command.GetType().Name,
            ["cmdId"] = command.CmdId,
            ["result"] = ErrorCode.Unexpected.ToString(),
        });
        _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
    }

    /// <summary>A keyboard window request that will not run: the same entry as its result would be, with <c>Unexpected</c> (no <see cref="CommandFailed"/>, AD-4); a show also raises <see cref="OskShowFailed"/>.</summary>
    private void FailOsk(OskVisibilityRequest request)
    {
        _log.Warn(WindowCommandExecutor.Src, request.Show ? "oskWindowShown" : "oskWindowHidden", new Dictionary<string, object?>
        {
            ["showId"] = request.ShowId,
            ["hwnd"] = request.Hwnd,
            ["result"] = ErrorCode.Unexpected.ToString(),
        });
        if (request.Show)
        {
            RaiseShowFailed(request.ShowId);
        }
    }

    /// <summary>A show the WindowManager did not make visible (ticket 8.8, DW-233): the keyboard port answers with a close request. A handler that throws costs only itself (AD-4).</summary>
    private void RaiseShowFailed(long showId)
    {
        try
        {
            OskShowFailed?.Invoke(showId);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(WindowCommandExecutor.Src, "oskShowFailedHandlerFailed", ex);
        }
    }

    private void FailQueued() =>
        _queue.Fail(
            Fail,
            FailOsk,
            ex => _log.Error(WindowCommandExecutor.Src, "windowCommandQueueFailed", ex));

    private void Run()
    {
        WinEventForegroundHook? foregroundHook = null;
        nuint reconcileTimer = 0;
        try
        {
            _threadId = PInvoke.GetCurrentThreadId();

            // Samo wywołanie PeekMessage tworzy kolejkę komunikatów wątku, zanim ktokolwiek zrobi PostThreadMessage.
            PInvoke.PeekMessage(out _, default, PInvoke.WM_APP, PInvoke.WM_APP, PEEK_MESSAGE_REMOVE_TYPE.PM_NOREMOVE);
            _ready = true;
            _threadReady.Set();
            Drain();

            // Hook foregroundu na wątku z pętlą komunikatów: callback OUTOFCONTEXT idzie przez nią.
            foregroundHook = new WinEventForegroundHook(_log, _post);
            foregroundHook.Start();
            foregroundHook.ReportCurrent();

            // Sonda na wątku haka, więc stan raportu nie wymaga blokad. Bez timera zostaje sam hook.
            reconcileTimer = PInvoke.SetTimer(default, 0, ReconcileIntervalMs, null);
            if (reconcileTimer == 0)
            {
                _log.Warn(WindowCommandExecutor.Src, "foregroundReconcileTimerFailed");
            }

            while (true)
            {
                var result = PInvoke.GetMessage(out var message, default, wMsgFilterMin: 0, wMsgFilterMax: 0);
                if (result.Value <= 0)
                {
                    return;
                }

                if (message.message == PInvoke.WM_APP)
                {
                    Drain();
                    continue;
                }

                if (message.message == PInvoke.WM_TIMER && message.hwnd.IsNull)
                {
                    foregroundHook.Reconcile();
                    continue;
                }

                PInvoke.TranslateMessage(message);
                PInvoke.DispatchMessage(message);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(WindowCommandExecutor.Src, "windowManagerThreadFailed", ex);
        }
        finally
        {
            if (reconcileTimer != 0)
            {
                PInvoke.KillTimer(default, reconcileTimer);
            }

            foregroundHook?.Dispose();
            _dead = true;
            _ready = false;
            _threadReady.Set();

            // Komendy, które nie zdążyły się wykonać, dostają porażkę zamiast ciszy.
            FailQueued();
        }
    }

    private void Drain() => _queue.Drain(_executor.Execute, ExecuteOsk);

    private void ExecuteOsk(OskVisibilityRequest request)
    {
        if (request.Show)
        {
            var queuedMs = (long)Stopwatch.GetElapsedTime(request.EnqueuedAt).TotalMilliseconds;
            if (!_oskExecutor.Show(request.Hwnd, request.ShowId, queuedMs))
            {
                RaiseShowFailed(request.ShowId);
            }
        }
        else
        {
            _oskExecutor.Hide(request.Hwnd, request.ShowId);
        }
    }
}
