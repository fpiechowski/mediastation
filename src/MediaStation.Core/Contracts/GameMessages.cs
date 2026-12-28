namespace MediaStation.Core.Contracts;

/// <summary>
/// The user chose a game on the screen of a computer, or the button of its session bar (AD-26, AD-30). Without <see cref="GameId"/> the request is a return to
/// the window of the live session of <see cref="HostId"/>. <see cref="RequestId"/> correlates the one <see cref="GameResult"/>.
/// </summary>
public sealed record LaunchGame(string RequestId, string HostId, int? GameId = null) : Intent;

/// <summary>
/// The stream window of the live Moonlight client of <see cref="AppId"/> was gone for 3 s while the process lives (AD-30). It goes out once for each session.
/// </summary>
public sealed record StreamWindowLost(string AppId) : Event;

/// <summary>What a <see cref="GameResult"/> answers.</summary>
public enum GameAction
{
    Launch,
}

/// <summary>Why a request about a game did not do it (AD-30).</summary>
public enum GameErrorCode
{
    ComputerOff,
    ComputerUnpaired,

    /// <summary>The client of before did not close within the <c>Stopping</c> deadline.</summary>
    AppCloseFailed,

    /// <summary>A newer decision about the foreground (Home, resume) came before the start.</summary>
    Cancelled,

    /// <summary>Another request is on its way.</summary>
    Busy,

    /// <summary>The computer, the game or the live session is not known.</summary>
    UnknownGame,

    MoonlightMissing,
}

/// <summary>Another game runs on the computer; <see cref="Title"/> is <c>null</c> when the list of its games does not have it.</summary>
public sealed record GameConflict(int GameId, string? Title)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"GameConflict {{ GameId = {GameId}, TitleLength = {Title?.Length ?? 0} }}";
}

/// <summary>
/// The one answer to <see cref="LaunchGame"/>, envelope type <c>gameResult</c> (AD-26): <c>ok</c> in the step that starts the client or returns to its window.
/// A conflict has <c>ok: false</c>, no error code and <see cref="Conflict"/>.
/// </summary>
public sealed record GameResult(string RequestId, GameAction Action, bool Ok, GameErrorCode? ErrorCode, GameConflict? Conflict);

/// <summary>The game that the Orchestrator is about to start.</summary>
public sealed record StartingGame(string HostId, int GameId);

/// <summary>
/// The live session of a game, after its stream window showed (AD-30). <see cref="Title"/> is <c>null</c> when no list has the game;
/// <see cref="GameEnded"/> says that the computer no longer gives the game of the session.
/// </summary>
public sealed record GameSessionInfo(string HostId, int GameId, string? Title, bool Background, bool GameEnded)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"GameSessionInfo {{ HostId = {HostId}, GameId = {GameId}, Background = {Background}, GameEnded = {GameEnded} }}";
}

/// <summary>How a session ended that the user did not end (AD-30).</summary>
public enum SessionOutcome
{
    /// <summary>No stream window showed.</summary>
    StartFailed,

    /// <summary>The client ended and the game still runs.</summary>
    Disconnected,

    /// <summary>The connection to the game was lost.</summary>
    Lost,

    /// <summary>The game ended: no message.</summary>
    Ended,
}

/// <summary>
/// The end of the last session, until the start of the next game. <see cref="OtherGameTitle"/> is the name of another game that runs after a start that
/// failed, or <c>null</c> (UX-47).
/// </summary>
public sealed record LastGameOutcome(string HostId, int GameId, SessionOutcome Outcome, string? OtherGameTitle)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"LastGameOutcome {{ HostId = {HostId}, GameId = {GameId}, Outcome = {Outcome}, OtherGameTitleLength = {OtherGameTitle?.Length ?? 0} }}";
}

/// <summary>The game that runs on a computer, as its screen shows it; <see cref="Title"/> is <c>null</c> when the list does not have it.</summary>
public sealed record RunningGameInfo(int GameId, string? Title)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"RunningGameInfo {{ GameId = {GameId}, TitleLength = {Title?.Length ?? 0} }}";
}
