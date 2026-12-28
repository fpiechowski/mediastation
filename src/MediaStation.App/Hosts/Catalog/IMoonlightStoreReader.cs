using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>Where one computer answers <c>serverinfo</c> over HTTP. It stays inside the adapter: no message and no log entry carries it.</summary>
internal sealed record StoredAddress(string Host, int Port)
{
    /// <summary>The HTTP port of a computer whose store gives none.</summary>
    public const int DefaultPort = 47989;

    // An address is in no log and in no ToString().
    public override string ToString() => $"StoredAddress {{ Port = {Port} }}";
}

/// <summary>
/// The client pair of Moonlight as the store gives it, both as PEM text. It is only in the memory of the process: no file, no message and no log entry
/// carries it (AD-29).
/// </summary>
internal sealed record StoredClient(string CertificatePem, string KeyPem)
{
    // The certificate and the key are in no log and in no ToString().
    public override string ToString() => "StoredClient";
}

/// <summary>
/// One computer of the store of Moonlight: what the tile shows, where the computer answers and, as PEM text, the certificate that it must show over HTTPS.
/// </summary>
internal sealed record StoredComputer(
    string Uuid, string Name, IReadOnlyList<StoredAddress> Addresses, bool Paired, IReadOnlyList<MoonlightGame> Games, string? ServerCertificatePem = null)
{
    // A name and a uuid with a name are in no log, and neither is the certificate.
    public override string ToString() => $"StoredComputer {{ Addresses = {Addresses.Count}, Paired = {Paired}, Games = {Games.Count} }}";
}

/// <summary>
/// The result of one read of the store. Without <see cref="MoonlightStoreStatus.Ok"/> the list is empty. <see cref="Client"/> is <c>null</c> when the store
/// has no certificate or no key of the client.
/// </summary>
internal sealed record StoreRead(MoonlightStoreStatus Status, MoonlightStoreError? Error, IReadOnlyList<StoredComputer> Computers, StoredClient? Client = null)
{
    /// <summary><c>false</c> only with <see cref="MoonlightStoreStatus.Ok"/>: the store of Moonlight is there and has no array of computers.</summary>
    public bool HasList { get; init; } = true;

    public static StoreRead Ok(IReadOnlyList<StoredComputer> computers, StoredClient? client = null) => new(MoonlightStoreStatus.Ok, null, computers, client);

    public static StoreRead Unreadable(MoonlightStoreError error) => new(MoonlightStoreStatus.Unreadable, error, []);
}

/// <summary>
/// The reader of the store of Moonlight (AD-29). It only reads, with no network, and it throws nothing. <see cref="MoonlightStoreReader"/> is the one of the
/// product.
/// </summary>
internal interface IMoonlightStoreReader
{
    StoreRead Read();
}
