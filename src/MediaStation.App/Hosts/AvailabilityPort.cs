using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts;

/// <summary>
/// The port of the availability check (AD-31, E02-REQ-19) with one queue and one thread, so a slow drive never stops the Orchestrator loop. One check reads
/// the <c>native</c> entries of the last registry (the <c>exe</c> file, or the AUMID of a program of the Store) and Edge and posts <see cref="AvailabilityRead"/>. While a check waits in the queue, a next one is left out:
/// the waiting one reads the newest state anyway. No exception leaves the port (AD-4); a check that throws posts nothing.
/// </summary>
internal sealed class AvailabilityPort : IAvailabilityPort, IDisposable
{
    public const string Src = "host";

    // Short: the check only reads, and nobody needs its answer at the exit.
    private static readonly TimeSpan StopBudget = TimeSpan.FromMilliseconds(500);

    private readonly Func<string?> _findEdge;
    private readonly Func<string, string?> _findExe;
    private readonly Func<string, bool> _isStoreAppMissing;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly ILog _log;
    private readonly BlockingCollection<CheckAvailability> _queue = [];
    private readonly Thread _thread;
    private volatile IReadOnlyList<NativeApp> _apps = [];
    private int _waiting;

    /// <param name="findEdge">The path of Microsoft Edge, or <c>null</c> when it is not installed.</param>
    /// <param name="findExe">The file that the <c>exe</c> of a <c>native</c> entry names, or <c>null</c> when there is none.</param>
    /// <param name="isStoreAppMissing">Whether Windows does not know the AUMID of a program of the Store.</param>
    public AvailabilityPort(Func<string?> findEdge, Func<string, string?> findExe, Action<IOrchestratorMessage> post, ILog log, Func<string, bool> isStoreAppMissing)
    {
        ArgumentNullException.ThrowIfNull(findEdge);
        ArgumentNullException.ThrowIfNull(findExe);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(isStoreAppMissing);

        _findEdge = findEdge;
        _findExe = findExe;
        _isStoreAppMissing = isStoreAppMissing;
        _post = post;
        _log = log;
        _thread = new Thread(Run) { IsBackground = true, Name = "availability" };
        _thread.Start();
    }

    public void SetRegistry(SetAppRegistry command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _apps = [.. command.Entries.OfType<NativeApp>()];
    }

    public void Check(CheckAvailability command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (Interlocked.Exchange(ref _waiting, 1) == 1)
        {
            return;
        }

        try
        {
            _queue.Add(command);
        }
        catch (InvalidOperationException)
        {
            // The port is closing with the app: no answer is needed.
        }
    }

    /// <summary>Ends the queue and waits, with a time limit, for the running check: a drive that does not answer does not hold the exit.</summary>
    public void Dispose()
    {
        if (_queue.IsAddingCompleted)
        {
            return;
        }

        _queue.CompleteAdding();
        if (!_thread.Join(StopBudget))
        {
            _log.Warn(Src, "availabilityStopTimeout");
        }
    }

    private void Run()
    {
        foreach (var command in _queue.GetConsumingEnumerable())
        {
            // Cleared before the read: a change from now on asks again.
            Interlocked.Exchange(ref _waiting, 0);
            try
            {
                var edgeMissing = _findEdge() is null;
                var missing = _apps
                    .Where(app => app is StoreApp store ? _isStoreAppMissing(store.Aumid) : _findExe(app.Exe) is null)
                    .Select(app => app.Id)
                    .ToList();
                _post(new AvailabilityRead(command.CmdId, edgeMissing, missing));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _log.Warn(Src, "availabilityCheckFailed", error: ex);
            }
        }
    }
}
