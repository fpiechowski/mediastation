using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Ports;
using Microsoft.Extensions.Time.Testing;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Tests;

/// <summary>
/// The mouse hook of the hub bound to its foreground probe (DW-244, ticket 11.15): <c>InputHub.DeliverMouseHook</c> is what the hook callback does after it read the
/// structure, so it runs here without a hook. The probe the hub is built with is the probe of the pointer: over a foreign window the clip is released and not measured,
/// over a managed one the window is measured (a handle no window has makes that measurement fail, which is the one <c>clipCursor</c> entry).
/// </summary>
[Collection("ForegroundHarness")]
[Trait("Category", "Desktop")]
public class InputHubPointerProbeTests
{
    /// <summary>A handle no window of a session has: <c>GetWindowRect</c> fails on it.</summary>
    private const long FalseHandle = 0x7FFFFFF1;

    private sealed class Probe(bool managed) : IForegroundProbe
    {
        public int Calls { get; private set; }

        public bool IsManaged()
        {
            Calls++;
            return managed;
        }
    }

    private sealed class Errors : IInputHubErrorSink
    {
        public List<InputHubError> Reports { get; } = [];

        public void Report(InputHubError error) => Reports.Add(error);
    }

    private sealed class Rig : IDisposable
    {
        public Rig(IForegroundProbe? probe, long clipHwnd = FalseHandle)
        {
            var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
            Routing.Apply(new SetInputRouting(1, InputMode.Osk, null, PointerPolicy.Allowed, 1, clipHwnd));
            Hub = new InputHub(
                new InputPolicy(new InputConfig([], []), time, Routing),
                new ActionQueue(),
                Errors,
                time,
                Routing,
                registrationTraceLog: null,
                foreground: probe);
        }

        public InputHubPointerProbeTests.Errors Errors { get; } = new();

        public InputRoutingState Routing { get; } = new();

        public InputHub Hub { get; }

        public bool Move(int x = 50, int y = 50)
        {
            var data = new MSLLHOOKSTRUCT { pt = new() { X = x, Y = y }, time = 1000 };
            return Hub.DeliverMouseHook(PInvoke.WM_MOUSEMOVE, in data);
        }

        public bool Click(uint message, int x, int y)
        {
            var data = new MSLLHOOKSTRUCT { pt = new() { X = x, Y = y }, time = 1000 };
            return Hub.DeliverMouseHook(message, in data);
        }

        public void Dispose() => Hub.Dispose();
    }

    [Fact]
    public void With_a_foreign_window_on_top_a_mouse_move_does_not_measure_the_window_and_writes_no_clip_entry()
    {
        var probe = new Probe(managed: false);
        using var rig = new Rig(probe);

        Assert.False(rig.Move());
        Assert.False(rig.Move(60, 60));

        Assert.True(probe.Calls >= 2);
        Assert.Empty(rig.Errors.Reports);
    }

    [Fact]
    public void With_a_managed_window_on_top_a_mouse_move_measures_the_window_and_the_failed_measurement_is_one_clip_entry()
    {
        var probe = new Probe(managed: true);
        using var rig = new Rig(probe);

        Assert.False(rig.Move());
        Assert.False(rig.Move(60, 60));

        // The failure is reported once per transition into failure, not on every mouse event.
        var error = Assert.Single(rig.Errors.Reports);
        Assert.Equal(InputHubOperations.ClipCursor, error.Operation);
        Assert.Null(error.Released);
        Assert.True(probe.Calls >= 2);
    }

    [Fact]
    public void A_hub_without_a_probe_treats_the_window_as_always_ours_like_the_calibration_does()
    {
        using var rig = new Rig(probe: null);

        rig.Move();

        Assert.Equal(InputHubOperations.ClipCursor, Assert.Single(rig.Errors.Reports).Operation);
    }

    [Fact]
    public void A_message_outside_the_hook_set_is_passed_without_a_decision_and_without_touching_the_clip()
    {
        var probe = new Probe(managed: true);
        using var rig = new Rig(probe);
        var data = new MSLLHOOKSTRUCT { pt = new() { X = 50, Y = 50 }, time = 1000 };

        // WM_NCMOUSEMOVE is not one of the messages of the hook's set.
        Assert.False(rig.Hub.DeliverMouseHook(0x00A0, in data));

        Assert.Equal(0, probe.Calls);
        Assert.Empty(rig.Errors.Reports);
    }

    [Fact]
    public void A_press_outside_the_keyboard_window_is_swallowed_with_its_release_by_the_click_gate_of_the_hub()
    {
        // The decision half of the hook: the hub hands the policy the click gate (ClickClip), not the clip, which has not engaged because the cursor is outside the window
        // (ticket 8.23). A small real window stands for the keyboard window; the events are far from it, so no ClipCursor call is ever made.
        StaThread.Run(() =>
        {
            var window = new System.Windows.Window
            {
                Left = 300,
                Top = 300,
                Width = 80,
                Height = 80,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStyle = System.Windows.WindowStyle.None,
            };
            try
            {
                var handle = new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle();
                window.Show();
                using var rig = new Rig(new Probe(managed: true), handle);

                Assert.True(rig.Click(PInvoke.WM_LBUTTONDOWN, 5, 5));
                Assert.True(rig.Click(PInvoke.WM_LBUTTONUP, 5, 5));

                // The release of a swallowed press is swallowed once; a second one is the release of nothing and passes.
                Assert.False(rig.Click(PInvoke.WM_LBUTTONUP, 5, 5));
                Assert.Empty(rig.Errors.Reports);
            }
            finally
            {
                window.Close();
            }
        });
    }
}