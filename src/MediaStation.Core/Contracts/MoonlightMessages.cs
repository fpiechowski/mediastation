using System.Collections.Generic;
using MediaStation.Core.Config;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Contracts;

/// <summary>
/// Command of the Orchestrator to the Moonlight catalog port (AD-4, AD-29): read the computers that Moonlight knows from its store. It needs no network.
/// The only answer is <see cref="MoonlightStoreRead"/>.
/// </summary>
public sealed record ReadMoonlightStore(long CmdId) : Command(CmdId);

/// <summary>
/// Command of the Orchestrator to the Moonlight catalog port (AD-29): ask each computer of <see cref="HostIds"/> for its state. The port answers with exactly
/// one <see cref="MoonlightComputerRead"/> per computer, also after an error. No address is in this contract. <see cref="BeforeStart"/> marks the question
/// before the start of a game (AD-30): its HTTP and HTTPS answers together fit in a shorter time.
/// </summary>
public sealed record AskMoonlightComputers(long CmdId, IReadOnlyList<string> HostIds, bool BeforeStart = false) : Command(CmdId);

/// <summary>
/// Command of the Orchestrator to the Moonlight catalog port (AD-29): read the games of one computer. The port answers with exactly one
/// <see cref="MoonlightGamesRead"/>, also after an error.
/// </summary>
public sealed record ReadMoonlightGames(long CmdId, string HostId) : Command(CmdId);

/// <summary>How a read of the games of a computer ended.</summary>
public enum MoonlightGamesStatus
{
    /// <summary>The list of <see cref="MoonlightGamesRead.Games"/> is what the computer offers.</summary>
    Ok,

    /// <summary>The read failed; the known games stay.</summary>
    Failed,

    /// <summary>The computer does not let this client read its list; the known games stay.</summary>
    Denied,

    /// <summary>This build has no reader of the games. It is no error.</summary>
    NoReader,
}

/// <summary>The answer to <see cref="ReadMoonlightGames"/>. Without <see cref="MoonlightGamesStatus.Ok"/> the list is empty.</summary>
public sealed record MoonlightGamesRead(long CmdId, string HostId, MoonlightGamesStatus Status, IReadOnlyList<MoonlightGame> Games) : Event
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"MoonlightGamesRead {{ CmdId = {CmdId}, HostId = {HostId}, Status = {Status}, Games = {Games.Count} }}";
}

/// <summary>How a read of the store of Moonlight ended.</summary>
public enum MoonlightStoreStatus
{
    /// <summary>The list of <see cref="MoonlightStoreRead.Computers"/> is what Moonlight knows.</summary>
    Ok,

    /// <summary>The store is there, but it cannot be read; <see cref="MoonlightStoreRead.Error"/> says why.</summary>
    Unreadable,

    /// <summary>This build has no reader of the store. It is no error.</summary>
    NoReader,
}

/// <summary>Why the store of Moonlight cannot be read. A code only: no path and no text of an exception.</summary>
public enum MoonlightStoreError
{
    ReadFailed,
    AccessDenied,
    UnknownFormat,
}

/// <summary>The answer to <see cref="ReadMoonlightStore"/>. Without <see cref="MoonlightStoreStatus.Ok"/> the list is empty and the known computers stay.</summary>
public sealed record MoonlightStoreRead(long CmdId, MoonlightStoreStatus Status, MoonlightStoreError? Error, IReadOnlyList<MoonlightComputer> Computers) : Event;

/// <summary>
/// The answer to <see cref="AskMoonlightComputers"/> for one computer: whether it answered, and what runs on it. A computer that does not answer gives
/// <see cref="RunningGame.Unknown"/>.
/// </summary>
public sealed record MoonlightComputerRead(long CmdId, string HostId, bool Answered, RunningGame Game) : Event;

/// <summary>Windows turned the screen off or on (AD-29). The computers are not asked while the screen is off.</summary>
public sealed record DisplayStateChanged(bool On) : Event;

/// <summary>The screen that the Shell draws.</summary>
public enum ShellView
{
    Home,
    Settings,
    Computer,

    /// <summary>The panel of the Moonlight section of the settings with its list of computers (AD-29, "Widok sekcji").</summary>
    MoonlightSection,
}

/// <summary>
/// The Shell draws another screen or another tab (AD-26). <see cref="Tab"/> is the tab of <see cref="ShellView.Home"/>, <see cref="HostId"/> the computer of
/// <see cref="ShellView.Computer"/>, and both are <c>null</c> for every other view. The Shell sends it once after <c>ready</c> and then only at a change.
/// </summary>
public sealed record ViewChanged(ShellView View, AppCategory? Tab = null, string? HostId = null) : Intent;

/// <summary>
/// The user chose "Check again" or "Try again" on the screen of a computer (AD-29): ask only <see cref="HostId"/>. Without it, the user chose "Refresh the
/// list" of the Moonlight section: search for Moonlight, read the store and ask all computers.
/// </summary>
public sealed record RefreshHosts(string? HostId = null) : Intent;

/// <summary>The user chose "Open Moonlight" (AD-26): start the entry of the whole Moonlight application, also when its tile is hidden (AD-25).</summary>
public sealed record OpenMoonlight : Intent;
