using System;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// The signal that the screen changed (a TV turned off or on, another resolution; DW-40), behind an interface so tests raise it without Windows. The real source
/// is <c>SystemEventsDisplayChangeSource</c>. <see cref="Changed"/> may be raised on any thread, so a subscriber hands the work to the window's thread itself.
/// </summary>
internal interface IDisplayChangeSource : IDisposable
{
    /// <summary>The screen settings changed. A turn of the TV usually raises it more than once.</summary>
    event global::System.Action? Changed;

    /// <summary>Begins to raise <see cref="Changed"/>. Throws when the system source cannot be set up; the caller logs it and goes on.</summary>
    void Start();
}
