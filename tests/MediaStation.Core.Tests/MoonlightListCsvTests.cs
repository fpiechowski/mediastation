using System.Text;
using MediaStation.App.Hosts.Catalog;

namespace MediaStation.Core.Tests;

/// <summary>
/// The parser of <c>list --csv</c> (AD-29, "Tolerancja CSV"), ticket 3.11, matrix rows L1–L7, M3 and M4. The code page is 1250 in each test, because CI has
/// another one. All names, ids and paths are made up.
/// </summary>
public class MoonlightListCsvTests
{
    private const string Header = "Name, ID, HDR Support, App Collection Game, Hidden, Direct Launch, Boxart URL";

    private static readonly Encoding Ansi = CodePagesEncodingProvider.Instance.GetEncoding(1250)!;

    // L1
    [Fact]
    public void The_shape_of_the_report_gives_each_game_with_its_id_title_and_cover()
    {
        var listing = Parse([Header, .. Enumerable.Range(1, 6).Select(n => Row($"TEST-GAME-{n}", 1000 + n, $"file:///C:/TEST/a b/100{n}.png"))]);

        Assert.Null(listing.Error);
        Assert.Equal(0, listing.Skipped);
        Assert.Equal(
            Enumerable.Range(1, 6).Select(n => new MoonlightListCsv.Row(1000 + n, $"TEST-GAME-{n}", false, $"file:///C:/TEST/a b/100{n}.png")),
            listing.Rows);
    }

    // L2
    [Fact]
    public void The_columns_are_read_by_their_names_and_an_unknown_one_is_skipped()
    {
        var listing = Parse(
            "ID,Hidden , Extra, Name ,Boxart URL",
            "7,true,\"x, y\",\"TEST-GAME-7\",\"file:///C:/TEST/7.png\"",
            "8,false,,\"TEST-GAME-8\",\"\"");

        Assert.Equal(
            [new MoonlightListCsv.Row(7, "TEST-GAME-7", true, "file:///C:/TEST/7.png"), new MoonlightListCsv.Row(8, "TEST-GAME-8", false, "")],
            listing.Rows);
    }

    [Fact]
    public void A_list_without_the_columns_of_the_hidden_mark_and_the_cover_still_reads()
    {
        var listing = Parse("Name, ID", "\"TEST-GAME-1\",1");

        Assert.Equal([new MoonlightListCsv.Row(1, "TEST-GAME-1", false, "")], listing.Rows);
    }

    // L3
    [Theory]
    [InlineData("A \"B\", C")]
    [InlineData("A\",1,true")]
    [InlineData("\"quoted\"")]
    public void A_title_with_quotes_and_commas_stays_whole(string title)
    {
        var listing = Parse(Header, Row(title, 7, "file:///C:/TEST/7.png"));

        Assert.Equal([new MoonlightListCsv.Row(7, title, false, "file:///C:/TEST/7.png")], listing.Rows);
    }

    // L4
    [Fact]
    public void Polish_letters_of_the_ansi_bytes_stay_in_the_title_and_the_address()
    {
        var listing = Parse(Header, Row("TEST zażółć gęślą jaźń ŁÓŹ", 7, "file:///C:/Użytkownik/żółw/7.png"));

        var row = Assert.Single(listing.Rows);
        Assert.Equal(("TEST zażółć gęślą jaźń ŁÓŹ", "file:///C:/Użytkownik/żółw/7.png"), (row.Title, row.BoxartUrl));
    }

    // L5
    [Theory]
    [InlineData("\"TEST-GAME-2\",,true,false,false,false,\"\"")]
    [InlineData("\"TEST-GAME-2\",two,true,false,false,false,\"\"")]
    [InlineData("\"TEST-GAME-2\",-2,true,false,false,false,\"\"")]
    [InlineData("\"TEST-GAME-2,2,true,false,false,false,\"\"")]
    [InlineData("TEST-GAME-2,2,true,false,false,false,\"\"")]
    [InlineData("\"TEST-GAME-2\",2")]
    [InlineData("\"\",2,true,false,false,false,\"\"")]
    [InlineData("\"  \",2,true,false,false,false,\"\"")]
    [InlineData("a line of the client")]
    public void A_bad_line_is_skipped_and_the_rest_stays(string bad)
    {
        var listing = Parse(Header, Row("TEST-GAME-1", 1, ""), bad, Row("TEST-GAME-3", 3, ""));

        Assert.Null(listing.Error);
        Assert.Equal(1, listing.Skipped);
        Assert.Equal([1, 3], listing.Rows.Select(row => row.Id));
    }

    // L6
    [Theory]
    [InlineData("", "empty")]
    [InlineData("\r\n  \r\n", "empty")]
    [InlineData("Name, Size\r\n\"TEST-GAME-1\",1", "noHeader")]
    [InlineData("ID, Boxart URL\r\n1,\"\"", "noHeader")]
    [InlineData("Failed to connect", "noHeader")]
    [InlineData("Name, ID\r\n\"TEST-GAME-1\",\r\nbad", "noRow")]
    public void An_output_that_gives_no_list_has_its_code(string output, string error)
    {
        var listing = MoonlightListCsv.Parse(Ansi.GetBytes(output), Ansi);

        Assert.Equal(error, listing.Error);
        Assert.Empty(listing.Rows);
    }

    // L7
    [Fact]
    public void The_header_alone_is_a_list_of_no_game()
    {
        var listing = Parse(Header);

        Assert.Null(listing.Error);
        Assert.Empty(listing.Rows);
        Assert.Equal(0, listing.Skipped);
    }

    [Fact]
    public void Lines_before_the_header_and_lines_without_a_carriage_return_are_read()
    {
        var listing = MoonlightListCsv.Parse(Ansi.GetBytes("a warning\n" + Header + "\n" + Row("TEST-GAME-1", 1, "") + "\n\n"), Ansi);

        Assert.Equal([1], listing.Rows.Select(row => row.Id));
        Assert.Equal(0, listing.Skipped);
    }

    // M3 and M4
    [Theory]
    [InlineData("\u200BTEST-GAME-1", "?TEST-GAME-1", true)]
    [InlineData("TEST-GAME-1", "TEST-GAME-1", true)]
    [InlineData("TEST zażółć", "TEST zażółć", true)]
    [InlineData("TEST-GAME-\u65E5", "TEST-GAME-?", true)]
    [InlineData("TEST-GAME-1", "TEST-GAME-2", false)]
    [InlineData("\u200BTEST-GAME-1", "?TEST-GAME-2", false)]
    public void A_known_title_is_the_same_when_the_code_page_turns_it_into_the_listed_one(string known, string listed, bool same) =>
        Assert.Equal(same, MoonlightListCsv.IsSameInAnsi(known, listed, Ansi));

    [Fact]
    public void A_row_gives_no_title_and_no_path_in_its_text()
    {
        var row = Assert.Single(Parse(Header, Row("TEST-GAME-SECRET", 1, "file:///C:/TEST-SECRET/1.png")).Rows);

        Assert.DoesNotContain("SECRET", row.ToString(), StringComparison.Ordinal);
    }

    private static string Row(string title, int id, string url) => $"\"{title}\",{id},true,false,false,false,\"{url}\"";

    private static MoonlightListCsv.Listing Parse(params string[] lines) =>
        MoonlightListCsv.Parse(Ansi.GetBytes(string.Join("\r\n", lines) + "\r\n"), Ansi);
}
