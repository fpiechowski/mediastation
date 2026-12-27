using MediaStation.App.Hosts;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using Microsoft.Extensions.Time.Testing;
using ActionMessage = MediaStation.Core.Contracts.Action;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 1.4 (E01-REQ-15): the Orchestrator on the config error screen: control with the base map, and no app at all.</summary>
public class OrchestratorConfigErrorTests
{
    private static readonly ConfigError[] Errors = [new("apps.json", null, "nieczytelny JSON")];

    private static CoreOrchestrator Create() => HostSelection.CreateOrchestrator(
        BuiltInConfig.ErrorScreen, new FakeTimeProvider(OrchestratorTestSupport.T0), foregroundLookup: null, configErrors: Errors);

    [Fact]
    public void The_start_gives_only_the_routing_and_the_error_screen()
    {
        var result = Create().Handle(new OrchestratorStarted());

        var routing = Assert.IsType<SetInputRouting>(Assert.Single(result.Commands));
        Assert.Equal(InputMode.Shell, routing.Mode);
        AssertErrorScreen(result.Snapshot!);
    }

    [Fact]
    public void Each_key_of_the_base_map_gives_an_action_that_reaches_the_shell_and_no_app_command()
    {
        var orchestrator = Create();
        orchestrator.Handle(new OrchestratorStarted());

        // Keyboard is last: it opens the on-screen keyboard, which then takes the actions.
        foreach (var (virtualKey, kind) in BaseInputMap.Keys.OrderBy(k => k.Value == ActionKind.Keyboard))
        {
            var action = Press(virtualKey);
            Assert.Equal(kind, action.Kind);

            var result = orchestrator.Handle(action);

            AssertNoAppCommand(result.Commands);
            if (result.Snapshot is { } snapshot)
            {
                AssertErrorScreen(snapshot);
            }

            if (kind != ActionKind.Keyboard)
            {
                Assert.Equal([action], result.Actions);
            }
        }
    }

    [Fact]
    public void Home_brings_the_shell_to_the_front()
    {
        var orchestrator = Create();
        orchestrator.Handle(new OrchestratorStarted());

        var result = orchestrator.Handle(Press(0x24));

        Assert.IsType<ShowShell>(Assert.Single(result.Commands));
        AssertErrorScreen(result.Snapshot!);
    }

    [Fact]
    public void A_launch_a_wake_and_a_gamepad_home_start_probe_and_stop_nothing()
    {
        var orchestrator = Create();
        orchestrator.Handle(new OrchestratorStarted());
        var home = new InputPolicy(BuiltInConfig.ErrorScreen.Input, new FakeTimeProvider(), new InputRoutingState())
            .OnGamepad(new GamepadSnapshot(1000, [GamepadButton.Back, GamepadButton.Start]));

        foreach (var message in new IOrchestratorMessage[]
        {
            new LaunchApp("netflix"),
            new RestartApp("netflix"),
            new CloseApp("moonlight-app"),
            new SystemResumed("test"),
            Assert.Single(home.Actions),
        })
        {
            var result = orchestrator.Handle(message);

            AssertNoAppCommand(result.Commands);
            if (result.Snapshot is { } snapshot)
            {
                AssertErrorScreen(snapshot);
            }
        }
    }

    /// <summary>One press and release of <paramref name="virtualKey"/> through the input policy with the input of the error screen.</summary>
    private static ActionMessage Press(int virtualKey)
    {
        var policy = new InputPolicy(BuiltInConfig.ErrorScreen.Input, new FakeTimeProvider(), new InputRoutingState());
        var down = policy.OnKey(new KeyStroke(virtualKey, KeyTransition.Down, Injected: false, TimeMs: 1000));
        var up = policy.OnKey(new KeyStroke(virtualKey, KeyTransition.Up, Injected: false, TimeMs: 1010));
        return Assert.Single(down.Actions.Concat(up.Actions));
    }

    private static void AssertErrorScreen(ShellSnapshot snapshot)
    {
        Assert.Equal(ShellScreen.ConfigError, snapshot.Screen);
        Assert.Equal(Errors, snapshot.ConfigErrors);
        Assert.Empty(snapshot.Apps);
    }

    private static void AssertNoAppCommand(IReadOnlyList<Command> commands) => Assert.DoesNotContain(
        commands,
        command => command is StartApp or StopApp or ProbeExisting or RenewSession or SendPageAction or SendPageBack or SendPagePause or SendPageOsk
            or AudioCommand or UpdateCommand or ApplyPreferenceChange or RepairConfig or RequestRestart);
}
