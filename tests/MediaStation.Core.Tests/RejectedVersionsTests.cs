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
    public void A_version_on_the_list_is_not_added_again_in_any_case_and_its_entry_is_replaced_in_the_same_place()
    {
        var first = RejectedVersions.Add(RejectedVersions.Add([], "1.2.3-RC.1", At, 3), "2.0.0", At, 3);

        var again = RejectedVersions.Add(first, "1.2.3-rc.1", At.AddHours(1), 5, RejectedVersions.ConfigErrors);

        Assert.Equal(2, again.Count);
        Assert.Equal(["1.2.3-rc.1", "2.0.0"], again.Select(entry => entry.Version));
        Assert.Equal(("1.2.3-rc.1", At.AddHours(1), RejectedVersions.ConfigErrors, 5), (again[0].Version, again[0].RejectedAt, again[0].Reason, again[0].FailedStarts));
        Assert.Equal(RejectedVersions.NotReady, again[1].Reason);
        // The list that went in is not changed.
        Assert.Equal(RejectedVersions.NotReady, first[0].Reason);
    }

    [Fact]
    public void The_reason_config_errors_is_written_and_read_back_and_not_ready_stays_the_default()
    {
        var list = RejectedVersions.Add(RejectedVersions.Add([], "1.2.3", At, 3, RejectedVersions.ConfigErrors), "1.2.4", At, 3);

        var read = Parsed(RejectedVersions.Serialize(list));

        Assert.Equal("configErrors", RejectedVersions.ConfigErrors);
        Assert.Equal(["configErrors", "notReady"], read.Select(entry => entry.Reason));
    }

    private static readonly DateTimeOffset Written = new(2026, 11, 29, 8, 0, 0, TimeSpan.Zero);

    private static RejectedVersion Entry(string version, string reason, DateTimeOffset rejectedAt) => new(version, rejectedAt, reason, 3);

    [Fact]
    public void ClearOnReady_removes_the_entry_of_the_running_version_in_any_case_and_with_any_reason()
    {
        var list = new[] { Entry("1.2.3-RC.1", RejectedVersions.NotReady, Written), Entry("2.0.0", RejectedVersions.NotReady, Written) };

        var cleared = RejectedVersions.ClearOnReady(list, "1.2.3-rc.1", configWrittenAt: null);

        Assert.Equal(["2.0.0"], cleared.Kept.Select(entry => entry.Version));
        var removed = Assert.Single(cleared.Removed);
        Assert.Equal(("1.2.3-RC.1", RejectedVersions.VersionReady), (removed.Entry.Version, removed.Reason));
    }

    [Fact]
    public void ClearOnReady_removes_a_config_errors_entry_rejected_before_the_newest_config_write()
    {
        var list = new[] { Entry("1.2.5", RejectedVersions.ConfigErrors, Written) };

        var cleared = RejectedVersions.ClearOnReady(list, "1.2.3", Written.AddSeconds(1));

        Assert.Empty(cleared.Kept);
        var removed = Assert.Single(cleared.Removed);
        Assert.Equal(("1.2.5", RejectedVersions.ConfigChanged), (removed.Entry.Version, removed.Reason));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void ClearOnReady_keeps_a_config_errors_entry_rejected_at_or_after_the_newest_config_write(int secondsAfterRejection)
    {
        var list = new[] { Entry("1.2.5", RejectedVersions.ConfigErrors, Written) };

        var cleared = RejectedVersions.ClearOnReady(list, "1.2.3", Written.AddSeconds(secondsAfterRejection));

        Assert.Single(cleared.Kept);
        Assert.Empty(cleared.Removed);
    }

    [Fact]
    public void ClearOnReady_without_a_config_time_applies_only_the_rule_of_the_running_version()
    {
        var list = new[] { Entry("1.2.3", RejectedVersions.ConfigErrors, Written), Entry("1.2.5", RejectedVersions.ConfigErrors, Written) };

        var cleared = RejectedVersions.ClearOnReady(list, "1.2.3", configWrittenAt: null);

        Assert.Equal(["1.2.5"], cleared.Kept.Select(entry => entry.Version));
        Assert.Equal(RejectedVersions.VersionReady, Assert.Single(cleared.Removed).Reason);
    }

    [Fact]
    public void ClearOnReady_keeps_a_not_ready_entry_of_another_version_whatever_the_config_time()
    {
        var list = new[] { Entry("2.0.0", RejectedVersions.NotReady, Written) };

        var cleared = RejectedVersions.ClearOnReady(list, "1.2.3", Written.AddDays(30));

        Assert.Single(cleared.Kept);
        Assert.Empty(cleared.Removed);
    }

    [Fact]
    public void ClearOnReady_after_a_repair_removes_every_config_errors_entry_and_keeps_not_ready()
    {
        var list = new[]
        {
            Entry("1.2.5", RejectedVersions.ConfigErrors, Written),
            Entry("2.0.0", RejectedVersions.NotReady, Written),
            Entry("1.2.6", RejectedVersions.ConfigErrors, Written),
        };

        var cleared = RejectedVersions.ClearOnReady(list, "1.2.3", Written.AddDays(-1), configRecovered: true);

        Assert.Equal(["2.0.0"], cleared.Kept.Select(entry => entry.Version));
        Assert.Equal([("1.2.5", "configRecovered"), ("1.2.6", "configRecovered")], cleared.Removed.Select(removed => (removed.Entry.Version, removed.Reason)));
    }

    [Fact]
    public void ClearOnReady_of_an_empty_list_is_empty()
    {
        var cleared = RejectedVersions.ClearOnReady([], "1.2.3", Written);

        Assert.Empty(cleared.Kept);
        Assert.Empty(cleared.Removed);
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
