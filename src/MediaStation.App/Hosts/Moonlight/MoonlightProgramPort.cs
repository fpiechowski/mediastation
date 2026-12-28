using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Moonlight;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts.Moonlight;

/// <summary>What one file says about itself in its version resource.</summary>
internal sealed record MoonlightFile(string? ProductName, Version? Version);

/// <summary>The files and the "Apps" entries of the device that the search reads (AD-29). The tests give recorded data.</summary>
internal interface IMoonlightFiles
{
    /// <summary>The <c>Moonlight.exe</c> files that "Apps" names, <c>HKLM</c> before <c>HKCU</c>.</summary>
    IReadOnlyList<string> AppsCandidates();

    /// <summary>The version resource of the file, or <c>null</c> when there is no such file.</summary>
    MoonlightFile? Read(string path);
}

/// <summary>
/// The Moonlight program port (AD-29) with one queue and one thread, so a slow drive never stops the Orchestrator loop. Each search and each read of a picked
/// program gets exactly one answer, also after an error. No path goes to the log: it can hold the name of the Windows account.
/// </summary>
internal sealed class MoonlightProgramPort : IMoonlightProgramPort, IDisposable
{
    public const string Src = "host";

    // Short: the search only reads, and nobody needs its answer at the exit.
    private static readonly TimeSpan StopBudget = TimeSpan.FromMilliseconds(500);

    private readonly IMoonlightFiles _files;
    private readonly string? _configured;
    private readonly string _defaultExe;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private readonly BlockingCollection<System.Action> _queue = [];
    private readonly Thread _thread;
    private volatile string? _effective;

    /// <param name="configured"><c>moonlightExe</c> of <c>settings.json</c>, or <c>null</c>.</param>
    /// <param name="defaultExe">The file of the default installation.</param>
    public MoonlightProgramPort(IMoonlightFiles files, string? configured, string defaultExe, Action<IOrchestratorMessage> post, ILog log)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(defaultExe);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);

        _files = files;
        _configured = configured;
        _defaultExe = defaultExe;
        _post = post;
        _log = log;
        _thread = new Thread(Run) { IsBackground = true, Name = "moonlightProgram" };
        _thread.Start();
    }

    /// <summary>The program that the Orchestrator gave with <see cref="Use"/>, or <c>null</c>.</summary>
    public string? Effective => _effective;

    public void Find(FindMoonlightProgram command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Enqueue(() => _post(Search(_files, _configured, _defaultExe, _log, command.CmdId, command.Chosen)));
    }

    /// <summary>
    /// The first search, before the first snapshot and before the loop: the answer, or <c>null</c> when it does not come within <paramref name="limit"/>. It
    /// posts nothing.
    /// </summary>
    public static MoonlightProgramRead? FindNow(IMoonlightFiles files, string? configured, string defaultExe, string? chosen, ILog log, TimeSpan limit)
    {
        // A thread of its own: a drive that does not answer keeps no thread of the pool. After the limit nobody reads the answer.
        var search = Task.Factory.StartNew(
            () => Search(files, configured, defaultExe, log, 0, chosen),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
        return search.Wait(limit) ? search.Result : null;
    }

    public void Inspect(InspectMoonlightProgram command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Enqueue(() =>
        {
            var file = ReadFile(_files, _log, command.Exe);
            var moonlight = file is not null && MoonlightProgramRules.IsMoonlight(file.ProductName);
            _post(new MoonlightProgramInspected(command.CmdId, moonlight, moonlight ? MoonlightProgramRules.Text(file!.Version) : null));
        });
    }

    public void Use(UseMoonlightProgram command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _effective = command.Exe;
    }

    /// <summary>Ends the queue and waits, with a time limit, for the running search: a drive that does not answer does not hold the exit.</summary>
    public void Dispose()
    {
        if (_queue.IsAddingCompleted)
        {
            return;
        }

        _queue.CompleteAdding();
        if (!_thread.Join(StopBudget))
        {
            _log.Warn(Src, "moonlightProgramStopTimeout");
        }
    }

    private void Enqueue(System.Action work)
    {
        try
        {
            _queue.Add(work);
        }
        catch (InvalidOperationException)
        {
            // The port is closing with the app: no answer is needed.
        }
    }

    private void Run()
    {
        foreach (var work in _queue.GetConsumingEnumerable())
        {
            try
            {
                work();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Warn(_log, "moonlightProgramPortFailed", ex);
            }
        }
    }

    // The first candidate of the order that is Moonlight wins; one that fails to read is left out.
    private static MoonlightProgramRead Search(IMoonlightFiles files, string? configured, string defaultExe, ILog log, long cmdId, string? chosen)
    {
        IReadOnlyList<string> apps = [];
        try
        {
            apps = files.AppsCandidates();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Warn(log, "moonlightAppsReadFailed", ex);
        }

        foreach (var candidate in MoonlightProgramRules.Candidates(chosen, configured, apps, defaultExe))
        {
            if (ReadFile(files, log, candidate.Path) is { } file && MoonlightProgramRules.IsMoonlight(file.ProductName))
            {
                return new MoonlightProgramRead(cmdId, MoonlightProgramRules.StateOf(file.Version), MoonlightProgramRules.Text(file.Version), candidate.Source)
                {
                    Exe = candidate.Path,
                };
            }
        }

        return new MoonlightProgramRead(cmdId, MoonlightProgramState.Missing, null, null);
    }

    private static MoonlightFile? ReadFile(IMoonlightFiles files, ILog log, string path)
    {
        try
        {
            return files.Read(path);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Warn(log, "moonlightFileReadFailed", ex);
            return null;
        }
    }

    // Only the type of the error: its message can name the path.
    private static void Warn(ILog log, string message, Exception error) =>
        log.Warn(Src, message, new Dictionary<string, object?> { ["error"] = error.GetType().Name });
}
