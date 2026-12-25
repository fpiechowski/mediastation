using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    /// <summary>Jedyne miejsce metody w <c>src</c> (AD-1); literał pilnuje test.</summary>
    internal const string DispatchKeyMethod = "Input.dispatchKeyEvent";

    /// <summary>Parametry CDP klawisza; <see cref="Text"/> ma tylko klawisz dający znak.</summary>
    internal readonly record struct TrustedKeyDef(string Key, string Code, int Vk, string? Text);

    /// <summary>
    /// Zamknięta lista zaufanych klawiszy (AD-1, AD-7), jedyne jej źródło. Strona jest cudza i sama może zawołać binding, więc
    /// klawisz spoza listy nie idzie do przeglądarki. Parametry zmierzył spike S6 (<c>spike/harness/drivers.mjs</c>).
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, TrustedKeyDef> TrustedKeys = new Dictionary<string, TrustedKeyDef>(StringComparer.Ordinal)
    {
        ["Space"] = new(" ", "Space", 32, " "),
        ["ArrowLeft"] = new("ArrowLeft", "ArrowLeft", 37, null),
        ["ArrowRight"] = new("ArrowRight", "ArrowRight", 39, null),
    };

    /// <summary>
    /// Part of the key list that belongs to the on-screen keyboard (AD-1, ticket 8.5): "Usuń" is a <c>Backspace</c> sent by the host on a call of
    /// <see cref="MediaStation.Core.Ports.IWebTextSink.DeleteBackward"/>, never on the request of a page. It is a separate dictionary from <see cref="TrustedKeys"/>
    /// and only <c>DeleteBackward</c> (<c>BrowserHost.TextSink.cs</c>) reads it: <see cref="OnTrustedKey"/> sees the page part alone, so a page asking for
    /// <c>Backspace</c> is <c>trustedKeyRejected</c>. Moving a key between the two parts is an amendment of AD-1.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, TrustedKeyDef> OskKeys = new Dictionary<string, TrustedKeyDef>(StringComparer.Ordinal)
    {
        ["Backspace"] = new("Backspace", "Backspace", 8, null),
    };

    /// <summary>Wartość spoza listy zostaje poza logiem, bo pochodzi ze strony. Bez bufora, ponawiania i Eventu.</summary>
    private void OnTrustedKey(Session session, PageTrustedKey request)
    {
        if (!TrustedKeys.TryGetValue(request.Key, out var key))
        {
            _log.Warn(Src, "trustedKeyRejected", new Dictionary<string, object?>
            {
                ["appId"] = session.AppId,
                ["reason"] = "notAllowed",
            });
            return;
        }

        if (session.Channel is not { } cdp)
        {
            DropTrustedKey(session.AppId, request.Key, "noChannel");
            return;
        }

        _ = DispatchTrustedKeyAsync(session.AppId, cdp, request.Key, key);
    }

    /// <summary>
    /// Para <c>keyDown</c> + <c>keyUp</c> startuje synchronicznie na pętli odbioru, która tu woła, a kolejkę trzyma <c>_sendGate</c>
    /// sesji, więc pary się nie przeplatają także przy spóźnionych odpowiedziach. Czekanie idzie już poza pętlą, bo to ona
    /// dostarcza te odpowiedzi. Zadanie nie kończy się wyjątkiem, bo nikt go nie obserwuje.
    /// </summary>
    private async Task DispatchTrustedKeyAsync(string appId, CdpSession cdp, string name, TrustedKeyDef key)
    {
        try
        {
            var down = cdp.SendAsync(DispatchKeyMethod, KeyDownParameters(key));
            var up = cdp.SendAsync(DispatchKeyMethod, KeyUpParameters(key));
            await Task.WhenAll(down, up).ConfigureAwait(false);

            _log.Info(Src, "trustedKeyDispatched", new Dictionary<string, object?>
            {
                ["appId"] = appId,
                ["key"] = name,
            });
        }
        catch (Exception ex) when (ex is CdpException or OperationCanceledException)
        {
            // Treść błędu CDP zostaje poza logiem: pochodzi z przeglądarki i może nieść treść strony.
            DropTrustedKey(appId, name, "sendFailed");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "browserCommandFailed", ex, new Dictionary<string, object?>
            {
                ["appId"] = appId,
                ["key"] = name,
            });
        }
    }

    /// <summary>
    /// Znak idzie <c>keyDown</c> z tekstem, a klawisz bez znaku <c>rawKeyDown</c>. Bez <c>autoRepeat</c>, bo <c>action</c> nie ma fazy.
    /// Internal, bo czyta je też eksport <c>host-literals.json</c> (AD-19): parametry w pliku to te, które host wysyła.
    /// </summary>
    internal static Dictionary<string, object?> KeyDownParameters(TrustedKeyDef key)
    {
        var parameters = KeyParameters(key.Text is null ? "rawKeyDown" : "keyDown", key);
        if (key.Text is not null)
        {
            parameters["text"] = key.Text;
            parameters["unmodifiedText"] = key.Text;
        }

        return parameters;
    }

    /// <summary>Internal for the same reason as <see cref="KeyDownParameters"/>.</summary>
    internal static Dictionary<string, object?> KeyUpParameters(TrustedKeyDef key) => KeyParameters("keyUp", key);

    private static Dictionary<string, object?> KeyParameters(string type, TrustedKeyDef key) => new()
    {
        ["type"] = type,
        ["key"] = key.Key,
        ["code"] = key.Code,
        ["windowsVirtualKeyCode"] = key.Vk,
        ["nativeVirtualKeyCode"] = key.Vk,
        ["modifiers"] = 0,
    };

    private void DropTrustedKey(string appId, string name, string reason) =>
        _log.Warn(Src, "trustedKeyDropped", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["key"] = name,
            ["reason"] = reason,
        });
}
