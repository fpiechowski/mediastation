using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

public class ApplyVersionRequestTests
{
    [Fact]
    public void The_file_has_the_documented_name()
    {
        Assert.Equal("apply-version.request.json", ApplyVersionRequest.FileName);
    }

    [Fact]
    public void A_serialized_request_parses_back_to_the_path()
    {
        var parsed = Assert.IsType<RequestParse<string>.Parsed>(ApplyVersionRequest.Parse(ApplyVersionRequest.Serialize(@"C:\i\1.0.1")));

        Assert.Equal(@"C:\i\1.0.1", parsed.Value);
    }

    [Theory]
    [InlineData("not json", "notJson")]
    [InlineData("1", "notAnObject")]
    [InlineData("""{"path":"C:\\i\\1.0.1"}""", "badSchemaVersion")]
    [InlineData("""{"schemaVersion":3,"path":"C:\\i\\1.0.1"}""", "badSchemaVersion")]
    [InlineData("""{"schemaVersion":1}""", "noPath")]
    [InlineData("""{"schemaVersion":1,"path":""}""", "noPath")]
    [InlineData("""{"schemaVersion":1,"path":"  "}""", "noPath")]
    [InlineData("""{"schemaVersion":1,"path":7}""", "noPath")]
    public void A_text_that_is_not_a_request_gives_the_reason(string text, string reason)
    {
        Assert.Equal(new RequestParse<string>.Invalid(reason), ApplyVersionRequest.Parse(text));
    }
}
