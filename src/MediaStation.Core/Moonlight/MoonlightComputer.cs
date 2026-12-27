using System;
using System.Collections.Generic;
using System.Linq;

namespace MediaStation.Core.Moonlight;

/// <summary>
/// A game of a computer, from the store of Moonlight or from a read of its list (AD-29). <see cref="Id"/> is the application id that <c>serverinfo</c>
/// reports as <c>currentgame</c>. <see cref="Title"/> is the raw name of the host, <see cref="Hidden"/> the mark of Moonlight, and <see cref="Cover"/> the
/// name of the cover file in <c>data\images\</c>, never a path, or <c>null</c>.
/// </summary>
public sealed record MoonlightGame(int Id, string Title, bool Hidden = false, string? Cover = null)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"MoonlightGame {{ Id = {Id}, TitleLength = {Title.Length} }}";
}

/// <summary>
/// A computer that Moonlight knows (AD-29), as the catalog port gives it to the Orchestrator. It has no address: only the adapter knows where to ask.
/// <see cref="HostId"/> is the id of its tile. <see cref="Leading"/> marks a computer of the first list that had any computer: with the built-in registry it
/// stands before the tile of the whole Moonlight application.
/// </summary>
public sealed record MoonlightComputer(string HostId, string Name, bool Paired, IReadOnlyList<MoonlightGame> Games, bool Leading = false)
{
    /// <summary>The start of every <see cref="HostId"/>; no entry of the app registry has it.</summary>
    public const string IdPrefix = "host-";

    /// <summary>The tile id of the computer with the unique id <paramref name="uniqueId"/> of the store.</summary>
    public static string HostIdOf(string uniqueId)
    {
        ArgumentNullException.ThrowIfNull(uniqueId);
        return IdPrefix + uniqueId.ToLowerInvariant();
    }

    // The games compare one by one, so a second read of the same store is no change.
    public bool Equals(MoonlightComputer? other) =>
        other is not null
        && HostId == other.HostId
        && Name == other.Name
        && Paired == other.Paired
        && Leading == other.Leading
        && Games.SequenceEqual(other.Games);

    public override int GetHashCode() => HashCode.Combine(HostId, Name, Paired, Leading, Games.Count);

    // A computer name and a game title are in no log and in no ToString() (AD-29).
    public override string ToString() => $"MoonlightComputer {{ HostId = {HostId}, Paired = {Paired}, Games = {Games.Count}, Leading = {Leading} }}";
}
