using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using MediaStation.App.Hosts;
using MediaStation.App.Hosts.Browser;
using MediaStation.App.Hosts.Moonlight;
using MediaStation.App.Hosts.Native;
using MediaStation.App.Platform.System;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// <see cref="NativeAppHost"/> (ticket 10.1) through <see cref="IAppHostPort"/>: fake process, windows, clock and log, no system processes. The
/// number and order of facts are checked once the background work settles (<see cref="Rig.Settled"/>).
/// </summary>
public partial class NativeAppHostTests
{
    private const string AppId = "plex";
    private const int FirstPid = 500;
    private const string Exe = @"C:\Apps\Plex\Plex.exe";

    private static readonly NativeApp Plex = new(AppId, AppCategory.Video, "Plex", "plex.png", Exe) { Args = ["--fullscreen", "--tv"] };

    private static readonly TimeSpan Wait = TestWait.HangGuard;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>A condition that never holds ends the loop with an assertion after the fake-time limit, not after a wall-clock limit (DW-434).</summary>
    [Fact]
    public async Task AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit()
    {
        var rig = new Rig();
        var start = rig.Time.GetUtcNow();

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(() => rig.AdvanceUntil(() => false, TimeSpan.FromSeconds(1)));

        Assert.Contains("did not hold within", failure.Message);
        Assert.Equal(TimeSpan.FromSeconds(1), rig.Time.GetUtcNow() - start);
    }

    /// <summary>The real-time waits of the rig take their limit from <see cref="Rig.WallClock"/>, so a test can run them on a fake slow machine (DW-463).</summary>
    [Fact]
    public async Task WaitPosted_fails_when_the_wall_clock_of_the_rig_passes_its_limit()
    {
        var rig = new Rig();
        var wall = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);
        rig.WallClock = () => wall = wall.Add(Wait + TimeSpan.FromSeconds(1));

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(() => rig.WaitPosted(1));

        Assert.Contains("Expected 1 facts", failure.Message);
    }

    [Fact]
    public async Task Start_runs_the_exe_with_the_entry_args_in_its_folder_and_reports_the_window_of_the_root()
    {
        var rig = new Rig();

        var process = await rig.StartAttached(1);

        var info = Assert.Single(rig.Starts);
        Assert.Equal(Exe, info.FileName);
        Assert.Equal(["--fullscreen", "--tv"], info.ArgumentList);
        Assert.Equal(@"C:\Apps\Plex", info.WorkingDirectory);
        Assert.False(info.UseShellExecute);
        Assert.Equal([new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false), new CommandCompleted(1)], rig.Posted);
        var launch = Assert.Single(rig.Log.Entries, e => e.Msg == "appLaunch");
        Assert.Equal(NativeAppHost.Src, launch.Src);
        Assert.Equal(process.Id, launch.Data!["pid"]);
        var attached = Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
        Assert.Equal(NativeAppHost.Src, attached.Src);
        Assert.Equal(process.Id, attached.Data!["rootPid"]);
        Assert.Equal(false, attached.Data["adopted"]);
        Assert.Equal(AppId, attached.Data["appId"]);
    }

    /// <summary>
    /// Ticket 2.6 (E02-REQ-16): the program of the list reaches the start of the host as it is, through the change that <c>addProgram</c> asks to write
    /// (<c>OrchestratorProgramsTests</c>), the file of the preferences and its reader.
    /// </summary>
    [Fact]
    public async Task A_program_of_the_list_starts_with_its_exe_and_args_after_a_write_and_a_read()
    {
        string[] args = ["one", "two words", @"--path=C:\a b\", "say \"hi\""];
        var file = SettingsReducer.Apply([], new OwnProgramPreference("program-00000001", AppCategory.Video, "Plex", Exe, args, null));
        var read = PreferencesReader.Read(file.ToJsonString(), hasTechnicalFile: true);
        var entry = Assert.IsType<NativeApp>(Assert.Single(read.Preferences!.OwnApps));
        var rig = new Rig(entry with { Id = AppId });

        await rig.StartAttached(1);

        var info = Assert.Single(rig.Starts);
        Assert.Equal(Exe, info.FileName);
        Assert.Equal(args, info.ArgumentList);
    }

    /// <summary>Ticket 2.6 (E02-REQ-12): after <c>setProgram</c> the registry has another program under the same id, and the next start runs it.</summary>
    [Fact]
    public async Task A_new_program_of_a_known_tile_is_the_one_that_starts()
    {
        var rig = new Rig();
        rig.Port.SetRegistry(new SetAppRegistry(0) { Entries = [Plex with { Exe = @"C:\Apps\VLC\vlc.exe", Args = ["-f"] }] });

        await rig.StartAttached(1);

        var info = Assert.Single(rig.Starts);
        Assert.Equal(@"C:\Apps\VLC\vlc.exe", info.FileName);
        Assert.Equal(["-f"], info.ArgumentList);
    }

    /// <summary>
    /// Ticket 2.6 (E02-REQ-16): the program gets exactly the arguments of the entry, also with spaces, quotes and backslashes in them. The start of the
    /// host runs a real process without a window: a copy of Windows PowerShell in a folder with a space, which writes its command line to a file.
    /// </summary>
    [Fact]
    public async Task The_program_gets_exactly_the_arguments_of_the_entry()
    {
        var folder = Path.Combine(Path.GetTempPath(), "ms args " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var exe = Path.Combine(folder, "powershell.exe");
            File.Copy(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"), exe);
            var script = Path.Combine(folder, "args.ps1");
            File.WriteAllText(script, "[IO.File]::WriteAllLines((Join-Path $PSScriptRoot 'args.txt'), [Environment]::GetCommandLineArgs())");
            string[] asked = ["one", "two words", @"--path=C:\a b\", "say \"hi\""];
            var rig = new Rig(new NativeApp(AppId, AppCategory.Video, "Args", string.Empty, exe)
            {
                Args = ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, .. asked],
            });
            await rig.StartAttached(1);
            var info = Assert.Single(rig.Starts);
            info.CreateNoWindow = true;

            using var process = Process.Start(info)!;
            await process.WaitForExitAsync(Ct).WaitAsync(TestWait.HangGuard, Ct);

            Assert.Equal(asked, File.ReadAllLines(Path.Combine(folder, "args.txt"))[^asked.Length..]);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Start_of_a_bare_exe_name_leaves_the_working_directory_alone()
    {
        var rig = new Rig(new NativeApp(AppId, AppCategory.Video, "Plex", "plex.png", "notepad.exe"));

        await rig.StartAttached(1);

        var info = Assert.Single(rig.Starts);
        Assert.Equal("notepad.exe", info.FileName);
        Assert.Equal(string.Empty, info.WorkingDirectory);
        Assert.Empty(info.ArgumentList);
    }

    [Fact]
    public async Task The_window_is_picked_from_the_tree_skipping_owned_and_hidden_windows()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.Parents.Add(new(process.Id + 5, process.Id));
        rig.Windows.Add(new WindowInfo(901, process.Id + 5, "Dialog", Visible: true, HasOwner: true));
        rig.Windows.Add(new WindowInfo(902, process.Id + 5, "Splash", Visible: false, HasOwner: false));
        rig.Windows.Add(new WindowInfo(903, process.Id + 999, "Foreign", Visible: true, HasOwner: false));
        rig.Windows.Add(new WindowInfo(904, process.Id + 5, "PlexMain", Visible: true, HasOwner: false));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new AppWindowAttached(AppId, 904, process.Id, Adopted: false), new CommandCompleted(1)], rig.Posted);
    }

    [Fact]
    public async Task A_window_that_appears_later_is_waited_for()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        rig.AddWindow(process.Id);
        await rig.AdvanceUntil(() => rig.Posted.Count >= 2);
        await rig.Settled(2);

        Assert.IsType<AppWindowAttached>(rig.Posted[0]);
        Assert.Equal(new CommandCompleted(1), rig.Posted[1]);
    }

    // AD-25: the router gives every host the whole registry, and each host takes only its own type, also from a later one.
    [Fact]
    public async Task The_host_takes_only_its_own_apps_from_the_whole_registry()
    {
        var rig = new Rig();
        AppEntry[] others =
        [
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp("pc", AppCategory.Game, "PC", "pc.png"),
            new WebsiteApp("site-0a1b2c3d", AppCategory.Video, "Kino", "https://kino.example"),
        ];
        rig.Port.SetRegistry(new SetAppRegistry(0) { Entries = [.. others, Plex] });
        rig.Port.SetRegistry(new SetAppRegistry(0) { Entries = [.. others, Plex, new WebsiteApp("site-ffffffff", AppCategory.Audio, "Radio", "https://radio.example")] });

        rig.Port.Start(new StartApp(1, "netflix"));
        await rig.WaitPosted(1);
        Assert.Equal(new CommandFailed(1, ErrorCode.AppNotRegistered), rig.Posted[0]);
        await rig.StartAttached(2);

        Assert.Single(rig.Starts);
    }

    [Fact]
    public async Task An_unknown_app_fails_the_start_with_its_reason()
    {
        var rig = new Rig();

        rig.Port.Start(new StartApp(1, "other"));
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.AppNotRegistered), rig.Posted[0]);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed");
        Assert.Equal("unknownApp", failed.Data!["reason"]);
        Assert.Equal(LogLevel.Warn, failed.Level);
        Assert.Empty(rig.Starts);
    }

    [Fact]
    public async Task A_start_that_returns_no_process_fails_and_leaves_no_session()
    {
        var rig = new Rig();

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), rig.Posted[0]);
        Assert.Equal("processStartFailed", Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed").Data!["reason"]);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(3);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(1));
    }

    [Fact]
    public async Task A_start_that_throws_fails_the_command_and_nothing_crosses_the_port()
    {
        var rig = new Rig { StartThrows = true };

        var exception = Record.Exception(() => rig.Port.Start(new StartApp(1, AppId)));
        await rig.Settled(1);

        Assert.Null(exception);
        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), rig.Posted[0]);
        Assert.Contains(rig.Log.Entries, e => e.Msg == "nativeCommandFailed" && e.Level == LogLevel.Error);
    }

    /// <summary>F2 (ticket 11.20): the wait for the window takes its limit from <c>startingTimeout</c> (<see cref="HostWindow.Timeout"/>), not from a constant.</summary>
    [Theory]
    [InlineData(30, 20)]
    [InlineData(10, 8)]
    public async Task No_window_in_the_configured_time_kills_the_tree_and_fails_without_an_exit_fact(int startingTimeout, int expectedSeconds)
    {
        var rig = new Rig(windowTimeout: HostWindow.Timeout(startingTimeout));
        var process = rig.Prepare();
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.WindowNotFound), rig.Posted[0]);
        Assert.Equal("windowTimeout", Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed").Data!["reason"]);
        Assert.Equal(1, process.KillCalls);
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited or AppWindowAttached);
        var elapsed = rig.Time.GetUtcNow() - rig.Started;
        Assert.True(
            elapsed >= TimeSpan.FromSeconds(expectedSeconds) && elapsed < TimeSpan.FromSeconds(expectedSeconds + 1),
            $"elapsed {elapsed}, the failure must come {expectedSeconds} s after the command, before the {startingTimeout} s Starting deadline");
    }

    /// <summary>F2: the limit counts from the arrival of <c>StartApp</c>, so a slow <c>Process.Start</c> is inside it.</summary>
    [Fact]
    public async Task The_window_timeout_counts_from_the_start_command_and_not_from_the_process_start()
    {
        var rig = new Rig(windowTimeout: TimeSpan.FromSeconds(8)) { StartDelay = TimeSpan.FromSeconds(3) };
        rig.Prepare();
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.WindowNotFound), rig.Posted[0]);
        var elapsed = rig.Time.GetUtcNow() - rig.Started;
        Assert.True(elapsed >= TimeSpan.FromSeconds(8) && elapsed < TimeSpan.FromSeconds(9), $"elapsed {elapsed}, the 3 s start must not extend the wait");
    }

    /// <summary>F2, the restart: the stop of the old session (5 s grace, then the kill) comes out of the same 20 s, and the failure is <c>WindowNotFound</c> before the 30 s <c>Starting</c> deadline.</summary>
    [Fact]
    public async Task A_restart_with_a_slow_stop_of_the_old_session_fails_20_seconds_after_the_second_command()
    {
        var rig = new Rig();
        var first = await rig.StartAttached(1);
        rig.IgnoreClose = true;
        rig.Prepare();
        var commandAt = rig.Time.GetUtcNow();

        rig.Port.Start(new StartApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 3);
        await rig.Settled(3);

        Assert.Equal(new CommandFailed(2, ErrorCode.WindowNotFound), rig.Posted[2]);
        var elapsed = rig.Time.GetUtcNow() - commandAt;
        Assert.True(elapsed >= TimeSpan.FromSeconds(20) && elapsed < TimeSpan.FromSeconds(21), $"elapsed {elapsed} since the second command");
        Assert.Equal(1, first.KillCalls);
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited);
    }

    /// <summary>Ticket 3.5 (DW-385): a restart closes a stubborn old session within the window limit, so a short limit still leaves time for the new window.</summary>
    [Fact]
    public async Task A_restart_with_a_short_window_limit_shortens_the_close_of_the_old_session()
    {
        var rig = new Rig(windowTimeout: TimeSpan.FromSeconds(4));
        var first = await rig.StartAttached(1);
        rig.IgnoreClose = true;
        var second = rig.Prepare();
        rig.AddWindow(second.Id);
        var deadline = rig.Time.GetUtcNow() + TimeSpan.FromSeconds(4);

        rig.Port.Start(new StartApp(2, AppId));
        rig.Time.StepUntil(() => rig.Posted.Contains(new CommandCompleted(2)), deadline, () => $"facts: {string.Join(", ", rig.Posted)}.");

        Assert.True(rig.Time.GetUtcNow() < deadline, "the restart passed the window limit");
        Assert.Equal(1, first.KillCalls);
        Assert.False(second.HasExited);
    }

    /// <summary>F2: a window that is there when the wait runs out is attached by the last search, not killed as <c>windowTimeout</c>.</summary>
    [Fact]
    public async Task A_window_present_when_the_wait_runs_out_is_attached_and_not_killed()
    {
        // The start uses up the whole budget, so the wait loop never searches; only the last look can find the window.
        var rig = new Rig(windowTimeout: TimeSpan.FromSeconds(2)) { StartDelay = TimeSpan.FromSeconds(3) };
        var process = rig.Prepare();
        rig.AddWindow(process.Id);
        rig.Port.Start(new StartApp(1, AppId));

        await rig.Settled(2);

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false), rig.Posted[0]);
        Assert.Equal(new CommandCompleted(1), rig.Posted[1]);
        Assert.Equal(0, process.KillCalls);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "nativeStartFailed");
    }

    [Fact]
    public async Task A_process_exiting_before_its_window_fails_the_start_at_once()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        process.Exit();
        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.WindowNotFound), rig.Posted[0]);
        Assert.Equal("exitedBeforeWindow", Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed").Data!["reason"]);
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
        Assert.Equal("stoppedDuringStart", Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed").Data!["reason"]);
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
        await rig.AdvanceUntil(() => rig.Posted.Count >= 3);
        await rig.Settled(3);

        var warning = Assert.Single(rig.Log.Entries, e => e.Msg == "processKillTimedOut");
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal(NativeAppHost.Src, warning.Src);
        Assert.Equal(process.Id, warning.Data!["pid"]);
        Assert.Equal(5.0, warning.Data["timeoutSeconds"]);
        Assert.Equal([new CommandFailed(2, ErrorCode.Unexpected)], rig.Posted.Skip(2));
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

    /// <summary>Ticket 2.12 (BUG-02): Windows denies the read of a process it protects (pid 4, System), and an unknown state is not an end.</summary>
    [Fact]
    public void A_process_that_windows_does_not_let_read_is_not_reported_as_ended()
    {
        using var process = new SystemHostProcess(Process.GetProcessById(4));

        Assert.False(process.HasExited);
    }

    // Ticket 2.12: the wait of the real process when Windows refuses it (the read is allowed, the wait is not).
    private static Task RefusedWait(CancellationToken cancellationToken) => Task.FromException(new Win32Exception(5));

    [Fact]
    public async Task A_refused_wait_reads_the_end_until_the_process_has_ended()
    {
        var reads = 0;

        await SystemHostProcess.WaitOrReadExitAsync(RefusedWait, () => ++reads == 3, Ct);

        Assert.Equal(3, reads);
    }

    [Fact]
    public async Task A_refused_wait_ends_with_the_cancellation_while_the_process_runs()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => SystemHostProcess.WaitOrReadExitAsync(RefusedWait, static () => false, cancel.Token));
    }

    [Fact]
    public async Task A_refused_wait_lets_a_read_that_throws_go_to_the_caller()
    {
        var failure = await Assert.ThrowsAsync<Win32Exception>(
            () => SystemHostProcess.WaitOrReadExitAsync(RefusedWait, static () => throw new Win32Exception(6), Ct));

        Assert.Equal(6, failure.NativeErrorCode);
    }

    [Fact]
    public async Task A_wait_that_works_reads_nothing()
    {
        var reads = 0;

        await SystemHostProcess.WaitOrReadExitAsync(static _ => Task.CompletedTask, () => ++reads > 0, Ct);

        Assert.Equal(0, reads);
    }

    [Fact]
    public async Task A_process_exiting_on_its_own_reports_one_exit_with_its_cause()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);

        process.Exit();
        await rig.Settled(3);

        Assert.Equal(new ProcessExited(AppId, 0), rig.Posted[2]);
        var exited = Assert.Single(rig.Log.Entries, e => e.Msg == "processExited");
        Assert.Equal("exit", exited.Data!["cause"]);
    }

    /// <summary>Ticket 2.5 (AD-31): the exit code goes into the fact, so a normal end is told from a failure; an adopted process reports it too.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_exit_fact_carries_the_exit_code_of_the_process(bool adopted)
    {
        var rig = new Rig();
        FakeProcess process;
        if (adopted)
        {
            process = rig.Adoptable(700);
            rig.Port.Probe(new ProbeExisting(1, AppId));
        }
        else
        {
            process = rig.Prepare();
            rig.AddWindow(process.Id);
            rig.Port.Start(new StartApp(1, AppId));
        }

        await rig.WaitPosted(adopted ? 1 : 2);

        process.Code = 7;
        process.Exit();
        await rig.WaitPosted(adopted ? 2 : 3);

        Assert.Equal(new ProcessExited(AppId, 7), rig.Posted[^1]);
    }

    /// <summary>Ticket 2.5 (DW-386): a missing file is a state of the tile with one info entry; every other error of the start stays a failure.</summary>
    [Theory]
    [InlineData(2, ErrorCode.ClientNotFound)]
    [InlineData(3, ErrorCode.ClientNotFound)]
    [InlineData(5, ErrorCode.Unexpected)]
    public async Task Start_error_of_windows_tells_a_missing_file_from_another_error(int win32Error, ErrorCode expected)
    {
        var rig = new Rig { StartException = new System.ComponentModel.Win32Exception(win32Error) };

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, expected), Assert.Single(rig.Posted));
        if (expected == ErrorCode.ClientNotFound)
        {
            var entry = Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed");
            Assert.Equal((LogLevel.Info, "exeNotFound"), (entry.Level, entry.Data!["reason"]));
            Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        }
        else
        {
            Assert.Contains(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        }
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

    /// <summary>An exit the watcher reported must not silence the <c>ProcessExited</c> of the next process of the same app (the flag is cleared by a new session).</summary>
    [Fact]
    public async Task A_stop_of_a_relaunched_app_reports_its_exit_after_an_earlier_self_exit()
    {
        var rig = new Rig();
        var first = await rig.StartAttached(1);
        first.Exit();
        await rig.WaitPosted(3);
        Assert.Equal(new ProcessExited(AppId, 0), rig.Posted[2]);
        await rig.StartAttached(2);

        rig.Port.Stop(new StopApp(3, AppId));
        await rig.Settled(7);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(3)], rig.Posted.Skip(5));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "exitAlreadyReported");
    }

    [Fact]
    public async Task A_stop_of_an_adopted_app_reports_its_exit_after_an_earlier_self_exit()
    {
        var rig = new Rig();
        var first = await rig.StartAttached(1);
        first.Exit();
        await rig.WaitPosted(3);
        rig.Adoptable(700);
        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.WaitPosted(4);
        Assert.Equal(700, ((AppWindowAttached)rig.Posted[3]).RootPid);

        rig.Port.Stop(new StopApp(6, AppId));
        await rig.Settled(6);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(6)], rig.Posted.Skip(4));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "exitAlreadyReported");
    }

    [Fact]
    public async Task Stop_without_a_session_sends_both_facts()
    {
        var rig = new Rig();

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(2);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted);
        Assert.Empty(rig.PostedCloses);
    }

    [Fact]
    public async Task A_second_start_closes_the_first_session_first_and_the_old_exit_stays_silent()
    {
        var rig = new Rig();
        var first = await rig.StartAttached(1);

        var second = await rig.StartAttached(2);

        Assert.NotEqual(first.Id, second.Id);
        Assert.True(first.HasExited);
        Assert.Equal(2, rig.Starts.Count);
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited);
        Assert.Equal(new AppWindowAttached(AppId, second.Id + 1, second.Id, Adopted: false), rig.Posted[2]);
    }

    [Fact]
    public async Task Probe_adopts_the_root_of_a_live_process_with_the_same_exe_path()
    {
        var rig = new Rig();
        var root = rig.Adoptable(700, withWindow: false);
        rig.AddProcess(701);
        rig.Parents.Add(new(701, 700));
        rig.Windows.Add(new WindowInfo(7010, 701, "PlexWindow", Visible: true, HasOwner: false));

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(1);

        Assert.Equal(new AppWindowAttached(AppId, 7010, 700, Adopted: true), rig.Posted[0]);
        var attached = Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
        Assert.Equal(true, attached.Data!["adopted"]);
        Assert.Equal(700, attached.Data["rootPid"]);

        root.Exit();
        await rig.Settled(2);
        Assert.Equal(new ProcessExited(AppId, 0), rig.Posted[1]);
    }

    [Fact]
    public async Task Probe_matches_the_path_without_regard_to_case_and_path_form()
    {
        var rig = new Rig();
        rig.Adoptable(700, @"c:\apps\plex\..\Plex\PLEX.EXE");

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(1);

        Assert.Equal(700, ((AppWindowAttached)rig.Posted[0]).RootPid);
    }

    [Fact]
    public async Task An_adopted_session_stops_like_a_started_one()
    {
        var rig = new Rig();
        var root = rig.Adoptable(700);
        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(1);

        rig.Port.Stop(new StopApp(6, AppId));
        await rig.Settled(3);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(6)], rig.Posted.Skip(1));
        Assert.Equal([7001L], rig.PostedCloses);
        Assert.True(root.HasExited);
    }

    [Fact]
    public async Task Probe_is_silent_without_a_live_process_of_that_path()
    {
        var rig = new Rig();
        rig.AddProcess(700, @"C:\Other\Plex.exe");
        rig.Windows.Add(new WindowInfo(7000, 700, "Other", Visible: true, HasOwner: false));

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(0);

        Assert.Empty(rig.Posted);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "appWindowAttached");
    }

    [Fact]
    public async Task Probe_is_silent_when_the_matching_process_has_no_window_or_cannot_be_opened()
    {
        var rig = new Rig();
        rig.AddProcess(700);
        rig.AddProcess(710);
        rig.Windows.Add(new WindowInfo(7100, 710, "Plex", Visible: true, HasOwner: false));

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(0);

        Assert.Empty(rig.Posted);
    }

    [Fact]
    public async Task Probe_is_silent_for_a_relative_exe_that_names_no_file_and_for_an_unknown_app()
    {
        var rig = new Rig(new NativeApp(AppId, AppCategory.Video, "Plex", "plex.png", "Plex.exe"));
        rig.Adoptable(700, @"C:\Apps\Plex\Plex.exe");

        rig.Port.Probe(new ProbeExisting(5, AppId));
        rig.Port.Probe(new ProbeExisting(6, "other"));
        await rig.Settled(0);

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task Probe_of_a_live_own_session_reports_its_window_again_without_a_second_log_entry()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(3);

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false), rig.Posted[2]);
        Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
    }

    [Fact]
    public async Task A_probe_whose_seam_throws_logs_and_stays_silent()
    {
        var rig = new Rig { ImagePathsThrow = true };

        var exception = Record.Exception(() => rig.Port.Probe(new ProbeExisting(5, AppId)));
        await rig.WaitLog("nativeProbeFailed");

        Assert.Null(exception);
        Assert.Empty(rig.Posted);
    }

    [Fact]
    public void Renew_and_the_page_commands_publish_nothing_and_log_nothing()
    {
        var rig = new Rig();

        var exception = Record.Exception(() =>
        {
            rig.Port.Renew(new RenewSession(1, AppId));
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

    /// <summary>F1 (ticket 11.20): a live process of the entry is adopted at the start instead of starting a second one.</summary>
    [Fact]
    public async Task Start_with_a_live_process_of_the_app_reports_it_and_starts_no_second_one()
    {
        var rig = new Rig();
        rig.Adoptable(700);

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new AppWindowAttached(AppId, 7001, 700, Adopted: true), new CommandCompleted(1)], rig.Posted);
        Assert.Empty(rig.Starts);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "appLaunch");
        var attached = Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
        Assert.Equal(true, attached.Data!["adopted"]);
        Assert.Equal(700, attached.Data["rootPid"]);
    }

    [Fact]
    public async Task Start_after_an_adopting_probe_reports_the_same_window_without_a_second_search()
    {
        var rig = new Rig();
        rig.Adoptable(700);
        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(1);

        rig.Port.Start(new StartApp(2, AppId));
        await rig.Settled(3);

        Assert.Equal([new AppWindowAttached(AppId, 7001, 700, Adopted: true), new CommandCompleted(2)], rig.Posted.Skip(1));
        Assert.Equal(1, rig.ImagePathCalls);
        Assert.Empty(rig.Starts);
    }

    [Fact]
    public async Task Start_after_an_adoption_whose_window_is_gone_starts_a_new_process_and_closes_the_old_one()
    {
        var rig = new Rig();
        var old = rig.Adoptable(700);
        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(1);
        rig.Windows.Remove(7001);

        var started = await rig.StartAttached(2);

        Assert.Equal([new AppWindowAttached(AppId, started.Id + 1, started.Id, Adopted: false), new CommandCompleted(2)], rig.Posted.Skip(1));
        Assert.Single(rig.Starts);
        Assert.True(old.HasExited);
        Assert.Equal(1, rig.ImagePathCalls);
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited);
    }

    [Fact]
    public async Task Start_with_a_live_process_without_a_window_starts_a_new_one()
    {
        var rig = new Rig();
        rig.Adoptable(700, withWindow: false);

        var started = await rig.StartAttached(1);

        Assert.Equal(new AppWindowAttached(AppId, started.Id + 1, started.Id, Adopted: false), rig.Posted[0]);
        Assert.Single(rig.Starts);
        Assert.Single(rig.Log.Entries, e => e.Msg == "appLaunch");
        Assert.Equal(false, Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached").Data!["adopted"]);
    }

    [Fact]
    public async Task Start_whose_search_throws_logs_the_error_and_starts_a_new_process()
    {
        var rig = new Rig { ImagePathsThrow = true };

        await rig.StartAttached(1);

        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "nativeAdoptionSearchFailed");
        Assert.Equal(LogLevel.Error, failed.Level);
        Assert.Equal(AppId, failed.Data!["appId"]);
        Assert.Single(rig.Starts);
        Assert.IsType<CommandCompleted>(rig.Posted[1]);
    }

    /// <summary>DW-390: a relative <c>exe</c> of a live app is found on the disk, so OK returns to that app and starts nothing.</summary>
    [Fact]
    public async Task Start_of_a_relative_exe_with_a_live_process_starts_no_second_one()
    {
        var rig = new Rig(new NativeApp(AppId, AppCategory.Video, "Plex", "plex.png", "Plex.exe")) { FindExe = static _ => Exe };
        rig.Adoptable(700);
        var spare = rig.Prepare();
        rig.AddWindow(spare.Id);

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Empty(rig.Starts);
        Assert.Equal([new AppWindowAttached(AppId, 7001, 700, Adopted: true), new CommandCompleted(1)], rig.Posted);
    }

    /// <summary>DW-390: the startup probe adopts the live process of a relative <c>exe</c> too.</summary>
    [Fact]
    public async Task Probe_adopts_the_live_process_of_a_relative_exe()
    {
        var rig = new Rig(new NativeApp(AppId, AppCategory.Video, "Plex", "plex.png", "Plex.exe")) { FindExe = static _ => Exe };
        rig.Adoptable(700);

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(1);

        Assert.Equal([new AppWindowAttached(AppId, 7001, 700, Adopted: true)], rig.Posted);
    }

    /// <summary>Ticket 3.5 (DW-320): a Stop between the window the start found and its report: no fact of a window follows.</summary>
    [Fact]
    public async Task A_stop_between_the_window_and_its_report_leaves_no_window_fact()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.AddWindow(process.Id);
        var stopped = 0;
        rig.ReadElevated = _ =>
        {
            if (Interlocked.Exchange(ref stopped, 1) == 0)
            {
                rig.Port.Stop(new StopApp(2, AppId));
                TestWait.Until(() => rig.Posted.Contains(new CommandCompleted(2)), () => "The stop did not complete.");
            }

            return null;
        };

        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitPosted(3);
        await Task.Delay(150, Ct);

        Assert.DoesNotContain(rig.Posted, m => m is AppWindowAttached);
        Assert.Single(rig.Posted, m => m is ProcessExited);
        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), Assert.Single(rig.Posted, m => m is CommandFailed));
        Assert.Equal("stoppedDuringStart", Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed").Data!["reason"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "appWindowAttached");
        Assert.True(process.HasExited);
    }

    /// <summary>Ticket 3.5 (DW-387): the guard of the process wrapper swallows also the exception of a tree kill, which a test cannot get from Windows.</summary>
    [Theory]
    [InlineData(typeof(AggregateException))]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(System.ComponentModel.Win32Exception))]
    public void The_process_wrapper_swallows_what_windows_throws_for_a_process(Type thrown)
    {
        var failure = (Exception)Activator.CreateInstance(thrown)!;

        Assert.Null(Record.Exception(() => SystemHostProcess.IgnoreRefusal(() => throw failure)));
    }

    /// <summary>Ticket 3.5 (DW-391): the release of the process object ends nothing and its wrapper stays safe to call.</summary>
    [Fact]
    public async Task A_released_process_keeps_running_and_its_wrapper_does_not_throw()
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
        };
        info.ArgumentList.Add("/c");
        info.ArgumentList.Add("set /p line= & exit 3");
        using var child = Process.Start(info)!;
        try
        {
            var opened = SystemHostProcess.Open(child.Id);
            Assert.NotNull(opened);

            opened.Dispose();
            _ = opened.HasExited;
            Assert.Null(opened.ExitCode);
            opened.CloseMainWindow();
            opened.KillTree();

            Assert.False(child.HasExited);
            await child.StandardInput.WriteLineAsync();
            await child.WaitForExitAsync(Ct).WaitAsync(TestWait.HangGuard, Ct);
            Assert.Equal(3, child.ExitCode);
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill(entireProcessTree: true);
            }
        }
    }

    /// <summary>E02-REQ-18: a process that the host opens by its PID, as at an adoption, still gives its exit code after it ends.</summary>
    [Fact]
    public async Task A_process_opened_by_its_pid_gives_its_exit_code()
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
        };
        info.ArgumentList.Add("/c");
        info.ArgumentList.Add("set /p line= & exit 3");
        using var child = Process.Start(info)!;
        try
        {
            var opened = SystemHostProcess.Open(child.Id);
            Assert.NotNull(opened);

            await child.StandardInput.WriteLineAsync();
            await opened.WaitForExitAsync(Ct).WaitAsync(TestWait.HangGuard, Ct);

            Assert.Equal(3, opened.ExitCode);
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill(entireProcessTree: true);
            }
        }
    }

    [Fact]
    public async Task Start_of_a_relative_exe_that_names_no_file_does_not_search()
    {
        var rig = new Rig(new NativeApp(AppId, AppCategory.Video, "Plex", "plex.png", "Plex.exe"));
        rig.Adoptable(700, @"C:\Apps\Plex\Plex.exe");

        await rig.StartAttached(1);

        Assert.Equal(0, rig.ImagePathCalls);
        Assert.Single(rig.Starts);
    }

    /// <summary>The probe holds at its snapshot, the start finds and adopts the process: the probe then loses the registration and stays silent.</summary>
    [Fact]
    public async Task A_start_that_adopts_while_a_probe_is_still_searching_gives_one_session_and_one_fact_per_command()
    {
        var rig = new Rig { BlockFirstImagePaths = true };
        rig.Adoptable(700);
        rig.Port.Probe(new ProbeExisting(5, AppId));
        Assert.True(rig.ImagePathsEntered.Wait(Wait, Ct));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);
        rig.ReleaseImagePaths.Set();
        await Task.Delay(200, Ct);

        Assert.Equal([new AppWindowAttached(AppId, 7001, 700, Adopted: true), new CommandCompleted(1)], rig.Posted);
        Assert.Empty(rig.Starts);
        Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
    }

    /// <summary>
    /// The start holds in the image paths while it searches, the probe adopts the same process first, then the start is released: its registration
    /// loses, so the start must report the probe's session through the fallback and start nothing.
    /// </summary>
    [Fact]
    public async Task A_probe_that_adopts_while_a_start_is_searching_gives_the_start_that_session_and_no_process_start()
    {
        var rig = new Rig { BlockFirstImagePaths = true };
        var adopted = rig.Adoptable(700);

        rig.Port.Start(new StartApp(1, AppId));
        Assert.True(rig.ImagePathsEntered.Wait(Wait, Ct));
        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.WaitPosted(1);
        rig.ReleaseImagePaths.Set();
        await rig.WaitCompleted(1);

        Assert.Equal(
            [
                new AppWindowAttached(AppId, 7001, 700, Adopted: true),
                new AppWindowAttached(AppId, 7001, 700, Adopted: true),
                new CommandCompleted(1),
            ],
            rig.Posted);
        Assert.Empty(rig.Starts);
        Assert.Empty(rig.PostedCloses);
        Assert.False(adopted.HasExited);
    }

    /// <summary>
    /// A probe and a start race for the same live process. Every check holds for any thread order and for a probe that ends after the start's
    /// <see cref="CommandCompleted"/>: the probe starts nothing, closes nothing and completes no command, so the test waits for state, not time.
    /// </summary>
    [Fact]
    public async Task A_probe_racing_a_start_gives_one_session_and_no_process_start()
    {
        for (var round = 0; round < 50; round++)
        {
            var rig = new Rig();
            var adopted = rig.Adoptable(700);

            var probe = Task.Run(() => rig.Port.Probe(new ProbeExisting(5, AppId)), Ct);
            var start = Task.Run(() => rig.Port.Start(new StartApp(1, AppId)), Ct);
            await Task.WhenAll(probe, start);
            await rig.WaitCompleted(1);

            Assert.Empty(rig.Starts);
            Assert.Empty(rig.PostedCloses);
            Assert.DoesNotContain(rig.Posted, m => m is CommandFailed);
            Assert.Single(rig.Posted, m => m is CommandCompleted);
            Assert.All(rig.Posted.OfType<AppWindowAttached>(), m => Assert.Equal(new AppWindowAttached(AppId, 7001, 700, Adopted: true), m));
            Assert.InRange(rig.Posted.OfType<AppWindowAttached>().Count(), 1, 2);
            Assert.False(adopted.HasExited);
        }
    }

    // Ticket 2.10 (E02-REQ-20): `elevated` of the fact, read from the process that owns the window, only from false to true within one run.

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task The_start_reports_elevated_of_the_process_of_the_window(bool? elevated)
    {
        var rig = new Rig { ReadElevated = _ => elevated };

        var process = await rig.StartAttached(1);

        Assert.Equal([new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false, elevated), new CommandCompleted(1)], rig.Posted);
        AssertElevatedEntries(rig, elevated == true ? 1 : 0);
    }

    [Fact]
    public async Task The_adoption_reads_the_process_of_the_window_and_not_the_root()
    {
        var read = new List<int>();
        var rig = new Rig();
        rig.ReadElevated = pid =>
        {
            read.Add(pid);
            return pid == 701;
        };
        rig.Adoptable(700, withWindow: false);
        rig.Parents.Add(new(701, 700));
        rig.Windows.Add(new WindowInfo(7011, 701, "PlexWindow", Visible: true, HasOwner: false));

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(1);

        Assert.Equal([new AppWindowAttached(AppId, 7011, 700, Adopted: true, true)], rig.Posted);
        Assert.Equal([701], read);
        AssertElevatedEntries(rig, 1);
    }

    [Theory]
    [InlineData(false, true, true, 1)]
    [InlineData(null, true, true, 1)]
    [InlineData(true, false, true, 1)]
    [InlineData(true, null, true, 1)]
    [InlineData(false, null, false, 0)]
    public async Task A_repeated_report_of_the_run_changes_elevated_only_from_false_to_true(bool? first, bool? second, bool reported, int entries)
    {
        var next = first;
        var rig = new Rig { ReadElevated = _ => next };
        var process = await rig.StartAttached(1);
        next = second;

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(3);

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false, reported), rig.Posted[2]);
        AssertElevatedEntries(rig, entries);
    }

    // The slow report read `false` before the fast one read `true`; its fact goes out last and must not take the value back.
    [Fact]
    public async Task A_slow_report_that_read_false_does_not_take_back_the_value_of_a_faster_one()
    {
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        var reads = 0;
        var rig = new Rig();
        var process = await rig.StartAttached(1);
        rig.ReadElevated = _ =>
        {
            if (Interlocked.Increment(ref reads) > 1)
            {
                return true;
            }

            entered.Set();
            Assert.True(release.Wait(TimeSpan.FromSeconds(30)));
            return false;
        };

        rig.Port.Probe(new ProbeExisting(5, AppId));
        Assert.True(entered.Wait(TimeSpan.FromSeconds(30), Ct));
        rig.Port.Probe(new ProbeExisting(6, AppId));
        await rig.Settled(3);
        release.Set();
        await rig.Settled(4);

        var fact = new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false, true);
        Assert.Equal([fact, fact], rig.Posted.Skip(2));
        AssertElevatedEntries(rig, 1);
    }

    [Fact]
    public async Task A_read_of_the_token_that_throws_gives_no_value_and_the_start_succeeds()
    {
        var rig = new Rig { ReadElevated = static _ => throw new InvalidOperationException("token read failed") };

        var process = await rig.StartAttached(1);

        Assert.Equal([new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false), new CommandCompleted(1)], rig.Posted);
        AssertElevatedEntries(rig, 0);
        var entry = Assert.Single(rig.Log.Entries, e => e.Msg == "elevationReadFailed");
        Assert.Equal(AppId, entry.Data!["appId"]);
    }

    [Fact]
    public async Task A_new_start_reads_elevated_again()
    {
        var next = true;
        var rig = new Rig { ReadElevated = _ => next };
        await rig.StartAttached(1);
        rig.Port.Stop(new StopApp(2, AppId));
        await rig.WaitCompleted(2);
        next = false;

        var process = await rig.StartAttached(3);

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false, false), rig.Posted[^2]);
        AssertElevatedEntries(rig, 1);
    }

    // A start of a live program has two paths: the start finds it, or an earlier probe adopted it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_start_that_finds_a_live_program_reports_elevated_of_it(bool probedFirst)
    {
        var rig = new Rig { ReadElevated = _ => true };
        rig.Adoptable(700);
        if (probedFirst)
        {
            rig.Port.Probe(new ProbeExisting(5, AppId));
            await rig.Settled(1);
        }

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(probedFirst ? 3 : 2);

        Assert.Equal(
            [new AppWindowAttached(AppId, 7001, 700, Adopted: true, true), new CommandCompleted(1)],
            rig.Posted.TakeLast(2));
        Assert.Empty(rig.Starts);
        AssertElevatedEntries(rig, 1);
    }

    // The entry names the app only: no path, arguments or name of the program.
    private static void AssertElevatedEntries(Rig rig, int count)
    {
        var entries = rig.Log.Entries.Where(e => e.Msg == "programElevated").ToArray();
        Assert.Equal(count, entries.Length);
        Assert.All(entries, entry =>
        {
            Assert.Equal(LogLevel.Warn, entry.Level);
            Assert.Equal(NativeAppHost.Src, entry.Src);
            Assert.Equal([new KeyValuePair<string, object?>("appId", AppId)], entry.Data!);
        });
    }

    // Ticket 2.11 (BUG-01, BUG-05): a tile adopts only the process with its own arguments, the same ones in the same order.
    [Theory]
    [InlineData("--fullscreen|--tv", "--profile x")]
    [InlineData("--fullscreen|--tv", "--tv --fullscreen")]
    [InlineData("--fullscreen|--tv", "--Fullscreen --tv")]
    [InlineData("--fullscreen|--tv", "")]
    [InlineData("", "--fullscreen --tv")]
    public async Task Probe_leaves_a_process_with_other_arguments_alone(string entryArgs, string processArgs)
    {
        var rig = new Rig(Program(Exe, entryArgs.Split('|', StringSplitOptions.RemoveEmptyEntries)));
        rig.Adoptable(700, commandLine: $"\"{Exe}\" {processArgs}");

        await rig.ProbeAndSearch();

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task Start_beside_a_process_with_other_arguments_starts_the_program()
    {
        var rig = new Rig();
        rig.Adoptable(700, commandLine: $"\"{Exe}\" --profile x");

        var process = await rig.StartAttached(1);

        Assert.Single(rig.Starts);
        Assert.Equal([new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false), new CommandCompleted(1)], rig.Posted);
    }

    // E02-REQ-13: a tile that did not adopt the process closes nothing of it.
    [Fact]
    public async Task Stop_does_not_close_a_process_with_other_arguments()
    {
        var rig = new Rig();
        var other = rig.Adoptable(700, commandLine: $"\"{Exe}\" --profile x");
        await rig.ProbeAndSearch();

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.WaitCompleted(2);

        Assert.Empty(rig.PostedCloses);
        Assert.False(other.HasExited);
        Assert.Equal(0, other.KillCalls);
    }

    // Without the quotes, "two words" is two arguments: the first process has another list, although its line has the same text.
    [Fact]
    public async Task The_process_with_the_same_arguments_with_spaces_and_quotes_is_the_one_adopted()
    {
        var rig = new Rig(Program(Exe, "two words", "say \"hi\""));
        rig.Adoptable(700, commandLine: $"\"{Exe}\" two words \"say \\\"hi\\\"\"");
        rig.Adoptable(710, commandLine: $"\"{Exe}\" \"two words\" \"say \\\"hi\\\"\"");

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new AppWindowAttached(AppId, 7101, 710, Adopted: true), new CommandCompleted(1)], rig.Posted);
        Assert.Empty(rig.Starts);
    }

    // BUG-02: with no arguments in the entry, a line that reads as "no arguments" by mistake would be a match.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_process_without_a_readable_command_line_is_not_adopted(bool blankLine)
    {
        var rig = new Rig(Program(Exe));
        if (!blankLine)
        {
            rig.SplitArguments = static _ => null;
        }

        rig.Adoptable(700, commandLine: blankLine ? string.Empty : $"\"{Exe}\"");

        await rig.ProbeAndSearch();

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    // BUG-02: WMI leaves out a process whose command line it cannot read; its window alone makes it no candidate.
    [Fact]
    public async Task A_process_missing_from_the_process_list_is_not_adopted()
    {
        var rig = new Rig(Program(Exe));
        rig.Adoptable(700);
        rig.Processes.Clear();

        await rig.ProbeAndSearch();

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    // BUG-03: the browser of a page tile and of Netflix is one of these; the entry has the very same arguments.
    [Theory]
    [InlineData(@"--user-data-dir=C:\MS\data\profiles\netflix")]
    [InlineData(@"--User-Data-Dir=c:\ms\DATA\Profiles\site-0a1b2c3d\")]
    [InlineData(@"--user-data-dir=C:\MS\data\other\..\profiles\netflix")]
    [InlineData(@"--user-data-dir=C:\MS\data\profiles")]
    public async Task A_browser_with_a_profile_of_MediaStation_is_not_adopted(string profile)
    {
        const string Edge = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";
        var rig = new Rig(Program(Edge, profile));
        rig.Adoptable(700, Edge);

        await rig.ProbeAndSearch();

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task The_Moonlight_client_is_not_adopted_while_the_registry_has_a_moonlight_entry()
    {
        // The entry names the client in another letter case than the settings do.
        var client = Program(Rig.MoonlightClient.ToUpperInvariant());
        var rig = new Rig(client);
        rig.Port.SetRegistry(new SetAppRegistry(0) { Entries = [client, new MoonlightApp("moonlight", AppCategory.Game, "PC", "pc.png")] });
        rig.Adoptable(700, Rig.MoonlightClient);

        await rig.ProbeAndSearch();

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    // AD-29: the user picks another Moonlight while MediaStation runs; the host asks for the client each time.
    [Fact]
    public async Task The_Moonlight_client_that_the_user_picked_later_is_not_adopted()
    {
        const string picked = @"C:\Test\Portable\Moonlight.exe";
        var client = Program(picked);
        var rig = new Rig(client);
        rig.Port.SetRegistry(new SetAppRegistry(0) { Entries = [client, new MoonlightApp("moonlight", AppCategory.Game, "PC", "pc.png")] });
        rig.Client = () => picked;
        rig.Adoptable(700, picked);

        await rig.ProbeAndSearch();

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    // BUG-04: a stop of the desktop would take the taskbar with it. Without a known desktop no explorer.exe is safe.
    [Theory]
    [InlineData(@"C:\Windows\explorer.exe", 700)]
    [InlineData(@"C:\Windows\explorer.exe", null)]
    [InlineData(@"C:\WINDOWS\Explorer.EXE", null)]
    public async Task The_desktop_is_not_adopted(string exe, int? desktopShellPid)
    {
        var rig = new Rig(Program(exe)) { DesktopShellPid = desktopShellPid };
        rig.Adoptable(700, @"C:\WINDOWS\Explorer.EXE");

        await rig.ProbeAndSearch();

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    // BUG-04: a stop kills the tree, so a program that started the desktop again would take it with it.
    [Fact]
    public async Task A_program_that_started_the_desktop_is_not_adopted()
    {
        var rig = new Rig(Program(Exe)) { DesktopShellPid = 3000 };
        rig.Parents.Add(new(3000, 700));
        rig.Adoptable(700);

        await rig.ProbeAndSearch();

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    [Theory]
    [InlineData("own process", Exe, Rig.OwnPid, "")]
    [InlineData("MediaStation of another folder", @"D:\Old\MediaStation.exe", 700, "")]
    [InlineData("MediaStation in another letter case", @"D:\Old\mediastation.EXE", 700, "")]
    [InlineData("parent", Exe, 700, "4000>700")]
    [InlineData("grandparent", Exe, 700, "4000>650 650>700")]
    [InlineData("parents in a loop", Exe, 700, "4000>700 700>4000")]
    public async Task MediaStation_and_its_ancestors_are_not_adopted(string who, string exe, int pid, string parents)
    {
        var rig = new Rig(Program(exe));
        foreach (var pair in parents.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var ids = pair.Split('>');
            rig.Parents.Add(new(int.Parse(ids[0], CultureInfo.InvariantCulture), int.Parse(ids[1], CultureInfo.InvariantCulture)));
        }

        rig.Adoptable(pid, exe);

        await rig.ProbeAndSearch();

        Assert.True(rig.Posted.Count == 0, $"{who}: {string.Join(", ", rig.Posted)}");
        Assert.Empty(rig.Log.Entries);
    }

    // BUG-06: what the rules above must not take away.
    [Theory]
    [InlineData("Edge with another profile", @"C:\Edge\msedge.exe", @"--user-data-dir=C:\Other\profile", false)]
    [InlineData("Edge with a folder beside the profiles", @"C:\Edge\msedge.exe", @"--user-data-dir=C:\MS\data\profiles-old\netflix", false)]
    [InlineData("Moonlight without an entry", Rig.MoonlightClient, "", false)]
    [InlineData("Moonlight after the entry left the registry", Rig.MoonlightClient, "", true)]
    [InlineData("an explorer.exe that is not the desktop", @"C:\Windows\explorer.exe", "", false)]
    public async Task A_process_that_belongs_to_nobody_else_is_adopted(string what, string exe, string argument, bool hadMoonlightEntry)
    {
        var entry = Program(exe, argument.Length == 0 ? [] : [argument]);
        var rig = new Rig(entry);
        if (hadMoonlightEntry)
        {
            rig.Port.SetRegistry(new SetAppRegistry(0) { Entries = [entry, new MoonlightApp("moonlight", AppCategory.Game, "PC", "pc.png")] });
            rig.Port.SetRegistry(new SetAppRegistry(0) { Entries = [entry] });
        }

        rig.Adoptable(700, exe);

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.True(rig.Starts.Count == 0, what);
        Assert.Equal([new AppWindowAttached(AppId, 7001, 700, Adopted: true), new CommandCompleted(1)], rig.Posted);
    }

    // A helper of the same file has other arguments, so only the root matches; its window is in the tree.
    [Fact]
    public async Task The_root_is_adopted_when_its_helper_has_other_arguments()
    {
        var rig = new Rig();
        rig.Adoptable(700, withWindow: false);
        rig.AddProcess(701, commandLine: $"\"{Exe}\" --type=renderer");
        rig.Parents.Add(new(701, 700));
        rig.Windows.Add(new WindowInfo(7010, 701, "PlexWindow", Visible: true, HasOwner: false));

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(1);

        Assert.Equal([new AppWindowAttached(AppId, 7010, 700, Adopted: true)], rig.Posted);
    }

    private static NativeApp Program(string exe, params string[] args) =>
        new(AppId, AppCategory.Video, "Program", "program.png", exe) { Args = args };

    [Fact]
    public void Matching_roots_are_the_matching_pids_whose_parent_does_not_match()
    {
        ProcessCommandLine[] processes =
        [
            new(10, Exe, $"\"{Exe}\""),
            new(11, Exe.ToUpperInvariant(), $"\"{Exe}\""),
            new(12, Exe, $"\"{Exe}\""),
            new(20, @"C:\Other.exe", @"C:\Other.exe"),
        ];
        KeyValuePair<int, int>[] parents = [new(Rig.OwnPid, 1), new(10, 1), new(11, 10), new(12, 99), new(20, 1)];
        var foreign = new ForeignProcesses(Rig.ProfilesDir, static () => Rig.MoonlightClient, Rig.OwnPid, static () => null);

        var roots = NativeAdoption.Roots(processes, parents, Exe, [], moonlightRegistered: false, foreign, Rig.Split);

        Assert.Equal([10, 12], roots);
    }

    // Win32ProcessSnapshot gives an empty map when the snapshot fails: nobody knows then whether MediaStation or the desktop is below the candidate.
    [Fact]
    public void Without_the_process_tree_there_are_no_roots()
    {
        ProcessCommandLine[] processes = [new(700, Exe, $"\"{Exe}\"")];
        var foreign = new ForeignProcesses(Rig.ProfilesDir, static () => Rig.MoonlightClient, Rig.OwnPid, static () => 3000);

        Assert.Equal([700], NativeAdoption.Roots(processes, [new(Rig.OwnPid, 1)], Exe, [], moonlightRegistered: false, foreign, Rig.Split));
        Assert.Empty(NativeAdoption.Roots(processes, [], Exe, [], moonlightRegistered: false, foreign, Rig.Split));
    }

    // The root 700 belongs to somebody else, so its helper 701 with the same command line does too: it does not become a root in its place.
    [Theory]
    [InlineData("above MediaStation", Rig.OwnPid)]
    [InlineData("above the desktop", 3000)]
    [InlineData("the desktop", 700)]
    public void A_helper_of_a_foreign_root_is_not_a_root(string what, int foreignPid)
    {
        ProcessCommandLine[] processes = [new(700, Exe, $"\"{Exe}\""), new(701, Exe, $"\"{Exe}\"")];
        KeyValuePair<int, int>[] parents = [new(Rig.OwnPid, foreignPid == Rig.OwnPid ? 700 : 1), new(3000, foreignPid == 3000 ? 700 : 1), new(701, 700)];
        var foreign = new ForeignProcesses(Rig.ProfilesDir, static () => Rig.MoonlightClient, Rig.OwnPid, () => foreignPid == 700 ? 700 : 3000);

        var roots = NativeAdoption.Roots(processes, parents, Exe, [], moonlightRegistered: false, foreign, Rig.Split);

        Assert.True(roots.Count == 0, $"{what}: {string.Join(", ", roots)}");
    }

    /// <summary>Port with a fake world: every start gives a new process and, for <see cref="StartAttached"/>, a window of the root.</summary>
    internal sealed class Rig
    {
        private readonly object _gate = new();
        private readonly List<IOrchestratorMessage> _posted = [];
        private readonly List<ProcessStartInfo> _starts = [];
        private readonly List<long> _closes = [];
        private readonly Dictionary<int, FakeProcess> _openable = [];
        private readonly List<FakeProcess> _all = [];
        private int _nextPid = FirstPid;
        private FakeProcess? _pendingStart;
        private readonly NativeApp _app;

        /// <summary>The folder of the browser profiles of MediaStation in the rig (ticket 2.11).</summary>
        public const string ProfilesDir = @"C:\MS\data\profiles";

        /// <summary>The Moonlight client in the rig.</summary>
        public const string MoonlightClient = @"C:\Program Files\Moonlight Game Streaming\Moonlight.exe";

        /// <summary>The pid of MediaStation in the rig.</summary>
        public const int OwnPid = 4000;

        public Rig(NativeApp? app = null, TimeSpan? windowTimeout = null, TimeSpan? stoppingTimeout = null)
        {
            _app = app ?? Plex;
            Started = Time.GetUtcNow();
            Port = new NativeAppHost(
                Log,
                Post,
                Windows,
                () => Parents.ToArray(),
                ListProcesses,
                StartProcess,
                OpenProcess,
                PostClose,
                Time,
                windowTimeout ?? HostWindow.Timeout(30),
                stoppingTimeout ?? TimeSpan.FromSeconds(45),
                line => SplitArguments(line),
                new ForeignProcesses(ProfilesDir, () => Client(), OwnPid, () => DesktopShellPid),
                exe => FindExe(exe),
                pid => ReadElevated(pid),
                Activate,
                aumid => IsStoreAppMissing(aumid),
                pid => ImagePath(pid));
            Port.SetRegistry(new SetAppRegistry(0) { Entries = [_app] });
        }

        public SteppedTime Time { get; } = new(new DateTimeOffset(2026, 11, 24, 12, 0, 0, TimeSpan.Zero));

        /// <summary>The effective Moonlight client; a test changes it while the host lives (ticket 3.8).</summary>
        public Func<string> Client { get; set; } = static () => MoonlightClient;

        public DateTimeOffset Started { get; }

        /// <summary>The wall clock of the real-time waits of the rig; a test replaces it to run them on a fake slow machine.</summary>
        public Func<DateTime> WallClock { get; set; } = () => DateTime.UtcNow;

        /// <summary>
        /// The fake-time limit of <see cref="AdvanceUntil"/>: three times the longest budget the native host gives a wait (the window timeout of 20 s at
        /// most, <see cref="HostWindow.Timeout"/>), as the Moonlight rig takes three times its stop budget.
        /// </summary>
        public static readonly TimeSpan AdvanceLimit = TimeSpan.FromMinutes(1);

        public RecordingLog Log { get; } = new();

        public FakeWindows Windows { get; } = new();

        /// <summary>The pairs <c>(pid, parent pid)</c> of the process snapshot; a snapshot that succeeded always has MediaStation in it.</summary>
        public List<KeyValuePair<int, int>> Parents { get; } = [new(OwnPid, 1)];

        /// <summary>The running processes with their command lines: the WMI list of the rig.</summary>
        public List<ProcessCommandLine> Processes { get; } = [];

        /// <summary>The split of a command line without its program. Production uses <c>CommandLineToArgvW</c>, which the App tests run.</summary>
        public Func<string, IReadOnlyList<string>?> SplitArguments { get; set; } = Split;

        /// <summary>The pid of the desktop process, or <c>null</c> when Windows names none.</summary>
        public int? DesktopShellPid { get; set; } = 3000;

        public static IReadOnlyList<string>? Split(string commandLine) =>
            MoonlightCli.SplitCommandLine(commandLine) is { Count: > 0 } parts ? parts.Skip(1).ToList() : null;

        public IAppHostPort Port { get; }

        public volatile bool StartThrows;

        /// <summary>The exception the process start throws, as <c>Process.Start</c> does for a missing file (DW-386).</summary>
        public Exception? StartException { get; set; }

        /// <summary>The full path of the file that an <c>exe</c> value names, or <c>null</c>: the file system of the rig (DW-390).</summary>
        public Func<string, string?> FindExe { get; set; } = static _ => null;

        /// <summary>Whether a process runs as administrator (AD-26), by pid; <c>null</c> in the rig without a test that says otherwise.</summary>
        public Func<int, bool?> ReadElevated { get; set; } = static _ => null;

        public volatile bool ImagePathsThrow;

        /// <summary>The activations of programs of the Store, by AUMID, in order (ticket 2.7).</summary>
        public IReadOnlyList<string> Activations
        {
            get
            {
                lock (_gate)
                {
                    return _activations.ToArray();
                }
            }
        }

        /// <summary>What an activation does and answers; the default fails the test, because a program with an exe is never activated.</summary>
        public Func<string, StoreActivation> OnActivate { get; set; } = static _ => throw new InvalidOperationException("no activation expected");

        /// <summary>Whether Windows does not know the AUMID.</summary>
        public Func<string, bool> IsStoreAppMissing { get; set; } = static _ => false;

        /// <summary>The image of a process, or <c>null</c> when it cannot be read.</summary>
        public Func<int, string?> ImagePath { get; set; } = static _ => null;

        public volatile bool IgnoreClose;

        public volatile bool PostCloseSucceeds = true;

        /// <summary>Gets every fact the host posts, in order, after it is recorded (the Orchestrator loop in the loop tests).</summary>
        public Action<IOrchestratorMessage>? Forward { get; set; }

        /// <summary>Fake time the process start takes (a slow <c>Process.Start</c>), advanced inside the start seam.</summary>
        public TimeSpan StartDelay { get; set; }

        /// <summary>How many times the host took the process list (the search for a live process).</summary>
        public int ImagePathCalls => Volatile.Read(ref _imagePathCalls);

        /// <summary>When set, the first call of the image paths blocks until <see cref="ReleaseImagePaths"/> (a probe held at the snapshot).</summary>
        public bool BlockFirstImagePaths { get; set; }

        public ManualResetEventSlim ImagePathsEntered { get; } = new(false);

        public ManualResetEventSlim ReleaseImagePaths { get; } = new(false);

        private int _imagePathCalls;
        private readonly List<string> _activations = [];

        private StoreActivation Activate(string aumid)
        {
            lock (_gate)
            {
                _activations.Add(aumid);
            }

            return OnActivate(aumid);
        }

        /// <summary>A live process that the host can open by its pid; it has no line in the process list, like an activated app of the Store.</summary>
        public FakeProcess Openable(int pid)
        {
            var process = new FakeProcess(pid);
            lock (_gate)
            {
                _openable[pid] = process;
                _all.Add(process);
            }

            return process;
        }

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
            AddWindow(process.Id);
            Port.Start(new StartApp(cmdId, AppId));
            await WaitPosted(before + 2);
            Assert.Equal(new CommandCompleted(cmdId), Posted[before + 1]);
            return process;
        }

        /// <summary>A process of <paramref name="image"/> in the list; without <paramref name="commandLine"/> it has the arguments of the entry of the rig.</summary>
        public void AddProcess(int pid, string image = Exe, string? commandLine = null) =>
            Processes.Add(new ProcessCommandLine(pid, image, commandLine ?? CommandLineOf(image, _app.Args ?? [])));

        // None of the arguments of the rig's entries ends in a backslash or holds a quote when this builds their line.
        private static string CommandLineOf(string image, IReadOnlyList<string> args) =>
            string.Join(' ', new[] { $"\"{image}\"" }.Concat(args.Select(argument => argument.Contains(' ') ? $"\"{argument}\"" : argument)));

        /// <summary>A probe of the tile, awaited until it has taken the process list and had the time for a fact (a silent probe posts nothing to wait for).</summary>
        public async Task ProbeAndSearch()
        {
            Port.Probe(new ProbeExisting(5, AppId));
            await TestWait.UntilAsync(() => ImagePathCalls > 0, () => "The probe did not take the process list.", WallClock, ct: Ct);
            await Task.Delay(150, Ct);
        }

        /// <summary>A live process of <paramref name="image"/> with a window: the probe can open and adopt it.</summary>
        public FakeProcess Adoptable(int pid, string image = Exe, bool withWindow = true, string? commandLine = null)
        {
            var process = new FakeProcess(pid);
            lock (_gate)
            {
                _openable[pid] = process;
                _all.Add(process);
            }

            AddProcess(pid, image, commandLine);
            if (withWindow)
            {
                Windows.Add(new WindowInfo((pid * 10) + 1, pid, "PlexWindow", Visible: true, HasOwner: false));
            }

            return process;
        }

        public void AddWindow(int pid) => Windows.Add(new WindowInfo(pid + 1, pid, "PlexWindow", Visible: true, HasOwner: false));

        public async Task WaitLog(string msg)
        {
            await TestWait.UntilAsync(() => Log.Entries.Any(e => e.Msg == msg), () => $"No log entry {msg}.", WallClock, ct: Ct);
        }

        public async Task WaitPosted(int count)
        {
            await TestWait.UntilAsync(() => Posted.Count >= count, () => $"Expected {count} facts, got: {string.Join(", ", Posted)}.", WallClock, ct: Ct);
        }

        /// <summary>
        /// Moves the fake clock in 100 ms steps (the host's poll interval) until <paramref name="done"/> holds. The loop ends on fake time: it fails
        /// when <paramref name="limit"/> (default <see cref="AdvanceLimit"/>) of fake time has passed, so the speed of the machine does not change the
        /// limit of the loop (DW-434; the pattern of <c>MoonlightHostTests.Rig.AdvanceUntil</c>). The exact bound is at
        /// <see cref="TestWait.AdvanceUntilAsync"/>.
        /// </summary>
        public Task AdvanceUntil(Func<bool> done, TimeSpan? limit = null) =>
            TestWait.AdvanceUntilAsync(Time, done, limit ?? AdvanceLimit, () => $"facts: {string.Join(", ", Posted)}.", Ct);

        /// <summary>Waits until the host has posted the <see cref="CommandCompleted"/> of <paramref name="cmdId"/>.</summary>
        public async Task WaitCompleted(long cmdId)
        {
            await TestWait.UntilAsync(
                () => Posted.Any(m => m is CommandCompleted completed && completed.CmdId == cmdId),
                () => $"No CommandCompleted {cmdId}; facts: {string.Join(", ", Posted)}.",
                WallClock,
                ct: Ct);
        }

        /// <summary>Waits for <paramref name="count"/> facts and gives the background work time for an extra one.</summary>
        public async Task Settled(int count)
        {
            await WaitPosted(count);
            await Task.Delay(150, Ct);
            Assert.Equal(count, Posted.Count);
        }

        private void Post(IOrchestratorMessage message)
        {
            lock (_gate)
            {
                _posted.Add(message);
            }

            Forward?.Invoke(message);
        }

        private IReadOnlyList<ProcessCommandLine> ListProcesses()
        {
            var call = Interlocked.Increment(ref _imagePathCalls);
            if (BlockFirstImagePaths && call == 1)
            {
                ImagePathsEntered.Set();
                ReleaseImagePaths.Wait(Wait);
            }

            if (ImagePathsThrow)
            {
                throw new InvalidOperationException("wmi failed");
            }

            return Processes.ToArray();
        }

        private IHostProcess? StartProcess(ProcessStartInfo info)
        {
            if (StartThrows)
            {
                throw new InvalidOperationException("start failed");
            }

            if (StartException is { } failure)
            {
                throw failure;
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

        private IHostProcess? OpenProcess(int pid)
        {
            lock (_gate)
            {
                return _openable.GetValueOrDefault(pid);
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
                // The window of process `pid` has the handle `pid + 1` (started) or `pid * 10 + 1` (adopted).
                foreach (var process in processes.Where(p => hwnd == p.Id + 1 || hwnd == (p.Id * 10) + 1))
                {
                    process.Exit();
                }
            }

            return true;
        }
    }

    internal sealed class FakeProcess(int id) : IHostProcess
    {
        private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _closeCalls;
        private int _killCalls;
        private int _disposeCalls;

        public volatile bool IgnoreKill;

        /// <summary>The close of the main window (a stop before the window is attached) does not end the process.</summary>
        public volatile bool IgnoreMainClose;

        /// <summary>The exception the tree kill throws instead of ending the process (DW-387).</summary>
        public Exception? KillThrows { get; set; }

        /// <summary>How many times the host released the process object (DW-391).</summary>
        public int DisposeCalls => Volatile.Read(ref _disposeCalls);

        public void Dispose() => Interlocked.Increment(ref _disposeCalls);

        /// <summary>A wait with a cancellable token (the stop's grace window, not the watcher) throws like a dead process handle.</summary>
        public volatile bool ThrowOnTimedWait;

        public int Id => id;

        public bool HasExited => _exited.Task.IsCompleted;

        /// <summary>The code the process ends with.</summary>
        public int Code { get; set; }

        public int? ExitCode => HasExited ? Code : null;

        public int CloseCalls => Volatile.Read(ref _closeCalls);

        public int KillCalls => Volatile.Read(ref _killCalls);

        public Task WaitForExitAsync(CancellationToken cancellationToken) =>
            ThrowOnTimedWait && cancellationToken.CanBeCanceled
                ? throw new InvalidOperationException("no process handle")
                : _exited.Task.WaitAsync(cancellationToken);

        public void CloseMainWindow()
        {
            Interlocked.Increment(ref _closeCalls);
            if (!IgnoreMainClose)
            {
                Exit();
            }
        }

        public void KillTree()
        {
            Interlocked.Increment(ref _killCalls);
            if (KillThrows is { } failure)
            {
                throw failure;
            }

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
        private System.Action? _onNextEnumeration;
        private readonly Dictionary<long, string> _aumids = [];
        private readonly HashSet<long> _cloaked = [];
        private readonly HashSet<long> _iconic = [];
        private int _idReads;

        public int RaiseCalls => Volatile.Read(ref _raiseCalls);

        /// <summary>How many times the host read the <c>AppUserModel.ID</c> of a window.</summary>
        public int IdReads => Volatile.Read(ref _idReads);

        public void Add(WindowInfo window, string? aumid, bool cloaked = false, bool iconic = false)
        {
            lock (_gate)
            {
                _windows.Add(window);
                if (aumid is not null)
                {
                    _aumids[window.Hwnd] = aumid;
                }

                if (cloaked)
                {
                    _cloaked.Add(window.Hwnd);
                }

                if (iconic)
                {
                    _iconic.Add(window.Hwnd);
                }
            }
        }

        public void Uncloak(long hwnd)
        {
            lock (_gate)
            {
                _cloaked.Remove(hwnd);
            }
        }

        public string? AppUserModelId(long hwnd)
        {
            Interlocked.Increment(ref _idReads);
            lock (_gate)
            {
                return _aumids.GetValueOrDefault(hwnd);
            }
        }

        public bool IsCloaked(long hwnd)
        {
            lock (_gate)
            {
                return _cloaked.Contains(hwnd);
            }
        }

        /// <summary>
        /// Runs <paramref name="action"/> once, inside the next <see cref="EnumerateTopLevel"/> and before it returns the list: an event (the exit or the stop of the
        /// program) that lands between the host's read of the windows and its use of the answer.
        /// </summary>
        public void OnNextEnumeration(System.Action action)
        {
            lock (_gate)
            {
                _onNextEnumeration = action;
            }
        }

        public void Add(WindowInfo window)
        {
            lock (_gate)
            {
                _windows.Add(window);
            }
        }

        public void Remove(long hwnd)
        {
            lock (_gate)
            {
                _windows.RemoveAll(w => w.Hwnd == hwnd);
            }
        }

        public IReadOnlyList<WindowInfo> EnumerateTopLevel()
        {
            System.Action? hook;
            lock (_gate)
            {
                hook = _onNextEnumeration;
                _onNextEnumeration = null;
            }

            hook?.Invoke();
            lock (_gate)
            {
                return _windows.ToArray();
            }
        }

        public bool IsWindow(long hwnd) => true;

        public bool IsIconic(long hwnd)
        {
            lock (_gate)
            {
                return _iconic.Contains(hwnd);
            }
        }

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
