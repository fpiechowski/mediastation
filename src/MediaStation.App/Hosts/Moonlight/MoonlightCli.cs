using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MediaStation.App.Platform.System;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Moonlight;

namespace MediaStation.App.Hosts.Moonlight;

/// <summary>
/// Pure decisions of the Moonlight client without I/O (AD-5, AD-11, ticket 10.3): the executable's path, the <c>stream</c> arguments,
/// the child's working directory and environment, the stream window class, the timeout diagnostics, and matching a live client to an entry (adoption, ticket 10.7).
/// </summary>
internal static partial class MoonlightCli
{
    private const string MediaStationEnvPrefix = "MEDIASTATION_";

    /// <summary>
    /// Class of the stream window (SDL). Moonlight-qt first shows a Qt connection window (<c>Qt6…QWindowIcon</c>, "Starting
    /// input stream establishment…") that hides itself once the stream starts; only the SDL window carries the picture (bug 5.8, DW-47).
    /// </summary>
    public const string StreamWindowClass = "SDL_app";

    /// <summary>Failed-start stage: Moonlight did not connect (no stream window).</summary>
    public const string StageHandshake = "handshake";

    /// <summary>Failed-start stage: a stream window exists but cannot be picked (hidden, owned).</summary>
    public const string StageWindowAttach = "windowAttach";

    /// <summary>Failed-start stage of an entry in app mode (AD-15): no window of the app (Qt or SDL) came up in the window timeout.</summary>
    public const string StageNoWindow = "noWindow";

    /// <summary>The default client path: <c>&lt;programFiles&gt;\Moonlight Game Streaming\Moonlight.exe</c>.</summary>
    public static string DefaultExecutable(string programFiles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(programFiles);

        return Path.Combine(programFiles, MoonlightProgramRules.DefaultInstallFolder, MoonlightProgramRules.FileName);
    }

    /// <summary>How long the host waits for the stream window: the rule of every process host (<see cref="HostWindow.Timeout"/>).</summary>
    public static TimeSpan WindowTimeout(int startingTimeoutSeconds) => HostWindow.Timeout(startingTimeoutSeconds);

    /// <summary>
    /// The client to start: the configured path (<c>settings.json</c> <c>moonlightExe</c>) or, when it is <c>null</c>, the default installation;
    /// <c>null</c> when that file does not exist.
    /// </summary>
    public static string? ResolveExecutable(string? configured, string programFiles, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(exists);

        var path = configured ?? DefaultExecutable(programFiles);
        return exists(path) ? path : null;
    }

    /// <summary>
    /// The fields of the <c>moonlightHostEnabled</c> entry (ticket 5.6): the number of Moonlight entries and where the client of the start comes from, in the
    /// order of the path that the host gets: the choice of the user (<paramref name="chosen"/>), <c>moonlightExe</c> of <c>settings.json</c>
    /// (<paramref name="configured"/>) or the default folder. The <c>programSource</c> key is always there; its value is <c>null</c> when that file does not
    /// exist. No path goes in the log, because a folder can hold the name of the Windows account (DW-660).
    /// </summary>
    public static IReadOnlyDictionary<string, object?> HostEnabledFields(int apps, string? chosen, string? configured, string programFiles, Func<string, bool> exists) =>
        new Dictionary<string, object?>
        {
            ["apps"] = apps,
            ["programSource"] = ResolveExecutable(chosen ?? configured, programFiles, exists) is null
                ? null
                : chosen is not null ? "choice" : configured is not null ? "settings" : "default",
        };

    /// <summary>
    /// Classifies a timeout: <c>windowAttach</c> when the process tree has any window of the expected class whose pick failed or that
    /// appeared after the timeout; otherwise <c>handshake</c> (for example only the Qt connection window, a wrong host).
    /// </summary>
    public static string ClassifyStage(IEnumerable<WindowInfo> windows, ISet<int> tree, string? expectedClass)
    {
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(tree);

        return windows.Any(w => tree.Contains(w.Pid)
            && (expectedClass is null || string.Equals(w.ClassName, expectedClass, StringComparison.Ordinal)))
            ? StageWindowAttach
            : StageHandshake;
    }

    /// <summary>Diagnostic fields of the timeout entry: <c>failedStage</c> and <c>moonlightLogHints</c> from one window snapshot.</summary>
    public static IReadOnlyDictionary<string, object?> TimeoutDiagnostics(
        IEnumerable<WindowInfo> windows,
        ISet<int> tree,
        string? expectedClass,
        IEnumerable<string> logLines) =>
        new Dictionary<string, object?>
        {
            ["failedStage"] = ClassifyStage(windows, tree, expectedClass),
            ["moonlightLogHints"] = LogHints(logLines),
        };

    /// <summary>The last <paramref name="max"/> lines with Warning, Error or failed (case-insensitive), in file order.</summary>
    public static IReadOnlyList<string> LogHints(IEnumerable<string> lines, int max = 5)
    {
        ArgumentNullException.ThrowIfNull(lines);

        string[] markers = ["Warning", "Error", "failed"];
        return
        [
            .. lines
                .Where(l => markers.Any(m => l.Contains(m, StringComparison.OrdinalIgnoreCase)))
                .TakeLast(max),
        ];
    }

    /// <summary>Path of the newest log file (by write time) or <c>null</c> when the list is empty.</summary>
    public static string? LatestLogFile(IEnumerable<KeyValuePair<string, DateTime>> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        string? best = null;
        var bestTime = DateTime.MinValue;
        foreach (var (path, time) in files)
        {
            if (best is null || time > bestTime)
            {
                best = path;
                bestTime = time;
            }
        }

        return best;
    }

    /// <summary>
    /// Lines of the client's newest <c>%TEMP%\Moonlight-*.log</c> created up to <paramref name="until"/>, or an empty list when there is none or it cannot be
    /// read. The limit keeps out the log of a client that a fast restart started while the log of the failed one is read (ticket 3.5).
    /// </summary>
    public static IReadOnlyList<string> ReadClientLogLines(DateTimeOffset until) => ReadClientLogLines(Path.GetTempPath(), until);

    /// <summary>The same in <paramref name="directory"/> (the temp folder in production).</summary>
    internal static IReadOnlyList<string> ReadClientLogLines(string directory, DateTimeOffset until)
    {
        try
        {
            var files = new DirectoryInfo(directory).GetFiles("Moonlight-*.log")
                .Where(f => f.CreationTimeUtc <= until.UtcDateTime)
                .Select(f => new KeyValuePair<string, DateTime>(f.FullName, f.LastWriteTimeUtc));
            return LatestLogFile(files) is { } latest ? ReadLines(latest) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>The slack of <see cref="LatestLogFileSince"/>: a log file may be created a moment before the caller reads its clock (file system times are coarse).</summary>
    private static readonly TimeSpan LogCreationSlack = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Path of the newest log file (by write time) among those created at or after <paramref name="sinceUtc"/> minus one second, or <c>null</c>.
    /// A client log is created when the client starts, so this finds the log of the <c>quit</c> that was started at <paramref name="sinceUtc"/> and
    /// never the log of an earlier run, which the newest-by-write-time pick could return before the new client has created its own (DW-309).
    /// </summary>
    public static string? LatestLogFileSince(IEnumerable<(string Path, DateTime CreatedUtc, DateTime WrittenUtc)> files, DateTime sinceUtc)
    {
        ArgumentNullException.ThrowIfNull(files);

        var threshold = sinceUtc - LogCreationSlack;
        string? best = null;
        var bestTime = DateTime.MinValue;
        foreach (var (path, created, written) in files)
        {
            if (created < threshold)
            {
                continue;
            }

            if (best is null || written > bestTime)
            {
                best = path;
                bestTime = written;
            }
        }

        return best;
    }

    /// <summary>Lines of the newest <c>%TEMP%\Moonlight-*.log</c> created since <paramref name="since"/> (see <see cref="LatestLogFileSince"/>); empty when there is none or it cannot be read.</summary>
    public static IReadOnlyList<string> ReadClientLogLinesSince(DateTimeOffset since) => ReadClientLogLinesSince(Path.GetTempPath(), since);

    /// <summary>The same in <paramref name="directory"/> (the temp folder in production); a folder that cannot be read gives an empty list.</summary>
    internal static IReadOnlyList<string> ReadClientLogLinesSince(string directory, DateTimeOffset since)
    {
        try
        {
            var files = new DirectoryInfo(directory).GetFiles("Moonlight-*.log")
                .Select(f => (f.FullName, f.CreationTimeUtc, f.LastWriteTimeUtc));
            return LatestLogFileSince(files, since.UtcDateTime) is { } latest ? ReadLines(latest) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    /// The host answered <c>quit</c>: a <c>Quit response:</c> line of the client log whose <c>status_code</c> is 200 (the log escapes the quotes of the XML, <c>status_code=\"200\"</c>;
    /// plain quotes and none are read too). Any other code, no such line, or an empty list is not an answer. The <c>cancel</c> value does not matter.
    /// </summary>
    public static bool IsQuitAnswered(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        return lines.Any(l => l.Contains("Quit response:", StringComparison.Ordinal) && QuitStatusOk().IsMatch(l));
    }

    [System.Text.RegularExpressions.GeneratedRegex("status_code=\\\\?\"?200(?![0-9])", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex QuitStatusOk();

    private static List<string> ReadLines(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            lines.Add(line);
        }

        return lines;
    }

    /// <summary>Start arguments: <c>stream &lt;host&gt; &lt;app&gt;</c> in borderless mode, muted when the focus is lost (AD-5).</summary>
    public static IReadOnlyList<string> BuildArguments(string host, string app)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(app);

        return ["stream", host, app, "--display-mode", "borderless", "--mute-on-focus-loss"];
    }

    /// <summary>Contract of starting the Moonlight process: file, arguments, working directory and the child's environment variables to remove.</summary>
    public sealed record MoonlightLaunch(
        string Exe,
        IReadOnlyList<string> Args,
        string? WorkingDirectory,
        IReadOnlyList<string> EnvironmentToRemove);

    /// <summary>The MediaStation contract: working directory = the exe's folder, no <c>MEDIASTATION_*</c> variables in the child.</summary>
    public static MoonlightLaunch BuildLaunch(string exe, string host, string app, IEnumerable<string> environmentNames)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exe);
        ArgumentNullException.ThrowIfNull(environmentNames);

        return new MoonlightLaunch(exe, BuildArguments(host, app), WorkingDirectoryOf(exe), EnvironmentToRemove(environmentNames));
    }

    /// <summary>
    /// The launch of an entry (AD-5, AD-11): an entry in app mode (no <c>host</c>, no <c>app</c>) runs the client with no arguments, so the user picks the host
    /// and the app in Moonlight (no <c>stream</c>, no <c>--display-mode</c>); a stream entry gets <see cref="BuildLaunch(string, string, string, IEnumerable{string})"/>.
    /// The working directory and the child environment are the same in both modes.
    /// </summary>
    public static MoonlightLaunch BuildLaunch(string exe, MoonlightApp app, IEnumerable<string> environmentNames)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exe);
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(environmentNames);

        return app.IsAppMode
            ? new MoonlightLaunch(exe, [], WorkingDirectoryOf(exe), EnvironmentToRemove(environmentNames))
            : BuildLaunch(exe, app.Host!, app.App!, environmentNames);
    }

    /// <summary>
    /// The <c>quit</c> launch of an entry (AD-10): <c>null</c> for an entry in app mode, because MediaStation does not know the host, so it never runs
    /// <c>quit</c> for it; a stream entry gets <see cref="BuildQuitLaunch(string, string, IEnumerable{string})"/>.
    /// </summary>
    public static MoonlightLaunch? BuildQuitLaunch(string exe, MoonlightApp app, IEnumerable<string> environmentNames)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.IsAppMode ? null : BuildQuitLaunch(exe, app.Host!, environmentNames);
    }

    /// <summary>List arguments: <c>list &lt;host&gt; --csv</c> gives the games of the computer and ends (AD-29).</summary>
    public static IReadOnlyList<string> BuildListArguments(string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        return ["list", host, "--csv"];
    }

    /// <summary>The <c>list</c> launch: the same file, working directory and child environment as <see cref="BuildLaunch(string, string, string, IEnumerable{string})"/>.</summary>
    public static MoonlightLaunch BuildListLaunch(string exe, string host, IEnumerable<string> environmentNames)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exe);
        ArgumentNullException.ThrowIfNull(environmentNames);

        return new MoonlightLaunch(exe, BuildListArguments(host), WorkingDirectoryOf(exe), EnvironmentToRemove(environmentNames));
    }

    /// <summary>Stop arguments: <c>quit &lt;host&gt;</c> ends the stream session on the game host and in the client (AD-10).</summary>
    public static IReadOnlyList<string> BuildQuitArguments(string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);

        return ["quit", host];
    }

    /// <summary>The <c>quit</c> launch: the same file, working directory and child environment as <see cref="BuildLaunch"/>, only the arguments differ.</summary>
    public static MoonlightLaunch BuildQuitLaunch(string exe, string host, IEnumerable<string> environmentNames)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exe);
        ArgumentNullException.ThrowIfNull(environmentNames);

        return new MoonlightLaunch(exe, BuildQuitArguments(host), WorkingDirectoryOf(exe), EnvironmentToRemove(environmentNames));
    }

    /// <summary>Names of the <c>MEDIASTATION_*</c> variables (case-insensitive) to remove from the child.</summary>
    public static IReadOnlyList<string> EnvironmentToRemove(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);

        return [.. names.Where(n => n.StartsWith(MediaStationEnvPrefix, StringComparison.OrdinalIgnoreCase))];
    }

    /// <summary>Applies the contract to <paramref name="info"/>: the working directory and removing variables from the child's environment.</summary>
    public static void Apply(System.Diagnostics.ProcessStartInfo info, MoonlightLaunch launch)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(launch);

        if (launch.WorkingDirectory is { } cwd)
        {
            info.WorkingDirectory = cwd;
        }

        foreach (var name in launch.EnvironmentToRemove)
        {
            info.Environment.Remove(name);
        }
    }

    private static string? WorkingDirectoryOf(string exe) => Path.GetDirectoryName(exe) is { Length: > 0 } dir ? dir : null;

    /// <summary>
    /// Splits a Windows command line into arguments by the argument rules of <c>CommandLineToArgvW</c>: white space outside quotes separates, a quote
    /// toggles quoting and disappears, <c>2n</c> backslashes before a quote give <c>n</c> backslashes and toggle, <c>2n+1</c> give <c>n</c>
    /// backslashes and a literal quote. The same rules apply to token 0 (the program); its own special rule is not used, which is enough for a
    /// quoted or plain program path, and a doubled quote inside quotes is not special.
    /// </summary>
    public static IReadOnlyList<string> SplitCommandLine(string? commandLine)
    {
        var tokens = new List<string>();
        if (string.IsNullOrEmpty(commandLine))
        {
            return tokens;
        }

        var current = new System.Text.StringBuilder();
        var inQuotes = false;
        var started = false;
        var i = 0;
        while (i < commandLine.Length)
        {
            var c = commandLine[i];
            if (c == '\\')
            {
                var start = i;
                while (i < commandLine.Length && commandLine[i] == '\\')
                {
                    i++;
                }

                var slashes = i - start;
                started = true;
                if (i < commandLine.Length && commandLine[i] == '"')
                {
                    current.Append('\\', slashes / 2);
                    if (slashes % 2 == 1)
                    {
                        current.Append('"');
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }

                    i++;
                }
                else
                {
                    current.Append('\\', slashes);
                }

                continue;
            }

            if (c == '"')
            {
                inQuotes = !inQuotes;
                started = true;
            }
            else if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (started)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                    started = false;
                }
            }
            else
            {
                current.Append(c);
                started = true;
            }

            i++;
        }

        if (started)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    /// <summary>
    /// Whether a command line is <c>&lt;client&gt; stream &lt;host&gt; &lt;app&gt; ...</c> for the entry: <c>stream</c>, the host and the app are
    /// the three tokens right after token 0 (case-insensitive). Whole tokens, so an app that is a word prefix of another
    /// (<c>Steam</c> against <c>Steam Big Picture</c>) does not match (deferred from ticket 10.3).
    /// </summary>
    public static bool IsStreamOf(string? commandLine, string host, string app)
    {
        var tokens = SplitCommandLine(commandLine);
        return tokens.Count >= 4
            && string.Equals(tokens[1], "stream", StringComparison.OrdinalIgnoreCase)
            && string.Equals(tokens[2], host, StringComparison.OrdinalIgnoreCase)
            && string.Equals(tokens[3], app, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Roots of the live clients of the entry (ticket 10.7): processes whose image path equals <paramref name="exe"/> (full paths, case-insensitive)
    /// and whose command line is <see cref="IsStreamOf"/> the entry, minus those whose parent is such a process itself; in pid order.
    /// </summary>
    public static IReadOnlyList<int> AdoptionRoots(
        IEnumerable<ProcessCommandLine> processes,
        IEnumerable<KeyValuePair<int, int>> parents,
        string exe,
        string host,
        string app)
    {
        ArgumentNullException.ThrowIfNull(processes);
        ArgumentNullException.ThrowIfNull(parents);

        if (!ProcessRoots.TryFullPath(exe, out var exeFull))
        {
            return [];
        }

        var matching = new HashSet<int>();
        foreach (var process in processes)
        {
            if (IsStreamOf(process.CommandLine, host, app)
                && ProcessRoots.TryFullPath(process.ExecutablePath, out var full)
                && string.Equals(full, exeFull, StringComparison.OrdinalIgnoreCase))
            {
                matching.Add(process.Pid);
            }
        }

        return ProcessRoots.Topmost(matching, parents);
    }

    /// <summary>Whether a command line is <c>&lt;client&gt; stream ...</c>, of any computer and game.</summary>
    public static bool IsStreamLine(string? commandLine) =>
        SplitCommandLine(commandLine) is { Count: > 1 } tokens && string.Equals(tokens[1], "stream", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The processes of the client file <paramref name="exe"/> that can be a client (AD-30): not the helpers <c>quit</c>, <c>list</c> and <c>pair</c>,
    /// and not a process whose command line cannot be read, which may be one of them.
    /// </summary>
    public static IEnumerable<ProcessCommandLine> ClientsOf(IEnumerable<ProcessCommandLine> processes, string exe)
    {
        ArgumentNullException.ThrowIfNull(processes);

        if (!ProcessRoots.TryFullPath(exe, out var exeFull))
        {
            return [];
        }

        return processes.Where(process =>
            SplitCommandLine(process.CommandLine) is { Count: > 0 } tokens
            && !(tokens.Count > 1 && (tokens[1].Equals("quit", StringComparison.OrdinalIgnoreCase)
                || tokens[1].Equals("list", StringComparison.OrdinalIgnoreCase)
                || tokens[1].Equals("pair", StringComparison.OrdinalIgnoreCase)))
            && ProcessRoots.TryFullPath(process.ExecutablePath, out var full)
            && string.Equals(full, exeFull, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Whether a window class is the main window of the Qt client (AD-15): <c>Qt&lt;version&gt;QWindowIcon</c> (for example <c>Qt673QWindowIcon</c>), so the version
    /// number does not matter. Other Qt windows (tips, menus, <c>…QWindowToolSaveBits</c>) are not.
    /// </summary>
    public static bool IsQtMainWindowClass(string? className) =>
        className is not null
        && className.StartsWith("Qt", StringComparison.Ordinal)
        && className.EndsWith("QWindowIcon", StringComparison.Ordinal);

    /// <summary>
    /// The one window of an entry in app mode (AD-15): among the visible top-level windows without an owner in the session's tree, the SDL stream window first,
    /// otherwise the Qt main window; <c>null</c> when none qualifies (the moment between two windows). Pure: the host reads the windows.
    /// </summary>
    public static WindowInfo? PickAppWindow(IEnumerable<WindowInfo> windows, ISet<int> tree)
    {
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(tree);

        var candidates = windows.Where(w => tree.Contains(w.Pid) && w.Visible && !w.HasOwner).ToList();
        return candidates.FirstOrDefault(w => string.Equals(w.ClassName, StreamWindowClass, StringComparison.Ordinal))
            ?? candidates.FirstOrDefault(w => IsQtMainWindowClass(w.ClassName));
    }

    /// <summary>
    /// The Qt main window of the session's tree, the target of <c>WM_CLOSE</c> in the stop of an entry in app mode (AD-10): a window without an owner, visible
    /// or not (the real client hides it while a stream runs), the visible one first; <c>null</c> when the tree has none.
    /// </summary>
    public static WindowInfo? FindQtMainWindow(IEnumerable<WindowInfo> windows, ISet<int> tree)
    {
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(tree);

        var candidates = windows.Where(w => tree.Contains(w.Pid) && !w.HasOwner && IsQtMainWindowClass(w.ClassName)).ToList();
        return candidates.FirstOrDefault(w => w.Visible) ?? candidates.FirstOrDefault();
    }

    /// <summary>Whether a command line is the client with no arguments (AD-5, app mode): token 0, the program, and nothing else.</summary>
    public static bool IsAppModeCommandLine(string? commandLine) => SplitCommandLine(commandLine).Count == 1;

    /// <summary>
    /// Roots of the live clients that an entry in app mode may adopt (AD-10): processes whose image path equals <paramref name="exe"/> (full paths,
    /// case-insensitive) and whose command line is <see cref="IsAppModeCommandLine"/>, minus those whose parent is such a process itself; in pid order.
    /// A client with arguments (<c>stream …</c>, <c>quit …</c>) is never one.
    /// </summary>
    public static IReadOnlyList<int> AppModeAdoptionRoots(
        IEnumerable<ProcessCommandLine> processes,
        IEnumerable<KeyValuePair<int, int>> parents,
        string exe)
    {
        ArgumentNullException.ThrowIfNull(processes);
        ArgumentNullException.ThrowIfNull(parents);

        if (!ProcessRoots.TryFullPath(exe, out var exeFull))
        {
            return [];
        }

        var matching = new HashSet<int>();
        foreach (var process in processes)
        {
            if (IsAppModeCommandLine(process.CommandLine)
                && ProcessRoots.TryFullPath(process.ExecutablePath, out var full)
                && string.Equals(full, exeFull, StringComparison.OrdinalIgnoreCase))
            {
                matching.Add(process.Pid);
            }
        }

        return ProcessRoots.Topmost(matching, parents);
    }
}
