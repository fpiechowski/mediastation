using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MediaStation.Core.Moonlight;

/// <summary>The rules of a list of games (AD-29), one place for the read, the screen and the tile.</summary>
public static class MoonlightGameList
{
    /// <summary>The id of the one false entry that Vibepollo gives to a client without the right to read the list.</summary>
    public const int DeniedEntryId = 114514;

    /// <summary>The games of a list without the false entry and without a second entry of one id, in their order; <c>Denied</c> says that the false entry was there.</summary>
    public static (IReadOnlyList<MoonlightGame> Games, bool Denied) Accept(IEnumerable<MoonlightGame> read)
    {
        var games = new List<MoonlightGame>();
        var ids = new HashSet<int>();
        var denied = false;
        foreach (var game in read)
        {
            if (game.Id == DeniedEntryId)
            {
                denied = true;
            }
            else if (ids.Add(game.Id))
            {
                games.Add(game);
            }
        }

        return (games, denied);
    }

    /// <summary>
    /// The title that the user sees: without the invisible characters that a host puts in a name to sort it (the categories Cf, Cc, Zl and Zp), and without
    /// spaces at the ends. It can be empty.
    /// </summary>
    public static string CleanTitle(string title)
    {
        var clean = new StringBuilder(title.Length);
        foreach (var rune in title.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Format or UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
            {
                clean.Append(rune.ToString());
            }
        }

        return clean.ToString().Trim();
    }
}
