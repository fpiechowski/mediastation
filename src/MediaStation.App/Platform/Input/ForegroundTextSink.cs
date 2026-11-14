using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// The <c>foreground</c> text route of the on-screen keyboard (AD-8, AD-9, AD-13; ticket 8.7): characters and "Usuń" go to the window in the foreground
/// through <c>SendInput</c>. <see cref="TypeText"/> and <see cref="EraseBackward"/> only queue; one queue and one thread (<c>foreground-text</c>) send, so
/// the order of characters and deletions in one target is the order of calls, and a <c>SendInput</c> that waits on a hook never blocks the window thread or
/// the loop of the Orchestrator. Right before every <c>SendInput</c>, on the thread that sends and with no waiting in between, the sink asks whether the
/// foreground window is the target (<c>GA_ROOT</c> of both, <see cref="Win32ForegroundTarget"/>), so a click on the keyboard over a foreign window types
/// nothing there (DW-221). Nothing in a log entry carries the text or the key (AD-9, AD-13): a success is one <c>info</c> per call, a failure one
/// <c>warn textInsertDropped {reason}</c> from the closed list <see cref="ForegroundMismatch"/>, <see cref="SendFailed"/>. An exception of a delegate costs
/// only its own item and never leaves the thread or the port (AD-4). <see cref="Dispose"/> drops what was not sent: a late call is a no-op.
/// Two sends are at least <see cref="DefaultMinGap"/> apart (DW-247): separate Unicode <c>SendInput</c> calls queued back to back are read by a WinUI window
/// when it translates the message, so a backlog comes out as wrong characters. The wait stands before the foreground check, never between the check and the
/// send it guards. A success means the system took every event, not that the window received them: <c>SendInput</c> reports no UIPI block (DW-248).
/// No order between the two <c>SendInput</c> threads (DW-251, DW-247): a <c>SendKey</c> of the Orchestrator (<see cref="KeyInjectionPump"/>, thread
/// <c>key-injection</c>) and a character of this sink (thread <c>foreground-text</c>) reach the system in any order and less than <see cref="DefaultMinGap"/>
/// apart; the gap holds only between two sends of this sink. Each pump also waits up to 10 s in its own <c>Dispose</c> without an entry when it times out.
/// A shared pump helper with <see cref="ActionPump"/> and <see cref="KeyInjectionPump"/> was rejected in sweep 8.11 (DW-25): the loop of about 55-60 lines
/// is duplicated, but <see cref="ActionPump"/> has its own <c>AutoResetEvent</c> and the audio port its own <c>Join</c> report, so a helper would not cover
/// them, and the <c>_stopping</c>/<c>Dispose</c> races would be at risk for no gain. A single injection thread or a shared exit budget is a change of behaviour
/// for the next epic.
/// </summary>
internal sealed class ForegroundTextSink : IForegroundTextSink, IDisposable
{
    /// <summary>Source of the entries; the same domain as the other injections.</summary>
    public const string Src = "input";

    /// <summary>The foreground window was not the target when the item came up; nothing was sent.</summary>
    public const string ForegroundMismatch = "foregroundMismatch";

    /// <summary>The system took fewer events than were needed, or a delegate threw.</summary>
    public const string SendFailed = "sendFailed";

    /// <summary>Virtual key code of Backspace, the key of "Usuń" (no <c>KEYEVENTF_UNICODE</c>).</summary>
    public const int VkBack = 0x08;

    /// <summary>Upper bound of waiting for the thread in <see cref="Dispose"/>; a hung <c>SendInput</c> must not freeze the exit.</summary>
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The least time between two sends (DW-247): measured on UM760, separate calls 2 ms apart all reached Notepad and calls 0 ms apart did not. Far below
    /// the gap between two presses of a person, so a key pressed alone never waits.
    /// </summary>
    public static readonly TimeSpan DefaultMinGap = TimeSpan.FromMilliseconds(10);

    private readonly Func<long, bool> _isForeground;
    private readonly Func<string, bool> _sendText;
    private readonly Func<int, bool> _sendKey;
    private readonly ILog _log;
    private readonly TimeSpan _minGap;
    private readonly BlockingCollection<Item> _queue = new();
    private readonly Thread _thread;
    private readonly Stopwatch _sinceSend = new();
    private bool _started;
    private bool _disposed;
    private volatile bool _stopping;

    /// <param name="isForeground">Whether the window in the foreground is the target (<c>GA_ROOT</c> of both).</param>
    /// <param name="sendText">One <c>SendInput</c> with the Unicode events of the text; <c>false</c> when the system took fewer events.</param>
    /// <param name="sendKey">One <c>SendInput</c> with the down and up of a virtual key; <c>false</c> when the system took fewer events.</param>
    /// <param name="log">Log of the application.</param>
    /// <param name="minGap">The least time between two sends; <see cref="DefaultMinGap"/> when not given.</param>
    public ForegroundTextSink(Func<long, bool> isForeground, Func<string, bool> sendText, Func<int, bool> sendKey, ILog log, TimeSpan? minGap = null)
    {
        ArgumentNullException.ThrowIfNull(isForeground);
        ArgumentNullException.ThrowIfNull(sendText);
        ArgumentNullException.ThrowIfNull(sendKey);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentOutOfRangeException.ThrowIfLessThan(minGap ?? DefaultMinGap, TimeSpan.Zero);

        _isForeground = isForeground;
        _sendText = sendText;
        _sendKey = sendKey;
        _log = log;
        _minGap = minGap ?? DefaultMinGap;
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "foreground-text",
        };
    }

    /// <summary>Starts the thread; a second call is a mistake of the caller.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started)
        {
            throw new InvalidOperationException("The foreground text sink has already been started.");
        }

        _thread.Start();
        _started = true;
    }

    /// <inheritdoc />
    public void TypeText(long hwnd, string text)
    {
        // The port never throws (AD-4): a missing text, like an empty one, has nothing to type.
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        Enqueue(new Item(hwnd, text));
    }

    /// <inheritdoc />
    public void EraseBackward(long hwnd) => Enqueue(new Item(hwnd, null));

    /// <summary>Closes the queue and waits a bounded time for the thread; what the thread has not sent is dropped. A second call is a no-op.</summary>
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

        // The queue and the thread are not disposed: a late call after Dispose must stay harmless.
        if (_started)
        {
            _thread.Join(ShutdownTimeout);
        }
    }

    private void Enqueue(Item item)
    {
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

    private void Run()
    {
        foreach (var item in _queue.GetConsumingEnumerable())
        {
            // A race of Dispose and CompleteAdding can leave an item in the queue; the thread ends without sending it.
            if (_stopping)
            {
                return;
            }

            // The gap to the previous send (DW-247) is waited before the foreground check, so nothing waits between the check and the send.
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
                Send(item);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The log itself failed while reporting a failure: nothing is left to report, and the thread must live on (AD-4).
            }
        }
    }

    /// <summary>
    /// One item: the comparison with the foreground window and the <c>SendInput</c> that follows it are two calls in a row on this thread, with nothing
    /// waiting between them (AD-9). A failed item never stops the next one.
    /// </summary>
    private void Send(Item item)
    {
        var op = item.Text is null ? "erase" : "type";
        try
        {
            if (!_isForeground(item.Hwnd))
            {
                Drop(ForegroundMismatch);
                return;
            }

            var sent = item.Text is { } text ? _sendText(text) : _sendKey(VkBack);
            _sinceSend.Restart();
            if (!sent)
            {
                Drop(SendFailed);
                return;
            }

            _log.Info(Src, "foregroundTextSent", new Dictionary<string, object?> { ["op"] = op });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The sink does not let an exception through (AD-4): the failure of one item must not lose the next ones or the thread.
            Drop(SendFailed);
        }
    }

    private void Drop(string reason) =>
        _log.Warn(Src, "textInsertDropped", new Dictionary<string, object?> { ["reason"] = reason });

    /// <summary>One queued call: the target and the text, or <c>null</c> text for a deletion.</summary>
    private sealed record Item(long Hwnd, string? Text);
}
