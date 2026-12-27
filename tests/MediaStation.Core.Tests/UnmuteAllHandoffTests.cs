using System.Diagnostics;
using MediaStation.App.Platform.Audio;

namespace MediaStation.Core.Tests;

/// <summary>The handoff of the last chance between a dying process and the <c>audio-router</c> thread (AD-5): the answer, the timeout, and a thread that is gone.</summary>
public class UnmuteAllHandoffTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);

    private static Thread Serving(UnmuteAllHandoff handoff, Func<bool> unmuteAll, ManualResetEventSlim woken)
    {
        // The audio thread: sleeps until it is woken, then answers once.
        var thread = new Thread(() =>
        {
            woken.Wait(TestWait.HangGuard);
            handoff.Serve(unmuteAll);
        })
        { IsBackground = true };
        thread.Start();
        return thread;
    }

    [Fact]
    public void A_request_is_answered_by_the_thread_that_serves_it()
    {
        var handoff = new UnmuteAllHandoff();
        using var woken = new ManualResetEventSlim();
        var served = 0;
        var thread = Serving(handoff, () => { served++; return true; }, woken);

        var answer = handoff.Ask(Long, (System.Action)woken.Set);

        Assert.True(answer);
        thread.Join();
        Assert.Equal(1, served);
    }

    [Fact]
    public void An_unmuting_that_is_not_complete_answers_false()
    {
        var handoff = new UnmuteAllHandoff();
        using var woken = new ManualResetEventSlim();
        Serving(handoff, () => false, woken);

        Assert.False(handoff.Ask(Long, (System.Action)woken.Set));
    }

    [Fact]
    public void An_unmuting_that_throws_answers_false_and_never_throws()
    {
        var handoff = new UnmuteAllHandoff();
        using var woken = new ManualResetEventSlim();
        Serving(handoff, () => throw new InvalidOperationException("audio service"), woken);

        Assert.False(handoff.Ask(Long, (System.Action)woken.Set));
    }

    [Fact]
    public void A_thread_that_does_not_answer_ends_the_wait_at_the_timeout()
    {
        var handoff = new UnmuteAllHandoff();
        var watch = Stopwatch.StartNew();

        var answer = handoff.Ask(TimeSpan.FromMilliseconds(200), (System.Action)(() => { }));
        watch.Stop();

        Assert.False(answer);
        Assert.InRange(watch.ElapsedMilliseconds, 150, 1500);
    }

    [Fact]
    public void Closing_releases_a_caller_that_waits_without_waiting_for_the_timeout()
    {
        var handoff = new UnmuteAllHandoff();
        using var asking = new ManualResetEventSlim();
        var watch = Stopwatch.StartNew();
        var answer = (bool?)null;
        var caller = new Thread(() => answer = handoff.Ask(Long, (System.Action)asking.Set));
        caller.Start();
        Assert.True(asking.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        handoff.Close();

        Assert.True(caller.Join(TestWait.HangGuard));
        Assert.Equal(false, answer);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void A_request_after_the_close_is_answered_false_at_once_and_does_not_wake_anything()
    {
        var handoff = new UnmuteAllHandoff();
        handoff.Close();
        var woken = false;
        var watch = Stopwatch.StartNew();

        var answer = handoff.Ask(Long, (System.Action)(() => woken = true));
        watch.Stop();

        Assert.False(answer);
        Assert.False(woken);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2));
        Assert.False(handoff.Serve(() => true));
    }

    [Fact]
    public void A_second_request_while_one_waits_is_refused_and_the_first_is_still_served()
    {
        var handoff = new UnmuteAllHandoff();
        using var firstWaits = new ManualResetEventSlim();
        var first = (bool?)null;
        var caller = new Thread(() => first = handoff.Ask(Long, (System.Action)firstWaits.Set));
        caller.Start();
        Assert.True(firstWaits.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken));

        var second = handoff.Ask(TimeSpan.FromMilliseconds(50), (System.Action)(() => { }));
        Assert.True(handoff.Serve(() => true));

        Assert.False(second);
        Assert.True(caller.Join(TestWait.HangGuard));
        Assert.Equal(true, first);
    }

    [Fact]
    public void Serve_without_a_request_does_nothing()
    {
        var handoff = new UnmuteAllHandoff();
        var called = false;

        Assert.False(handoff.Serve(() => { called = true; return true; }));

        Assert.False(called);
    }
}
