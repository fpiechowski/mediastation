using System;
using System.Collections.Generic;
using MediaStation.Core.Logging;
using Microsoft.Win32;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// The real <see cref="IDisplayChangeSource"/> (DW-40): <c>SystemEvents.DisplaySettingsChanged</c>, which the system raises on its own thread after the screen
/// settings changed. The only place that names <c>SystemEvents</c> for the screen. The handler only raises <see cref="Changed"/> and swallows what a subscriber
/// throws, so the thread of <c>SystemEvents</c> is never lost (AD-4).
/// </summary>
internal sealed class SystemEventsDisplayChangeSource(ILog log) : IDisplayChangeSource
{
    /// <summary>Source of the entries.</summary>
    public const string Src = "window";

    private bool _started;
    private volatile bool _disposed;

    /// <inheritdoc />
    public event global::System.Action? Changed;

    /// <inheritdoc />
    public void Start()
    {
        if (_started || _disposed)
        {
            return;
        }

        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        _started = true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        if (_started)
        {
            _started = false;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            Changed?.Invoke();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Warn(Src, "displayChangeHandlerFailed", new Dictionary<string, object?> { ["error"] = ex.GetType().Name });
        }
    }
}
