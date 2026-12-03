using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>
/// The Orchestrator side of a <c>moonlight</c> tile in app mode (backlog-30, AD-10, AD-15): a clean exit (code 0) of the client ends in <c>NotRunning</c>
/// instead of <c>Failed</c>, and a fact of the same process with another window changes only the window set.
/// </summary>
public class OrchestratorMoonlightAppModeTests
{
    private const string AppId = "moonlight-pc";

    /// <summary>The root pid that <see cref="OrchestratorTestSupport.Foreground"/> attaches the window with.</summary>
    private const int RootPid = 4321;

    private static LoadedConfig AppModeConfig() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp(AppId, AppCategory.Game, "PC", "pc.png"),
        ]),
        new InputConfig([], []),
        new Settings());

    private static LoadedConfig StreamModeConfig() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new MoonlightApp(AppId, AppCategory.Game, "PC", "pc.png", "alder", "Desktop"),
        ]),
        new InputConfig([], []),
        new Settings());

    private static CoreOrchestrator AppModeOrchestrator() => StartedWith(AppModeConfig()).Orchestrator;

    [Fact]
    public void Exit_code_zero_in_foreground_enters_not_running_shows_the_shell_and_focuses_the_tile()
    {
        var orchestrator = AppModeOrchestrator();
        var foreground = Foreground(orchestrator, AppId);

        var result = orchestrator.Handle(new ProcessExited(AppId, 0));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(RootPid, Assert.IsType<ForgetProcessTree>(command).RootPid),
            command => Assert.IsType<ShowShell>(command),
            command =>
            {
                var routing = Assert.IsType<SetInputRouting>(command);
                Assert.Equal(InputMode.Shell, routing.Mode);
                Assert.Equal(PointerPolicy.Blocked, routing.Pointer);
            },
            command => Assert.Empty(Assert.IsType<SetManagedWindows>(command).Apps));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(foreground.Rev + 1, snapshot.Rev);
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(snapshot, AppId));
        Assert.Equal(new FocusRequest(AppId, foreground.FocusRequest!.Seq + 1), snapshot.FocusRequest);
    }

    [Fact]
    public void Exit_code_zero_in_background_enters_not_running_and_leaves_the_shell_alone()
    {
        var orchestrator = AppModeOrchestrator();
        var background = Background(orchestrator, AppId);

        var result = orchestrator.Handle(new ProcessExited(AppId, 0));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(RootPid, Assert.IsType<ForgetProcessTree>(command).RootPid),
            command => Assert.Empty(Assert.IsType<SetManagedWindows>(command).Apps));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(background.Rev + 1, snapshot.Rev);
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(snapshot, AppId));
        Assert.Equal(background.FocusRequest, snapshot.FocusRequest);
    }

    [Fact]
    public void A_tile_that_ended_cleanly_can_be_launched_again()
    {
        var orchestrator = AppModeOrchestrator();
        Foreground(orchestrator, AppId);
        orchestrator.Handle(new ProcessExited(AppId, 0));

        var result = orchestrator.Handle(new LaunchApp(AppId));

        Assert.Contains(result.Commands, command => command is StartApp start && start.AppId == AppId);
        Assert.Equal(AppLifecycleState.Starting, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), AppId));
    }

    [Theory]
    [InlineData("foreground", 1)]
    [InlineData("foreground", null)]
    [InlineData("background", 1)]
    [InlineData("background", null)]
    public void Any_other_exit_code_in_app_mode_is_a_failure(string state, int? exitCode)
    {
        var orchestrator = AppModeOrchestrator();
        if (state == "foreground")
        {
            Foreground(orchestrator, AppId);
        }
        else
        {
            Background(orchestrator, AppId);
        }

        var result = orchestrator.Handle(new ProcessExited(AppId, exitCode));

        Assert.Equal(AppLifecycleState.Failed, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), AppId));
    }

    [Theory]
    [InlineData("foreground")]
    [InlineData("background")]
    public void Exit_code_zero_of_a_stream_tile_is_still_a_failure(string state)
    {
        var (orchestrator, _) = StartedWith(StreamModeConfig());
        if (state == "foreground")
        {
            Foreground(orchestrator, AppId);
        }
        else
        {
            Background(orchestrator, AppId);
        }

        var result = orchestrator.Handle(new ProcessExited(AppId, 0));

        Assert.Equal(AppLifecycleState.Failed, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), AppId));
    }

    [Fact]
    public void Exit_code_zero_while_starting_in_app_mode_is_a_failure()
    {
        var orchestrator = AppModeOrchestrator();
        orchestrator.Handle(new LaunchApp(AppId));

        var result = orchestrator.Handle(new ProcessExited(AppId, 0));

        Assert.Equal(AppLifecycleState.Failed, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), AppId));
    }

    [Theory]
    [InlineData("foreground")]
    [InlineData("background")]
    public void A_window_change_of_the_same_process_moves_only_the_managed_window(string state)
    {
        var orchestrator = AppModeOrchestrator();
        var before = state == "foreground" ? Foreground(orchestrator, AppId) : Background(orchestrator, AppId);

        var result = orchestrator.Handle(new AppWindowAttached(AppId, 0x2B3C, RootPid, Adopted: false));

        // No window command that changes visibility or foreground, no state change, no routing, no sound (AD-15).
        var managed = Assert.IsType<SetManagedWindows>(Assert.Single(result.Commands, c => c is not ReportForeground));
        Assert.Equal([new ManagedWindow(0x2B3C, RootPid)], managed.Apps);
        Assert.DoesNotContain(result.Commands, c => c is ActivateWindow or MinimizeWindow or ShowShell or SetInputRouting or MuteProcessTree or UnmuteProcessTree);
        Assert.Null(result.Snapshot);
        var after = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);
        Assert.Equal(StateOf(before, AppId), StateOf(after, AppId));
    }

    [Fact]
    public void A_repeated_fact_with_the_same_window_changes_nothing()
    {
        var orchestrator = AppModeOrchestrator();
        Foreground(orchestrator, AppId);

        var result = orchestrator.Handle(new AppWindowAttached(AppId, 0x1A2B, RootPid, Adopted: false));

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
    }

    [Theory]
    [InlineData("foreground")]
    [InlineData("background")]
    public void A_fact_of_another_process_changes_nothing(string state)
    {
        var orchestrator = AppModeOrchestrator();
        if (state == "foreground")
        {
            Foreground(orchestrator, AppId);
        }
        else
        {
            Background(orchestrator, AppId);
        }

        var result = orchestrator.Handle(new AppWindowAttached(AppId, 0x2B3C, RootPid + 1, Adopted: false));

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
    }

    /// <summary>AD-15: the window-change rule is general (any tile whose host reports another window of the same process), not only Moonlight in app mode.</summary>
    [Theory]
    [InlineData("netflix")]
    [InlineData("plex")]
    public void The_window_change_rule_applies_to_web_and_native_tiles_too(string appId)
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, appId);

        var changed = orchestrator.Handle(new AppWindowAttached(appId, 0x2B3C, RootPid, Adopted: false));
        var same = orchestrator.Handle(new AppWindowAttached(appId, 0x2B3C, RootPid, Adopted: false));
        var otherRoot = orchestrator.Handle(new AppWindowAttached(appId, 0x3C4D, RootPid + 1, Adopted: false));

        var managed = Assert.IsType<SetManagedWindows>(Assert.Single(changed.Commands, c => c is not ReportForeground));
        Assert.Equal([new ManagedWindow(0x2B3C, RootPid)], managed.Apps);
        Assert.Null(changed.Snapshot);
        Assert.Empty(same.Commands);
        Assert.Empty(otherRoot.Commands);
    }

    /// <summary>A clean exit code does not change the close of a tile: in <c>Stopping</c> the exit settles the stop whatever the code is (AD-10).</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void An_exit_in_stopping_settles_the_stop_the_same_way_with_or_without_a_code(int code)
    {
        var withCode = AppModeOrchestrator();
        var without = AppModeOrchestrator();
        foreach (var orchestrator in new[] { withCode, without })
        {
            Background(orchestrator, AppId);
            orchestrator.Handle(new CloseApp(AppId));
        }

        var resultWithCode = withCode.Handle(new ProcessExited(AppId, code));
        var resultWithout = without.Handle(new ProcessExited(AppId));

        Assert.Equal(resultWithout.Commands.Select(c => c.GetType()), resultWithCode.Commands.Select(c => c.GetType()));
        var snapshot = Assert.IsType<ShellSnapshot>(resultWithCode.Snapshot);
        Assert.Equal(StateOf(Assert.IsType<ShellSnapshot>(resultWithout.Snapshot), AppId), StateOf(snapshot, AppId));
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(snapshot, AppId));
    }

    [Fact]
    public void Returning_from_the_background_after_a_window_change_activates_the_new_window()
    {
        var orchestrator = AppModeOrchestrator();
        Background(orchestrator, AppId);
        orchestrator.Handle(new AppWindowAttached(AppId, 0x2B3C, RootPid, Adopted: false));

        var result = orchestrator.Handle(new LaunchApp(AppId));

        Assert.Contains(new ActivateWindow(result.Commands.OfType<ActivateWindow>().Single().CmdId, 0x2B3C), result.Commands);
    }
}
