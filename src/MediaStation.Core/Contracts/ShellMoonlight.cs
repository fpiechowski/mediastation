using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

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

/// <summary>
/// A game on the screen of a computer: the cleaned title and the cover, or <c>null</c> when there is no cover file. <see cref="PinnedAppId"/> is the tile of
/// the pinned game, also a hidden one, or <c>null</c>.
/// </summary>
public sealed record ShellGame(int GameId, string Title, ImageRef? Cover, [property: JsonRequired] string? PinnedAppId = null)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"ShellGame {{ GameId = {GameId}, TitleLength = {Title.Length} }}";
}

/// <summary>
/// A computer as its screen shows it. <see cref="Games"/> are in the order of the catalog, without the hidden ones. <see cref="Running"/> is the game that
/// runs on it, or <c>null</c>.
/// </summary>
public sealed record ShellComputer(string HostId, string Name, ComputerState State, ComputerListState ListState, IReadOnlyList<ShellGame> Games, RunningGameInfo? Running = null)
{
    // The games compare one by one, so a message with the same content is not sent again.
    public bool Equals(ShellComputer? other) =>
        other is not null
        && HostId == other.HostId
        && Name == other.Name
        && State == other.State
        && ListState == other.ListState
        && Running == other.Running
        && Games.SequenceEqual(other.Games);

    public override int GetHashCode() => HashCode.Combine(HostId, Name, State, ListState, Games.Count);

    // A computer name is in no log and in no ToString() (AD-29).
    public override string ToString() => $"ShellComputer {{ HostId = {HostId}, State = {State}, ListState = {ListState}, Games = {Games.Count} }}";
}

/// <summary>The Moonlight program of this device: its state and its version, or <c>null</c> when the version cannot be read. No path.</summary>
public sealed record ShellMoonlightProgram(MoonlightProgramState State, string? Version);

/// <summary>Why the window of Moonlight did not open (E03-REQ-09).</summary>
public enum OpenFailureReason
{
    Failed,
    MoonlightMissing,
}

/// <summary>The last start of the Moonlight window that failed. <see cref="Seq"/> grows with each failure, so the Shell knows a new one.</summary>
public sealed record ShellOpenFailure(long Seq, OpenFailureReason Reason);

/// <summary>
/// The content of the screen of a computer and of the Moonlight section, envelope type <c>moonlight</c> (AD-26, AD-29): the whole state with its own
/// <see cref="Rev"/>, so the newest wins. <see cref="MoonlightAppId"/> is the entry of the registry that opens the whole Moonlight application, and
/// <see cref="LinkAppId"/> the entry that opens the website of Moonlight, or <c>null</c> when there is none. <see cref="Refreshing"/> says that "Refresh the
/// list" runs. <see cref="Program"/> is <c>null</c> while the search for Moonlight has no answer. <see cref="StartingGame"/> is the game that is about to start,
/// <see cref="Session"/> the live session of a game, <see cref="LastOutcome"/> how the last one ended and <see cref="EndingGame"/> the end of a game that
/// runs (AD-30).
/// </summary>
public sealed record ShellMoonlight(
    long Rev,
    string? MoonlightAppId,
    string? LinkAppId,
    IReadOnlyList<ShellComputer> Computers,
    bool Refreshing,
    ShellMoonlightProgram? Program,
    ShellOpenFailure? OpenFailure,
    StartingGame? StartingGame = null,
    GameSessionInfo? Session = null,
    LastGameOutcome? LastOutcome = null,
    EndingGame? EndingGame = null)
{
    public override string ToString() =>
        $"ShellMoonlight {{ Rev = {Rev}, MoonlightAppId = {MoonlightAppId}, Computers = {Computers.Count}, Refreshing = {Refreshing}, Program = {Program}, OpenFailure = {OpenFailure} }}";
}
