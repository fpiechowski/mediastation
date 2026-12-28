using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Config;

/// <summary>
/// <c>config/apps.json</c>: rejestr aplikacji (AD-11). Kolejność wpisów to kolejność kafelków w zakładce <c>category</c>.
/// </summary>
public sealed record AppsConfig(IReadOnlyList<AppEntry> Apps);

/// <summary>Przeglądarka aplikacji webowej; tabela „serwis → przeglądarka” żyje w <c>apps.json</c> (AD-11).</summary>
public enum BrowserKind
{
    Edge,
    Chrome,
}

/// <summary>
/// Wpis <c>apps.json</c>; <c>type</c> (<c>web|moonlight|native</c>) wybiera rekord pochodny.
/// Rekordy mają wyłącznie pola pliku: każda inna właściwość byłaby polem, które plik po cichu przyjmuje.
/// Domyślne polityki <c>back</c> i <c>pointer</c> (AD-11) siedzą w rekordach, więc konsumenci ich nie powtarzają.
/// </summary>
/// <param name="Id"><c>appId</c>, kebab-case, unikalny w całym systemie (AD-11).</param>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(WebApp), "web")]
[JsonDerivedType(typeof(MoonlightApp), "moonlight")]
[JsonDerivedType(typeof(NativeApp), "native")]
public abstract record AppEntry(string Id, AppCategory Category, string Title, string Icon)
{
    /// <summary>Typ aplikacji z rekordu <c>apps.json</c>; wspólny dla Orchestratora, routera i snapshotu (AD-11).</summary>
    public static AppType AppTypeOf(AppEntry app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app switch
        {
            WebApp => AppType.Web,
            MoonlightApp => AppType.Moonlight,
            NativeApp => AppType.Native,
            WebsiteApp => AppType.Website,
            _ => throw new InvalidOperationException($"Nieznany typ aplikacji {app.GetType().FullName}."),
        };
    }
}

/// <summary>
/// Aplikacja w przeglądarce sterowanej przez CDP (AD-1). Back idzie zawsze do strony (AD-7, AD-8), więc nie ma pola <c>back</c>.
/// </summary>
/// <param name="Service">Nazwa drivera w <c>web/page/drivers/&lt;service&gt;</c> (AD-6).</param>
/// <param name="CdpPort">Port CDP na loopbacku, 9220–9239, unikalny (AD-11).</param>
public sealed record WebApp(
    string Id,
    AppCategory Category,
    string Title,
    string Icon,
    string Service,
    BrowserKind Browser,
    int CdpPort)
    : AppEntry(Id, Category, Title, Icon)
{
    public PointerPolicy Pointer { get; init; } = PointerPolicy.Blocked;
}

/// <summary>
/// Klient Moonlight streamujący <see cref="App"/> z hosta <see cref="Host"/> (tryb strumieniowy) albo, gdy oba pola są nieobecne, otwierający
/// aplikację Moonlight bez argumentów (tryb aplikacji, AD-5, AD-11).
/// </summary>
/// <param name="Host">Host Moonlight; razem z <paramref name="App"/> nieobecny w trybie aplikacji (<c>null</c> liczy się jak brak pola).</param>
/// <param name="App">Aplikacja hosta; razem z <paramref name="Host"/> nieobecna w trybie aplikacji.</param>
public sealed record MoonlightApp(
    string Id,
    AppCategory Category,
    string Title,
    string Icon,
    string? Host = null,
    string? App = null)
    : AppEntry(Id, Category, Title, Icon)
{
    /// <summary>Tryb aplikacji (AD-11): oba pola <c>host</c> i <c>app</c> są nieobecne. Nie jest polem pliku.</summary>
    [JsonIgnore]
    public bool IsAppMode => !IsSession && Host is null && App is null;

    /// <summary>
    /// The one internal entry of the game session (AD-30): its <see cref="Host"/> and <see cref="App"/> are the target of the running session, and they are
    /// <c>null</c> before the first one. No file sets it.
    /// </summary>
    [JsonIgnore]
    public bool IsSession { get; init; }

    // The App of an entry can be the title of a game, which is in no log and in no ToString() (AD-29).
    public override string ToString() => $"MoonlightApp {{ Id = {Id}, IsSession = {IsSession} }}";

    /// <summary>Polityka Back (AD-8): <c>home</c> albo <c>key:&lt;nazwa&gt;</c>.</summary>
    public string Back { get; init; } = "key:Escape";

    public PointerPolicy Pointer { get; init; } = PointerPolicy.Allowed;
}

/// <summary>Aplikacja natywna uruchamiana z <see cref="Exe"/> (np. Plex HTPC).</summary>
public record NativeApp(
    string Id,
    AppCategory Category,
    string Title,
    string Icon,
    string Exe)
    : AppEntry(Id, Category, Title, Icon)
{
    public IReadOnlyList<string> Args { get; init; } = [];

    /// <summary>Polityka Back (AD-8): <c>home</c> albo <c>key:&lt;nazwa&gt;</c>.</summary>
    public string Back { get; init; } = "home";

    public PointerPolicy Pointer { get; init; } = PointerPolicy.Allowed;

    // Equal by value, with the arguments one by one: a second read of the same file gives no new registry (AD-25).
    public virtual bool Equals(NativeApp? other) =>
        other is not null
        && base.Equals(other)
        && Exe == other.Exe
        && (ReferenceEquals(Args, other.Args) || (Args is not null && other.Args is not null && Args.SequenceEqual(other.Args, StringComparer.Ordinal)))
        && Back == other.Back
        && Pointer == other.Pointer;

    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Exe, Args?.Count ?? 0, Back, Pointer);

    // A record that goes into a log line shows no path, argument or name (AD-31). The `appLaunch` entry of the host logs the command line on purpose.
    public override string ToString() => $"NativeApp {{ Id = {Id}, Category = {Category} }}";
}

/// <summary>
/// An own tile of a program of the Store from <c>preferences.json</c> (<c>program: { aumid }</c>, AD-24, AD-31): a <c>native</c> entry that
/// <c>IApplicationActivationManager</c> starts by <see cref="Aumid"/>. It has no <c>exe</c> (the value is empty). It is never in <c>apps.json</c>, so it
/// is no derived type of the file.
/// </summary>
public sealed record StoreApp(
    string Id,
    AppCategory Category,
    string Title,
    string Icon,
    string Aumid)
    : NativeApp(Id, Category, Title, Icon, string.Empty)
{
    public bool Equals(StoreApp? other) => other is not null && base.Equals(other) && Aumid == other.Aumid;

    public override int GetHashCode() => HashCode.Combine(base.GetHashCode(), Aumid);

    // The AUMID is in the log only in the `appLaunch` entry of the host.
    public override string ToString() => $"StoreApp {{ Id = {Id}, Category = {Category} }}";
}

/// <summary>
/// An own website tile from <c>preferences.json</c> (AD-24, AD-26, AD-31). It is never in <c>apps.json</c>, so it is no
/// derived type of the file. It has no icon: a website has no picture file (AD-26).
/// </summary>
/// <param name="Url">The accepted address, as it is (<see cref="WebsiteAddress"/>).</param>
public sealed record WebsiteApp(
    string Id,
    AppCategory Category,
    string Title,
    string Url)
    : AppEntry(Id, Category, Title, string.Empty)
{
    public PointerPolicy Pointer { get; init; } = PointerPolicy.Allowed;

    // The address and the name are in no log (E02-REQ-14).
    public override string ToString() => $"WebsiteApp {{ Id = {Id}, Category = {Category} }}";
}
