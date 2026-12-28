using System.Text.Json.Nodes;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Moonlight;

namespace MediaStation.Core.Tests;

/// <summary>
/// The rules to find Moonlight (AD-29) and <c>moonlight.program</c> of <c>preferences.json</c> (AD-25). All paths are made up.
/// </summary>
public class MoonlightProgramTests
{
    private const string Chosen = @"C:\Test\Chosen\Moonlight.exe";
    private const string Configured = @"C:\Test\Configured\Moonlight.exe";
    private const string Machine = @"C:\Test\Machine\Moonlight.exe";
    private const string User = @"C:\Test\User\Moonlight.exe";
    private const string Default = @"C:\Test\Default\Moonlight.exe";

    [Fact]
    public void The_search_goes_from_the_choice_to_the_default_folder()
    {
        var candidates = MoonlightProgramRules.Candidates(Chosen, Configured, [Machine, User], Default);

        Assert.Equal(
            [
                (Chosen, MoonlightProgramSource.Choice),
                (Configured, MoonlightProgramSource.Settings),
                (Machine, MoonlightProgramSource.Apps),
                (User, MoonlightProgramSource.Apps),
                (Default, MoonlightProgramSource.Default),
            ],
            candidates.Select(candidate => (candidate.Path, candidate.Source)));
    }

    [Fact]
    public void A_path_that_stands_twice_counts_at_its_first_place()
    {
        var candidates = MoonlightProgramRules.Candidates(null, " \"C:/Test/Default/Moonlight.exe\" ", [Default.ToUpperInvariant()], Default);

        var candidate = Assert.Single(candidates);
        Assert.Equal((Default, MoonlightProgramSource.Settings), (candidate.Path, candidate.Source));
        Assert.DoesNotContain("Test", candidate.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("6.1.0", MoonlightProgramState.Outdated)]
    [InlineData("6.1.9.9", MoonlightProgramState.Outdated)]
    [InlineData("6.2.0", MoonlightProgramState.Found)]
    [InlineData("10.0", MoonlightProgramState.Found)]
    [InlineData(null, MoonlightProgramState.Found)]
    [InlineData("test", MoonlightProgramState.Found)]
    public void A_version_below_6_2_0_is_outdated(string? version, MoonlightProgramState state) =>
        Assert.Equal(state, MoonlightProgramRules.StateOf(version));

    [Theory]
    [InlineData("Moonlight", true)]
    [InlineData(" Moonlight ", true)]
    [InlineData("Moonlight Internet Streaming", false)]
    [InlineData(null, false)]
    public void Only_the_product_Moonlight_is_Moonlight(string? productName, bool expected) =>
        Assert.Equal(expected, MoonlightProgramRules.IsMoonlight(productName));

    [Fact]
    public void A_shown_version_has_three_parts_at_most()
    {
        Assert.Equal("6.1.0", MoonlightProgramRules.Text(new Version(6, 1, 0, 0)));
        Assert.Equal("6.2", MoonlightProgramRules.Text(new Version(6, 2)));
        Assert.Null(MoonlightProgramRules.Text(null));
    }

    [Fact]
    public void The_reader_takes_a_full_path_to_an_exe()
    {
        var read = PreferencesReader.Read(Json("""{ "moonlight": { "program": "C:\\Test\\Chosen\\Moonlight.exe" } }"""), hasTechnicalFile: true);

        Assert.Equal(Chosen, read.Preferences!.MoonlightProgram);
        Assert.Empty(read.Ignored);
        Assert.DoesNotContain("Test", read.Preferences.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "moonlight": "test" }""", "$.moonlight")]
    [InlineData("""{ "moonlight": { "program": 1 } }""", "$.moonlight.program")]
    [InlineData("""{ "moonlight": { "program": "Moonlight.exe" } }""", "$.moonlight.program")]
    [InlineData("""{ "moonlight": { "program": "C:\\Test\\Moonlight.lnk" } }""", "$.moonlight.program")]
    public void The_reader_ignores_a_bad_value(string file, string path)
    {
        var read = PreferencesReader.Read(Json(file), hasTechnicalFile: true);

        Assert.Null(read.Preferences!.MoonlightProgram);
        Assert.Equal([path], read.Ignored);
    }

    [Theory]
    [InlineData("""{ "moonlight": { "other": 1 }, "userName": "test" }""")]
    [InlineData("""{ "moonlight": 1, "userName": "test" }""")]
    public void The_reducer_writes_the_program_and_keeps_the_rest(string file)
    {
        var changed = SettingsReducer.Apply(Json(file), new MoonlightProgramPreference(Chosen));

        Assert.Equal(Chosen, changed["moonlight"]!["program"]!.GetValue<string>());
        Assert.Equal("test", changed["userName"]!.GetValue<string>());
        if (file.Contains("other", StringComparison.Ordinal))
        {
            Assert.Equal(1, changed["moonlight"]!["other"]!.GetValue<int>());
        }
    }

    [Fact]
    public void The_entry_of_the_website_takes_a_free_id()
    {
        var link = AppRegistry.LinkEntry(new AppsConfig([new WebApp("moonlight-link", AppCategory.Game, "Test", "test.png", "test", BrowserKind.Edge, 9222)]));

        Assert.Equal(("moonlight-link-2", MoonlightProgramRules.DownloadUrl), (link.Id, link.Url));
    }

    [Fact]
    public void The_entry_of_the_game_session_takes_a_free_id()
    {
        var session = AppRegistry.SessionEntry([new WebApp("moonlight-session", AppCategory.Game, "Test", "test.png", "test", BrowserKind.Edge, 9222)]);

        Assert.Equal(("moonlight-session-2", true), (session.Id, session.IsSession));
    }

    private static JsonObject Json(string text) => (JsonObject)JsonNode.Parse(text)!;
}
