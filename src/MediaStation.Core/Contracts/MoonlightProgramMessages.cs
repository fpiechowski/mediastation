using System.Text.Json.Serialization;

namespace MediaStation.Core.Contracts;

/// <summary>The state of the Moonlight program of this device (AD-29).</summary>
public enum MoonlightProgramState
{
    /// <summary>Moonlight is there, in a version that lists the games, or in a version that cannot be read.</summary>
    Found,

    /// <summary>Moonlight is older than 6.2.0: the tiles work, but MediaStation reads no games.</summary>
    Outdated,

    /// <summary>No Moonlight is found.</summary>
    Missing,
}

/// <summary>Where the Moonlight program comes from (AD-29). It goes to the log, never to the Shell.</summary>
public enum MoonlightProgramSource
{
    Choice,
    Settings,
    Apps,
    Default,
}

/// <summary>
/// Command of the Orchestrator to the Moonlight program port (AD-4, AD-29): search for Moonlight. <see cref="Chosen"/> is the choice of the user. The only
/// answer is one <see cref="MoonlightProgramRead"/>, also after an error.
/// </summary>
public sealed record FindMoonlightProgram(long CmdId) : Command(CmdId)
{
    [JsonIgnore]
    public string? Chosen { get; init; }

    // A path can hold the name of the Windows account.
    public override string ToString() => $"FindMoonlightProgram {{ CmdId = {CmdId}, Chosen = {Chosen is not null} }}";
}

/// <summary>Command to the Moonlight program port: read one program that the user picked. The only answer is one <see cref="MoonlightProgramInspected"/>.</summary>
public sealed record InspectMoonlightProgram(long CmdId) : Command(CmdId)
{
    [JsonIgnore]
    public string Exe { get; init; } = string.Empty;

    public override string ToString() => $"InspectMoonlightProgram {{ CmdId = {CmdId} }}";
}

/// <summary>
/// Command to the Moonlight program port: the program that the hosts start from now on (<c>null</c>: the one of <c>settings.json</c> or of the default
/// folder). It runs at once and has no answer.
/// </summary>
public sealed record UseMoonlightProgram(long CmdId) : Command(CmdId)
{
    [JsonIgnore]
    public string? Exe { get; init; }

    public override string ToString() => $"UseMoonlightProgram {{ CmdId = {CmdId}, Found = {Exe is not null} }}";
}

/// <summary>
/// The answer to <see cref="FindMoonlightProgram"/>. <see cref="Version"/> has three parts, or <c>null</c> when it cannot be read; <see cref="Source"/> and
/// <see cref="Exe"/> are <c>null</c> when nothing is found.
/// </summary>
public sealed record MoonlightProgramRead(long CmdId, MoonlightProgramState State, string? Version, MoonlightProgramSource? Source) : Event
{
    [JsonIgnore]
    public string? Exe { get; init; }

    public override string ToString() => $"MoonlightProgramRead {{ CmdId = {CmdId}, State = {State}, Version = {Version}, Source = {Source} }}";
}

/// <summary>The answer to <see cref="InspectMoonlightProgram"/>.</summary>
public sealed record MoonlightProgramInspected(long CmdId, bool IsMoonlight, string? Version) : Event;

/// <summary>A website that MediaStation opens on its own; the address is a constant of Core (AD-26).</summary>
public enum ShellLink
{
    MoonlightDownload,
}

/// <summary>The user chose "Open the Moonlight website" (AD-26): start the entry <c>link</c> with the address of <see cref="Link"/>.</summary>
public sealed record OpenLink(ShellLink Link) : Intent;
