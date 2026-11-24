using System;
using System.Collections.Generic;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// The <c>foreground</c> text route of the on-screen keyboard (AD-8, AD-9, AD-13; tickets 8.7 and 10.9): characters and "Usuń" go to the window in the
/// foreground through <c>SendInput</c>. <see cref="TypeText"/> and <see cref="EraseBackward"/> only queue an item on the shared <see cref="InputInjectionQueue"/>,
/// whose one thread (<c>input-injection</c>) sends, so the order of characters and deletions in one target is the order of calls, and a <c>SendInput</c> that
/// waits on a hook never blocks the window thread or the loop of the Orchestrator. Right before every <c>SendInput</c>, on the thread that sends and with no
/// waiting in between, the sink asks whether the foreground window is the target (<c>GA_ROOT</c> of both, <see cref="Win32ForegroundTarget"/>), so a click on
/// the keyboard over a foreign window types nothing there (DW-221). Nothing in a log entry carries the text or the key (AD-9, AD-13): a success is one
/// <c>info</c> per call, a failure one <c>warn textInsertDropped {reason}</c> from the closed list <see cref="ForegroundMismatch"/>, <see cref="SendFailed"/>.
/// An exception of a delegate costs only its own item and never leaves the thread or the port (AD-4). <see cref="Dispose"/> closes the sink: what it has
/// queued and the queue has not run is dropped without an entry, and a late call is a no-op.
/// The sink is only an adapter of its port. The thread, the order against the <c>SendKey</c> of <see cref="KeyInjectionPump"/> (DW-251), the gap between two
/// sends (DW-247, <see cref="InputInjectionQueue.DefaultMinGap"/>) and the single wait for the thread at exit (with its <c>warn</c> on a timeout) belong to the
/// queue. The gap is counted from a send that was tried: an item rejected by the foreground gate does not restart it. A success means the system took every
/// event, not that the window received them: <c>SendInput</c> reports no UIPI block (DW-248).
/// The shared pump helper rejected in sweep 8.11 (DW-25) was a helper for <see cref="ActionPump"/> and its siblings; the two <c>SendInput</c> producers now
/// share a queue because they must share an order and a gap, which two threads cannot give.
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

    private readonly InputInjectionQueue _queue;
    private readonly Func<long, bool> _isForeground;
    private readonly Func<string, bool> _sendText;
    private readonly Func<int, bool> _sendKey;
    private readonly ILog _log;
    private volatile bool _stopping;

    /// <param name="queue">The queue that sends; shared with <see cref="KeyInjectionPump"/>, started by the caller.</param>
    /// <param name="isForeground">Whether the window in the foreground is the target (<c>GA_ROOT</c> of both).</param>
    /// <param name="sendText">One <c>SendInput</c> with the Unicode events of the text; <c>false</c> when the system took fewer events.</param>
    /// <param name="sendKey">One <c>SendInput</c> with the down and up of a virtual key; <c>false</c> when the system took fewer events.</param>
    /// <param name="log">Log of the application.</param>
    public ForegroundTextSink(InputInjectionQueue queue, Func<long, bool> isForeground, Func<string, bool> sendText, Func<int, bool> sendKey, ILog log)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(isForeground);
        ArgumentNullException.ThrowIfNull(sendText);
        ArgumentNullException.ThrowIfNull(sendKey);
        ArgumentNullException.ThrowIfNull(log);

        _queue = queue;
        _isForeground = isForeground;
        _sendText = sendText;
        _sendKey = sendKey;
        _log = log;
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

    /// <summary>Closes the sink: its items the queue has not run are dropped. The queue is not disposed here. A second call is a no-op.</summary>
    public void Dispose() => _stopping = true;

    private void Enqueue(Item item)
    {
        if (_stopping)
        {
            return;
        }

        _queue.Enqueue(() => Send(item));
    }

    /// <summary>
    /// One item: the comparison with the foreground window and the <c>SendInput</c> that follows it are two calls in a row on the thread of the queue, with
    /// nothing waiting between them (AD-9). A failed item never stops the next one. Returns whether a <c>SendInput</c> was tried.
    /// </summary>
    private bool Send(Item item)
    {
        // A closed sink drops what is left of its items, with no entry and no send.
        if (_stopping)
        {
            return false;
        }

        var op = item.Text is null ? "erase" : "type";
        var tried = false;
        try
        {
            if (!_isForeground(item.Hwnd))
            {
                Drop(ForegroundMismatch);
                return false;
            }

            tried = true;
            var sent = item.Text is { } text ? _sendText(text) : _sendKey(VkBack);
            if (!sent)
            {
                Drop(SendFailed);
                return true;
            }

            _log.Info(Src, "foregroundTextSent", new Dictionary<string, object?> { ["op"] = op });
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The sink does not let an exception through (AD-4): the failure of one item must not lose the next ones or the thread.
            Drop(SendFailed);
            return tried;
        }
    }

    private void Drop(string reason) =>
        _log.Warn(Src, "textInsertDropped", new Dictionary<string, object?> { ["reason"] = reason });

    /// <summary>One queued call: the target and the text, or <c>null</c> text for a deletion.</summary>
    private sealed record Item(long Hwnd, string? Text);
}
