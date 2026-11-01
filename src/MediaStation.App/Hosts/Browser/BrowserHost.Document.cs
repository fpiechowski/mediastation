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
    /// <summary>
    /// <c>loaderId</c> głównej ramki z odpowiedzi <c>Page.getFrameTree</c>. Brak albo pusta wartość to
    /// <see cref="CdpException"/>, bo bez dowodu nie wolno ani przeładować strony, ani uznać jej za zdrową.
    /// </summary>
    private static async Task<string> ReadFrameLoaderIdAsync(CdpSession cdp, CancellationToken token)
    {
        var reply = await cdp.SendAsync("Page.getFrameTree", null, token).ConfigureAwait(false);
        var loaderId = reply.ValueKind == JsonValueKind.Object && reply.TryGetProperty("frameTree", out var tree)
            ? FrameLoaderId(tree)
            : null;
        return string.IsNullOrEmpty(loaderId)
            ? throw new CdpException("Page.getFrameTree: odpowiedź bez loaderId")
            : loaderId;
    }

    /// <summary><c>frame.loaderId</c> z obiektu, który ma pole <c>frame</c> (zdarzenie <c>Page.frameNavigated</c>, węzeł drzewa ramek).</summary>
    private static string? FrameLoaderId(JsonElement holder) =>
        holder.ValueKind == JsonValueKind.Object
        && holder.TryGetProperty("frame", out var frame)
        && frame.ValueKind == JsonValueKind.Object
        && frame.TryGetProperty("loaderId", out var loaderId)
        && loaderId.ValueKind == JsonValueKind.String
            ? loaderId.GetString()
            : null;

    /// <summary>
    /// Dokument bez PageRuntime (AD-10, DW-56): jeden <c>Page.reload</c> bez UI i czekanie na <c>hello</c> najwyżej
    /// <c>cdpReconnectTimeout</c>, liczone od tuż przed wysłaniem. Czekanie jest uzbrojone przed reloadem, bo <c>hello</c>
    /// może wyprzedzić odpowiedź. Upływ terminu przy żywym procesie i bieżącym kanale zdejmuje kanał i daje
    /// <c>cdpLost</c> oraz jeden <see cref="CdpLost"/>; błąd reloadu czeka do tego samego terminu. Stop, wyjście procesu,
    /// zerwanie i Renew kończą czekanie bez skutku: zerwanie i Renew rozstrzyga następny reconnect. Host nie patrzy na
    /// stan kafelka, więc <c>Background</c> działa tak samo. <c>hello</c> daje <see cref="PageSessionReady"/> jak każde przyjęte <c>hello</c>, a przeładowany odcinek zatrzymuje Orchestrator.
    /// </summary>
    private async Task ReloadReplacedDocumentAsync(Session session, CdpSession cdp, string trigger)
    {
        try
        {
            var hello = session.ExpectHello();
            using var deadline = new CancellationTokenSource(_cdpReconnectTimeout, _time);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, session.StopToken);
            var reason = "helloTimeout";
            try
            {
                try
                {
                    await cdp.SendAsync("Page.reload", null, linked.Token).ConfigureAwait(false);
                    _log.Info(Src, "pageReloaded", new Dictionary<string, object?>
                    {
                        ["appId"] = session.AppId,
                        ["trigger"] = trigger,
                    });
                }
                catch (CdpException ex) when (!cdp.Closed.IsCompleted)
                {
                    // `hello`, które mimo błędu przyjdzie, nie daje fałszywej awarii, więc czekanie trwa dalej.
                    reason = "reloadFailed";
                    _log.Warn(Src, "pageReloadFailed", new Dictionary<string, object?>
                    {
                        ["appId"] = session.AppId,
                        ["reason"] = ex.Message,
                        ["trigger"] = trigger,
                    });
                }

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
