using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

/// <summary>The format of the probation file and the decision of the supervisor at its start (AD-17, ticket 14.3, DW-328). Pure: text in, text out, no disk and no clock.</summary>
public class ProbationFileTests
{
    private const string Current = "1.2.3";
    private const string Previous = "1.2.2";

    private static ProbationRead.Parsed Own(string rollbackTo = Previous, int failedStarts = 1) =>
        new(new ProbationRecord(Current, rollbackTo, failedStarts));

    [Fact]
    public void The_file_is_probation_json_with_schema_version_one()
    {
        Assert.Equal("probation.json", ProbationFile.FileName);
        Assert.Equal(1, ProbationFile.SchemaVersion);
    }

    [Fact]
    public void A_record_is_serialized_with_the_four_fields_and_parsed_back()
    {
        var record = new ProbationRecord("1.2.4-beta.1", "1.2.3", 2);

        var text = ProbationFile.Serialize(record);

        Assert.Equal("{\"schemaVersion\":1,\"version\":\"1.2.4-beta.1\",\"rollbackTo\":\"1.2.3\",\"failedStarts\":2}", text);
        Assert.Equal(new RequestParse<ProbationRecord>.Parsed(record), ProbationFile.Parse(text));
    }

    [Fact]
    public void A_file_with_extra_fields_and_a_count_of_zero_is_a_record()
    {
        var parse = ProbationFile.Parse("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":0,\"future\":true}");

        Assert.Equal(new RequestParse<ProbationRecord>.Parsed(new ProbationRecord("1.2.3", "1.2.2", 0)), parse);
    }

    [Theory]
    [InlineData("{ not json", "notJson")]
    [InlineData("", "notJson")]
    [InlineData("[]", "notAnObject")]
    [InlineData("\"text\"", "notAnObject")]
    [InlineData("{\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":0}", "badSchemaVersion")]
    [InlineData("{\"schemaVersion\":2,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":0}", "badSchemaVersion")]
    [InlineData("{\"schemaVersion\":\"1\",\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":0}", "badSchemaVersion")]
    [InlineData("{\"schemaVersion\":1,\"rollbackTo\":\"1.2.2\",\"failedStarts\":0}", "invalidVersionName")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"v1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":0}", "invalidVersionName")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"..\\\\x\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":0}", "invalidVersionName")]
    [InlineData("{\"schemaVersion\":1,\"version\":3,\"rollbackTo\":\"1.2.2\",\"failedStarts\":0}", "invalidVersionName")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"failedStarts\":0}", "invalidRollbackTo")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2\",\"failedStarts\":0}", "invalidRollbackTo")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"rollbackTo\":\"C:\\\\x\",\"failedStarts\":0}", "invalidRollbackTo")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\"}", "badFailedStarts")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":-1}", "badFailedStarts")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":1.5}", "badFailedStarts")]
    [InlineData("{\"schemaVersion\":1,\"version\":\"1.2.3\",\"rollbackTo\":\"1.2.2\",\"failedStarts\":\"2\"}", "badFailedStarts")]
    public void A_text_that_is_no_record_gives_its_reason(string text, string reason)
    {
        Assert.Equal(new RequestParse<ProbationRecord>.Invalid(reason), ProbationFile.Parse(text));
    }

    [Fact]
    public void The_name_of_a_version_keeps_its_case_in_the_record()
    {
        var parse = Assert.IsType<RequestParse<ProbationRecord>.Parsed>(
            ProbationFile.Parse("{\"schemaVersion\":1,\"version\":\"1.2.3-RC.1\",\"rollbackTo\":\"1.2.2-Beta\",\"failedStarts\":1}"));

        Assert.Equal(new ProbationRecord("1.2.3-RC.1", "1.2.2-Beta", 1), parse.Value);
    }

    // The start decision, one test per row of the matrix.

    [Fact]
    public void Only_the_flag_without_a_file_starts_a_probation_with_a_count_of_zero_and_writes_the_file()
    {
        var plan = ProbationStart.Resolve(Previous, Current, new ProbationRead.None());

        Assert.Equal(new ProbationStartPlan(Previous, 0, Write: true, Resumed: false, StaleVersion: null), plan);
    }

    [Fact]
    public void Neither_the_flag_nor_a_file_gives_no_probation_and_no_write()
    {
        var plan = ProbationStart.Resolve(null, Current, new ProbationRead.None());

        Assert.Equal(new ProbationStartPlan(null, 0, Write: false, Resumed: false, StaleVersion: null), plan);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(7)]
    public void The_file_of_the_current_version_without_the_flag_resumes_the_probation_with_its_count(int failedStarts)
    {
        var plan = ProbationStart.Resolve(null, Current, Own(failedStarts: failedStarts));

        Assert.Equal(new ProbationStartPlan(Previous, failedStarts, Write: false, Resumed: true, StaleVersion: null), plan);
    }

    [Fact]
    public void The_flag_and_a_file_with_the_same_version_to_go_back_to_keep_the_count_and_write_nothing()
    {
        var plan = ProbationStart.Resolve(Previous, Current, Own(failedStarts: 2));

        Assert.Equal(new ProbationStartPlan(Previous, 2, Write: false, Resumed: false, StaleVersion: null), plan);
    }

    [Fact]
    public void The_flag_and_a_file_with_another_version_to_go_back_to_let_the_flag_win_with_a_count_of_zero_and_a_new_file()
    {
        var plan = ProbationStart.Resolve(Previous, Current, Own(rollbackTo: "1.2.1", failedStarts: 2));

        Assert.Equal(new ProbationStartPlan(Previous, 0, Write: true, Resumed: false, StaleVersion: null), plan);
    }

    [Fact]
    public void The_versions_are_compared_without_regard_to_case()
    {
        var read = new ProbationRead.Parsed(new ProbationRecord("1.2.3-RC.1", "1.2.2-BETA", 2));

        var withFlag = ProbationStart.Resolve("1.2.2-beta", "1.2.3-rc.1", read);
        var withoutFlag = ProbationStart.Resolve(null, "1.2.3-rc.1", read);

        Assert.Equal(new ProbationStartPlan("1.2.2-beta", 2, Write: false, Resumed: false, StaleVersion: null), withFlag);
        Assert.Equal(new ProbationStartPlan("1.2.2-BETA", 2, Write: false, Resumed: true, StaleVersion: null), withoutFlag);
    }

    [Fact]
    public void The_file_of_another_version_is_stale_and_gives_no_probation_without_the_flag()
    {
        var read = new ProbationRead.Parsed(new ProbationRecord("1.2.4", Current, 0));

        var plan = ProbationStart.Resolve(null, Current, read);

        Assert.Equal(new ProbationStartPlan(null, 0, Write: false, Resumed: false, StaleVersion: "1.2.4"), plan);
    }

    [Fact]
    public void The_file_of_another_version_is_stale_and_the_flag_writes_a_new_file()
    {
        var read = new ProbationRead.Parsed(new ProbationRecord("1.2.4", Current, 2));

        var plan = ProbationStart.Resolve(Previous, Current, read);

        Assert.Equal(new ProbationStartPlan(Previous, 0, Write: true, Resumed: false, StaleVersion: "1.2.4"), plan);
    }

    [Fact]
    public void A_file_that_cannot_be_used_gives_no_probation_without_the_flag_and_a_new_file_with_it()
    {
        var unreadable = new ProbationRead.Unreadable("notJson");

        Assert.Equal(new ProbationStartPlan(null, 0, Write: false, Resumed: false, StaleVersion: null), ProbationStart.Resolve(null, Current, unreadable));
        Assert.Equal(new ProbationStartPlan(Previous, 0, Write: true, Resumed: false, StaleVersion: null), ProbationStart.Resolve(Previous, Current, unreadable));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1.2")]
    [InlineData("C:\\x")]
    public void A_flag_that_is_no_version_name_counts_as_no_flag(string flag)
    {
        Assert.Equal(new ProbationStartPlan(null, 0, Write: false, Resumed: false, StaleVersion: null), ProbationStart.Resolve(flag, Current, new ProbationRead.None()));
        Assert.Equal(new ProbationStartPlan(Previous, 3, Write: false, Resumed: true, StaleVersion: null), ProbationStart.Resolve(flag, Current, Own(failedStarts: 3)));
    }
}
