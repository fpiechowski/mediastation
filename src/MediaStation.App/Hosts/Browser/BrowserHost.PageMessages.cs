using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.App.Hosts.Browser;

internal sealed partial class BrowserHost
{
    /// <summary>
    /// Zdarzenia tylko z bieżącej sesji CDP: zdarzenie podmienionej albo zamkniętej sesji nie wysyła nic na nowej
    /// i nie loguje <c>hello</c>.
    /// </summary>
    private void OnCdpEvent(Session session, CdpSession cdp, string method, JsonElement parameters)
    {
        if (!session.IsCurrent(cdp))
        {
            return;
        }

        // A website tile has no script and no binding, so its page can send nothing that counts (AD-31).
        if (_apps.GetValueOrDefault(session.AppId) is WebsiteApp)
        {
            if (method == "Runtime.bindingCalled")
            {
                RejectPageMessage(session, "notAllowed");
            }

            return;
        }

        switch (method)
        {
            case "Page.frameNavigated":
                // Tylko binding: skrypt PageRuntime jest zarejestrowany raz na sesję CDP (InstallAsync).
                if (IsMainFrame(parameters))
                {
                    session.NoteNavigated(cdp, FrameLoaderId(parameters));
                    _ = RefreshBindingAsync(session, cdp);
                }

                break;

            case "Runtime.bindingCalled":
                OnBindingCalled(session, cdp, parameters);
                break;
        }
    }

    /// <summary>Główna ramka to ramka bez <c>parentId</c>; nawigacja iframe nie odświeża bindingu.</summary>
    private static bool IsMainFrame(JsonElement parameters) =>
        parameters.ValueKind == JsonValueKind.Object
        && parameters.TryGetProperty("frame", out var frame)
        && frame.ValueKind == JsonValueKind.Object
        && !frame.TryGetProperty("parentId", out _);

    private async Task RefreshBindingAsync(Session session, CdpSession cdp)
    {
        try
        {
            await cdp.SendAsync("Runtime.addBinding", new Dictionary<string, object?> { ["name"] = PageProtocol.BindingName }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Zamknięta albo podmieniona sesja to nie błąd odświeżenia: jej zerwaniem zajmuje się reconnect.
            if (session.IsCurrent(cdp) && !cdp.Closed.IsCompleted)
            {
                _log.Warn(Src, "bindingRefreshFailed", new Dictionary<string, object?>
                {
                    ["appId"] = session.AppId,
                    ["reason"] = ex.Message,
                });
            }
        }
    }

    private void OnBindingCalled(Session session, CdpSession cdp, JsonElement parameters)
    {
        string? name = null;
        string? payload = null;
        if (parameters.ValueKind == JsonValueKind.Object)
        {
            if (parameters.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
            {
                name = n.GetString();
            }

            if (parameters.TryGetProperty("payload", out var p) && p.ValueKind == JsonValueKind.String)
            {
                payload = p.GetString();
            }
        }

        if (!string.Equals(name, PageProtocol.BindingName, StringComparison.Ordinal))
        {
            RejectPageMessage(session, "binding");
            return;
        }

        var parsed = PageProtocol.Parse(payload);
        if (parsed is { Reason: "version", Version: { } version })
        {
            RejectPageVersion(session, version);
            return;
        }

        // Bez PageAnswered: `screen` może przyjść ze starego dokumentu, a czekanie po reloadzie kończy dopiero `hello` nowego.
        // Fakt po wpisie: czyta go tryb `--smoke` (AD-13), a Orchestrator go ignoruje.
        if (parsed.Screen is { } screen)
        {
            _log.Info(Src, "pageScreen", new Dictionary<string, object?>
            {
                ["appId"] = session.AppId,
                ["name"] = JsonNamingPolicy.CamelCase.ConvertName(screen.Name.ToString()),
                ["root"] = screen.Root,
            });
            _post(new PageScreenReported(session.AppId, screen));
            return;
        }

        // Bez PageAnswered, jak `screen`: fakt może przyjść ze starego dokumentu. Czyta go tryb `--smoke` (AD-13), a Orchestrator go ignoruje.
        if (parsed.Media is { } media)
        {
            _log.Info(Src, "pageMedia", new Dictionary<string, object?>
            {
                ["appId"] = session.AppId,
                ["height"] = media.Height,
                ["width"] = media.Width,
                ["keySystem"] = media.KeySystem,
            });
            _post(new PageMediaReported(session.AppId, media));
            return;
        }

        // Bez PageAnswered, jak `screen`: fakt może przyjść ze starego dokumentu.
        if (parsed.Playback is { } playback)
        {
            OnPlayback(session, playback);
            return;
        }

        // Bez PageAnswered, jak `screen`: fakt może przyjść ze starego dokumentu. Wpis ma tylko `appId` i `active`, bo treść pola nie wychodzi ze strony.
        if (parsed.TextFocus is { } textFocus)
        {
            _log.Info(Src, "pageTextFocus", new Dictionary<string, object?>
            {
                ["appId"] = session.AppId,
                ["active"] = textFocus.Active,
            });
            _post(new PageTextFocusReported(session.AppId, textFocus.Active));
            return;
        }

        // Ticket 13.13 (AD-7, DW-154): only a log entry, no Event and no PageAnswered. `during` is the camelCase name of the moment; nothing of the page leaves it.
        if (parsed.RingRecovered is { } recovered)
        {
            _log.Info(Src, "pageRingRecovered", new Dictionary<string, object?>
            {
                ["appId"] = session.AppId,
                ["during"] = JsonNamingPolicy.CamelCase.ConvertName(recovered.During.ToString()),
            });
            return;
        }

        if (parsed.ActionResult is { } actionResult)
        {
            OnActionResult(session, parsed.Id!, actionResult);
            return;
        }

        if (parsed.BackResult is { } back)
        {
            OnBackResult(session, parsed.Id!, back);
            return;
        }

        if (parsed.PauseResult is { } pause)
        {
            OnPauseResult(session, parsed.Id!, pause);
            return;
        }

        if (parsed.CloseReady)
        {
            OnCloseReady(session, parsed.Id!);
            return;
        }

        // Bez PageAnswered, jak `screen`: prośba może przyjść ze starego dokumentu.
        if (parsed.TrustedKey is { } trustedKey)
        {
            OnTrustedKey(session, trustedKey);
            return;
        }

        if (parsed.Hello is not { } hello)
        {
            RejectPageMessage(session, parsed.Reason ?? "unparsable");
            return;
        }

        _log.Info(Src, "pageHello", new Dictionary<string, object?>
        {
            ["appId"] = session.AppId,
            ["service"] = hello.Service,
            ["driverVersion"] = hello.DriverVersion,
            ["webdriver"] = hello.Webdriver,
        });
        session.PageAnswered();

        // Dowód dokumentu z PageRuntime na tym kanale: spóźniony `null` z pytania adopcji nie przeładowuje (AD-10).
        session.NoteHello(cdp);
        _post(new PageHelloAccepted(session.AppId, hello));

        // Każde przyjęte `hello`, także ze zwykłej nawigacji: `pause` sprzed niej trafiło w stary dokument, a nowy może ruszyć sam. PageRuntime rejestruje handlery przed `hello`.
        ReportSessionReady(session);
    }

    /// <summary>
    /// Fakt <c>playback</c> (AD-7): identyfikatory są tylko w tym wpisie logu, a tytuł też w <see cref="AppSnapshot.ContentTitle"/> dla kafelka; poza <c>pagePlayback</c> tytułu się nie loguje. Decyzje należą do Orchestratora.
    /// </summary>
    private void OnPlayback(Session session, PagePlayback playback)
    {
        _log.Info(Src, "pagePlayback", new Dictionary<string, object?>
        {
            ["appId"] = session.AppId,
            ["state"] = JsonNamingPolicy.CamelCase.ConvertName(playback.State.ToString()),
            ["position"] = playback.Position,
            ["duration"] = playback.Duration,
            ["title"] = playback.Title,
            ["kind"] = JsonNamingPolicy.CamelCase.ConvertName(playback.Kind.ToString()),
            ["videoId"] = playback.VideoId,
            ["seriesId"] = playback.SeriesId,
            ["season"] = playback.Season,
            ["episode"] = playback.Episode,
            ["lastInSeason"] = playback.LastInSeason,
        });
        _post(new PagePlaybackReported(session.AppId, playback));
    }

    /// <summary>
    /// Reply to <c>action</c> (AD-7): the log entry, so a failed navigation names what each OK hit, and the Event <see cref="PageActionAnswered"/>, which
    /// only <c>--smoke</c> reads (the Orchestrator ignores it). An <c>id</c>
    /// with a foreign prefix or without a number after <c>-a</c> is rejected. Without PageAnswered, like <c>backResult</c>: the reply may come from an old document.
    /// </summary>
    private void OnActionResult(Session session, string id, PageActionResult result)
    {
        var prefix = _messagePrefix + ActionIdInfix;
        if (!id.StartsWith(prefix, StringComparison.Ordinal)
            || !long.TryParse(id.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var cmdId))
        {
            RejectPageMessage(session, "id");
            return;
        }

        _log.Info(Src, "pageActionResult", new Dictionary<string, object?>
        {
            ["appId"] = session.AppId,
            ["cmdId"] = cmdId,
            ["target"] = JsonNamingPolicy.CamelCase.ConvertName(result.Target.ToString()),
        });

        // The fact follows the entry: `--smoke` reads it to bind the result to the OK it answers (DW-208, DW-209); the Orchestrator ignores it.
        _post(new PageActionAnswered(session.AppId, cmdId, result.Target));
    }

    /// <summary>
    /// Odpowiedź na <c>back</c> (AD-7): <c>id</c> z obcym prefiksem albo bez liczby po <c>-b</c> nie dociera do Orchestratora, który
    /// ocenia pozostałe. Bez PageAnswered: odpowiedź może przyjść ze starego dokumentu, a czekanie po reloadzie kończy dopiero <c>hello</c> nowego.
    /// </summary>
    private void OnBackResult(Session session, string id, PageBackResult back)
    {
        var prefix = _messagePrefix + BackIdInfix;
        if (!id.StartsWith(prefix, StringComparison.Ordinal)
            || !long.TryParse(id.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var cmdId))
        {
            RejectPageMessage(session, "id");
            return;
        }

        _log.Info(Src, "pageBackResult", new Dictionary<string, object?>
        {
            ["appId"] = session.AppId,
            ["cmdId"] = cmdId,
            ["handled"] = back.Handled,
        });
        _post(new PageBackAnswered(session.AppId, cmdId, back.Handled));
    }

    /// <summary>
    /// Odpowiedź na <c>pause</c> (AD-7): <c>id</c> z obcym prefiksem albo bez liczby po <c>-p</c> nie dociera do Orchestratora, który ocenia pozostałe.
    /// Bez PageAnswered, jak <c>backResult</c>: odpowiedź może przyjść ze starego dokumentu, a czekanie po reloadzie kończy dopiero <c>hello</c> nowego.
    /// </summary>
    private void OnPauseResult(Session session, string id, PagePauseResult pause)
    {
        var prefix = _messagePrefix + PauseIdInfix;
        if (!id.StartsWith(prefix, StringComparison.Ordinal)
            || !long.TryParse(id.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var cmdId))
        {
            RejectPageMessage(session, "id");
            return;
        }

        _log.Info(Src, "pagePauseResult", new Dictionary<string, object?>
        {
            ["appId"] = session.AppId,
            ["cmdId"] = cmdId,
            ["paused"] = pause.Paused,
            ["position"] = pause.Position,
        });
        _post(new PagePauseAnswered(session.AppId, cmdId, pause.Paused, pause.Position));
    }

    /// <summary>
    /// Odpowiedź na <c>prepareClose</c> (AD-7), zwykle z nowego dokumentu: <c>id</c> z obcym prefiksem albo bez liczby po <c>-c</c> nie dociera do Orchestratora, który ocenia pozostałe.
    /// Bez PageAnswered, jak <c>backResult</c>: czekanie po reloadzie kończy dopiero <c>hello</c>.
    /// </summary>
    private void OnCloseReady(Session session, string id)
    {
        var prefix = _messagePrefix + CloseIdInfix;
        if (!id.StartsWith(prefix, StringComparison.Ordinal)
            || !long.TryParse(id.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var cmdId))
        {
            RejectPageMessage(session, "id");
            return;
        }

        _log.Info(Src, "pageCloseReady", new Dictionary<string, object?>
        {
            ["appId"] = session.AppId,
            ["cmdId"] = cmdId,
        });
        _post(new PageCloseReady(session.AppId, cmdId));
    }

    /// <summary>Hint for <c>reason: unknownTarget</c> (DW-207, AD-13): one log entry that points to the hotfix procedure.</summary>
    private const string UnknownTargetHint =
        "a driver hotfix cannot add a target: return 'other' until a Core release adds it (docs/driver-hotfix.md)";

    private void RejectPageMessage(Session session, string reason)
    {
        var fields = new Dictionary<string, object?>
        {
            ["appId"] = session.AppId,
            ["reason"] = reason,
        };
        if (reason == "unknownTarget")
        {
            fields["hint"] = UnknownTargetHint;
        }

        _log.Warn(Src, "pageMessageRejected", fields);
    }

    /// <summary>
    /// Koperta z innym major <c>v</c> (AD-7, DW-54): każda daje wpis w logu, a <see cref="PageVersionRejected"/> idzie
    /// najwyżej raz na sesję i tylko z sesji zarejestrowanej dla aplikacji, która nie jest zamykana. Stan kafelka
    /// ustala Orchestrator (AD-4).
    /// </summary>
    private void RejectPageVersion(Session session, int version)
    {
        _log.Warn(Src, "pageMessageRejected", new Dictionary<string, object?>
        {
            ["appId"] = session.AppId,
            ["reason"] = "version",
            ["v"] = version,
        });

        // Strona się odezwała: czekanie po reloadzie się kończy, a o awarii decyduje PageVersionRejected. Bez PageSessionReady, bo to nie jest przyjęte `hello`.
        session.PageAnswered();

        bool registered;
        lock (_gate)
        {
            registered = _sessions.TryGetValue(session.AppId, out var current) && ReferenceEquals(current, session);
        }

        if (registered && session.TryMarkVersionRejected())
        {
            _post(new PageVersionRejected(session.AppId, version));
        }
    }
}
