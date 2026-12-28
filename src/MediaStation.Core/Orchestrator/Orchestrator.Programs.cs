using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Orchestrator;

// The list of the installed programs (AD-26, AD-31): one read at a time, the last list in memory, so a key of a change has its path and arguments here.
public sealed partial class Orchestrator
{
    // The cmdId of the read that runs, or 0.
    private long _programsCmdId;

    // The last list read; empty before the first one and after a failed read.
    private IReadOnlyList<ProgramEntry> _programs = [];

    // A second request while a read runs gets the answer of that read.
    private OrchestratorResult OnRequestPrograms()
    {
        if (_configErrors.Count > 0 || _programsCmdId != 0)
        {
            return OrchestratorResult.None;
        }

        _programsCmdId = NextCmdId();
        return new OrchestratorResult([new ReadPrograms(_programsCmdId)], null);
    }

    private OrchestratorResult OnProgramsRead(ProgramsRead read)
    {
        if (_programsCmdId == 0 || read.CmdId != _programsCmdId)
        {
            return OrchestratorResult.None;
        }

        _programsCmdId = 0;
        _programs = read.Programs;
        return OrchestratorResult.None with { Programs = ProgramsState() };
    }

    private ProgramEntry? ProgramOf(string programKey) => _programs.FirstOrDefault(program => program.ProgramKey == programKey);

    // Sorted by the names in the language of the texts, without case; equal names by their key. The tile of a program is the first one in the effective
    // order, hidden or not.
    private ShellPrograms ProgramsState()
    {
        var language = LanguageRule.Resolve(_preferences.Language, _windowsLanguage);
        var compare = CultureInfo.GetCultureInfo(language == SettingsLanguage.Pl ? "pl-PL" : "en-US").CompareInfo;
        var names = Comparer<string>.Create((left, right) => compare.Compare(left, right, CompareOptions.IgnoreCase));
        var entries = _entries.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
        var tiles = Ordered(_preferences)
            .Where(tile => tile.App is not null)
            .Select(tile => entries[tile.AppId])
            .OfType<NativeApp>()
            .ToList();
        IReadOnlyList<ShellProgram> rows =
        [
            .. _programs
                .OrderBy(program => program.Name, names)
                .ThenBy(program => program.ProgramKey, StringComparer.Ordinal)
                .Select(program => new ShellProgram(
                    program.ProgramKey,
                    program.Name,
                    program.Icon is { } file ? new ImageRef(ImageHost.Images, file) : null,
                    tiles.FirstOrDefault(tile => IsProgramOf(tile, program))?.Id)),
        ];
        return new ShellPrograms(rows, MoonlightProgramKey(rows));
    }

    // The same program: for a program of the Store the same AUMID without case; else the same exe (the full path, without case, with either slash) and the
    // same arguments. A bare file name matches nothing, and an entry with an exe never matches a program of the Store (E02-REQ-17).
    private static bool IsProgramOf(NativeApp entry, ProgramEntry program) =>
        entry is StoreApp store
            ? string.Equals(store.Aumid, program.Aumid, StringComparison.OrdinalIgnoreCase)
            : program.Aumid is null
                && string.Equals(PathOf(entry.Exe), PathOf(program.Exe), StringComparison.OrdinalIgnoreCase)
                && (entry.Args ?? []).SequenceEqual(program.Args, StringComparer.Ordinal);

    // A hand-written apps.json can have spaces or quotes around the path; the start of the program takes such a value too.
    private static string PathOf(string exe)
    {
        exe = exe.Trim();
        if (exe.Length > 1 && exe[0] == '"' && exe[^1] == '"')
        {
            exe = exe[1..^1];
        }

        return exe.Replace('/', '\\');
    }
}
