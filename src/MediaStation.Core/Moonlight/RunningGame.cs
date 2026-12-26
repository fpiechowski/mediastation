namespace MediaStation.Core.Moonlight;

/// <summary>What the answer of a computer says about a running game (AD-29).</summary>
public enum RunningGameKind
{
    /// <summary>The answer does not tell: no number, or a zero from a computer that never gave another one.</summary>
    Unknown,

    /// <summary>No game runs.</summary>
    None,

    /// <summary>The game of <see cref="RunningGame.GameId"/> runs.</summary>
    Game,
}

/// <summary>The running game of one computer; <see cref="GameId"/> is set only for <see cref="RunningGameKind.Game"/>.</summary>
public sealed record RunningGame(RunningGameKind Kind, int? GameId)
{
    public static RunningGame Unknown { get; } = new(RunningGameKind.Unknown, null);

    public static RunningGame None { get; } = new(RunningGameKind.None, null);

    public static RunningGame Of(int gameId) => new(RunningGameKind.Game, gameId);

    /// <summary>
    /// The rule of the zero (AD-29): some servers answer <c>currentgame</c> 0 over HTTP also while a game runs. A zero means "no game" only for a computer
    /// that gave a non-zero number before (<paramref name="sawRunningGame"/>).
    /// </summary>
    public static RunningGame FromServerInfo(int? currentGame, bool sawRunningGame) => currentGame switch
    {
        > 0 => Of(currentGame.Value),
        0 when sawRunningGame => None,
        _ => Unknown,
    };

    /// <summary>
    /// The rule over HTTPS (AD-29): a computer tells a paired client what runs, so its zero means "no game". An answer without a number is no answer
    /// over HTTPS and does not come here.
    /// </summary>
    public static RunningGame FromHttpsServerInfo(int currentGame) => currentGame > 0 ? Of(currentGame) : None;
}
