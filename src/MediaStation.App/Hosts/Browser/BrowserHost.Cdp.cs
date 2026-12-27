using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    private async Task ConnectCdpAsync(
        StartApp command,
        WebApp app,
        DriverManifest manifest,
        string initScript,
        Session session,
        CancellationToken token)
    {
        if (await AttachCdpAsync(command, app.Id, app.CdpPort, session, token).ConfigureAwait(false) is not { } cdp)
        {
            return;
        }

        try
        {
            await InstallAsync(cdp, initScript, token).ConfigureAwait(false);

            // Skrypt jest na kanale, więc nawigacja startowa ustawia odniesienie dokumentu.
            session.MarkInstalled(cdp);

            // Tylko przy starcie (reconnect i adopcja nie czytają wersji); upływ terminu CDP idzie ścieżką setupFailed.
            var confirmed = await ConfirmVersionAsync(cdp, app.Id, session, token).ConfigureAwait(false);

            // Odpowiedź na Page.navigate przychodzi dopiero po commicie nawigacji (sieć), więc nie liczy się do terminu
            // CDP: wolna sieć nie zamienia działającego CDP w CdpUnavailable. Czekanie przerywa tylko Stop albo wyjście.
            var navigated = await cdp.SendAsync("Page.navigate", new Dictionary<string, object?> { ["url"] = manifest.StartUrl }, session.StopToken).ConfigureAwait(false);

            var url = BrowserLaunch.SafeDiagnosticUrl(manifest.StartUrl);
            if (navigated.ValueKind == JsonValueKind.Object
                && navigated.TryGetProperty("errorText", out var errorText)
                && errorText.ValueKind == JsonValueKind.String
                && !string.IsNullOrEmpty(errorText.GetString()))
            {
                _log.Warn(Src, "pageNavigateFailed", new Dictionary<string, object?>
                {
                    ["appId"] = app.Id,
                    ["url"] = url,
                    ["errorText"] = errorText.GetString(),
                });
            }

            _log.Info(Src, "cdpConnected", new Dictionary<string, object?>
            {
                ["appId"] = app.Id,
                ["cdpPort"] = app.CdpPort,
                ["url"] = url,
                ["driverVersion"] = manifest.DriverVersion,
                ["browserVersion"] = BrowserVersion.Format(confirmed),
            });
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            session.Detach(cdp);
            cdp.Dispose();
            CdpFailed(command, app.Id, app.CdpPort, session, "setupFailed", ex.Message);
            return;
        }

        // Reconnect dotyczy tylko sesji po zakończonym starcie: zamknięcie w trakcie setupu to ścieżka CdpUnavailable.
        // Od teraz sesja jest gotowa, więc RenewSession może ją odświeżyć.
        session.MarkReady(initScript, manifest);
        _post(new CommandCompleted(command.CmdId));
        WatchCdp(session, app, initScript, cdp);
    }

    /// <summary>
    /// The first connection of a started browser: the channel on the port of the app, attached and running, or <c>null</c>
    /// after <see cref="CdpFailed"/>.
    /// </summary>
    private async Task<CdpSession?> AttachCdpAsync(StartApp command, string appId, int port, Session session, CancellationToken token)
    {
        ICdpTransport? transport = null;
        try
        {
            transport = await _connect(port, session.Website, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            transport = null;
        }

        if (transport is null)
        {
            CdpFailed(command, appId, port, session, "notConnected", null);
            return null;
        }

        // Cel strony zapamiętany dla reconnectu (story 6.3): tylko adres loopback portu aplikacji.
        session.Endpoint = CdpTargets.LoopbackWebSocket(transport.Endpoint.OriginalString, port);

        var cdp = CreateCdp(session, transport);
        if (!session.TryAttach(cdp))
        {
            cdp.Dispose();
            CdpFailed(command, appId, port, session, "notConnected", null);
            return null;
        }

        cdp.Start();
        return cdp;
    }

    /// <summary>
    /// Binding, <c>Page.enable</c> i skrypt PageRuntime na świeżej sesji CDP (start i reconnect). Bez
    /// <c>Runtime.enable</c> (AD-1): binding działa bez niego, ale nie przechodzi na nowy dokument, więc ponawiamy go
    /// po każdej nawigacji głównej ramki (<see cref="OnCdpEvent"/>). Skrypt rejestrujemy raz na sesję CDP: żyje tyle co
    /// ona, a ponowna rejestracja przy nawigacji uruchomiłaby PageRuntime dwa razy w jednym dokumencie.
    /// </summary>
    private static async Task InstallAsync(CdpSession cdp, string initScript, CancellationToken token)
    {
        await AddBindingAsync(cdp, website: false, token).ConfigureAwait(false);
        await cdp.SendAsync("Page.enable", null, token).ConfigureAwait(false);
        await cdp.SendAsync("Page.addScriptToEvaluateOnNewDocument", new Dictionary<string, object?> { ["source"] = initScript }, token).ConfigureAwait(false);
    }

    /// <summary>
    /// The set-up of a website tile (AD-31), in the order of <see cref="InstallAsync"/>: the binding, <c>Page.enable</c> and the
    /// script, the binding and the script in the isolated world <see cref="WebsiteWorldName"/>. An adopted tile gets no binding
    /// before its first new document (<paramref name="addBinding"/> is <c>false</c>).
    /// </summary>
    private static async Task InstallWebsiteAsync(CdpSession cdp, string script, bool addBinding, CancellationToken token)
    {
        if (addBinding)
        {
            await AddBindingAsync(cdp, website: true, token).ConfigureAwait(false);
        }

        await cdp.SendAsync("Page.enable", null, token).ConfigureAwait(false);
        await cdp.SendAsync(
            "Page.addScriptToEvaluateOnNewDocument",
            new Dictionary<string, object?> { ["source"] = script, ["worldName"] = WebsiteWorldName },
            token).ConfigureAwait(false);
    }

    /// <summary>The binding of the page (AD-7); for a website tile only in the isolated world of its script (AD-31).</summary>
    private static Task AddBindingAsync(CdpSession cdp, bool website, CancellationToken token)
    {
        var parameters = new Dictionary<string, object?> { ["name"] = PageProtocol.BindingName };
        if (website)
        {
            parameters["executionContextName"] = WebsiteWorldName;
        }

        return cdp.SendAsync("Runtime.addBinding", parameters, token);
    }

    /// <summary>
    /// <c>Browser.getVersion</c> potwierdza wersję odczytaną przed startem (AD-13) i zwraca wersję z <c>product</c> albo
    /// <c>null</c>. Różnica daje <c>browserVersionMismatch</c>, a odpowiedź z błędem albo nieczytelny <c>product</c> daje
    /// <c>browserVersionUnconfirmed</c>; start i tak się kończy. Anulowanie (termin CDP, Stop) przechodzi dalej.
    /// </summary>
    private async Task<Version?> ConfirmVersionAsync(CdpSession cdp, string appId, Session session, CancellationToken token)
    {
        JsonElement reply;
        try
        {
            reply = await cdp.SendAsync("Browser.getVersion", null, token).ConfigureAwait(false);
        }
        catch (CdpException ex)
        {
            VersionUnconfirmed(appId, ex.Message);
            PostVersionConfirmed(appId, session, null);
            return null;
        }

        var product = reply.ValueKind == JsonValueKind.Object
            && reply.TryGetProperty("product", out var p)
            && p.ValueKind == JsonValueKind.String
                ? p.GetString()
                : null;
        var actual = BrowserVersion.FromProduct(product);
        if (actual is null)
        {
            VersionUnconfirmed(appId, "unparsableProduct");
            PostVersionConfirmed(appId, session, null);
            return null;
        }

        if (BrowserVersion.Changed(session.BrowserVersion, actual))
        {
            _log.Warn(Src, "browserVersionMismatch", new Dictionary<string, object?>
            {
                ["appId"] = appId,
                ["expected"] = BrowserVersion.Format(session.BrowserVersion),
                ["actual"] = BrowserVersion.Format(actual),
            });
        }

        PostVersionConfirmed(appId, session, actual);
        return actual;
    }

    /// <summary>
    /// The result of the version check as an Event, before the start command completes: `--smoke` fails on a mismatch (ticket 11.8, AD-13) and
    /// the Orchestrator ignores it. The comparison is the one above (<see cref="BrowserVersion.Changed"/>), made once; an unknown version is no mismatch.
    /// </summary>
    private void PostVersionConfirmed(string appId, Session session, Version? actual) =>
        _post(new BrowserVersionConfirmed(
            appId,
            session.BrowserVersion?.ToString(),
            actual?.ToString(),
            BrowserVersion.Changed(session.BrowserVersion, actual)));

    private void VersionUnconfirmed(string appId, string reason) =>
        _log.Warn(Src, "browserVersionUnconfirmed", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["reason"] = reason,
        });

    /// <summary>Sesja CDP, której zdarzenia mają skutek tylko wtedy, gdy jest bieżącym kanałem sesji aplikacji.</summary>
    private CdpSession CreateCdp(Session session, ICdpTransport transport)
    {
        CdpSession? cdp = null;
        var methods = session.Website ? CdpMethods.Website : CdpMethods.Web;
        cdp = new CdpSession(transport, methods, (method, parameters) => OnCdpEvent(session, cdp!, method, parameters));
        return cdp;
    }

    private void CdpFailed(StartApp command, string appId, int port, Session session, string reason, string? detail)
    {
        if (session.StopRequested)
        {
            FailStart(command, "stoppedDuringStart");
            return;
        }

        if (session.Stopping)
        {
            // Proces zakończył się w trakcie łączenia: ProcessExited już poszło, więc bez drugiego ostrzeżenia.
            _log.Info(Src, "cdpAbandoned", new Dictionary<string, object?> { ["appId"] = appId, ["reason"] = "processExited" });
            _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
            return;
        }

        // Proces zostaje: o Failed i zamknięciu decyduje Orchestrator (AD-4). Wersja to FileVersion sprzed startu (AD-13).
        _log.Warn(Src, "cdpUnavailable", new Dictionary<string, object?>
        {
            ["cmdId"] = command.CmdId,
            ["appId"] = appId,
            ["cdpPort"] = port,
            ["timeoutSeconds"] = _cdpConnectTimeout.TotalSeconds,
            ["reason"] = reason,
            ["detail"] = detail,
            ["browserVersion"] = BrowserVersion.Format(session.BrowserVersion),
        });
        _post(new CommandFailed(command.CmdId, ErrorCode.CdpUnavailable));
    }
}
