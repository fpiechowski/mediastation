using System.Diagnostics;
using MediaStation.App.Hosts.Browser;
using MediaStation.App.Hosts.Moonlight;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// <see cref="MoonlightHost"/> (ticket 10.3) through <see cref="IAppHostPort"/>: fake process, windows, clock and log, no system processes. The
/// number and order of facts are checked once the background work settles (<see cref="Rig.Settled"/>).
/// </summary>
public class MoonlightHostTests
{
    private const string AppId = "moonlight-pc";
    private const int FirstPid = 500;
    private const string ProgramFiles = @"C:\Program Files";
    private const string DefaultExe = @"C:\Program Files\Moonlight Game Streaming\Moonlight.exe";
    private const string QtClass = "Qt6QWindowIcon";
    private const string SdlClass = "SDL_app";

    private static readonly MoonlightApp Pc = new(AppId, AppCategory.Game, "Moonlight", "moonlight.png", "alder", "Desktop");

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Start_runs_the_client_with_the_borderless_stream_arguments_in_its_folder()
    {
        var rig = new Rig();

        var process = await rig.StartAttached(1);

        var info = Assert.Single(rig.Starts);
        Assert.Equal(DefaultExe, info.FileName);
        Assert.Equal(["stream", "alder", "Desktop", "--display-mode", "borderless", "--mute-on-focus-loss"], info.ArgumentList);
        Assert.Equal(@"C:\Program Files\Moonlight Game Streaming", info.WorkingDirectory);
        Assert.False(info.UseShellExecute);
        var launch = Assert.Single(rig.Log.Entries, e => e.Msg == "appLaunch");
        Assert.Equal(MoonlightHost.Src, launch.Src);
        Assert.Equal(AppId, launch.Data!["appId"]);
        Assert.Equal(process.Id, launch.Data["pid"]);
        Assert.Equal(@"C:\Program Files\Moonlight Game Streaming", launch.Data["workingDirectory"]);
        Assert.Equal(info.ArgumentList.ToArray(), Assert.IsAssignableFrom<IReadOnlyList<string>>(launch.Data["args"]));
        Assert.Contains("--display-mode borderless --mute-on-focus-loss", (string)launch.Data["commandLine"]!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_configured_client_path_wins_over_the_default_installation()
    {
        var rig = new Rig { ConfiguredExe = @"D:\Games\Moonlight\Moonlight.exe", ExistingFiles = [@"D:\Games\Moonlight\Moonlight.exe"] };

        await rig.StartAttached(1);

        var info = Assert.Single(rig.Starts);
        Assert.Equal(@"D:\Games\Moonlight\Moonlight.exe", info.FileName);
        Assert.Equal(@"D:\Games\Moonlight", info.WorkingDirectory);
    }

    [Fact]
    public async Task The_child_environment_loses_the_mediastation_variables_only()
    {
        const string marker = "MEDIASTATION_MOONLIGHT_HOST_TEST";
        System.Environment.SetEnvironmentVariable(marker, "1");
        try
        {
            var rig = new Rig { EnvironmentNames = ["PATH", marker, "mediastation_other"] };

            await rig.StartAttached(1);

            var launch = Assert.Single(rig.Log.Entries, e => e.Msg == "appLaunch");
            Assert.Equal([marker, "mediastation_other"], Assert.IsAssignableFrom<IReadOnlyList<string>>(launch.Data!["removedEnvironment"]));
            var info = Assert.Single(rig.Starts);
            Assert.False(info.Environment.ContainsKey(marker));
            Assert.True(info.Environment.ContainsKey("PATH"));
        }
        finally
        {
            System.Environment.SetEnvironmentVariable(marker, null);
        }
    }

    [Fact]
    public async Task The_attached_window_is_the_sdl_stream_window_and_the_fact_names_its_root()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(901, process.Id, QtClass, Visible: true, HasOwner: false));
        rig.Windows.Add(new WindowInfo(902, process.Id, SdlClass, Visible: true, HasOwner: false));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new AppWindowAttached(AppId, 902, process.Id), new CommandCompleted(1)], rig.Posted);
        var attached = Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
        Assert.Equal(MoonlightHost.Src, attached.Src);
        Assert.Equal(SdlClass, attached.Data!["class"]);
        Assert.Equal(902L, attached.Data["hwnd"]);
        Assert.Equal(process.Id, attached.Data["rootPid"]);
        Assert.Equal(false, attached.Data["adopted"]);
        Assert.Equal(AppId, attached.Data["appId"]);
    }

    /// <summary>Bug 5.8 (DW-47): the visible Qt connection window is not the app window; the host waits for the SDL one instead of attaching it.</summary>
    [Fact]
    public async Task The_qt_loading_window_is_skipped_until_the_sdl_window_shows_up()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(901, process.Id, QtClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceFor(TimeSpan.FromSeconds(5));
        Assert.Empty(rig.Posted);

        rig.Windows.Add(new WindowInfo(902, process.Id, SdlClass, Visible: true, HasOwner: false));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 2);
        await rig.Settled(2);

        Assert.Equal(new AppWindowAttached(AppId, 902, process.Id), rig.Posted[0]);
    }

    [Fact]
    public async Task Owned_hidden_and_foreign_sdl_windows_are_skipped_and_a_child_process_window_counts()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.Parents.Add(new(process.Id + 5, process.Id));
        rig.Windows.Add(new WindowInfo(901, process.Id, SdlClass, Visible: true, HasOwner: true));
        rig.Windows.Add(new WindowInfo(902, process.Id, SdlClass, Visible: false, HasOwner: false));
        rig.Windows.Add(new WindowInfo(903, process.Id + 999, SdlClass, Visible: true, HasOwner: false));
        rig.Windows.Add(new WindowInfo(904, process.Id + 5, SdlClass, Visible: true, HasOwner: false));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new AppWindowAttached(AppId, 904, process.Id), new CommandCompleted(1)], rig.Posted);
    }

    [Fact]
    public async Task An_unknown_app_fails_the_start_with_its_reason()
    {
        var rig = new Rig();

        rig.Port.Start(new StartApp(1, "other"));
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), rig.Posted[0]);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal("unknownApp", failed.Data!["reason"]);
        Assert.Equal(LogLevel.Info, failed.Level);
        Assert.Empty(rig.Starts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_missing_client_file_fails_the_start_with_its_path_and_starts_nothing(bool configured)
    {
        var rig = new Rig { ExistingFiles = [], ConfiguredExe = configured ? @"D:\M\Moonlight.exe" : null };

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.ClientNotFound), rig.Posted[0]);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal(LogLevel.Info, failed.Level);
        Assert.Equal("clientNotFound", failed.Data!["reason"]);
        Assert.Equal(configured ? @"D:\M\Moonlight.exe" : DefaultExe, failed.Data["path"]);
        Assert.Empty(rig.Starts);
    }

    [Fact]
    public async Task A_start_that_returns_no_process_fails_and_leaves_no_session()
    {
        var rig = new Rig();

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), rig.Posted[0]);
        Assert.Equal("processStartFailed", Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed").Data!["reason"]);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(3);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(1));
    }

    [Fact]
    public async Task A_start_that_throws_fails_the_command_with_the_reason_and_nothing_crosses_the_port()
    {
        var rig = new Rig { StartThrows = true };

        var exception = Record.Exception(() => rig.Port.Start(new StartApp(1, AppId)));
        await rig.Settled(1);

        Assert.Null(exception);
        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), rig.Posted[0]);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal("processStartFailed", failed.Data!["reason"]);
        Assert.Equal("start failed", failed.Data["error"]);
    }

    [Fact]
    public async Task A_seam_that_throws_outside_the_start_fails_the_command_and_logs_an_error()
    {
        var rig = new Rig { EnvironmentThrows = true };

        var exception = Record.Exception(() => rig.Port.Start(new StartApp(1, AppId)));
        await rig.Settled(1);

        Assert.Null(exception);
        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), rig.Posted[0]);
        Assert.Contains(rig.Log.Entries, e => e.Msg == "moonlightCommandFailed" && e.Level == LogLevel.Error);
    }

    /// <summary>An unreachable host: the client runs and shows only its Qt connection window, so after 20 s the tree is killed and the start fails (handshake).</summary>
    [Fact]
    public async Task No_stream_window_in_20_seconds_kills_the_tree_and_fails_with_the_handshake_diagnostics()
    {
        var rig = new Rig { ClientLog = ["noise", "serverinfo request failed: HostNotFoundError"] };
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(901, process.Id, QtClass, Visible: true, HasOwner: false));
        rig.Windows.Add(new WindowInfo(950, process.Id + 999, SdlClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.WindowNotFound), rig.Posted[0]);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal("windowTimeout", failed.Data!["reason"]);
        Assert.Equal("handshake", failed.Data["failedStage"]);
        Assert.Equal(["serverinfo request failed: HostNotFoundError"], Assert.IsAssignableFrom<IReadOnlyList<string>>(failed.Data["moonlightLogHints"]));
        var windows = Assert.IsAssignableFrom<IReadOnlyList<string>>(failed.Data["windows"]);
        Assert.Equal([$"hwnd=901 pid={process.Id} class={QtClass} visible=True owner=False"], windows);
        Assert.Equal(LogLevel.Info, failed.Level);
        Assert.Equal(1, process.KillCalls);
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited or AppWindowAttached);
        Assert.True(rig.Time.GetUtcNow() - rig.Started >= TimeSpan.FromSeconds(20));
    }

    /// <summary>Ticket 10.4: the wait for the window follows <c>startingTimeout</c>, so the failure arrives before the <c>Starting</c> deadline.</summary>
    [Fact]
    public async Task A_shorter_window_timeout_fails_the_start_after_that_time_and_not_earlier()
    {
        var rig = new Rig(TimeSpan.FromSeconds(8));
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(901, process.Id, QtClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceFor(TimeSpan.FromSeconds(7));
        await Task.Delay(100, Ct);
        Assert.Empty(rig.Posted);

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.WindowNotFound), rig.Posted[0]);
        var elapsed = rig.Time.GetUtcNow() - rig.Started;
        Assert.True(elapsed >= TimeSpan.FromSeconds(8) && elapsed < TimeSpan.FromSeconds(9), $"elapsed {elapsed}");
        Assert.Equal(1, process.KillCalls);
    }

    /// <summary>Ticket 10.4 review: the window timeout counts from the arrival of <c>StartApp</c>, so a slow process start is inside it.</summary>
    [Fact]
    public async Task The_window_timeout_counts_from_the_start_command_and_not_from_the_process_start()
    {
        var rig = new Rig(TimeSpan.FromSeconds(8)) { StartDelay = TimeSpan.FromSeconds(3) };
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(901, process.Id, QtClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.WindowNotFound), rig.Posted[0]);
        var elapsed = rig.Time.GetUtcNow() - rig.Started;
        Assert.True(elapsed >= TimeSpan.FromSeconds(8) && elapsed < TimeSpan.FromSeconds(9), $"elapsed {elapsed}, the 3 s start must not extend the wait");
    }

    /// <summary>Ticket 10.4 review: a window that is there when the wait runs out is attached, not killed as <c>windowTimeout</c>.</summary>
    [Fact]
    public async Task A_window_present_when_the_wait_runs_out_is_attached_and_not_killed()
    {
        // The start uses up the whole budget, so the wait loop never searches; only the last look can find the window.
        var rig = new Rig(TimeSpan.FromSeconds(2)) { StartDelay = TimeSpan.FromSeconds(3) };
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, SdlClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));

        await rig.Settled(2);

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 1, process.Id), rig.Posted[0]);
        Assert.Equal(new CommandCompleted(1), rig.Posted[1]);
        Assert.Equal(0, process.KillCalls);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
    }

    [Theory]
    [InlineData("clientNotFound")]
    [InlineData("windowTimeout")]
    [InlineData("exitedBeforeWindow")]
    [InlineData("processStartFailed")]
    [InlineData("unknownApp")]
    public async Task No_failed_start_reason_logs_a_warning_from_the_host(string reason)
    {
        var rig = reason switch
        {
            "clientNotFound" => new Rig { ExistingFiles = [] },
            _ => new Rig(TimeSpan.FromSeconds(1)),
        };
        var appId = AppId;
        switch (reason)
        {
            case "windowTimeout":
                rig.Prepare();
                break;
            case "exitedBeforeWindow":
                rig.Prepare().Exit();
                break;
            case "unknownApp":
                appId = "other";
                break;
            case "processStartFailed":
                // Nothing is prepared, so the rig's start seam returns no process.
                break;
        }

        rig.Port.Start(new StartApp(1, appId));
        if (reason == "windowTimeout")
        {
            await rig.WaitLog("appLaunch");
            await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        }

        await rig.Settled(1);

        Assert.Equal(reason, Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed").Data!["reason"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        Assert.IsType<CommandFailed>(rig.Posted[0]);
    }

    [Fact]
    public async Task A_stream_window_that_cannot_be_picked_is_classified_as_a_window_attach_failure()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(901, process.Id, SdlClass, Visible: false, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal("windowAttach", Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed").Data!["failedStage"]);
    }

    [Fact]
    public async Task A_process_exiting_before_its_window_fails_the_start_at_once_without_an_exit_fact()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        process.Exit();
        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.WindowNotFound), rig.Posted[0]);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal("exitedBeforeWindow", failed.Data!["reason"]);
        Assert.Equal("handshake", failed.Data["failedStage"]);
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited);
        Assert.True(rig.Time.GetUtcNow() - rig.Started < TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task Stop_during_the_window_wait_fails_the_start_and_reports_one_exit()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 3);
        await rig.Settled(3);

        Assert.Contains(new CommandFailed(1, ErrorCode.Unexpected), rig.Posted);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal("stoppedDuringStart", failed.Data!["reason"]);
        Assert.Equal(LogLevel.Info, failed.Level);
        Assert.False(failed.Data.ContainsKey("failedStage"));
        Assert.Single(rig.Posted, m => m is ProcessExited);
        Assert.True(rig.Posted.ToList().FindIndex(m => m is ProcessExited) < rig.Posted.ToList().IndexOf(new CommandCompleted(2)));
        Assert.True(process.KillCalls >= 1);
    }

    [Fact]
    public async Task Stop_posts_wm_close_to_the_attached_window_and_reports_the_exit_once()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
        Assert.Equal([process.Id + 1], rig.PostedCloses);
        Assert.Equal(0, process.CloseCalls);
        Assert.Equal(0, process.KillCalls);
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(true, stopped.Data!["graceful"]);
        Assert.Equal(2L, stopped.Data["cmdId"]);
        var exited = Assert.Single(rig.Log.Entries, e => e.Msg == "processExited");
        Assert.Equal("stop", exited.Data!["cause"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg is "exitAlreadyReported" or "processKillTimedOut");
    }

    [Fact]
    public async Task Stop_kills_the_tree_when_the_window_ignores_wm_close_for_five_seconds()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);
        rig.IgnoreClose = true;

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
        Assert.Equal(1, process.KillCalls);
        Assert.Equal(false, Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["graceful"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "processKillTimedOut");
    }

    [Fact]
    public async Task A_root_that_survives_the_kill_logs_a_warning_after_five_more_seconds()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);
        rig.IgnoreClose = true;
        process.IgnoreKill = true;

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var warning = Assert.Single(rig.Log.Entries, e => e.Msg == "processKillTimedOut");
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal(process.Id, warning.Data!["pid"]);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
    }

    [Fact]
    public async Task A_stop_whose_graceful_wait_cannot_observe_the_process_still_kills_the_tree()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);
        rig.IgnoreClose = true;
        process.ThrowOnTimedWait = true;

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Equal(1, process.KillCalls);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightCommandFailed");
    }

    /// <summary>The process exits in parallel with a Stop: whatever the interleaving, one <c>ProcessExited</c>, always before the command result (DW-58).</summary>
    [Fact]
    public async Task A_process_exiting_during_stop_gives_exactly_one_exit_before_command_completed()
    {
        for (var round = 0; round < 100; round++)
        {
            var rig = new Rig();
            var process = await rig.StartAttached(1);
            rig.IgnoreClose = round % 2 == 0;

            var stop = Task.Run(() => rig.Port.Stop(new StopApp(2, AppId)), Ct);
            var exit = Task.Run(process.Exit, Ct);
            await Task.WhenAll(stop, exit);
            await rig.WaitPosted(4);
            await Task.Delay(20, Ct);

            Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
        }
    }

    [Fact]
    public async Task A_second_stop_after_a_reported_exit_has_no_report_left_to_consume()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);
        process.Exit();
        await rig.WaitPosted(3);
        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        rig.Port.Stop(new StopApp(3, AppId));
        await rig.Settled(6);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(3)], rig.Posted.Skip(4));
    }

    [Fact]
    public async Task A_window_that_cannot_be_closed_by_message_falls_back_to_close_main_window()
    {
        var rig = new Rig { PostCloseSucceeds = false };
        var process = await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Equal(1, process.CloseCalls);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
    }

    [Fact]
    public async Task A_process_exiting_on_its_own_reports_one_exit_with_its_cause()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);

        process.Exit();
        await rig.Settled(3);

        Assert.Equal(new ProcessExited(AppId), rig.Posted[2]);
        var exited = Assert.Single(rig.Log.Entries, e => e.Msg == "processExited");
        Assert.Equal("exit", exited.Data!["cause"]);
    }

    [Fact]
    public async Task Stop_after_a_reported_exit_sends_only_command_completed()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);
        process.Exit();
        await rig.WaitPosted(3);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Equal(new CommandCompleted(2), rig.Posted[3]);
        Assert.Single(rig.Posted, m => m is ProcessExited);
        var already = Assert.Single(rig.Log.Entries, e => e.Msg == "exitAlreadyReported");
        Assert.Equal(AppId, already.Data!["appId"]);
        Assert.Equal(2L, already.Data["cmdId"]);
    }

    /// <summary>An exit the watcher reported must not silence the <c>ProcessExited</c> of the next process of the same app (a new session clears the flag).</summary>
    [Fact]
    public async Task A_stop_of_a_relaunched_app_reports_its_exit_after_an_earlier_self_exit()
    {
        var rig = new Rig();
        var first = await rig.StartAttached(1);
        first.Exit();
        await rig.WaitPosted(3);
        await rig.StartAttached(2);

        rig.Port.Stop(new StopApp(3, AppId));
        await rig.Settled(7);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(3)], rig.Posted.Skip(5));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "exitAlreadyReported");
    }

    [Fact]
    public async Task Stop_without_a_session_sends_both_facts()
    {
        var rig = new Rig();

        rig.Port.Stop(new StopApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(1)], rig.Posted);
    }

    [Fact]
    public async Task A_second_start_closes_the_first_session_first_and_the_old_exit_stays_silent()
    {
        var rig = new Rig();
        var first = await rig.StartAttached(1);

        var second = await rig.StartAttached(2);

        Assert.True(first.HasExited);
        Assert.False(second.HasExited);
        Assert.Equal(2, rig.Starts.Count);
        await Task.Delay(150, Ct);
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited);
    }

    [Fact]
    public async Task Probe_of_a_live_own_session_reports_its_window_again_without_a_second_log_entry()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(3);

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 1, process.Id), rig.Posted[2]);
        Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
    }

    [Fact]
    public async Task Probe_without_a_session_is_silent_and_does_not_adopt_a_live_client()
    {
        var rig = new Rig();
        rig.Windows.Add(new WindowInfo(777, 700, SdlClass, Visible: true, HasOwner: false));

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await Task.Delay(300, Ct);

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task A_probe_whose_seam_throws_logs_and_stays_silent()
    {
        var rig = new Rig();
        await rig.StartAttached(1);
        rig.ParentsThrow = true;

        var exception = Record.Exception(() => rig.Port.Probe(new ProbeExisting(5, AppId)));
        await rig.WaitLog("moonlightProbeFailed");

        Assert.Null(exception);
        Assert.Equal(2, rig.Posted.Count);
    }

    [Fact]
    public void Renew_and_the_page_commands_publish_nothing_and_log_nothing()
    {
        var rig = new Rig();

        var exception = Record.Exception(() =>
        {
            rig.Port.Renew(new RenewSession(1, AppId));
            rig.Port.SendAction(new SendPageAction(5, AppId, PageActionKey.Up, AdoptionPending: false));
            rig.Port.SendOsk(new SendPageOsk(6, AppId, Active: true, AdoptionPending: false));
            rig.Port.SendBack(new SendPageBack(2, AppId, AdoptionPending: false));
            rig.Port.SendPause(new SendPagePause(3, AppId, AdoptionPending: false));
            rig.Port.SendPrepareClose(new SendPagePrepareClose(4, AppId, AppFailed: false, AdoptionPending: false));
        });

        Assert.Null(exception);
        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task The_host_never_raises_a_window_by_itself()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);
        process.Exit();
        await rig.WaitPosted(3);
        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Equal(0, rig.Windows.RaiseCalls);
    }

    /// <summary>Port with a fake world: every start gives a new process and, for <see cref="StartAttached"/>, an SDL window of the root.</summary>
    internal sealed class Rig
    {
        private readonly object _gate = new();
        private readonly List<IOrchestratorMessage> _posted = [];
        private readonly List<ProcessStartInfo> _starts = [];
        private readonly List<long> _closes = [];
        private readonly List<FakeProcess> _all = [];
        private int _nextPid = FirstPid;
        private FakeProcess? _pendingStart;

        public Rig(TimeSpan? windowTimeout = null)
        {
            Started = Time.GetUtcNow();
            Port = new MoonlightHost(
                Log,
                Post,
                new Dictionary<string, MoonlightApp>(StringComparer.Ordinal) { [AppId] = Pc },
                Windows,
                ParentMap,
                () => ConfiguredExe,
                ProgramFiles,
                path => ExistingFiles is null ? path == DefaultExe : ExistingFiles.Contains(path, StringComparer.OrdinalIgnoreCase),
                Names,
                StartProcess,
                PostClose,
                () => ClientLog,
                Time,
                windowTimeout ?? TimeSpan.FromSeconds(20));
        }

        public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 11, 24, 12, 0, 0, TimeSpan.Zero));

        public DateTimeOffset Started { get; }

        public RecordingLog Log { get; } = new();

        public FakeWindows Windows { get; } = new();

        public List<KeyValuePair<int, int>> Parents { get; } = [];

        public IAppHostPort Port { get; }

        /// <summary>Gets every fact the host posts, in order, after it is recorded (the Orchestrator loop in the loop tests).</summary>
        public Action<IOrchestratorMessage>? Forward { get; set; }

        public string? ConfiguredExe { get; set; }

        /// <summary>Files that exist; <c>null</c> means only the default installation.</summary>
        public string[]? ExistingFiles { get; set; }

        public string[] EnvironmentNames { get; set; } = ["PATH", "MEDIASTATION_DEV_HARNESS"];

        public string[] ClientLog { get; set; } = [];

        public volatile bool StartThrows;

        /// <summary>Fake time the process start takes (a slow <c>Process.Start</c>), advanced inside the start seam.</summary>
        public TimeSpan StartDelay { get; set; }

        public volatile bool EnvironmentThrows;

        public volatile bool ParentsThrow;

        public volatile bool IgnoreClose;

        public volatile bool PostCloseSucceeds = true;

        public IReadOnlyList<IOrchestratorMessage> Posted
        {
            get
            {
                lock (_gate)
                {
                    return _posted.ToArray();
                }
            }
        }

        public IReadOnlyList<ProcessStartInfo> Starts
        {
            get
            {
                lock (_gate)
                {
                    return _starts.ToArray();
                }
            }
        }

        public IReadOnlyList<long> PostedCloses
        {
            get
            {
                lock (_gate)
                {
                    return _closes.ToArray();
                }
            }
        }

        /// <summary>The next start returns this process; its window is added by the caller or by <see cref="StartAttached"/>.</summary>
        public FakeProcess Prepare()
        {
            var process = new FakeProcess(_nextPid);
            lock (_gate)
            {
                _pendingStart = process;
                _all.Add(process);
                _nextPid += 100;
            }

            return process;
        }

        public async Task<FakeProcess> StartAttached(long cmdId)
        {
            var before = Posted.Count;
            var process = Prepare();
            Windows.Add(new WindowInfo(process.Id + 1, process.Id, SdlClass, Visible: true, HasOwner: false));
            Port.Start(new StartApp(cmdId, AppId));
            await WaitPosted(before + 2);
            Assert.Equal(new CommandCompleted(cmdId), Posted[before + 1]);
            return process;
        }

        public async Task WaitLog(string msg)
        {
            var deadline = DateTime.UtcNow + Wait;
            while (!Log.Entries.Any(e => e.Msg == msg))
            {
                if (DateTime.UtcNow > deadline)
                {
                    Assert.Fail($"No log entry {msg}.");
                }

                await Task.Delay(5, Ct);
            }
        }

        public async Task WaitPosted(int count)
        {
            var deadline = DateTime.UtcNow + Wait;
            while (Posted.Count < count)
            {
                if (DateTime.UtcNow > deadline)
                {
                    Assert.Fail($"Expected {count} facts, got: {string.Join(", ", Posted)}.");
                }

                await Task.Delay(5, Ct);
            }
        }

        /// <summary>Moves the fake clock in 100 ms steps (the host's poll interval) until <paramref name="done"/> holds.</summary>
        public async Task AdvanceUntil(Func<bool> done)
        {
            var deadline = DateTime.UtcNow + Wait;
            while (!done())
            {
                if (DateTime.UtcNow > deadline)
                {
                    Assert.Fail($"The condition did not hold; facts: {string.Join(", ", Posted)}.");
                }

                Time.Advance(TimeSpan.FromMilliseconds(100));
                await Task.Delay(2, Ct);
            }
        }

        /// <summary>Moves the fake clock by <paramref name="span"/> in 100 ms steps.</summary>
        public async Task AdvanceFor(TimeSpan span)
        {
            var until = Time.GetUtcNow() + span;
            await AdvanceUntil(() => Time.GetUtcNow() >= until);
        }

        /// <summary>Waits for <paramref name="count"/> facts and gives the background work time for an extra one.</summary>
        public async Task Settled(int count)
        {
            await WaitPosted(count);
            await Task.Delay(150, Ct);
            Assert.Equal(count, Posted.Count);
        }

        private IReadOnlyList<KeyValuePair<int, int>> ParentMap()
        {
            if (ParentsThrow)
            {
                throw new InvalidOperationException("snapshot failed");
            }

            return Parents.ToArray();
        }

        private IEnumerable<string> Names()
        {
            if (EnvironmentThrows)
            {
                throw new InvalidOperationException("environment failed");
            }

            return EnvironmentNames;
        }

        private void Post(IOrchestratorMessage message)
        {
            lock (_gate)
            {
                _posted.Add(message);
            }

            Forward?.Invoke(message);
        }

        private IBrowserProcess? StartProcess(ProcessStartInfo info)
        {
            if (StartThrows)
            {
                throw new InvalidOperationException("start failed");
            }

            if (StartDelay > TimeSpan.Zero)
            {
                Time.Advance(StartDelay);
            }

            lock (_gate)
            {
                _starts.Add(info);
                var process = _pendingStart;
                _pendingStart = null;
                return process;
            }
        }

        private bool PostClose(long hwnd)
        {
            FakeProcess[] processes;
            lock (_gate)
            {
                _closes.Add(hwnd);
                processes = _all.ToArray();
            }

            if (!PostCloseSucceeds)
            {
                return false;
            }

            if (!IgnoreClose)
            {
                // The window of process `pid` has the handle `pid + 1`.
                foreach (var process in processes.Where(p => hwnd == p.Id + 1))
                {
                    process.Exit();
                }
            }

            return true;
        }
    }

    internal sealed class FakeProcess(int id) : IBrowserProcess
    {
        private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _closeCalls;
        private int _killCalls;

        public volatile bool IgnoreKill;

        /// <summary>A wait with a cancellable token (the stop's grace window, not the watcher) throws like a dead process handle.</summary>
        public volatile bool ThrowOnTimedWait;

        public int Id => id;

        public bool HasExited => _exited.Task.IsCompleted;

        public int? ExitCode => HasExited ? 0 : null;

        public int CloseCalls => Volatile.Read(ref _closeCalls);

        public int KillCalls => Volatile.Read(ref _killCalls);

        public Task WaitForExitAsync(CancellationToken cancellationToken) =>
            ThrowOnTimedWait && cancellationToken.CanBeCanceled
                ? throw new InvalidOperationException("no process handle")
                : _exited.Task.WaitAsync(cancellationToken);

        public void CloseMainWindow()
        {
            Interlocked.Increment(ref _closeCalls);
            Exit();
        }

        public void KillTree()
        {
            Interlocked.Increment(ref _killCalls);
            if (!IgnoreKill)
            {
                Exit();
            }
        }

        public void Exit() => _exited.TrySetResult();
    }

    /// <summary>List of windows and a counter of the operations that would raise one (the host has no right to use them, AD-14/15).</summary>
    internal sealed class FakeWindows : IWindowApi
    {
        private readonly object _gate = new();
        private readonly List<WindowInfo> _windows = [];
        private int _raiseCalls;

        public int RaiseCalls => Volatile.Read(ref _raiseCalls);

        public void Add(WindowInfo window)
        {
            lock (_gate)
            {
                _windows.Add(window);
            }
        }

        public IReadOnlyList<WindowInfo> EnumerateTopLevel()
        {
            lock (_gate)
            {
                return _windows.ToArray();
            }
        }

        public bool IsWindow(long hwnd) => true;

        public bool IsIconic(long hwnd) => false;

        public bool IsVisible(long hwnd) => true;

        public bool IsChromiumKiosk(long hwnd) => false;

        public bool ShowAsync(long hwnd, WindowShow show) => Raised();

        public bool RaiseAsync(long hwnd) => Raised();

        public bool ShowOskWindow(long hwnd) => Raised();

        public bool SetForeground(long hwnd) => Raised();

        public bool SimulateAlt() => Raised();

        public bool SetForegroundAttached(long hwnd) => Raised();

        public ForegroundWindow GetForeground() => new(0, 0);

        private bool Raised()
        {
            Interlocked.Increment(ref _raiseCalls);
            return true;
        }
    }
}
