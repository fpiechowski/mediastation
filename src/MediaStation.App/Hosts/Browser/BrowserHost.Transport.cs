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

    /// <summary>Losowy prefiks <c>id</c>: dokument przeżywa restart MediaStation, a strona pamięta ostatnie <c>id</c> (AD-7).</summary>
    private readonly string _messagePrefix = Guid.NewGuid().ToString("N");

    private long _messageSeq;

    /// <summary>
    /// Dostarcza Action do strony (AD-7), fire-and-forget. Wysyłka startuje na wątku wołającego, bez <c>Task.Run</c>, więc
    /// kolejność wysłania jest kolejnością komend; czekanie na stronę idzie już poza tym wątkiem.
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
    /// Wyrażenie transportu z AD-7. <paramref name="json"/> to tekst koperty, a serializacja daje z niego literał stringu JS
    /// (domyślny enkoder zapisuje cudzysłowy jako sekwencje ucieczki Unicode); obiekt zamiast stringu dałby <c>invalid</c> w <c>parseInbound</c>.
    /// </summary>
    internal static string DeliverExpression(string json) =>
        "(()=>{const d={json:" + JsonSerializer.Serialize(json) + ",result:null};window.dispatchEvent(new CustomEvent('"
        + PageProtocol.DeliverEventName + "',{detail:d}));return d.result;})()";

    /// <summary>
    /// Jedno <c>Runtime.evaluate</c> na bieżącym kanale sesji (AD-1). Brak kanału to odrzucenie: nic nie czeka na reconnect
    /// i nic nie jest ponawiane. Zadanie nie kończy się wyjątkiem, bo nikt go nie obserwuje.
    /// </summary>
    private async Task DeliverActionAsync(SendPageAction command)
    {
        try
        {
            Session? session;
            lock (_gate)
            {
                _sessions.TryGetValue(command.AppId, out session);
            }

            if (session is null)
            {
                DropAction(command, "noSession");
                return;
            }

            if (session.Channel is not { } cdp)
            {
                DropAction(command, "noChannel");
                return;
            }

            var id = $"{_messagePrefix}-{Interlocked.Increment(ref _messageSeq)}";
            var json = PageProtocol.InboundEnvelope(PageProtocol.ActionType, id, new PageAction(command.Key));
            var reply = await cdp.SendAsync("Runtime.evaluate", new Dictionary<string, object?>
            {
                ["expression"] = DeliverExpression(json),
                ["returnByValue"] = true,
                ["silent"] = true,
            }).ConfigureAwait(false);

            var result = ReadDeliverResult(reply);
            if (result == "handled")
            {
                _log.Info(Src, "pageActionDelivered", ActionData(command));
            }
            else
            {
                DropAction(command, result);
            }
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            // Treść błędu CDP zostaje poza logiem: pochodzi z przeglądarki i może nieść treść strony.
            DropAction(command, "sendFailed");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, ActionData(command));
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

    private void DropAction(SendPageAction command, string reason)
    {
        var data = ActionData(command);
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
