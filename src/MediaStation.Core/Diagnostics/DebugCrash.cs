using System;
using System.Globalization;

namespace MediaStation.Core.Diagnostics;

/// <summary>Where the <see cref="DebugCrash"/> switch raises its unhandled exception.</summary>
public enum DebugCrashMode
{
    /// <summary>On the UI thread through the <c>Dispatcher</c>: <c>DispatcherUnhandledException</c>.</summary>
    Dispatcher,

    /// <summary>On a new background thread: <c>AppDomain.UnhandledException</c> with <c>IsTerminating</c>.</summary>
    Thread,
}

/// <summary>The result of <see cref="DebugCrash.Parse"/>: the mode and the time until the crash.</summary>
public sealed record DebugCrashRequest(DebugCrashMode Mode, TimeSpan Delay);

/// <summary>
/// Parse of the <c>MEDIASTATION_DEBUG_CRASH</c> variable (AD-5, AD-14): a test switch that raises an unhandled exception after a delay, so that a live check can
/// verify the last-chance unmuting. A pure decision with no I/O and no exceptions. The value is <c>dispatcher:&lt;s&gt;</c> or <c>thread:&lt;s&gt;</c>, where <c>&lt;s&gt;</c>
/// is a positive number of seconds (invariant culture); anything else is ignored, so a typo in the environment breaks nothing, and without the variable nothing is
/// planned. Only a check sets the variable; neither the Task Scheduler nor the supervisor does.
/// </summary>
public static class DebugCrash
{
    /// <summary>The environment variable, read once at start, in the main mode only.</summary>
    public const string EnvVarName = "MEDIASTATION_DEBUG_CRASH";

    /// <summary>The mode and the delay, or <c>null</c> for an empty, unknown, non-positive, infinite or too large (over 24.86 days) value.</summary>
    public static DebugCrashRequest? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var separator = value.IndexOf(':', StringComparison.Ordinal);
        if (separator <= 0)
        {
            return null;
        }

        var name = value[..separator].Trim();
        DebugCrashMode? mode =
            name.Equals("dispatcher", StringComparison.OrdinalIgnoreCase) ? DebugCrashMode.Dispatcher
            : name.Equals("thread", StringComparison.OrdinalIgnoreCase) ? DebugCrashMode.Thread
            : null;
        if (mode is null
            || !double.TryParse(value[(separator + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            || !double.IsFinite(seconds)
            || seconds <= 0
            || seconds > int.MaxValue / 1000.0)
        {
            return null;
        }

        // A positive number of seconds that rounds to no time (1e-9) would crash at once, which the switch never means.
        var delay = TimeSpan.FromSeconds(seconds);
        return delay > TimeSpan.Zero ? new DebugCrashRequest(mode.Value, delay) : null;
    }
}
