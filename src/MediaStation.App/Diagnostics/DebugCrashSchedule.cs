using System;
using System.Collections.Generic;
using System.Threading;
using MediaStation.Core.Diagnostics;
using MediaStation.Core.Logging;

namespace MediaStation.App.Diagnostics;

/// <summary>The exception the <c>MEDIASTATION_DEBUG_CRASH</c> switch throws; nothing else throws it.</summary>
internal sealed class DebugCrashException(string message) : Exception(message);

/// <summary>
/// A crash on demand for a live check (AD-5): after the time from <see cref="DebugCrash"/> it throws <see cref="DebugCrashException"/> on the dispatcher or on a new
/// background thread, so it ends the process as an unhandled exception does. The environment variable is the only way to this code. No WPF and no Win32, so tests link this file.
/// </summary>
internal static class DebugCrashSchedule
{
    /// <summary>The source of the entry, the same as the other entries of App.</summary>
    internal const string Src = "app";

    // The timer lives for the whole process: a collected timer would never fire.
    private static Timer? _timer;

    /// <summary>
    /// Logs <c>warn debugCrashScheduled {mode, delayMs}</c> and plans one crash. <paramref name="post"/> sends the exception to the UI thread;
    /// <paramref name="throwOnThread"/> throws it on a new background thread (a real thread by default), and tests substitute their own.
    /// </summary>
    internal static void Schedule(
        DebugCrashRequest request,
        ILog log,
        Action<global::System.Action> post,
        Action<global::System.Action>? throwOnThread = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(post);

        log.Warn(Src, "debugCrashScheduled", new Dictionary<string, object?>
        {
            ["mode"] = request.Mode.ToString().ToLowerInvariant(),
            ["delayMs"] = (long)request.Delay.TotalMilliseconds,
        });

        var thread = throwOnThread ?? StartThread;
        _timer = new Timer(
            _ =>
            {
                if (request.Mode == DebugCrashMode.Dispatcher)
                {
                    post(() => throw new DebugCrashException("MEDIASTATION_DEBUG_CRASH: dispatcher"));
                }
                else
                {
                    thread(() => throw new DebugCrashException("MEDIASTATION_DEBUG_CRASH: thread"));
                }
            },
            state: null,
            dueTime: request.Delay,
            period: Timeout.InfiniteTimeSpan);
    }

    private static void StartThread(global::System.Action body) => new Thread(() => body()) { IsBackground = true, Name = "debug-crash" }.Start();
}
