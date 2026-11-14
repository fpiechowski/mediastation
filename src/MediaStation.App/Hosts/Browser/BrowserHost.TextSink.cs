using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    /// <summary>The only place of the method in <c>src</c> (AD-1); a test pins the literal to this file.</summary>
    private const string InsertTextMethod = "Input.insertText";

    /// <summary>
    /// How long a character or a deletion waits for the reply of the page (ticket 8.8, DW-237). After it the wait is cancelled and the character is logged as
    /// unconfirmed (<c>timeout</c>); the CDP frame may already have been written, so a renderer that recovers may still apply it.
    /// </summary>
    private static readonly TimeSpan TextSendTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Text sink <c>web</c> of the on-screen keyboard (AD-9): one character goes to the focused field of the app's page through CDP
    /// <c>Input.insertText</c> on the session's channel, with no buffer, no retry and no Event. The text never reaches a log entry or an exception
    /// message (AD-9, AD-13): a missing session or channel and a failed send are one <c>warn</c> without it. The sink has no adoption flag, so there is no
    /// <c>info</c> variant: a character the page did not get is a real loss (AD-14, "Okno adopcji").
    /// </summary>
    public void InsertText(string appId, string text)
    {
        ArgumentNullException.ThrowIfNull(appId);
        ArgumentNullException.ThrowIfNull(text);

        try
        {
            Session? session;
            lock (_gate)
            {
                _sessions.TryGetValue(appId, out session);
            }

            if (session is null)
            {
                DropText(appId, "noSession");
                return;
            }

            if (session.Channel is not { } cdp)
            {
                DropText(appId, "noChannel");
                return;
            }

            // The send starts synchronously on the caller's thread, so the order of characters is the order of calls; waiting for the answer goes elsewhere.
            _ = InsertTextAsync(appId, cdp, text);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Only the exception type: its message could carry the text (AD-9).
            _log.Warn(Src, "textInsertFailed", new Dictionary<string, object?> { ["appId"] = appId, ["error"] = ex.GetType().Name });
        }
    }

    /// <summary>The task never ends with an exception, because nobody observes it; the CDP error text stays out of the log (it comes from the browser). It stops waiting after <see cref="TextSendTimeout"/>.</summary>
    private async Task InsertTextAsync(string appId, CdpSession cdp, string text)
    {
        using var deadline = new CancellationTokenSource(TextSendTimeout, _time);
        try
        {
            await cdp.SendAsync(InsertTextMethod, new Dictionary<string, object?> { ["text"] = text }, deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            DropText(appId, "timeout");
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            DropText(appId, "sendFailed");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Only the exception type: its message could carry the text (AD-9).
            _log.Warn(Src, "textInsertFailed", new Dictionary<string, object?> { ["appId"] = appId, ["error"] = ex.GetType().Name });
        }
    }

    /// <summary>
    /// "Usuń" of the on-screen keyboard (AD-1, AD-9; ticket 8.5): a <c>Backspace</c> key pair (<c>rawKeyDown</c> + <c>keyUp</c>, VK 8, no text, no commands, no
    /// modifiers) to the focused field of the app's page. Both halves start synchronously on the caller's thread, on the session's channel, with no
    /// <c>await</c> between them, so the order of characters and deletions in the field is the order of calls. A missing session or channel and a failed send
    /// are one <c>warn</c> <c>textInsertDropped</c> without any text, like a character. It reads only <see cref="OskKeys"/>, never the page part of the key list,
    /// and shares no sending code with the <c>trustedKey</c> request of a page (<see cref="OnTrustedKey"/>): the page cannot reach it.
    /// </summary>
    public void DeleteBackward(string appId)
    {
        ArgumentNullException.ThrowIfNull(appId);

        try
        {
            Session? session;
            lock (_gate)
            {
                _sessions.TryGetValue(appId, out session);
            }

            if (session is null)
            {
                DropText(appId, "noSession");
                return;
            }

            if (session.Channel is not { } cdp)
            {
                DropText(appId, "noChannel");
                return;
            }

            _ = DeleteBackwardAsync(appId, cdp, OskKeys["Backspace"]);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Warn(Src, "textInsertFailed", new Dictionary<string, object?> { ["appId"] = appId, ["error"] = ex.GetType().Name });
        }
    }

    /// <summary>The async body runs synchronously up to the first <c>await</c>, so both sends start before the caller returns. Never ends with an exception.</summary>
    private async Task DeleteBackwardAsync(string appId, CdpSession cdp, TrustedKeyDef key)
    {
        // One deadline for the pair: the two halves are one deletion.
        using var deadline = new CancellationTokenSource(TextSendTimeout, _time);
        try
        {
            var down = cdp.SendAsync(DispatchKeyMethod, KeyDownParameters(key), deadline.Token);
            var up = cdp.SendAsync(DispatchKeyMethod, KeyUpParameters(key), deadline.Token);
            await Task.WhenAll(down, up).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            DropText(appId, "timeout");
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            DropText(appId, "sendFailed");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Warn(Src, "textInsertFailed", new Dictionary<string, object?> { ["appId"] = appId, ["error"] = ex.GetType().Name });
        }
    }

    private void DropText(string appId, string reason) =>
        _log.Warn(Src, "textInsertDropped", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["reason"] = reason,
        });
}
