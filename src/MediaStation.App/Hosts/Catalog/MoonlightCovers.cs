using System;
using System.IO;
using MediaStation.App.Hosts.Programs;

namespace MediaStation.App.Hosts.Catalog;

/// <summary>
/// The covers of the games in <c>data\images\</c> (AD-26). A file has the name of its content, so the same picture is written once, and MediaStation removes
/// no file from the folder. Only a whole PNG or a JPEG of at most <see cref="MaxBytes"/> goes there (DW-638). A name goes to Core only when it is a bare file name
/// and the file is there.
/// </summary>
internal static class MoonlightCovers
{
    /// <summary>The largest cover, 10 MB.</summary>
    public const int MaxBytes = 10 * 1024 * 1024;

    /// <summary>
    /// The name of <paramref name="image"/> in <paramref name="folder"/>, and whether this call made the file. The name is <c>null</c> for a content that is no
    /// cover and for a failed write.
    /// </summary>
    public static (string? Name, bool Added) Save(string folder, byte[] image)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(image);

        if (!IsCover(image))
        {
            return (null, false);
        }

        var existed = File.Exists(Path.Combine(folder, ProgramRules.IconFile(image)));
        var name = ProgramImages.Save(folder, image);
        return (name, name is not null && !existed);
    }

    // A page of an error is no picture: the signature of PNG or of JPEG. A PNG also needs its last chunk (IEND with its checksum): the client writes its covers
    // as PNG in place, so the kill of `list` at the time limit can leave the first part of one, and the client never loads that file again.
    private static bool IsCover(ReadOnlySpan<byte> image) =>
        image.Length <= MaxBytes
        && (image.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])
            ? image.LastIndexOf((ReadOnlySpan<byte>)[0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82]) >= 0
            : image.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]));

    /// <summary><paramref name="name"/> when it is a bare file name of a file in <paramref name="folder"/>, otherwise <c>null</c>.</summary>
    public static string? Present(string? folder, string? name) =>
        folder is not null
        && name is { Length: > 0 }
        && name == Path.GetFileName(name)
        && File.Exists(Path.Combine(folder, name))
            ? name
            : null;
}
