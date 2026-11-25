using MediaStation.Core.Install;

namespace MediaStation.Core.Tests;

public class DataRootResolutionTests
{
    private const string Local = @"C:\Users\me\AppData\Local";

    [Fact]
    public void A_missing_file_gives_the_default_data_root()
    {
        var result = DataRootResolution.Resolve(new InstallFile.Missing(), Local);

        Assert.Equal(new DataRootResolution.Resolved(@"C:\Users\me\AppData\Local\MediaStation"), result);
    }

    [Fact]
    public void A_trailing_separator_of_the_local_folder_is_not_doubled()
    {
        var result = DataRootResolution.Resolve(new InstallFile.Missing(), Local + "\\");

        Assert.Equal(new DataRootResolution.Resolved(@"C:\Users\me\AppData\Local\MediaStation"), result);
    }

    [Fact]
    public void The_data_root_field_is_the_data_root()
    {
        var result = Resolve("""{"schemaVersion":1,"dataRoot":"C:\\x\\data","taskName":"T"}""");

        Assert.Equal(new DataRootResolution.Resolved(@"C:\x\data"), result);
    }

    [Fact]
    public void A_unc_data_root_is_accepted()
    {
        var result = Resolve("""{"schemaVersion":1,"dataRoot":"\\\\server\\share\\data"}""");

        Assert.Equal(new DataRootResolution.Resolved(@"\\server\share\data"), result);
    }

    [Theory]
    [InlineData("""{"schemaVersion":1,"future":true}""")]
    [InlineData("""{"schemaVersion":1}""")]
    [InlineData("""{"schemaVersion":1,"taskName":"MediaStation-Update"}""")]
    [InlineData("""{"schemaVersion":1,"taskName":123}""")]
    public void Without_a_data_root_field_the_default_is_used_and_other_fields_are_ignored(string json)
    {
        var result = Resolve(json);

        Assert.Equal(new DataRootResolution.Resolved(@"C:\Users\me\AppData\Local\MediaStation"), result);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("1")]
    [InlineData("null")]
    [InlineData("""{"dataRoot":"C:\\x"}""")]
    [InlineData("""{"schemaVersion":2}""")]
    [InlineData("""{"schemaVersion":"1"}""")]
    [InlineData("""{"schemaVersion":1.5}""")]
    [InlineData("""{"schemaVersion":null}""")]
    [InlineData("""{"schemaVersion":1,"dataRoot":""}""")]
    [InlineData("""{"schemaVersion":1,"dataRoot":"  "}""")]
    [InlineData("""{"schemaVersion":1,"dataRoot":null}""")]
    [InlineData("""{"schemaVersion":1,"dataRoot":5}""")]
    [InlineData("""{"schemaVersion":1,"dataRoot":"data"}""")]
    [InlineData("""{"schemaVersion":1,"dataRoot":"\\data"}""")]
    [InlineData("""{"schemaVersion":1,"dataRoot":"C:data"}""")]
    [InlineData("""{"schemaVersion":1,"dataRoot":"\\\\server"}""")]
    public void An_invalid_file_is_invalid_and_never_falls_back_to_the_default(string json)
    {
        var result = Resolve(json);

        var invalid = Assert.IsType<DataRootResolution.Invalid>(result);
        Assert.False(string.IsNullOrWhiteSpace(invalid.Reason));
    }

    [Fact]
    public void An_unreadable_file_is_invalid_with_the_reason()
    {
        var result = DataRootResolution.Resolve(new InstallFile.Unreadable("locked"), Local);

        var invalid = Assert.IsType<DataRootResolution.Invalid>(result);
        Assert.Contains("locked", invalid.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void The_default_folder_name_is_in_one_place()
    {
        Assert.Equal("MediaStation", DataRootResolution.DefaultFolderName);
    }

    private static DataRootResolution Resolve(string json) => DataRootResolution.Resolve(new InstallFile.Text(json), Local);
}
