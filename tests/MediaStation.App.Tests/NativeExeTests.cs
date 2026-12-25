using System.IO;
using MediaStation.App.Hosts.Native;

namespace MediaStation.App.Tests;

/// <summary>Ticket 2.5 (E02-REQ-19, E02-REQ-21, DW-390, INV-7): the file that the start of a <c>native</c> entry would run.</summary>
public class NativeExeTests
{
    private static readonly string[] Folders = [@"C:\app", @"C:\Windows\System32", @"C:\tools"];

    private static string? Find(string exe, params string[] files) =>
        NativeExe.Find(exe, Folders, path => files.Contains(path, StringComparer.OrdinalIgnoreCase));

    [Theory]
    [InlineData(@"C:\Plex\Plex.exe", @"C:\Plex\Plex.exe")]
    [InlineData(@"C:\Plex\..\Plex\Plex.exe", @"C:\Plex\Plex.exe")]
    [InlineData(@"C:\Plex\Plex", @"C:\Plex\Plex.exe")]
    public void A_rooted_path_is_not_searched_in_the_folders(string exe, string expected)
    {
        Assert.Equal(expected, Find(exe, @"C:\Plex\Plex.exe"), ignoreCase: true);
        Assert.Null(Find(exe, @"C:\app\Plex.exe"));
    }

    [Theory]
    [InlineData("notepad.exe")]
    [InlineData("notepad")]
    public void A_bare_name_is_found_in_the_first_folder_that_has_it(string exe)
    {
        Assert.Equal(
            @"C:\Windows\System32\notepad.exe",
            Find(exe, @"C:\tools\notepad.exe", @"C:\Windows\System32\notepad.exe"),
            ignoreCase: true);
    }

    [Fact]
    public void The_name_as_it_is_wins_over_the_name_with_exe()
    {
        Assert.Equal(@"C:\app\tool", Find("tool", @"C:\app\tool", @"C:\app\tool.exe"), ignoreCase: true);
    }

    [Fact]
    public void A_relative_path_is_found_under_the_folders()
    {
        Assert.Equal(@"C:\tools\sub\a.exe", Find(@"sub\a.exe", @"C:\tools\sub\a.exe"), ignoreCase: true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("missing.exe")]
    public void A_name_without_a_file_gives_null(string exe)
    {
        Assert.Null(Find(exe, @"C:\app\other.exe"));
    }

    [Theory]
    [InlineData("notepad.exe")]
    [InlineData("notepad")]
    public void A_program_of_windows_is_found_by_its_name(string exe)
    {
        var found = NativeExe.Find(exe);

        Assert.NotNull(found);
        Assert.EndsWith("notepad.exe", found, StringComparison.OrdinalIgnoreCase);
        Assert.True(Path.IsPathFullyQualified(found));
    }

    [Fact]
    public void Only_a_missing_file_or_a_folder_says_that_there_is_no_file()
    {
        var folder = Directory.CreateTempSubdirectory("ms-native-exe-");
        try
        {
            var file = Path.Combine(folder.FullName, "program.exe");
            File.WriteAllText(file, "");

            Assert.True(NativeExe.IsFile(file));
            Assert.False(NativeExe.IsFile(Path.Combine(folder.FullName, "gone.exe")));
            Assert.False(NativeExe.IsFile(Path.Combine(folder.FullName, "gone", "program.exe")));
            Assert.False(NativeExe.IsFile(folder.FullName));

            // A path that the system cannot read at all counts as present: the check never hides a tile it does not know about.
            Assert.True(NativeExe.IsFile("C:\\a\0b.exe"));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
