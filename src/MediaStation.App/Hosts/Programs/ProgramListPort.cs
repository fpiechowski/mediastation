using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts.Programs;

/// <summary>
/// The port of the program list (AD-31, E02-REQ-15) with one queue and one STA thread, so the read of the Start menu and of the icons never stops the
/// Orchestrator loop. Each <see cref="ReadPrograms"/> gets one <see cref="ProgramsRead"/>, with an empty list after a failed read. The log has only the
/// number of programs and the time; a failure has only the type of the exception, because its text can hold a path.
/// </summary>
internal sealed class ProgramListPort : IProgramListPort, IDisposable
{
    public const string Src = "host";

    // Short: nobody needs the answer at the exit.
    private static readonly TimeSpan StopBudget = TimeSpan.FromMilliseconds(500);

    private readonly Func<IReadOnlyList<RawProgram>> _read;
    private readonly Func<string, bool> _isFile;
    private readonly string _imagesDir;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private readonly TimeProvider _time;
    private readonly BlockingCollection<ReadPrograms> _queue = [];
    private readonly Thread _thread;

    /// <param name="read">The items of the Start menu; it runs on the thread of the port.</param>
    /// <param name="isFile">Whether the path is a file.</param>
    /// <param name="imagesDir">The folder of the icons.</param>
    public ProgramListPort(
        Func<IReadOnlyList<RawProgram>> read,
        Func<string, bool> isFile,
        string imagesDir,
        Action<IOrchestratorMessage> post,
        ILog log,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(isFile);
        ArgumentNullException.ThrowIfNull(imagesDir);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);

        _read = read;
        _isFile = isFile;
        _imagesDir = imagesDir;
        _post = post;
        _log = log;
        _time = time ?? TimeProvider.System;
        _thread = new Thread(Run) { IsBackground = true, Name = "programList" };
        _thread.TrySetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    public void Read(ReadPrograms command)
    {
        ArgumentNullException.ThrowIfNull(command);
        try
        {
            _queue.Add(command);
        }
        catch (InvalidOperationException)
        {
            // The port is closing with the app: no answer is needed.
        }
    }

    /// <summary>Ends the queue and waits, with a time limit, for the running read.</summary>
    public void Dispose()
    {
        if (_queue.IsAddingCompleted)
        {
            return;
        }

        _queue.CompleteAdding();
        if (!_thread.Join(StopBudget))
        {
            _log.Warn(Src, "programListStopTimeout");
        }
    }

    private void Run()
    {
        foreach (var command in _queue.GetConsumingEnumerable())
        {
            var started = _time.GetTimestamp();
            IReadOnlyList<ProgramEntry> programs = [];
            try
            {
                programs = [.. ProgramRules.Select(_read(), _isFile).Select(Entry)];
                _log.Info(Src, "programListRead", new Dictionary<string, object?>
                {
                    ["count"] = programs.Count,
                    ["ms"] = (long)_time.GetElapsedTime(started).TotalMilliseconds,
                });
            }
            catch (Exception ex)
            {
                // Also an OutOfMemoryException: .NET gives it for E_OUTOFMEMORY of the shell, and the request still needs its answer.
                _log.Warn(Src, "programListFailed", new Dictionary<string, object?> { ["exception"] = ex.GetType().Name });
            }

            _post(new ProgramsRead(command.CmdId) { Programs = programs });
        }
    }

    private ProgramEntry Entry(ListedProgram program) =>
        new(program.Key, program.Name, program.Exe, program.Args, Icon(program)) { Aumid = program.Aumid };

    // An item without a picture stays in the list; the Shell shows a symbol for it.
    private string? Icon(ListedProgram program)
    {
        byte[]? png;
        try
        {
            png = program.ReadIcon();
        }
        catch (Exception)
        {
            // Also an OutOfMemoryException: the shell and WPF give it for one picture that they cannot make.
            return null;
        }

        return png is null ? null : ProgramImages.Save(_imagesDir, png);
    }
}
