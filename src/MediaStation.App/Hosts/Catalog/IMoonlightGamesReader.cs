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

/// <summary>
/// The reader of the list of games of one computer (AD-29, "Gry"). It only reads. A failed read throws; the text of its exception stays out of the log. This
/// build has no implementation: the CSV list and the covers come with ticket 3.11.
/// </summary>
internal interface IMoonlightGamesReader
{
    /// <summary>The games of the computer with the unique id <paramref name="uuid"/>, in the order of Moonlight.</summary>
    Task<IReadOnlyList<ListedGame>> ReadAsync(string uuid, CancellationToken cancel);
}
