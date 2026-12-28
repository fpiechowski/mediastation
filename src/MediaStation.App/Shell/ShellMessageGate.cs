using System.Globalization;
using System.Text.Json;
using MediaStation.Core.Contracts;

namespace MediaStation.App.Shell;

/// <summary>Wynik oceny wiadomości z Shell przez <see cref="ShellMessageGate"/>.</summary>
public abstract record ShellMessage
{
    /// <summary><c>ready</c>: UI jest gotowy na snapshot.</summary>
    public sealed record Ready : ShellMessage;

    /// <summary>Poprawny Intent z origin shella, do kolejki Orchestratora.</summary>
    public sealed record IntentAccepted(Intent Intent) : ShellMessage;

    /// <summary>Wiadomość odrzucona; <see cref="V"/> i <see cref="Type"/> tylko, jeśli dało się je odczytać.</summary>
    public sealed record Rejected(int? V, string? Type, string Reason) : ShellMessage;
}

/// <summary>
/// Walidacja wiadomości UI → host (AD-16), bez typów WebView2/WPF, żeby dała się testować. Przyjmuje wyłącznie
/// <c>ready</c> oraz Intents <c>launchApp</c>/<c>restartApp</c>/<c>closeApp</c>, <c>installUpdate</c> (payload <c>{}</c>, ticket 11.13), <c>requestPrograms</c> (payload <c>{}</c>, ticket 2.6) i <c>changeSetting</c> (ticket 1.5), <c>viewChanged</c> (ticket 3.2), <c>refreshHosts</c> i <c>openMoonlight</c> (ticket 3.4), <c>openLink</c> (ticket 3.8), <c>launchGame</c> (ticket 3.6), <c>endGame</c> and <c>disconnectGame</c> (ticket 3.7), <c>configRecovery</c> (ticket 4.4) oraz <c>openTextField</c>, <c>commitText</c>, <c>cancelText</c> i <c>textTyped</c> (ticket 1.7) and <c>startLearning</c>/<c>decideLearning</c> (AD-28), i to tylko z origin shella;
/// <c>snapshot</c>, <c>action</c> i nieznane typy od Shell są odrzucane.
/// </summary>
public sealed class ShellMessageGate
{
    private readonly Uri _origin;

    public ShellMessageGate(Uri origin)
    {
        ArgumentNullException.ThrowIfNull(origin);
        _origin = origin;
    }

    /// <summary>Ocenia surowy JSON koperty i <c>Source</c> zdarzenia WebView2 (może być <c>null</c> albo nieczytelny).</summary>
    public ShellMessage Evaluate(string json, string? source)
    {
        Envelope<JsonElement?>? envelope;
        try
        {
            envelope = ContractJson.Deserialize<Envelope<JsonElement?>>(json);
        }
        catch (JsonException ex)
        {
            return new ShellMessage.Rejected(null, null, $"nieczytelny JSON: {ex.Message}");
        }

        if (envelope is null)
        {
            return new ShellMessage.Rejected(null, null, "koperta jest null");
        }

        if (!IsShellOrigin(source))
        {
            return new ShellMessage.Rejected(envelope.V, envelope.Type, "wiadomość spoza origin shella");
        }

        if (envelope.V != Envelope.Version)
        {
            return new ShellMessage.Rejected(envelope.V, envelope.Type, $"nieobsługiwana wersja koperty (oczekiwano {Envelope.Version})");
        }

        if (envelope.Type == Envelope.ReadyType)
        {
            return new ShellMessage.Ready();
        }

        return envelope.Type switch
        {
            "launchApp" => ParseIntent<LaunchApp>(envelope, static intent => intent.AppId),
            "restartApp" => ParseIntent<RestartApp>(envelope, static intent => intent.AppId),
            "closeApp" => ParseIntent<CloseApp>(envelope, static intent => intent.AppId),
            "installUpdate" => ParseIntent<InstallUpdate>(envelope, static _ => "-"),
            "configRecovery" => ParseIntent<ConfigRecovery>(envelope, static intent => intent.Action.ToString()),
            "requestPrograms" => ParseIntent<RequestPrograms>(envelope, static _ => "-"),
            "changeSetting" => ParseIntent<ChangeSetting>(envelope, static intent => intent.ChangeId, "empty changeId", quiet: true),
            "openTextField" => ParseIntent<OpenTextField>(envelope, static intent => intent.Field.ToString()),
            "commitText" => ParseIntent<CommitText>(envelope, static intent => intent.ChangeId, "empty changeId", quiet: true),
            "cancelText" => ParseIntent<CancelText>(envelope, static intent => intent.ShowId.ToString(CultureInfo.InvariantCulture)),
            "textTyped" => ParseIntent<TextTyped>(envelope, static intent => intent.ShowId.ToString(CultureInfo.InvariantCulture)),
            "viewChanged" => ParseIntent<ViewChanged>(envelope, static intent => intent.View == ShellView.Computer ? intent.HostId : intent.View.ToString(), "computer view with no hostId"),
            "refreshHosts" => ParseIntent<RefreshHosts>(envelope, static intent => intent.HostId ?? "-", "empty hostId"),
            "openMoonlight" => ParseIntent<OpenMoonlight>(envelope, static _ => "-"),
            "openLink" => ParseIntent<OpenLink>(envelope, static intent => intent.Link.ToString()),
            "launchGame" => ParseIntent<LaunchGame>(envelope, static intent => string.IsNullOrEmpty(intent.HostId) ? null : intent.RequestId, "empty requestId or hostId"),
            "endGame" => ParseIntent<EndGame>(envelope, static intent => string.IsNullOrEmpty(intent.HostId) ? null : intent.RequestId, "empty requestId or hostId"),
            "disconnectGame" => ParseIntent<DisconnectGame>(envelope, static intent => string.IsNullOrEmpty(intent.HostId) ? null : intent.RequestId, "empty requestId or hostId"),
            "startLearning" => ParseIntent<StartLearning>(envelope, static intent => intent.Function.ToString()),
            "decideLearning" => ParseIntent<DecideLearning>(envelope, static intent => intent.LearnId.ToString(CultureInfo.InvariantCulture)),
            _ => new ShellMessage.Rejected(envelope.V, envelope.Type, "nieobsługiwany typ komunikatu od Shell"),
        };
    }

    // quiet: the payload carries the typed text, or a name or address of a tile, so the reason of a rejection is a constant without the message of the exception (E01-REQ-12, AD-27).
    private static ShellMessage ParseIntent<TIntent>(Envelope<JsonElement?> envelope, Func<TIntent, string?> key, string emptyKey = "pusty appId", bool quiet = false)
        where TIntent : Intent
    {
        if (envelope.Payload is not { ValueKind: JsonValueKind.Object } payload)
        {
            return new ShellMessage.Rejected(envelope.V, envelope.Type, "payload nie jest obiektem");
        }

        TIntent? intent;
        try
        {
            intent = payload.Deserialize<TIntent>(ContractJson.ReadOptions);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            // NotSupportedException: a union member (`change`) without its `kind`. InvalidOperationException: half of a surrogate pair in a string.
            return new ShellMessage.Rejected(envelope.V, envelope.Type, quiet ? "invalid payload" : $"niepoprawny payload: {ex.Message}");
        }

        if (intent is null || string.IsNullOrEmpty(key(intent)))
        {
            return new ShellMessage.Rejected(envelope.V, envelope.Type, emptyKey);
        }

        return new ShellMessage.IntentAccepted(intent);
    }

    /// <summary>Origin to scheme + host + port po sparsowaniu <c>Source</c> (jedna definicja w <see cref="ShellNavigationPolicy"/>).</summary>
    private bool IsShellOrigin(string? source) => ShellNavigationPolicy.SameOrigin(_origin, source);
}
