using System;
using System.IO;
using System.Text;
using MediaStation.Core.Ports;

namespace MediaStation.App.Calibration;

/// <summary>
/// <see cref="IInputConfigFile"/> for the real <c>input.json</c> (<c>--calibrate-input --pick-keyboard</c>): the text goes to
/// <c>&lt;path&gt;.tmp</c> first (UTF-8 without BOM), then <see cref="File.Replace(string, string, string?)"/> swaps it in and leaves the previous
/// version beside the file as <c>&lt;path&gt;.bak</c>. A reader sees the final name only with a whole text, and a failed write leaves the file as it was.
/// <c>AtomicFile</c> is not used: it makes no backup copy, and its <c>.tmp</c> suffix is read by <c>ApplyVersionRequestWatcher</c>.
/// The file must exist: <see cref="File.Replace(string, string, string?)"/> throws <see cref="FileNotFoundException"/> without it, and the text came from <see cref="ReadText"/>.
/// </summary>
internal sealed class InputConfigFile(string path) : IInputConfigFile
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly string _path = path ?? throw new ArgumentNullException(nameof(path));

    /// <summary>The previous version of the file, left by <see cref="ReplaceText"/>.</summary>
    public string BackupPath => _path + ".bak";

    public string ReadText() => File.ReadAllText(_path);

    public void ReplaceText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var temporary = _path + ".tmp";
        try
        {
            File.WriteAllText(temporary, text, Utf8NoBom);
            File.Replace(temporary, _path, BackupPath);
        }
        catch
        {
            // A failed write or swap must not leave a half file beside input.json; the target is untouched.
            try
            {
                File.Delete(temporary);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The original failure is the one to report.
            }

            throw;
        }
    }
}
