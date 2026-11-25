using System.IO;
using MediaStation.App.Config;
using MediaStation.Core.Install;

namespace MediaStation.App.Tests;

public class InstallFileReaderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ms-install-reader-" + Guid.NewGuid().ToString("N"));

    public InstallFileReaderTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_path_that_does_not_exist_is_missing()
    {
        Assert.IsType<InstallFile.Missing>(InstallFileReader.Read(Path.Combine(_folder, "install.json")));
    }

    [Fact]
    public void A_folder_that_does_not_exist_is_missing_too()
    {
        Assert.IsType<InstallFile.Missing>(InstallFileReader.Read(Path.Combine(_folder, "no-such-folder", "install.json")));
    }

    [Fact]
    public void A_file_gives_its_text()
    {
        var path = Path.Combine(_folder, "install.json");
        File.WriteAllText(path, """{"schemaVersion":1}""");

        var file = Assert.IsType<InstallFile.Text>(InstallFileReader.Read(path));

        Assert.Equal("""{"schemaVersion":1}""", file.Json);
    }

    [Fact]
    public void A_directory_of_that_name_is_unreadable()
    {
        var path = Path.Combine(_folder, "install.json");
        Directory.CreateDirectory(path);

        Assert.IsType<InstallFile.Unreadable>(InstallFileReader.Read(path));
    }

    [Fact]
    public void A_locked_file_is_unreadable()
    {
        var path = Path.Combine(_folder, "install.json");
        File.WriteAllText(path, "{}");
        using var held = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.IsType<InstallFile.Unreadable>(InstallFileReader.Read(path));
    }

    [Fact]
    public void The_path_is_beside_the_version_folder()
    {
        Assert.Equal(@"C:\inst\install.json", InstallFileReader.PathBesideVersionFolder(@"C:\inst\1.2.3\"));
        Assert.Equal(@"C:\inst\install.json", InstallFileReader.PathBesideVersionFolder(@"C:\inst\1.2.3"));
    }
}
