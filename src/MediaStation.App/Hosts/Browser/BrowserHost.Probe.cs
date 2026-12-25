using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    /// <summary>Czeka na ostatnią sondę aplikacji; zadanie sondy nigdy nie kończy się wyjątkiem.</summary>
    private async Task AwaitProbeAsync(string appId)
    {
        Task? probe;
        lock (_gate)
        {
            _probes.TryGetValue(appId, out probe);
        }

        if (probe is not null)
        {
            await probe.ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Start po sondzie, która adoptowała gotową sesję (bieżący kanał CDP, żywy korzeń): to samo okno i korzeń jeszcze
    /// raz plus <see cref="CommandCompleted"/>, bez kontroli, stopu i startu. Orchestrator stosuje pierwszy z dwóch
    /// <see cref="AppWindowAttached"/> i ignoruje drugi, więc kolejność nie zmienia jego stanu.
    /// </summary>
    private bool TryReuseAdopted(StartApp command, AppEntry app)
    {
        Session? session;
        lock (_gate)
        {
            _sessions.TryGetValue(app.Id, out session);
        }

        if (session is not { Adopted: true, Ready: true, Stopping: false }
            || !session.HasChannel
            || session.Process is not { HasExited: false } process)
        {
            return false;
        }

        _log.Info(Src, "startReusedAdopted", new Dictionary<string, object?>
        {
            ["appId"] = app.Id,
            ["rootPid"] = process.Id,
        });
        _post(new AppWindowAttached(app.Id, session.Hwnd, process.Id, Adopted: true));
        _post(new CommandCompleted(command.CmdId));
        return true;
    }

    /// <summary>
    /// Sonda: pierwszy korzeń z profilem aplikacji (bez <c> --type=</c>) z oknem przeglądarki zostaje adoptowany, o ile
    /// aplikacja nie ma sesji. Host niczego nie uruchamia ani nie zabija; okno i dźwięk to adopcja Orchestratora
    /// (wyciszenie, minimalizacja, shell; AD-5). Każda sonda kończy się jednym wpisem <c>probeExisting</c>.
    /// </summary>
    private async Task ProbeCoreAsync(ProbeExisting command)
    {
        var outcome = "notRunning";
        int? rootPid = null;
        try
        {
            if (!_apps.TryGetValue(command.AppId, out var entry))
            {
                outcome = "unknownApp";
                return;
            }

            if (HasSession(entry.Id))
            {
                outcome = "sessionExists";
                return;
            }

            var profileDir = Path.Combine(_profilesDir, entry.Id);
            IHostProcess? process = null;
            WindowInfo? window = null;
            string? rootLine = null;
            foreach (var (pid, line) in _commandLines())
            {
                if (!BrowserLaunch.CommandLineMatchesProfile(line, profileDir) || !BrowserLaunch.IsBrowserRoot(line))
                {
                    continue;
                }

                if (_findWindow(pid) is not { } found)
                {
                    outcome = "noWindow";
                    continue;
                }

                // Korzeń zniknął między odczytem linii poleceń a otwarciem: nie ma czego adoptować.
                if (_openProcess(pid) is { } opened)
                {
                    process = opened;
                    window = found;
                    rootLine = line;
                    break;
                }
            }

            if (process is null || window is null || rootLine is null)
            {
                return;
            }

            // A website tile has no port of its own: the session takes the one of the command line (AD-31), so no other tile picks it.
            var website = entry as WebsiteApp;
            var port = website is null ? 0 : BrowserLaunch.DebuggingPort(rootLine) ?? 0;
            var session = new Session(entry.Id, adopted: true) { Process = process, Hwnd = window.Hwnd, Website = website is not null, CdpPort = port };
            if (website is not null)
            {
                session.AwaitDocument();
            }

            lock (_gate)
            {
                if (_sessions.ContainsKey(entry.Id))
                {
                    outcome = "sessionExists";
                    return;
                }

                _sessions[entry.Id] = session;
                _exitsReported.Remove(entry.Id);
            }

            outcome = "adopted";
            rootPid = process.Id;
            _log.Info(Src, "appAdopted", new Dictionary<string, object?>
            {
                ["appId"] = entry.Id,
                ["rootPid"] = process.Id,
                ["hwnd"] = window.Hwnd,
                ["class"] = window.ClassName,
            });
            _post(new AppWindowAttached(entry.Id, window.Hwnd, process.Id, Adopted: true));
            WatchExit(session, process);

            if (website is not null)
            {
                await AdoptWebsiteCdpAsync(website, session, port).ConfigureAwait(false);
            }
            else
            {
                await AdoptCdpAsync((WebApp)entry, session, rootLine).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Nieudana sonda (np. WMI) to nie „nic do adopcji”: wpis końcowy mówi failed.
            outcome = "failed";
            if (_apps.TryGetValue(command.AppId, out var failed) && failed is WebsiteApp)
            {
                // No exception text for a website tile: it could hold the address (AD-31).
                _log.Warn(Src, "browserProbeFailed", new Dictionary<string, object?> { ["appId"] = command.AppId, ["error"] = ex.GetType().Name });
            }
            else
            {
                _log.Error(Src, "browserProbeFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId });
            }
        }
        finally
        {
            var data = new Dictionary<string, object?>
            {
                ["appId"] = command.AppId,
                ["outcome"] = outcome,
            };
            if (rootPid is not null)
            {
                data["rootPid"] = rootPid;
            }

            _log.Info(Src, "probeExisting", data);
        }
    }

    private bool HasSession(string appId)
    {
        lock (_gate)
        {
            return _sessions.ContainsKey(appId);
        }
    }

    /// <summary>
    /// CDP po adopcji: tylko gdy korzeń ma port aplikacji, w terminie <c>cdpConnectTimeout</c> połączonym z tokenem
    /// stopu sesji, z <see cref="InstallAsync"/> i odczytem drzewa ramek (bez <c>Page.navigate</c> i odczytu wersji, AD-13).
    /// Sukces czyni sesję gotową i obserwowaną jak po starcie; porażka przy żywym korzeniu daje <c>cdpUnavailable</c> i
    /// <see cref="CdpLost"/>, a sesja zostaje dla Close/Restart. Drzewo ramek daje tylko odniesienie do następnego
    /// porównania, bez reloadu, więc jego błąd to wpis <c>frameTreeUnread</c> i dalej gotowa sesja (AD-10). Po sukcesie
    /// sesja jest gotowa od razu, a <see cref="PageSessionReady"/> albo reload rozstrzyga pytanie strony
    /// (<see cref="ProbeAdoptedDocumentAsync"/>), które biegnie poza zadaniem sondy. A main frame URL from the same tree
    /// read that is outside the manifest's <c>matches</c> (AD-10, "Dokument spoza aplikacji") gets no question: one
    /// navigation to <c>startUrl</c>, or to the <c>unreachableUrl</c> of a network error page that is a document of the app
    /// (<see cref="NavigateForeignDocumentAsync"/>, DW-204), also outside the probe task, and the session remembers it until
    /// the first accepted <c>hello</c> (<c>trigger: adoption</c> up to then, DW-205).
    /// </summary>
    private async Task AdoptCdpAsync(WebApp app, Session session, string rootLine)
    {
        var assets = LoadPageAssets(app);
        if (assets.InitScript is not { } initScript || assets.Manifest is not { } manifest)
        {
            AdoptedCdpFailed(app.Id, app.CdpPort, session, assets.Reason ?? "pageAssetInvalid", assets.File, assets.Detail);
            return;
        }

        if (!BrowserLaunch.HasDebuggingPort(rootLine, app.CdpPort))
        {
            AdoptedCdpFailed(app.Id, app.CdpPort, session, "portMismatch", null, null);
            return;
        }

        using var deadline = new CancellationTokenSource(_cdpConnectTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, session.StopToken);
        var token = linked.Token;
        if (await AttachAdoptedCdpAsync(app.Id, app.CdpPort, session, token).ConfigureAwait(false) is not { } cdp)
        {
            return;
        }

        FrameTree? tree = null;
        try
        {
            // The page already runs: no Browser.getVersion ("not at adoption", AD-13); Page.navigate only for a document outside the app, after MarkReady.
            await InstallAsync(cdp, initScript, token).ConfigureAwait(false);
            session.MarkInstalled(cdp);
            try
            {
                tree = await ReadFrameTreeAsync(cdp, token).ConfigureAwait(false);
            }
            catch (CdpException ex)
            {
                // Zdrowa przejęta strona nie przechodzi w Failed; zostaje przypadek pierwszego odnowienia bez odniesienia.
                _log.Warn(Src, "frameTreeUnread", new Dictionary<string, object?>
                {
                    ["appId"] = app.Id,
                    ["reason"] = ex.Message,
                });
            }
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            session.Detach(cdp);
            cdp.Dispose();
            AdoptedCdpFailed(app.Id, app.CdpPort, session, "setupFailed", null, ex.Message);
            return;
        }

        if (!session.IsCurrent(cdp))
        {
            // Stop albo wyjście procesu w trakcie setupu: kanał zabrał Stop, nic więcej nie idzie.
            session.Detach(cdp);
            cdp.Dispose();
            AdoptedCdpFailed(app.Id, app.CdpPort, session, "setupFailed", null, "stopping");
            return;
        }

        // Tylko zapis odniesienia: o reloadzie adopcji decyduje pytanie strony, nie porównanie dokumentów (AD-1, AD-10).
        if (tree is { } read)
        {
            _ = session.CheckDocument(read.LoaderId);
        }

        _log.Info(Src, "cdpConnected", new Dictionary<string, object?>
        {
            ["appId"] = app.Id,
            ["cdpPort"] = app.CdpPort,
            ["adopted"] = true,
        });

        // Only a known URL outside `matches` is foreign; an unread tree or a tree without `url` takes the question (AD-10).
        // The mark comes before the channel is watched, so a drop right after it already carries `trigger: adoption`.
        var frame = tree is { } t ? manifest.ClassifyFrame(t.Url, t.UnreachableUrl) : null;
        var foreign = frame is { Kind: FrameKind.Foreign };
        if (foreign)
        {
            session.MarkForeign();
        }

        session.MarkReady(initScript, manifest);
        WatchCdp(session, app, initScript, cdp);

        if (frame is { Kind: FrameKind.Foreign })
        {
            LogAdoptionProbed(session, "foreign", "navigate", frame);

            // Fire-and-forget like the question: Start, actions, Home, reconnect and Stop do not wait for the navigation.
            _ = NavigateForeignDocumentAsync(session, cdp, frame, AdoptionTrigger);
            return;
        }

        // Fire-and-forget: Start, akcje, reconnect i Stop nie czekają na wątek strony, a host nie ma własnego terminu (AD-10).
        // The question stays open on the session until it is settled, so a Renew or a drop in between carries it to the next channel (DW-137).
        session.OpenAdoptionQuestion();
        _ = ProbeAdoptedDocumentAsync(session, cdp);
    }

    /// <summary>
    /// The channel of an adopted browser on <paramref name="port"/>, attached and running, or <c>null</c> after
    /// <see cref="AdoptedCdpFailed"/>. The first page target of the list stays the target of every reconnect.
    /// </summary>
    private async Task<CdpSession?> AttachAdoptedCdpAsync(string appId, int port, Session session, CancellationToken token)
    {
        ICdpTransport? transport;
        try
        {
            transport = await _connect(port, token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            transport = null;
        }

        if (transport is null)
        {
            AdoptedCdpFailed(appId, port, session, "notConnected", null, null);
            return null;
        }

        // Pierwszy cel strony z /json/list konektora (jak przy starcie) zostaje celem reconnectu i odświeżenia.
        session.Endpoint = CdpTargets.LoopbackWebSocket(transport.Endpoint.OriginalString, port);

        var cdp = CreateCdp(session, transport);
        if (!session.TryAttach(cdp))
        {
            cdp.Dispose();
            AdoptedCdpFailed(appId, port, session, "notConnected", null, null);
            return null;
        }

        cdp.Start();
        return cdp;
    }

    /// <summary>
    /// Pytanie adopcji (AD-7, AD-10, DW-72): koperta <c>probe</c> przez <see cref="DeliverAsync"/> tylko na kanale adopcji.
    /// <c>noRuntime</c> (dokument załadowany w przerwie MediaStation, bez skryptu) daje jeden <c>Page.reload</c> z
    /// <c>trigger: adoption</c>, a gotowość przychodzi dopiero z <c>hello</c>; spóźniony <c>null</c> po nawigacji głównej ramki
    /// albo przyjętym <c>hello</c> (<c>lateNull</c>) i każdy inny wynik dają <see cref="PageSessionReady"/> bez reloadu.
    /// Kanał zamykany w chwili odpowiedzi nie ma skutku (Stop, <c>{noChannel, ready}</c>). The question is open from the send to the answer on the
    /// current channel, an accepted <c>hello</c> or a Stop, and it survives a change of channel (DW-137): an answer from a replaced channel is
    /// <c>{noChannel, carried}</c> on <c>info</c> and has no effect, and the reconnect or Renew that finds the same document asks the question again on the
    /// new channel (<see cref="ReconnectAsync"/>), where a <c>null</c> gives the one reload of the adoption. Jeden wpis
    /// <c>adoptionProbed</c> na wynik; zadanie nie kończy się wyjątkiem, bo nikt go nie obserwuje.
    /// </summary>
    private async Task ProbeAdoptedDocumentAsync(Session session, CdpSession cdp)
    {
        try
        {
            var result = await DeliverAsync(
                session.AppId,
                () => PageProtocol.InboundEnvelope<object?>(PageProtocol.ProbeType, $"{_messagePrefix}-{Interlocked.Increment(ref _messageSeq)}", null),
                cdp).ConfigureAwait(false);

            if (result != "noRuntime")
            {
                switch (session.SettleAdoptionAnswer(cdp, channelGone: result == "sendFailed" && cdp.Closed.IsCompleted))
                {
                    case AdoptionNullDecision.Stopped:
                        // After a Stop nothing goes: neither a reload nor a readiness.
                        LogAdoptionProbed(session, "noChannel", "ready");
                        return;
                    case AdoptionNullDecision.Carried:
                        // Another channel is current and the question is still open: the reconnect asks it again, so this answer has no effect.
                        LogAdoptionProbed(session, "noChannel", "carried");
                        return;
                }

                LogAdoptionProbed(session, result, "ready");
                ReportSessionReady(session);
                return;
            }

            // `null` rozstrzyga jedna decyzja sesji pod jej zamkiem: kanał, dowód dokumentu ze skryptem i jedyny reload naraz.
            switch (session.DecideAdoptionNull(cdp))
            {
                case AdoptionNullDecision.Stopped:
                    LogAdoptionProbed(session, "noChannel", "ready");
                    break;
                case AdoptionNullDecision.Carried:
                    LogAdoptionProbed(session, "noChannel", "carried");
                    break;
                case AdoptionNullDecision.Reload:
                    LogAdoptionProbed(session, result, "reload");
                    await ReloadReplacedDocumentAsync(session, cdp, "adoption").ConfigureAwait(false);
                    break;
                default:
                    LogAdoptionProbed(session, result, "lateNull");
                    ReportSessionReady(session);
                    break;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["appId"] = session.AppId });
        }
    }

    /// <summary>
    /// Wpis wyniku pytania adopcji: <c>Info</c> dla wyników AD-7 i <c>noRuntime</c> oraz dla odpowiedzi przeniesionej na następny kanał
    /// (<c>action: carried</c>, DW-137), <c>Warn</c> dla braku dowodu. A
    /// document outside the app is <c>{foreign, navigate, origin, target}</c> on <c>Info</c>, with the origin, the <c>target</c>
    /// of the navigation (<c>startUrl</c> | <c>unreachableUrl</c>) and, for a network error page with a known address, its
    /// <c>unreachableOrigin</c>; never a path.
    /// </summary>
    private void LogAdoptionProbed(Session session, string result, string action, FrameClassification? frame = null)
    {
        var data = new Dictionary<string, object?>
        {
            ["appId"] = session.AppId,
            ["result"] = result,
            ["action"] = action,
        };
        if (result == "foreign" && frame is not null)
        {
            data["origin"] = frame.Origin;
            data["target"] = frame.TargetName;
            if (frame.UnreachableOrigin is not null)
            {
                data["unreachableOrigin"] = frame.UnreachableOrigin;
            }
        }

        if (result is "noRuntime" or "foreign" || DeliverResults.Contains(result) || action == "carried")
        {
            _log.Info(Src, "adoptionProbed", data);
        }
        else
        {
            _log.Warn(Src, "adoptionProbed", data);
        }
    }

    /// <summary>
    /// Adopcja bez CDP: przy żywym korzeniu i bez Stopu <c>cdpUnavailable</c> i jeden <see cref="CdpLost"/> (AD-10);
    /// po Stopie albo wyjściu procesu tylko wpis informacyjny, bo te ścieżki raportują same.
    /// </summary>
    private void AdoptedCdpFailed(string appId, int port, Session session, string reason, string? file, string? detail)
    {
        var exited = session.Process is not { HasExited: false };
        if (session.Stopping || session.StopToken.IsCancellationRequested || exited)
        {
            _log.Info(Src, "cdpAbandoned", new Dictionary<string, object?>
            {
                ["appId"] = appId,
                ["reason"] = exited ? "processExited" : "stopped",
                ["adopted"] = true,
            });
            return;
        }

        var data = new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["cdpPort"] = port,
            ["reason"] = reason,
            ["adopted"] = true,
        };
        if (file is not null)
        {
            data["file"] = file;
        }

        if (detail is not null)
        {
            data["detail"] = detail;
        }

        _log.Warn(Src, "cdpUnavailable", data);
        _post(new CdpLost(appId));
    }
}
