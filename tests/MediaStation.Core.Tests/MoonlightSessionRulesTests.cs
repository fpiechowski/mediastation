using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Tests;

/// <summary>The tables of the game session (AD-30): before a start, at its end and the result of "End the game".</summary>
public class MoonlightSessionRulesTests
{
    public static TheoryData<bool, bool, RunningGameKind, int?, BeforeStart> Starts => new()
    {
        { false, true, RunningGameKind.Unknown, null, BeforeStart.ComputerOff },
        { false, false, RunningGameKind.Game, 2, BeforeStart.ComputerOff },
        { true, false, RunningGameKind.None, null, BeforeStart.ComputerUnpaired },
        { true, false, RunningGameKind.Game, 2, BeforeStart.ComputerUnpaired },
        { true, true, RunningGameKind.None, null, BeforeStart.Stream },
        { true, true, RunningGameKind.NoneOwn, null, BeforeStart.Stream },
        { true, true, RunningGameKind.Unknown, null, BeforeStart.Stream },
        { true, true, RunningGameKind.Game, 1, BeforeStart.Stream },
        { true, true, RunningGameKind.Game, 2, BeforeStart.Conflict },
    };

    [Theory]
    [MemberData(nameof(Starts))]
    public void Before_a_start_the_fresh_state_decides(bool answered, bool paired, RunningGameKind kind, int? running, BeforeStart expected) =>
        Assert.Equal(expected, MoonlightSessionRules.DecideStart(answered, paired, new RunningGame(kind, running), gameId: 1));

    // "End it and start the new one" changes only the row of another game; a game that is gone starts with no `quit`.
    [Theory]
    [MemberData(nameof(Starts))]
    public void With_replaceRunning_only_another_game_is_ended_first(bool answered, bool paired, RunningGameKind kind, int? running, BeforeStart expected) =>
        Assert.Equal(
            expected == BeforeStart.Conflict ? BeforeStart.Replace : expected,
            MoonlightSessionRules.DecideStart(answered, paired, new RunningGame(kind, running), gameId: 1, replaceRunning: true));

    public static TheoryData<bool, RunningGameKind, int?, int?, bool> Ended => new()
    {
        // answered, kind, running, exit code of quit, success
        { true, RunningGameKind.None, null, 0, true },
        { true, RunningGameKind.None, null, 1, true },
        { true, RunningGameKind.None, null, null, true },
        { true, RunningGameKind.Unknown, null, 0, true },
        { true, RunningGameKind.Unknown, null, 1, false },
        { true, RunningGameKind.Unknown, null, null, false },
        { true, RunningGameKind.NoneOwn, null, 0, true },
        { true, RunningGameKind.NoneOwn, null, 1, false },
        { true, RunningGameKind.NoneOwn, null, null, false },
        { true, RunningGameKind.Game, 1, 0, false },
        { true, RunningGameKind.Game, 1, 1, false },
        { true, RunningGameKind.Game, 2, 0, false },
        { true, RunningGameKind.Game, 2, null, false },
        { false, RunningGameKind.None, null, 0, false },
        { false, RunningGameKind.Unknown, null, 0, false },
        { false, RunningGameKind.Unknown, null, null, false },
    };

    [Theory]
    [MemberData(nameof(Ended))]
    public void The_result_of_an_end_comes_from_the_state_and_the_code_of_quit(bool answered, RunningGameKind kind, int? running, int? exitCode, bool success) =>
        Assert.Equal(success, MoonlightSessionRules.EndSucceeded(answered, new RunningGame(kind, running), exitCode));

    public static TheoryData<bool, bool, bool, bool, RunningGameKind, int?, SessionOutcome?> Ends => new()
    {
        // byChoice, windowShown, processAlive, answered, kind, running, outcome
        { true, true, false, true, RunningGameKind.Game, 1, null },
        { true, false, false, false, RunningGameKind.Unknown, null, null },
        { false, false, false, true, RunningGameKind.Game, 1, SessionOutcome.StartFailed },
        { false, false, true, false, RunningGameKind.Unknown, null, SessionOutcome.StartFailed },
        { false, true, false, true, RunningGameKind.Game, 1, SessionOutcome.Disconnected },
        { false, true, true, true, RunningGameKind.Game, 1, SessionOutcome.Lost },
        { false, true, false, false, RunningGameKind.Unknown, null, SessionOutcome.Lost },
        { false, true, true, false, RunningGameKind.Unknown, null, SessionOutcome.Lost },
        { false, true, false, true, RunningGameKind.None, null, SessionOutcome.Ended },
        { false, true, false, true, RunningGameKind.NoneOwn, null, SessionOutcome.Ended },
        { false, true, false, true, RunningGameKind.Unknown, null, SessionOutcome.Ended },
        { false, true, false, true, RunningGameKind.Game, 2, SessionOutcome.Ended },
        { false, true, true, true, RunningGameKind.Game, 2, SessionOutcome.Ended },
        { false, true, true, true, RunningGameKind.None, null, SessionOutcome.Ended },
    };

    [Theory]
    [MemberData(nameof(Ends))]
    public void At_the_end_the_facts_of_the_trigger_and_the_state_of_the_computer_decide(
        bool byChoice, bool windowShown, bool processAlive, bool answered, RunningGameKind kind, int? running, SessionOutcome? expected) =>
        Assert.Equal(
            expected,
            MoonlightSessionRules.Decide(new SessionEndFacts(byChoice, windowShown, processAlive, answered, new RunningGame(kind, running), GameId: 1)));
}
