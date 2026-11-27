using System.IO;
using System.Text;

namespace MediaStation.App.Supervise;

/// <summary>
/// The atomic write of a small file in the data root (ticket 11.19): the text goes to <c>&lt;path&gt;.tmp</c> first, then a move over the final name,
/// so a reader or a watcher sees the final name only with the whole text. <see cref="ApplyVersionRequestWatcher"/> relies on the <c>.tmp</c> suffix.
/// The directory of <paramref name="path"/> must exist.
/// </summary>
internal static class AtomicFile
{
    public static void WriteAllText(string path, string text)
    {
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(temporary, path, overwrite: true);
    }
}
