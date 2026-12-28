using MediaStation.App.Hosts.Native;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;

namespace MediaStation.Core.Tests;

/// <summary>
/// A program of the Store in <see cref="NativeAppHost"/> (ticket 2.7, E02-REQ-17, E02-REQ-18, E02-REQ-19, E02-REQ-21; AD-31): the activation, the window by
/// its AUMID or by the activated process tree, the foreign processes, the stop and the elevation. The activation is a stub, the windows are a fake.
/// </summary>
public partial class NativeAppHostTests
{
    private const string Aumid = "Contoso.App_0123456789abc!App";
    private const int ActivatedPid = 900;
    private const int FramePid = 77;

    // The handle of the frame follows the rule of the rig for an opened process, so a WM_CLOSE to it ends the process.
    private const long FrameHwnd = (ActivatedPid * 10) + 1;

    private static readonly StoreApp Contoso = new(AppId, AppCategory.Video, "Contoso", string.Empty, Aumid);

    private static WindowInfo Frame(long hwnd = FrameHwnd, int pid = FramePid) => new(hwnd, pid, "ApplicationFrameWindow", Visible: true, HasOwner: false);

    private static WindowInfo Core(long hwnd, int pid) => new(hwnd, pid, "Windows.UI.Core.CoreWindow", Visible: true, HasOwner: false);

    /// <summary>The activation gives a new process of <paramref name="pid"/> and runs <paramref name="show"/>, as Windows does when the app starts.</summary>
    private static FakeProcess Activates(Rig rig, System.Action<FakeWindows> show, int pid = ActivatedPid)
    {
        var process = rig.Openable(pid);
        rig.OnActivate = _ =>
        {
            rig.Parents.Add(new KeyValuePair<int, int>(pid, 800));
            show(rig.Windows);
            return new StoreActivation(0, pid);
        };
        return process;
    }

    private static LogEntry OneStartWarning(Rig rig)
    {
        var warn = Assert.Single(rig.Log.Entries, e => e.Level == LogLevel.Warn);
        Assert.Equal("nativeStartFailed", warn.Msg);
        return warn;
    }

    [Fact]
    public async Task A_program_of_the_store_is_activated_and_its_frame_is_the_window_of_the_activated_process()
    {
        var rig = new Rig(Contoso) { ReadElevated = static pid => pid == ActivatedPid };
        var process = Activates(rig, windows => windows.Add(Frame(), Aumid.ToUpperInvariant()));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal([new AppWindowAttached(AppId, FrameHwnd, ActivatedPid, Adopted: false, Elevated: true), new CommandCompleted(1)], rig.Posted);
        Assert.Equal([Aumid], rig.Activations);
        Assert.Empty(rig.Starts);
        var launch = Assert.Single(rig.Log.Entries, e => e.Msg == "appLaunch");
        Assert.Equal(Aumid, launch.Data!["aumid"]);
        Assert.Equal(ActivatedPid, launch.Data["pid"]);
        Assert.Equal(0, process.KillCalls);
    }

    [Fact]
    public async Task A_program_without_a_frame_is_the_window_of_the_activated_process_tree()
    {
        var rig = new Rig(Contoso);
        Activates(rig, windows => windows.Add(new WindowInfo(FrameHwnd, ActivatedPid, "ContosoWindow", Visible: true, HasOwner: false)));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal(new AppWindowAttached(AppId, FrameHwnd, ActivatedPid, Adopted: false), rig.Posted[0]);
    }

    [Fact]
    public async Task The_window_with_the_aumid_wins_over_a_window_of_the_tree()
    {
        var rig = new Rig(Contoso);
        Activates(rig, windows =>
        {
            windows.Add(new WindowInfo(5001, ActivatedPid, "ContosoSplash", Visible: true, HasOwner: false));
            windows.Add(Frame(), Aumid);
        });

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal(FrameHwnd, Assert.IsType<AppWindowAttached>(rig.Posted[0]).Hwnd);
    }

    [Fact]
    public async Task A_core_window_with_the_aumid_is_not_the_window_beside_the_frame()
    {
        var rig = new Rig(Contoso);
        Activates(rig, windows =>
        {
            windows.Add(Core(5001, ActivatedPid), Aumid);
            windows.Add(Frame(), Aumid);
        });

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal(FrameHwnd, Assert.IsType<AppWindowAttached>(rig.Posted[0]).Hwnd);
    }

    [Fact]
    public async Task A_cloaked_frame_is_no_window_until_it_shows()
    {
        var rig = new Rig(Contoso);
        Activates(rig, windows => windows.Add(Frame(), Aumid, cloaked: true));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitLog("appLaunch");
        rig.Time.Advance(TimeSpan.FromSeconds(1));
        await Task.Delay(100, Ct);
        Assert.Empty(rig.Posted);

        rig.Windows.Uncloak(FrameHwnd);
        await rig.AdvanceUntil(() => rig.Posted.Count >= 2);

        Assert.Equal(FrameHwnd, Assert.IsType<AppWindowAttached>(rig.Posted[0]).Hwnd);
    }

    [Fact]
    public async Task A_minimized_cloaked_window_is_the_window()
    {
        var rig = new Rig(Contoso);
        Activates(rig, windows => windows.Add(Frame(), Aumid, cloaked: true, iconic: true));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal(FrameHwnd, Assert.IsType<AppWindowAttached>(rig.Posted[0]).Hwnd);
    }

    [Theory]
    [InlineData("a frame of another app")]
    [InlineData("a core window of the activated process")]
    [InlineData("a cloaked frame")]
    public async Task Another_window_is_not_chosen_and_the_start_fails_with_one_warning_and_ends_the_program(string what)
    {
        var rig = new Rig(Contoso);
        var process = Activates(rig, windows =>
        {
            switch (what)
            {
                case "a frame of another app":
                    windows.Add(Frame(), "Other.App_0123456789abc!App");
                    break;
                case "a core window of the activated process":
                    windows.Add(Core(5001, ActivatedPid), aumid: null);
                    break;
                default:
                    windows.Add(Frame(), Aumid, cloaked: true);
                    break;
            }
        });

        rig.Port.Start(new StartApp(1, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal([new CommandFailed(1, ErrorCode.WindowNotFound)], rig.Posted);
        Assert.Equal("windowTimeout", OneStartWarning(rig).Data!["reason"]);
        Assert.Equal(1, process.KillCalls);
        Assert.Empty(rig.PostedCloses);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task An_invisible_or_owned_window_with_the_aumid_is_not_the_window(bool visible, bool owned)
    {
        var rig = new Rig(Contoso);
        Activates(rig, windows =>
        {
            windows.Add(new WindowInfo(5001, FramePid, "ApplicationFrameWindow", visible, owned), Aumid);
            windows.Add(new WindowInfo(5002, ActivatedPid, "ContosoWindow", visible, owned), aumid: null);
            windows.Add(Frame(), Aumid);
        });

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);

        Assert.Equal(FrameHwnd, Assert.IsType<AppWindowAttached>(rig.Posted[0]).Hwnd);
    }

    [Fact]
    public async Task A_program_that_ran_before_the_tile_opens_is_reported_as_adopted()
    {
        var rig = new Rig(Contoso);
        rig.Parents.Add(new KeyValuePair<int, int>(ActivatedPid, 800));
        rig.Openable(ActivatedPid);
        rig.Windows.Add(Frame(), Aumid);
        rig.OnActivate = static _ => new StoreActivation(0, ActivatedPid);

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(2);
        Assert.Equal(new AppWindowAttached(AppId, FrameHwnd, ActivatedPid, Adopted: true), rig.Posted[0]);

        // A second start reports the adopted session and activates nothing.
        rig.Port.Start(new StartApp(2, AppId));
        await rig.Settled(4);

        Assert.Equal([new AppWindowAttached(AppId, FrameHwnd, ActivatedPid, Adopted: true), new CommandCompleted(2)], rig.Posted.Skip(2));
        Assert.Equal([Aumid], rig.Activations);
    }

    [Fact]
    public async Task A_failed_start_of_a_program_that_ran_before_leaves_it_running()
    {
        var rig = new Rig(Contoso);
        rig.Parents.Add(new KeyValuePair<int, int>(ActivatedPid, 800));
        var process = rig.Openable(ActivatedPid);
        rig.OnActivate = static _ => new StoreActivation(0, ActivatedPid);

        rig.Port.Start(new StartApp(1, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal([new CommandFailed(1, ErrorCode.WindowNotFound)], rig.Posted);
        Assert.Equal(0, process.KillCalls);
        Assert.False(process.HasExited);
        Assert.Equal(1, process.DisposeCalls);
    }

    [Fact]
    public async Task A_failed_start_after_a_failed_read_of_the_process_list_ends_no_program()
    {
        var rig = new Rig(Contoso);
        rig.Parents.Clear();
        var process = rig.Openable(ActivatedPid);
        rig.OnActivate = _ =>
        {
            // Only the read before the activation failed.
            rig.Parents.Add(new KeyValuePair<int, int>(Rig.OwnPid, 1));
            return new StoreActivation(0, ActivatedPid);
        };

        rig.Port.Start(new StartApp(1, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 1);
        await rig.Settled(1);

        Assert.Equal([new CommandFailed(1, ErrorCode.WindowNotFound)], rig.Posted);
        Assert.Equal(0, process.KillCalls);
        Assert.False(process.HasExited);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_exception_after_the_activation_ends_only_a_program_that_the_start_ran(bool ranBefore)
    {
        var rig = new Rig(Contoso);
        var process = rig.Openable(ActivatedPid);
        if (ranBefore)
        {
            rig.Parents.Add(new KeyValuePair<int, int>(ActivatedPid, 800));
        }

        rig.OnActivate = static _ => new StoreActivation(0, ActivatedPid);
        rig.Windows.OnNextEnumeration(static () => throw new InvalidOperationException("enumeration failed"));

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(1);

        Assert.Equal([new CommandFailed(1, ErrorCode.Unexpected)], rig.Posted);
        Assert.Equal(ranBefore ? 0 : 1, process.KillCalls);
        Assert.Equal(ranBefore ? 1 : 0, process.DisposeCalls);
    }

    [Fact]
    public async Task A_stop_during_the_wait_for_the_window_closes_a_program_that_ran_before_and_keeps_its_process_object()
    {
        var rig = new Rig(Contoso);
        rig.Parents.Add(new KeyValuePair<int, int>(ActivatedPid, 800));
        var process = rig.Openable(ActivatedPid);
        rig.OnActivate = static _ => new StoreActivation(0, ActivatedPid);
        using var searching = new ManualResetEventSlim();
        rig.Windows.OnNextEnumeration(searching.Set);
        rig.Port.Start(new StartApp(1, AppId));
        Assert.True(searching.Wait(Wait, Ct));

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Count >= 3);
        await rig.Settled(3);

        Assert.Single(rig.Posted.OfType<ProcessExited>());
        Assert.Contains(new CommandCompleted(2), rig.Posted);
        Assert.Contains(new CommandFailed(1, ErrorCode.Unexpected), rig.Posted);
        Assert.Equal("stoppedDuringStart", OneStartWarning(rig).Data!["reason"]);
        Assert.True(process.HasExited);
        Assert.Equal(0, process.DisposeCalls);
    }

    [Fact]
    public async Task An_activated_process_that_is_gone_fails_the_start_with_one_warning()
    {
        var rig = new Rig(Contoso);
        rig.OnActivate = static _ => new StoreActivation(0, ActivatedPid);

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(1);

        Assert.Equal([new CommandFailed(1, ErrorCode.WindowNotFound)], rig.Posted);
        Assert.Equal("exitedBeforeWindow", OneStartWarning(rig).Data!["reason"]);
    }

    [Fact]
    public async Task A_stop_sends_close_to_the_frame_and_the_program_exits()
    {
        var rig = new Rig(Contoso);
        var process = Activates(rig, windows => windows.Add(Frame(), Aumid));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.WaitCompleted(2);
        await rig.Settled(4);

        Assert.Equal([FrameHwnd], rig.PostedCloses);
        Assert.Equal(0, process.KillCalls);
        Assert.Single(rig.Posted.OfType<ProcessExited>());
    }

    [Fact]
    public async Task A_program_that_does_not_answer_close_gets_its_activated_tree_killed()
    {
        var rig = new Rig(Contoso) { IgnoreClose = true };
        var process = Activates(rig, windows => windows.Add(Frame(), Aumid));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Any(m => m is CommandCompleted { CmdId: 2 }));
        await rig.Settled(4);

        Assert.Equal([FrameHwnd], rig.PostedCloses);
        Assert.Equal(1, process.KillCalls);
        Assert.Single(rig.Posted.OfType<ProcessExited>());
    }

    /// <summary>Ticket 2.12 (BUG-06): a second start of a program of the Store that cannot be closed activates nothing.</summary>
    [Fact]
    public async Task A_start_whose_previous_program_of_the_store_survives_the_close_activates_nothing()
    {
        var rig = new Rig(Contoso) { IgnoreClose = true };
        var process = Activates(rig, windows => windows.Add(Frame(), Aumid));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);
        process.IgnoreKill = true;

        rig.Port.Start(new StartApp(2, AppId));
        await rig.AdvanceUntil(() => rig.Posted.Any(m => m is CommandCompleted { CmdId: 2 } or CommandFailed { CmdId: 2 }));

        Assert.Contains(new CommandFailed(2, ErrorCode.Unexpected), rig.Posted);
        Assert.Equal([Aumid], rig.Activations);
        Assert.Equal("previousStillRuns", Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed").Data!["reason"]);
        Assert.DoesNotContain(rig.Posted, m => m is ProcessExited);
    }

    [Fact]
    public async Task A_stop_during_the_activation_ends_the_program_that_the_start_ran()
    {
        var rig = new Rig(Contoso);
        var process = rig.Openable(ActivatedPid);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        rig.OnActivate = _ =>
        {
            entered.Set();
            release.Wait(Wait, Ct);
            return new StoreActivation(0, ActivatedPid);
        };
        rig.Port.Start(new StartApp(1, AppId));
        Assert.True(entered.Wait(Wait, Ct));

        rig.Port.Stop(new StopApp(2, AppId));
        await rig.WaitCompleted(2);
        release.Set();
        await rig.Settled(3);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2), new CommandFailed(1, ErrorCode.Unexpected)], rig.Posted);
        Assert.Equal("stoppedDuringStart", OneStartWarning(rig).Data!["reason"]);
        Assert.Equal(1, process.KillCalls);
    }

    [Theory]
    [InlineData("pid zero")]
    [InlineData("the frame host")]
    [InlineData("above MediaStation")]
    [InlineData("above the desktop")]
    [InlineData("explorer without a desktop")]
    [InlineData("no process list")]
    public async Task An_activation_that_gives_a_foreign_process_fails_and_ends_nothing(string what)
    {
        var rig = new Rig(Contoso);
        var pid = what == "pid zero" ? 0 : ActivatedPid;
        var process = Activates(rig, windows => windows.Add(Frame(), Aumid), pid);
        switch (what)
        {
            case "the frame host":
                rig.ImagePath = static _ => @"C:\Windows\System32\APPLICATIONFRAMEHOST.EXE";
                break;
            case "above MediaStation":
                rig.Parents.Clear();
                rig.Parents.Add(new KeyValuePair<int, int>(Rig.OwnPid, ActivatedPid));
                break;
            case "above the desktop":
                rig.Parents.Add(new KeyValuePair<int, int>(3000, ActivatedPid));
                break;
            case "explorer without a desktop":
                rig.DesktopShellPid = null;
                rig.ImagePath = static _ => @"C:\Windows\explorer.exe";
                break;
            case "no process list":
                rig.OnActivate = _ =>
                {
                    rig.Parents.Clear();
                    return new StoreActivation(0, ActivatedPid);
                };
                break;
        }

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(1);
        rig.Port.Stop(new StopApp(2, AppId));
        await rig.Settled(3);

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), rig.Posted[0]);
        Assert.Equal("foreignProcess", OneStartWarning(rig).Data!["reason"]);
        Assert.Equal(0, process.KillCalls);
        Assert.Empty(rig.PostedCloses);
    }

    [Fact]
    public async Task A_program_that_exits_after_its_window_gives_its_exit_code()
    {
        var rig = new Rig(Contoso);
        var process = Activates(rig, windows => windows.Add(Frame(), Aumid));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);

        process.Exit();
        await rig.Settled(3);

        Assert.Equal(new ProcessExited(AppId, 0), rig.Posted[2]);
    }

    [Fact]
    public async Task An_activation_error_of_an_installed_program_fails_with_one_warning_and_its_code()
    {
        var rig = new Rig(Contoso) { OnActivate = static _ => new StoreActivation(unchecked((int)0x80270254), 0) };

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(1);

        Assert.Equal([new CommandFailed(1, ErrorCode.Unexpected)], rig.Posted);
        var warn = OneStartWarning(rig);
        Assert.Equal("activationFailed", warn.Data!["reason"]);
        Assert.Equal("0x80270254", warn.Data["hresult"]);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Msg == "appLaunch");
    }

    [Fact]
    public async Task An_activation_of_a_program_that_windows_does_not_know_is_a_missing_program()
    {
        var rig = new Rig(Contoso)
        {
            OnActivate = static _ => new StoreActivation(unchecked((int)0x80270254), 0),
            IsStoreAppMissing = static aumid => aumid == Aumid,
        };

        rig.Port.Start(new StartApp(1, AppId));
        await rig.Settled(1);

        Assert.Equal([new CommandFailed(1, ErrorCode.ClientNotFound)], rig.Posted);
        var entry = Assert.Single(rig.Log.Entries, e => e.Msg == "nativeStartFailed");
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.DoesNotContain(rig.Log.Entries, e => e.Level == LogLevel.Warn);
    }

    [Fact]
    public async Task A_probe_does_not_adopt_a_program_of_the_store()
    {
        var rig = new Rig(Contoso);
        rig.Openable(ActivatedPid);
        rig.Windows.Add(Frame(), Aumid);

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await Task.Delay(200, Ct);

        Assert.Empty(rig.Posted);
        Assert.Empty(rig.Activations);
        Assert.Equal(0, rig.ImagePathCalls);
    }

    [Fact]
    public async Task A_new_program_of_the_tile_does_not_change_the_window_search_of_the_running_one()
    {
        var rig = new Rig(Contoso);
        Activates(rig, windows => windows.Add(Frame(), Aumid));
        rig.Port.Start(new StartApp(1, AppId));
        await rig.WaitCompleted(1);
        rig.Port.SetRegistry(new SetAppRegistry(0) { Entries = [Plex] });

        rig.Port.Probe(new ProbeExisting(5, AppId));
        await rig.Settled(3);

        Assert.Equal(new AppWindowAttached(AppId, FrameHwnd, ActivatedPid, Adopted: false), rig.Posted[2]);
    }

    [Fact]
    public async Task A_program_with_an_exe_reads_no_window_id()
    {
        var rig = new Rig();

        await rig.StartAttached(1);

        Assert.Equal(0, rig.Windows.IdReads);
    }
}
