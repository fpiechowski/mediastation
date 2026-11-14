using MediaStation.App.Platform.Input;
using Windows.Win32;
using Windows.Win32.UI.HiDpi;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 8.6 (AD-8, "Przestrzeń współrzędnych"): <see cref="PerMonitorDpiScope"/> puts the calling thread in
/// <c>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2</c> for its length and puts the previous context back. A fresh thread is used, so the context of the
/// test host is never touched.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.15063.0")]
public class PerMonitorDpiScopeTests
{
    private const nint SystemAware = -2;

    private const nint PerMonitorAwareV2 = -4;

    private static bool IsContext(nint expected) =>
        PInvoke.AreDpiAwarenessContextsEqual(PInvoke.GetThreadDpiAwarenessContext(), new DPI_AWARENESS_CONTEXT(expected));

    [Fact]
    public void Enter_puts_the_thread_in_per_monitor_v2_and_dispose_puts_the_previous_context_back()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
        {
            // No per-monitor v2 before Windows 10 1703: the scope is then a no-op, which the gate in Enter() promises.
            return;
        }

        StaThread.Run(() =>
        {
            var original = PInvoke.SetThreadDpiAwarenessContext(new DPI_AWARENESS_CONTEXT(SystemAware));
            try
            {
                Assert.True(IsContext(SystemAware));
                Assert.False(IsContext(PerMonitorAwareV2));

                var scope = PerMonitorDpiScope.Enter();
                try
                {
                    Assert.True(IsContext(PerMonitorAwareV2));
                }
                finally
                {
                    scope.Dispose();
                }

                Assert.True(IsContext(SystemAware));
                Assert.False(IsContext(PerMonitorAwareV2));
            }
            finally
            {
                PInvoke.SetThreadDpiAwarenessContext(original);
            }
        });
    }

    [Fact]
    public void Scopes_nest_and_each_one_restores_the_context_it_found()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
        {
            return;
        }

        StaThread.Run(() =>
        {
            var original = PInvoke.SetThreadDpiAwarenessContext(new DPI_AWARENESS_CONTEXT(SystemAware));
            try
            {
                var outer = PerMonitorDpiScope.Enter();
                var inner = PerMonitorDpiScope.Enter();
                inner.Dispose();
                Assert.True(IsContext(PerMonitorAwareV2));
                outer.Dispose();
                Assert.True(IsContext(SystemAware));
            }
            finally
            {
                PInvoke.SetThreadDpiAwarenessContext(original);
            }
        });
    }
}
