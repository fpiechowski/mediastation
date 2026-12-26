using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using MediaStation.App.Supervise;
using MediaStation.Core.Config;

namespace MediaStation.App.Config;

/// <summary>A file step of a repair failed: the file name and the step, never a path (the folder has the name of the Windows account).</summary>
internal sealed class ConfigRepairException(string file, string step, Exception inner) : Exception($"config repair failed at {step} of {file}", inner)
{
    public string File { get; } = file;

    public string Step { get; } = step;
}

/// <summary>
/// The file steps of a repair of <c>config\</c> (AD-24): the only code that renames a technical file, and it never changes the content of one. It stops
/// at the first failed step. Each content that was there stays under the name of the file, under <c>.broken-…</c> or in <c>last-good\</c>, and an
/// existing <c>.broken-…</c> file is never overwritten. A stop between two steps leaves a broken file or the repaired one under each name, so the next
/// start shows the error screen or the repaired home (E04-REQ-18).
/// </summary>
/// <param name="time">The clock of the name stamp and of the pauses between the tries of a move.</param>
/// <param name="atStep">Test seam: runs before each step and after the last one.</param>
internal sealed class ConfigRepair(string configDir, TimeProvider time, System.Action? atStep = null)
{
    public const string BrokenMark = ".broken-";

    /// <summary>The tries of a move, and the pause between them: another program can hold a file open for a moment, as in the write of the choices.</summary>
    private const int MoveTries = 3;

    private static readonly TimeSpan MovePause = TimeSpan.FromMilliseconds(200);

    /// <summary>Runs the steps in order. One stamp of the local time names all <c>.broken-…</c> files of the call.</summary>
    /// <param name="copies">The checked bytes of the good copy of each file with a <see cref="ConfigRepairKind.Restore"/> step.</param>
    /// <exception cref="ConfigRepairException">A step failed; no later step ran.</exception>
    public void Run(IReadOnlyList<ConfigRepairStep> steps, IReadOnlyDictionary<string, byte[]> copies)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(copies);

        var stamp = time.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        foreach (var step in steps)
        {
            var path = Path.Combine(configDir, step.File);
            var aside = path + BrokenMark + stamp;
            switch (step.Kind)
            {
                case ConfigRepairKind.SetAside:
                    // A missing file has nothing to set aside.
                    if (File.Exists(path))
                    {
                        Do(step.File, "setAside", () => Move(path, aside, overwrite: false));
                    }

                    break;
                case ConfigRepairKind.Restore:
                    Restore(step.File, path, aside, copies);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(steps), step.Kind, "unknown repair step");
            }
        }

        atStep?.Invoke();
    }

    // The broken content goes to a copy of its own, and only then one move puts the good copy under the name (AD-24, "Podmiana jednym przeniesieniem").
    // The name of the file is never gone, and the .broken file is never half written.
    private void Restore(string file, string path, string aside, IReadOnlyDictionary<string, byte[]> copies)
    {
        var asideTemporary = AtomicFile.TemporaryPath(aside);
        var copyTemporary = AtomicFile.TemporaryPath(path);
        try
        {
            if (File.Exists(path))
            {
                Do(file, "writeBroken", () => AtomicFile.WriteTemporary(aside, File.ReadAllBytes(path)));
                Do(file, "nameBroken", () => Move(asideTemporary, aside, overwrite: false));
            }

            Do(file, "writeCopy", () => AtomicFile.WriteTemporary(path, copies[file]));
            Do(
                file,
                "replace",
                () =>
                {
                    ClearReadOnly(path);
                    Move(copyTemporary, path, overwrite: true);
                });
        }
        catch (ConfigRepairException)
        {
            Delete(asideTemporary);
            Delete(copyTemporary);
            throw;
        }
    }

    private void Do(string file, string step, System.Action action)
    {
        try
        {
            atStep?.Invoke();
            action();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new ConfigRepairException(file, step, ex);
        }
    }

    private void Move(string source, string target, bool overwrite)
    {
        // A taken name stops the repair at once; the next attempt has a new stamp.
        if (!overwrite && File.Exists(target))
        {
            throw new IOException("the name is taken");
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(source, target, overwrite);
                return;
            }
            catch (Exception ex) when (attempt < MoveTries && ex is IOException or UnauthorizedAccessException)
            {
                Task.Delay(MovePause, time).GetAwaiter().GetResult();
            }
        }
    }

    // Windows does not let a move replace a read-only file. The content is already under the .broken name, and the attribute is not content.
    private static void ClearReadOnly(string path)
    {
        var file = new FileInfo(path);
        if (file.Exists && file.IsReadOnly)
        {
            file.IsReadOnly = false;
        }
    }

    // A temporary file that stays is no harm: the next write replaces it.
    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
