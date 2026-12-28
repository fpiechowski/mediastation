using MediaStation.App.Hosts;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using ActionMessage = MediaStation.Core.Contracts.Action;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 4.4 (E04-REQ-15..17, E04-REQ-21): the choice on the config error screen, the 3 s before the restart and the silence after the choice.</summary>
public class OrchestratorConfigRecoveryTests
{
    private const string Folder = "C:/Users/ola/AppData/Local/MediaStation/config";

    private static readonly ConfigError[] Errors = [new("apps.json", null, "nieczytelny JSON")];

    private readonly FakeTimeProvider _time = new(OrchestratorTestSupport.T0);

    private (CoreOrchestrator Orchestrator, ShellSnapshot Started) Start(
        ConfigRecoveryAction first = ConfigRecoveryAction.Restore, string? blocked = null)
    {
        var orchestrator = HostSelection.CreateOrchestrator(
            BuiltInConfig.ErrorScreen,
            _time,
            foregroundLookup: null,
            configErrors: Errors,
            configRecovery: new ConfigRecoveryContext(SettingsLanguage.En, Folder, first, blocked));
        return (orchestrator, orchestrator.Handle(new OrchestratorStarted()).Snapshot!);
    }

    [Theory]
    [InlineData(ConfigRecoveryAction.Restore)]
    [InlineData(ConfigRecoveryAction.StartOver)]
    public void The_first_button_starts_the_repair_and_the_3_s_and_the_snapshot_says_restarting(ConfigRecoveryAction first)
    {
        var (orchestrator, started) = Start(first);
        Assert.Equal(new ConfigRecoverySnapshot(SettingsLanguage.En, Folder, first, false), started.ConfigRecovery);

        var result = orchestrator.Handle(new ConfigRecovery(first));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(first, Assert.IsType<RepairConfig>(command).Action),
            command =>
            {
                var timer = Assert.IsType<ScheduleTimer>(command);
                Assert.Equal(
                    (ConfigRecoveryPolicy.TimerId, ConfigRecoveryPolicy.TimerOwner, OrchestratorTestSupport.T0.AddSeconds(3)),
                    (timer.TimerId, timer.Owner, timer.Due));
            });
        Assert.Equal(new ConfigRecoverySnapshot(SettingsLanguage.En, Folder, first, true), result.Snapshot!.ConfigRecovery);
        Assert.Equal(Errors, result.Snapshot.ConfigErrors);
    }

    [Fact]
    public void Retry_only_starts_the_3_s_and_then_the_restart()
    {
        var (orchestrator, _) = Start();

        var result = orchestrator.Handle(new ConfigRecovery(ConfigRecoveryAction.Retry));

        Assert.IsType<ScheduleTimer>(Assert.Single(result.Commands));
        Assert.True(result.Snapshot!.ConfigRecovery!.Restarting);
        Assert.IsType<RequestRestart>(Assert.Single(Elapse(orchestrator).Commands));
        Assert.Empty(Elapse(orchestrator).Commands);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_repair_that_ends_before_the_3_s_waits_for_them(bool failed)
    {
        var (orchestrator, _) = Start();
        var repair = Choose(orchestrator);

        Assert.Empty(orchestrator.Handle(End(repair, failed)).Commands);

        Assert.IsType<RequestRestart>(Assert.Single(Elapse(orchestrator).Commands));
        Assert.Empty(orchestrator.Handle(End(repair, failed)).Commands);
        Assert.Empty(Elapse(orchestrator).Commands);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_repair_that_ends_after_the_3_s_gives_the_restart_when_it_ends(bool failed)
    {
        var (orchestrator, _) = Start();
        var repair = Choose(orchestrator);

        Assert.Empty(Elapse(orchestrator).Commands);

        Assert.IsType<RequestRestart>(Assert.Single(orchestrator.Handle(End(repair, failed)).Commands));
        Assert.Empty(orchestrator.Handle(End(repair, failed)).Commands);
    }

    [Fact]
    public void After_the_first_choice_no_action_and_no_intent_is_read()
    {
        var (orchestrator, _) = Start();
        Choose(orchestrator);

        foreach (var kind in Enum.GetValues<ActionKind>())
        {
            foreach (var phase in Enum.GetValues<ActionPhase>())
            {
                var result = orchestrator.Handle(new ActionMessage(kind, phase, ActionSource.Keyboard, 100));
                Assert.Empty(result.Commands);
                Assert.Empty(result.Actions);
                Assert.Null(result.Snapshot);
            }
        }

        foreach (var intent in new Intent[]
        {
            new ConfigRecovery(ConfigRecoveryAction.Restore),
            new ConfigRecovery(ConfigRecoveryAction.Retry),
            new LaunchApp("netflix"),
        })
        {
            var result = orchestrator.Handle(intent);
            Assert.Empty(result.Commands);
            Assert.Null(result.Snapshot);
            Assert.Equal(new IgnoredIntent(intent.GetType().Name, "-", "restarting"), result.IgnoredIntent);
        }
    }

    [Theory]
    [InlineData(ConfigRecoveryAction.Restore, ConfigRecoveryAction.StartOver)]
    [InlineData(ConfigRecoveryAction.StartOver, ConfigRecoveryAction.Restore)]
    public void The_action_that_the_screen_does_not_show_does_nothing(ConfigRecoveryAction first, ConfigRecoveryAction other)
    {
        var (orchestrator, _) = Start(first);

        AssertRefused(orchestrator.Handle(new ConfigRecovery(other)), "notOffered");
        Assert.NotEmpty(orchestrator.Handle(new ConfigRecovery(first)).Commands);
    }

    [Theory]
    [InlineData("probation")]
    [InlineData("probationUnreadable")]
    public void On_probation_every_action_does_nothing_and_the_screen_stays(string reason)
    {
        var (orchestrator, _) = Start(blocked: reason);

        AssertRefused(orchestrator.Handle(new ConfigRecovery(ConfigRecoveryAction.Restore)), reason);
        AssertRefused(orchestrator.Handle(new ConfigRecovery(ConfigRecoveryAction.Retry)), reason);
        AssertRefused(orchestrator.Handle(new ConfigRecovery(ConfigRecoveryAction.StartOver)), "notOffered");
        Assert.Empty(Elapse(orchestrator).Commands);
        var press = new ActionMessage(ActionKind.Right, ActionPhase.Press, ActionSource.Keyboard, 100);
        Assert.Equal([press], orchestrator.Handle(press).Actions);
    }

    [Fact]
    public void On_the_home_screen_the_action_does_nothing_and_the_snapshot_has_no_recovery_part()
    {
        var (orchestrator, started) = OrchestratorTestSupport.StartedWith(OrchestratorTestSupport.TwoApps());

        Assert.Null(started.ConfigRecovery);
        AssertRefused(orchestrator.Handle(new ConfigRecovery(ConfigRecoveryAction.Retry)), "noConfigError");
    }

    [Fact]
    public void The_on_screen_keyboard_goes_in_the_same_step_as_the_choice()
    {
        var (orchestrator, _) = Start();
        var opened = orchestrator.Handle(new ActionMessage(ActionKind.Keyboard, ActionPhase.Press, ActionSource.Keyboard, 100));
        Assert.True(opened.Snapshot!.ShellOsk);

        var result = orchestrator.Handle(new ConfigRecovery(ConfigRecoveryAction.Restore));

        Assert.IsType<HideOsk>(result.Commands[0]);
        Assert.Contains(result.Commands, command => command is SetInputRouting { Mode: InputMode.Shell });
        Assert.Contains(result.Commands, command => command is RepairConfig);
        Assert.False(result.Snapshot!.ShellOsk);
        Assert.True(result.Snapshot.ConfigRecovery!.Restarting);
        Assert.Equal(OskTraceKind.Closed, result.Osk!.Kind);
    }

    private static long Choose(CoreOrchestrator orchestrator) =>
        orchestrator.Handle(new ConfigRecovery(ConfigRecoveryAction.Restore)).Commands.OfType<RepairConfig>().Single().CmdId;

    private static OrchestratorResult Elapse(CoreOrchestrator orchestrator) => orchestrator.Handle(new TimerElapsed(ConfigRecoveryPolicy.TimerId));

    private static IOrchestratorMessage End(long cmdId, bool failed) =>
        failed ? new CommandFailed(cmdId, ErrorCode.ConfigRepairFailed) : new CommandCompleted(cmdId);

    private static void AssertRefused(OrchestratorResult result, string reason)
    {
        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
        Assert.Equal(new IgnoredIntent(nameof(ConfigRecovery), "-", reason), result.IgnoredIntent);
    }
}
