using System;
using System.Collections.Generic;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using Microsoft.Win32;

namespace MediaStation.App.Platform.System;

/// <summary>
/// The signal of a change of the regional settings of Windows (E01-REQ-13): <c>SystemEvents.UserPreferenceChanged</c> of the category <c>Locale</c>,
/// which comes on the thread of the subscriber when it has a synchronization context (the UI thread). Each signal gives the hour format as it is now;
/// the Orchestrator ignores the same format. The handler swallows what it throws, so that no exception reaches that thread (AD-4).
/// </summary>
internal sealed class SystemEventsRegionSource(ILog log, Action<ClockFormat> changed, Func<ClockFormat>? read = null) : IDisposable
{
    private readonly Func<ClockFormat> _read = read ?? WindowsClockFormat.Reread;
    private bool _started;
    private volatile bool _disposed;

    /// <summary>Begins to report. Throws when the system source cannot be set up; the caller logs it and goes on.</summary>
    public void Start()
    {
        if (_started || _disposed)
        {
            return;
        }

        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        _started = true;
    }

    public void Dispose()
    {
        _disposed = true;
        if (_started)
        {
            _started = false;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (_disposed || e.Category != UserPreferenceCategory.Locale)
        {
            return;
        }

        try
        {
            changed(_read());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Warn(AutostartPort.Src, "regionChangeHandlerFailed", new Dictionary<string, object?> { ["error"] = ex.GetType().Name });
        }
    }
}
