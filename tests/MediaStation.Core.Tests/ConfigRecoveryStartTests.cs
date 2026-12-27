using System.Collections.Concurrent;
using System.Text;
using MediaStation.App.Config;
using MediaStation.App.Hosts;
using MediaStation.App.Orchestrator;
using MediaStation.App.Platform.Input;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Orchestrator;
using MediaStation.Core.Ports;
using MediaStation.Core.Supervise;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 4.4 (E04-REQ-13..16, E04-REQ-20, E04-REQ-21): what a start with config errors reads for the error screen, and the whole way of a choice through
/// the real Orchestrator, <see cref="ConfigRecoveryExecutor"/> and <see cref="ConfigLoader"/> on a temporary data root.
/// </summary>
public sealed class ConfigRecoveryStartTests : IDisposable
{
    private const string Version = "1.2.3";

    private readonly ConfigHome _home = new();
    private readonly FakeTimeProvider _time = new(OrchestratorTestSupport.T0);
    private readonly RecordingLog _log = new();
    private readonly BlockingCollection<IOrchestratorMessage> _answers = [];
    private readonly List<int> _exits = [];

    public void Dispose()
    {
        _home.Dispose();
        _answers.Dispose();
    }

    private ConfigRecoveryExecutor Executor(ConfigRecoveryStart start) =>
        new(new ConfigRepair(_home.Config, _time), start.Plan, start.Copies, _answers.Add, _exits.Add, _log);

    private IOrchestratorMessage Answer()
    {
        Assert.True(_answers.TryTake(out var answer, 30_000, TestContext.Current.CancellationToken));
        return answer;
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "apps": 5 }""")]
    public void A_copy_that_the_start_would_not_accept_counts_as_no_copy(string copy)
    {
        _home.Break("apps.json");
        File.WriteAllText(_home.CopyPath("apps.json"), copy);

        var start = _home.Recovery();

        Assert.Empty(start.Copies);
        Assert.Equal([new ConfigRepairStep("apps.json", ConfigRepairKind.SetAside)], start.Plan.Restore);
    }

    [Fact]
    public void A_copy_that_cannot_be_read_counts_as_no_copy_and_does_not_stop_the_start()
    {
        _home.Break("apps.json");
        using var held = new FileStream(_home.CopyPath("apps.json"), FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Empty(_home.Recovery().Copies);
    }

    [Fact]
    public void A_bad_copy_of_preferences_gives_start_over()
    {
        _home.Break("preferences.json");
        File.WriteAllText(_home.CopyPath("preferences.json"), """{ "schemaVersion": 1 """);

        Assert.Equal(ConfigRecoveryAction.StartOver, _home.Recovery().Context.FirstAction);
    }

    [Fact]
    public void Only_the_copies_of_the_broken_files_are_read_and_they_are_the_bytes_of_last_good()
    {
        _home.Break("apps.json");

        var start = _home.Recovery();

        Assert.Equal(["apps.json"], start.Copies.Keys);
        Assert.Equal(File.ReadAllBytes(_home.CopyPath("apps.json")), start.Copies["apps.json"]);
        Assert.Equal(ConfigRecoveryAction.Restore, start.Context.FirstAction);
        Assert.Equal(_home.Config, start.Context.Folder);
        Assert.DoesNotContain(_home.Root, start.Context.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("en", "pl-PL", SettingsLanguage.En)]
    [InlineData("pl", "en-US", SettingsLanguage.Pl)]
    [InlineData("auto", "pl-PL", SettingsLanguage.Pl)]
    [InlineData("auto", "en-US", SettingsLanguage.En)]
    public void The_language_is_the_choice_of_a_readable_preferences_file(string choice, string windows, SettingsLanguage expected)
    {
        File.WriteAllText(_home.Path("preferences.json"), ConfigHome.Preferences.Replace("\"en\"", $"\"{choice}\"", StringComparison.Ordinal));
        _home.Break("apps.json");

        Assert.Equal(expected, _home.Recovery(windowsLanguage: windows).Context.Language);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Without_a_readable_preferences_file_the_language_is_the_one_of_windows(bool broken)
    {
        if (broken)
        {
            _home.Break("preferences.json");
        }
        else
        {
            File.Delete(_home.Path("preferences.json"));
            _home.Break("apps.json");
        }

        Assert.Equal(SettingsLanguage.En, _home.Recovery(windowsLanguage: "en-US").Context.Language);
        Assert.Equal(SettingsLanguage.Pl, _home.Recovery(windowsLanguage: "pl-PL").Context.Language);
    }

    [Theory]
    [InlineData(Version, "1.2.3", "probation")]
    [InlineData(Version, "not json", "probationUnreadable")]
    [InlineData(Version, "1.2.4", null)]
    [InlineData(Version, null, null)]
    public void The_probation_of_the_installed_version_closes_the_actions(string installed, string? probation, string? expected)
    {
        _home.Break("apps.json");
        var text = probation is null or "not json" ? probation : ProbationFile.Serialize(new ProbationRecord(probation, "1.2.2", 0));

        Assert.Equal(expected, _home.Recovery(installed, () => text).Context.BlockedReason);
    }

    [Fact]
    public void Without_an_installation_nobody_reads_the_probation_file()
    {
        _home.Break("apps.json");
        var reads = 0;

        var start = _home.Recovery(installedVersion: null, probation: () =>
        {
            reads++;
            return null;
        });

        Assert.Null(start.Context.BlockedReason);
        Assert.Equal(0, reads);
    }

    [Fact]
    public void The_first_snapshot_and_every_next_one_have_the_same_language_and_folder()
    {
        _home.Break("apps.json");
        var load = _home.Load();
        var start = _home.Recovery();

        var first = ShellSnapshotFactory.FromConfig(load.Result, rev: 0, start.Context.Snapshot(restarting: false));
        var next = Orchestrator(load, start).Handle(new OrchestratorStarted()).Snapshot!;

        Assert.Equal(new ConfigRecoverySnapshot(SettingsLanguage.En, _home.Config, ConfigRecoveryAction.Restore, false), first.ConfigRecovery);
        Assert.Equal(first.ConfigRecovery, next.ConfigRecovery);
    }

    // The "Verify" line of the ticket.
    [Fact]
    public void Restore_of_a_broken_apps_file_ends_with_exit_code_19_and_the_next_start_has_no_errors()
    {
        _home.Break("apps.json");
        var broken = File.ReadAllBytes(_home.Path("apps.json"));

        Choose(ConfigRecoveryAction.Restore);

        Assert.Equal([(int)ExitCode.RestartRequested], _exits);
        Assert.Equal(19, _exits[0]);
        Assert.Empty(_home.Load().Result.Errors);
        Assert.Equal(broken, File.ReadAllBytes(Assert.Single(Directory.GetFiles(_home.Config, "apps.json.broken-*"))));
        Assert.Contains("configRepaired", _log.Messages());
        Assert.Contains("configRestartRequested", _log.Messages());
    }

    /// <summary>The same way with the parts of the composition root: the real loop, router and timer, so each command and each answer finds its way.</summary>
    [Fact]
    public void Restore_goes_through_the_real_loop_router_and_timer_and_ends_with_exit_code_19_once()
    {
        _home.Break("apps.json");
        var load = _home.Load();
        var start = _home.Recovery();
        var exits = new ConcurrentQueue<int>();
        var published = new ConcurrentQueue<ShellSnapshot>();
        OrchestratorLoop? loop = null;
        using var timers = new TimerScheduler(_time, message => loop!.Post(message));
        var router = new CommandRouter(
            new Dictionary<AppType, IAppHostPort>(),
            new LogWindowManagerPort(_log),
            new SilentAudioRouter(),
            new InputHubRoutingPort(new InputRoutingState(), _log),
            new SilentKeyInjection(),
            timers,
            new LogOskPort(_log),
            _log,
            autostart: new SilentAutostartPort(),
            configRecovery: new ConfigRecoveryExecutor(new ConfigRepair(_home.Config, _time), start.Plan, start.Copies, message => loop!.Post(message), exits.Enqueue, _log));
        using var running = loop = new OrchestratorLoop(Orchestrator(load, start), router.Dispatch, published.Enqueue, _ => { }, _log);
        string State() => "log: " + string.Join(", ", _log.Messages());

        loop.Start();
        loop.Post(new ConfigRecovery(ConfigRecoveryAction.Restore));
        TestWait.Until(() => _log.Messages().Contains("configRepaired") && published.Any(snapshot => snapshot.ConfigRecovery is { Restarting: true }), State);
        Assert.Empty(exits);

        TestWait.AdvanceUntil(_time, () => !exits.IsEmpty, ConfigRecoveryPolicy.RestartDelay + TimeSpan.FromSeconds(2), State);

        Assert.True(_time.GetUtcNow() - OrchestratorTestSupport.T0 >= ConfigRecoveryPolicy.RestartDelay);
        Assert.Equal([19], exits);
        Assert.Empty(_home.Load().Result.Errors);
    }

    [Fact]
    public void Start_over_gives_a_new_installation_and_leaves_profiles_and_data()
    {
        _home.Break("preferences.json");
        _home.DeleteCopy("preferences.json");
        var kept = Kept();

        Choose(ConfigRecoveryAction.StartOver);

        Assert.Equal([19], _exits);
        var load = _home.Load();
        Assert.Empty(load.Result.Errors);
        Assert.True(load.Result.Config!.AppsBuiltIn);
        Assert.Equal(Preferences.NewInstall.UserName, load.Result.Config.Preferences.UserName);
        Assert.Equal(Preferences.NewInstall.Wizard, load.Result.Config.Preferences.Wizard);
        Assert.Equal(kept, Kept());
    }

    [Fact]
    public void Retry_changes_nothing_and_ends_with_exit_code_19()
    {
        _home.Break("apps.json");
        var before = _home.Files();

        Choose(ConfigRecoveryAction.Retry);

        Assert.Equal([19], _exits);
        Assert.Equal(before, _home.Files());
        Assert.Empty(_answers);
    }

    [Theory]
    [InlineData(ConfigRecoveryAction.Restore)]
    [InlineData(ConfigRecoveryAction.Retry)]
    [InlineData(ConfigRecoveryAction.StartOver)]
    public void On_probation_no_action_changes_the_config_or_ends_the_process(ConfigRecoveryAction action)
    {
        _home.Break("apps.json");
        var before = _home.Files();
        var load = _home.Load();
        var start = _home.Recovery(Version, () => ProbationFile.Serialize(new ProbationRecord(Version, "1.2.2", 0)));
        var orchestrator = Orchestrator(load, start);
        orchestrator.Handle(new OrchestratorStarted());

        var result = orchestrator.Handle(new ConfigRecovery(action));

        Assert.Empty(result.Commands);
        Assert.Equal(before, _home.Files());
    }

    [Fact]
    public void A_failed_repair_answers_with_config_repair_failed_and_logs_the_file_and_the_step_without_a_path()
    {
        _home.Break("apps.json");
        var start = _home.Recovery();
        File.WriteAllText(_home.Path("apps.json.broken-" + _time.GetLocalNow().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture)), "older");

        Executor(start).Repair(new RepairConfig(7, ConfigRecoveryAction.Restore));

        Assert.Equal(new CommandFailed(7, ErrorCode.ConfigRepairFailed), Answer());
        var entry = Assert.Single(_log.Entries);
        Assert.Equal(("configRepairFailed", LogLevel.Error), (entry.Msg, entry.Level));
        Assert.Equal((7L, ConfigRecoveryAction.Restore, "apps.json", "nameBroken", "IOException"),
            ((long)entry.Data!["cmdId"]!, (ConfigRecoveryAction)entry.Data["action"]!, (string)entry.Data["file"]!, (string)entry.Data["step"]!, (string)entry.Data["reason"]!));
        Assert.DoesNotContain(entry.Data.Values, value => value?.ToString()?.Contains(_home.Root, StringComparison.OrdinalIgnoreCase) == true);
        Assert.Empty(_exits);
    }

    // The loop of the app, by hand: the repair goes to the executor, the timer elapses after 3 s of the fake clock, the restart ends the process.
    private void Choose(ConfigRecoveryAction action)
    {
        var load = _home.Load();
        var start = _home.Recovery();
        var executor = Executor(start);
        var orchestrator = Orchestrator(load, start);
        orchestrator.Handle(new OrchestratorStarted());

        var chosen = orchestrator.Handle(new ConfigRecovery(action));
        Run(chosen.Commands);
        var timer = chosen.Commands.OfType<ScheduleTimer>().Single();
        _time.Advance(timer.Due - _time.GetUtcNow());
        var elapsed = orchestrator.Handle(new TimerElapsed(timer.TimerId));
        Run(elapsed.Commands);
        if (chosen.Commands.OfType<RepairConfig>().Any())
        {
            Run(orchestrator.Handle(Answer()).Commands);
        }

        void Run(IReadOnlyList<Command> commands)
        {
            foreach (var command in commands)
            {
                switch (command)
                {
                    case RepairConfig repair:
                        executor.Repair(repair);
                        break;
                    case RequestRestart restart:
                        executor.Restart(restart);
                        break;
                }
            }
        }
    }

    private MediaStation.Core.Orchestrator.Orchestrator Orchestrator(ConfigLoad load, ConfigRecoveryStart start) => HostSelection.CreateOrchestrator(
        load.Result.Config ?? BuiltInConfig.ErrorScreen,
        _time,
        foregroundLookup: null,
        configErrors: load.Result.Errors,
        configRecovery: start.Context);

    private sealed class SilentAudioRouter : IAudioRouterPort
    {
        public void Execute(AudioCommand command)
        {
        }
    }

    private sealed class SilentKeyInjection : IKeyInjectionPort
    {
        public void Execute(SendKey command)
        {
        }
    }

    private string[] Kept() => new[] { "profiles", "data" }
        .Select(folder => File.ReadAllText(Path.Combine(_home.Root, folder, "kept.txt"), Encoding.UTF8))
        .ToArray();
}
