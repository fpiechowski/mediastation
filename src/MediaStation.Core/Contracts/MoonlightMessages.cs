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
/// one <see cref="MoonlightComputerRead"/> per computer, also after an error. No address is in this contract.
/// </summary>
public sealed record AskMoonlightComputers(long CmdId, IReadOnlyList<string> HostIds) : Command(CmdId);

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
}

/// <summary>
/// The Shell draws another screen or another tab (AD-26). <see cref="Tab"/> is the tab of <see cref="ShellView.Home"/> and <c>null</c> for
/// <see cref="ShellView.Settings"/>. The Shell sends it once after <c>ready</c> and then only at a change.
/// </summary>
public sealed record ViewChanged(ShellView View, AppCategory? Tab = null) : Intent;
