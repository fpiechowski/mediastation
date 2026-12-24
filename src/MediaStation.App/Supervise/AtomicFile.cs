using System.IO;
using System.Text;

namespace MediaStation.App.Supervise;

/// <summary>
/// The atomic write of a small file in the data root (ticket 11.19): the bytes go to <c>&lt;path&gt;.tmp</c> with a flush to disk (DW-576), then a move
/// over the final name, so a reader or a watcher sees the final name only with the whole content, also after a power loss.
/// <see cref="ApplyVersionRequestWatcher"/> relies on the <c>.tmp</c> suffix. The directory of <paramref name="path"/> must exist.
/// </summary>
internal static class AtomicFile
{
    public static void WriteAllText(string path, string text) =>
        WriteAllBytes(path, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text));

    public static void WriteAllBytes(string path, byte[] bytes) => File.Move(WriteTemporary(path, bytes), path, overwrite: true);

    /// <summary>Writes <c>&lt;path&gt;.tmp</c>, flushes it to disk and returns its name. The caller puts it in place of <paramref name="path"/>.</summary>
    public static string WriteTemporary(string path, byte[] bytes)
    {
        var temporary = TemporaryPath(path);
        using var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
        return temporary;
    }

    public static string TemporaryPath(string path) => path + ".tmp";
}
