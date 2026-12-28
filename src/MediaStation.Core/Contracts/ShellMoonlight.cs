using System;
using System.Collections.Generic;
using System.Linq;

namespace MediaStation.Core.Contracts;

/// <summary>Where the read of the games of a computer stands (AD-29).</summary>
public enum ComputerListState
{
    /// <summary>No read ran since the start.</summary>
    None,

    /// <summary>A read runs.</summary>
    Reading,

    /// <summary>The last read gave a list.</summary>
    Ready,

    /// <summary>The last read failed.</summary>
    Failed,

    /// <summary>The computer does not let this client read its list.</summary>
    ListDenied,
}

/// <summary>A game on the screen of a computer: the cleaned title and the cover, or <c>null</c> when there is no cover file.</summary>
public sealed record ShellGame(int GameId, string Title, ImageRef? Cover)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"ShellGame {{ GameId = {GameId}, TitleLength = {Title.Length} }}";
}

/// <summary>A computer as its screen shows it. <see cref="Games"/> are in the order of the catalog, without the hidden ones.</summary>
public sealed record ShellComputer(string HostId, string Name, ComputerState State, ComputerListState ListState, IReadOnlyList<ShellGame> Games)
{
    // The games compare one by one, so a message with the same content is not sent again.
    public bool Equals(ShellComputer? other) =>
        other is not null
        && HostId == other.HostId
        && Name == other.Name
        && State == other.State
        && ListState == other.ListState
        && Games.SequenceEqual(other.Games);

    public override int GetHashCode() => HashCode.Combine(HostId, Name, State, ListState, Games.Count);

    // A computer name is in no log and in no ToString() (AD-29).
    public override string ToString() => $"ShellComputer {{ HostId = {HostId}, State = {State}, ListState = {ListState}, Games = {Games.Count} }}";
}

/// <summary>
/// The content of the screen of a computer, envelope type <c>moonlight</c> (AD-26, AD-29): the whole state with its own <see cref="Rev"/>, so the newest wins.
/// <see cref="MoonlightAppId"/> is the entry of the registry that opens the whole Moonlight application, or <c>null</c> when there is none.
/// </summary>
public sealed record ShellMoonlight(long Rev, string? MoonlightAppId, IReadOnlyList<ShellComputer> Computers)
{
    public override string ToString() => $"ShellMoonlight {{ Rev = {Rev}, MoonlightAppId = {MoonlightAppId}, Computers = {Computers.Count} }}";
}
