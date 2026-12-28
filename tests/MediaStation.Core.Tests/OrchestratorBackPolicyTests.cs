using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Back in <c>app</c> mode over a <c>moonlight</c> or <c>native</c> app (AD-8, AD-11): the <c>back</c> policy of the entry decides, <c>home</c> leaves like the Home key,
/// <c>key:&lt;name&gt;</c> sends one <see cref="SendKey"/> and changes nothing else. The <c>web</c> branch is in <see cref="OrchestratorBackTests"/>.
/// </summary>
public class OrchestratorBackPolicyTests
{
    private const string Plex = "plex";
    private const string Moonlight = "moonlight-pc";

    private static Action Press(ActionKind kind = ActionKind.Back, ActionPhase phase = ActionPhase.Press, ActionSource source = ActionSource.Remote) =>
        new(kind, phase, source, 5);

    /// <summary>Entries of one type each; a <c>null</c> policy leaves the default of AD-11 (<c>key:Escape</c> for moonlight, <c>home</c> for native).</summary>
    private static LoadedConfig WithBack(string? moonlightBack = null, string? nativeBack = null)
    {
        var moonlight = new MoonlightApp(Moonlight, AppCategory.Game, "Moonlight", "moonlight.png", "192.168.1.10", "Desktop");
        var native = new NativeApp(Plex, AppCategory.Game, "Plex", "plex.png", "C:\\Plex\\Plex.exe");
        return new LoadedConfig(
            new AppsConfig([
                new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
                moonlightBack is null ? moonlight : moonlight with { Back = moonlightBack },
                nativeBack is null ? native : native with { Back = nativeBack },
            ]),
            new InputConfig([], []),
            new Settings());
    }

    private static CoreOrchestrator On(string appId, LoadedConfig? config = null, long hwnd = 0x3C4D)
    {
        var (orchestrator, _) = StartedWith(config ?? WithBack());
        Foreground(orchestrator, appId, hwnd);
        return orchestrator;
    }

    /// <summary>The home sequence of a non-web app: mute, minimize the known window, shell on top, shell routing; <c>Background</c> in the snapshot; Action <c>home</c> to the Shell.</summary>
    private static void AssertHomeSequence(OrchestratorResult result, string appId, long hwnd, ActionSource source = ActionSource.Remote)
    {
        Assert.Collection(
            result.Commands,
            command => Assert.IsType<MuteProcessTree>(command),
            command => Assert.Equal(hwnd, Assert.IsType<MinimizeWindow>(command).Hwnd),
            command => Assert.IsType<ShowShell>(command),
            command => Assert.Equal(InputMode.Shell, Assert.IsType<SetInputRouting>(command).Mode));
        Assert.Equal(AppLifecycleState.Background, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), appId));
        var home = Assert.Single(result.Actions);
        Assert.Equal(ActionKind.Home, home.Kind);
        Assert.Equal(ActionPhase.Press, home.Phase);
        Assert.Equal(source, home.Source);
    }

    [Fact]
    public void Back_in_native_with_the_default_policy_runs_the_home_sequence()
    {
        var orchestrator = On(Plex, hwnd: 0x77);

        var result = orchestrator.Handle(Press());

        AssertHomeSequence(result, Plex, 0x77);
        Assert.Equal(new BackApplied(Plex, BackAction.Home, null), result.BackApplied);
        Assert.Null(result.BackResolved);
    }

    [Theory]
    [InlineData(Plex)]
    [InlineData(Moonlight)]
    public void Back_with_the_home_policy_is_the_same_sequence_as_the_home_key(string appId)
    {
        var config = WithBack(moonlightBack: "home");
        var home = On(appId, config).Handle(Press(ActionKind.Home));

        var back = On(appId, config).Handle(Press());

        Assert.Equal(home.Commands.Select(command => command.GetType()), back.Commands.Select(command => command.GetType()));
        Assert.Equal(home.Actions.Select(action => action.Kind), back.Actions.Select(action => action.Kind));
        Assert.Equal(StateOf(home.Snapshot!, appId), StateOf(back.Snapshot!, appId));
        Assert.Equal(new BackApplied(appId, BackAction.Home, null), back.BackApplied);
    }

    [Fact]
    public void Back_in_moonlight_with_the_default_policy_sends_one_escape_and_changes_nothing_else()
    {
        var orchestrator = On(Moonlight);

        var result = orchestrator.Handle(Press());

        var key = Assert.IsType<SendKey>(Assert.Single(result.Commands));
        Assert.Equal(0x1B, key.Vk);
        Assert.Empty(result.Actions);
        Assert.Null(result.Snapshot);
        Assert.Null(result.BackResolved);
        Assert.Equal(new BackApplied(Moonlight, new BackAction(0x1B), key.CmdId), result.BackApplied);

        var next = Assert.IsType<SendKey>(Assert.Single(orchestrator.Handle(Press()).Commands));
        Assert.Equal(0x1B, next.Vk);
        Assert.True(next.CmdId > key.CmdId);

        var arrow = orchestrator.Handle(Press(ActionKind.Right));
        Assert.Empty(arrow.Actions);
        Assert.DoesNotContain(arrow.Commands, command => command is SendKey);
    }

    [Fact]
    public void Back_in_moonlight_with_the_home_policy_runs_the_home_sequence()
    {
        var orchestrator = On(Moonlight, WithBack(moonlightBack: "home"), hwnd: 0x88);

        var result = orchestrator.Handle(Press());

        AssertHomeSequence(result, Moonlight, 0x88);
        Assert.Equal(new BackApplied(Moonlight, BackAction.Home, null), result.BackApplied);
    }

    [Fact]
    public void Back_in_native_with_a_key_policy_sends_that_key_and_changes_nothing_else()
    {
        var orchestrator = On(Plex, WithBack(nativeBack: "key:Backspace"));

        var result = orchestrator.Handle(Press());

        var key = Assert.IsType<SendKey>(Assert.Single(result.Commands));
        Assert.Equal(0x08, key.Vk);
        Assert.Null(result.Snapshot);
        Assert.Empty(result.Actions);
        Assert.Equal(new BackApplied(Plex, new BackAction(0x08), key.CmdId), result.BackApplied);
    }

    [Theory]
    [InlineData(Plex, ActionPhase.Long)]
    [InlineData(Plex, ActionPhase.Repeat)]
    [InlineData(Moonlight, ActionPhase.Long)]
    [InlineData(Moonlight, ActionPhase.Repeat)]
    public void Other_phases_of_back_do_nothing(string appId, ActionPhase phase)
    {
        var result = On(appId).Handle(Press(phase: phase));

        Assert.Empty(result.Commands);
        Assert.Empty(result.Actions);
        Assert.Null(result.Snapshot);
        Assert.Null(result.BackApplied);
    }

    [Theory]
    [InlineData(Plex)]
    [InlineData(Moonlight)]
    public void Back_while_the_app_is_starting_sends_nothing(string appId)
    {
        var (orchestrator, _) = StartedWith(WithBack());
        orchestrator.Handle(new LaunchApp(appId));

        var result = orchestrator.Handle(Press());

        Assert.Empty(result.Commands);
        Assert.Null(result.BackApplied);
    }

    [Theory]
    [InlineData(Plex)]
    [InlineData(Moonlight)]
    public void Back_while_the_app_is_stopping_sends_nothing(string appId)
    {
        var (orchestrator, _) = StartedWith(WithBack());
        Background(orchestrator, appId);
        var close = orchestrator.Handle(new CloseApp(appId));
        Assert.Single(close.Commands.OfType<StopApp>());
        Assert.Equal(AppLifecycleState.Stopping, StateOf(Assert.IsType<ShellSnapshot>(close.Snapshot), appId));

        var back = Press();
        var result = orchestrator.Handle(back);

        Assert.Empty(result.Commands);
        Assert.Equal([back], result.Actions);
        Assert.Null(result.BackApplied);
    }

    [Theory]
    [InlineData(Plex)]
    [InlineData(Moonlight)]
    public void Back_with_the_app_in_background_sends_no_key(string appId)
    {
        var (orchestrator, _) = StartedWith(WithBack());
        Background(orchestrator, appId);

        var back = Press();
        var result = orchestrator.Handle(back);

        Assert.Empty(result.Commands);
        Assert.Equal([back], result.Actions);
        Assert.Null(result.BackApplied);
    }

    [Theory]
    [InlineData(Plex, ActionSource.Keyboard)]
    [InlineData(Plex, ActionSource.Gamepad)]
    [InlineData(Moonlight, ActionSource.Keyboard)]
    public void The_home_action_of_a_back_exit_keeps_the_source_and_timestamp_of_the_press(string appId, ActionSource source)
    {
        var orchestrator = On(appId, WithBack(moonlightBack: "home"));
        var back = new Action(ActionKind.Back, ActionPhase.Press, source, 1234);

        var result = orchestrator.Handle(back);

        Assert.Equal(back with { Kind = ActionKind.Home, FromAppId = appId }, Assert.Single(result.Actions));
    }

    [Fact]
    public void After_the_home_policy_exit_arrows_go_to_the_shell()
    {
        var orchestrator = On(Plex);
        orchestrator.Handle(Press());
        var right = Press(ActionKind.Right);

        Assert.Equal([right], orchestrator.Handle(right).Actions);
    }

    [Fact]
    public void Back_with_the_keyboard_open_over_native_goes_to_the_keyboard_only()
    {
        var orchestrator = On(Plex);
        Assert.Equal(OskTraceKind.Opened, orchestrator.Handle(Press(ActionKind.Keyboard)).Osk!.Kind);

        var result = orchestrator.Handle(Press());

        Assert.IsType<SendOskAction>(Assert.Single(result.Commands));
        Assert.Null(result.BackApplied);
    }

    [Theory]
    [InlineData(Plex)]
    [InlineData(Moonlight)]
    public void Home_from_the_gamepad_runs_the_home_sequence_in_moonlight_and_native(string appId)
    {
        var orchestrator = On(appId, hwnd: 0x99);

        var result = orchestrator.Handle(Press(ActionKind.Home, source: ActionSource.Gamepad));

        AssertHomeSequence(result, appId, 0x99, ActionSource.Gamepad);
        Assert.Null(result.BackApplied);
    }
}
