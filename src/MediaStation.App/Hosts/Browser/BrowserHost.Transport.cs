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
    /// <summary>Wyniki <c>deliver</c> strony (AD-7). Inna wartość to <c>unexpected</c>, więc treść strony nie trafia do logu.</summary>
    private static readonly HashSet<string> DeliverResults = new(StringComparer.Ordinal)
    {
        "handled", "unhandled", "duplicate", "invalid", "version", "error",
    };

    /// <summary>
    /// Results that mean the page was not reached (no session, no channel, no PageRuntime in the document, a failed send), as opposed
    /// to an answer of a live page. While the adoption waits for the page they are expected (ticket 12.12, AD-14).
    /// </summary>
    private static readonly HashSet<string> PageNotReachedResults = new(StringComparer.Ordinal)
    {
        "noSession", "noChannel", "noRuntime", "sendFailed",
    };

    /// <summary>Losowy prefiks <c>id</c>: dokument przeżywa restart MediaStation, a strona pamięta ostatnie <c>id</c> (AD-7).</summary>
    private readonly string _messagePrefix = Guid.NewGuid().ToString("N");

    private long _messageSeq;

    /// <summary>Between the prefix and the <c>cmdId</c> in the <c>id</c> of an <c>action</c> envelope (AD-7).</summary>
    private const string ActionIdInfix = "-a";

    /// <summary>Między prefiksem a <c>cmdId</c> w <c>id</c> koperty <c>back</c> (AD-7).</summary>
    private const string BackIdInfix = "-b";

    /// <summary>Między prefiksem a <c>cmdId</c> w <c>id</c> koperty <c>pause</c> (AD-7).</summary>
    private const string PauseIdInfix = "-p";

    /// <summary>Między prefiksem a <c>cmdId</c> w <c>id</c> koperty <c>prepareClose</c> (AD-7).</summary>
    private const string CloseIdInfix = "-c";

    /// <summary>Between the prefix and the <c>cmdId</c> in the <c>id</c> of an <c>osk</c> envelope (AD-7).</summary>
    private const string OskIdInfix = "-o";

    /// <summary>
    /// Dostarcza Action do strony (AD-7), fire-and-forget. Wysyłka startuje na wątku wołającego, bez <c>Task.Run</c>, więc
    /// kolejność wysłania jest kolejnością komend; czekanie na stronę idzie już poza tym wątkiem.
    /// A dropped key is a warning, or <c>info</c> with <c>reason: adoptionPending</c> when <see cref="SendPageAction.AdoptionPending"/>
    /// says the adoption still waits for the page and the page was not reached; the host takes this only from the command (AD-10, AD-14).
    /// </summary>
    public void SendAction(SendPageAction command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = DeliverActionAsync(command);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        }
    }

    /// <summary>
    /// Dostarcza Back do strony (AD-7), fire-and-forget jak <see cref="SendAction"/>. Nieudane dostarczenie zostaje w logu bez Eventu,
    /// a wyjście daje termin w Orchestratorze.
    /// The drop is a warning, or <c>info</c> with <c>reason: adoptionPending</c> when <see cref="SendPageBack.AdoptionPending"/> says the
    /// adoption still waits for the page and the page was not reached (DW-189); the host takes this only from the command (AD-10, AD-14).
    /// </summary>
    public void SendBack(SendPageBack command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = DeliverBackAsync(command);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        }
    }

    /// <summary>
    /// Dostarcza <c>pause</c> do strony (AD-5, AD-7), fire-and-forget jak <see cref="SendAction"/>. Nieudane dostarczenie to wpis i
    /// <see cref="PagePauseDropped"/>, bo reszta opuszczenia nie ma na co czekać.
    /// The entry is a warning, or <c>info</c> with <c>reason: adoptionPending</c> (also in the Event) when
    /// <see cref="SendPagePause.AdoptionPending"/> says the adoption still waits for the page and the page was not reached (DW-189).
    /// </summary>
    public void SendPause(SendPagePause command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = DeliverPauseAsync(command);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        }
    }

    /// <summary>
    /// Dostarcza <c>prepareClose</c> do strony (AD-7, AD-14), fire-and-forget jak <see cref="SendAction"/>. Nieudane dostarczenie to wpis i
    /// <see cref="PagePrepareCloseDropped"/>, bo stop nie ma na co czekać; host nie ma własnego terminu, a stop przyjdzie osobną komendą.
    /// The entry is a warning, or <c>info</c> when <see cref="SendPagePrepareClose.AppFailed"/> says the close started in <c>Failed</c>,
    /// or <c>info</c> with <c>reason: adoptionPending</c> (also in the Event) when <see cref="SendPagePrepareClose.AdoptionPending"/> says the
    /// adoption still waits for the page and the page was not reached. The host takes the level only from the command and never from
    /// the tile state or the session (AD-10, AD-14).
    /// </summary>
    public void SendPrepareClose(SendPagePrepareClose command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = DeliverPrepareCloseAsync(command);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        }
    }

    /// <summary>
    /// Delivers <c>osk{active}</c> to the page (AD-7, AD-9), fire-and-forget like <see cref="SendAction"/>. An undelivered message is <c>info</c> with
    /// <c>reason: adoptionPending</c> when <see cref="SendPageOsk.AdoptionPending"/> says the adoption still waits for the page and the page was not
    /// reached, otherwise a warning; the host takes this only from the command (AD-10, AD-14).
    /// </summary>
    public void SendOsk(SendPageOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = DeliverOskAsync(command);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        }
    }

    /// <summary>
    /// Wyrażenie transportu z AD-7. <paramref name="json"/> to tekst koperty, a serializacja daje z niego literał stringu JS
    /// (domyślny enkoder zapisuje cudzysłowy jako sekwencje ucieczki Unicode); obiekt zamiast stringu dałby <c>invalid</c> w <c>parseInbound</c>.
    /// </summary>
    internal static string DeliverExpression(string json) =>
        "(()=>{const d={json:" + JsonSerializer.Serialize(json) + ",result:null};window.dispatchEvent(new CustomEvent('"
        + PageProtocol.DeliverEventName + "',{detail:d}));return d.result;})()";

    /// <summary>
    /// Jedno <c>Runtime.evaluate</c> na bieżącym kanale sesji (AD-1). Brak kanału to odrzucenie: nic nie czeka na reconnect
    /// i nic nie jest ponawiane. Zwraca wynik dostarczenia strony albo <c>noSession</c>, <c>noChannel</c>, <c>sendFailed</c>.
    /// Z <paramref name="only"/> wysyła tylko na ten kanał: inny bieżący kanał to <c>noChannel</c> (pytanie adopcji, AD-10).
    /// </summary>
    private async Task<string> DeliverAsync(string appId, Func<string> envelope, CdpSession? only = null)
    {
        Session? session;
        lock (_gate)
        {
            _sessions.TryGetValue(appId, out session);
        }

        if (session is null)
        {
            return "noSession";
        }

        if (session.Channel is not { } cdp || (only is not null && !ReferenceEquals(cdp, only)))
        {
            return "noChannel";
        }

        try
        {
            var reply = await cdp.SendAsync("Runtime.evaluate", new Dictionary<string, object?>
            {
                ["expression"] = DeliverExpression(envelope()),
                ["returnByValue"] = true,
                ["silent"] = true,
            }).ConfigureAwait(false);

            return ReadDeliverResult(reply);
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            // Treść błędu CDP zostaje poza logiem: pochodzi z przeglądarki i może nieść treść strony.
            return "sendFailed";
        }
    }

    /// <summary>
    /// Delivery of <c>action</c>, with the <c>id</c> <c>{prefix}-a{cmdId}</c> that comes back in <c>actionResult</c>. The task never ends with an
    /// exception, because nobody observes it.
    /// </summary>
    private async Task DeliverActionAsync(SendPageAction command)
    {
        try
        {
            var result = await DeliverAsync(
                command.AppId,
                () => PageProtocol.InboundEnvelope(PageProtocol.ActionType, $"{_messagePrefix}{ActionIdInfix}{command.CmdId}", new PageAction(command.Key))).ConfigureAwait(false);
            if (result == "handled")
            {
                _log.Info(Src, "pageActionDelivered", ActionData(command));
            }
            else
            {
                DropAction(command, result);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, ActionData(command));
        }
    }

    /// <summary>
    /// Delivery of <c>osk</c>, with the <c>id</c> <c>{prefix}-o{cmdId}</c>; the page answers nothing, so only the delivery result counts. The task never
    /// ends with an exception, because nobody observes it. No text is involved (AD-9).
    /// </summary>
    private async Task DeliverOskAsync(SendPageOsk command)
    {
        try
        {
            var result = await DeliverAsync(
                command.AppId,
                () => PageProtocol.InboundEnvelope(PageProtocol.OskType, $"{_messagePrefix}{OskIdInfix}{command.CmdId}", new PageOsk(command.Active))).ConfigureAwait(false);
            var data = new Dictionary<string, object?>
            {
                ["appId"] = command.AppId,
                ["cmdId"] = command.CmdId,
                ["active"] = command.Active,
            };
            if (result == "handled")
            {
                _log.Info(Src, "pageOskDelivered", data);
            }
            else if (ExpectedWhileAdoptionPending(command.AdoptionPending, result))
            {
                // The adopted page has not answered yet (AD-14): a missing hello has its own cdpLost on warn.
                data["reason"] = PageDropReasons.AdoptionPending;
                _log.Info(Src, "pageOskDropped", data);
            }
            else
            {
                data["reason"] = result;
                _log.Warn(Src, "pageOskDropped", data);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId, ["cmdId"] = command.CmdId });
        }
    }

    /// <summary>
    /// Dostarczenie <c>back</c>, z <c>id</c> <c>{prefiks}-b{cmdId}</c>, które wraca w <c>backResult</c>. Zadanie nie kończy się wyjątkiem,
    /// bo nikt go nie obserwuje. Wynik inny niż <c>handled</c> to odrzucenie, a odpowiedź strony nie przyjdzie.
    /// </summary>
    private async Task DeliverBackAsync(SendPageBack command)
    {
        try
        {
            var result = await DeliverAsync(
                command.AppId,
                () => PageProtocol.InboundEnvelope<object?>(PageProtocol.BackType, $"{_messagePrefix}{BackIdInfix}{command.CmdId}", null)).ConfigureAwait(false);
            var data = new Dictionary<string, object?> { ["appId"] = command.AppId, ["cmdId"] = command.CmdId };
            if (result == "handled")
            {
                _log.Info(Src, "pageBackDelivered", data);
            }
            else if (ExpectedWhileAdoptionPending(command.AdoptionPending, result))
            {
                // The adopted page has not answered yet (DW-189): a missing hello has its own cdpLost on warn.
                data["reason"] = PageDropReasons.AdoptionPending;
                _log.Info(Src, "pageBackDropped", data);
            }
            else
            {
                data["reason"] = result;
                _log.Warn(Src, "pageBackDropped", data);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId, ["cmdId"] = command.CmdId });
        }
    }

    /// <summary>
    /// Dostarczenie <c>pause</c>, z <c>id</c> <c>{prefiks}-p{cmdId}</c>, które wraca w <c>pauseResult</c>. Zadanie nie kończy się wyjątkiem,
    /// bo nikt go nie obserwuje. Wynik inny niż <c>handled</c> to odrzucenie: odpowiedź strony nie przyjdzie, więc idzie Event z powodem.
    /// </summary>
    private async Task DeliverPauseAsync(SendPagePause command)
    {
        try
        {
            var result = await DeliverAsync(
                command.AppId,
                () => PageProtocol.InboundEnvelope<object?>(PageProtocol.PauseType, $"{_messagePrefix}{PauseIdInfix}{command.CmdId}", null)).ConfigureAwait(false);
            var data = new Dictionary<string, object?> { ["appId"] = command.AppId, ["cmdId"] = command.CmdId };
            if (result == "handled")
            {
                _log.Info(Src, "pagePauseDelivered", data);
            }
            else if (ExpectedWhileAdoptionPending(command.AdoptionPending, result))
            {
                // The adopted page has not answered yet (DW-189): a missing hello has its own cdpLost on warn.
                data["reason"] = PageDropReasons.AdoptionPending;
                _log.Info(Src, "pagePauseDropped", data);
                _post(new PagePauseDropped(command.AppId, command.CmdId, PageDropReasons.AdoptionPending));
            }
            else
            {
                data["reason"] = result;
                _log.Warn(Src, "pagePauseDropped", data);
                _post(new PagePauseDropped(command.AppId, command.CmdId, result));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId, ["cmdId"] = command.CmdId });
        }
    }

    /// <summary>
    /// Dostarczenie <c>prepareClose</c>, z <c>id</c> <c>{prefiks}-c{cmdId}</c>, które wraca w <c>closeReady</c>. Zadanie nie kończy się wyjątkiem,
    /// bo nikt go nie obserwuje. Wynik inny niż <c>handled</c> to odrzucenie: odpowiedź strony nie przyjdzie, więc idzie Event z powodem.
    /// </summary>
    private async Task DeliverPrepareCloseAsync(SendPagePrepareClose command)
    {
        try
        {
            var result = await DeliverAsync(
                command.AppId,
                () => PageProtocol.InboundEnvelope<object?>(PageProtocol.PrepareCloseType, $"{_messagePrefix}{CloseIdInfix}{command.CmdId}", null)).ConfigureAwait(false);
            var data = new Dictionary<string, object?> { ["appId"] = command.AppId, ["cmdId"] = command.CmdId };
            if (result == "handled")
            {
                _log.Info(Src, "pagePrepareCloseDelivered", data);
            }
            else if (command.AppFailed)
            {
                // A close from Failed expects no live page session (AD-14): the failure already has its own entry when the page was lost
                // (cdpLost or pageMessageRejected, both warn). processExited is an info entry of the host, and appStateChanged to failed
                // is info too until DW-175 makes it warn (AD-14, "Wejście w Failed").
                data["reason"] = result;
                _log.Info(Src, "pagePrepareCloseDropped", data);
                _post(new PagePrepareCloseDropped(command.AppId, command.CmdId, result));
            }
            else if (ExpectedWhileAdoptionPending(command.AdoptionPending, result))
            {
                // The adopted page has not answered yet (ticket 12.12): a missing hello has its own cdpLost on warn.
                data["reason"] = PageDropReasons.AdoptionPending;
                _log.Info(Src, "pagePrepareCloseDropped", data);
                _post(new PagePrepareCloseDropped(command.AppId, command.CmdId, PageDropReasons.AdoptionPending));
            }
            else
            {
                data["reason"] = result;
                _log.Warn(Src, "pagePrepareCloseDropped", data);
                _post(new PagePrepareCloseDropped(command.AppId, command.CmdId, result));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId, ["cmdId"] = command.CmdId });
        }
    }

    /// <summary>
    /// Wynik dostarczenia z odpowiedzi <c>Runtime.evaluate</c>: wyjątek w wyrażeniu to <c>exception</c>, <c>value: null</c> to
    /// brak PageRuntime w dokumencie (<c>noRuntime</c>), znany string to on sam, a wszystko inne <c>unexpected</c>.
    /// </summary>
    private static string ReadDeliverResult(JsonElement reply)
    {
        if (reply.ValueKind != JsonValueKind.Object)
        {
            return "unexpected";
        }

        if (reply.TryGetProperty("exceptionDetails", out _))
        {
            return "exception";
        }

        if (!reply.TryGetProperty("result", out var result)
            || result.ValueKind != JsonValueKind.Object
            || !result.TryGetProperty("value", out var value))
        {
            return "unexpected";
        }

        return value.ValueKind switch
        {
            JsonValueKind.Null => "noRuntime",
            JsonValueKind.String when value.GetString() is { } text && DeliverResults.Contains(text) => text,
            _ => "unexpected",
        };
    }

    /// <summary>
    /// A page the command did not reach while the adoption waits for it (ticket 12.12, AD-14): the flag comes from the command, and an
    /// answer of a live page (<c>version</c>, <c>error</c>, <c>exception</c>, ...) is not explained by it.
    /// </summary>
    private static bool ExpectedWhileAdoptionPending(bool adoptionPending, string result) =>
        adoptionPending && PageNotReachedResults.Contains(result);

    private void DropAction(SendPageAction command, string reason)
    {
        var data = ActionData(command);
        if (ExpectedWhileAdoptionPending(command.AdoptionPending, reason))
        {
            data["reason"] = PageDropReasons.AdoptionPending;
            _log.Info(Src, "pageActionDropped", data);
            return;
        }

        data["reason"] = reason;
        _log.Warn(Src, "pageActionDropped", data);
    }

    private static Dictionary<string, object?> ActionData(SendPageAction command) => new()
    {
        ["appId"] = command.AppId,
        ["cmdId"] = command.CmdId,
        ["key"] = command.Key,
    };
}
