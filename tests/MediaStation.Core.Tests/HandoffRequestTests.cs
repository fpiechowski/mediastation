using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

public class HandoffRequestTests
{
    [Fact]
    public void The_file_is_named_by_the_pid_of_the_supervisor()
    {
        Assert.Equal("handoff-4242.json", HandoffRequest.FileName(4242));
    }

    [Fact]
    public void A_serialized_request_parses_back_to_the_version()
    {
        var parsed = Assert.IsType<RequestParse<string>.Parsed>(HandoffRequest.Parse(HandoffRequest.Serialize("1.0.1-check.5")));

        Assert.Equal("1.0.1-check.5", parsed.Value);
    }

    [Fact]
    public void The_text_carries_the_schema_version_and_the_version_name_and_no_path()
    {
        Assert.Equal("""{"schemaVersion":1,"version":"1.0.1"}""", HandoffRequest.Serialize("1.0.1"));
    }

    [Theory]
    [InlineData("not json", "notJson")]
    [InlineData("", "notJson")]
    [InlineData("[]", "notAnObject")]
    [InlineData("""{"version":"1.0.1"}""", "badSchemaVersion")]
    [InlineData("""{"schemaVersion":2,"version":"1.0.1"}""", "badSchemaVersion")]
    [InlineData("""{"schemaVersion":"1","version":"1.0.1"}""", "badSchemaVersion")]
    [InlineData("""{"schemaVersion":1}""", "invalidVersionName")]
    [InlineData("""{"schemaVersion":1,"version":5}""", "invalidVersionName")]
    [InlineData("""{"schemaVersion":1,"version":"..\\x"}""", "invalidVersionName")]
    [InlineData("""{"schemaVersion":1,"version":"C:\\i\\1.0.1"}""", "invalidVersionName")]
    [InlineData("""{"schemaVersion":1,"version":"1.0"}""", "invalidVersionName")]
    public void A_text_that_is_not_a_request_gives_the_reason(string text, string reason)
    {
        Assert.Equal(new RequestParse<string>.Invalid(reason), HandoffRequest.Parse(text));
    }

    [Fact]
    public void Other_fields_are_ignored()
    {
        Assert.IsType<RequestParse<string>.Parsed>(HandoffRequest.Parse("""{"schemaVersion":1,"version":"1.0.1","future":true}"""));
    }
}
