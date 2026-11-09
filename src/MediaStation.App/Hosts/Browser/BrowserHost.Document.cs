using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    /// <summary>Trigger of the navigation to <c>startUrl</c> for a document outside the app (AD-10), also from a reconnect before <c>hello</c>.</summary>
    private const string AdoptionTrigger = "adoption";

    /// <summary>
    /// <c>loaderId</c> głównej ramki z odpowiedzi <c>Page.getFrameTree</c>. Brak albo pusta wartość to
    /// <see cref="CdpException"/>, bo bez dowodu nie wolno ani przeładować strony, ani uznać jej za zdrową. The same read
    /// gives <c>frame.url</c>, or <c>null</c> without a string <c>url</c> (the origin is then unknown, AD-10).
    /// </summary>
    private static async Task<(string LoaderId, string? Url)> ReadFrameTreeAsync(CdpSession cdp, CancellationToken token)
    {
        var reply = await cdp.SendAsync("Page.getFrameTree", null, token).ConfigureAwait(false);
        var tree = reply.ValueKind == JsonValueKind.Object && reply.TryGetProperty("frameTree", out var t) ? t : default;
        var loaderId = FrameLoaderId(tree);
        return string.IsNullOrEmpty(loaderId)
            ? throw new CdpException("Page.getFrameTree: odpowiedź bez loaderId")
            : (loaderId, FrameUrl(tree));
    }

    /// <summary><c>frame.loaderId</c> z obiektu, który ma pole <c>frame</c> (zdarzenie <c>Page.frameNavigated</c>, węzeł drzewa ramek).</summary>
    private static string? FrameLoaderId(JsonElement holder) => FrameString(holder, "loaderId");

    /// <summary><c>frame.url</c> of a frame tree node; <c>null</c> when it is missing or not a string.</summary>
    private static string? FrameUrl(JsonElement holder) => FrameString(holder, "url");

    private static string? FrameString(JsonElement holder, string name) =>
        holder.ValueKind == JsonValueKind.Object
        && holder.TryGetProperty("frame", out var frame)
        && frame.ValueKind == JsonValueKind.Object
        && frame.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>
    /// A document without PageRuntime (AD-10, DW-56): one <c>Page.reload</c> without UI and the wait for <c>hello</c>
    /// (<see cref="SendAndAwaitHelloAsync"/>). An error reply gives <c>pageReloadFailed</c> and <c>reason: reloadFailed</c>
    /// in <c>cdpLost</c> at the end of the deadline; success gives <c>pageReloaded</c>.
    /// </summary>
    private Task ReloadReplacedDocumentAsync(Session session, CdpSession cdp, string trigger) =>
        SendAndAwaitHelloAsync(session, cdp, trigger, async token =>
        {
            try
            {
                await cdp.SendAsync("Page.reload", null, token).ConfigureAwait(false);
                _log.Info(Src, "pageReloaded", new Dictionary<string, object?>
                {
                    ["appId"] = session.AppId,
                    ["trigger"] = trigger,
                });
                return null;
            }
            catch (CdpException ex) when (!cdp.Closed.IsCompleted)
            {
                // `hello`, które mimo błędu przyjdzie, nie daje fałszywej awarii, więc czekanie trwa dalej.
                _log.Warn(Src, "pageReloadFailed", new Dictionary<string, object?>
                {
                    ["appId"] = session.AppId,
                    ["reason"] = ex.Message,
                    ["trigger"] = trigger,
                });
                return "reloadFailed";
            }
        });

    /// <summary>
    /// A document outside the app (AD-10, "Dokument spoza aplikacji"): one <c>Page.navigate</c> to the manifest's
    /// <c>startUrl</c> (AD-1) and the same wait for <c>hello</c> as after a reload, with <c>trigger: adoption</c>. A CDP
    /// exception or a non-empty <c>errorText</c> is a navigation error: <c>pageNavigateFailed</c> now and
    /// <c>reason: navigateFailed</c> in <c>cdpLost</c> at the end of the deadline; success logs <c>pageNavigated</c>.
    /// Neither entry carries the URL.
    /// </summary>
    private Task NavigateForeignDocumentAsync(Session session, CdpSession cdp, string startUrl) =>
        SendAndAwaitHelloAsync(session, cdp, AdoptionTrigger, async token =>
        {
            string? error;
            try
            {
                var reply = await cdp.SendAsync("Page.navigate", new Dictionary<string, object?> { ["url"] = startUrl }, token).ConfigureAwait(false);
                error = reply.ValueKind == JsonValueKind.Object
                    && reply.TryGetProperty("errorText", out var errorText)
                    && errorText.ValueKind == JsonValueKind.String
                    && !string.IsNullOrEmpty(errorText.GetString())
                        ? errorText.GetString()
                        : null;
            }
            catch (CdpException ex) when (!cdp.Closed.IsCompleted)
            {
                error = ex.Message;
            }

            if (error is null)
            {
                _log.Info(Src, "pageNavigated", new Dictionary<string, object?>
                {
                    ["appId"] = session.AppId,
                    ["trigger"] = AdoptionTrigger,
                });
                return null;
            }

            // Like a reload error: a `hello` that comes despite it is no failure, so the wait goes on.
            _log.Warn(Src, "pageNavigateFailed", new Dictionary<string, object?>
            {
                ["appId"] = session.AppId,
                ["trigger"] = AdoptionTrigger,
                ["reason"] = error,
            });
            return "navigateFailed";
        });

    /// <summary>
    /// A send after which the page has to report (a reload or a navigation) and the wait for <c>hello</c> of at most
    /// <c>cdpReconnectTimeout</c>, counted from just before the send. The wait is armed before the send, because
    /// <c>hello</c> can overtake the reply. <paramref name="send"/> returns <c>null</c> on success or the error reason for
    /// <c>cdpLost</c>. The deadline passing with a live process and the current channel detaches the channel and gives
    /// <c>cdpLost</c> and one <see cref="CdpLost"/>; a send error waits for the same deadline. Stop, process exit, a drop
    /// and Renew end the wait without effect: the next reconnect settles a drop and Renew. The host does not look at the
    /// tile state, so <c>Background</c> works the same. <c>hello</c> gives <see cref="PageSessionReady"/> like every accepted <c>hello</c>, and the Orchestrator pauses a reloaded episode.
    /// </summary>
    private async Task SendAndAwaitHelloAsync(Session session, CdpSession cdp, string trigger, Func<CancellationToken, Task<string?>> send)
    {
        try
        {
            var hello = session.ExpectHello();
            using var deadline = new CancellationTokenSource(_cdpReconnectTimeout, _time);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, session.StopToken);
            var reason = "helloTimeout";
            try
            {
                reason = await send(linked.Token).ConfigureAwait(false) ?? reason;
                await Task.WhenAny(hello, cdp.Closed).WaitAsync(linked.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is CdpException or OperationCanceledException)
            {
                // Zamknięty kanał, termin albo Stop: rozstrzyga sprawdzenie poniżej.
            }

            if (hello.IsCompleted
                || cdp.Closed.IsCompleted
                || session.Stopping
                || session.StopToken.IsCancellationRequested
                || !deadline.IsCancellationRequested
                || session.Process is not { HasExited: false })
            {
                return;
            }

            // Ktoś inny zabrał kanał: bez CdpLost.
            if (!session.Detach(cdp))
            {
                return;
            }

            // Jak po CdpLost z pętli: brak kanału, więc TryReuseAdopted odpada, a Renew daje noCdp.
            cdp.Dispose();
            if (session.Stopping)
            {
                return;
            }

            _log.Warn(Src, "cdpLost", new Dictionary<string, object?>
            {
                ["appId"] = session.AppId,
                ["timeoutSeconds"] = _cdpReconnectTimeout.TotalSeconds,
                ["reason"] = reason,
                ["trigger"] = trigger,
            });
            _post(new CdpLost(session.AppId));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "cdpReconnectFailed", ex, new Dictionary<string, object?> { ["appId"] = session.AppId });
        }
    }
}
