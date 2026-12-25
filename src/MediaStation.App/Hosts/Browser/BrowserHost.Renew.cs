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
    /// <summary>Wyzwalacz pętli reconnectu w logach: <see cref="RenewSession"/> po wybudzeniu.</summary>
    private const string RenewTrigger = "renewSession";

    /// <summary>
    /// Odświeżenie: zarejestrowana, niezamykana, gotowa sesja bez trwającego reconnectu oddaje atomowo bieżący kanał,
    /// który jest zamykany, a pętla reconnectu (backoff i termin 6.3) łączy się z zapamiętanym celem. Zamknięty stary
    /// kanał nie uruchamia drugiej pętli, bo <see cref="Session.Detach"/> zwraca dla niego <c>false</c>.
    /// </summary>
    private void RenewCore(RenewSession command)
    {
        try
        {
            Session? session;
            lock (_gate)
            {
                _sessions.TryGetValue(command.AppId, out session);
            }

            CdpSession? old = null;
            AppEntry? app = null;
            string outcome;
            if (session is null || !_apps.TryGetValue(command.AppId, out app))
            {
                outcome = "noSession";
            }
            else if (session.Stopping)
            {
                outcome = "stopping";
            }
            else if (!session.Ready)
            {
                outcome = "notReady";
            }
            else if (session.Reconnecting)
            {
                outcome = "reconnecting";
            }
            else if ((old = session.DetachCurrent()) is null)
            {
                outcome = "noCdp";
            }
            else
            {
                session.Reconnecting = true;
                outcome = "renewing";
            }

            // A web session reconnects with its script; a website tile has none (AD-31).
            var initScript = session?.InitScript;
            if (old is null || session is null || app is null || (app is WebApp && initScript is null))
            {
                LogRenew(command.AppId, outcome);
                return;
            }

            // Chwila odświeżenia i termin przed wpisem: backoff i termin liczą się od zdjęcia kanału.
            old.Dispose();
            var renewedAt = _time.GetTimestamp();
            var deadline = new CancellationTokenSource(_cdpReconnectTimeout, _time);
            LogRenew(command.AppId, outcome);
            _ = Task.Run(() => ReconnectAsync(session, app, initScript, renewedAt, deadline, RenewTrigger));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "renewSessionFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId });
        }
    }

    private void LogRenew(string appId, string outcome) =>
        _log.Info(Src, "renewSession", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["outcome"] = outcome,
        });
}
