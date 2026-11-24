using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Home and the return to the same stream session for a <c>moonlight</c> app, pinned command by command (AD-5, ticket 10.5):
/// Home is <c>mute</c> → <c>minimize</c> (never hidden) → shell on top → shell routing, with no page pause and no deadline;
/// OK on the <c>Background</c> tile is <c>LaunchApp</c>, which activates the stored window, unmutes the tree and routes app input
/// and never starts the client again. Back (<c>key:Escape</c>, ticket 10.2) is one key to the stream window after every return.
/// </summary>
public class OrchestratorMoonlightReturnTests
{
    private const string Moonlight = "moonlight-pc";
    private const long StreamHwnd = 0x1A2B;
    private const int StreamRootPid = 4321;
    private const int EscapeVk = 0x1B;
    private const int Cycles = 16;

    /// <summary>Commands of one cycle: Home 4 + return 3 + Back 1.</summary>
    private const int CommandsPerCycle = 8;

    private static Action Press(ActionKind kind) => new(kind, ActionPhase.Press, ActionSource.Remote, 5);

    private static (CoreOrchestrator Orchestrator, ShellSnapshot Foreground) InForeground()
    {
        var (orchestrator, _) = StartedWith(WebAndMoonlight());
        var foreground = Foreground(orchestrator, Moonlight, StreamHwnd);
        Assert.Equal(AppLifecycleState.Foreground, StateOf(foreground, Moonlight));
        return (orchestrator, foreground);
    }

    /// <summary>The Home sequence of AD-5 with <paramref name="firstCmdId"/> on the mute; the epoch is the one of the routing, which is the only epoch-bearing command.</summary>
    private static void AssertHome(OrchestratorResult home, long firstCmdId, long epoch)
    {
        Assert.Collection(
            home.Commands,
            command => Assert.Equal(new MuteProcessTree(firstCmdId, StreamRootPid), command),
            command => Assert.Equal(new MinimizeWindow(firstCmdId + 1, StreamHwnd), command),
            command => Assert.Equal(new ShowShell(firstCmdId + 2), command),
            command => Assert.Equal(new SetInputRouting(firstCmdId + 3, InputMode.Shell, null, PointerPolicy.Blocked, epoch), command));
        var snapshot = Assert.IsType<ShellSnapshot>(home.Snapshot);
        Assert.Equal(AppLifecycleState.Background, StateOf(snapshot, Moonlight));
        Assert.Equal(ActionKind.Home, Assert.Single(home.Actions).Kind);
    }

    /// <summary>The return of AD-5: the stored window is activated, the tree unmuted and app input routed, with no <see cref="StartApp"/> and nothing that waits.</summary>
    private static void AssertReturn(OrchestratorResult back, long firstCmdId, long epoch)
    {
        Assert.Collection(
            back.Commands,
            command => Assert.Equal(new ActivateWindow(firstCmdId, StreamHwnd), command),
            command => Assert.Equal(new UnmuteProcessTree(firstCmdId + 1, StreamRootPid), command),
            command => Assert.Equal(new SetInputRouting(firstCmdId + 2, InputMode.App, AppType.Moonlight, PointerPolicy.Allowed, epoch), command));
        Assert.DoesNotContain(back.Commands, command => command is StartApp or SendPagePause or ScheduleTimer or MuteProcessTree or MinimizeWindow);
        var snapshot = Assert.IsType<ShellSnapshot>(back.Snapshot);
        Assert.Equal(AppLifecycleState.Foreground, StateOf(snapshot, Moonlight));
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(snapshot, "netflix"));
        Assert.Empty(back.Actions);
    }

    private static void AssertEscape(OrchestratorResult back, long cmdId)
    {
        var key = Assert.IsType<SendKey>(Assert.Single(back.Commands));
        Assert.Equal(new SendKey(cmdId, EscapeVk), key);
        Assert.Null(back.Snapshot);
        Assert.Empty(back.Actions);
        Assert.Equal(new BackApplied(Moonlight, new BackAction(EscapeVk), cmdId), back.BackApplied);
    }

    [Fact]
    public void Home_mutes_the_stream_then_minimizes_it_then_shows_the_shell_with_no_pause_and_no_hide()
    {
        var (orchestrator, foreground) = InForeground();

        var home = orchestrator.Handle(Press(ActionKind.Home));

        var firstCmdId = Assert.IsType<MuteProcessTree>(home.Commands[0]).CmdId;
        Assert.True(firstCmdId > 0);
        AssertHome(home, firstCmdId, epoch: 3);
        Assert.Equal(foreground.Rev + 1, home.Snapshot!.Rev);
        Assert.DoesNotContain(home.Commands, command => command is SendPagePause or ScheduleTimer or CancelTimer or StopApp);
        Assert.Null(home.PauseResolved);
    }

    [Fact]
    public void Ok_on_the_background_tile_returns_to_the_same_window_without_starting_the_client()
    {
        var (orchestrator, _) = InForeground();
        var home = orchestrator.Handle(Press(ActionKind.Home));
        var homeFirst = Assert.IsType<MuteProcessTree>(home.Commands[0]).CmdId;
        Assert.Equal(AppLifecycleState.Background, StateOf(home.Snapshot!, Moonlight));

        var back = orchestrator.Handle(new LaunchApp(Moonlight));

        AssertReturn(back, homeFirst + 4, epoch: 4);
        Assert.Equal(home.Snapshot!.Rev + 1, back.Snapshot!.Rev);
        Assert.Null(back.PauseResolved);
    }

    [Fact]
    public void Sixteen_cycles_of_home_and_return_keep_the_order_the_window_and_start_nothing()
    {
        var (orchestrator, _) = InForeground();
        long firstCmdId = 0;
        var previousRev = 0L;

        for (var cycle = 0; cycle < Cycles; cycle++)
        {
            var home = orchestrator.Handle(Press(ActionKind.Home));
            if (cycle == 0)
            {
                firstCmdId = Assert.IsType<MuteProcessTree>(home.Commands[0]).CmdId;
            }

            // Every cycle takes eight command ids and two routing epochs; the first epoch of the app is 2 (the attach).
            var cycleBase = firstCmdId + (cycle * CommandsPerCycle);
            var epochBase = 3 + (cycle * 2);
            AssertHome(home, cycleBase, epochBase);
            Assert.True(home.Snapshot!.Rev > previousRev);

            var back = orchestrator.Handle(new LaunchApp(Moonlight));
            AssertReturn(back, cycleBase + 4, epochBase + 1);
            Assert.Equal(home.Snapshot!.Rev + 1, back.Snapshot!.Rev);

            var escape = orchestrator.Handle(Press(ActionKind.Back));
            AssertEscape(escape, cycleBase + 7);
            previousRev = back.Snapshot!.Rev;
        }
    }

    [Fact]
    public void Back_after_a_return_is_one_escape_key_and_leaves_the_session_in_the_foreground()
    {
        var (orchestrator, _) = InForeground();
        orchestrator.Handle(Press(ActionKind.Home));
        var back = orchestrator.Handle(new LaunchApp(Moonlight));
        var returnLast = back.Commands[^1].CmdId;

        var escape = orchestrator.Handle(Press(ActionKind.Back));

        AssertEscape(escape, returnLast + 1);
        var again = orchestrator.Handle(Press(ActionKind.Back));
        AssertEscape(again, returnLast + 2);

        // The tile is still in the foreground: a second Home runs the whole sequence again, which a changed state would not.
        var home = orchestrator.Handle(Press(ActionKind.Home));
        AssertHome(home, returnLast + 3, epoch: 5);
    }

    [Fact]
    public void Back_with_the_stream_in_the_background_sends_no_key_and_goes_to_the_shell()
    {
        var (orchestrator, _) = InForeground();
        orchestrator.Handle(Press(ActionKind.Home));
        var back = Press(ActionKind.Back);

        var result = orchestrator.Handle(back);

        Assert.Empty(result.Commands);
        Assert.Null(result.BackApplied);
        Assert.Equal([back], result.Actions);
    }

    [Fact]
    public void A_second_ok_while_the_stream_is_already_in_the_foreground_changes_nothing()
    {
        var (orchestrator, _) = InForeground();
        orchestrator.Handle(Press(ActionKind.Home));
        orchestrator.Handle(new LaunchApp(Moonlight));

        var repeated = orchestrator.Handle(new LaunchApp(Moonlight));

        Assert.Empty(repeated.Commands);
        Assert.Null(repeated.Snapshot);
        Assert.Equal(nameof(LaunchApp), repeated.IgnoredIntent?.Intent);
    }
}
