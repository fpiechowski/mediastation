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
    [InlineData("where.exe")]
    [InlineData("where")]
    public void A_bare_name_is_found_in_the_first_folder_that_has_it(string exe)
    {
        Assert.Equal(
            @"C:\Windows\System32\where.exe",
            Find(exe, @"C:\tools\where.exe", @"C:\Windows\System32\where.exe"),
            ignoreCase: true);
    }

    [Fact]
    public void A_bare_name_without_an_extension_is_searched_only_with_exe()
    {
        Assert.Equal(@"C:\tools\tool.exe", Find("tool", @"C:\app\tool", @"C:\tools\tool.exe"), ignoreCase: true);
        Assert.Null(Find("tool", @"C:\app\tool"));
    }

    [Fact]
    public void A_path_without_an_extension_is_tried_as_it_is_first()
    {
        Assert.Equal(@"C:\Plex\Plex", Find(@"C:\Plex\Plex", @"C:\Plex\Plex", @"C:\Plex\Plex.exe"), ignoreCase: true);
    }

    [Fact]
    public void A_file_for_sure_wins_over_a_candidate_that_cannot_be_read()
    {
        // The first folder is a share that does not answer.
        static bool? IsFile(string path, string? file) => path.StartsWith(@"C:\app", StringComparison.OrdinalIgnoreCase)
            ? null
            : string.Equals(path, file, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(@"C:\tools\tool.exe", NativeExe.Find("tool.exe", Folders, path => IsFile(path, @"C:\tools\tool.exe")), ignoreCase: true);
        Assert.Equal(@"C:\app\tool.exe", NativeExe.Find("tool.exe", Folders, path => IsFile(path, null)), ignoreCase: true);
    }

    [Fact]
    public void The_folders_of_PATH_close_the_search_without_quotes()
    {
        var folders = NativeExe.SearchFolders(@"C:\one; ""C:\two words"" ;;");

        // The whole list, in the order of CreateProcess: another order would find another file than the start runs.
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Assert.Equal(
            [AppContext.BaseDirectory, Environment.CurrentDirectory, Environment.SystemDirectory, Path.Combine(windows, "System"), windows, @"C:\one", @"C:\two words"],
            folders);
    }

    // `dotnet` runs these tests, so it is on PATH and in none of the other folders.
    [Theory]
    [InlineData("dotnet.exe")]
    [InlineData("dotnet")]
    public void A_program_of_a_PATH_folder_is_found_by_its_name(string exe)
    {
        Assert.EndsWith("dotnet.exe", NativeExe.Find(exe), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_relative_path_is_found_under_the_folders()
    {
        Assert.Equal(@"C:\tools\sub\a.exe", Find(@"sub\a.exe", @"C:\tools\sub\a.exe"), ignoreCase: true);
    }

    // INV-7: `Process.Start` cuts the spaces at the ends and takes a value that is already in quotes, so such a configuration starts today.
    [Theory]
    [InlineData(" where.exe ", @"C:\Windows\System32\where.exe")]
    [InlineData("\"where.exe\"", @"C:\Windows\System32\where.exe")]
    [InlineData(@"  C:\Plex\Plex.exe", @"C:\Plex\Plex.exe")]
    [InlineData(" \"C:\\Plex\\Plex.exe\" ", @"C:\Plex\Plex.exe")]
    public void Spaces_and_quotes_around_the_value_are_not_part_of_the_name(string exe, string expected)
    {
        Assert.Equal(expected, Find(exe, @"C:\Windows\System32\where.exe", @"C:\Plex\Plex.exe"), ignoreCase: true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"")]
    [InlineData("\"\"")]
    [InlineData("missing.exe")]
    public void A_name_without_a_file_gives_null(string exe)
    {
        Assert.Null(Find(exe, @"C:\app\other.exe"));
    }

    [Theory]
    [InlineData("where.exe")]
    [InlineData("where")]
    public void A_program_of_windows_is_found_by_its_name(string exe)
    {
        var found = NativeExe.Find(exe);

        Assert.NotNull(found);
        Assert.EndsWith("where.exe", found, StringComparison.OrdinalIgnoreCase);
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

            // No file can have such a name; a bad entry in PATH must not make each missing program look present.
            Assert.False(NativeExe.IsFile(@"C:\bad|folder\program.exe"));

            // Nothing is known about a share that does not answer, or about a path that the system cannot read at all.
            const string share = @"\\localhost\mediastation-no-such-share\program.exe";
            Assert.IsType<IOException>(Record.Exception(() => File.GetAttributes(share)));
            Assert.Null(NativeExe.IsFile(share));
            Assert.Null(NativeExe.IsFile("C:\\a\0b.exe"));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
