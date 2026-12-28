using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// One game as the reader of the list gives it: the id, the raw title of the host, the mark that Moonlight hides it, and a function that gives the bytes of
/// its cover, or <c>null</c> when the list has none.
/// </summary>
internal sealed record ListedGame(int Id, string Title, bool Hidden, Func<CancellationToken, Task<byte[]?>>? Cover)
{
    // A title is in no log and in no ToString() (AD-29).
    public override string ToString() => $"ListedGame {{ Id = {Id}, TitleLength = {Title.Length}, Hidden = {Hidden} }}";
}

/// <summary>A failed read of the list with its code for the log (AD-29); the message is the code only.</summary>
internal sealed class MoonlightListException(string reason, int? exitCode = null) : Exception(reason)
{
    public string Reason { get; } = reason;

    public int? ExitCode { get; } = exitCode;
}

/// <summary>
/// The reader of the list of games of one computer (AD-29, "Gry"): <see cref="MoonlightListReader"/>. It only reads. A failed read throws; only the code of a
/// <see cref="MoonlightListException"/>, or the type of another exception, goes to the log.
/// </summary>
internal interface IMoonlightGamesReader
{
    /// <summary>
    /// The games of the computer with the unique id <paramref name="uuid"/>, in the order of the reply. The catalog sets the order of Moonlight and the hidden
    /// mark that only the store knows.
    /// </summary>
    Task<IReadOnlyList<ListedGame>> ReadAsync(string uuid, CancellationToken cancel);
}
