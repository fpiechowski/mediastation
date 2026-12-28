using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace MediaStation.Core.Contracts;

/// <summary>The user opened a list of the installed programs (AD-26, AD-31). The answer is the <see cref="ShellPrograms"/> message.</summary>
public sealed record RequestPrograms : Intent;

/// <summary>
/// Command of the Orchestrator to the program list port (AD-4, AD-31): read the programs of the Start menu. The only answer is one
/// <see cref="ProgramsRead"/> with the same <see cref="Command.CmdId"/>; after an error its list is empty.
/// </summary>
public sealed record ReadPrograms(long CmdId) : Command(CmdId);

/// <summary>
/// What the port read for the command <see cref="CmdId"/> (AD-31). <see cref="Programs"/> stay in the process: they hold paths, and no contract carries
/// them.
/// </summary>
public sealed record ProgramsRead(long CmdId) : Event
{
    [JsonIgnore]
    public IReadOnlyList<ProgramEntry> Programs { get; init; } = [];

    public bool Equals(ProgramsRead? other) => other is not null && CmdId == other.CmdId && Programs.SequenceEqual(other.Programs);

    public override int GetHashCode() => HashCode.Combine(CmdId, Programs.Count);

    // The entries hold paths, arguments and names.
    public override string ToString() => $"ProgramsRead {{ CmdId = {CmdId}, Programs = {Programs.Count} }}";
}

/// <summary>
/// One installed program as App read it (AD-31): the stable <see cref="ProgramKey"/>, the name, the full path of the <c>exe</c>, its arguments and the
/// file of its icon in <c>data\images\</c>, or <c>null</c> when there is none. It stays in the process.
/// </summary>
public sealed record ProgramEntry(string ProgramKey, string Name, string Exe, IReadOnlyList<string> Args, string? Icon)
{
    /// <summary>The package AUMID of a program of the Store, or <c>null</c>. With it <see cref="Exe"/> is empty and there are no arguments.</summary>
    public string? Aumid { get; init; }

    public bool Equals(ProgramEntry? other) =>
        other is not null && ProgramKey == other.ProgramKey && Name == other.Name && Exe == other.Exe && Args.SequenceEqual(other.Args, StringComparer.Ordinal) && Icon == other.Icon && Aumid == other.Aumid;

    public override int GetHashCode() => HashCode.Combine(ProgramKey, Name, Exe, Args.Count, Icon, Aumid);

    // A name, a path, arguments and an AUMID are in no log.
    public override string ToString() => $"ProgramEntry {{ Args = {Args.Count} }}";
}

/// <summary>
/// One row of the list of programs (AD-26, "Komunikat programs"). <see cref="TileAppId"/> is the tile that has the program already, or <c>null</c>. The
/// Shell gets no path and no arguments.
/// </summary>
public sealed record ShellProgram(string ProgramKey, string Name, ImageRef? Icon, string? TileAppId)
{
    // A name is in no log.
    public override string ToString() => $"ShellProgram {{ NameLength = {Name.Length}, TileAppId = {TileAppId} }}";
}

/// <summary>
/// The answer to <see cref="RequestPrograms"/>, envelope type <c>programs</c>: the whole list, sorted by name in the language of the texts.
/// <see cref="MoonlightProgramKey"/> is the row of the current Moonlight program, or <c>null</c> when it is not on the list or there is none.
/// </summary>
public sealed record ShellPrograms(IReadOnlyList<ShellProgram> Programs, string? MoonlightProgramKey)
{
    public override string ToString() => $"ShellPrograms {{ Programs = {Programs.Count} }}";
}
