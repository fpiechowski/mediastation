using System.Diagnostics;
using System.Text.Json;
using MediaStation.App.Hosts;
using MediaStation.App.Hosts.Browser;
using MediaStation.App.Hosts.Moonlight;
using MediaStation.App.Platform.System;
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
public partial class MoonlightHostTests
{
    private const string AppId = "moonlight-pc";
    private const int FirstPid = 500;
    private const int FirstQuitPid = 9000;
    private const string ProgramFiles = @"C:\Program Files";
    private const string DefaultExe = @"C:\Program Files\Moonlight Game Streaming\Moonlight.exe";
    private const string QtClass = "Qt6QWindowIcon";
    private const string SdlClass = "SDL_app";

    private static readonly MoonlightApp Pc = new(AppId, AppCategory.Game, "Moonlight", "moonlight.png", "alder", "Desktop");

    private static readonly TimeSpan Wait = TestWait.HangGuard;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The fake clock moves by the whole span on a machine so slow that every read of the wall clock jumps a second (DW-420).</summary>
    [Fact]
    public async Task AdvanceFor_moves_the_fake_clock_whatever_the_speed_of_the_machine()
    {
        var rig = new Rig();
        var wall = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
        rig.WallClock = () => wall = wall.AddSeconds(1);
        var start = rig.Time.GetUtcNow();

        await rig.AdvanceFor(TimeSpan.FromSeconds(15));

        Assert.Equal(TimeSpan.FromSeconds(15), rig.Time.GetUtcNow() - start);
    }

    /// <summary>A condition that never holds ends the loop with an assertion after the fake-time limit, not after a wall-clock limit (DW-420).</summary>
    [Fact]
    public async Task AdvanceUntil_fails_with_an_assertion_after_its_fake_time_limit()
    {
        var rig = new Rig();
        var start = rig.Time.GetUtcNow();

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(() => rig.AdvanceUntil(() => false, TimeSpan.FromSeconds(1)));

        Assert.Contains("did not hold within", failure.Message);
        Assert.Equal(TimeSpan.FromSeconds(1), rig.Time.GetUtcNow() - start);
    }

    /// <summary>The real-time waits of the rig take their limit from <see cref="Rig.WallClock"/>, so a test can run them on a fake slow or fast machine.</summary>
    [Fact]
    public async Task WaitLog_fails_when_the_wall_clock_of_the_rig_passes_its_limit()
    {
        var rig = new Rig();
        var wall = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
        rig.WallClock = () => wall = wall.Add(Wait + TimeSpan.FromSeconds(1));

        var failure = await Assert.ThrowsAsync<Xunit.Sdk.FailException>(() => rig.WaitLog("never logged"));

        Assert.Contains("No log entry never logged", failure.Message);
    }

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
        Assert.DoesNotContain("workingDirectory", launch.Data.Keys);
        Assert.Equal(info.ArgumentList.ToArray(), Assert.IsAssignableFrom<IReadOnlyList<string>>(launch.Data["args"]));
        Assert.Contains("--display-mode borderless --mute-on-focus-loss", (string)launch.Data["commandLine"]!, StringComparison.Ordinal);
    }

    // --- The session of a game started from the screen of a computer (AD-30) ---

    private static readonly MoonlightApp PcSession = new(AppId, AppCategory.Game, "Moonlight", "moonlight.png", "alder", "TEST-GAME-1") { IsSession = true };

    [Fact]
    public async Task A_session_stop_closes_the_stream_window_without_quit()
    {
        var rig = new Rig(entry: PcSession);
        var process = rig.Prepare();
        // The rig ends the process when its window `pid + 1` closes, so the stream window has that handle.
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, QtClass, Visible: false, HasOwner: false));
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, SdlClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Empty(rig.QuitStarts);
        Assert.Equal([process.Id + 1L], rig.PostedCloses);
        Assert.IsType<ProcessExited>(rig.Posted[2]);
        Assert.Equal(new CommandCompleted(2), rig.Posted[3]);
    }

    [Fact]
    public async Task A_session_whose_stream_window_is_gone_for_3_seconds_reports_it_once_and_keeps_the_client()
    {
        var rig = new Rig(entry: PcSession);
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);

        // The Qt window is no stream window.
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: true, HasOwner: false));
        rig.Windows.Remove(process.Id + 2);
        await rig.AdvanceUntil(() => rig.Posted.OfType<StreamWindowLost>().Any());
        await rig.AdvanceFor(TimeSpan.FromSeconds(10));

        Assert.Equal(new StreamWindowLost(AppId), Assert.Single(rig.Posted.OfType<StreamWindowLost>()));
        Assert.Equal(0, process.KillCalls);
        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStreamWindowLost");
    }

    [Fact]
    public async Task A_session_start_logs_no_name_of_a_game()
    {
        var rig = new Rig(entry: PcSession);
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);

        Assert.Contains("TEST-GAME-1", Assert.Single(rig.Starts).ArgumentList);
        var args = Assert.IsAssignableFrom<IReadOnlyList<string>>(Assert.Single(rig.Log.Entries, e => e.Msg == "appLaunch").Data!["args"]);
        Assert.Equal("<game>", args[2]);
        Assert.DoesNotContain("TEST-GAME-1", string.Join('\n', rig.Log.Entries.SelectMany(e => e.Data?.Values.Select(v => v is IEnumerable<string> list ? string.Join(' ', list) : v?.ToString()) ?? [])));
    }

    [Fact]
    public async Task A_stream_window_that_comes_back_within_3_seconds_reports_nothing()
    {
        var rig = new Rig(entry: PcSession);
        var process = rig.Prepare();
        var stream = new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false);
        rig.Windows.Add(stream);
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);

        foreach (var _ in new[] { 1, 2 })
        {
            rig.Windows.Remove(stream.Hwnd);
            await rig.AdvanceFor(TimeSpan.FromSeconds(2));
            rig.Windows.Add(stream);
            await rig.AdvanceFor(TimeSpan.FromSeconds(2));
        }

        Assert.Empty(rig.Posted.OfType<StreamWindowLost>());
    }

    [Fact]
    public async Task A_session_start_that_times_out_logs_no_line_of_the_client()
    {
        var rig = new Rig(entry: PcSession) { ClientLog = ["serverinfo request failed: HostNotFoundError TEST-GAME-1"] };
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(901, process.Id, QtClass, Visible: true, HasOwner: false));
        process.OnKill = () => rig.Windows.Remove(901);
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.WaitLog("moonlightStartFailed");

        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.True(failed.Data!.ContainsKey("failedStage"));
        Assert.False(failed.Data.ContainsKey("moonlightLogHints"));
        Assert.DoesNotContain("TEST-GAME-1", JsonSerializer.Serialize(rig.Log.Entries.Select(e => e.Data)));
    }

    [Fact]
    public async Task A_session_client_that_ends_reports_its_exit_code()
    {
        var rig = new Rig(entry: PcSession);
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);

        process.ExitCodeValue = 3;
        process.Exit();
        await rig.AdvanceUntil(() => rig.Posted.OfType<ProcessExited>().Any());

        Assert.Equal(3, Assert.Single(rig.Posted.OfType<ProcessExited>()).ExitCode);
    }

    /// <summary>After the stream window went, the stop closes the Qt window, which may show an error, and kills nothing.</summary>
    [Fact]
    public async Task A_session_stop_without_a_stream_window_closes_the_qt_window()
    {
        var rig = new Rig(entry: PcSession);
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: true, HasOwner: false));
        rig.Windows.Remove(process.Id + 2);
        await rig.AdvanceUntil(() => rig.Posted.OfType<StreamWindowLost>().Any());

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.WaitCompleted(2);

        Assert.Equal([process.Id + 1L], rig.PostedCloses);
        Assert.Equal(0, process.KillCalls);
        Assert.Empty(rig.QuitStarts);
    }

    /// <summary>A start that takes over a live client of the same game keeps the rules of the session: the loss of its window is a fact, and its stop runs no <c>quit</c>.</summary>
    [Fact]
    public async Task A_client_that_a_session_start_adopts_is_closed_without_quit()
    {
        var rig = new Rig(entry: PcSession);
        rig.Client(LivePid, commandLine: $"\"{DefaultExe}\" stream alder TEST-GAME-1 --display-mode borderless --mute-on-focus-loss");
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);
        Assert.Empty(rig.Starts);

        rig.Windows.Remove(LivePid + 1);
        await rig.AdvanceUntil(() => rig.Posted.OfType<StreamWindowLost>().Any());
        rig.Windows.Add(new WindowInfo(LivePid + 1, LivePid, QtClass, Visible: true, HasOwner: false));
        rig.Port.Stop(new StopApp(2, AppId));
        await rig.WaitCompleted(2);

        Assert.Equal([LivePid + 1L], rig.PostedCloses);
        Assert.Empty(rig.QuitStarts);
    }

    /// <summary>The tile in app mode (AD-11): no <c>host</c> and no <c>app</c>, so no <c>stream</c> arguments and no <c>quit</c> (backlog-30).</summary>
    private static readonly MoonlightApp PcAppMode = new(AppId, AppCategory.Game, "Moonlight", "moonlight.png");

    [Fact]
    public async Task App_mode_start_runs_the_client_without_arguments_and_attaches_the_qt_window()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: true, HasOwner: false));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        var info = Assert.Single(rig.Starts);
        Assert.Empty(info.ArgumentList);
        Assert.Equal(@"C:\Program Files\Moonlight Game Streaming", info.WorkingDirectory);
        Assert.False(info.UseShellExecute);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<string>>(Assert.Single(rig.Log.Entries, e => e.Msg == "appLaunch").Data!["args"]));
        await rig.Settled(2);
        Assert.Equal([new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false), new CommandCompleted(1)], rig.Posted);
        Assert.Equal(QtClass, Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached").Data!["class"]);
    }

    [Fact]
    public async Task App_mode_stop_closes_the_qt_window_without_quit()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = rig.Prepare();

        // The stream is on: the hidden Qt main window (the list of hosts) and the visible SDL window, which is the one the host reports.
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: false, HasOwner: false));
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Empty(rig.QuitStarts);
        Assert.Equal([process.Id + 1L], rig.PostedCloses);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
        Assert.Equal(0, process.KillCalls);
    }

    // --- The tile in app mode (backlog-30, AD-5, AD-10, AD-11, AD-15) ---

    private static readonly string AppModeCommandLine = $"\"{DefaultExe}\"";

    /// <summary>Starts the entry in app mode with its Qt window up; the window of the process <c>pid</c> has the handle <c>pid + 1</c>.</summary>
    private static async Task<FakeProcess> StartAppMode(Rig rig, long cmdId = 1)
    {
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(cmdId, AppId));
        await rig.WaitCompleted(cmdId);
        return process;
    }

    /// <summary>Moves the fake clock in 100 ms steps until the observer has read the windows <paramref name="reads"/> more times.</summary>
    private static async Task ObserverReads(Rig rig, int reads)
    {
        var target = rig.Windows.EnumerateCalls + reads;
        await rig.AdvanceUntil(() => rig.Windows.EnumerateCalls >= target);
    }

    [Fact]
    public async Task App_mode_start_with_both_windows_attaches_the_sdl_window()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: true, HasOwner: false));
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new AppWindowAttached(AppId, process.Id + 2, process.Id, Adopted: false), new CommandCompleted(1)], rig.Posted);
    }

    /// <summary>The start succeeds on the Qt window alone (the SDL window exists only after the user picks a stream) and the launch entry has no arguments.</summary>
    [Fact]
    public async Task App_mode_start_logs_a_launch_with_no_arguments_and_the_qt_window_class()
    {
        var rig = new Rig(entry: PcAppMode);

        await StartAppMode(rig);

        var launch = Assert.Single(rig.Log.Entries, e => e.Msg == "appLaunch");
        Assert.Equal("Moonlight.exe", launch.Data!["commandLine"]);
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<string>>(launch.Data["args"]));
        Assert.Equal(["MEDIASTATION_DEV_HARNESS"], Assert.IsAssignableFrom<IReadOnlyList<string>>(launch.Data["removedEnvironment"]));
        Assert.Equal(QtClass, Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached").Data!["class"]);
    }

    [Fact]
    public async Task App_mode_start_without_any_window_kills_the_tree_and_fails_with_the_no_window_stage()
    {
        var rig = new Rig(entry: PcAppMode) { ClientLog = ["noise", "Warning: something"] };
        var process = rig.Prepare();

        // Neither a Qt tooltip window of the tree nor the windows of another tree are the window of the app.
        rig.Windows.Add(new WindowInfo(901, process.Id, "Qt6QWindowToolSaveBits", Visible: true, HasOwner: false));
        rig.Windows.Add(new WindowInfo(950, process.Id + 999, QtClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);
        await rig.WaitLog("moonlightStartFailed");

        Assert.Equal(new CommandFailed(1, ErrorCode.WindowNotFound), rig.Posted[0]);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal("windowTimeout", failed.Data!["reason"]);
        Assert.Equal("noWindow", failed.Data["failedStage"]);
        Assert.Equal(["Warning: something"], Assert.IsAssignableFrom<IReadOnlyList<string>>(failed.Data["moonlightLogHints"]));
        Assert.Equal(LogLevel.Info, failed.Level);
        Assert.Equal(1, process.KillCalls);
        Assert.True(rig.Time.GetUtcNow() - rig.Started >= TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task App_mode_stop_without_a_qt_window_closes_the_attached_window()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, SdlClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Empty(rig.QuitStarts);
        Assert.Equal([process.Id + 1L], rig.PostedCloses);
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal("session", stopped.Data!["closeTarget"]);
        Assert.Equal("close", stopped.Data["stage"]);
        Assert.Equal(true, stopped.Data["graceful"]);
    }

    [Fact]
    public async Task App_mode_stop_logs_the_qt_close_target_and_posts_the_exit_without_a_code()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal("qt", stopped.Data!["closeTarget"]);
        Assert.Equal("close", stopped.Data["stage"]);
        Assert.Equal([process.Id + 1L], rig.PostedCloses);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg is "moonlightQuit" or "moonlightQuitFailed" || e.Level >= LogLevel.Warn);
    }

    /// <summary>A client that ignores <c>WM_CLOSE</c> is killed after the grace period, with no <c>quit</c> ever: the whole stop stays inside <c>stoppingTimeout</c> (about 10 s).</summary>
    [Fact]
    public async Task App_mode_stop_kills_a_client_that_ignores_wm_close_after_five_seconds_and_never_runs_quit()
    {
        var rig = new Rig(entry: PcAppMode) { IgnoreClose = true };
        var process = await StartAppMode(rig);
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var elapsed = rig.Time.GetUtcNow() - stoppedAt;
        Assert.True(elapsed >= TimeSpan.FromSeconds(5) && elapsed < TimeSpan.FromSeconds(10), $"stopped after {elapsed}");
        Assert.True(elapsed < TimeSpan.FromSeconds(new Settings().StoppingTimeout), $"stopped after {elapsed}, over the default stoppingTimeout");
        Assert.Empty(rig.QuitStarts);
        Assert.Equal(1, process.KillCalls);
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal("kill", stopped.Data!["stage"]);
        Assert.Equal(false, stopped.Data["graceful"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public async Task App_mode_exit_of_the_client_reports_its_exit_code(int exitCode)
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);

        process.ExitCodeValue = exitCode;
        process.Exit();
        await rig.Settled(3);

        Assert.Equal(new ProcessExited(AppId, exitCode), rig.Posted[2]);
        var exited = Assert.Single(rig.Log.Entries, e => e.Msg == "processExited");
        Assert.Equal("exit", exited.Data!["cause"]);
        Assert.Equal(exitCode, exited.Data["exitCode"]);
    }

    [Fact]
    public async Task App_mode_exit_with_an_unreadable_code_reports_none()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);

        process.ExitCodeValue = null;
        process.Exit();
        await rig.Settled(3);

        Assert.Equal(new ProcessExited(AppId), rig.Posted[2]);
        Assert.False(Assert.Single(rig.Log.Entries, e => e.Msg == "processExited").Data!.ContainsKey("exitCode"));
    }

    /// <summary>A stream tile does not give the exit code: the field stays empty even when the process ends with 0 (AD-10).</summary>
    [Fact]
    public async Task A_stream_tile_exit_reports_no_exit_code()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);

        process.Exit();
        await rig.Settled(3);

        Assert.Equal(new ProcessExited(AppId), rig.Posted[2]);
        Assert.False(Assert.Single(rig.Log.Entries, e => e.Msg == "processExited").Data!.ContainsKey("exitCode"));
    }

    // The observer of the window (AD-15, "Zmiana okna"): the Qt list of hosts and the SDL window of a stream swap inside one process.

    [Fact]
    public async Task App_mode_observer_reports_a_new_window_after_two_reads_and_back_again()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);

        // The user picks a stream: the SDL window comes up and the Qt window is hidden.
        rig.Windows.Remove(process.Id + 1);
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: false, HasOwner: false));
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));

        await ObserverReads(rig, 1);
        await Task.Delay(100, Ct);
        Assert.Equal(2, rig.Posted.Count);
        await ObserverReads(rig, 1);
        await rig.Settled(3);

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 2, process.Id, Adopted: false), rig.Posted[2]);
        var changed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightWindowChanged");
        Assert.Equal(LogLevel.Info, changed.Level);
        Assert.Equal(process.Id + 2L, changed.Data!["hwnd"]);
        Assert.Equal(SdlClass, changed.Data["class"]);
        Assert.Equal(process.Id + 1L, changed.Data["previousHwnd"]);
        Assert.Equal(process.Id, changed.Data["rootPid"]);
        Assert.Equal(AppId, changed.Data["appId"]);

        // The stream ends: the SDL window goes and the Qt window shows again.
        rig.Windows.Remove(process.Id + 2);
        rig.Windows.Remove(process.Id + 1);
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: true, HasOwner: false));
        await ObserverReads(rig, 3);
        await rig.Settled(4);

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false), rig.Posted[3]);
        Assert.Equal(2, rig.Log.Entries.Count(e => e.Msg == "moonlightWindowChanged"));
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited or CommandFailed);
    }

    [Fact]
    public async Task App_mode_observer_ignores_a_window_that_is_there_for_one_read_only()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);

        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        await ObserverReads(rig, 1);
        rig.Windows.Remove(process.Id + 2);
        await ObserverReads(rig, 4);
        await Task.Delay(100, Ct);

        Assert.Equal(2, rig.Posted.Count);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightWindowChanged");
    }

    [Fact]
    public async Task App_mode_observer_reports_nothing_while_no_window_qualifies()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);

        rig.Windows.Remove(process.Id + 1);
        await ObserverReads(rig, 5);
        await Task.Delay(100, Ct);

        Assert.Equal(2, rig.Posted.Count);

        // The window comes back as it was: still nothing to report.
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, QtClass, Visible: true, HasOwner: false));
        await ObserverReads(rig, 4);
        await Task.Delay(100, Ct);
        Assert.Equal(2, rig.Posted.Count);
    }

    [Fact]
    public async Task App_mode_observer_survives_a_window_read_that_throws_and_logs_it_once()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));

        rig.Windows.ThrowOnNextEnumeration();
        await ObserverReads(rig, 1);
        await ObserverReads(rig, 2);
        await rig.Settled(3);

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 2, process.Id, Adopted: false), rig.Posted[2]);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightWindowReadFailed");
        Assert.Equal(LogLevel.Info, failed.Level);
    }

    [Fact]
    public async Task App_mode_observer_reports_nothing_after_stop()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);
        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        await rig.AdvanceFor(TimeSpan.FromSeconds(1));
        await Task.Delay(100, Ct);

        Assert.Equal(4, rig.Posted.Count);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightWindowChanged");
    }

    /// <summary>No fact of a window follows the <see cref="ProcessExited"/> of the same process: the Orchestrator would take it for an adoption of a dead process.</summary>
    [Fact]
    public async Task App_mode_observer_reports_nothing_after_the_exit_of_the_client()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);
        process.Exit();
        await rig.Settled(3);

        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        await rig.AdvanceFor(TimeSpan.FromSeconds(1));
        await Task.Delay(100, Ct);

        Assert.Equal(3, rig.Posted.Count);
        Assert.IsType<ProcessExited>(rig.Posted[2]);
    }

    /// <summary>
    /// The race the gate decides: the client exits between the observer's read of the windows and its report. The report is checked under the same gate as the
    /// exit watcher's, so no fact of a window follows the <see cref="ProcessExited"/> (the Orchestrator would take it for an adoption of a dead process).
    /// </summary>
    [Fact]
    public async Task App_mode_observer_drops_a_change_when_the_client_exits_during_the_read()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        await ObserverReads(rig, 1);

        rig.Windows.OnNextEnumeration(() =>
        {
            process.Exit();
            SpinUntil(() => rig.Posted.Any(m => m is ProcessExited), "the exit fact");
        });
        await ObserverReads(rig, 1);
        await rig.WaitPosted(3);
        await rig.AdvanceFor(TimeSpan.FromSeconds(1));
        await Task.Delay(100, Ct);

        Assert.Equal([new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false), new CommandCompleted(1), new ProcessExited(AppId, 0)], rig.Posted);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightWindowChanged");
    }

    /// <summary>The same race with a stop: the session is marked stopping before the report, so the Orchestrator gets no new window of a client that is being closed.</summary>
    [Fact]
    public async Task App_mode_observer_drops_a_change_when_a_stop_starts_during_the_read()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);
        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        await ObserverReads(rig, 1);

        rig.Windows.OnNextEnumeration(() =>
        {
            rig.Port.Stop(new StopApp(2, AppId));
            SpinUntil(() => rig.PostedCloses.Count > 0, "the close of the stop");
        });
        await ObserverReads(rig, 1);
        await rig.Settled(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightWindowChanged");
    }

    private static void SpinUntil(Func<bool> condition, string what)
    {
        TestWait.Until(condition, () => $"Timed out waiting for {what}.", pollMs: 2);
    }

    [Fact]
    public async Task A_stream_tile_has_no_observer()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);
        var reads = rig.Windows.EnumerateCalls;

        rig.Windows.Add(new WindowInfo(process.Id + 2, process.Id, SdlClass, Visible: true, HasOwner: false));
        await rig.AdvanceFor(TimeSpan.FromSeconds(1));
        await Task.Delay(100, Ct);

        Assert.Equal(reads, rig.Windows.EnumerateCalls);
        Assert.Equal(2, rig.Posted.Count);
    }

    // Adoption of a client with no arguments (AD-10, AD-11).

    [Fact]
    public async Task App_mode_probe_adopts_a_client_with_no_arguments_and_a_window_of_the_rule()
    {
        var rig = new Rig(entry: PcAppMode);
        rig.Client(LivePid, commandLine: AppModeCommandLine, windowClass: QtClass);

        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        Assert.Equal(new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true), rig.Posted[0]);
        var attached = Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
        Assert.Equal(true, attached.Data!["adopted"]);
        Assert.Equal(QtClass, attached.Data["class"]);
        Assert.Empty(rig.Starts);
    }

    [Fact]
    public async Task App_mode_probe_leaves_a_client_with_stream_or_quit_arguments()
    {
        var rig = new Rig(entry: PcAppMode);
        rig.Client(LivePid);
        rig.Client(LivePid + 100, commandLine: $"\"{DefaultExe}\" quit alder");

        await ProbeAndSettle(rig);

        Assert.Empty(rig.Posted);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSkipped");
    }

    [Fact]
    public async Task App_mode_probe_leaves_a_client_without_a_window_and_says_why()
    {
        var rig = new Rig(entry: PcAppMode);
        rig.Client(LivePid, commandLine: AppModeCommandLine, window: false);

        await ProbeAndSettle(rig);

        Assert.Empty(rig.Posted);
        var skipped = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSkipped");
        Assert.Equal("noWindow", skipped.Data!["reason"]);
        Assert.Equal(LivePid, skipped.Data["pid"]);
        Assert.Equal("probe", skipped.Data["trigger"]);
    }

    [Fact]
    public async Task A_stream_entry_does_not_adopt_a_client_with_no_arguments()
    {
        var rig = new Rig();
        rig.Client(LivePid, commandLine: AppModeCommandLine, windowClass: SdlClass);

        await ProbeAndSettle(rig);

        Assert.Empty(rig.Posted);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSkipped");
    }

    [Fact]
    public async Task App_mode_start_takes_over_a_live_client_with_no_arguments_instead_of_a_second_process()
    {
        var rig = new Rig(entry: PcAppMode);
        rig.Client(LivePid, commandLine: AppModeCommandLine, windowClass: QtClass);

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true), new CommandCompleted(1)], rig.Posted);
        Assert.Empty(rig.Starts);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "appLaunch");
    }

    /// <summary>The window change of an adopted session carries <c>adopted: true</c>, like the first fact (AD-15).</summary>
    [Fact]
    public async Task App_mode_observer_of_an_adopted_session_reports_adopted_true()
    {
        var rig = new Rig(entry: PcAppMode);
        rig.Client(LivePid, commandLine: AppModeCommandLine, windowClass: QtClass);
        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        rig.Windows.Add(new WindowInfo(LivePid + 2, LivePid, SdlClass, Visible: true, HasOwner: false));
        await ObserverReads(rig, 2);
        await rig.Settled(2);

        Assert.Equal(new AppWindowAttached(AppId, LivePid + 2, LivePid, Adopted: true), rig.Posted[1]);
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

    /// <summary>Ticket 3.8: the user can pick another client while MediaStation runs, and the next start uses it.</summary>
    [Fact]
    public async Task A_client_path_that_changes_between_two_starts_is_used_by_the_second_start()
    {
        const string first = @"C:\Test\A\Moonlight.exe";
        const string picked = @"C:\Test\B\Moonlight.exe";
        var rig = new Rig { ConfiguredExe = first, ExistingFiles = [first, picked] };
        await rig.StartAttached(1);
        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        rig.ConfiguredExe = picked;
        await rig.StartAttached(3);

        Assert.Equal([first, picked], rig.Starts.Select(info => info.FileName));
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

        Assert.Equal([new AppWindowAttached(AppId, 902, process.Id, Adopted: false), new CommandCompleted(1)], rig.Posted);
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

        Assert.Equal(new AppWindowAttached(AppId, 902, process.Id, Adopted: false), rig.Posted[0]);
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

        Assert.Equal([new AppWindowAttached(AppId, 904, process.Id, Adopted: false), new CommandCompleted(1)], rig.Posted);
    }

    // AD-25: the router gives every host the whole registry, and each host takes only its own type, also from a later one.
    [Fact]
    public async Task The_host_takes_only_its_own_apps_from_the_whole_registry()
    {
        var rig = new Rig();
        AppEntry[] others =
        [
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new NativeApp("plex", AppCategory.Video, "Plex", "plex.png", @"C:\Plex\Plex.exe"),
            new WebsiteApp("site-0a1b2c3d", AppCategory.Video, "Kino", "https://kino.example"),
        ];
        rig.Port.SetRegistry(new SetAppRegistry(0) { Entries = [.. others, Pc] });
        rig.Port.SetRegistry(new SetAppRegistry(0) { Entries = [.. others, Pc, new WebsiteApp("site-ffffffff", AppCategory.Audio, "Radio", "https://radio.example")] });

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
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal("unknownApp", failed.Data!["reason"]);
        Assert.Equal(LogLevel.Info, failed.Level);
        Assert.Empty(rig.Starts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_missing_client_file_fails_the_start_with_the_source_of_its_path_and_starts_nothing(bool configured)
    {
        var rig = new Rig { ExistingFiles = [], ConfiguredExe = configured ? @"D:\M\Moonlight.exe" : null };

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.ClientNotFound), rig.Posted[0]);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal(LogLevel.Info, failed.Level);
        Assert.Equal("clientNotFound", failed.Data!["reason"]);
        Assert.Equal(configured ? "given" : "default", failed.Data["programSource"]);
        Assert.DoesNotContain("path", failed.Data.Keys);
        Assert.Empty(rig.Starts);
    }

    /// <summary>
    /// check-moonlight-host#M3 without the window (ticket 5.6): a configured client file that is not on the disk. The fields of the <c>moonlightHostEnabled</c> entry come from the
    /// function the composition root uses, with the real <see cref="File.Exists"/>; the real host gets the same file and fails the start with it.
    /// </summary>
    [Fact]
    public async Task A_missing_client_file_logs_moonlightHostEnabled_with_programSource_null_and_fails_the_start_with_no_path()
    {
        AssertCompositionRootLogsHostEnabledFromTheConfiguredExe();

        var folder = Path.Combine(Path.GetTempPath(), "ms-moonlight-m3-" + Guid.NewGuid().ToString("N"));
        try
        {
            var missing = Path.Combine(folder, "no-such-client", "Moonlight.exe");
            var present = Path.Combine(folder, "client", "Moonlight.exe");
            var programFiles = Path.Combine(folder, "pf");
            Directory.CreateDirectory(Path.GetDirectoryName(present)!);
            File.WriteAllBytes(present, []);

            var fields = MoonlightCli.HostEnabledFields(1, null, missing, programFiles, File.Exists);

            Assert.Equal(["apps", "programSource"], fields.Keys);
            Assert.Equal(1, fields["apps"]);
            Assert.Null(fields["programSource"]);
            var line = JsonLinesLog.Format(Time0, LogLevel.Info, "app", "moonlightHostEnabled", fields, null);
            Assert.Contains("\"programSource\":null", line, StringComparison.Ordinal);
            Assert.Equal("settings", MoonlightCli.HostEnabledFields(1, null, present, programFiles, File.Exists)["programSource"]);
            Assert.Equal("choice", MoonlightCli.HostEnabledFields(1, present, missing, programFiles, File.Exists)["programSource"]);
            Assert.Null(MoonlightCli.HostEnabledFields(1, missing, present, programFiles, File.Exists)["programSource"]);
            var installed = MoonlightCli.DefaultExecutable(programFiles);
            Directory.CreateDirectory(Path.GetDirectoryName(installed)!);
            File.WriteAllBytes(installed, []);
            Assert.Equal("default", MoonlightCli.HostEnabledFields(1, null, null, programFiles, File.Exists)["programSource"]);

            var rig = new Rig(fileExists: File.Exists) { ConfiguredExe = missing };
            rig.Port.Start(new StartApp(1, AppId));
            await rig.Settled(1);

            Assert.Equal(new CommandFailed(1, ErrorCode.ClientNotFound), rig.Posted[0]);
            var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
            Assert.Equal(LogLevel.Info, failed.Level);
            Assert.Equal("clientNotFound", failed.Data!["reason"]);
            Assert.Equal("given", failed.Data["programSource"]);
            Assert.DoesNotContain("no-such-client", JsonLinesLog.Format(Time0, LogLevel.Info, "host", failed.Msg, failed.Data, null), StringComparison.Ordinal);
            Assert.Empty(rig.Starts);
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The folder of a test in the temp folder; a handle that a scanner holds is no failure of the test.
            }
        }
    }

    /// <summary>
    /// Source rule of check-moonlight-host#M3 (ticket 5.9, retro R1). <c>CompositionRoot.cs</c> is a WPF file that this project cannot compile, so the test reads it: <c>CreateMoonlightHost</c>
    /// must log <c>moonlightHostEnabled</c> once, only through <see cref="MoonlightCli.HostEnabledFields"/> with <c>config.Settings.MoonlightExe</c>, and give <see cref="MoonlightHost"/> the same
    /// exe getter, <c>programFiles</c> and <see cref="File.Exists"/>. A <c>null</c> in place of the exe, or a second log of the entry, fails the test.
    /// </summary>
    private static void AssertCompositionRootLogsHostEnabledFromTheConfiguredExe()
    {
        var appFolder = Path.Combine(FindRepositoryRoot(), "src", "MediaStation.App");
        var path = Path.Combine(appFolder, "CompositionRoot.cs");
        var code = System.Text.RegularExpressions.Regex.Replace(
            string.Join(' ', File.ReadAllLines(path).Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal))),
            @"\s+",
            " ");

        const string Method = "CompositionRoot.CreateMoonlightHost";
        var start = code.IndexOf("IAppHostPort CreateMoonlightHost(", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{path}: the method {Method} is missing");
        var end = code.IndexOf("private static", start, StringComparison.Ordinal);
        var body = end > start ? code[start..end] : code[start..];

        const string Call = "log.Info(Src, \"moonlightHostEnabled\", MoonlightCli.HostEnabledFields(config.Apps.Apps.OfType<MoonlightApp>().Count(), config.Preferences.MoonlightProgram, config.Settings.MoonlightExe, programFiles, File.Exists));";
        Assert.True(CountOf(body, Call) == 1, $"{path}: {Method} must log moonlightHostEnabled exactly once as: {Call}");
        const string ProgramFiles = "var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);";
        Assert.True(body.Contains(ProgramFiles, StringComparison.Ordinal), $"{path}: {Method} must have: {ProgramFiles}");
        const string HostArguments = "moonlightExe, programFiles, File.Exists,";
        Assert.True(body.Contains(HostArguments, StringComparison.Ordinal), $"{path}: {Method} must give MoonlightHost: {HostArguments}");
        Assert.True(code.Contains("private const string Src = \"app\";", StringComparison.Ordinal), $"{path}: the log source Src must be \"app\"");

        var sources = Directory.EnumerateFiles(appFolder, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));
        var literals = sources.Sum(file => CountOf(File.ReadAllText(file), "\"moonlightHostEnabled\""));
        Assert.True(literals == 1, $"src/MediaStation.App must have the literal \"moonlightHostEnabled\" exactly once (in {Method}), found {literals}");
    }

    private static int CountOf(string text, string needle)
    {
        var count = 0;
        for (var at = text.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MediaStation.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new FileNotFoundException("MediaStation.slnx not found above the test binaries");
    }

    private static readonly DateTimeOffset Time0 = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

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
        Assert.Equal(nameof(InvalidOperationException), failed.Data["error"]);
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

        // The windows of the client go with its processes, so the diagnostics must read them before the kill.
        process.OnKill = () => rig.Windows.Remove(901);
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);
        await rig.WaitLog("moonlightStartFailed");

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

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false), rig.Posted[0]);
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
        await rig.WaitLog("moonlightStartFailed");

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
        process.OnKill = () => rig.Windows.Remove(901);
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);
        await rig.WaitLog("moonlightStartFailed");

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
        await rig.WaitLog("moonlightStartFailed");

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
        Assert.Empty(rig.QuitStarts);
    }

    [Fact]
    public async Task Stop_runs_quit_with_the_session_client_and_host_and_reports_the_exit_once_without_wm_close()
    {
        var rig = new Rig { ConfiguredExe = @"D:\Games\Moonlight\Moonlight.exe", ExistingFiles = [@"D:\Games\Moonlight\Moonlight.exe"] };
        var process = await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
        var info = Assert.Single(rig.QuitStarts);
        Assert.Equal(@"D:\Games\Moonlight\Moonlight.exe", info.FileName);
        Assert.Equal(["quit", "alder"], info.ArgumentList);
        Assert.Equal(@"D:\Games\Moonlight", info.WorkingDirectory);
        Assert.Equal(ProcessWindowStyle.Hidden, info.WindowStyle);
        Assert.False(info.UseShellExecute);
        Assert.Empty(rig.PostedCloses);
        Assert.Equal(0, process.CloseCalls);
        Assert.Equal(0, process.KillCalls);
        var quit = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuit");
        Assert.Equal(LogLevel.Info, quit.Level);
        Assert.Equal(AppId, quit.Data!["appId"]);
        Assert.Equal(2L, quit.Data["cmdId"]);
        Assert.Equal("alder", quit.Data["host"]);
        Assert.Equal(["quit", "alder"], Assert.IsAssignableFrom<IReadOnlyList<string>>(quit.Data["args"]));
        Assert.Equal(Assert.Single(rig.QuitProcesses).Id, quit.Data["pid"]);
        Assert.Equal(["MEDIASTATION_DEV_HARNESS"], Assert.IsAssignableFrom<IReadOnlyList<string>>(quit.Data["removedEnvironment"]));
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(true, stopped.Data!["graceful"]);
        Assert.Equal("quit", stopped.Data["stage"]);
        Assert.Equal(2L, stopped.Data["cmdId"]);
        var exited = Assert.Single(rig.Log.Entries, e => e.Msg == "processExited");
        Assert.Equal("stop", exited.Data!["cause"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg is "exitAlreadyReported" or "processKillTimedOut" or "moonlightQuitTimedOut" or "moonlightQuitFailed");
        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
    }

    [Fact]
    public async Task A_client_that_ends_after_two_seconds_closes_the_stop_after_two_seconds_without_waiting_for_the_limit()
    {
        var rig = new Rig { QuitRootExitsAfter = TimeSpan.FromSeconds(2) };
        var process = await rig.StartAttached(1);
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-420).
        await rig.WaitLog("moonlightQuit");
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var elapsed = rig.Time.GetUtcNow() - stoppedAt;
        Assert.True(elapsed >= TimeSpan.FromSeconds(2) && elapsed < TimeSpan.FromSeconds(3), $"stopped after {elapsed}");
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
        Assert.Empty(rig.PostedCloses);
        Assert.Equal(0, process.KillCalls);
        Assert.Equal("quit", Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightQuitTimedOut");
    }

    [Fact]
    public async Task A_client_that_ignores_quit_gets_wm_close_after_the_thirty_second_limit()
    {
        var rig = new Rig { QuitRootExitsAfter = null };
        var process = await rig.StartAttached(1);
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-420).
        await rig.WaitLog("moonlightQuit");
        await rig.AdvanceFor(TimeSpan.FromSeconds(29));
        await Task.Delay(50, Ct);
        Assert.Equal(2, rig.Posted.Count);
        Assert.Empty(rig.PostedCloses);
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var elapsed = rig.Time.GetUtcNow() - stoppedAt;
        Assert.True(elapsed >= TimeSpan.FromSeconds(30) && elapsed < TimeSpan.FromSeconds(31), $"stopped after {elapsed}");
        Assert.Equal([process.Id + 1], rig.PostedCloses);
        Assert.Equal(0, process.KillCalls);
        var timedOut = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuitTimedOut");
        Assert.Equal(30.0, timedOut.Data!["timeoutSeconds"]);
        Assert.Equal(2L, timedOut.Data["cmdId"]);
        Assert.Equal(LogLevel.Info, timedOut.Level);
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(true, stopped.Data!["graceful"]);
        Assert.Equal("close", stopped.Data["stage"]);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
    }

    [Fact]
    public async Task A_client_that_ignores_quit_and_wm_close_is_killed_after_thirty_five_seconds()
    {
        var rig = new Rig { QuitRootExitsAfter = null, IgnoreClose = true };
        var process = await rig.StartAttached(1);
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-420).
        await rig.WaitLog("moonlightQuit");
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var elapsed = rig.Time.GetUtcNow() - stoppedAt;
        Assert.True(elapsed >= TimeSpan.FromSeconds(35) && elapsed < TimeSpan.FromSeconds(36), $"stopped after {elapsed}");
        Assert.Equal(1, process.KillCalls);
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(false, stopped.Data!["graceful"]);
        Assert.Equal("kill", stopped.Data["stage"]);
        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuitTimedOut");
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "processKillTimedOut");
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
    }

    [Fact]
    public async Task A_root_that_survives_the_kill_logs_a_warning_after_forty_seconds()
    {
        var rig = new Rig { QuitRootExitsAfter = null, IgnoreClose = true };
        var process = await rig.StartAttached(1);
        process.IgnoreKill = true;
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 3);
        await rig.Settled(3);

        Assert.True(rig.Time.GetUtcNow() - stoppedAt >= MoonlightHost.StopBudget);
        var warning = Assert.Single(rig.Log.Entries, e => e.Msg == "processKillTimedOut");
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal(MoonlightHost.Src, warning.Src);
        Assert.Equal(process.Id, warning.Data!["pid"]);
        Assert.Equal(5.0, warning.Data["timeoutSeconds"]);
        Assert.Equal([new CommandFailed(2, ErrorCode.Unexpected)], rig.Posted.Skip(2));
    }

    [Fact]
    public async Task A_stop_whose_waits_cannot_observe_the_process_still_kills_the_tree()
    {
        var rig = new Rig { QuitRootExitsAfter = null, IgnoreClose = true };
        var process = await rig.StartAttached(1);
        process.ThrowOnTimedWait = true;

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Equal(1, process.KillCalls);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightCommandFailed");
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightQuitTimedOut");
    }

    /// <summary>A failed <c>quit</c> does not shorten the wait: the client may still end by itself, and after the limit it is closed anyway.</summary>
    [Theory]
    [InlineData("exitCode")]
    [InlineData("throws")]
    [InlineData("null")]
    public async Task A_failed_quit_gives_one_content_free_warning_and_does_not_shorten_the_wait(string failure)
    {
        var rig = new Rig { QuitRootExitsAfter = null };
        switch (failure)
        {
            case "exitCode":
                rig.QuitExitCode = 3;
                break;
            case "throws":
                rig.QuitThrows = true;
                break;
            default:
                rig.QuitReturnsNull = true;
                break;
        }

        await rig.StartAttached(1);
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceFor(TimeSpan.FromSeconds(29));
        await Task.Delay(50, Ct);
        Assert.Equal(2, rig.Posted.Count);
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        Assert.True(rig.Time.GetUtcNow() - stoppedAt >= TimeSpan.FromSeconds(30));
        var warning = Assert.Single(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        Assert.Equal("moonlightQuitFailed", warning.Msg);
        Assert.Equal(LogLevel.Warn, warning.Level);
        Assert.Equal(AppId, warning.Data!["appId"]);
        Assert.Equal(2L, warning.Data["cmdId"]);
        if (failure == "exitCode")
        {
            Assert.Equal("exitCode", warning.Data["reason"]);
            Assert.Equal(3, warning.Data["exitCode"]);
            Assert.Equal(4, warning.Data.Count);
        }
        else
        {
            Assert.Equal("startFailed", warning.Data["reason"]);
            Assert.Equal(3, warning.Data.Count);
        }

        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuitTimedOut");
        Assert.Equal("close", Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
    }

    [Fact]
    public async Task A_failed_quit_does_not_stop_a_client_that_ends_on_its_own_before_the_limit()
    {
        var rig = new Rig { QuitRootExitsAfter = TimeSpan.FromSeconds(4), QuitExitCode = 5 };
        await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuitFailed");
        Assert.Empty(rig.PostedCloses);
        Assert.Equal("quit", Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_quit_that_ended_with_zero_or_is_still_alive_gives_no_warning_and_is_killed_before_the_exit_fact(bool alive)
    {
        var rig = new Rig { QuitRootExitsAfter = TimeSpan.FromSeconds(2), QuitExitCode = alive ? null : 0 };
        await rig.StartAttached(1);
        var killsWhenExitPosted = -1;
        rig.Forward = message =>
        {
            if (message is ProcessExited)
            {
                killsWhenExitPosted = rig.QuitProcesses.Sum(p => p.KillCalls);
            }
        };

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var quit = Assert.Single(rig.QuitProcesses);
        Assert.Equal(alive ? 1 : 0, quit.KillCalls);
        Assert.Equal(alive ? 1 : 0, killsWhenExitPosted);
        Assert.True(quit.HasExited);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
    }

    [Fact]
    public async Task A_root_that_already_exited_at_stop_gets_no_quit_and_the_stop_has_no_stage()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);
        process.ExitWithoutNotice();

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Empty(rig.QuitStarts);
        Assert.Empty(rig.PostedCloses);
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(true, stopped.Data!["graceful"]);
        Assert.Equal("none", stopped.Data["stage"]);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
    }

    [Fact]
    public async Task A_quit_that_survives_its_kill_does_not_hold_the_stop()
    {
        var rig = new Rig { QuitRootExitsAfter = TimeSpan.FromSeconds(1), QuitExitCode = null, QuitIgnoresKill = true };
        await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var quit = Assert.Single(rig.QuitProcesses);
        Assert.Equal(1, quit.KillCalls);
        Assert.False(quit.HasExited);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
    }

    // --- Stop on the signals of the real client (ticket 10.13, DW-309) ---

    private static double AfterMs(Rig rig, string msg) =>
        Convert.ToDouble(Assert.Single(rig.Log.Entries, e => e.Msg == msg).Data!["afterMs"], System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The real client: the stream window goes, <c>quit</c> is not answered in the log and the root stays with its Qt error window (class <c>linger</c>).</summary>
    [Fact]
    public async Task A_client_that_stays_after_its_window_is_gone_is_killed_after_the_settle_time_and_the_stop_is_the_quit_stage()
    {
        var rig = new Rig { QuitRootExitsAfter = null, QuitExitCode = null, QuitRemovesWindowAfter = TimeSpan.FromSeconds(1) };
        var process = await rig.StartAttached(1);
        var quitKillsWhenRootKilled = -1;
        process.OnKill = () => quitKillsWhenRootKilled = rig.QuitProcesses.Sum(p => p.KillCalls);
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-420).
        await rig.WaitLog("moonlightQuit");
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var elapsed = rig.Time.GetUtcNow() - stoppedAt;
        Assert.True(elapsed >= TimeSpan.FromSeconds(4) && elapsed < TimeSpan.FromSeconds(4.6), $"stopped after {elapsed}");
        var goneAfter = AfterMs(rig, "moonlightStreamWindowGone");
        Assert.InRange(goneAfter, 1000, 1300);
        Assert.True(elapsed.TotalMilliseconds - goneAfter < 4000, "the exit comes less than 4 s after the window is gone");
        Assert.Equal(1, quitKillsWhenRootKilled);
        Assert.Equal(1, process.KillCalls);
        Assert.Equal(1, Assert.Single(rig.QuitProcesses).KillCalls);
        Assert.Empty(rig.PostedCloses);
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(false, stopped.Data!["graceful"]);
        Assert.Equal("quit", stopped.Data["stage"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg is "moonlightQuitTimedOut" or "moonlightQuitAnswered" or "processKillTimedOut");
        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
    }

    [Fact]
    public async Task A_client_that_ends_by_itself_a_second_after_its_window_is_gone_is_not_killed()
    {
        var rig = new Rig
        {
            QuitRootExitsAfter = null,
            QuitExitCode = null,
            QuitRemovesWindowAfter = TimeSpan.FromSeconds(1),
            RootExitsAfterWindowGone = TimeSpan.FromSeconds(1),
        };
        var process = await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        Assert.Equal(0, process.KillCalls);
        Assert.Equal(1, Assert.Single(rig.QuitProcesses).KillCalls);
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(true, stopped.Data!["graceful"]);
        Assert.Equal("quit", stopped.Data["stage"]);
        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStreamWindowGone");
        Assert.Empty(rig.PostedCloses);
    }

    /// <summary>A client that waits for the end of <c>quit</c> (class <c>waitsForQuit</c>): the host's answer in the log kills <c>quit</c> and the root follows.</summary>
    [Fact]
    public async Task The_answer_of_the_host_kills_quit_at_once_and_a_client_that_waited_for_it_ends_the_stop_at_the_quit_stage()
    {
        var rig = new Rig
        {
            QuitRootExitsAfter = null,
            QuitExitCode = null,
            QuitAnswerAfter = TimeSpan.FromSeconds(1),
            RootExitsWhenQuitEnds = true,
        };
        var process = await rig.StartAttached(1);
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405).
        await rig.WaitLog("moonlightQuit");
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var elapsed = rig.Time.GetUtcNow() - stoppedAt;
        Assert.True(elapsed >= TimeSpan.FromSeconds(1) && elapsed < TimeSpan.FromSeconds(1.5), $"stopped after {elapsed}");
        var answered = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuitAnswered");
        Assert.Equal(LogLevel.Info, answered.Level);
        Assert.Equal(AppId, answered.Data!["appId"]);
        Assert.Equal(2L, answered.Data["cmdId"]);
        Assert.Equal(3, answered.Data.Count);
        Assert.InRange(AfterMs(rig, "moonlightQuitAnswered"), 1000, 1200);
        Assert.Equal(1, Assert.Single(rig.QuitProcesses).KillCalls);
        Assert.Equal(0, process.KillCalls);
        var reads = rig.QuitLogReads;
        Assert.NotEmpty(reads);
        Assert.All(reads, since => Assert.Equal(stoppedAt, since));
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(true, stopped.Data!["graceful"]);
        Assert.Equal("quit", stopped.Data["stage"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg is "moonlightQuitTimedOut" or "moonlightStreamWindowGone");
        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        Assert.Empty(rig.PostedCloses);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
    }

    /// <summary>The host answered, but the client and its window stay: <c>quit</c> is already gone, and after the limit the safety net of AD-10 closes the client.</summary>
    [Fact]
    public async Task After_the_answer_a_client_that_stays_with_its_window_is_closed_by_wm_close_at_the_limit()
    {
        var rig = new Rig { QuitRootExitsAfter = null, QuitExitCode = null, QuitAnswerAfter = TimeSpan.FromSeconds(1) };
        var process = await rig.StartAttached(1);
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-420).
        await rig.WaitLog("moonlightQuit");
        await rig.AdvanceFor(TimeSpan.FromSeconds(2));
        await Task.Delay(50, Ct);
        Assert.Equal(1, Assert.Single(rig.QuitProcesses).KillCalls);
        Assert.Equal(2, rig.Posted.Count);
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var elapsed = rig.Time.GetUtcNow() - stoppedAt;
        Assert.True(elapsed >= TimeSpan.FromSeconds(30) && elapsed < TimeSpan.FromSeconds(31), $"stopped after {elapsed}");
        Assert.Equal([process.Id + 1], rig.PostedCloses);
        Assert.Equal(1, Assert.Single(rig.QuitProcesses).KillCalls);
        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuitAnswered");
        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuitTimedOut");
        Assert.Equal("close", Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightStreamWindowGone");
    }

    /// <summary>A window that goes just before the limit still ends the stop at the <c>quit</c> stage, inside <see cref="MoonlightHost.StopBudget"/>.</summary>
    [Fact]
    public async Task A_window_that_goes_just_before_the_limit_ends_the_stop_at_the_quit_stage_inside_the_stop_budget()
    {
        var rig = new Rig { QuitRootExitsAfter = null, QuitExitCode = null, QuitRemovesWindowAfter = TimeSpan.FromSeconds(29.9) };
        await rig.StartAttached(1);
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-420).
        await rig.WaitLog("moonlightQuit");
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var elapsed = rig.Time.GetUtcNow() - stoppedAt;
        Assert.True(elapsed < MoonlightHost.StopBudget, $"stopped after {elapsed}");
        Assert.True(elapsed >= TimeSpan.FromSeconds(32), $"stopped after {elapsed}");
        Assert.Equal("quit", Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightQuitTimedOut");
        Assert.Empty(rig.PostedCloses);
    }

    /// <summary>One read of a hidden window is not a disappearance (a window can be hidden for a moment); the stop goes on waiting.</summary>
    [Fact]
    public async Task A_window_that_is_hidden_for_one_read_does_not_end_the_wait()
    {
        var rig = new Rig { QuitRootExitsAfter = null, QuitExitCode = null };
        var process = await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceFor(TimeSpan.FromSeconds(1));
        var readsBefore = rig.Windows.VisibleReads;
        rig.Windows.Hide(process.Id + 1);
        rig.Time.Advance(TimeSpan.FromMilliseconds(100));

        // The host must have read the hidden state at least once before the window comes back, or the test would prove nothing.
        await TestWait.UntilAsync(() => rig.Windows.VisibleReads > readsBefore, () => "the host never read the visibility of the hidden window", pollMs: 2, ct: Ct);

        rig.Windows.Unhide(process.Id + 1);
        await rig.AdvanceFor(TimeSpan.FromSeconds(6));
        await Task.Delay(50, Ct);

        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightStreamWindowGone");
        Assert.Equal(0, process.KillCalls);
        Assert.Equal(2, rig.Posted.Count);
        process.Exit();
        await rig.Settled(4);
        Assert.Equal("quit", Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
    }

    /// <summary>The answer comes while the settle time after the vanished window runs: one kill of <c>quit</c> (at the answer), one kill of the root, one stop.</summary>
    [Fact]
    public async Task An_answer_during_the_settle_time_kills_quit_once_and_the_root_still_ends_at_the_settle_time()
    {
        var rig = new Rig
        {
            QuitRootExitsAfter = null,
            QuitExitCode = null,
            QuitRemovesWindowAfter = TimeSpan.FromSeconds(0.5),
            QuitAnswerAfter = TimeSpan.FromSeconds(1.5),
        };
        var process = await rig.StartAttached(1);
        var stoppedAt = rig.Time.GetUtcNow();

        rig.Port.Stop(new StopApp(2, AppId));
        // Stop runs on the thread pool: wait until the host has read its clock and started quit before the fake clock moves (DW-405, DW-420).
        await rig.WaitLog("moonlightQuit");
        await rig.AdvanceFor(TimeSpan.FromSeconds(2));
        await Task.Delay(50, Ct);
        var quit = Assert.Single(rig.QuitProcesses);
        Assert.Equal(1, quit.KillCalls);
        Assert.Equal(0, process.KillCalls);
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var elapsed = rig.Time.GetUtcNow() - stoppedAt;
        Assert.True(elapsed >= TimeSpan.FromSeconds(3.5) && elapsed < TimeSpan.FromSeconds(4), $"stopped after {elapsed}");
        Assert.Equal(1, quit.KillCalls);
        Assert.Equal(1, process.KillCalls);
        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStreamWindowGone");
        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuitAnswered");
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(false, stopped.Data!["graceful"]);
        Assert.Equal("quit", stopped.Data["stage"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
    }

    [Fact]
    public async Task A_minimized_window_is_still_there_and_does_not_end_the_wait()
    {
        var rig = new Rig { QuitRootExitsAfter = null, QuitExitCode = null };
        var process = await rig.StartAttached(1);
        rig.Windows.Minimize(process.Id + 1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceFor(TimeSpan.FromSeconds(8));
        await Task.Delay(50, Ct);

        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightStreamWindowGone");
        Assert.Equal(0, process.KillCalls);
        process.Exit();
        await rig.Settled(4);
    }

    [Fact]
    public async Task A_quit_that_did_not_start_does_not_stop_the_window_signal_and_reports_one_failure()
    {
        var rig = new Rig { QuitRootExitsAfter = null, QuitReturnsNull = true, QuitRemovesWindowAfter = TimeSpan.FromSeconds(1) };
        var process = await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        var warning = Assert.Single(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        Assert.Equal("moonlightQuitFailed", warning.Msg);
        Assert.Equal("startFailed", warning.Data!["reason"]);
        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStreamWindowGone");
        Assert.Empty(rig.QuitLogReads);
        Assert.Equal(1, process.KillCalls);
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(false, stopped.Data!["graceful"]);
        Assert.Equal("quit", stopped.Data["stage"]);
    }

    [Fact]
    public async Task An_adopted_session_whose_window_goes_ends_the_stop_at_the_quit_stage_with_one_exit()
    {
        var rig = new Rig { QuitRootExitsAfter = null, QuitExitCode = null, QuitRemovesWindowAfter = TimeSpan.FromSeconds(1) };
        var client = rig.Client(LivePid);
        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 3);
        await rig.Settled(3);

        Assert.Equal(1, client.KillCalls);
        Assert.Equal(["quit", "alder"], Assert.Single(rig.QuitStarts).ArgumentList);
        var stopped = Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped");
        Assert.Equal(false, stopped.Data!["graceful"]);
        Assert.Equal("quit", stopped.Data["stage"]);
        Assert.Single(rig.Posted, m => m is ProcessExited);
        Assert.Empty(rig.PostedCloses);
    }

    /// <summary>A log of an older run, a 503, a log without the line or one that cannot be read is no answer: <c>quit</c> lives until another signal ends the wait.</summary>
    [Theory]
    [InlineData("503")]
    [InlineData("noLine")]
    [InlineData("empty")]
    public async Task Without_an_answer_in_the_log_quit_is_killed_only_when_the_stop_ends(string log)
    {
        var rig = new Rig
        {
            QuitRootExitsAfter = TimeSpan.FromSeconds(2),
            QuitExitCode = null,
            QuitLogLines = log switch
            {
                "503" => ["00:00:01 - Qt Info: Quit response: \"<root status_code=\\\"503\\\"></root>\""],
                "noLine" => ["00:00:00 - Qt Info: Sent WoL packet to alder via 192.168.0.64:9", "00:00:01 - Qt Info: Quit failed"],
                _ => [],
            },
        };
        await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        // Stop runs on the thread pool: wait until the host has started quit before the fake clock moves (DW-405, DW-420).
        await rig.WaitLog("moonlightQuit");
        await rig.AdvanceFor(TimeSpan.FromSeconds(1.5));
        await Task.Delay(50, Ct);
        var quit = Assert.Single(rig.QuitProcesses);
        Assert.Equal(0, quit.KillCalls);
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        Assert.Equal(1, quit.KillCalls);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightQuitAnswered");
        Assert.Equal("quit", Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
    }

    [Fact]
    public async Task A_log_reader_that_throws_is_no_answer_and_does_not_fail_the_stop()
    {
        var rig = new Rig { QuitRootExitsAfter = TimeSpan.FromSeconds(1), QuitExitCode = null, QuitLogThrows = true };
        await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg is "moonlightQuitAnswered" or "moonlightCommandFailed");
        Assert.Equal("quit", Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
    }

    [Fact]
    public void The_settle_time_after_a_vanished_window_fits_inside_the_graceful_close_grace()
    {
        Assert.True(MoonlightHost.QuitSettleTimeout <= MoonlightHost.GracefulCloseTimeout);
        Assert.Equal(TimeSpan.FromSeconds(3), MoonlightHost.QuitSettleTimeout);
    }

    [Fact]
    public void The_worst_stop_budget_stays_below_the_default_stopping_timeout()
    {
        Assert.Equal(TimeSpan.FromSeconds(40), MoonlightHost.StopBudget);
        Assert.True(MoonlightHost.StopBudget < TimeSpan.FromSeconds(new Settings().StoppingTimeout));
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
            rig.QuitRootExitsAfter = round % 4 == 0 ? null : TimeSpan.Zero;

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
        var rig = new Rig { PostCloseSucceeds = false, QuitRootExitsAfter = null };
        var process = await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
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
        Assert.Empty(rig.QuitStarts);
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
        Assert.Empty(rig.QuitStarts);
        Assert.Equal(1, first.CloseCalls + first.KillCalls + rig.PostedCloses.Count);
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

        Assert.Equal(new AppWindowAttached(AppId, process.Id + 1, process.Id, Adopted: false), rig.Posted[2]);
        Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
    }

    [Fact]
    public async Task Probe_without_a_session_and_without_a_client_process_is_silent()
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
            rig.Port.SendAction(new SendPageAction(5, AppId, PageActionKey.Up, Repeat: false, AdoptionPending: false));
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

    // --- Adoption of a live client after a MediaStation restart (ticket 10.7) ---

    private const int LivePid = 300;

    private static ProbeExisting ProbeCommand(long cmdId = 5) => new(cmdId, AppId);

    /// <summary>Probes and waits until the host has listed the processes, then gives the background work time to finish.</summary>
    private static async Task ProbeAndSettle(Rig rig, int listings = 1)
    {
        rig.Port.Probe(ProbeCommand());
        await TestWait.UntilAsync(() => rig.ProcessListings >= listings, () => "The host did not list the processes.", ct: Ct);

        await Task.Delay(150, Ct);
    }

    [Fact]
    public async Task Probe_adopts_a_live_client_with_a_stream_window_and_starts_nothing()
    {
        var rig = new Rig();
        var client = rig.Client(LivePid);

        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        Assert.Equal(new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true), rig.Posted[0]);
        var attached = Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
        Assert.Equal(MoonlightHost.Src, attached.Src);
        Assert.Equal(true, attached.Data!["adopted"]);
        Assert.Equal(SdlClass, attached.Data["class"]);
        Assert.Equal((long)(LivePid + 1), attached.Data["hwnd"]);
        Assert.Equal(LivePid, attached.Data["rootPid"]);
        Assert.Equal(AppId, attached.Data["appId"]);
        Assert.Empty(rig.Starts);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "appLaunch");
        Assert.False(client.HasExited);
    }

    [Fact]
    public async Task Probe_adopts_the_root_of_the_client_and_ignores_a_child_with_the_same_image_and_line()
    {
        var rig = new Rig();
        rig.Client(LivePid);
        rig.Client(LivePid + 10);
        rig.Parents.Add(new KeyValuePair<int, int>(LivePid + 10, LivePid));

        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        Assert.Equal(new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true), rig.Posted[0]);
        Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
    }

    [Fact]
    public async Task Probe_adopts_the_first_root_in_pid_order_that_has_a_stream_window()
    {
        var rig = new Rig();
        rig.Client(LivePid + 100);
        rig.Client(LivePid, window: false);

        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        Assert.Equal(new AppWindowAttached(AppId, LivePid + 101, LivePid + 100, Adopted: true), rig.Posted[0]);
        var skipped = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSkipped");
        Assert.Equal(LivePid, skipped.Data!["pid"]);
        Assert.Equal("noStreamWindow", skipped.Data["reason"]);
    }

    /// <summary>A minimized window is still visible and without an owner: the client that was minimized behind the shell is adopted all the same.</summary>
    [Fact]
    public async Task Probe_adopts_a_client_whose_stream_window_is_minimized()
    {
        var rig = new Rig();
        rig.Client(LivePid);
        rig.Windows.Minimize(LivePid + 1);

        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        Assert.Equal(new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true), rig.Posted[0]);
    }

    [Fact]
    public async Task Probe_leaves_a_client_that_has_only_the_qt_window_and_says_why()
    {
        var rig = new Rig();
        rig.Client(LivePid, window: false);
        rig.Windows.Add(new WindowInfo(LivePid + 1, LivePid, QtClass, Visible: true, HasOwner: false));

        await ProbeAndSettle(rig);

        Assert.Empty(rig.Posted);
        var skipped = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSkipped");
        Assert.Equal(LogLevel.Info, skipped.Level);
        Assert.Equal(AppId, skipped.Data!["appId"]);
        Assert.Equal(LivePid, skipped.Data["pid"]);
        Assert.Equal("noStreamWindow", skipped.Data["reason"]);
        Assert.Equal("probe", skipped.Data["trigger"]);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Probe_leaves_a_client_whose_sdl_window_is_hidden_or_owned(bool hidden, bool owned)
    {
        var rig = new Rig();
        rig.Client(LivePid, window: false);
        rig.Windows.Add(new WindowInfo(LivePid + 1, LivePid, SdlClass, Visible: !hidden, HasOwner: owned));

        await ProbeAndSettle(rig);

        Assert.Empty(rig.Posted);
        Assert.Equal("noStreamWindow", Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSkipped").Data!["reason"]);
    }

    [Fact]
    public async Task Probe_without_a_matching_process_posts_and_logs_nothing()
    {
        var rig = new Rig();
        rig.Processes.Add(new ProcessCommandLine(700, @"C:\Windows\notepad.exe", "notepad.exe"));
        rig.Windows.Add(new WindowInfo(701, 700, SdlClass, Visible: true, HasOwner: false));

        await ProbeAndSettle(rig);

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    [Theory]
    [InlineData("stream beta Desktop --display-mode borderless")]
    [InlineData("stream alder Other --display-mode borderless")]
    [InlineData("stream alder \"Desktop Big Picture\"")]
    [InlineData("stream alder Desktop2")]
    [InlineData("quit alder")]
    [InlineData("alder stream Desktop")]
    public async Task Probe_leaves_a_client_of_another_host_app_or_command(string arguments)
    {
        var rig = new Rig();
        rig.Client(LivePid, commandLine: $"\"{DefaultExe}\" {arguments}");

        await ProbeAndSettle(rig);

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task Probe_leaves_a_client_with_another_image_path()
    {
        var rig = new Rig();
        rig.Client(LivePid, exe: @"D:\Other\Moonlight.exe");

        await ProbeAndSettle(rig);

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Log.Entries);
    }

    [Fact]
    public async Task Probe_matches_the_image_path_without_regard_to_case_and_dots()
    {
        var rig = new Rig();
        rig.Client(LivePid, exe: @"c:\program files\MOONLIGHT GAME STREAMING\..\Moonlight Game Streaming\moonlight.exe");

        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        Assert.Equal(new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true), rig.Posted[0]);
    }

    [Fact]
    public async Task Probe_is_silent_when_the_client_file_is_missing()
    {
        var rig = new Rig { ExistingFiles = [] };
        rig.Client(LivePid);

        rig.Port.Probe(ProbeCommand());
        await Task.Delay(300, Ct);

        Assert.Empty(rig.Posted);
        Assert.Equal(0, rig.ProcessListings);
    }

    [Fact]
    public async Task A_candidate_that_cannot_be_opened_is_skipped_for_the_next_one()
    {
        var rig = new Rig();
        rig.Client(LivePid);
        rig.Client(LivePid + 100);
        rig.Unopenable.Add(LivePid);

        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        Assert.Equal(new AppWindowAttached(AppId, LivePid + 101, LivePid + 100, Adopted: true), rig.Posted[0]);
        var skipped = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSkipped");
        Assert.Equal(LivePid, skipped.Data!["pid"]);
        Assert.Equal("processGone", skipped.Data["reason"]);
    }

    [Fact]
    public async Task Without_another_candidate_a_process_that_cannot_be_opened_is_reported_as_gone()
    {
        var rig = new Rig();
        rig.Client(LivePid);
        rig.Unopenable.Add(LivePid);

        await ProbeAndSettle(rig);

        Assert.Empty(rig.Posted);
        var skipped = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSkipped");
        Assert.Equal("processGone", skipped.Data!["reason"]);
        Assert.Equal("probe", skipped.Data["trigger"]);
    }

    [Fact]
    public async Task A_probe_whose_process_list_throws_logs_the_error_and_posts_nothing()
    {
        var rig = new Rig { ProcessesThrow = true };

        var exception = Record.Exception(() => rig.Port.Probe(ProbeCommand()));
        await rig.WaitLog("moonlightProbeFailed");

        Assert.Null(exception);
        Assert.Empty(rig.Posted);
        Assert.Equal(LogLevel.Error, Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightProbeFailed").Level);
    }

    [Fact]
    public async Task Start_with_a_live_client_reports_it_and_starts_no_second_stream()
    {
        var rig = new Rig();
        rig.Client(LivePid);

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true), new CommandCompleted(1)], rig.Posted);
        Assert.Empty(rig.Starts);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "appLaunch");
        var attached = Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached");
        Assert.Equal(true, attached.Data!["adopted"]);
        Assert.Equal(LivePid, attached.Data["rootPid"]);
    }

    [Fact]
    public async Task Start_after_an_adopting_probe_reports_the_same_window_and_starts_nothing()
    {
        var rig = new Rig();
        rig.Client(LivePid);
        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        rig.Port.Start(new StartApp(2, AppId));
        await rig.Settled(3);

        Assert.Equal([new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true), new CommandCompleted(2)], rig.Posted.Skip(1));
        // The probe and the start read the processes once each; the start reads them for a client of no entry (AD-30).
        Assert.Equal(2, rig.ProcessListings);
        Assert.Empty(rig.Starts);
    }

    [Fact]
    public async Task Start_after_an_adoption_whose_window_is_gone_starts_a_new_stream_and_closes_the_old_client()
    {
        var rig = new Rig();
        var client = rig.Client(LivePid);
        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);
        rig.Windows.Remove(LivePid + 1);

        var started = rig.Prepare();
        rig.Windows.Add(new WindowInfo(started.Id + 1, started.Id, SdlClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(2, AppId));
        await rig.Settled(3);

        Assert.Equal([new AppWindowAttached(AppId, started.Id + 1, started.Id, Adopted: false), new CommandCompleted(2)], rig.Posted.Skip(1));
        Assert.Single(rig.Starts);
        Assert.True(client.HasExited);
        Assert.Equal(2, rig.ProcessListings);
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited);
    }

    [Fact]
    public async Task Start_with_a_client_that_has_no_stream_window_starts_a_new_stream_and_says_why()
    {
        var rig = new Rig();
        rig.Client(LivePid, window: false);
        rig.Windows.Add(new WindowInfo(LivePid + 1, LivePid, QtClass, Visible: true, HasOwner: false));

        var started = await rig.StartAttached(1);

        Assert.Equal(new AppWindowAttached(AppId, started.Id + 1, started.Id, Adopted: false), rig.Posted[0]);
        Assert.Single(rig.Starts);
        var skipped = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSkipped");
        Assert.Equal(LivePid, skipped.Data!["pid"]);
        Assert.Equal("noStreamWindow", skipped.Data["reason"]);
        Assert.Equal("start", skipped.Data["trigger"]);
        Assert.Equal(false, Assert.Single(rig.Log.Entries, e => e.Msg == "appWindowAttached").Data!["adopted"]);
        Assert.Single(rig.Log.Entries, e => e.Msg == "appLaunch");
    }

    [Fact]
    public async Task Start_whose_search_throws_logs_the_error_and_starts_a_new_stream()
    {
        var rig = new Rig { ProcessesThrow = true };

        await rig.StartAttached(1);

        Assert.Equal(LogLevel.Error, Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSearchFailed").Level);
        Assert.Single(rig.Starts);
        Assert.Single(rig.Log.Entries, e => e.Msg == "appLaunch");
        Assert.IsType<CommandCompleted>(rig.Posted[1]);
    }

    [Fact]
    public async Task Stop_of_an_adopted_session_runs_quit_for_the_host_and_reports_one_exit()
    {
        var rig = new Rig();
        var client = rig.Client(LivePid);
        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(3);

        var quit = Assert.Single(rig.QuitStarts);
        Assert.Equal(DefaultExe, quit.FileName);
        Assert.Equal(["quit", "alder"], quit.ArgumentList);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(1));
        Assert.True(client.HasExited);
        Assert.Equal("stop", Assert.Single(rig.Log.Entries, e => e.Msg == "processExited").Data!["cause"]);
        Assert.Equal("quit", Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
        var logged = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuit");
        Assert.Equal(["quit", "alder"], Assert.IsAssignableFrom<IReadOnlyList<string>>(logged.Data!["args"]));
        Assert.Equal(0, client.KillCalls);
    }

    [Fact]
    public async Task An_adopted_client_that_exits_on_its_own_reports_one_exit_and_a_later_stop_only_completes()
    {
        var rig = new Rig();
        var client = rig.Client(LivePid);
        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);

        client.Exit();
        await rig.Settled(2);
        Assert.Equal(new ProcessExited(AppId), rig.Posted[1]);
        Assert.Equal("exit", Assert.Single(rig.Log.Entries, e => e.Msg == "processExited").Data!["cause"]);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(3);

        Assert.Equal(new CommandCompleted(2), rig.Posted[2]);
        Assert.Single(rig.Log.Entries, e => e.Msg == "exitAlreadyReported");
        Assert.Empty(rig.QuitStarts);
    }

    /// <summary>An exit the watcher reported before the adoption must not make the Stop of the adopted client look reported: the Orchestrator would never get its exit.</summary>
    [Fact]
    public async Task Stop_of_an_adopted_client_reports_its_exit_after_an_earlier_own_session_exited()
    {
        var rig = new Rig();
        var own = await rig.StartAttached(1);
        own.Exit();
        await rig.WaitPosted(3);
        rig.Client(LivePid);
        rig.Port.Probe(ProbeCommand());
        await rig.Settled(4);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(6);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(4));
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "exitAlreadyReported");
    }

    /// <summary>The reuse of an adopted session reads its window; when that read throws, the start goes on as a new stream instead of failing.</summary>
    [Fact]
    public async Task Start_whose_reuse_of_an_adopted_session_throws_logs_the_error_and_starts_a_new_stream()
    {
        var rig = new Rig();
        var client = rig.Client(LivePid);
        rig.Port.Probe(ProbeCommand());
        await rig.Settled(1);
        var started = rig.Prepare();
        rig.Windows.Add(new WindowInfo(started.Id + 1, started.Id, SdlClass, Visible: true, HasOwner: false));
        rig.Windows.ThrowOnNextEnumeration();

        rig.Port.Start(new StartApp(2, AppId));
        await rig.Settled(3);

        Assert.Equal(LogLevel.Error, Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightAdoptionSearchFailed").Level);
        Assert.Equal([new AppWindowAttached(AppId, started.Id + 1, started.Id, Adopted: false), new CommandCompleted(2)], rig.Posted.Skip(1));
        Assert.Single(rig.Starts);
        Assert.True(client.HasExited);
    }

    /// <summary>
    /// The start holds in the process listing while it searches, the probe adopts the same client first, then the start is released: its registration
    /// loses, so the start must report the probe's session through the fallback and start nothing.
    /// </summary>
    [Fact]
    public async Task A_probe_that_adopts_while_a_start_is_searching_gives_the_start_that_session_and_no_process_start()
    {
        var rig = new Rig { BlockFirstProcessListing = true };
        var client = rig.Client(LivePid);

        rig.Port.Start(new StartApp(1, AppId));
        Assert.True(rig.ProcessListingEntered.Wait(Wait, Ct));
        rig.Port.Probe(ProbeCommand());
        await rig.WaitPosted(1);
        rig.ReleaseProcessListing.Set();
        await rig.WaitCompleted(1);

        Assert.Equal(
            [
                new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true),
                new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true),
                new CommandCompleted(1),
            ],
            rig.Posted);
        Assert.Empty(rig.Starts);
        Assert.Empty(rig.PostedCloses);
        Assert.False(client.HasExited);
    }

    /// <summary>
    /// A probe and a start race for the same live client. Every check holds for any thread order and for a probe that ends after the start's
    /// <see cref="CommandCompleted"/>: the probe starts nothing, closes nothing and completes no command, so the test waits for state, not time.
    /// </summary>
    [Fact]
    public async Task A_probe_racing_a_start_gives_one_session_and_no_process_start()
    {
        for (var round = 0; round < 100; round++)
        {
            var rig = new Rig();
            var client = rig.Client(LivePid);

            var probe = Task.Run(() => rig.Port.Probe(ProbeCommand()), Ct);
            var start = Task.Run(() => rig.Port.Start(new StartApp(1, AppId)), Ct);
            await Task.WhenAll(probe, start);
            await rig.WaitCompleted(1);

            Assert.Empty(rig.Starts);
            Assert.Empty(rig.PostedCloses);
            Assert.Empty(rig.QuitStarts);
            Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "appLaunch");
            Assert.DoesNotContain(rig.Posted, m => m is CommandFailed);
            Assert.Single(rig.Posted, m => m is CommandCompleted);
            Assert.All(rig.Posted.OfType<AppWindowAttached>(), m => Assert.Equal(new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true), m));
            Assert.InRange(rig.Posted.OfType<AppWindowAttached>().Count(), 1, 2);
            Assert.False(client.HasExited);
        }
    }

    // --- Ticket 3.5: the start and the stop end in time and say what happened ---

    [Fact]
    public async Task The_start_failure_entry_says_how_long_the_diagnostics_took()
    {
        var rig = new Rig(TimeSpan.FromSeconds(1)) { ClientLogDelay = TimeSpan.FromSeconds(3) };
        rig.Prepare();
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Log.Entries.Any(e => e.Msg == "moonlightStartFailed"));
        await rig.Settled(1);

        var data = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed").Data!;
        Assert.Contains("diagnosticsMs", data.Keys);
        Assert.True((long)data["diagnosticsMs"]! >= 3000, $"diagnosticsMs {data["diagnosticsMs"]}");
    }

    /// <summary>
    /// Ticket 3.5 review: the log is read after the failure is out, so a fast restart may have made a newer one by then. The host accepts only a log
    /// created between the start and the moment before the fact.
    /// </summary>
    [Fact]
    public async Task The_log_of_a_client_started_after_the_failure_does_not_count_for_the_failure_entry()
    {
        var rig = new Rig(TimeSpan.FromSeconds(1));
        rig.Prepare();
        DateTimeOffset? postedAt = null;
        rig.Forward = message =>
        {
            if (message is CommandFailed)
            {
                postedAt = rig.Time.GetUtcNow();
                rig.Time.Advance(TimeSpan.FromSeconds(5));
            }
        };
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Log.Entries.Any(e => e.Msg == "moonlightStartFailed"));

        Assert.NotNull(postedAt);
        Assert.NotNull(rig.ClientLogUntil);
        Assert.InRange(rig.ClientLogUntil.Value, rig.Started + TimeSpan.FromSeconds(1), postedAt.Value);
    }

    [Theory]
    [InlineData("clientNotFound")]
    [InlineData("unknownApp")]
    [InlineData("processStartFailed")]
    [InlineData("stoppedDuringStart")]
    public async Task A_start_failure_without_diagnostics_reports_zero(string reason)
    {
        var rig = reason == "clientNotFound" ? new Rig { ExistingFiles = [] } : new Rig();
        if (reason == "stoppedDuringStart")
        {
            rig.Prepare();
        }

        rig.Port.Start(new StartApp(1, reason == "unknownApp" ? "other" : AppId));
        if (reason == "stoppedDuringStart")
        {
            await rig.WaitLog("appLaunch");
            rig.Port.Stop(new StopApp(2, AppId));
        }

        await rig.AdvanceUntil(() => rig.Log.Entries.Any(e => e.Msg == "moonlightStartFailed"));

        var data = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed").Data!;
        Assert.Equal(reason, data["reason"]);
        Assert.Contains("diagnosticsMs", data.Keys);
        Assert.Equal(0L, data["diagnosticsMs"]);
    }

    [Fact]
    public async Task A_client_log_that_throws_after_the_failure_posts_no_second_failure()
    {
        var rig = new Rig(TimeSpan.FromSeconds(1)) { ClientLogThrows = true };
        var process = rig.Prepare();
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");

        await rig.AdvanceUntil(() => rig.Log.Entries.Any(e => e.Msg == "moonlightStartFailed"));
        await rig.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.WindowNotFound), rig.Posted[0]);
        Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightDiagnosticsFailed");
        Assert.Equal("windowTimeout", Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed").Data!["reason"]);
        Assert.Equal(1, process.KillCalls);
    }

    [Fact]
    public async Task App_mode_stop_with_a_short_stopping_timeout_reports_the_exit_before_the_deadline()
    {
        var rig = new Rig(entry: PcAppMode, stoppingTimeout: TimeSpan.FromSeconds(5)) { IgnoreClose = true };
        var process = await StartAppMode(rig);
        var deadline = rig.Time.GetUtcNow() + TimeSpan.FromSeconds(5);
        var exitedAt = DateTimeOffset.MaxValue;
        rig.Forward = message =>
        {
            if (message is ProcessExited)
            {
                exitedAt = rig.Time.GetUtcNow();
            }
        };

        rig.Port.Stop(new StopApp(2, AppId));
        rig.Time.StepUntil(() => rig.Posted.Any(m => m is CommandCompleted { CmdId: 2 }), deadline, () => $"facts: {string.Join(", ", rig.Posted)}.");

        Assert.True(exitedAt < deadline, $"ProcessExited came {exitedAt - deadline} after the deadline");
        Assert.Equal(1, process.KillCalls);
    }

    [Fact]
    public async Task A_root_that_survives_the_kill_still_ends_a_short_stop_in_time()
    {
        var rig = new Rig(stoppingTimeout: TimeSpan.FromSeconds(10)) { QuitRootExitsAfter = null, IgnoreClose = true };
        var process = await rig.StartAttached(1);
        process.IgnoreKill = true;
        var deadline = rig.Time.GetUtcNow() + TimeSpan.FromSeconds(10);
        var failedAt = DateTimeOffset.MaxValue;
        rig.Forward = message =>
        {
            if (message is CommandFailed)
            {
                failedAt = rig.Time.GetUtcNow();
            }
        };

        rig.Port.Stop(new StopApp(2, AppId));
        rig.Time.StepUntil(() => rig.Posted.Any(m => m is CommandFailed { CmdId: 2 }), deadline, () => $"log: {string.Join(", ", rig.Log.Messages())}.");

        Assert.True(failedAt < deadline, $"CommandFailed came {failedAt - deadline} after the deadline");
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited);
        var killTimedOut = Assert.Single(rig.Log.Entries, e => e.Level >= LogLevel.Warn);
        Assert.Equal("processKillTimedOut", killTimedOut.Msg);
        Assert.InRange((double)killTimedOut.Data!["timeoutSeconds"]!, 0.001, 4.999);
        Assert.Equal(6.0, Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightQuitTimedOut").Data!["timeoutSeconds"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_quit_process_is_released_when_the_stop_ends(bool quitIgnoresKill)
    {
        var rig = new Rig { QuitRootExitsAfter = TimeSpan.FromSeconds(1), QuitExitCode = null, QuitIgnoresKill = quitIgnoresKill };
        var process = await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 4);
        await rig.Settled(4);

        Assert.Equal(1, Assert.Single(rig.QuitProcesses).DisposeCalls);
        Assert.Equal(0, process.DisposeCalls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_rejected_adoption_candidate_is_released(bool appGotASessionMeanwhile)
    {
        var rig = new Rig { BlockFirstProcessListing = appGotASessionMeanwhile };
        FakeProcess candidate;
        if (appGotASessionMeanwhile)
        {
            // The probe is held in its search while the start makes a session of its own; then the probe finds a client.
            rig.Port.Probe(ProbeCommand());
            Assert.True(rig.ProcessListingEntered.Wait(Wait, Ct));
            await rig.StartAttached(1);
            candidate = rig.Client(LivePid);
            rig.ReleaseProcessListing.Set();
        }
        else
        {
            candidate = rig.Client(LivePid);
            candidate.Exit();
            rig.Port.Probe(ProbeCommand());
        }

        await TestWait.UntilAsync(() => candidate.DisposeCalls > 0, () => "The rejected candidate was not released.", ct: Ct);
        await Task.Delay(150, Ct);

        Assert.Equal(1, candidate.DisposeCalls);
        Assert.DoesNotContain(rig.Posted, m => m is AppWindowAttached { Adopted: true });
    }

    [Fact]
    public async Task App_mode_stop_of_a_root_that_already_exited_has_no_stage()
    {
        var rig = new Rig(entry: PcAppMode);
        var process = await StartAppMode(rig);
        process.ExitWithoutNotice();

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(4);

        Assert.Empty(rig.PostedCloses);
        Assert.Equal(0, process.KillCalls);
        Assert.Equal("none", Assert.Single(rig.Log.Entries, e => e.Msg == "appStopped").Data!["stage"]);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], rig.Posted.Skip(2));
    }

    [Fact]
    public async Task A_stop_between_the_window_and_its_report_fails_the_start()
    {
        var rig = new Rig();
        var process = rig.Prepare();
        rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, SdlClass, Visible: true, HasOwner: false));

        // The Stop lands inside the first read of the windows after the launch, the one that finds the stream window.
        void StopOnceLaunched()
        {
            if (!rig.Log.Entries.Any(e => e.Msg == "appLaunch"))
            {
                rig.Windows.OnNextEnumeration(StopOnceLaunched);
                return;
            }

            rig.Port.Stop(new StopApp(2, AppId));
            TestWait.Until(() => rig.Posted.Contains(new CommandCompleted(2)), () => "The stop did not complete.");
        }

        rig.Windows.OnNextEnumeration(StopOnceLaunched);
        rig.Port.Start(new StartApp(1, AppId));
        await rig.AdvanceUntil(() => rig.Log.Entries.Any(e => e.Msg == "moonlightStartFailed"));
        await rig.Settled(3);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2), new CommandFailed(1, ErrorCode.Unexpected)], rig.Posted);
        Assert.Equal("stoppedDuringStart", Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed").Data!["reason"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "appWindowAttached");
        Assert.True(process.HasExited);
    }

    // --- One Moonlight client at a time (ticket 3.12, AD-30) ---

    private const string ComputerId = "host-00000000-0000-4000-8000-000000000001";
    private const string ComputerUuid = "00000000-0000-4000-8000-000000000001";

    private static readonly ProbeGame[] Games =
    [
        new ProbeGame(ComputerId, 1, ComputerUuid, "TEST-GAME-1"),
        new ProbeGame(ComputerId, 2, ComputerUuid, "TEST-GAME-2"),
    ];

    private static string StreamLine(string host, string game) => $"\"{DefaultExe}\" stream {host} {game} --display-mode borderless";

    [Fact]
    public async Task A_start_closes_a_client_with_no_stream_window_before_it_starts_the_stream()
    {
        var rig = new Rig();
        var old = rig.Client(LivePid, window: false);
        rig.Windows.Add(new WindowInfo(LivePid + 1, LivePid, QtClass, Visible: true, HasOwner: false));

        await rig.StartAttached(1);

        Assert.True(old.HasExited);
        Assert.Single(rig.Starts);
        Assert.Empty(rig.QuitStarts);
        var closed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightForeignClientClosed");
        Assert.Equal(AppId, closed.Data!["appId"]);
        Assert.Equal(LivePid, closed.Data["pid"]);
        Assert.Equal("noStreamWindow", closed.Data["reason"]);
        Assert.Equal(true, closed.Data["graceful"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" stream beta Desktop")]
    public async Task A_start_closes_a_client_of_a_line_that_no_entry_has(string arguments)
    {
        var rig = new Rig();
        var old = rig.Client(LivePid, commandLine: $"\"{DefaultExe}\"{arguments}");

        await rig.StartAttached(1);

        Assert.True(old.HasExited);
        Assert.Equal([LivePid + 1L], rig.PostedCloses);
        Assert.Empty(rig.QuitStarts);
        Assert.Equal("unknownLine", Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightForeignClientClosed").Data!["reason"]);
    }

    [Fact]
    public async Task A_start_takes_over_one_of_two_clients_of_the_entry_and_closes_the_other()
    {
        var rig = new Rig();
        var taken = rig.Client(LivePid);
        var other = rig.Client(LivePid + 100);

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true), new CommandCompleted(1)], rig.Posted);
        Assert.False(taken.HasExited);
        Assert.True(other.HasExited);
        Assert.Empty(rig.Starts);
        Assert.Empty(rig.QuitStarts);
    }

    [Fact]
    public async Task A_client_of_no_entry_that_does_not_end_fails_the_start_and_starts_nothing()
    {
        var rig = new Rig { IgnoreClose = true };
        var old = rig.Client(LivePid, commandLine: $"\"{DefaultExe}\"");
        old.IgnoreKill = true;

        rig.Port.Start(new StartApp(1, AppId));
        await rig.AdvanceUntil(() => rig.Posted.OfType<CommandFailed>().Any());

        Assert.Empty(rig.Starts);
        var failed = Assert.Single(rig.Log.Entries, e => e.Msg == "moonlightStartFailed");
        Assert.Equal("previousStillRuns", failed.Data!["reason"]);
        Assert.Equal(LivePid, failed.Data["pid"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightForeignClientClosed");
    }

    [Fact]
    public async Task A_start_leaves_the_helpers_an_unreadable_line_and_another_program_file()
    {
        var rig = new Rig();
        FakeProcess[] left =
        [
            rig.Client(LivePid, commandLine: $"\"{DefaultExe}\" quit alder", window: false),
            rig.Client(LivePid + 10, commandLine: $"\"{DefaultExe}\" list alder --csv", window: false),
            rig.Client(LivePid + 20, commandLine: $"\"{DefaultExe}\" pair alder", window: false),
            rig.Client(LivePid + 30, commandLine: "", window: false),
            rig.Client(LivePid + 40, exe: @"C:\Test\Moonlight.exe"),
        ];

        await rig.StartAttached(1);

        Assert.All(left, process => Assert.False(process.HasExited));
        Assert.Empty(rig.PostedCloses);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightForeignClientClosed");
    }

    [Fact]
    public async Task A_probe_of_the_session_adopts_the_client_of_a_known_game_with_its_computer_and_game()
    {
        var rig = new Rig(entry: PcSession);
        rig.Client(LivePid, commandLine: StreamLine(ComputerUuid, "TEST-GAME-2"));

        rig.Port.Probe(ProbeCommand() with { Games = Games });
        await rig.Settled(1);

        Assert.Equal(new AppWindowAttached(AppId, LivePid + 1, LivePid, Adopted: true, Game: new AttachedGame(ComputerId, 2)), rig.Posted[0]);
        Assert.Empty(rig.Starts);
    }

    [Theory]
    [InlineData("TEST-GAME-9", false)]
    [InlineData("TEST-GAME-1", true)]
    public async Task A_probe_of_the_session_leaves_an_unknown_game_and_the_line_of_a_stream_entry(string game, bool entryHasIt)
    {
        var rig = new Rig(entry: PcSession);
        if (entryHasIt)
        {
            rig.Port.SetRegistry(new SetAppRegistry(1)
            {
                Entries = [PcSession, new MoonlightApp("old-stream", AppCategory.Game, "Old", "old.png", ComputerUuid, "TEST-GAME-1")],
            });
        }

        var client = rig.Client(LivePid, commandLine: StreamLine(ComputerUuid, game));

        rig.Port.Probe(ProbeCommand() with { Games = Games });
        await TestWait.UntilAsync(() => rig.ProcessListings >= 1, () => "The host did not list the processes.", ct: Ct);
        await Task.Delay(150, Ct);

        Assert.Empty(rig.Posted);
        Assert.False(client.HasExited);
    }

    [Theory]
    [InlineData(ComputerUuid, "TEST-GAME-2", false)]
    [InlineData(ComputerUuid, "TEST-GAME-1", true)]
    [InlineData("00000000-0000-4000-8000-000000000002", "TEST-GAME-2", true)]
    public async Task A_session_start_takes_over_the_adopted_client_of_its_own_game_only(string computer, string target, bool secondClient)
    {
        var rig = new Rig(entry: PcSession);
        var old = rig.Client(LivePid, commandLine: StreamLine(ComputerUuid, "TEST-GAME-2"));
        rig.Port.Probe(ProbeCommand() with { Games = Games });
        await rig.Settled(1);
        rig.Port.SetRegistry(new SetAppRegistry(1) { Entries = [PcSession with { Host = computer, App = target }] });

        var started = rig.Prepare();
        rig.Windows.Add(new WindowInfo(started.Id + 1, started.Id, SdlClass, Visible: true, HasOwner: false));
        rig.Port.Start(new StartApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Contains(new CommandCompleted(2)));

        Assert.Equal(secondClient, rig.Starts.Count == 1);
        Assert.Equal(secondClient, old.HasExited);
        Assert.Empty(rig.QuitStarts);
    }

    [Fact]
    public async Task A_disconnect_of_a_stream_entry_closes_the_stream_window_without_quit()
    {
        var rig = new Rig();
        var process = await rig.StartAttached(1);

        rig.Port.Stop(new StopApp(2, AppId, Disconnect: true));
        await rig.WaitCompleted(2);

        Assert.Equal([process.Id + 1L], rig.PostedCloses);
        Assert.Empty(rig.QuitStarts);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "moonlightQuit");
    }

    /// <summary>Port with a fake world: every start gives a new process and, for <see cref="StartAttached"/>, an SDL window of the root.</summary>
    internal sealed class Rig
    {
        private readonly object _gate = new();
        private readonly List<IOrchestratorMessage> _posted = [];
        private readonly List<ProcessStartInfo> _starts = [];
        private readonly List<long> _closes = [];
        private readonly List<FakeProcess> _all = [];
        private readonly List<ProcessStartInfo> _quitStarts = [];
        private readonly List<FakeProcess> _quits = [];
        private int _nextQuitPid = FirstQuitPid;
        private readonly List<ITimer> _timers = [];
        private int _nextPid = FirstPid;
        private FakeProcess? _pendingStart;
        private readonly Dictionary<int, FakeProcess> _live = [];

        public Rig(TimeSpan? windowTimeout = null, MoonlightApp? entry = null, Func<string, bool>? fileExists = null, TimeSpan? stoppingTimeout = null)
        {
            Started = Time.GetUtcNow();
            Port = new MoonlightHost(
                Log,
                Post,
                Windows,
                ParentMap,
                () => ConfiguredExe,
                ProgramFiles,
                fileExists ?? (path => ExistingFiles is null ? path == DefaultExe : ExistingFiles.Contains(path, StringComparer.OrdinalIgnoreCase)),
                Names,
                StartProcess,
                ListProcesses,
                OpenProcess,
                PostClose,
                ReadClientLog,
                QuitLog,
                Time,
                windowTimeout ?? TimeSpan.FromSeconds(20),
                stoppingTimeout ?? TimeSpan.FromSeconds(45));
            Port.SetRegistry(new SetAppRegistry(0) { Entries = [entry ?? Pc] });
        }

        public SteppedTime Time { get; } = new(new DateTimeOffset(2026, 11, 24, 12, 0, 0, TimeSpan.Zero));

        /// <summary>Gets or sets the source of real time for the wall-clock limits of the waits of this rig (the fake <see cref="Time"/> is separate).</summary>
        public Func<DateTime> WallClock { get; set; } = () => DateTime.UtcNow;

        /// <summary>Default fake-time limit of <see cref="AdvanceUntil"/>: 3 times the stop budget of the host (<c>MoonlightHost.StopBudget</c>, 40 s), at most 1200 steps.</summary>
        public static readonly TimeSpan AdvanceLimit = TimeSpan.FromMinutes(2);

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

        /// <summary>Fake time the read of the client's log takes (a full <c>%TEMP%</c>, a slow disk), advanced inside the log seam.</summary>
        public TimeSpan ClientLogDelay { get; set; }

        /// <summary>Fake time each read of the log of <c>quit</c> takes, advanced inside the log seam.</summary>
        public TimeSpan QuitLogDelay { get; set; }

        /// <summary>The read of the client's log throws.</summary>
        public volatile bool ClientLogThrows;

        /// <summary>The latest creation time the host accepted for the client's log at its last read.</summary>
        public DateTimeOffset? ClientLogUntil { get; private set; }

        private IReadOnlyList<string> ReadClientLog(DateTimeOffset until)
        {
            ClientLogUntil = until;
            if (ClientLogDelay > TimeSpan.Zero)
            {
                Time.Advance(ClientLogDelay);
            }

            return ClientLogThrows ? throw new InvalidOperationException("log read failed") : ClientLog;
        }

        public volatile bool StartThrows;

        /// <summary>Fake time the process start takes (a slow <c>Process.Start</c>), advanced inside the start seam.</summary>
        public TimeSpan StartDelay { get; set; }

        public volatile bool EnvironmentThrows;

        public volatile bool ParentsThrow;

        /// <summary>The running processes the host's search sees (<see cref="Client"/> adds the entries of a live client).</summary>
        public List<ProcessCommandLine> Processes { get; } = [];

        public volatile bool ProcessesThrow;

        /// <summary>Pids <c>openProcess</c> cannot open (the process went away meanwhile).</summary>
        public HashSet<int> Unopenable { get; } = [];

        /// <summary>How many times the host listed the processes.</summary>
        public int ProcessListings => Volatile.Read(ref _listings);

        /// <summary>How many times the host opened a process by pid.</summary>
        public int ProcessOpens => Volatile.Read(ref _opens);

        private int _listings;
        private int _opens;

        /// <summary>When set, the first listing of the processes blocks until <see cref="ReleaseProcessListing"/> (a start held in its search).</summary>
        public bool BlockFirstProcessListing { get; set; }

        public ManualResetEventSlim ProcessListingEntered { get; } = new(false);

        public ManualResetEventSlim ReleaseProcessListing { get; } = new(false);

        public volatile bool IgnoreClose;

        public volatile bool PostCloseSucceeds = true;

        /// <summary>Fake time after which the client's root exits once <c>quit</c> started; <c>null</c> means the client ignores <c>quit</c>.</summary>
        public TimeSpan? QuitRootExitsAfter { get; set; } = TimeSpan.Zero;

        /// <summary>Exit code of the <c>quit</c> process right at its start; <c>null</c> keeps the process alive.</summary>
        public int? QuitExitCode { get; set; } = 0;

        public volatile bool QuitThrows;

        public volatile bool QuitReturnsNull;

        public volatile bool QuitIgnoresKill;

        /// <summary>Fake time after the start of <c>quit</c> at which its client log holds the host's answer (200); <c>null</c> means it never does.</summary>
        public TimeSpan? QuitAnswerAfter { get; set; }

        /// <summary>The lines the <c>quit</c> log seam returns instead of the answer logic (a 503, a stale log); <c>null</c> keeps the answer logic.</summary>
        public string[]? QuitLogLines { get; set; }

        /// <summary>Fake time after the start of <c>quit</c> at which the window of every started root is destroyed; <c>null</c> keeps it.</summary>
        public TimeSpan? QuitRemovesWindowAfter { get; set; }

        /// <summary>How long after the window is destroyed (see <see cref="QuitRemovesWindowAfter"/>) the roots exit by themselves; <c>null</c> means they stay alive.</summary>
        public TimeSpan? RootExitsAfterWindowGone { get; set; }

        /// <summary>The roots exit when the <c>quit</c> process is killed (a client that waits for the end of <c>quit</c>).</summary>
        public bool RootExitsWhenQuitEnds { get; set; }

        /// <summary>The <c>quit</c> log seam throws (an unreadable log).</summary>
        public volatile bool QuitLogThrows;

        private DateTimeOffset _quitStartedAt;
        private readonly List<DateTimeOffset> _quitLogSince = [];

        /// <summary>The <c>since</c> argument of every read of the <c>quit</c> log, in order.</summary>
        public IReadOnlyList<DateTimeOffset> QuitLogReads
        {
            get
            {
                lock (_gate)
                {
                    return _quitLogSince.ToArray();
                }
            }
        }

        /// <summary>Every <c>quit</c> start the host made, in order.</summary>
        public IReadOnlyList<ProcessStartInfo> QuitStarts
        {
            get
            {
                lock (_gate)
                {
                    return _quitStarts.ToArray();
                }
            }
        }

        /// <summary>The <c>quit</c> processes the host started, in order.</summary>
        public IReadOnlyList<FakeProcess> QuitProcesses
        {
            get
            {
                lock (_gate)
                {
                    return _quits.ToArray();
                }
            }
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

        /// <summary>
        /// A live client of the entry left by an earlier MediaStation instance: a process <paramref name="pid"/> with the entry's <c>stream</c> command
        /// line, and, when <paramref name="window"/> is set, a visible SDL window <c>pid + 1</c>. <see cref="Start"/> never hands it out.
        /// </summary>
        public FakeProcess Client(int pid, string? exe = null, string? commandLine = null, bool window = true, string windowClass = SdlClass)
        {
            var process = new FakeProcess(pid);
            exe ??= DefaultExe;
            lock (_gate)
            {
                _all.Add(process);
                _live[pid] = process;
            }

            Processes.Add(new ProcessCommandLine(pid, exe, commandLine ?? $"\"{exe}\" stream alder Desktop --display-mode borderless --mute-on-focus-loss"));
            if (window)
            {
                Windows.Add(new WindowInfo(pid + 1, pid, windowClass, Visible: true, HasOwner: false));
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
            await TestWait.UntilAsync(() => Log.Entries.Any(e => e.Msg == msg), () => $"No log entry {msg}.", WallClock, ct: Ct);
        }

        public async Task WaitPosted(int count)
        {
            await TestWait.UntilAsync(() => Posted.Count >= count, () => $"Expected {count} facts, got: {string.Join(", ", Posted)}.", WallClock, ct: Ct);
        }

        /// <summary>
        /// Waits until the host has posted the <see cref="CommandCompleted"/> of <paramref name="cmdId"/>; fails at once, with the facts, when it posts
        /// the <see cref="CommandFailed"/> of that command instead.
        /// </summary>
        public async Task WaitCompleted(long cmdId)
        {
            await TestWait.UntilAsync(
                () =>
                {
                    var facts = Posted.ToArray();
                    if (facts.Any(m => m is CommandCompleted completed && completed.CmdId == cmdId))
                    {
                        return true;
                    }

                    if (facts.Any(m => m is CommandFailed failed && failed.CmdId == cmdId))
                    {
                        Assert.Fail($"CommandFailed {cmdId}; facts: {string.Join(", ", facts.Select(m => m.ToString()))}.");
                    }

                    return false;
                },
                () => $"No CommandCompleted {cmdId}; facts: {string.Join(", ", Posted.ToArray().Select(m => m.ToString()))}.",
                WallClock,
                ct: Ct);
        }

        /// <summary>
        /// Moves the fake clock in 100 ms steps (the host's poll interval) until <paramref name="done"/> holds. The loop ends on fake time, not on
        /// wall-clock time: it fails when <paramref name="limit"/> (default <see cref="AdvanceLimit"/>) of fake time has passed, so the speed of the
        /// machine does not change the limit of the loop (DW-420). The exact bound is at <see cref="TestWait.AdvanceUntilAsync"/>.
        /// </summary>
        public async Task AdvanceUntil(Func<bool> done, TimeSpan? limit = null)
        {
            await TestWait.AdvanceUntilAsync(Time, done, limit ?? AdvanceLimit, () => $"facts: {string.Join(", ", Posted)}.", Ct);
        }

        /// <summary>Moves the fake clock by <paramref name="span"/> in 100 ms steps; <paramref name="span"/> is also the fake-time limit of the loop.</summary>
        public async Task AdvanceFor(TimeSpan span)
        {
            var until = Time.GetUtcNow() + span;
            await AdvanceUntil(() => Time.GetUtcNow() >= until, span);
        }

        /// <summary>Waits for <paramref name="count"/> facts and gives the background work time for an extra one.</summary>
        public async Task Settled(int count)
        {
            await WaitPosted(count);
            await Task.Delay(150, Ct);
            Assert.Equal(count, Posted.Count);
        }

        private IReadOnlyList<ProcessCommandLine> ListProcesses()
        {
            var call = Interlocked.Increment(ref _listings);
            if (BlockFirstProcessListing && call == 1)
            {
                ProcessListingEntered.Set();
                ReleaseProcessListing.Wait(Wait);
            }

            if (ProcessesThrow)
            {
                throw new InvalidOperationException("process list failed");
            }

            return Processes.ToArray();
        }

        private IHostProcess? OpenProcess(int pid)
        {
            Interlocked.Increment(ref _opens);
            lock (_gate)
            {
                return Unopenable.Contains(pid) || !_live.TryGetValue(pid, out var process) ? null : process;
            }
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

        private IHostProcess? StartQuit(ProcessStartInfo info)
        {
            if (QuitThrows)
            {
                throw new InvalidOperationException("quit start failed");
            }

            FakeProcess[] roots;
            FakeProcess? quit = null;
            lock (_gate)
            {
                _quitStarts.Add(info);
                _quitStartedAt = Time.GetUtcNow();
                roots = _all.ToArray();
                if (!QuitReturnsNull)
                {
                    quit = new FakeProcess(_nextQuitPid++) { IgnoreKill = QuitIgnoresKill, ExitCodeValue = QuitExitCode };
                    if (RootExitsWhenQuitEnds)
                    {
                        quit.OnKill = () => Array.ForEach(roots, root => root.Exit());
                    }

                    _quits.Add(quit);
                }
            }

            if (QuitRemovesWindowAfter is { } removeAfter)
            {
                var gone = RootExitsAfterWindowGone;
                var removal = Time.CreateTimer(
                    _ =>
                    {
                        foreach (var root in roots)
                        {
                            Windows.Remove(root.Id + 1);
                        }

                        if (gone is { } exitAfter)
                        {
                            var exit = Time.CreateTimer(_ => Array.ForEach(roots, root => root.Exit()), null, exitAfter, Timeout.InfiniteTimeSpan);
                            lock (_gate)
                            {
                                _timers.Add(exit);
                            }
                        }
                    },
                    null,
                    removeAfter,
                    Timeout.InfiniteTimeSpan);
                lock (_gate)
                {
                    _timers.Add(removal);
                }
            }

            if (QuitExitCode is not null)
            {
                quit?.Exit();
            }

            if (QuitRootExitsAfter is { } after)
            {
                if (after <= TimeSpan.Zero)
                {
                    foreach (var root in roots)
                    {
                        root.Exit();
                    }
                }
                else
                {
                    var timer = Time.CreateTimer(_ => Array.ForEach(roots, root => root.Exit()), null, after, Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        _timers.Add(timer);
                    }
                }
            }

            return quit;
        }

        private IReadOnlyList<string> QuitLog(DateTimeOffset since)
        {
            lock (_gate)
            {
                _quitLogSince.Add(since);
            }

            if (QuitLogDelay > TimeSpan.Zero)
            {
                Time.Advance(QuitLogDelay);
            }

            if (QuitLogThrows)
            {
                throw new InvalidOperationException("quit log failed");
            }

            if (QuitLogLines is { } lines)
            {
                return lines;
            }

            return QuitAnswerAfter is { } after && Time.GetUtcNow() - _quitStartedAt >= after
                ? ["00:00:01 - Qt Info: Quit response: \"<?xml version=\\\"1.0\\\" encoding=\\\"utf-8\\\"?>\\n<root status_code=\\\"200\\\"><cancel>1</cancel></root>\""]
                : [];
        }

        private IHostProcess? StartProcess(ProcessStartInfo info)
        {
            if (info.ArgumentList.FirstOrDefault() == "quit")
            {
                return StartQuit(info);
            }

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

        public bool HasExited => _silentExit || _exited.Task.IsCompleted;

        private volatile bool _silentExit;

        /// <summary>The process is gone for <see cref="HasExited"/>, but the exit watcher is not told (the window of a Stop that races the watcher).</summary>
        public void ExitWithoutNotice() => _silentExit = true;

        /// <summary>Exit code once the process has exited; 0 unless a test sets it (a kill leaves it as it is).</summary>
        public int? ExitCodeValue { get; set; } = 0;

        public int? ExitCode => HasExited ? ExitCodeValue : null;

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

        /// <summary>Runs when the tree is killed (a client that waits for the end of <c>quit</c> exits with it).</summary>
        public System.Action? OnKill { get; set; }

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
                OnKill?.Invoke();
            }
        }

        public void Exit() => _exited.TrySetResult();
    }

    /// <summary>List of windows and a counter of the operations that would raise one (the host has no right to use them, AD-14/15).</summary>
    internal sealed class FakeWindows : IWindowApi
    {
        private readonly object _gate = new();
        private readonly List<WindowInfo> _windows = [];
        private readonly HashSet<long> _minimized = [];
        private readonly HashSet<long> _hidden = [];
        private bool _throwNext;
        private int _raiseCalls;

        public int RaiseCalls => Volatile.Read(ref _raiseCalls);

        public void Remove(long hwnd)
        {
            lock (_gate)
            {
                _windows.RemoveAll(w => w.Hwnd == hwnd);
            }
        }

        /// <summary>The window stays in the list (a minimized window is still visible) and <see cref="IsIconic"/> says it is minimized.</summary>
        public void Minimize(long hwnd)
        {
            lock (_gate)
            {
                _minimized.Add(hwnd);
            }
        }

        public void Add(WindowInfo window)
        {
            lock (_gate)
            {
                _windows.Add(window);
            }
        }

        /// <summary>The next <see cref="EnumerateTopLevel"/> throws once (a window snapshot that fails in the middle of a start).</summary>
        public void ThrowOnNextEnumeration()
        {
            lock (_gate)
            {
                _throwNext = true;
            }
        }

        /// <summary>How many times the host listed the top-level windows (the observer of a session in app mode reads them every poll).</summary>
        public int EnumerateCalls => Volatile.Read(ref _enumerateCalls);

        private int _enumerateCalls;

        private System.Action? _onNextEnumeration;

        /// <summary>
        /// Runs <paramref name="action"/> once, inside the next <see cref="EnumerateTopLevel"/> and before it returns the list: an event (the exit or the stop of the
        /// client) that lands between the host's read of the windows and its use of the answer.
        /// </summary>
        public void OnNextEnumeration(System.Action action)
        {
            lock (_gate)
            {
                _onNextEnumeration = action;
            }
        }

        public IReadOnlyList<WindowInfo> EnumerateTopLevel()
        {
            Interlocked.Increment(ref _enumerateCalls);
            System.Action? hook;
            lock (_gate)
            {
                hook = _onNextEnumeration;
                _onNextEnumeration = null;
            }

            hook?.Invoke();
            lock (_gate)
            {
                if (_throwNext)
                {
                    _throwNext = false;
                    throw new InvalidOperationException("window snapshot failed");
                }

                return _windows.ToArray();
            }
        }

        public bool IsWindow(long hwnd)
        {
            lock (_gate)
            {
                return _windows.Any(w => w.Hwnd == hwnd);
            }
        }

        /// <summary>The window stays but is not visible (a window that is hidden for a moment).</summary>
        public void Hide(long hwnd)
        {
            lock (_gate)
            {
                _hidden.Add(hwnd);
            }
        }

        public void Unhide(long hwnd)
        {
            lock (_gate)
            {
                _hidden.Remove(hwnd);
            }
        }

        public bool IsIconic(long hwnd)
        {
            lock (_gate)
            {
                return _minimized.Contains(hwnd);
            }
        }

        /// <summary>How many times the host asked whether a window is visible.</summary>
        public int VisibleReads => Volatile.Read(ref _visibleReads);

        private int _visibleReads;

        public bool IsVisible(long hwnd)
        {
            Interlocked.Increment(ref _visibleReads);
            lock (_gate)
            {
                return !_hidden.Contains(hwnd) && _windows.Any(w => w.Hwnd == hwnd);
            }
        }

        public string? AppUserModelId(long hwnd) => null;

        public bool IsCloaked(long hwnd) => false;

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
