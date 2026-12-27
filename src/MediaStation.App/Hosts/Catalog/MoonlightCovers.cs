using System;
using System.IO;
using MediaStation.App.Hosts.Programs;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// The covers of the games in <c>data\images\</c> (AD-26). A file has the name of its content, so the same picture is written once, and MediaStation removes
/// no file from the folder. A name goes to Core only when it is a bare file name and the file is there.
/// </summary>
internal static class MoonlightCovers
{
    /// <summary>The name of <paramref name="image"/> in <paramref name="folder"/>, or <c>null</c> when it could not be written, and whether this call made the file.</summary>
    public static (string? Name, bool Added) Save(string folder, byte[] image)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(image);

        var existed = File.Exists(Path.Combine(folder, ProgramRules.IconFile(image)));
        var name = ProgramImages.Save(folder, image);
        return (name, name is not null && !existed);
    }

    /// <summary><paramref name="name"/> when it is a bare file name of a file in <paramref name="folder"/>, otherwise <c>null</c>.</summary>
    public static string? Present(string? folder, string? name) =>
        folder is not null
        && name is { Length: > 0 }
        && name == Path.GetFileName(name)
        && File.Exists(Path.Combine(folder, name))
            ? name
            : null;
}
