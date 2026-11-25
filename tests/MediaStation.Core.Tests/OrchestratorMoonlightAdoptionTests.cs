using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// What the Orchestrator does with the <see cref="AppWindowAttached"/> that <c>MoonlightHost</c> posts for a live client it adopted after a
/// MediaStation restart (AD-10, AD-15, ticket 10.7): the tile goes to <c>Background</c> with the audio rule of AD-5 and the shell on top, OK
/// returns to the same window without a second <see cref="StartApp"/>, and a window that is on top after the settle time makes it <c>Foreground</c>.
/// The Core code is the one of ticket 10.1 and 6.5; these tests pin the contract the host relies on.
/// </summary>
public class OrchestratorMoonlightAdoptionTests
{
    private const string Moonlight = "moonlight-pc";
    private const long StreamHwnd = 0x3C4D;
    private const int StreamRootPid = 77;

    private static (CoreOrchestrator Orchestrator, ShellSnapshot Adopted, OrchestratorResult Result) Adopted()
    {
        var (orchestrator, _) = StartedWith(WebAndMoonlight());
        var result = orchestrator.Handle(new AppWindowAttached(Moonlight, StreamHwnd, StreamRootPid, Adopted: false));
        return (orchestrator, Assert.IsType<ShellSnapshot>(result.Snapshot), result);
    }

    [Fact]
    public void An_adopted_client_in_the_background_is_muted_minimized_and_left_behind_the_shell_without_a_start_or_app_input()
    {
        var (_, adopted, result) = Adopted();

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(new MuteProcessTree(4, StreamRootPid), command),
            command => Assert.Equal(new MinimizeWindow(5, StreamHwnd), command),
            command => Assert.Equal(new ShowShell(6), command),
            command => AssertManaged(command, 7, 1, (StreamHwnd, StreamRootPid)));
        Assert.DoesNotContain(result.Commands, command => command is StartApp or SetInputRouting or ActivateWindow or UnmuteProcessTree);
        Assert.Equal(AppLifecycleState.Background, StateOf(adopted, Moonlight));
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(adopted, "netflix"));
    }

    [Fact]
    public void Ok_on_an_adopted_tile_returns_to_the_adopted_window_and_never_starts_the_client()
    {
        var (orchestrator, adopted, _) = Adopted();

        var back = orchestrator.Handle(new LaunchApp(Moonlight));

        Assert.Collection(
            back.Commands,
            command => Assert.Equal(new ActivateWindow(8, StreamHwnd), command),
            command => Assert.Equal(new UnmuteProcessTree(9, StreamRootPid), command),
            command =>
            {
                var routing = Assert.IsType<SetInputRouting>(command);
                Assert.Equal(10, routing.CmdId);
                Assert.Equal(InputMode.App, routing.Mode);
                Assert.Equal(AppType.Moonlight, routing.AppType);
                Assert.Equal(PointerPolicy.Allowed, routing.Pointer);
            });
        Assert.DoesNotContain(back.Commands, command => command is StartApp or ScheduleTimer);
        var snapshot = Assert.IsType<ShellSnapshot>(back.Snapshot);
        Assert.Equal(adopted.Rev + 1, snapshot.Rev);
        Assert.Equal(AppLifecycleState.Foreground, StateOf(snapshot, Moonlight));
    }

    [Fact]
    public void An_adopted_window_that_is_on_top_after_the_settle_time_makes_the_tile_foreground_with_the_unmute_and_the_routing()
    {
        var (orchestrator, adopted, adoption) = Adopted();

        // The window commands of the adoption have answered; while one is pending the Orchestrator does not judge the foreground (AD-15).
        foreach (var window in adoption.Commands.OfType<WindowCommand>())
        {
            orchestrator.Handle(new CommandCompleted(window.CmdId));
        }

        var observed = orchestrator.Handle(new ForegroundChanged(StreamHwnd, StreamRootPid));
        var timer = Assert.Single(observed.Commands.OfType<ScheduleTimer>(), t => t.Owner == "foreground");
        var settled = orchestrator.Handle(new TimerElapsed(timer.TimerId));

        Assert.Contains(settled.Commands, command => command is UnmuteProcessTree unmute && unmute.RootPid == StreamRootPid);
        var routing = Assert.Single(settled.Commands.OfType<SetInputRouting>());
        Assert.Equal(InputMode.App, routing.Mode);
        Assert.Equal(AppType.Moonlight, routing.AppType);
        Assert.Equal(PointerPolicy.Allowed, routing.Pointer);
        Assert.DoesNotContain(settled.Commands, command => command is ActivateWindow or StartApp or MuteProcessTree or MinimizeWindow);
        var snapshot = Assert.IsType<ShellSnapshot>(settled.Snapshot);
        Assert.True(snapshot.Rev > adopted.Rev);
        Assert.Equal(AppLifecycleState.Foreground, StateOf(snapshot, Moonlight));
    }

    /// <summary>The start that the host answers with an adoption: OK came before the probe, so the tile is <c>Starting</c> when the window arrives.</summary>
    [Fact]
    public void A_start_that_the_host_ends_with_an_adopted_window_goes_foreground_with_activate_window()
    {
        var (orchestrator, _) = StartedWith(WebAndMoonlight());
        var start = orchestrator.Handle(new LaunchApp(Moonlight));
        var startApp = Assert.Single(start.Commands.OfType<StartApp>());
        Assert.Equal(Moonlight, startApp.AppId);
        Assert.Equal(AppLifecycleState.Starting, StateOf(Assert.IsType<ShellSnapshot>(start.Snapshot), Moonlight));

        var attached = orchestrator.Handle(new AppWindowAttached(Moonlight, StreamHwnd, StreamRootPid, Adopted: false));

        Assert.Contains(attached.Commands, command => command is ActivateWindow activate && activate.Hwnd == StreamHwnd);
        Assert.Contains(attached.Commands, command => command is UnmuteProcessTree unmute && unmute.RootPid == StreamRootPid);
        var routing = Assert.Single(attached.Commands.OfType<SetInputRouting>());
        Assert.Equal(AppType.Moonlight, routing.AppType);
        Assert.DoesNotContain(attached.Commands, command => command is StartApp or MuteProcessTree or MinimizeWindow);
        Assert.Equal(AppLifecycleState.Foreground, StateOf(Assert.IsType<ShellSnapshot>(attached.Snapshot), Moonlight));
    }
}
