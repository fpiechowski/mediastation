using System.Reflection;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Tests;
using Microsoft.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// DW-40 (ticket 14.7): the real adapter of the screen change over the real <c>SystemEvents</c>. The decisions are in <c>DisplayChangeReporterTests</c> (fake source);
/// here only the plumbing: <c>Start</c> subscribes to <c>DisplaySettingsChanged</c>, a signal raises <c>Changed</c>, a subscriber that throws is swallowed, and
/// <c>Dispose</c> unsubscribes. The system signal goes through the internal dispatcher of <c>SystemEvents</c>, the path its hidden window takes after
/// <c>WM_DISPLAYCHANGE</c>; no real window opens and the screen is not touched.
/// </summary>
public class SystemEventsDisplayChangeSourceTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    [Fact]
    public void A_started_source_raises_Changed_for_the_system_signal_and_stops_after_Dispose()
    {
        EnsureSystemEventsInitialized();
        var log = new RecordingLog();
        var source = new SystemEventsDisplayChangeSource(log);
        using var raised = new SemaphoreSlim(0);
        source.Changed += () => raised.Release();

        RaiseDisplaySettingsChanged();
        Assert.False(raised.Wait(TimeSpan.FromMilliseconds(300)), "a source that was not started raises nothing");

        source.Start();
        source.Start();
        RaiseDisplaySettingsChanged();
        Assert.True(raised.Wait(Wait), "the started source raises Changed");
        Assert.False(raised.Wait(TimeSpan.FromMilliseconds(300)), "a second Start does not subscribe twice");

        source.Dispose();
        source.Dispose();
        RaiseDisplaySettingsChanged();
        Assert.False(raised.Wait(TimeSpan.FromMilliseconds(500)), "a disposed source raises nothing");
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void A_subscriber_that_throws_is_logged_and_does_not_reach_the_thread_of_SystemEvents()
    {
        EnsureSystemEventsInitialized();
        var log = new RecordingLog();
        using var source = new SystemEventsDisplayChangeSource(log);
        using var second = new SemaphoreSlim(0);
        source.Changed += () => throw new InvalidOperationException("boom");
        source.Start();

        RaiseDisplaySettingsChanged();
        var deadline = DateTime.UtcNow + Wait;
        while (log.Entries.Count == 0 && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(20);
        }

        var entry = Assert.Single(log.Entries);
        Assert.Equal("displayChangeHandlerFailed", entry.Msg);
        Assert.Equal(nameof(InvalidOperationException), entry.Data!["error"]);
    }

    /// <summary>Starts the thread of <c>SystemEvents</c> before the first subscription, as the power harness does: the first one waits for it.</summary>
    private static void EnsureSystemEventsInitialized()
    {
        void Noop(object? sender, EventArgs e)
        {
        }

        SystemEvents.DisplaySettingsChanged += Noop;
        SystemEvents.DisplaySettingsChanged -= Noop;
    }

    private static void RaiseDisplaySettingsChanged()
    {
        const BindingFlags nonPublic = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var instance = typeof(SystemEvents).GetField("s_systemEvents", nonPublic)?.GetValue(null);
        var method = typeof(SystemEvents).GetMethod("OnDisplaySettingsChanged", nonPublic, Type.EmptyTypes);
        Assert.NotNull(instance);
        Assert.NotNull(method);
        method.Invoke(instance, null);
    }
}
