using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>The update state of the Orchestrator (AD-14, AD-16, AD-17, ticket 11.13): the checks, the offer, and the phases <c>idle → downloading → applying | failed</c>.</summary>
public class OrchestratorUpdateTests
{
    private static (CoreOrchestrator Orchestrator, FakeTimeProvider Time, OrchestratorResult Started) StartedChecking(bool updateChecks = true)
    {
        var time = new FakeTimeProvider(T0);
        var orchestrator = new CoreOrchestrator(TwoApps(), time, updateChecks: updateChecks);
        return (orchestrator, time, orchestrator.Handle(new OrchestratorStarted()));
    }

    private static UpdateSnapshot Offer(string version, UpdatePhase phase = UpdatePhase.Idle) => new(true, version, phase);

    private static (CoreOrchestrator Orchestrator, FakeTimeProvider Time) WithOffer(string version = "0.0.1")
    {
        var (orchestrator, time, _) = StartedChecking();
        orchestrator.Handle(new UpdateAvailable(version));
        return (orchestrator, time);
    }

    [Fact]
    public void Without_update_checks_the_start_has_no_check_and_no_timer()
    {
        var (_, _, started) = StartedChecking(updateChecks: false);

        Assert.DoesNotContain(started.Commands, command => command is CheckForUpdate);
        Assert.DoesNotContain(started.Commands.OfType<ScheduleTimer>(), timer => timer.TimerId == UpdateCheckPolicy.TimerId);
        Assert.Equal(UpdateSnapshot.None, started.Snapshot!.Update);
    }

    [Fact]
    public void Without_update_checks_the_start_commands_are_exactly_those_of_the_default_orchestrator()
    {
        var plain = new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0)).Handle(new OrchestratorStarted());
        var (_, _, off) = StartedChecking(updateChecks: false);

        Assert.Equal(plain.Commands, off.Commands);
    }

    [Fact]
    public void With_update_checks_the_start_ends_with_one_check_and_the_daily_timer_and_shifts_no_number()
    {
        var (orchestrator, _, started) = StartedChecking();

        Assert.Equal(new CheckForUpdate(0), started.Commands[^2]);
        Assert.Equal(new ScheduleTimer(0, UpdateCheckPolicy.TimerId, UpdateCheckPolicy.TimerOwner, T0.AddHours(24)), started.Commands[^1]);
        Assert.Equal(-2, UpdateCheckPolicy.TimerId);
        Assert.Equal(UpdateSnapshot.None, started.Snapshot!.Update);

        // The numbers of the commands that follow are those of an Orchestrator without the Updater.
        var launch = orchestrator.Handle(new LaunchApp("netflix"));
        Assert.Equal(new StartApp(4, "netflix"), launch.Commands.OfType<StartApp>().Single());
    }

    [Fact]
    public void A_second_start_plans_no_second_check()
    {
        var (orchestrator, _, _) = StartedChecking();

        var second = orchestrator.Handle(new OrchestratorStarted());

        Assert.DoesNotContain(second.Commands, command => command is CheckForUpdate);
    }

    [Fact]
    public void An_offer_in_idle_goes_to_the_snapshot_and_the_same_version_again_changes_nothing()
    {
        var (orchestrator, _, started) = StartedChecking();

        var offered = orchestrator.Handle(new UpdateAvailable("0.0.1"));

        Assert.Empty(offered.Commands);
        Assert.Equal(Offer("0.0.1"), offered.Snapshot!.Update);
        Assert.Equal(started.Snapshot!.Rev + 1, offered.Snapshot.Rev);
        Assert.Equal(new UpdateTrace("updateState", UpdatePhase.Idle, Offer("0.0.1"), "UpdateAvailable", "0.0.1"), offered.Update);

        var again = orchestrator.Handle(new UpdateAvailable("0.0.1"));
        Assert.Null(again.Snapshot);
        Assert.Null(again.Update);
        Assert.Empty(again.Commands);
    }

    [Fact]
    public void A_newer_offer_replaces_the_offer_in_idle()
    {
        var (orchestrator, _) = WithOffer("0.0.1");

        var next = orchestrator.Handle(new UpdateAvailable("0.0.2"));

        Assert.Equal(Offer("0.0.2"), next.Snapshot!.Update);
    }

    [Fact]
    public void Install_update_without_an_offer_is_ignored_with_a_trace_and_no_snapshot()
    {
        var (orchestrator, _, _) = StartedChecking();

        var result = orchestrator.Handle(new InstallUpdate());

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
        Assert.Equal(new UpdateTrace("installUpdateIgnored", UpdatePhase.Idle, UpdateSnapshot.None, "InstallUpdate", null), result.Update);
    }

    [Fact]
    public void Install_update_with_an_offer_sends_a_download_and_the_snapshot_goes_to_downloading()
    {
        var (orchestrator, _) = WithOffer("0.0.1");

        var result = orchestrator.Handle(new InstallUpdate());

        var download = Assert.IsType<DownloadUpdate>(Assert.Single(result.Commands));
        Assert.Equal("0.0.1", download.Version);
        Assert.True(download.CmdId > 0);
        Assert.Equal(Offer("0.0.1", UpdatePhase.Downloading), result.Snapshot!.Update);
        Assert.Equal(new UpdateTrace("updateState", UpdatePhase.Idle, Offer("0.0.1", UpdatePhase.Downloading), "InstallUpdate", "0.0.1"), result.Update);
    }

    [Fact]
    public void Install_update_while_downloading_or_applying_is_ignored()
    {
        var (orchestrator, _) = WithOffer();
        orchestrator.Handle(new InstallUpdate());

        var second = orchestrator.Handle(new InstallUpdate());
        Assert.Empty(second.Commands);
        Assert.Null(second.Snapshot);
        Assert.Equal("installUpdateIgnored", second.Update!.Msg);
        Assert.Equal(UpdatePhase.Downloading, second.Update.To.Phase);

        orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1"));
        var third = orchestrator.Handle(new InstallUpdate());
        Assert.Empty(third.Commands);
        Assert.Equal("installUpdateIgnored", third.Update!.Msg);
        Assert.Equal(UpdatePhase.Applying, third.Update.To.Phase);
    }

    [Fact]
    public void Staged_in_downloading_goes_to_applying_with_one_apply_and_a_foreign_version_or_phase_changes_nothing()
    {
        var (orchestrator, _) = WithOffer();

        // Not downloading yet.
        var early = orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1"));
        Assert.Null(early.Snapshot);
        Assert.Empty(early.Commands);

        orchestrator.Handle(new InstallUpdate());
        var foreign = orchestrator.Handle(new UpdateStaged("0.0.9", @"C:\i\0.0.9"));
        Assert.Null(foreign.Snapshot);
        Assert.Empty(foreign.Commands);

        var staged = orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1"));

        var apply = Assert.IsType<ApplyUpdate>(Assert.Single(staged.Commands));
        Assert.Equal(@"C:\i\0.0.1", apply.Path);
        Assert.True(apply.CmdId > 0);
        Assert.Equal(Offer("0.0.1", UpdatePhase.Applying), staged.Snapshot!.Update);
        Assert.Equal(new UpdateTrace("updateState", UpdatePhase.Downloading, Offer("0.0.1", UpdatePhase.Applying), "UpdateStaged", "0.0.1"), staged.Update);
    }

    [Fact]
    public void A_second_staged_after_applying_sends_no_second_apply()
    {
        var (orchestrator, _) = WithOffer();
        orchestrator.Handle(new InstallUpdate());
        orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1"));

        var again = orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1"));

        Assert.Empty(again.Commands);
        Assert.Null(again.Snapshot);
        Assert.Null(again.Update);
    }

    [Fact]
    public void A_rejected_apply_goes_to_failed_keeps_the_offer_sends_no_command_and_a_retry_downloads_again()
    {
        var (orchestrator, _) = WithOffer();
        var download = Assert.IsType<DownloadUpdate>(orchestrator.Handle(new InstallUpdate()).Commands.Single());
        var apply = Assert.IsType<ApplyUpdate>(orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1")).Commands.Single());

        // The download is over: its command id is not the running one any more.
        Assert.Null(orchestrator.Handle(new CommandFailed(download.CmdId, ErrorCode.UpdateDownloadFailed)).Snapshot);

        // Another command id changes nothing.
        Assert.Null(orchestrator.Handle(new CommandFailed(apply.CmdId + 100, ErrorCode.UpdateApplyRejected)).Snapshot);

        var failed = orchestrator.Handle(new CommandFailed(apply.CmdId, ErrorCode.UpdateApplyRejected));

        Assert.Empty(failed.Commands);
        Assert.Equal(Offer("0.0.1", UpdatePhase.Failed), failed.Snapshot!.Update);
        Assert.Equal(new UpdateTrace("updateState", UpdatePhase.Applying, Offer("0.0.1", UpdatePhase.Failed), "CommandFailed", "updateApplyRejected"), failed.Update);

        // The late result of the same command is not the running one.
        Assert.Null(orchestrator.Handle(new CommandFailed(apply.CmdId, ErrorCode.UpdateApplyRejected)).Snapshot);

        var retry = orchestrator.Handle(new InstallUpdate());
        var second = Assert.IsType<DownloadUpdate>(Assert.Single(retry.Commands));
        Assert.True(second.CmdId > apply.CmdId);
        Assert.Equal(Offer("0.0.1", UpdatePhase.Downloading), retry.Snapshot!.Update);
    }

    [Fact]
    public void A_completed_apply_changes_nothing_and_a_failed_download_sends_no_apply()
    {
        var (orchestrator, _) = WithOffer();
        orchestrator.Handle(new InstallUpdate());
        var apply = Assert.IsType<ApplyUpdate>(orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1")).Commands.Single());

        var completed = orchestrator.Handle(new CommandCompleted(apply.CmdId));

        Assert.Null(completed.Snapshot);
        Assert.Null(completed.Update);
        Assert.Empty(completed.Commands);

        var (other, _) = WithOffer();
        var download = Assert.IsType<DownloadUpdate>(other.Handle(new InstallUpdate()).Commands.Single());
        var failed = other.Handle(new CommandFailed(download.CmdId, ErrorCode.UpdateChecksumMismatch));
        Assert.Empty(failed.Commands);
    }

    [Fact]
    public void A_late_failure_after_a_rejected_apply_does_not_touch_the_update()
    {
        var (orchestrator, _) = WithOffer();
        orchestrator.Handle(new InstallUpdate());
        var apply = Assert.IsType<ApplyUpdate>(orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1")).Commands.Single());
        orchestrator.Handle(new CommandFailed(apply.CmdId, ErrorCode.UpdateApplyRejected));

        var late = orchestrator.Handle(new CommandFailed(apply.CmdId, ErrorCode.UpdateDownloadFailed));

        Assert.Null(late.Snapshot);
        Assert.Null(late.Update);
    }

    [Theory]
    [InlineData(ErrorCode.UpdateChecksumMismatch, "updateChecksumMismatch")]
    [InlineData(ErrorCode.UpdateDownloadFailed, "updateDownloadFailed")]
    public void A_failed_download_goes_to_failed_keeps_the_offer_and_allows_a_retry(ErrorCode code, string detail)
    {
        var (orchestrator, _) = WithOffer();
        var first = Assert.IsType<DownloadUpdate>(orchestrator.Handle(new InstallUpdate()).Commands.Single());

        var failed = orchestrator.Handle(new CommandFailed(first.CmdId, code));

        Assert.Equal(Offer("0.0.1", UpdatePhase.Failed), failed.Snapshot!.Update);
        Assert.Equal(new UpdateTrace("updateState", UpdatePhase.Downloading, Offer("0.0.1", UpdatePhase.Failed), "CommandFailed", detail), failed.Update);

        var retry = orchestrator.Handle(new InstallUpdate());
        var second = Assert.IsType<DownloadUpdate>(Assert.Single(retry.Commands));
        Assert.True(second.CmdId > first.CmdId);
        Assert.Equal(Offer("0.0.1", UpdatePhase.Downloading), retry.Snapshot!.Update);

        // The result of the first download, late, is not the running one.
        Assert.Null(orchestrator.Handle(new CommandFailed(first.CmdId, ErrorCode.UpdateDownloadFailed)).Snapshot);
    }

    [Fact]
    public void A_failure_of_another_command_does_not_touch_the_update()
    {
        var (orchestrator, _) = WithOffer();
        var download = Assert.IsType<DownloadUpdate>(orchestrator.Handle(new InstallUpdate()).Commands.Single());

        var other = orchestrator.Handle(new CommandFailed(download.CmdId + 100, ErrorCode.UpdateDownloadFailed));

        Assert.Null(other.Snapshot);
        Assert.Null(other.Update);
    }

    [Fact]
    public void An_offer_does_not_change_while_downloading_and_a_new_version_after_a_failure_resets_to_idle()
    {
        var (orchestrator, _) = WithOffer("0.0.1");
        var download = Assert.IsType<DownloadUpdate>(orchestrator.Handle(new InstallUpdate()).Commands.Single());

        Assert.Null(orchestrator.Handle(new UpdateAvailable("0.0.2")).Snapshot);

        orchestrator.Handle(new CommandFailed(download.CmdId, ErrorCode.UpdateDownloadFailed));

        // The same version after a failure stays failed.
        Assert.Null(orchestrator.Handle(new UpdateAvailable("0.0.1")).Snapshot);

        var newer = orchestrator.Handle(new UpdateAvailable("0.0.2"));
        Assert.Equal(Offer("0.0.2"), newer.Snapshot!.Update);
    }

    [Fact]
    public void An_offer_does_not_change_while_applying_and_the_daily_timer_only_plans_the_next_one()
    {
        var (orchestrator, time) = WithOffer();
        orchestrator.Handle(new InstallUpdate());
        orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1"));

        var newer = orchestrator.Handle(new UpdateAvailable("0.0.2"));
        Assert.Null(newer.Snapshot);
        Assert.Null(newer.Update);

        time.Advance(TimeSpan.FromHours(24));
        var timer = orchestrator.Handle(new TimerElapsed(UpdateCheckPolicy.TimerId));
        Assert.Equal([new ScheduleTimer(0, UpdateCheckPolicy.TimerId, UpdateCheckPolicy.TimerOwner, T0.AddHours(48))], timer.Commands);
    }

    [Fact]
    public void An_install_during_the_daily_check_downloads_and_a_late_check_answer_does_not_change_the_offer()
    {
        var (orchestrator, time) = WithOffer("0.0.1");
        time.Advance(TimeSpan.FromHours(24));
        var timer = orchestrator.Handle(new TimerElapsed(UpdateCheckPolicy.TimerId));
        Assert.Equal(new CheckForUpdate(0), timer.Commands[1]);

        // The check is still running when the user presses OK: the Updater cancels it and downloads.
        var install = orchestrator.Handle(new InstallUpdate());
        Assert.IsType<DownloadUpdate>(Assert.Single(install.Commands));
        Assert.Equal(Offer("0.0.1", UpdatePhase.Downloading), install.Snapshot!.Update);

        // An answer of that check that comes late changes nothing, for the same version and for a newer one.
        foreach (var version in new[] { "0.0.1", "0.0.2" })
        {
            var late = orchestrator.Handle(new UpdateAvailable(version));
            Assert.Null(late.Snapshot);
            Assert.Null(late.Update);
        }

        var staged = orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1"));
        var apply = Assert.IsType<ApplyUpdate>(Assert.Single(staged.Commands));
        Assert.Equal(@"C:\i\0.0.1", apply.Path);
        Assert.Equal(Offer("0.0.1", UpdatePhase.Applying), staged.Snapshot!.Update);
        Assert.Equal(new UpdateTrace("updateState", UpdatePhase.Downloading, Offer("0.0.1", UpdatePhase.Applying), "UpdateStaged", "0.0.1"), staged.Update);
    }

    [Fact]
    public void The_daily_timer_plans_the_next_one_and_sends_a_check_in_idle_and_failed_only()
    {
        var (orchestrator, time) = WithOffer();

        time.Advance(TimeSpan.FromHours(24));
        var idle = orchestrator.Handle(new TimerElapsed(UpdateCheckPolicy.TimerId));
        Assert.Equal(new ScheduleTimer(0, UpdateCheckPolicy.TimerId, UpdateCheckPolicy.TimerOwner, T0.AddHours(48)), idle.Commands[0]);
        Assert.Equal(new CheckForUpdate(0), idle.Commands[1]);
        Assert.Equal(2, idle.Commands.Count);
        Assert.Null(idle.Snapshot);

        var download = Assert.IsType<DownloadUpdate>(orchestrator.Handle(new InstallUpdate()).Commands.Single());
        time.Advance(TimeSpan.FromHours(24));
        var downloading = orchestrator.Handle(new TimerElapsed(UpdateCheckPolicy.TimerId));
        Assert.Equal([new ScheduleTimer(0, UpdateCheckPolicy.TimerId, UpdateCheckPolicy.TimerOwner, T0.AddHours(72))], downloading.Commands);

        orchestrator.Handle(new CommandFailed(download.CmdId, ErrorCode.UpdateDownloadFailed));
        time.Advance(TimeSpan.FromHours(24));
        var failed = orchestrator.Handle(new TimerElapsed(UpdateCheckPolicy.TimerId));
        Assert.Equal(new CheckForUpdate(0), failed.Commands[1]);
    }

    [Fact]
    public void The_daily_timer_does_nothing_without_update_checks()
    {
        var (orchestrator, _, _) = StartedChecking(updateChecks: false);

        var result = orchestrator.Handle(new TimerElapsed(UpdateCheckPolicy.TimerId));

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void Every_snapshot_carries_the_update_state_and_rev_grows_with_each_change()
    {
        var (orchestrator, _) = WithOffer();
        orchestrator.Handle(new InstallUpdate());

        var launched = orchestrator.Handle(new LaunchApp("netflix"));

        Assert.Equal(Offer("0.0.1", UpdatePhase.Downloading), launched.Snapshot!.Update);
        var staged = orchestrator.Handle(new UpdateStaged("0.0.1", @"C:\i\0.0.1"));
        Assert.Equal(launched.Snapshot.Rev + 1, staged.Snapshot!.Rev);
    }
}
