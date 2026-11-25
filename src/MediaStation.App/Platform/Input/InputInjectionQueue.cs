using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// The one queue and the one thread (<c>input-injection</c>) that call <c>SendInput</c> for the keyboard routes of the application (AD-8, AD-9; ticket 10.9):
/// a <c>SendKey</c> of the Orchestrator (<see cref="KeyInjectionPump"/>) and a character or "Usuń" of the on-screen keyboard (<see cref="ForegroundTextSink"/>)
/// are queued here and leave in the order of the calls to <see cref="Enqueue"/>, whoever the producer is (DW-251). Two sends, of whichever producers, are at
/// least <see cref="DefaultMinGap"/> apart (DW-247): separate Unicode <c>SendInput</c> calls queued back to back are read by a WinUI window when it translates
/// the message, so a backlog comes out as wrong characters. The gap is counted from the previous send that really happened (an item that returns <c>false</c>,
/// like one rejected by the foreground gate, does not restart it) and is waited before the item runs, so nothing waits between the foreground check of an item
/// and the <c>SendInput</c> it guards (AD-9).
/// An item is a delegate that does its own gate, <c>SendInput</c> and log entries, and returns whether a <c>SendInput</c> was tried. An exception of an item
/// costs only that item and never leaves the thread (AD-4). <see cref="Dispose"/> closes the queue and waits one bounded time (10 s by default) for the
/// thread, the same for both producers; what the thread has not sent is dropped, and a thread still running after the budget (a hung <c>SendInput</c>) is
/// reported by one <c>warn inputInjectionShutdownTimedOut {timeoutMs}</c> instead of silence. A late <see cref="Enqueue"/> is a no-op.
/// Outside the queue: <c>Win32WindowApi.SimulateAlt</c> calls <c>SendInput</c> synchronously on the thread of the window manager, because the foreground unlock
/// must happen right before <c>SetForegroundWindow</c> (DW-306); it has no part in this order or gap (DW-312).
/// </summary>
internal sealed class InputInjectionQueue : IDisposable
{
    /// <summary>Source of the entries; the same domain as the other injections.</summary>
    public const string Src = "input";

    /// <summary>
    /// The least time between two sends (DW-247): measured on UM760, separate calls 2 ms apart all reached Notepad and calls 0 ms apart did not. Far below
    /// the gap between two presses of a person, so a key pressed alone never waits.
    /// </summary>
    public static readonly TimeSpan DefaultMinGap = TimeSpan.FromMilliseconds(10);

    /// <summary>Upper bound of waiting for the thread in <see cref="Dispose"/>; a hung <c>SendInput</c> must not freeze the exit.</summary>
    public static readonly TimeSpan DefaultShutdownTimeout = TimeSpan.FromSeconds(10);

    private readonly ILog _log;
    private readonly TimeSpan _minGap;
    private readonly TimeSpan _shutdownTimeout;
    private readonly BlockingCollection<Func<bool>> _queue = new();
    private readonly Thread _thread;
    private readonly Stopwatch _sinceSend = new();
    private bool _started;
    private bool _disposed;
    private volatile bool _stopping;

    /// <param name="log">Log of the application.</param>
    /// <param name="minGap">The least time between two sends; <see cref="DefaultMinGap"/> when not given.</param>
    /// <param name="shutdownTimeout">How long <see cref="Dispose"/> waits for the thread; <see cref="DefaultShutdownTimeout"/> when not given.</param>
    public InputInjectionQueue(ILog log, TimeSpan? minGap = null, TimeSpan? shutdownTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentOutOfRangeException.ThrowIfLessThan(minGap ?? DefaultMinGap, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(shutdownTimeout ?? DefaultShutdownTimeout, TimeSpan.Zero);

        _log = log;
        _minGap = minGap ?? DefaultMinGap;
        _shutdownTimeout = shutdownTimeout ?? DefaultShutdownTimeout;
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "input-injection",
        };
    }

    /// <summary>Starts the thread; a second call is a mistake of the caller.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started)
        {
            throw new InvalidOperationException("The input injection queue has already been started.");
        }

        _thread.Start();
        _started = true;
    }

    /// <summary>
    /// Queues one item without waiting. The item returns whether a <c>SendInput</c> was tried (it restarts the gap); it runs on the thread
    /// <c>input-injection</c>. A call after <see cref="Dispose"/>, or one that loses the race with the close, is a no-op (AD-4).
    /// </summary>
    public void Enqueue(Func<bool> item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (_stopping)
        {
            return;
        }

        try
        {
            _queue.TryAdd(item);
        }
        catch (InvalidOperationException)
        {
            // CompleteAdding overtook this call: an item after the close has nowhere to go (AD-4).
        }
    }

    /// <summary>
    /// Closes the queue and waits up to the shutdown budget for the thread; what the thread has not sent is dropped. When the thread is still busy after the
    /// budget, one <c>warn inputInjectionShutdownTimedOut {timeoutMs}</c> is logged. A second call is a no-op.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _stopping = true;

        try
        {
            _queue.CompleteAdding();
        }
        catch (ObjectDisposedException)
        {
            // The queue is already closed: the thread leaves its loop after CompleteAdding anyway.
        }

        // The queue and the thread are not disposed: a late Enqueue after Dispose must stay harmless.
        if (_started && !_thread.Join(_shutdownTimeout))
        {
            try
            {
                _log.Warn(Src, "inputInjectionShutdownTimedOut", new Dictionary<string, object?> { ["timeoutMs"] = (long)_shutdownTimeout.TotalMilliseconds });
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The log failed while reporting a timeout: the exit must go on (AD-4).
            }
        }
    }

    private void Run()
    {
        foreach (var item in _queue.GetConsumingEnumerable())
        {
            // A race of Dispose and CompleteAdding can leave an item in the queue; the thread ends without running it.
            if (_stopping)
            {
                return;
            }

            // The gap to the previous send (DW-247) is waited before the item runs, so nothing waits between its foreground check and its send.
            var wait = _sinceSend.IsRunning ? _minGap - _sinceSend.Elapsed : TimeSpan.Zero;
            if (wait > TimeSpan.Zero)
            {
                Thread.Sleep(wait);
                if (_stopping)
                {
                    return;
                }
            }

            try
            {
                if (item())
                {
                    _sinceSend.Restart();
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The failure of one item must not lose the next ones or the thread (AD-4); the producer reports its own failures.
            }
        }
    }
}
