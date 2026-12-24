using System.IO;
using MediaStation.App.Supervise;
using MediaStation.Core.Logging;

namespace MediaStation.App.Config;

/// <summary>
/// The last good copy of the config in <c>config\last-good\</c> (AD-24): each file is replaced whole. A file that cannot be written is a
/// <c>lastGoodCopyFailed</c> warning and the other files are copied.
/// </summary>
internal sealed class LastGoodCopy(string configDir, ILog log)
{
    public const string FolderName = "last-good";

    public const string Src = "config";

    public void Write(string fileName, byte[] bytes)
    {
        try
        {
            var folder = Path.Combine(configDir, FolderName);
            Directory.CreateDirectory(folder);
            AtomicFile.WriteAllBytes(Path.Combine(folder, fileName), bytes);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Warn(Src, "lastGoodCopyFailed", new Dictionary<string, object?> { ["file"] = fileName, ["reason"] = ex.GetType().Name });
        }
    }
}
