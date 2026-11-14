using MediaStation.App.Platform.Input;
using MediaStation.Core.Config;
using MediaStation.Core.Input;

namespace MediaStation.Core.Tests;

/// <summary>
/// The XInput seam of <see cref="GamepadPoller"/> (DW-224): the read is a delegate of <c>(Result, Buttons)</c>, so the transitions into failure, the reset
/// after a success or <c>ERROR_DEVICE_NOT_CONNECTED</c> (1167) and the one unavailable snapshot run without a pad.
/// </summary>
public class GamepadPollerTests
{
    private const uint Success = 0;
    private const uint NotConnected = 1167;
    private const uint SomeFailure = 31;

    private sealed class Rig
    {
        public Rig()
        {
            Poller = new GamepadPoller(
                (operation, code) => Reports.Add((operation, code)),
                (_, buttons, available) => Snapshots.Add((buttons.ToArray(), available)),
                () =>
                {
                    Reads++;
                    if (Throw)
                    {
                        throw new InvalidOperationException("xinput");
                    }

                    return Next;
                });
        }

        public GamepadPoller Poller { get; }

        public (uint Result, ushort Buttons) Next { get; set; } = (NotConnected, 0);

        public bool Throw { get; set; }

        public int Reads { get; private set; }

        public List<(string Operation, int? Code)> Reports { get; } = [];

        public List<(GamepadButton[] Buttons, bool Available)> Snapshots { get; } = [];
    }

    [Fact]
    public void A_failure_other_than_no_device_is_reported_once_per_transition_and_never_per_poll()
    {
        var rig = new Rig { Next = (SomeFailure, 0) };

        rig.Poller.PollGamepad();
        rig.Poller.PollGamepad();
        rig.Poller.PollGamepad();

        Assert.Equal(3, rig.Reads);
        Assert.Equal([(InputHubOperations.Gamepad, (int?)SomeFailure)], rig.Reports);
    }

    [Fact]
    public void A_success_resets_the_failure_so_the_next_failure_is_a_new_transition_and_is_reported_again()
    {
        var rig = new Rig { Next = (SomeFailure, 0) };
        rig.Poller.PollGamepad();

        rig.Next = (Success, 0x1000);
        rig.Poller.PollGamepad();
        rig.Next = (SomeFailure, 0);
        rig.Poller.PollGamepad();

        Assert.Equal(2, rig.Reports.Count);
    }

    [Fact]
    public void Device_not_connected_is_no_failure_and_it_resets_the_failure_state()
    {
        var rig = new Rig { Next = (NotConnected, 0) };
        rig.Poller.PollGamepad();
        Assert.Empty(rig.Reports);

        rig.Next = (SomeFailure, 0);
        rig.Poller.PollGamepad();
        rig.Next = (NotConnected, 0);
        rig.Poller.PollGamepad();
        rig.Next = (SomeFailure, 0);
        rig.Poller.PollGamepad();

        Assert.Equal(2, rig.Reports.Count);
    }

    [Fact]
    public void A_pad_that_goes_away_gives_one_unavailable_snapshot_and_nothing_while_it_stays_away()
    {
        var rig = new Rig { Next = (Success, 0x0001 | 0x1000) };
        rig.Poller.PollGamepad();

        rig.Next = (NotConnected, 0);
        rig.Poller.PollGamepad();
        rig.Poller.PollGamepad();
        rig.Next = (SomeFailure, 0);
        rig.Poller.PollGamepad();

        Assert.Equal(2, rig.Snapshots.Count);
        Assert.Equal([GamepadButton.DpadUp, GamepadButton.A], rig.Snapshots[0].Buttons);
        Assert.True(rig.Snapshots[0].Available);
        Assert.Empty(rig.Snapshots[1].Buttons);
        Assert.False(rig.Snapshots[1].Available);
    }

    [Fact]
    public void An_unchanged_state_is_not_delivered_again_and_a_pad_that_was_never_there_delivers_nothing()
    {
        var rig = new Rig();
        rig.Poller.PollGamepad();
        Assert.Empty(rig.Snapshots);

        rig.Next = (Success, 0x0100);
        rig.Poller.PollGamepad();
        rig.Poller.PollGamepad();

        var snapshot = Assert.Single(rig.Snapshots);
        Assert.Equal([GamepadButton.LeftShoulder], snapshot.Buttons);
    }

    [Fact]
    public void A_throwing_read_is_reported_like_today_once_and_marks_the_pad_unavailable()
    {
        var rig = new Rig { Next = (Success, 0x0010) };
        rig.Poller.PollGamepad();

        rig.Throw = true;
        rig.Poller.PollGamepad();
        rig.Poller.PollGamepad();

        Assert.Equal([(InputHubOperations.Gamepad, (int?)null)], rig.Reports);
        Assert.Equal(2, rig.Snapshots.Count);
        Assert.False(rig.Snapshots[1].Available);
    }
}
