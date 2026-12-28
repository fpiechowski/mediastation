using MediaStation.Core.Contracts;

namespace MediaStation.Core.Moonlight;

/// <summary>What the Orchestrator does with a request to start a game after the fresh state of the computer (AD-30, "Przed startem").</summary>
public enum BeforeStart
{
    /// <summary>Start <c>stream</c>; with the same game it is a return to it.</summary>
    Stream,

    /// <summary>Another game runs: no start, the answer is a conflict.</summary>
    Conflict,

    /// <summary>The computer does not answer: no start.</summary>
    ComputerOff,

    /// <summary>Moonlight is not paired with the computer: no start.</summary>
    ComputerUnpaired,

    /// <summary>Another game runs and the user chose to end it: <c>quit</c> first, the start after a successful end.</summary>
    Replace,
}

/// <summary>
/// The facts of the end of a session (AD-30). <see cref="ByChoice"/>: the user chose the end, or started another Moonlight client.
/// <see cref="WindowShown"/>: the stream window showed before the <c>Starting</c> deadline and before the end of the process.
/// <see cref="ProcessAlive"/>: the client lives, so the stream window is what is gone. <see cref="Answered"/> and <see cref="Game"/> are the state of
/// the computer that was asked after the trigger.
/// </summary>
public sealed record SessionEndFacts(bool ByChoice, bool WindowShown, bool ProcessAlive, bool Answered, RunningGame Game, int GameId);

/// <summary>The tables of AD-30 as pure functions. Each table has this one place.</summary>
public static class MoonlightSessionRules
{
    /// <summary>The table "Przed startem" for the fresh state of the computer and the game that the user chose.</summary>
    public static BeforeStart DecideStart(bool answered, bool paired, RunningGame game, int gameId, bool replaceRunning = false)
    {
        if (!answered)
        {
            return BeforeStart.ComputerOff;
        }

        if (!paired)
        {
            return BeforeStart.ComputerUnpaired;
        }

        // None, NoneOwn, Unknown and the same game all start the stream, also when the user chose to replace a game that is gone.
        if (game.Kind != RunningGameKind.Game || game.GameId == gameId)
        {
            return BeforeStart.Stream;
        }

        return replaceRunning ? BeforeStart.Replace : BeforeStart.Conflict;
    }

    /// <summary>
    /// The result of "End the game" from the exit code of <c>quit</c> and from the read of the computer that started after the end of <c>quit</c>.
    /// <paramref name="answered"/> is <c>false</c> also for a computer that left the list; <paramref name="exitCode"/> is <c>null</c> when <c>quit</c> did not
    /// start, failed or ran out of time. <c>none</c> is a success with each code; <c>unknown</c> and <c>noneOwn</c> only with code 0; a game is a failure.
    /// </summary>
    public static bool EndSucceeded(bool answered, RunningGame game, int? exitCode)
    {
        System.ArgumentNullException.ThrowIfNull(game);

        return answered && game.Kind switch
        {
            RunningGameKind.None => true,
            RunningGameKind.Game => false,
            _ => exitCode == 0,
        };
    }

    /// <summary>
    /// The table "Koniec sesji". <c>null</c> means an expected end: no message. The order of the rows matters: a choice of the user wins, then a
    /// start that never showed a window, then the state of the computer. A game of another computer user (another <c>game</c>) counts as <c>none</c>.
    /// </summary>
    public static SessionOutcome? Decide(SessionEndFacts facts)
    {
        System.ArgumentNullException.ThrowIfNull(facts);

        if (facts.ByChoice)
        {
            return null;
        }

        if (!facts.WindowShown)
        {
            return SessionOutcome.StartFailed;
        }

        if (!facts.Answered)
        {
            return SessionOutcome.Lost;
        }

        if (facts.Game.Kind == RunningGameKind.Game && facts.Game.GameId == facts.GameId)
        {
            return facts.ProcessAlive ? SessionOutcome.Lost : SessionOutcome.Disconnected;
        }

        return SessionOutcome.Ended;
    }
}
