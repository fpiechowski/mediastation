using System.Text.Json;
using MediaStation.Core.Install;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 6.2 (AD-32): the rules of an installation that need no I/O.</summary>
public sealed class InstallRulesTests
{
    private const string LocalAppData = @"C:\Users\u\AppData\Local";
    private const string Root = LocalAppData + @"\Programs\MediaStation";

    [Fact]
    public void The_default_installation_is_the_default_folder_with_the_default_task()
    {
        Assert.Equal(Root, InstallDefaults.InstallRoot(LocalAppData + @"\"));
        Assert.True(InstallDefaults.IsDefault(Root, "MediaStation", LocalAppData));
        Assert.True(InstallDefaults.IsDefault(Root.ToUpperInvariant() + @"\", "mediastation", LocalAppData));
    }

    [Theory]
    [InlineData(Root, "MediaStation Test")]
    [InlineData(Root, null)]
    [InlineData(@"D:\MediaStation", "MediaStation")]
    [InlineData(Root + @"\1.0.0", "MediaStation")]
    public void Another_folder_or_task_is_not_the_default_installation(string root, string? taskName)
    {
        Assert.False(InstallDefaults.IsDefault(root, taskName, LocalAppData));
    }

    [Theory]
    [InlineData(null, "MediaStation")]
    [InlineData(@"D:\dane ""łódź""\", "Zadanie Ł")]
    public void Install_json_holds_what_the_reader_of_the_data_root_takes(string? dataRoot, string taskName)
    {
        var text = InstallFileText.Create(dataRoot, taskName);

        var resolved = Assert.IsType<DataRootResolution.Resolved>(DataRootResolution.Resolve(new InstallFile.Text(text), LocalAppData));
        Assert.Equal(dataRoot ?? LocalAppData + @"\MediaStation", resolved.DataRoot);
        Assert.Equal(taskName, resolved.Install?.TaskName);
        using var document = JsonDocument.Parse(text);
        Assert.Equal(
            dataRoot is null ? ["schemaVersion", "taskName"] : ["schemaVersion", "dataRoot", "taskName"],
            document.RootElement.EnumerateObject().Select(property => property.Name));
    }

    [Theory]
    [InlineData("1.2.3", "1.2.3")]
    [InlineData("1.2.3+6c29b0a", "1.2.3")]
    [InlineData("1.2.3-check.1+abc", "1.2.3-check.1")]
    [InlineData("1.2", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void The_own_version_is_the_informational_version_without_its_build_part(string? informational, string? expected)
    {
        Assert.Equal(expected, NewerInstalled.OwnVersion(informational));
    }

    [Theory]
    [InlineData(@"C:\app\2.0.0\MediaStation.exe", true)]
    [InlineData(@"""C:\app\2.0.0\MediaStation.exe""", true)]
    [InlineData(@"C:\app\2.0.0\mediastation.EXE", true)]
    [InlineData(@"C:\app\1.0.0\MediaStation.exe", false)]
    [InlineData(@"C:\app\0.9.0\MediaStation.exe", false)]
    [InlineData(@"C:\app\bin\MediaStation.exe", false)]
    [InlineData(@"C:\app\2.0.0\Other.exe", false)]
    [InlineData("MediaStation.exe", false)]
    [InlineData(null, false)]
    public void Only_a_newer_program_in_a_version_folder_is_a_newer_installation(string? actionPath, bool newer)
    {
        Assert.Equal(newer, NewerInstalled.Is(actionPath, "1.0.0", _ => true));
    }

    [Fact]
    public void A_task_whose_program_is_gone_installs_nothing_newer()
    {
        Assert.False(NewerInstalled.Is(@"C:\app\2.0.0\MediaStation.exe", "1.0.0", _ => false));
    }

    [Theory]
    [InlineData(@"C:\app\1.0.0\MediaStation.exe", true)]
    [InlineData(@"c:\APP\1.0.0-rc.1\mediastation.exe", true)]
    [InlineData(@"C:\app\MediaStation.exe", false)]
    [InlineData(@"C:\app\1.0.0\sub\MediaStation.exe", false)]
    [InlineData(@"C:\app\staging\MediaStation.exe", false)]
    [InlineData(@"C:\app\1.0.0\Other.exe", false)]
    [InlineData(@"C:\app2\1.0.0\MediaStation.exe", false)]
    [InlineData(@"D:\app\1.0.0\MediaStation.exe", false)]
    [InlineData(null, false)]
    public void Only_the_program_of_a_version_folder_of_the_root_is_its_own_process(string? exePath, bool own)
    {
        Assert.Equal(own, OwnProcesses.IsOwn(@"C:\app\", exePath));
    }

    [Fact]
    public void An_empty_install_root_owns_no_process()
    {
        Assert.False(OwnProcesses.IsOwn("", @"\1.0.0\MediaStation.exe"));
    }

    [Theory]
    [InlineData(true, "--supervise")]
    [InlineData(true, "--supervise", "--rollback-to", "1.0.0")]
    [InlineData(false)]
    [InlineData(false, "--smoke")]
    [InlineData(false, "--apply-version", "--supervise")]
    public void A_supervisor_is_known_by_its_first_argument(bool supervisor, params string[] arguments)
    {
        Assert.Equal(supervisor, OwnProcesses.IsSupervisor(arguments));
    }

    [Fact]
    public void A_process_whose_arguments_cannot_be_read_counts_as_a_supervisor()
    {
        Assert.True(OwnProcesses.IsSupervisor(null));
    }
}
