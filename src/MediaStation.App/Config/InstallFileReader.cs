using System.IO;
using MediaStation.Core.Install;

namespace MediaStation.App.Config;

/// <summary>
/// Reads <c>install.json</c> (AD-17) beside the version folder and turns I/O failures into <see cref="InstallFile"/>; Core gets
/// only the text or the state. A file that is not there is <see cref="InstallFile.Missing"/> (a build run from <c>bin\</c>);
/// anything else that stops the read (a locked file, a directory of that name, no access) is <see cref="InstallFile.Unreadable"/>.
/// </summary>
public static class InstallFileReader
{
    public const string FileName = "install.json";

    /// <summary>The path of <c>install.json</c> for a process that runs from a version folder (<c>baseDirectory</c> ends with a separator or not).</summary>
    public static string PathBesideVersionFolder(string baseDirectory) =>
        Path.GetFullPath(Path.Combine(baseDirectory, "..", FileName));

    public static InstallFile Read(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                return new InstallFile.Unreadable("the path is a directory");
            }

            return new InstallFile.Text(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new InstallFile.Missing();
        }
        catch (Exception ex)
        {
            return new InstallFile.Unreadable(ex.Message);
        }
    }
}
