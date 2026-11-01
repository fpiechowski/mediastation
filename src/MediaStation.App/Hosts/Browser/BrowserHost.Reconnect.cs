using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    /// <summary>Wyzwalacz pętli reconnectu w logach: zamknięty socket bieżącej sesji CDP.</summary>
    private const string ClosedTrigger = "cdpClosed";

    /// <summary>Przerwy przed kolejnymi próbami reconnectu; po wyczerpaniu listy obowiązuje ostatnia (2 s).</summary>
    private static readonly TimeSpan[] ReconnectBackoff =
    [
        TimeSpan.FromMilliseconds(250),
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
    ];

    /// <summary>Zamknięcie bieżącej sesji CDP żywej aplikacji uruchamia reconnect (<see cref="OnCdpClosed"/>).</summary>
    private void WatchCdp(Session session, WebApp app, string initScript, CdpSession cdp) =>
        _ = cdp.Closed.ContinueWith(
            _ => OnCdpClosed(session, app, initScript, cdp),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

    /// <summary>
    /// Socket CDP zamknął się bez Stopu i wyjścia procesu: sesja traci kanał (<c>Cdp == null</c>), a termin
    /// <c>cdpReconnectTimeout</c> liczy się od tej chwili na zegarze hosta.
    /// </summary>
    private void OnCdpClosed(Session session, WebApp app, string initScript, CdpSession cdp)
    {
        try
        {
            if (!session.Detach(cdp))
            {
                return;
            }

            // Zwolnienie zaraz po zdjęciu: Stop, który zdążył pomiędzy, dostał już null i tej sesji nie zamknie.
            cdp.Dispose();
            if (session.Stopping)
            {
                return;
            }

            var closedAt = _time.GetTimestamp();
            var deadline = new CancellationTokenSource(_cdpReconnectTimeout, _time);
            session.Reconnecting = true;
            _log.Info(Src, "cdpClosed", new Dictionary<string, object?>
            {
                ["appId"] = session.AppId,
                ["timeoutSeconds"] = _cdpReconnectTimeout.TotalSeconds,
            });
            _ = Task.Run(() => ReconnectAsync(session, app, initScript, closedAt, deadline, ClosedTrigger));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "cdpReconnectFailed", ex, new Dictionary<string, object?> { ["appId"] = session.AppId });
        }
    }

    /// <summary>
    /// Pętla reconnectu do tego samego celu strony: przed kolejnymi próbami 250 ms, 500 ms, 1 s, potem co 2 s, liczone
    /// od zamknięcia, a dalej od startu poprzedniej próby. Każda próba i każde wywołanie setupu jest ograniczone
    /// terminem połączonym z tokenem stopu sesji. Wyjście procesu i Stop kończą pętlę po cichu; upływ terminu przy
    /// żywym procesie daje <c>cdpLost</c> i jeden <see cref="CdpLost"/>, a sesja zostaje zarejestrowana, żeby
    /// Close/Restart z AppMenu zatrzymały drzewo. <paramref name="trigger"/> (<c>cdpClosed</c> albo <c>renewSession</c>)
    /// trafia do <c>cdpReconnected</c> i <c>cdpLost</c>. Flaga <see cref="Session.Reconnecting"/> jest ustawiona przed
    /// startem pętli i zdejmowana na jej końcu (przy sukcesie przed obserwacją nowego kanału, którego zamknięcie zaczyna
    /// własną pętlę). Inny dokument na udanej próbie daje po obserwacji kanału <c>cdpDocumentReplaced</c> i
    /// <see cref="ReloadReplacedDocumentAsync"/>; flaga jest wtedy zdjęta, więc Renew w czasie czekania działa normalnie. Ten sam dokument daje od razu
    /// <see cref="PageSessionReady"/>, a inny dopiero po <c>hello</c>.
    /// </summary>
    private async Task ReconnectAsync(Session session, WebApp app, string initScript, long closedAt, CancellationTokenSource deadline, string trigger)
    {
        var reconnecting = true;
        try
        {
            using (deadline)
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, session.StopToken))
            {
                var token = linked.Token;
                var attempts = 0;
                var previous = closedAt;
                try
                {
                    while (true)
                    {
                        var wait = ReconnectBackoff[Math.Min(attempts, ReconnectBackoff.Length - 1)] - _time.GetElapsedTime(previous);
                        if (wait > TimeSpan.Zero)
                        {
                            await Task.Delay(wait, _time, token).ConfigureAwait(false);
                        }

                        token.ThrowIfCancellationRequested();
                        previous = _time.GetTimestamp();
                        attempts++;
                        if (await TryReconnectOnceAsync(session, initScript, token).ConfigureAwait(false) is { } reconnected)
                        {
                            // Flaga zdjęta przed wpisem: kolejne odświeżenie po `cdpReconnected` nie trafi w `reconnecting`.
                            reconnecting = false;
                            session.Reconnecting = false;
                            _log.Info(Src, "cdpReconnected", new Dictionary<string, object?>
                            {
                                ["appId"] = session.AppId,
                                ["attempts"] = attempts,
                                ["elapsedMs"] = (long)_time.GetElapsedTime(closedAt).TotalMilliseconds,
                                ["trigger"] = trigger,
                            });
                            WatchCdp(session, app, initScript, reconnected.Cdp);
                            if (reconnected.DocumentReplaced)
                            {
                                _log.Info(Src, "cdpDocumentReplaced", new Dictionary<string, object?>
                                {
                                    ["appId"] = session.AppId,
                                    ["trigger"] = trigger,
                                });
                                await ReloadReplacedDocumentAsync(session, reconnected.Cdp, trigger).ConfigureAwait(false);
                            }
                            else
                            {
                                ReportSessionReady(session);
                            }

                            return;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    // Termin, Stop albo wyjście procesu: rozstrzyga sprawdzenie poniżej.
                }

                // Wyjście procesu (ProcessExited już poszło) i Stop kończą reconnect bez CdpLost.
                if (session.Stopping
                    || session.StopToken.IsCancellationRequested
                    || !deadline.IsCancellationRequested
                    || session.Process is not { HasExited: false })
                {
                    return;
                }

                _log.Warn(Src, "cdpLost", new Dictionary<string, object?>
                {
                    ["appId"] = session.AppId,
                    ["timeoutSeconds"] = _cdpReconnectTimeout.TotalSeconds,
                    ["attempts"] = attempts,
                    ["trigger"] = trigger,
                });
                _post(new CdpLost(session.AppId));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "cdpReconnectFailed", ex, new Dictionary<string, object?> { ["appId"] = session.AppId });
        }
        finally
        {
            if (reconnecting)
            {
                session.Reconnecting = false;
            }
        }
    }

    /// <summary>
    /// Strona jest gotowa na komunikaty (AD-10, AD-14): host podaje sam fakt, a o <c>pause</c> decyduje Orchestrator według stanu aplikacji,
    /// bez względu na wyzwalacz. Zamknięta albo zamykana sesja niczego nie zgłasza.
    /// </summary>
    private void ReportSessionReady(Session session)
    {
        if (!session.HasChannel)
        {
            return;
        }

        _log.Info(Src, "pageSessionReady", new Dictionary<string, object?> { ["appId"] = session.AppId });
        _post(new PageSessionReady(session.AppId));
    }

    /// <summary>
    /// Jedna próba: transport do zapamiętanego celu, setup na nowej sesji i odczyt drzewa ramek; zwraca zainstalowaną
    /// bieżącą sesję z informacją, czy to inny dokument niż odniesienie, albo <c>null</c>. Transport, który przyjdzie po
    /// terminie, Stopie albo wyjściu procesu, jest zwalniany bez skutku. Błąd odczytu drzewa to nieudana próba.
    /// </summary>
    private async Task<(CdpSession Cdp, bool DocumentReplaced)?> TryReconnectOnceAsync(Session session, string initScript, CancellationToken token)
    {
        if (session.Endpoint is not { } endpoint)
        {
            return null;
        }

        var attempt = ConnectSafelyAsync(endpoint, token);
        ICdpTransport? transport;
        try
        {
            transport = await attempt.WaitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Spóźniony transport porzuconej próby nie może ożyć jako kanał sesji.
            _ = attempt.ContinueWith(
                late => late.Result?.Dispose(),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously | TaskContinuationOptions.OnlyOnRanToCompletion,
                TaskScheduler.Default);
            throw;
        }

        if (transport is null)
        {
            return null;
        }

        var cdp = CreateCdp(session, transport);
        if (token.IsCancellationRequested || !session.TryAttach(cdp))
        {
            cdp.Dispose();
            token.ThrowIfCancellationRequested();
            return null;
        }

        cdp.Start();
        string loaderId;
        try
        {
            // Setup i odczyt drzewa, bez Page.navigate (strona już jest) i bez powtarzania czegokolwiek z przerwy. Odczyt
            // po rejestracji skryptu (AD-10): dokument załadowany po niej ma PageRuntime, a wcześniejszy pokaże inny loaderId.
            await InstallAsync(cdp, initScript, token).ConfigureAwait(false);
            session.MarkInstalled(cdp);
            loaderId = await ReadFrameLoaderIdAsync(cdp, token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            session.Detach(cdp);
            cdp.Dispose();
            token.ThrowIfCancellationRequested();
            return null;
        }

        if (token.IsCancellationRequested || !session.IsCurrent(cdp))
        {
            session.Detach(cdp);
            cdp.Dispose();
            token.ThrowIfCancellationRequested();
            return null;
        }

        return (cdp, session.CheckDocument(loaderId));
    }

    /// <summary>Wywołanie seamu reconnectu, które nigdy nie rzuca: wyjątek albo anulowanie to nieudana próba.</summary>
    private async Task<ICdpTransport?> ConnectSafelyAsync(Uri endpoint, CancellationToken token)
    {
        try
        {
            return await _reconnect(endpoint, token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
