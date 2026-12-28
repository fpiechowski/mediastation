using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// The parser of the output of <c>list --csv</c> of Moonlight (AD-29, "Tolerancja CSV"). It reads the columns by their name in the header and skips the unknown
/// ones. The client does not escape a quote in a name, so the fields before <c>Name</c> are read from the left, the fields after it from the right, and the
/// rest between quotes is the name.
/// </summary>
internal static partial class MoonlightListCsv
{
    /// <summary>The output has no line.</summary>
    public const string Empty = "empty";

    /// <summary>No line of the output has the columns <c>Name</c> and <c>ID</c>.</summary>
    public const string NoHeader = "noHeader";

    /// <summary>The output has rows and none of them is a game.</summary>
    public const string NoRow = "noRow";

    private const string NameColumn = "Name";
    private const string IdColumn = "ID";
    private const string HiddenColumn = "Hidden";
    private const string CoverColumn = "Boxart URL";

    /// <summary>One game of the output. A title and a path are in no <c>ToString()</c> (AD-29).</summary>
    internal sealed record Row(int Id, string Title, bool Hidden, string BoxartUrl)
    {
        public override string ToString() => $"Row {{ Id = {Id}, TitleLength = {Title.Length}, Hidden = {Hidden} }}";
    }

    /// <summary>The games, the number of lines that are no game, and the code of an output that gives no list, or <c>null</c>.</summary>
    internal sealed record Listing(IReadOnlyList<Row> Rows, int Skipped, string? Error);

    /// <summary>The ANSI code page of the system, in which the client writes its output; UTF-8 for a system whose ANSI page is UTF-8.</summary>
    public static Encoding AnsiEncoding() => CodePagesEncodingProvider.Instance.GetEncoding(0) ?? Encoding.UTF8;

    public static Listing Parse(byte[] output, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(encoding);

        var lines = encoding.GetString(output).Split('\n').Select(line => line.TrimEnd('\r')).Where(line => !string.IsNullOrWhiteSpace(line)).ToList();
        if (lines.Count == 0)
        {
            return new Listing([], 0, Empty);
        }

        var header = lines.FindIndex(line => ColumnsOf(line) is var names && names.Contains(NameColumn) && names.Contains(IdColumn));
        if (header < 0)
        {
            return new Listing([], 0, NoHeader);
        }

        var columns = ColumnsOf(lines[header]);
        var rows = new List<Row>();
        var skipped = 0;
        foreach (var line in lines.Skip(header + 1))
        {
            if (RowOf(line, columns) is { } row)
            {
                rows.Add(row);
            }
            else
            {
                skipped++;
            }
        }

        // Only bad rows are no empty list: an empty list would drop the remembered games after a change of the format.
        return new Listing(rows, skipped, rows.Count == 0 && skipped > 0 ? NoRow : null);
    }

    /// <summary>
    /// Whether <paramref name="listed"/> is what <paramref name="known"/> becomes on the way through <paramref name="encoding"/>: the client can give a character
    /// outside its code page as <c>?</c>, and then <c>stream</c> needs the known title.
    /// </summary>
    public static bool IsSameInAnsi(string known, string listed, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(known);
        ArgumentNullException.ThrowIfNull(encoding);

        return string.Equals(encoding.GetString(encoding.GetBytes(known)), listed, StringComparison.Ordinal);
    }

    private static List<string> ColumnsOf(string line) => [.. line.Split(',').Select(column => column.Trim())];

    private static Row? RowOf(string line, List<string> columns)
    {
        var name = columns.IndexOf(NameColumn);
        var fields = new string[columns.Count];
        var rest = line;
        for (var i = 0; i < name; i++)
        {
            if (FirstField().Match(rest) is not { Success: true } match)
            {
                return null;
            }

            fields[i] = match.Groups[1].Value;
            rest = match.Groups[2].Value;
        }

        for (var i = columns.Count - 1; i > name; i--)
        {
            if (LastField().Match(rest) is not { Success: true } match)
            {
                return null;
            }

            rest = match.Groups[1].Value;
            fields[i] = match.Groups[2].Value;
        }

        string Field(string column) => columns.IndexOf(column) is var at && at >= 0 ? fields[at].Trim('"') : string.Empty;

        if (rest.Length < 2 || rest[0] != '"' || rest[^1] != '"' || !int.TryParse(Field(IdColumn), NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            return null;
        }

        // `stream` cannot name a game without a title.
        var title = rest[1..^1];
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        return new Row(id, title, string.Equals(Field(HiddenColumn), "true", StringComparison.OrdinalIgnoreCase), Field(CoverColumn));
    }

    [GeneratedRegex("^(\"[^\"]*\"|[^,\"]*),(.*)\\z", RegexOptions.CultureInvariant)]
    private static partial Regex FirstField();

    [GeneratedRegex("^(.*),(\"[^\"]*\"|[^,\"]*)\\z", RegexOptions.CultureInvariant)]
    private static partial Regex LastField();
}
