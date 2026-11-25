using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using MediaStation.Core.Logging;

namespace MediaStation.App.Platform.Audio;

/// <summary>
/// The last chance before an unhandled exception ends the process (AD-5): unmute what the AudioRouter muted, so a crash does not leave
/// <c>msedge.exe</c> or <c>Moonlight.exe</c> muted in Windows. There is no guarantee: the unmuting runs on a background thread and the caller waits at most
/// <see cref="Budget"/>, so a hung audio service never delays the end of the process longer. Runs once per process.
/// </summary>
internal sealed class LastChanceUnmute
{
    /// <summary>Source of the entry, the same as the AudioRouter's.</summary>
    internal const string Src = AudioRouterEngine.Src;

    /// <summary>How long a crash waits for the unmuting (the budget of AD-5).</summary>
    public static readonly TimeSpan Budget = TimeSpan.FromMilliseconds(500);

    private readonly Func<bool> _unmuteAll;
    private readonly ILog _log;
    private int _ran;

    /// <param name="unmuteAll">Unmutes everything the router muted; <c>true</c> when nothing is left muted. May hang or throw.</param>
    public LastChanceUnmute(Func<bool> unmuteAll, ILog log)
    {
        ArgumentNullException.ThrowIfNull(unmuteAll);
        ArgumentNullException.ThrowIfNull(log);

        _unmuteAll = unmuteAll;
        _log = log;
    }

    /// <summary>
    /// Unmutes within <see cref="Budget"/> and writes <c>lastChanceUnmute {outcome: completed|timedOut|failed, elapsedMs}</c>. The second call does
    /// nothing and returns <c>null</c>. Never throws.
    /// </summary>
    public string? Run()
    {
        if (Interlocked.Exchange(ref _ran, 1) != 0)
        {
            return null;
        }

        var watch = Stopwatch.StartNew();
        var outcome = "failed";
        try
        {
            var result = "failed";
            var worker = new Thread(() =>
            {
                try
                {
                    result = _unmuteAll() ? "completed" : "failed";
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    result = "failed";
                }
            })
            {
                IsBackground = true,
                Name = "last-chance-unmute",
            };
            worker.Start();
            outcome = worker.Join(Budget) ? Volatile.Read(ref result) : "timedOut";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The thread could not even start: the crash goes on without the unmuting.
            _ = ex;
        }

        try
        {
            _log.Write(
                outcome == "completed" ? LogLevel.Info : LogLevel.Warn,
                Src,
                "lastChanceUnmute",
                new Dictionary<string, object?>
                {
                    ["outcome"] = outcome,
                    ["elapsedMs"] = watch.ElapsedMilliseconds,
                });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A log that fails while the process dies has nowhere to report to.
            _ = ex;
        }

        return outcome;
    }
}
