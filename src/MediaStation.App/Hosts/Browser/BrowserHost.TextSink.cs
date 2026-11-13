using System;
using System.Collections.Generic;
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

    /// <summary>The task never ends with an exception, because nobody observes it; the CDP error text stays out of the log (it comes from the browser).</summary>
    private async Task InsertTextAsync(string appId, CdpSession cdp, string text)
    {
        try
        {
            await cdp.SendAsync(InsertTextMethod, new Dictionary<string, object?> { ["text"] = text }).ConfigureAwait(false);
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

    private void DropText(string appId, string reason) =>
        _log.Warn(Src, "textInsertDropped", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["reason"] = reason,
        });
}
