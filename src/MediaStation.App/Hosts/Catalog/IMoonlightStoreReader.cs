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

/// <summary>One computer of the store of Moonlight: what the tile shows and where the computer answers.</summary>
internal sealed record StoredComputer(string Uuid, string Name, IReadOnlyList<StoredAddress> Addresses, bool Paired, IReadOnlyList<MoonlightGame> Games)
{
    // A name and a uuid with a name are in no log.
    public override string ToString() => $"StoredComputer {{ Addresses = {Addresses.Count}, Paired = {Paired}, Games = {Games.Count} }}";
}

/// <summary>The result of one read of the store. Without <see cref="MoonlightStoreStatus.Ok"/> the list is empty.</summary>
internal sealed record StoreRead(MoonlightStoreStatus Status, MoonlightStoreError? Error, IReadOnlyList<StoredComputer> Computers)
{
    public static StoreRead Ok(IReadOnlyList<StoredComputer> computers) => new(MoonlightStoreStatus.Ok, null, computers);

    public static StoreRead Unreadable(MoonlightStoreError error) => new(MoonlightStoreStatus.Unreadable, error, []);
}

/// <summary>
/// The reader of the store of Moonlight (AD-29). It only reads, with no network. This build has no implementation: the format comes from the probe report
/// (ticket 3.10).
/// </summary>
internal interface IMoonlightStoreReader
{
    StoreRead Read();
}
