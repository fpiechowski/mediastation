using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

public class VersionFolderTests
{
    [Theory]
    [InlineData("1.0.0")]
    [InlineData("0.0.1")]
    [InlineData("12.345.6789")]
    [InlineData("1.0.0-check.20261126")]
    [InlineData("1.0.0-rc.1")]
    [InlineData("1.0.0-A-b.9")]
    public void A_version_folder_name_is_three_numbers_and_an_optional_suffix(string name)
    {
        Assert.True(VersionFolder.IsValidName(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1.0")]
    [InlineData("1.0.0.0")]
    [InlineData("v1.0.0")]
    [InlineData("1.0.0-")]
    [InlineData("1.0.0+build")]
    [InlineData("1.0.0 ")]
    [InlineData("1.0.0\n")]
    [InlineData(@"..\1.0.0")]
    [InlineData("1.0.0/x")]
    [InlineData("abc")]
    [InlineData("..")]
    [InlineData("١.٢.٣")]
    public void Anything_else_is_not(string? name)
    {
        Assert.False(VersionFolder.IsValidName(name));
    }

    [Fact]
    public void The_exe_name_is_the_one_of_the_package()
    {
        Assert.Equal("MediaStation.exe", VersionFolder.ExeName);
    }
}
