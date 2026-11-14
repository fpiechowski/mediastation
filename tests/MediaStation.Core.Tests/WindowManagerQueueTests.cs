using MediaStation.App.Platform.Window;
using MediaStation.Core.Contracts;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.8 (AD-15, DW-231): window commands and keyboard visibility requests share one FIFO, so the <c>window-manager</c> thread executes them in the order
/// they were queued. The real port (<c>Win32WindowManagerPort</c>) drains this queue; here it runs without a window.
/// </summary>
public class WindowManagerQueueTests
{
    private static OskVisibilityRequest Osk(bool show, long showId) => new(show, 0x7777, showId, 0);

    private static List<string> Drain(WindowManagerQueue queue)
    {
        var executed = new List<string>();
        queue.Drain(
            command => executed.Add("window:" + command.GetType().Name),
            request => executed.Add($"osk:{(request.Show ? "show" : "hide")}:{request.ShowId}"));
        return executed;
    }

    [Fact]
    public void A_hide_queued_before_a_window_command_runs_before_it_and_not_after_it()
    {
        var queue = new WindowManagerQueue();
        queue.Enqueue(Osk(show: false, 1));
        queue.Enqueue(new ShowShell(2));

        Assert.Equal(["osk:hide:1", "window:ShowShell"], Drain(queue));
    }

    [Fact]
    public void Commands_and_requests_of_both_kinds_run_in_the_order_they_were_queued()
    {
        var queue = new WindowManagerQueue();
        queue.Enqueue(new ShowShell(1));
        queue.Enqueue(Osk(show: true, 2));
        queue.Enqueue(new MinimizeWindow(2, 0x10));
        queue.Enqueue(Osk(show: false, 2));
        queue.Enqueue(new ShowShell(3));

        Assert.Equal(["window:ShowShell", "osk:show:2", "window:MinimizeWindow", "osk:hide:2", "window:ShowShell"], Drain(queue));
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void Count_by_kind_tells_window_commands_from_keyboard_requests_for_the_shutdown_entry()
    {
        var queue = new WindowManagerQueue();
        queue.Enqueue(new ShowShell(1));
        queue.Enqueue(Osk(show: true, 2));
        queue.Enqueue(Osk(show: false, 2));
        queue.Enqueue(new MinimizeWindow(3, 0x10));
        queue.Enqueue(new ShowShell(4));

        Assert.Equal((3, 2), queue.CountByKind());
        Assert.Equal(5, queue.Count);
    }

    [Fact]
    public void Work_queued_while_draining_is_taken_by_the_same_drain_in_order()
    {
        var queue = new WindowManagerQueue();
        queue.Enqueue(new ShowShell(1));
        var executed = new List<string>();

        queue.Drain(
            command =>
            {
                executed.Add("window:" + command.GetType().Name);
                queue.Enqueue(Osk(show: false, 5));
            },
            request => executed.Add($"osk:{request.ShowId}"));

        Assert.Equal(["window:ShowShell", "osk:5"], executed);
    }

    [Fact]
    public void Failing_the_queue_hands_every_item_of_both_kinds_to_its_callback_and_a_callback_that_throws_costs_only_its_item()
    {
        var queue = new WindowManagerQueue();
        queue.Enqueue(new ShowShell(1));
        queue.Enqueue(Osk(show: true, 2));
        queue.Enqueue(Osk(show: false, 3));
        queue.Enqueue(new ShowShell(4));
        var failed = new List<string>();
        var errors = new List<Exception>();

        queue.Fail(
            command => failed.Add("window:" + command.CmdId),
            request =>
            {
                failed.Add($"osk:{request.ShowId}");
                if (request.ShowId == 2)
                {
                    throw new InvalidOperationException("boom");
                }
            },
            errors.Add);

        Assert.Equal(["window:1", "osk:2", "osk:3", "window:4"], failed);
        Assert.Single(errors);
        Assert.Equal(0, queue.Count);
    }
}
