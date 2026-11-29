using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MediaStation.Core.Contracts;

/// <summary>
/// Stałe protokołu strony v1 (AD-7): koperta <c>{ v, type, id, payload }</c> płynie z PageRuntime przez binding CDP
/// <see cref="BindingName"/>. To nie jest most Shell ↔ Core, więc typy strony nie trafiają do <see cref="MessageTypes"/>.
/// </summary>
public static class PageProtocol
{
    /// <summary>Major wersji koperty; inny <c>v</c> host odrzuca (AD-7).</summary>
    public const int Version = 1;

    /// <summary>Nazwa bindingu CDP (<c>Runtime.addBinding</c>), przez który strona wysyła koperty do hosta.</summary>
    public const string BindingName = "__msBridge";

    /// <summary><c>type</c> komunikatu <see cref="PageHello"/>.</summary>
    public const string HelloType = "hello";

    /// <summary><c>type</c> komunikatu <see cref="PageScreen"/>.</summary>
    public const string ScreenType = "screen";

    /// <summary><c>type</c> komunikatu host → page <see cref="PageAction"/> (AD-7).</summary>
    public const string ActionType = "action";

    /// <summary><c>type</c> of the reply <see cref="PageActionResult"/> to <see cref="ActionType"/>, with the <c>id</c> of that message (AD-7).</summary>
    public const string ActionResultType = "actionResult";

    /// <summary><c>type</c> komunikatu host → page bez payloadu, na który strona odpowiada <see cref="BackResultType"/> (AD-7).</summary>
    public const string BackType = "back";

    /// <summary><c>type</c> odpowiedzi <see cref="PageBackResult"/> na <see cref="BackType"/>, z <c>id</c> tego komunikatu (AD-7).</summary>
    public const string BackResultType = "backResult";

    /// <summary><c>type</c> komunikatu host → page bez payloadu, na który strona odpowiada <see cref="PauseResultType"/> (AD-7).</summary>
    public const string PauseType = "pause";

    /// <summary><c>type</c> odpowiedzi <see cref="PagePauseResult"/> na <see cref="PauseType"/>, z <c>id</c> tego komunikatu (AD-7).</summary>
    public const string PauseResultType = "pauseResult";

    /// <summary><c>type</c> komunikatu host → page bez payloadu, na który strona odpowiada <see cref="CloseReadyType"/> (AD-7).</summary>
    public const string PrepareCloseType = "prepareClose";

    /// <summary><c>type</c> odpowiedzi na <see cref="PrepareCloseType"/>, z <c>id</c> tego komunikatu i <c>payload: null</c>, często z następnego dokumentu (AD-7).</summary>
    public const string CloseReadyType = "closeReady";

    /// <summary><c>type</c> prośby strony o zaufany klawisz <see cref="PageTrustedKey"/> (AD-7), bez odpowiedzi.</summary>
    public const string TrustedKeyType = "trustedKey";

    /// <summary><c>type</c> faktu o odtwarzaniu <see cref="PagePlayback"/> (AD-7), bez odpowiedzi.</summary>
    public const string PlaybackType = "playback";

    /// <summary><c>type</c> faktu o fokusie pola tekstowego <see cref="PageTextFocus"/> (AD-7), bez odpowiedzi i bez treści pola.</summary>
    public const string TextFocusType = "textFocus";

    /// <summary><c>type</c> faktu o odzyskanym ringu <see cref="PageRingRecovered"/> (AD-7, ticket 13.13), bez odpowiedzi, z <c>id: null</c>.</summary>
    public const string RingRecoveredType = "ringRecovered";

    /// <summary><c>type</c> faktu o obrazie i systemie kluczy <see cref="PageMedia"/> (AD-7), bez odpowiedzi.</summary>
    public const string MediaType = "media";

    /// <summary><c>type</c> komunikatu host → page <see cref="PageOsk"/> (AD-7, AD-9), bez odpowiedzi strony.</summary>
    public const string OskType = "osk";

    /// <summary>
    /// <c>type</c> pytania host → page po adopcji (AD-7, AD-10), z <c>payload: null</c>: strona nie ma dla niego handlera i nie
    /// odpowiada kopertą, więc liczy się sam wynik dostarczenia (<c>unhandled</c> z PageRuntime, <c>null</c> bez niego).
    /// </summary>
    public const string ProbeType = "probe";

    /// <summary>Nazwa zdarzenia transportu host → page (AD-7); strona dostaje ją w configu, więc nie ma jej w bundlu.</summary>
    public const string DeliverEventName = "__msDeliver";

    /// <summary>
    /// Tekst koperty komunikatu host → page (AD-7): <c>{ v, type, id, payload }</c>, każde pole obecne, serializacja
    /// przez <see cref="ContractJson"/> (camelCase, enumy jako stringi).
    /// </summary>
    public static string InboundEnvelope<TPayload>(string type, string id, TPayload payload)
    {
        ArgumentException.ThrowIfNullOrEmpty(type);
        ArgumentException.ThrowIfNullOrEmpty(id);

        var element = JsonSerializer.SerializeToElement(payload, ContractJson.Options);
        return ContractJson.Serialize(new PageEnvelope(Version, type, id, element));
    }

    /// <summary>
    /// Czysty odczyt koperty z bindingu: zwraca <see cref="PageHello"/>, <see cref="PageScreen"/>, <see cref="PageActionResult"/>, <see cref="PageBackResult"/>, <see cref="PagePauseResult"/>,
    /// <see cref="PageMessageResult.CloseReady"/>, <see cref="PageTrustedKey"/>, <see cref="PagePlayback"/>, <see cref="PageTextFocus"/>, <see cref="PageRingRecovered"/>, <see cref="PageMedia"/> albo powód odrzucenia, sprawdzany w kolejności: <c>unparsable</c> (pusty tekst, zły JSON, nie
    /// obiekt); <c>envelope</c> (brak <c>v</c> albo <c>v</c> nie jest liczbą całkowitą); <c>version</c> (całkowite <c>v</c> ≠ 1, z
    /// <see cref="PageMessageResult.Version"/>); <c>envelope</c> (<c>type</c> nie jest niepustym stringiem, <c>id</c> brak albo
    /// nie jest <c>null</c>/niepustym stringiem, brak <c>payload</c>); <c>type</c> (inny niż <c>hello</c>, <c>screen</c>,
    /// <c>actionResult</c>, <c>backResult</c>, <c>pauseResult</c>, <c>closeReady</c>, <c>trustedKey</c>, <c>playback</c>, <c>textFocus</c>, <c>ringRecovered</c> i <c>media</c>); <c>id</c> (niepuste <c>id</c> przy <c>hello</c>, <c>screen</c>, <c>trustedKey</c>, <c>playback</c>, <c>textFocus</c>, <c>ringRecovered</c> i <c>media</c>,
    /// <c>null</c> przy <c>actionResult</c>, <c>backResult</c>, <c>pauseResult</c> i <c>closeReady</c>); <c>payload</c> (przy <c>closeReady</c> wszystko poza <c>null</c>). Nigdy nie rzuca: zła wiadomość strony to wpis w logu, nie wyjątek.
    /// </summary>
    public static PageMessageResult Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return PageMessageResult.Rejected("unparsable");
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return PageMessageResult.Rejected("unparsable");
            }

            if (!root.TryGetProperty("v", out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var version))
            {
                return PageMessageResult.Rejected("envelope");
            }

            if (version != Version)
            {
                return PageMessageResult.Rejected("version", version);
            }

            if (ReadEnvelope(root, version) is not { } envelope)
            {
                return PageMessageResult.Rejected("envelope");
            }

            var isScreen = string.Equals(envelope.Type, ScreenType, StringComparison.Ordinal);
            var isActionResult = string.Equals(envelope.Type, ActionResultType, StringComparison.Ordinal);
            var isBackResult = string.Equals(envelope.Type, BackResultType, StringComparison.Ordinal);
            var isPauseResult = string.Equals(envelope.Type, PauseResultType, StringComparison.Ordinal);
            var isCloseReady = string.Equals(envelope.Type, CloseReadyType, StringComparison.Ordinal);
            var isTrustedKey = string.Equals(envelope.Type, TrustedKeyType, StringComparison.Ordinal);
            var isPlayback = string.Equals(envelope.Type, PlaybackType, StringComparison.Ordinal);
            var isTextFocus = string.Equals(envelope.Type, TextFocusType, StringComparison.Ordinal);
            var isRingRecovered = string.Equals(envelope.Type, RingRecoveredType, StringComparison.Ordinal);
            var isMedia = string.Equals(envelope.Type, MediaType, StringComparison.Ordinal);
            if (!isScreen && !isActionResult && !isBackResult && !isPauseResult && !isCloseReady && !isTrustedKey && !isPlayback && !isTextFocus && !isRingRecovered && !isMedia && !string.Equals(envelope.Type, HelloType, StringComparison.Ordinal))
            {
                return PageMessageResult.Rejected("type");
            }

            // Odpowiedź bez `id` nie ma żądania, do którego by pasowała.
            if (isActionResult)
            {
                return envelope.Id is { } actionId ? ReadActionResult(envelope.Payload, actionId) : PageMessageResult.Rejected("id");
            }

            if (isBackResult)
            {
                return envelope.Id is { } id ? ReadBackResult(envelope.Payload, id) : PageMessageResult.Rejected("id");
            }

            if (isPauseResult)
            {
                return envelope.Id is { } pauseId ? ReadPauseResult(envelope.Payload, pauseId) : PageMessageResult.Rejected("id");
            }

            if (isCloseReady)
            {
                if (envelope.Id is not { } closeId)
                {
                    return PageMessageResult.Rejected("id");
                }

                return envelope.Payload.ValueKind == JsonValueKind.Null
                    ? new PageMessageResult(null, null, Id: closeId, CloseReady: true)
                    : PageMessageResult.Rejected("payload");
            }

            // `hello`, `screen`, `trustedKey`, `playback`, `textFocus`, `ringRecovered` i `media` strona wysyła z własnej inicjatywy, więc nie odpowiadają na żadne żądanie hosta.
            if (envelope.Id is not null)
            {
                return PageMessageResult.Rejected("id");
            }

            if (isScreen)
            {
                return ReadScreen(envelope.Payload);
            }

            if (isTrustedKey)
            {
                return ReadTrustedKey(envelope.Payload);
            }

            if (isPlayback)
            {
                return ReadPlayback(envelope.Payload);
            }

            if (isTextFocus)
            {
                return ReadTextFocus(envelope.Payload);
            }

            if (isRingRecovered)
            {
                return ReadRingRecovered(envelope.Payload);
            }

            if (isMedia)
            {
                return ReadMedia(envelope.Payload);
            }

            var payload = envelope.Payload;
            if (payload.ValueKind != JsonValueKind.Object
                || !payload.TryGetProperty("service", out var service) || service.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(service.GetString())
                || !payload.TryGetProperty("driverVersion", out var driverVersion)
                || driverVersion.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)
                || !payload.TryGetProperty("webdriver", out var webdriver)
                || webdriver.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                return PageMessageResult.Rejected("payload");
            }

            return new PageMessageResult(
                new PageHello(service.GetString()!, driverVersion.GetString(), webdriver.GetBoolean()),
                null);
        }
        catch (JsonException)
        {
            return PageMessageResult.Rejected("unparsable");
        }
    }

    /// <summary>
    /// Payload <c>screen</c> przez ścisłe <see cref="ContractJson.ReadOptions"/>. Wyjątek łapiemy tutaj, bo zewnętrzny
    /// <c>catch</c> w <see cref="Parse"/> nazwałby zły kształt <c>unparsable</c>.
    /// </summary>
    private static PageMessageResult ReadScreen(JsonElement payload)
    {
        try
        {
            return payload.Deserialize<PageScreen>(ContractJson.ReadOptions) is { } screen
                ? new PageMessageResult(null, null, Screen: screen)
                : PageMessageResult.Rejected("payload");
        }
        catch (JsonException)
        {
            return PageMessageResult.Rejected("payload");
        }
    }

    /// <summary>
    /// Payload <c>actionResult</c> through the strict <see cref="ContractJson.ReadOptions"/>, for the same reasons as <see cref="ReadScreen"/>.
    /// A <c>target</c> outside <see cref="PageActionTarget"/> fails the strict enum read. When it is the only field and a string,
    /// the reason is <c>unknownTarget</c> (DW-207): the host adds a hint that a driver hotfix cannot add a target (AD-13).
    /// Any other bad shape is <c>payload</c>. The contract itself stays closed.
    /// </summary>
    private static PageMessageResult ReadActionResult(JsonElement payload, string id)
    {
        try
        {
            return payload.Deserialize<PageActionResult>(ContractJson.ReadOptions) is { } result
                ? new PageMessageResult(null, null, Id: id, ActionResult: result)
                : PageMessageResult.Rejected("payload");
        }
        catch (JsonException)
        {
            return PageMessageResult.Rejected(IsOnlyStringTarget(payload) ? "unknownTarget" : "payload");
        }
    }

    private static bool IsOnlyStringTarget(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var count = 0;
        var isString = false;
        foreach (var property in payload.EnumerateObject())
        {
            count++;
            isString = property.NameEquals("target") && property.Value.ValueKind == JsonValueKind.String;
        }

        return count == 1 && isString;
    }

    /// <summary>Payload <c>backResult</c> przez ścisłe <see cref="ContractJson.ReadOptions"/>, z tych samych powodów co <see cref="ReadScreen"/>.</summary>
    private static PageMessageResult ReadBackResult(JsonElement payload, string id)
    {
        try
        {
            return payload.Deserialize<PageBackResult>(ContractJson.ReadOptions) is { } result
                ? new PageMessageResult(null, null, BackResult: result, Id: id)
                : PageMessageResult.Rejected("payload");
        }
        catch (JsonException)
        {
            return PageMessageResult.Rejected("payload");
        }
    }

    /// <summary>
    /// Payload <c>pauseResult</c> przez ścisłe <see cref="ContractJson.ReadOptions"/>, z tych samych powodów co <see cref="ReadScreen"/>.
    /// Pozycja jest skończona i ≥ 0 albo <c>null</c>, także przy <c>1e999</c> czytanym jako nieskończoność.
    /// </summary>
    private static PageMessageResult ReadPauseResult(JsonElement payload, string id)
    {
        try
        {
            return payload.Deserialize<PagePauseResult>(ContractJson.ReadOptions) is { } result
                && (result.Position is null || (double.IsFinite(result.Position.Value) && result.Position.Value >= 0))
                ? new PageMessageResult(null, null, PauseResult: result, Id: id)
                : PageMessageResult.Rejected("payload");
        }
        catch (JsonException)
        {
            return PageMessageResult.Rejected("payload");
        }
    }

    /// <summary>Payload <c>trustedKey</c> przez ścisłe <see cref="ContractJson.ReadOptions"/>, z tych samych powodów co <see cref="ReadScreen"/>.</summary>
    private static PageMessageResult ReadTrustedKey(JsonElement payload)
    {
        try
        {
            return payload.Deserialize<PageTrustedKey>(ContractJson.ReadOptions) is { } key
                ? new PageMessageResult(null, null, TrustedKey: key)
                : PageMessageResult.Rejected("payload");
        }
        catch (JsonException)
        {
            return PageMessageResult.Rejected("payload");
        }
    }

    /// <summary>
    /// Payload <c>textFocus</c> przez ścisłe <see cref="ContractJson.ReadOptions"/>, z tych samych powodów co <see cref="ReadScreen"/>.
    /// Dodatkowe pole przechodzi odczyt i przepada, więc nie dochodzi do Eventu ani do logu.
    /// </summary>
    private static PageMessageResult ReadTextFocus(JsonElement payload)
    {
        try
        {
            return payload.Deserialize<PageTextFocus>(ContractJson.ReadOptions) is { } textFocus
                ? new PageMessageResult(null, null, TextFocus: textFocus)
                : PageMessageResult.Rejected("payload");
        }
        catch (JsonException)
        {
            return PageMessageResult.Rejected("payload");
        }
    }

    /// <summary>
    /// Payload of <c>ringRecovered</c> through the strict <see cref="ContractJson.ReadOptions"/>, for the same reasons as <see cref="ReadScreen"/>.
    /// A missing <c>during</c>, <c>null</c>, another letter case or a value other than <c>action</c> and <c>tick</c> is <c>payload</c>.
    /// An extra field passes the read and is dropped, so it never reaches the log.
    /// </summary>
    private static PageMessageResult ReadRingRecovered(JsonElement payload)
    {
        try
        {
            return payload.Deserialize<PageRingRecovered>(ContractJson.ReadOptions) is { } recovered
                ? new PageMessageResult(null, null, RingRecovered: recovered)
                : PageMessageResult.Rejected("payload");
        }
        catch (JsonException)
        {
            return PageMessageResult.Rejected("payload");
        }
    }

    /// <summary>
    /// Payload <c>media</c> przez ścisłe <see cref="ContractJson.ReadOptions"/>, z tych samych powodów co <see cref="ReadScreen"/>.
    /// Ułamkowa wysokość albo szerokość nie przechodzi odczytu <c>int</c>; ujemna wysokość, ujemna szerokość (brak pola i <c>null</c> są dozwolone)
    /// i pusty albo biały system kluczy to <c>payload</c>.
    /// </summary>
    private static PageMessageResult ReadMedia(JsonElement payload)
    {
        try
        {
            return payload.Deserialize<PageMedia>(ContractJson.ReadOptions) is { } media && media.Height >= 0 && (media.Width is null or >= 0) && !IsBlank(media.KeySystem)
                ? new PageMessageResult(null, null, Media: media)
                : PageMessageResult.Rejected("payload");
        }
        catch (JsonException)
        {
            return PageMessageResult.Rejected("payload");
        }
    }

    /// <summary>
    /// Payload <c>playback</c> przez ścisłe <see cref="ContractJson.ReadOptions"/>, z tych samych powodów co <see cref="ReadScreen"/>.
    /// Typy i obecność pól sprawdza odczyt, a wartości <see cref="IsValidPlayback"/>.
    /// </summary>
    private static PageMessageResult ReadPlayback(JsonElement payload)
    {
        try
        {
            return payload.Deserialize<PagePlayback>(ContractJson.ReadOptions) is { } playback && IsValidPlayback(playback)
                ? new PageMessageResult(null, null, Playback: playback)
                : PageMessageResult.Rejected("payload");
        }
        catch (JsonException)
        {
            return PageMessageResult.Rejected("payload");
        }
    }

    /// <summary>
    /// Wartości, których typ nie wyklucza, także <c>1e999</c> czytane jako nieskończoność. <see cref="PagePlayback.Duration"/> równe 0
    /// albo ujemne przechodzi: bramka należy do <c>RatingPolicy</c> (AD-7, AD-12).
    /// </summary>
    private static bool IsValidPlayback(PagePlayback playback) =>
        double.IsFinite(playback.Position) && playback.Position >= 0
        && double.IsFinite(playback.Duration)
        && !string.IsNullOrWhiteSpace(playback.VideoId)
        && !IsBlank(playback.Title)
        && !IsBlank(playback.SeriesId)
        && playback.Season is null or >= 1
        && playback.Episode is null or >= 1;

    /// <summary>Pole opcjonalne ma wartość albo <c>null</c>: pusty tekst to nie brak wartości (AD-7).</summary>
    private static bool IsBlank(string? value) => value is not null && string.IsNullOrWhiteSpace(value);

    /// <summary>
    /// Pola koperty po sprawdzonym <c>v</c> albo <c>null</c>, gdy <c>type</c>, <c>id</c> lub <c>payload</c> mają zły kształt.
    /// <see cref="PageEnvelope.Payload"/> jest klonem, więc przeżywa dokument.
    /// </summary>
    private static PageEnvelope? ReadEnvelope(JsonElement root, int version)
    {
        if (!root.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String
            || string.IsNullOrEmpty(type.GetString()))
        {
            return null;
        }

        if (!root.TryGetProperty("id", out var id)
            || !(id.ValueKind == JsonValueKind.Null || (id.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(id.GetString()))))
        {
            return null;
        }

        if (!root.TryGetProperty("payload", out var payload))
        {
            return null;
        }

        return new PageEnvelope(version, type.GetString()!, id.ValueKind == JsonValueKind.Null ? null : id.GetString(), payload.Clone());
    }
}

/// <summary>
/// Koperta protokołu strony v1 (AD-7): każde pole jest zawsze obecne. <see cref="Id"/> to <c>null</c> w komunikatach
/// strony wysłanych z jej inicjatywy, a niepusty string w komunikatach host → page i odpowiedziach na nie.
/// </summary>
public sealed record PageEnvelope(int V, string Type, string? Id, JsonElement Payload);

/// <summary>
/// <c>hello</c> ze strony (AD-7), po każdym nowym dokumencie głównej ramki. <see cref="Webdriver"/> to
/// <c>navigator.webdriver === true</c> zmierzone przez samą stronę, więc host nie potrzebuje <c>Runtime.evaluate</c>.
/// W <c>hello</c> v1 pole jest wymagane, bo weszło razem z komunikatem; kolejne pola AD-7 dodaje się wstecznie
/// zgodnie, bez zmiany <c>v</c>. Rekord jest eksportowany do schematu, więc PageRuntime bierze typ z
/// <c>web/contracts/generated/page-hello.ts</c> (AD-16).
/// </summary>
public sealed record PageHello(string Service, string? DriverVersion, bool Webdriver);

/// <summary>Nazwa ekranu w <see cref="PageScreen"/>, kolejność jak w AD-7.</summary>
public enum PageScreenName
{
    Profiles,
    Browse,
    Modal,
    Title,
    Search,
    Watch,
    Limit,
    Error,
}

/// <summary>
/// <c>screen</c> ze strony (AD-7), po każdej zmianie pary <see cref="Name"/> i <see cref="Root"/>. Rekord jest eksportowany
/// do schematu, więc PageRuntime bierze typ z <c>web/contracts/generated/page-screen.ts</c> (AD-16).
/// </summary>
public sealed record PageScreen(PageScreenName Name, bool Root);

/// <summary>Przycisk D-pada albo OK niesiony do strony przez <see cref="PageAction"/> (AD-7).</summary>
public enum PageActionKey
{
    Up,
    Down,
    Left,
    Right,
    Ok,
}

/// <summary>
/// Payload of <c>action</c> host → page (AD-7); a page with a ServiceDriver answers it with <see cref="PageActionResult"/>. The record is exported
/// to the schema, so PageRuntime takes its type from <c>web/contracts/generated/page-action.ts</c> (AD-16).
/// </summary>
public sealed record PageAction(PageActionKey Key, [property: JsonRequired] bool Repeat);

/// <summary>
/// What a <see cref="PageAction"/> hit on the page (AD-6, AD-7): a kind of element from a closed list, never its text, title, address or
/// identifier. Only the ServiceDriver tells the kinds apart; the host and the runtime know no selectors.
/// </summary>
public enum PageActionTarget
{
    /// <summary>Nothing changed: no target on the screen, a key the screen ignores, or a ring that stayed where it was.</summary>
    None,

    /// <summary>The ring was placed, moved or restored, without a click.</summary>
    Ring,

    /// <summary>A click on a title card of a row or of the search results.</summary>
    Card,

    /// <summary>A click on an element of the page header.</summary>
    Header,

    /// <summary>DOM focus given to a text field.</summary>
    Field,

    /// <summary>A click on one of the main actions of a title modal (play, my list, rating, audio, close).</summary>
    ModalAction,

    /// <summary>Any other click in a title modal (season menu, episode, expand).</summary>
    ModalContent,

    /// <summary>A click on a tile of the profile gate.</summary>
    Tile,

    /// <summary>A click on the main action of a limit, error or login screen.</summary>
    ScreenAction,

    /// <summary><c>play()</c> or a trusted key for the player on the playback screen, or a click on a play/pause or next-episode button of the control bar.</summary>
    Player,

    /// <summary>A click on a skip or next-episode prompt of the player.</summary>
    Prompt,

    /// <summary>A click on a button of an overlay that interrupts the playback.</summary>
    Overlay,

    /// <summary>Opening the player's audio and subtitle panel (a click on its button in the control bar), or a click on one of its items.</summary>
    Panel,

    /// <summary>Any other click.</summary>
    Other,
}

/// <summary>
/// Payload <c>actionResult</c>, the page's reply to <see cref="PageProtocol.ActionType"/> (AD-7), sent after the ServiceDriver handled the key.
/// The host logs it (<c>pageActionResult</c>) and posts <see cref="PageActionAnswered"/>, which only <c>--smoke</c> reads; the Orchestrator ignores it. The record is exported to the schema, so PageRuntime takes
/// its type from <c>web/contracts/generated/page-action-result.ts</c> (AD-16).
/// </summary>
public sealed record PageActionResult(PageActionTarget Target);

/// <summary>
/// Payload <c>backResult</c>, odpowiedź strony na <see cref="PageProtocol.BackType"/> (AD-7). <see cref="Handled"/> to
/// <c>false</c> wtedy i tylko wtedy, gdy ekran jest <c>root</c>. Rekord jest eksportowany do schematu, więc PageRuntime bierze
/// typ z <c>web/contracts/generated/page-back-result.ts</c> (AD-16).
/// </summary>
public sealed record PageBackResult(bool Handled);

/// <summary>
/// Payload <c>pauseResult</c>, odpowiedź strony na <see cref="PageProtocol.PauseType"/> (AD-7). Oba pola są zawsze obecne. Rekord jest eksportowany do
/// schematu, więc PageRuntime bierze typ z <c>web/contracts/generated/page-pause-result.ts</c> (AD-16).
/// </summary>
/// <param name="Paused"><c>true</c>: wideo stoi albo strona nie ma <c>&lt;video&gt;</c>.</param>
/// <param name="Position">Sekundy, skończone i ≥ 0, albo <c>null</c>, gdy nie ma <c>&lt;video&gt;</c>.</param>
public sealed record PagePauseResult(bool Paused, double? Position);

/// <summary>
/// Payload <c>trustedKey</c>, prośba strony o zaufany klawisz (AD-7). <see cref="Key"/> to string, a nie enum, żeby klawisz spoza
/// listy przeszedł <see cref="PageProtocol.Parse"/> i dostał własne odrzucenie w hoście, który sam trzyma listę. Rekord jest
/// eksportowany do schematu, więc PageRuntime bierze typ z <c>web/contracts/generated/page-trusted-key.ts</c> (AD-16).
/// </summary>
public sealed record PageTrustedKey(string Key);

/// <summary>Stan odtwarzacza w <see cref="PagePlayback"/>, kolejność jak w AD-7.</summary>
public enum PagePlaybackState
{
    Playing,
    Paused,
    Ended,
    Error,
}

/// <summary>Rodzaj tytułu w <see cref="PagePlayback"/> (AD-7).</summary>
public enum PagePlaybackKind
{
    Film,
    Episode,
}

/// <summary>
/// <c>playback</c> ze strony (AD-7): stan czyta PageRuntime z <c>&lt;video&gt;</c>, a metadane ServiceDriver. Każde pole jest zawsze
/// obecne, a brak wartości to <c>null</c>. Rekord jest eksportowany do schematu, więc PageRuntime bierze typ z
/// <c>web/contracts/generated/page-playback.ts</c> (AD-16).
/// </summary>
/// <param name="Position">Sekundy, skończone i ≥ 0.</param>
/// <param name="Duration">Sekundy, skończone. Nieznane to <c>0</c>, a nie <c>null</c>; bramka <c>duration</c> należy do <c>RatingPolicy</c>.</param>
/// <param name="Title">Przy <see cref="PagePlaybackKind.Episode"/> tytuł serialu, a nie odcinka (AD-12); niepusty albo <c>null</c>.</param>
/// <param name="VideoId">Id filmu albo odcinka, niepuste.</param>
/// <param name="SeriesId">Id serialu; przy filmie <c>null</c>.</param>
/// <param name="Season">Numer od 1; przy filmie albo bez wiedzy <c>null</c>.</param>
/// <param name="Episode">Numer od 1; przy filmie albo bez wiedzy <c>null</c>.</param>
/// <param name="LastInSeason">Ostatni znany odcinek sezonu; przy filmie albo bez wiedzy <c>null</c>.</param>
public sealed record PagePlayback(
    PagePlaybackState State,
    double Position,
    double Duration,
    string? Title,
    PagePlaybackKind Kind,
    string VideoId,
    string? SeriesId,
    int? Season,
    int? Episode,
    bool? LastInSeason);

/// <summary>
/// <c>textFocus</c> ze strony (AD-7): pole tekstowe ma fokus albo go straciło, wyłącznie ten fakt, bez treści pola. Rekord jest
/// eksportowany do schematu, więc PageRuntime bierze typ z <c>web/contracts/generated/page-text-focus.ts</c> (AD-16).
/// </summary>
public sealed record PageTextFocus(bool Active);

/// <summary>The moment at which the page recovered the ring after a row redraw (AD-7, <see cref="PageRingRecovered"/>); another moment is a correction of AD-7.</summary>
public enum PageRingRecoveredDuring
{
    Action,
    Tick,
}

/// <summary>
/// <c>ringRecovered</c> from the page (AD-7, ticket 13.13, DW-154): the focus engine moved the ring to an element of the same identity after a row redraw.
/// Only this fact, with no <c>href</c>, text, selector or row key; the host logs it (<c>pageRingRecovered</c> on <c>info</c>) and posts no Event. The record is
/// exported to the schema, so PageRuntime takes the type from <c>web/contracts/generated/page-ring-recovered.ts</c> (AD-16).
/// </summary>
/// <param name="During"><c>action</c>: klawisz przed tikiem; <c>tick</c>: przerysowanie wykryte przez tik runtime.</param>
public sealed record PageRingRecovered(PageRingRecoveredDuring During);

/// <summary>
/// <c>media</c> ze strony (AD-7) [story 7.23]: wysokość obrazu pierwszego <c>&lt;video&gt;</c> i system kluczy EME, który utworzył jego
/// <c>MediaKeys</c>, przy każdej zmianie tej pary w odtwarzaniu. Oba pola są zawsze obecne. Czyta go tryb <c>--smoke</c> (AD-13), a Orchestrator
/// go ignoruje. Rekord jest eksportowany do schematu, więc PageRuntime bierze typ z <c>web/contracts/generated/page-media.ts</c> (AD-16).
/// </summary>
/// <param name="Height"><c>videoHeight</c> w pikselach, liczba całkowita ≥ 0.</param>
/// <param name="KeySystem">Np. <c>com.microsoft.playready.recommendation</c>; niepusty albo <c>null</c>, gdy wideo nie ma <c>MediaKeys</c> albo ich źródło jest nieznane.</param>
/// <param name="Width">
/// <c>videoWidth</c> in pixels, an integer ≥ 0 [ticket 11.8, DW-121]. Optional and backward compatible (AD-7): a missing field is <c>null</c>
/// (an old PageRuntime); PageRuntime always sends it. A panorama title has a picture cropped to a height below 1080 at full width.
/// </param>
public sealed record PageMedia(int Height, string? KeySystem, int? Width = null);

/// <summary>
/// Payload <c>osk</c> host → page (AD-7, AD-9), przy pokazaniu i schowaniu OSK, bez odpowiedzi strony. Rekord jest eksportowany do
/// schematu, więc PageRuntime bierze typ z <c>web/contracts/generated/page-osk.ts</c> (AD-16). Komendę wysyłki dopisuje epic-osk.
/// </summary>
public sealed record PageOsk(bool Active);

/// <summary>
/// Wynik <see cref="PageProtocol.Parse"/>: dokładnie jedno z <see cref="Hello"/>, <see cref="Screen"/>, <see cref="ActionResult"/>, <see cref="BackResult"/>,
/// <see cref="PauseResult"/>, <see cref="TrustedKey"/>, <see cref="Playback"/>, <see cref="TextFocus"/>, <see cref="RingRecovered"/>, <see cref="Media"/> i <see cref="Reason"/> nie jest <c>null</c>, albo <see cref="CloseReady"/> jest <c>true</c>, bo <c>closeReady</c> nie ma payloadu. <see cref="Version"/> niesie odrzucone całkowite <c>v</c> przy
/// powodzie <c>version</c>; w pozostałych <c>null</c>. <see cref="Id"/> to <c>id</c> koperty <c>actionResult</c>, <c>backResult</c>, <c>pauseResult</c> albo <c>closeReady</c>, jedynych odpowiedzi strony.
/// </summary>
public sealed record PageMessageResult(PageHello? Hello, string? Reason, int? Version = null, PageScreen? Screen = null, PageBackResult? BackResult = null, string? Id = null, PageTrustedKey? TrustedKey = null, PagePlayback? Playback = null, PagePauseResult? PauseResult = null, bool CloseReady = false, PageTextFocus? TextFocus = null, PageMedia? Media = null, PageActionResult? ActionResult = null, PageRingRecovered? RingRecovered = null)
{
    public static PageMessageResult Rejected(string reason, int? version = null) => new(null, reason, version);
}
