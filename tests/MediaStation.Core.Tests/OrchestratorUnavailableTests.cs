using MediaStation.App.Hosts;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>An app type with no host ends in <c>Unavailable</c> with no commands and no failure (AD-10, ticket 8.17).</summary>
public class OrchestratorUnavailableTests
{
    private static (CoreOrchestrator Orchestrator, ShellSnapshot Started) StartedWithHostSet(string? harnessValue = null) =>
        StartedWithHosts(WebMoonlightAndNative(), HostSelection.HostedTypes(harnessValue));

    [Fact]
    public void Launch_of_a_type_without_a_host_ends_in_unavailable_with_no_commands()
    {
        const string appId = "moonlight-pc";
        var (orchestrator, started) = StartedWithHostSet();

        var result = orchestrator.Handle(new LaunchApp(appId));

        Assert.Empty(result.Commands);
        Assert.Null(result.IgnoredIntent);
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(started.Rev + 1, snapshot.Rev);
        Assert.Equal(AppLifecycleState.Unavailable, StateOf(snapshot, appId));
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(snapshot, "netflix"));
    }

    [Theory]
    [InlineData("foreground")]
    [InlineData("starting")]
    public void Launch_of_a_type_without_a_host_ignores_another_active_app(string other)
    {
        var (orchestrator, _) = StartedWithHostSet();
        var last = other == "foreground"
            ? Foreground(orchestrator, "netflix")
            : Assert.IsType<ShellSnapshot>(orchestrator.Handle(new LaunchApp("netflix")).Snapshot);

        var result = orchestrator.Handle(new LaunchApp("moonlight-pc"));

        Assert.Empty(result.Commands);
        Assert.Null(result.IgnoredIntent);
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(AppLifecycleState.Unavailable, StateOf(snapshot, "moonlight-pc"));
        Assert.Equal(StateOf(last, "netflix"), StateOf(snapshot, "netflix"));
    }

    [Fact]
    public void Close_in_unavailable_returns_to_not_running_with_no_commands()
    {
        const string appId = "moonlight-pc";
        var (orchestrator, _) = StartedWithHostSet();
        var unavailable = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new LaunchApp(appId)).Snapshot);

        var result = orchestrator.Handle(new CloseApp(appId));

        Assert.Empty(result.Commands);
        Assert.Null(result.IgnoredIntent);
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(unavailable.Rev + 1, snapshot.Rev);
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(snapshot, appId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Restart_or_second_launch_in_unavailable_changes_nothing(bool restart)
    {
        var (orchestrator, _) = StartedWithHostSet();
        var unavailable = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new LaunchApp("moonlight-pc")).Snapshot);

        var result = orchestrator.Handle(restart ? new RestartApp("moonlight-pc") : new LaunchApp("moonlight-pc"));

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
        Assert.Null(result.IgnoredIntent);
        var next = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);
        Assert.Equal(unavailable.Rev + 1, next.Rev);
        Assert.Equal(AppLifecycleState.Unavailable, StateOf(next, "moonlight-pc"));
    }

    [Fact]
    public void Host_facts_in_unavailable_change_nothing()
    {
        var (orchestrator, _) = StartedWithHostSet();
        var unavailable = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new LaunchApp("moonlight-pc")).Snapshot);

        IOrchestratorMessage[] facts =
        [
            new AppWindowAttached("moonlight-pc", 0x1A2B, 100),
            new ProcessExited("moonlight-pc"),
            new CdpLost("moonlight-pc"),
            new CommandFailed(99, ErrorCode.Unexpected),
            new TimerElapsed(99),
        ];
        foreach (var fact in facts)
        {
            var result = orchestrator.Handle(fact);

            Assert.Empty(result.Commands);
            Assert.Null(result.Snapshot);
            Assert.Null(result.IgnoredIntent);
        }

        var next = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);
        Assert.Equal(unavailable.Rev + 1, next.Rev);
        Assert.Equal(AppLifecycleState.Unavailable, StateOf(next, "moonlight-pc"));
    }

    [Fact]
    public void Launch_of_moonlight_with_the_harness_starts_normally()
    {
        var (orchestrator, _) = StartedWithHostSet("1");

        var result = orchestrator.Handle(new LaunchApp("moonlight-pc"));

        Assert.Contains(result.Commands, command => command is StartApp);
        Assert.Contains(result.Commands, command => command is ScheduleTimer);
        Assert.Equal(AppLifecycleState.Starting, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), "moonlight-pc"));
    }

    /// <summary>Ticket 10.1: native has a host without the harness, so its tile starts instead of ending in <c>Unavailable</c>.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    public void Launch_of_a_native_app_sends_start_app_and_enters_starting(string? harnessValue)
    {
        var (orchestrator, _) = StartedWithHostSet(harnessValue);

        var result = orchestrator.Handle(new LaunchApp("plex"));

        Assert.Contains(result.Commands, command => command is StartApp { AppId: "plex" });
        Assert.Equal(AppLifecycleState.Starting, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), "plex"));
    }

    [Fact]
    public void Launch_of_web_starts_normally_without_the_harness()
    {
        var (orchestrator, _) = StartedWithHostSet();

        var result = orchestrator.Handle(new LaunchApp("netflix"));

        Assert.Contains(result.Commands, command => command is StartApp);
        Assert.Equal(AppLifecycleState.Starting, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), "netflix"));
    }

    [Fact]
    public void Orchestrator_without_a_hosted_set_treats_every_type_as_hosted()
    {
        var (orchestrator, _) = StartedWith(WebMoonlightAndNative());

        var result = orchestrator.Handle(new LaunchApp("moonlight-pc"));

        Assert.Contains(result.Commands, command => command is StartApp);
        Assert.Equal(AppLifecycleState.Starting, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), "moonlight-pc"));
    }
}
