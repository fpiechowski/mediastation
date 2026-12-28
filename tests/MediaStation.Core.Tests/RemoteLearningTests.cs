using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Learning;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>The machine of the learning of one function (AD-28): the step of 10 s, the trial of 20 s and their ends (E04-REQ-01 to E04-REQ-04).</summary>
public class RemoteLearningTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly InputMap Base = InputMap.Compose(new InputConfig([], []), []);

    private static (RemoteLearning Learning, FakeTimeProvider Time) Started(ActionKind function = ActionKind.Ok)
    {
        var time = new FakeTimeProvider(T0);
        var learning = new RemoteLearning(time);
        learning.Start(function);
        return (learning, time);
    }

    private static RawButtonObserved Key(long learnId, int code, ActionKind? known = null, ButtonPress press = ButtonPress.Short, bool system = false) =>
        new(learnId, ButtonSource.Key, known, press, system) { Code = system ? null : code };

    private static RemoteLearning InTrial(out FakeTimeProvider time, ActionKind function = ActionKind.Ok)
    {
        (var learning, time) = Started(function);
        learning.Answer(Key(learning.LearnId, 0xB3), Base);
        Assert.Equal(LearningState.Trial, learning.State);
        return learning;
    }

    [Fact]
    public void Start_begins_a_step_of_ten_seconds_with_the_next_number()
    {
        var (learning, time) = Started(ActionKind.Home);

        Assert.Equal((LearningState.Step, 1L, ActionKind.Home, 10), (learning.State, learning.LearnId, learning.Function, learning.SecondsLeft!.Value));
        Assert.Equal(time.GetUtcNow().AddSeconds(1), learning.NextDeadline);
        Assert.Throws<InvalidOperationException>(() => learning.Start(ActionKind.Ok));
    }

    [Fact]
    public void A_new_key_begins_the_trial_of_twenty_seconds_with_the_candidate()
    {
        var (learning, _) = Started();

        var transition = learning.Answer(Key(1, 0xB3), Base);

        Assert.True(transition.Changed);
        Assert.Equal(new LearningStepTrace(ActionKind.Ok, LearningOutcome.Learned), transition.Step);
        Assert.Null(transition.Finished);
        Assert.Equal((LearningState.Trial, 20), (learning.State, learning.SecondsLeft!.Value));
        Assert.Equal(new LearnedButton(ActionKind.Ok, ButtonSource.Key, 0xB3), learning.Candidate);
    }

    [Theory]
    [InlineData(0x0D, ActionKind.Ok)]
    [InlineData(0xB3, ActionKind.Ok)]
    public void A_button_that_has_the_function_ends_without_a_trial(int code, ActionKind known)
    {
        var (learning, _) = Started(known);

        var transition = learning.Answer(Key(1, code, code == 0xB3 ? known : null), Base);

        Assert.Equal((LearningState.None, LearningResult.AlreadyWorks), (learning.State, learning.Result!.Value));
        Assert.Equal(new LearningFinishedTrace(0, false), transition.Finished);
        Assert.Equal(LearningOutcome.AlreadyWorks, transition.Step!.Outcome);
        Assert.Null(learning.Candidate);
    }

    [Fact]
    public void A_button_of_another_function_or_of_windows_starts_the_step_again()
    {
        var (learning, time) = Started(ActionKind.Ok);
        time.Advance(TimeSpan.FromSeconds(6));
        learning.Tick();

        var other = learning.Answer(Key(1, 0xA6, ActionKind.Back), Base);
        Assert.Equal(new LearningNote(LearningNoteKind.OtherFunction, ActionKind.Back), learning.Note);
        Assert.Equal((LearningState.Step, 10, LearningOutcome.OtherFunction), (learning.State, learning.SecondsLeft!.Value, other.Step!.Outcome));

        var system = learning.Answer(Key(1, 0x41, system: true), Base);
        Assert.Equal(new LearningNote(LearningNoteKind.UsedByWindows, null), learning.Note);
        Assert.Equal((LearningState.Step, LearningOutcome.UsedByWindows), (learning.State, system.Step!.Outcome));
    }

    [Fact]
    public void A_usage_that_input_json_gives_another_device_has_its_function()
    {
        var input = new InputConfig(
            [new InputDevice("VID_1&PID_1", ActionSource.Remote, new Dictionary<string, ActionKind>()) { Hid = new Dictionary<string, ActionKind> { ["0x000C:0x00CF"] = ActionKind.Keyboard } }],
            []);
        var (learning, _) = Started(ActionKind.Ok);

        learning.Answer(new RawButtonObserved(1, ButtonSource.Hid, null, ButtonPress.Short, false) { Code = 0xCF }, InputMap.Compose(input, []));

        Assert.Equal(new LearningNote(LearningNoteKind.OtherFunction, ActionKind.Keyboard), learning.Note);
    }

    [Theory]
    [InlineData(ButtonSource.Key)]
    [InlineData(null)]
    public void The_held_back_ends_the_step_with_no_change(ButtonSource? source)
    {
        var (learning, _) = Started(ActionKind.Back);

        var transition = learning.Answer(new RawButtonObserved(1, source, ActionKind.Back, ButtonPress.Long, false) { Code = source is null ? null : 0x1B }, Base);

        Assert.Equal((LearningState.None, LearningResult.Unchanged, LearningOutcome.Stopped), (learning.State, learning.Result!.Value, transition.Step!.Outcome));
    }

    [Fact]
    public void A_button_of_another_learning_or_without_a_code_does_nothing()
    {
        var (learning, _) = Started();

        Assert.False(learning.Answer(Key(7, 0xB3), Base).Changed);
        Assert.False(learning.Answer(new RawButtonObserved(1, null, null, ButtonPress.Short, false), Base).Changed);
        Assert.Equal(LearningState.Step, learning.State);
    }

    [Fact]
    public void Ten_seconds_of_silence_end_the_step()
    {
        var (learning, time) = Started();

        for (var second = 9; second >= 1; second--)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            Assert.True(learning.Tick().Changed);
            Assert.Equal(second, learning.SecondsLeft);
        }

        time.Advance(TimeSpan.FromSeconds(1));
        var end = learning.Tick();

        Assert.Equal((LearningState.None, LearningResult.Unchanged, LearningOutcome.Silent), (learning.State, learning.Result!.Value, end.Step!.Outcome));
        Assert.Null(learning.NextDeadline);
        Assert.Null(learning.SecondsLeft);
    }

    [Fact]
    public void A_late_timer_does_not_spoil_the_number_of_seconds()
    {
        var (learning, time) = Started();

        time.Advance(TimeSpan.FromMilliseconds(3400));
        learning.Tick();

        Assert.Equal(7, learning.SecondsLeft);
        Assert.Equal(T0.AddSeconds(4), learning.NextDeadline);
    }

    [Fact]
    public void Keep_waits_for_the_write_and_its_result_ends_the_learning()
    {
        var learning = InTrial(out var time);

        Assert.False(learning.Decide(1, true).Changed);
        Assert.Equal(LearningState.Saving, learning.State);
        Assert.Null(learning.NextDeadline);

        time.Advance(TimeSpan.FromMinutes(1));
        Assert.False(learning.Tick().Changed);
        Assert.False(learning.Decide(1, false).Changed);
        Assert.False(learning.LoseForeground().Changed);

        var saved = learning.Saved(true);
        Assert.Equal((LearningState.None, LearningResult.Saved), (learning.State, learning.Result!.Value));
        Assert.Equal(new LearningFinishedTrace(1, true), saved.Finished);
    }

    [Fact]
    public void A_failed_write_ends_with_saveFailed()
    {
        var learning = InTrial(out _);
        learning.Decide(1, true);

        var failed = learning.Saved(false);

        Assert.Equal((LearningResult.SaveFailed, new LearningFinishedTrace(1, false)), (learning.Result!.Value, failed.Finished!));
    }

    [Fact]
    public void Undo_twenty_seconds_and_the_lost_screen_give_the_previous_buttons_back()
    {
        var undone = InTrial(out _);
        Assert.False(undone.Decide(9, false).Changed);
        var undo = undone.Decide(1, false);

        var silent = InTrial(out var time);
        time.Advance(TimeSpan.FromSeconds(20));
        var late = silent.Tick();

        var lost = InTrial(out _);
        var gone = lost.LoseForeground();

        foreach (var (learning, transition) in new[] { (undone, undo), (silent, late), (lost, gone) })
        {
            Assert.Equal((LearningState.None, LearningResult.Reverted), (learning.State, learning.Result!.Value));
            Assert.Equal(new LearningFinishedTrace(1, false), transition.Finished);
            Assert.Null(learning.Candidate);
        }
    }

    [Fact]
    public void Works_confirms_a_press_in_the_trial_and_the_time_goes_on()
    {
        var learning = InTrial(out var time);
        time.Advance(TimeSpan.FromSeconds(5));
        learning.Tick();

        Assert.True(learning.Works(ActionKind.Home).Changed);

        Assert.Equal(new LearningNote(LearningNoteKind.Works, ActionKind.Home), learning.Note);
        Assert.Equal(15, learning.SecondsLeft);
    }

    [Fact]
    public void Without_a_learning_every_input_does_nothing()
    {
        var learning = new RemoteLearning(new FakeTimeProvider(T0));

        Assert.False(learning.Answer(Key(0, 0xB3), Base).Changed);
        Assert.False(learning.Decide(0, true).Changed);
        Assert.False(learning.Saved(true).Changed);
        Assert.False(learning.Works(ActionKind.Back).Changed);
        Assert.False(learning.Tick().Changed);
        Assert.False(learning.LoseForeground().Changed);
    }
}
