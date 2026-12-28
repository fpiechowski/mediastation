using MediaStation.App.Hosts;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Learning;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>The learning of the remote in the Orchestrator: the commands, the messages and every way out (AD-28).</summary>
public class OrchestratorLearningTests
{
    private const long ShellHwnd = 0x500;
    // No layer of the map has this key.
    private const int RareKey = 0xB3;

    private static readonly LearnedButton Learned = new(ActionKind.Home, ButtonSource.Key, RareKey);

    private sealed class FakeLookup : IForegroundLookup
    {
        public long ShellHwnd => OrchestratorLearningTests.ShellHwnd;
    }

    private sealed record Rig(CoreOrchestrator Orchestrator, FakeTimeProvider Time)
    {
        public OrchestratorResult Handle(IOrchestratorMessage message) => Orchestrator.Handle(message);

        public OrchestratorResult Start(ActionKind function = ActionKind.Home) => Handle(new StartLearning(function));

        /// <summary>The step of Home answered with a key that no map has: the trial begins.</summary>
        public OrchestratorResult Trial()
        {
            var started = Start();
            return Handle(Button(started.Learning!.LearnId));
        }

        public OrchestratorResult Advance(int seconds)
        {
            Time.Advance(TimeSpan.FromSeconds(seconds));
            return Handle(new TimerElapsed(LearningPolicy.TimerId));
        }
    }

    private static Rig NewRig(params LearnedButton[] learned)
    {
        var time = new FakeTimeProvider(T0);
        var config = TwoApps();
        config = config with { Preferences = config.Preferences with { Learned = learned } };
        var orchestrator = new CoreOrchestrator(config, time, new FakeLookup());
        orchestrator.Handle(new OrchestratorStarted());
        return new Rig(orchestrator, time);
    }

    private static RawButtonObserved Button(
        long learnId, ActionKind? known = null, ButtonPress press = ButtonPress.Short, bool system = false, int code = RareKey) =>
        new(learnId, system || press == ButtonPress.Long ? null : ButtonSource.Key, known, press, system)
        {
            Code = system || press == ButtonPress.Long ? null : code,
        };

    private static Action Press(ActionKind kind, ActionPhase phase = ActionPhase.Press) => new(kind, phase, ActionSource.Remote, 1);

    private static ShellLearning Message(OrchestratorResult result) => Assert.IsType<ShellLearning>(result.Learning);

    private static InputMode? Routed(OrchestratorResult result) => result.Commands.OfType<SetInputRouting>().SingleOrDefault()?.Mode;

    private static IReadOnlyList<LearnedButton>? Map(OrchestratorResult result) => result.Commands.OfType<SetInputMap>().SingleOrDefault()?.Learned;

    private static void AssertEnded(OrchestratorResult result, LearningResult expected)
    {
        var message = Message(result);
        Assert.Equal((LearningStage.None, expected), (message.Stage, message.Result!.Value));
        Assert.Null(message.SecondsLeft);
        Assert.DoesNotContain(result.Commands.OfType<ScheduleTimer>(), timer => timer.TimerId == LearningPolicy.TimerId);
    }

    [Fact]
    public void Start_routes_to_the_learning_and_counts_ten_seconds()
    {
        var rig = NewRig();

        var result = rig.Start();

        var routing = Assert.IsType<SetInputRouting>(result.Commands[0]);
        Assert.Equal((InputMode.Learning, 1L), (routing.Mode, routing.LearnId!.Value));
        var timer = Assert.Single(result.Commands.OfType<ScheduleTimer>());
        Assert.Equal((LearningPolicy.TimerId, T0.AddSeconds(1)), (timer.TimerId, timer.Due));
        var message = Message(result);
        Assert.Equal((LearningStage.Step, 1L, ActionKind.Home, 10), (message.Stage, message.LearnId, message.Function!.Value, message.SecondsLeft!.Value));
        Assert.Null(Map(result));

        var tick = rig.Advance(1);
        Assert.Equal(9, Message(tick).SecondsLeft);
        Assert.Equal(T0.AddSeconds(2), Assert.Single(tick.Commands.OfType<ScheduleTimer>()).Due);
        Assert.True(Message(tick).Rev > message.Rev);
    }

    [Fact]
    public void Start_is_ignored_during_a_learning_outside_the_shell_for_an_unknown_function_and_on_the_config_error_screen()
    {
        var rig = NewRig();
        Assert.Equal("unknownFunction", rig.Start((ActionKind)99).IgnoredIntent?.Reason);
        rig.Start();
        Assert.Equal("learning", rig.Start(ActionKind.Ok).IgnoredIntent?.Reason);

        var inApp = NewRig();
        Foreground(inApp.Orchestrator, "netflix");
        var ignored = inApp.Start();
        Assert.Equal("notOnShell", ignored.IgnoredIntent?.Reason);
        Assert.Empty(ignored.Commands);
        Assert.Null(ignored.Learning);

        var broken = HostSelection.CreateOrchestrator(
            BuiltInConfig.ErrorScreen, new FakeTimeProvider(T0), foregroundLookup: null, configErrors: [new("apps.json", null, "nieczytelny JSON")]);
        broken.Handle(new OrchestratorStarted());
        Assert.Equal("configError", broken.Handle(new StartLearning(ActionKind.Home)).IgnoredIntent?.Reason);
    }

    [Fact]
    public void A_new_button_starts_the_trial_with_the_candidate_in_the_map_before_the_routing()
    {
        var rig = NewRig();

        var result = rig.Trial();

        Assert.IsType<SetInputMap>(result.Commands[0]);
        Assert.Equal([Learned], Map(result));
        Assert.IsType<SetInputRouting>(result.Commands[1]);
        Assert.Equal(InputMode.Shell, Routed(result));
        Assert.Equal((LearningStage.Trial, 20), (Message(result).Stage, Message(result).SecondsLeft!.Value));
        Assert.Equal(new LearningStepTrace(ActionKind.Home, LearningOutcome.Learned), result.LearningStep);
        Assert.Empty(result.Commands.OfType<ApplyPreferenceChange>());
    }

    [Theory]
    [InlineData(ActionKind.Ok, false, LearningNoteKind.OtherFunction, LearningOutcome.OtherFunction)]
    [InlineData(null, true, LearningNoteKind.UsedByWindows, LearningOutcome.UsedByWindows)]
    public void A_button_that_cannot_be_taught_starts_the_step_again_with_a_note(
        ActionKind? known, bool system, LearningNoteKind note, LearningOutcome outcome)
    {
        var rig = NewRig();
        var started = rig.Start();
        rig.Advance(4);

        var result = rig.Handle(Button(started.Learning!.LearnId, known, system: system));

        var message = Message(result);
        Assert.Equal((LearningStage.Step, 10, note), (message.Stage, message.SecondsLeft!.Value, message.Note!.Kind));
        Assert.Equal(known, message.Note.Function);
        Assert.Equal(outcome, result.LearningStep!.Outcome);
        Assert.Null(result.LearningFinished);
        Assert.Null(Map(result));
    }

    [Theory]
    [InlineData(ActionKind.Home, ButtonPress.Short, LearningResult.AlreadyWorks, LearningOutcome.AlreadyWorks)]
    [InlineData(null, ButtonPress.Long, LearningResult.Unchanged, LearningOutcome.Stopped)]
    public void The_same_function_and_the_held_back_end_the_step(ActionKind? known, ButtonPress press, LearningResult expected, LearningOutcome outcome)
    {
        var rig = NewRig();
        var started = rig.Start();

        var result = rig.Handle(Button(started.Learning!.LearnId, known, press));

        AssertEnded(result, expected);
        Assert.Contains(result.Commands.OfType<CancelTimer>(), cancel => cancel.TimerId == LearningPolicy.TimerId);
        Assert.Equal(InputMode.Shell, Routed(result));
        Assert.Equal(outcome, result.LearningStep!.Outcome);
        Assert.Equal(new LearningFinishedTrace(0, false), result.LearningFinished);
    }

    [Fact]
    public void Silence_ends_the_step_after_ten_seconds()
    {
        var rig = NewRig();
        rig.Start();

        var result = rig.Advance(10);

        AssertEnded(result, LearningResult.Unchanged);
        Assert.Equal(InputMode.Shell, Routed(result));
        Assert.Equal(LearningOutcome.Silent, result.LearningStep!.Outcome);
    }

    [Fact]
    public void A_late_button_or_decision_does_nothing()
    {
        var rig = NewRig();
        var started = rig.Start();

        Assert.Null(rig.Handle(Button(started.Learning!.LearnId + 1)).Learning);
        Assert.Null(rig.Handle(new DecideLearning(started.Learning.LearnId, Keep: true)).Learning);
        rig.Handle(Button(started.Learning.LearnId));
        var late = rig.Handle(new DecideLearning(started.Learning.LearnId + 1, Keep: true));

        Assert.Null(late.Learning);
        Assert.Empty(late.Commands);
    }

    [Fact]
    public void Another_window_ends_the_step_and_the_shell_window_does_not()
    {
        var rig = NewRig();
        rig.Start();
        Assert.Null(rig.Handle(new ForegroundChanged(ShellHwnd, 10)).Learning);

        var result = rig.Handle(new ForegroundChanged(0x9999, 5));

        AssertEnded(result, LearningResult.Unchanged);
        Assert.Equal(InputMode.Shell, Routed(result));
        Assert.Equal(LearningOutcome.ForegroundLost, result.LearningStep!.Outcome);
    }

    [Fact]
    public void The_step_takes_every_action_except_the_press_of_home_which_ends_it()
    {
        var rig = NewRig();
        rig.Start();

        foreach (var kind in new[] { ActionKind.Ok, ActionKind.Back, ActionKind.Keyboard, ActionKind.Up })
        {
            var taken = rig.Handle(Press(kind));
            Assert.Empty(taken.Actions);
            Assert.Empty(taken.Commands);
        }

        var home = rig.Handle(Press(ActionKind.Home));

        AssertEnded(home, LearningResult.Unchanged);
        Assert.Equal(InputMode.Shell, Routed(home));
    }

    [Fact]
    public void In_the_trial_back_home_and_keyboard_are_only_confirmed_and_the_arrows_and_ok_reach_the_shell()
    {
        var rig = NewRig();
        rig.Trial();

        foreach (var (kind, phase) in new[]
        {
            (ActionKind.Back, ActionPhase.Press),
            (ActionKind.Home, ActionPhase.Press),
            (ActionKind.Home, ActionPhase.Long),
            (ActionKind.Keyboard, ActionPhase.Press),
        })
        {
            var confirmed = rig.Handle(Press(kind, phase));
            Assert.Equal(new LearningNote(LearningNoteKind.Works, kind), Message(confirmed).Note);
            Assert.Empty(confirmed.Actions);
            Assert.Empty(confirmed.Commands);
        }

        foreach (var kind in new[] { ActionKind.Left, ActionKind.Right, ActionKind.Ok })
        {
            var forwarded = rig.Handle(Press(kind));
            Assert.Equal(kind, Assert.Single(forwarded.Actions).Kind);
        }
    }

    [Fact]
    public void Keep_writes_the_button_and_the_saved_answer_ends_the_trial()
    {
        var rig = NewRig();
        var learnId = rig.Trial().Learning!.LearnId;

        var keep = rig.Handle(new DecideLearning(learnId, Keep: true));

        var write = Assert.IsType<ApplyPreferenceChange>(Assert.Single(keep.Commands, command => command is not CancelTimer));
        Assert.Equal(new LearnButtonPreference { Buttons = [Learned] }, write.Change);
        Assert.Null(rig.Handle(new DecideLearning(learnId, Keep: false)).Learning);

        var saved = rig.Handle(new PreferencesChanged(write.CmdId, TwoApps().Preferences with { Learned = [Learned] }));

        Assert.Equal((LearningStage.None, LearningResult.Saved), (Message(saved).Stage, Message(saved).Result!.Value));
        Assert.Equal(new LearningFinishedTrace(1, true), saved.LearningFinished);
        Assert.Null(Map(saved));
        Assert.True(Assert.Single(saved.Settings!.Remote, button => button.Function == ActionKind.Home).Learned);
    }

    [Fact]
    public void A_failed_write_gives_the_saved_buttons_back()
    {
        var rig = NewRig();
        var learnId = rig.Trial().Learning!.LearnId;
        var write = Assert.Single(rig.Handle(new DecideLearning(learnId, Keep: true)).Commands.OfType<ApplyPreferenceChange>());

        var failed = rig.Handle(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));

        Assert.Equal((LearningStage.None, LearningResult.SaveFailed), (Message(failed).Stage, Message(failed).Result!.Value));
        Assert.Equal([], Map(failed));
        Assert.Equal(new LearningFinishedTrace(1, false), failed.LearningFinished);
    }

    [Theory]
    [InlineData("undo")]
    [InlineData("timeout")]
    [InlineData("foreground")]
    public void Every_way_out_of_the_trial_without_keep_gives_the_saved_buttons_back(string way)
    {
        var rig = NewRig();
        var learnId = rig.Trial().Learning!.LearnId;

        var result = way switch
        {
            "undo" => rig.Handle(new DecideLearning(learnId, Keep: false)),
            "timeout" => rig.Advance(20),
            _ => rig.Handle(new ForegroundChanged(0x9999, 5)),
        };

        AssertEnded(result, LearningResult.Reverted);
        Assert.Equal([], Map(result));
        Assert.Equal(new LearningFinishedTrace(1, false), result.LearningFinished);
        Assert.Empty(result.Commands.OfType<ApplyPreferenceChange>());
    }

    [Fact]
    public void A_step_that_another_handler_takes_the_mode_from_ends()
    {
        var rig = NewRig();
        rig.Handle(new LaunchApp("netflix"));
        rig.Start();

        var attached = rig.Handle(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));

        AssertEnded(attached, LearningResult.Unchanged);
        Assert.Equal(InputMode.App, Routed(attached));
    }

    [Fact]
    public void An_application_in_front_ends_the_trial()
    {
        var rig = NewRig();
        rig.Trial();
        rig.Handle(new LaunchApp("netflix"));

        var attached = rig.Handle(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));

        AssertEnded(attached, LearningResult.Reverted);
        Assert.Equal([], Map(attached));
        Assert.Equal(InputMode.App, Routed(attached));
    }

    [Fact]
    public void The_trial_keeps_the_saved_buttons_of_the_start_in_the_map()
    {
        var saved = new LearnedButton(ActionKind.Ok, ButtonSource.Hid, 0x221);
        var rig = NewRig(saved);

        var trial = rig.Trial();

        Assert.Equal([saved, Learned], Map(trial));
        Assert.Equal([saved], Map(rig.Advance(20)));
    }

    [Fact]
    public void During_the_write_the_result_of_the_write_decides_and_not_the_foreground()
    {
        var rig = NewRig();
        var learnId = rig.Trial().Learning!.LearnId;
        var write = Assert.Single(rig.Handle(new DecideLearning(learnId, Keep: true)).Commands.OfType<ApplyPreferenceChange>());

        var foreign = rig.Handle(new ForegroundChanged(0x9999, 5));
        Assert.Null(foreign.Learning);
        Assert.Null(Map(foreign));
        var saved = rig.Handle(new PreferencesChanged(write.CmdId, TwoApps().Preferences with { Learned = [Learned] }));

        Assert.Equal(LearningResult.Saved, Message(saved).Result);
    }

    [Fact]
    public void During_the_write_home_works_over_an_application_in_front()
    {
        var rig = NewRig();
        var learnId = rig.Trial().Learning!.LearnId;
        var write = Assert.Single(rig.Handle(new DecideLearning(learnId, Keep: true)).Commands.OfType<ApplyPreferenceChange>());
        rig.Handle(new LaunchApp("netflix"));
        rig.Handle(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));

        var home = rig.Handle(Press(ActionKind.Home));

        Assert.Null(home.Learning);
        Assert.Contains(home.Commands, command => command is ShowShell);
        var saved = rig.Handle(new PreferencesChanged(write.CmdId, TwoApps().Preferences with { Learned = [Learned] }));
        Assert.Equal(LearningResult.Saved, Message(saved).Result);
    }

    [Fact]
    public void Keep_carries_the_start_values_that_are_not_on_disk_yet()
    {
        var start = TwoApps().Preferences with { UserName = "Eliza" };
        var orchestrator = new CoreOrchestrator(
            TwoApps() with { InitialPreferences = new InitializePreferences(start) }, new FakeTimeProvider(T0), new FakeLookup());
        orchestrator.Handle(new OrchestratorStarted());
        var learnId = orchestrator.Handle(new StartLearning(ActionKind.Home)).Learning!.LearnId;
        orchestrator.Handle(Button(learnId));

        var keep = orchestrator.Handle(new DecideLearning(learnId, Keep: true));

        Assert.Equal(start, Assert.Single(keep.Commands.OfType<ApplyPreferenceChange>()).Initial);
    }

    [Fact]
    public void A_failed_reset_keeps_the_learned_buttons()
    {
        var rig = NewRig(Learned);
        var write = Assert.Single(rig.Handle(new ChangeSetting("r1", new ResetRemote())).Commands.OfType<ApplyPreferenceChange>());

        var failed = rig.Handle(new CommandFailed(write.CmdId, ErrorCode.PreferencesWriteFailed));

        var answer = Assert.Single(failed.SettingResults);
        Assert.Equal(("r1", false, SettingErrorCode.PreferencesWriteFailed), (answer.ChangeId, answer.Ok, answer.ErrorCode!.Value));
        Assert.Empty(failed.Commands.OfType<SetInputMap>());
    }

    [Fact]
    public void Reset_without_a_learned_button_answers_at_once()
    {
        var rig = NewRig();

        var result = rig.Handle(new ChangeSetting("r1", new ResetRemote()));

        Assert.Equal(new SettingResult("r1", true, null, null), Assert.Single(result.SettingResults));
        Assert.Empty(result.Commands);
    }

    [Fact]
    public void Reset_writes_and_then_gives_the_map_without_learned_buttons()
    {
        var rig = NewRig(Learned);

        var step = rig.Handle(new ChangeSetting("r1", new ResetRemote()));
        var write = Assert.Single(step.Commands.OfType<ApplyPreferenceChange>());
        Assert.IsType<RemoteResetPreference>(write.Change);
        Assert.Empty(step.SettingResults);
        var done = rig.Handle(new PreferencesChanged(write.CmdId, TwoApps().Preferences));

        Assert.Equal(new SettingResult("r1", true, null, null), Assert.Single(done.SettingResults));
        Assert.Equal([], Map(done));
        Assert.DoesNotContain(done.Settings!.Remote, button => button.Learned);
    }

    [Fact]
    public void The_settings_list_the_eight_functions_in_the_order_of_the_screen()
    {
        var time = new FakeTimeProvider(T0);
        var orchestrator = new CoreOrchestrator(TwoApps(), time);

        var started = orchestrator.Handle(new OrchestratorStarted());

        Assert.Equal(RemoteFunctions.All.Select(function => new RemoteButtonState(function, false)), started.Settings!.Remote);
    }
}
