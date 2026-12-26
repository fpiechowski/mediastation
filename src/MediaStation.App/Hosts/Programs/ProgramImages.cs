using System;
using System.IO;
using MediaStation.App.Supervise;

namespace MediaStation.App.Hosts.Programs;

/// <summary>
/// The icons of the program list in <c>data\images\</c> (AD-26, AD-31). A file has the name of its content and is written only when it is not there.
/// MediaStation removes no file from the folder, so a tile keeps its icon.
/// </summary>
internal static class ProgramImages
{
    /// <summary>The file name of <paramref name="png"/> in <paramref name="folder"/>, or <c>null</c> when the file could not be written.</summary>
    public static string? Save(string folder, byte[] png)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(png);

        var name = ProgramRules.IconFile(png);
        var path = Path.Combine(folder, name);
        try
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(folder);
                AtomicFile.WriteAllBytes(path, png);
            }

            return name;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
