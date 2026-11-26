using MediaStation.Core.Install;

namespace MediaStation.Core.Tests;

public class DataRootResolutionTests
{
    private const string Local = @"C:\Users\me\AppData\Local";

    [Fact]
    public void A_missing_file_gives_the_default_data_root_and_no_install_info()
    {
        var result = DataRootResolution.Resolve(new InstallFile.Missing(), Local);

        Assert.Equal(new DataRootResolution.Resolved(@"C:\Users\me\AppData\Local\MediaStation"), result);
        Assert.Null(((DataRootResolution.Resolved)result).Install);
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

        Assert.Equal(new DataRootResolution.Resolved(@"C:\x\data", new DataRootResolution.InstallInfo("T")), result);
    }

    [Fact]
    public void A_unc_data_root_is_accepted()
    {
        var result = Resolve("""{"schemaVersion":1,"dataRoot":"\\\\server\\share\\data"}""");

        Assert.Equal(new DataRootResolution.Resolved(@"\\server\share\data", new DataRootResolution.InstallInfo(null)), result);
    }

    [Theory]
    [InlineData("""{"schemaVersion":1,"future":true}""", null)]
    [InlineData("""{"schemaVersion":1}""", null)]
    [InlineData("""{"schemaVersion":1,"taskName":"MediaStation-Update"}""", "MediaStation-Update")]
    [InlineData("""{"schemaVersion":1,"taskName":123}""", null)]
    [InlineData("""{"schemaVersion":1,"taskName":""}""", null)]
    [InlineData("""{"schemaVersion":1,"taskName":"  "}""", null)]
    [InlineData("""{"schemaVersion":1,"taskName":null}""", null)]
    public void Without_a_data_root_field_the_default_is_used_and_the_task_name_is_read_only_when_it_is_a_text(string json, string? taskName)
    {
        var result = Resolve(json);

        Assert.Equal(new DataRootResolution.Resolved(@"C:\Users\me\AppData\Local\MediaStation", new DataRootResolution.InstallInfo(taskName)), result);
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

