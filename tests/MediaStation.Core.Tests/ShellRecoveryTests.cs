using MediaStation.App.Shell;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 11.4 (DW-115, DW-116): the recovery policy of the shell's WebView2, decision by decision, with a fake clock.</summary>
public class ShellRecoveryTests
{
    private static (ShellRecovery Recovery, FakeTimeProvider Time) Create()
    {
        var time = new FakeTimeProvider();
        return (new ShellRecovery(time), time);
    }

    [Theory]
    [InlineData("BrowserProcessExited", ShellFailureKind.Browser)]
    [InlineData("RenderProcessExited", ShellFailureKind.Renderer)]
    [InlineData("RenderProcessUnresponsive", ShellFailureKind.Renderer)]
    [InlineData("FrameRenderProcessExited", ShellFailureKind.Other)]
    [InlineData("UtilityProcessExited", ShellFailureKind.Other)]
    [InlineData("SandboxHelperProcessExited", ShellFailureKind.Other)]
    [InlineData("GpuProcessExited", ShellFailureKind.Other)]
    [InlineData("PpapiPluginProcessExited", ShellFailureKind.Other)]
    [InlineData("PpapiBrokerProcessExited", ShellFailureKind.Other)]
    [InlineData("UnknownProcessExited", ShellFailureKind.Other)]
    [InlineData("SomethingFromANewerWebView2", ShellFailureKind.Other)]
    [InlineData("", ShellFailureKind.Other)]
    [InlineData(null, ShellFailureKind.Other)]
    public void Every_documented_process_kind_and_an_unknown_one_maps_to_a_failure_kind(string? name, ShellFailureKind expected)
    {
        Assert.Equal(expected, ShellRecovery.Classify(name));
    }

    [Fact]
    public void The_first_renderer_failure_is_a_reload()
    {
        var (recovery, _) = Create();

        var action = recovery.OnProcessFailed(ShellFailureKind.Renderer);

        Assert.Equal(ShellRecoveryAction.Reload, action);
        Assert.Equal("reload", action.Name);
    }

    [Fact]
    public void A_second_renderer_failure_just_under_the_window_exits_and_one_at_the_window_reloads_again()
    {
        var (recovery, time) = Create();
        recovery.OnProcessFailed(ShellFailureKind.Renderer);
        time.Advance(ShellRecovery.RepeatWindow - TimeSpan.FromMilliseconds(1));

        var repeated = recovery.OnProcessFailed(ShellFailureKind.Renderer);

        Assert.Equal(ShellRecoveryAction.Exit(ShellRecovery.RepeatedFailure), repeated);
        Assert.Equal("exit", repeated.Name);

        var (second, secondTime) = Create();
        second.OnProcessFailed(ShellFailureKind.Renderer);
        secondTime.Advance(ShellRecovery.RepeatWindow);

        Assert.Equal(ShellRecoveryAction.Reload, second.OnProcessFailed(ShellFailureKind.Renderer));
    }

    [Fact]
    public void The_window_is_counted_from_the_previous_renderer_failure_not_the_first()
    {
        var (recovery, time) = Create();
        recovery.OnProcessFailed(ShellFailureKind.Renderer);
        time.Advance(TimeSpan.FromSeconds(61));
        recovery.OnProcessFailed(ShellFailureKind.Renderer);
        time.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(ShellRecoveryAction.Exit(ShellRecovery.RepeatedFailure), recovery.OnProcessFailed(ShellFailureKind.Renderer));
    }

    [Fact]
    public void A_browser_process_failure_exits_at_once_even_as_the_first_failure()
    {
        var (recovery, _) = Create();

        Assert.Equal(ShellRecoveryAction.Exit(ShellRecovery.BrowserProcessExited), recovery.OnProcessFailed(ShellFailureKind.Browser));
    }

    [Fact]
    public void Other_kinds_do_nothing_and_do_not_count_towards_the_window()
    {
        var (recovery, time) = Create();
        recovery.OnProcessFailed(ShellFailureKind.Renderer);
        time.Advance(TimeSpan.FromSeconds(10));

        var other = recovery.OnProcessFailed(ShellFailureKind.Other);

        Assert.Equal(ShellRecoveryAction.None, other);
        Assert.Equal("none", other.Name);

        var (fresh, _) = Create();
        fresh.OnProcessFailed(ShellFailureKind.Other);
        Assert.Equal(ShellRecoveryAction.Reload, fresh.OnProcessFailed(ShellFailureKind.Renderer));
    }

    [Fact]
    public void A_reload_that_throws_is_an_exit_with_its_own_reason()
    {
        var (recovery, _) = Create();

        Assert.Equal(ShellRecoveryAction.Exit(ShellRecovery.ReloadFailed), recovery.OnReloadFailed());
    }

    [Fact]
    public void A_load_failure_is_a_start_failure_until_the_first_success_and_an_exit_after_it()
    {
        var (recovery, _) = Create();

        Assert.Equal(ShellRecoveryAction.StartFailed, recovery.OnLoadFailed());

        recovery.MarkLoaded();

        Assert.Equal(ShellRecoveryAction.Exit(ShellRecovery.LoadFailed), recovery.OnLoadFailed());
    }

    [Theory]
    [InlineData(true, 200, false, ShellRecoveryKind.None)]
    [InlineData(false, 0, true, ShellRecoveryKind.None)]
    [InlineData(false, 0, false, ShellRecoveryKind.StartFailed)]
    [InlineData(true, 404, false, ShellRecoveryKind.StartFailed)]
    [InlineData(true, 400, false, ShellRecoveryKind.StartFailed)]
    public void Navigation_completed_before_the_first_success_is_a_start_failure_only_when_the_document_did_not_load_and_was_not_cancelled(bool isSuccess, int httpStatus, bool canceled, ShellRecoveryKind expected)
    {
        var (recovery, _) = Create();

        Assert.Equal(expected, recovery.OnNavigationCompleted(isSuccess, httpStatus, canceled).Kind);
    }

    [Fact]
    public void A_loaded_document_turns_a_later_failure_into_an_exit_and_a_cancelled_one_stays_harmless()
    {
        var (recovery, _) = Create();

        Assert.Equal(ShellRecoveryAction.None, recovery.OnNavigationCompleted(true, 200, canceled: false));
        Assert.Equal(ShellRecoveryAction.None, recovery.OnNavigationCompleted(false, 0, canceled: true));
        Assert.Equal(ShellRecoveryAction.Exit(ShellRecovery.LoadFailed), recovery.OnNavigationCompleted(true, 503, canceled: false));
    }

    [Fact]
    public void The_reasons_are_the_names_the_live_check_looks_for()
    {
        Assert.Equal(["browserProcessExited", "repeatedFailure", "reloadFailed", "loadFailed"],
            [ShellRecovery.BrowserProcessExited, ShellRecovery.RepeatedFailure, ShellRecovery.ReloadFailed, ShellRecovery.LoadFailed]);
        Assert.Equal(TimeSpan.FromSeconds(60), ShellRecovery.RepeatWindow);
    }
}
