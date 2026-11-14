using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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
/// This is the third background pump, next to <see cref="ActionPump"/> and <see cref="KeyInjectionPump"/>; a shared helper is a decision of sweep 8.11 (DW-25).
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

    private readonly Func<long, bool> _isForeground;
    private readonly Func<string, bool> _sendText;
    private readonly Func<int, bool> _sendKey;
    private readonly ILog _log;
    private readonly BlockingCollection<Item> _queue = new();
    private readonly Thread _thread;
    private bool _started;
    private bool _disposed;
    private volatile bool _stopping;

    /// <param name="isForeground">Whether the window in the foreground is the target (<c>GA_ROOT</c> of both).</param>
    /// <param name="sendText">One <c>SendInput</c> with the Unicode events of the text; <c>false</c> when the system took fewer events.</param>
    /// <param name="sendKey">One <c>SendInput</c> with the down and up of a virtual key; <c>false</c> when the system took fewer events.</param>
    /// <param name="log">Log of the application.</param>
    public ForegroundTextSink(Func<long, bool> isForeground, Func<string, bool> sendText, Func<int, bool> sendKey, ILog log)
    {
        ArgumentNullException.ThrowIfNull(isForeground);
        ArgumentNullException.ThrowIfNull(sendText);
        ArgumentNullException.ThrowIfNull(sendKey);
        ArgumentNullException.ThrowIfNull(log);

        _isForeground = isForeground;
        _sendText = sendText;
        _sendKey = sendKey;
        _log = log;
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
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length == 0)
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
