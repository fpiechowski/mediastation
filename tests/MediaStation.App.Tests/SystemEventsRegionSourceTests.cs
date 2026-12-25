using System.Reflection;
using System.Runtime.InteropServices;
using MediaStation.App.Platform.System;
using MediaStation.Core.Contracts;
using MediaStation.Core.Tests;
using Microsoft.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// E01-REQ-13 (ticket 1.8): the signal of a change of the regional settings over the real <c>SystemEvents</c>. The system message goes through the
/// internal dispatcher of <c>SystemEvents</c>, the path its hidden window takes after <c>WM_SETTINGCHANGE</c>; no window opens and no setting changes.
/// </summary>
public class SystemEventsRegionSourceTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private const int WmSettingChange = 0x001A;

    [Fact]
    public void A_started_source_gives_the_format_on_a_change_of_the_region_only_and_stops_after_Dispose()
    {
        EnsureSystemEventsInitialized();
        var log = new RecordingLog();
        var formats = new List<ClockFormat>();
        using var raised = new SemaphoreSlim(0);
        var source = new SystemEventsRegionSource(log, format =>
        {
            formats.Add(format);
            raised.Release();
        }, () => ClockFormat.H12);

        RaiseSettingChange("intl");
        Assert.False(raised.Wait(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken), "a source that was not started raises nothing");

        source.Start();
        source.Start();
        RaiseSettingChange("Policy");
        Assert.False(raised.Wait(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken), "another category raises nothing");
        RaiseSettingChange("intl");
        Assert.True(raised.Wait(Wait, TestContext.Current.CancellationToken), "a change of the region raises the format");
        Assert.False(raised.Wait(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken), "a second Start does not subscribe twice");

        source.Dispose();
        source.Dispose();
        RaiseSettingChange("intl");
        Assert.False(raised.Wait(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken), "a disposed source raises nothing");
        Assert.Equal([ClockFormat.H12], formats);
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void A_handler_that_throws_is_logged_and_does_not_reach_the_thread_of_SystemEvents()
    {
        EnsureSystemEventsInitialized();
        var log = new RecordingLog();
        using var source = new SystemEventsRegionSource(log, _ => throw new InvalidOperationException("boom"), () => ClockFormat.H24);
        source.Start();

        RaiseSettingChange("intl");
        var deadline = DateTime.UtcNow + Wait;
        while (log.Entries.Count == 0 && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(20);
        }

        var entry = Assert.Single(log.Entries);
        Assert.Equal("regionChangeHandlerFailed", entry.Msg);
        Assert.Equal(nameof(InvalidOperationException), entry.Data!["error"]);
    }

    private static void EnsureSystemEventsInitialized()
    {
        void Noop(object sender, UserPreferenceChangedEventArgs e)
        {
        }

        SystemEvents.UserPreferenceChanged += Noop;
        SystemEvents.UserPreferenceChanged -= Noop;
    }

    private static void RaiseSettingChange(string section)
    {
        const BindingFlags nonPublic = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var instance = typeof(SystemEvents).GetField("s_systemEvents", nonPublic)?.GetValue(null);
        var method = typeof(SystemEvents).GetMethod("OnUserPreferenceChanged", nonPublic, [typeof(int), typeof(IntPtr), typeof(IntPtr)]);
        Assert.NotNull(instance);
        Assert.NotNull(method);
        var text = Marshal.StringToHGlobalUni(section);
        try
        {
            method.Invoke(instance, [WmSettingChange, IntPtr.Zero, text]);
        }
        finally
        {
            Marshal.FreeHGlobal(text);
        }
    }
}
