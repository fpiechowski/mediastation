using MediaStation.Core.Supervise;

namespace MediaStation.Core.Tests;

public class ApplyVersionTargetTests
{
    private static readonly InstallContext Install = new(@"C:\i", "1.0.0", "T");

    private static ApplyVersionTarget Resolve(string path, InstallContext? install = null, Func<string, bool>? exists = null, bool rejectCurrent = true) =>
        ApplyVersionTarget.Resolve(path, install ?? Install, exists ?? (_ => true), rejectCurrent);

    [Theory]
    [InlineData(@"C:\i\1.0.1")]
    [InlineData(@"C:/i/1.0.1\")]
    [InlineData(@"c:\I\1.0.1")]
    [InlineData(@"C:\i\1.0.1\")]
    public void A_version_folder_directly_in_the_install_root_with_an_exe_is_accepted(string path)
    {
        var accepted = Assert.IsType<ApplyVersionTarget.Accepted>(Resolve(path));

        Assert.Equal("1.0.1", accepted.Version);
        Assert.Equal(@"\1.0.1", accepted.VersionDir[^6..]);
        Assert.EndsWith(@"\1.0.1\MediaStation.exe", accepted.ExePath, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_accepted_paths_use_backslashes_and_no_trailing_separator()
    {
        var accepted = Assert.IsType<ApplyVersionTarget.Accepted>(Resolve(@"C:/i/1.0.1\"));

        Assert.Equal(@"C:\i\1.0.1", accepted.VersionDir);
        Assert.Equal(@"C:\i\1.0.1\MediaStation.exe", accepted.ExePath);
    }

    [Fact]
    public void The_exe_is_looked_up_under_the_version_folder()
    {
        string? asked = null;

        Resolve(@"C:\i\1.0.1", exists: path =>
        {
            asked = path;
            return true;
        });

        Assert.Equal(@"C:\i\1.0.1\MediaStation.exe", asked);
    }

    [Fact]
    public void An_install_root_with_a_trailing_separator_is_the_same_root()
    {
        Assert.IsType<ApplyVersionTarget.Accepted>(Resolve(@"C:\i\1.0.1", new InstallContext(@"C:\i\", "1.0.0", "T")));
    }

    [Theory]
    [InlineData(@"i\1.0.1", ApplyVersionTarget.NotAbsolute)]
    [InlineData(@"1.0.1", ApplyVersionTarget.NotAbsolute)]
    [InlineData(@"\i\1.0.1", ApplyVersionTarget.NotAbsolute)]
    [InlineData(@"C:\j\1.0.1", ApplyVersionTarget.NotInInstallRoot)]
    [InlineData(@"C:\i\x\1.0.1", ApplyVersionTarget.NotInInstallRoot)]
    [InlineData(@"C:\i\..\i\1.0.1", ApplyVersionTarget.NotInInstallRoot)]
    [InlineData(@"C:\i\.\1.0.1", ApplyVersionTarget.NotInInstallRoot)]
    [InlineData(@"C:\i\1.0.1\..\1.0.2", ApplyVersionTarget.NotInInstallRoot)]
    [InlineData(@"C:\1.0.1", ApplyVersionTarget.NotInInstallRoot)]
    [InlineData(@"C:\i", ApplyVersionTarget.NotInInstallRoot)]
    [InlineData(@"C:\i\abc", ApplyVersionTarget.InvalidVersionName)]
    [InlineData(@"C:\i\1.0", ApplyVersionTarget.InvalidVersionName)]
    [InlineData(@"C:\i\1.0.0", ApplyVersionTarget.SameVersion)]
    [InlineData(@"c:\I\1.0.0", ApplyVersionTarget.SameVersion)]
    public void A_target_outside_the_rules_is_rejected_with_the_reason(string path, string reason)
    {
        Assert.Equal(new ApplyVersionTarget.Rejected(reason), Resolve(path));
    }

    [Fact]
    public void A_folder_without_the_exe_is_rejected()
    {
        Assert.Equal(new ApplyVersionTarget.Rejected(ApplyVersionTarget.NoExe), Resolve(@"C:\i\9.9.9", exists: _ => false));
    }

    [Fact]
    public void Without_an_install_nothing_is_accepted()
    {
        Assert.Equal(new ApplyVersionTarget.Rejected(ApplyVersionTarget.NotInstalled), ApplyVersionTarget.Resolve(@"C:\i\1.0.1", null, _ => true));
    }

    [Fact]
    public void The_current_version_is_accepted_when_the_caller_does_not_know_it()
    {
        var accepted = Assert.IsType<ApplyVersionTarget.Accepted>(Resolve(@"C:\i\1.0.0", rejectCurrent: false));

        Assert.Equal("1.0.0", accepted.Version);
    }

    [Fact]
    public void The_exe_is_not_looked_up_for_a_target_that_is_already_rejected()
    {
        var asked = false;

        Resolve(@"C:\j\1.0.1", exists: _ =>
        {
            asked = true;
            return true;
        });

        Assert.False(asked);
    }
}
