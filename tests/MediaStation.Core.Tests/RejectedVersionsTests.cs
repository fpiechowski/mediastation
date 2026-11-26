using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>The list of rejected versions (AD-17, ticket 11.12): the format shared by the supervisor and the Updater.</summary>
public class RejectedVersionsTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 26, 10, 11, 12, 345, TimeSpan.FromHours(1));

    private static IReadOnlyList<RejectedVersion> Parsed(string text) =>
        Assert.IsType<RequestParse<IReadOnlyList<RejectedVersion>>.Parsed>(RejectedVersions.Parse(text)).Value;

    private static string InvalidReason(string text) =>
        Assert.IsType<RequestParse<IReadOnlyList<RejectedVersion>>.Invalid>(RejectedVersions.Parse(text)).Reason;

    [Fact]
    public void The_file_has_its_name_and_a_schema_version_of_one()
    {
        Assert.Equal("rejected-versions.json", RejectedVersions.FileName);
        Assert.Equal(1, RejectedVersions.SchemaVersion);
    }

    [Fact]
    public void An_empty_list_serializes_and_parses_back_to_an_empty_list()
    {
        var text = RejectedVersions.Serialize([]);

        Assert.Equal("{\"schemaVersion\":1,\"versions\":[]}", text);
        Assert.Empty(Parsed(text));
    }

    [Fact]
    public void An_entry_is_written_with_the_time_in_utc_and_read_back_unchanged()
    {
        var list = RejectedVersions.Add([], "1.2.3", At, failedStarts: 3);

        var text = RejectedVersions.Serialize(list);

        Assert.Equal(
            "{\"schemaVersion\":1,\"versions\":[{\"version\":\"1.2.3\",\"rejectedAt\":\"2026-11-26T09:11:12.345Z\",\"reason\":\"notReady\",\"failedStarts\":3}]}",
            text);
        var entry = Assert.Single(Parsed(text));
        Assert.Equal(("1.2.3", "notReady", 3), (entry.Version, entry.Reason, entry.FailedStarts));
        Assert.Equal(At.UtcDateTime, entry.RejectedAt.UtcDateTime);
    }

    [Fact]
    public void A_version_on_the_list_is_not_added_again_in_any_case_and_keeps_its_first_entry()
    {
        var first = RejectedVersions.Add([], "1.2.3-RC.1", At, 3);

        var again = RejectedVersions.Add(first, "1.2.3-rc.1", At.AddHours(1), 5);

        Assert.Same(first, again);
        Assert.Equal(3, Assert.Single(again).FailedStarts);
    }

    [Fact]
    public void Another_version_is_appended_after_the_existing_ones()
    {
        var list = RejectedVersions.Add(RejectedVersions.Add([], "1.2.3", At, 3), "1.2.4", At, 3);

        Assert.Equal(["1.2.3", "1.2.4"], list.Select(entry => entry.Version));
        Assert.True(RejectedVersions.Contains(list, "1.2.4"));
        Assert.False(RejectedVersions.Contains(list, "1.2.5"));
    }

    [Theory]
    [InlineData("", "notJson")]
    [InlineData("{ not json", "notJson")]
    [InlineData("[]", "notAnObject")]
    [InlineData("{}", "badSchemaVersion")]
    [InlineData("{\"schemaVersion\":2,\"versions\":[]}", "badSchemaVersion")]
    [InlineData("{\"schemaVersion\":\"1\",\"versions\":[]}", "badSchemaVersion")]
    [InlineData("{\"schemaVersion\":1}", "badVersions")]
    [InlineData("{\"schemaVersion\":1,\"versions\":{}}", "badVersions")]
    [InlineData("{\"schemaVersion\":1,\"versions\":[1]}", "badEntry")]
    [InlineData("{\"schemaVersion\":1,\"versions\":[{\"version\":\"..\",\"rejectedAt\":\"2026-11-26T09:11:12Z\",\"reason\":\"notReady\",\"failedStarts\":3}]}", "badEntry")]
    [InlineData("{\"schemaVersion\":1,\"versions\":[{\"version\":\"1.2.3\",\"rejectedAt\":\"yesterday\",\"reason\":\"notReady\",\"failedStarts\":3}]}", "badEntry")]
    [InlineData("{\"schemaVersion\":1,\"versions\":[{\"version\":\"1.2.3\",\"rejectedAt\":\"2026-11-26T09:11:12Z\",\"failedStarts\":3}]}", "badEntry")]
    [InlineData("{\"schemaVersion\":1,\"versions\":[{\"version\":\"1.2.3\",\"rejectedAt\":\"2026-11-26T09:11:12Z\",\"reason\":\"notReady\",\"failedStarts\":\"3\"}]}", "badEntry")]
    public void A_text_that_is_not_a_list_gives_the_reason(string text, string reason)
    {
        Assert.Equal(reason, InvalidReason(text));
    }
}
