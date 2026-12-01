using System;
using System.Collections.Generic;
using MediaStation.Core.Cli;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Input;

/// <summary>
/// The result of <c>--calibrate-input --pick-keyboard</c> (AD-8): it saves the picked button as the Keyboard button in <c>input.json</c> and gives the exit code.
/// The decisions are in Core (AD-3); App gives the file through <see cref="IInputConfigFile"/>. The message to the person at the remote is only log entries
/// (source <see cref="LogRawInputSink.Src"/>): one for the start, one for the save, one for the failure. The mode has no window and no sound.
/// </summary>
public static class KeyboardPick
{
    /// <summary>The start entry of the mode: how many seconds the calibration waits for a button.</summary>
    public static void LogStart(ILog log)
    {
        ArgumentNullException.ThrowIfNull(log);

        log.Info(LogRawInputSink.Src, "calibrationPickStart", new Dictionary<string, object?>
        {
            ["waitSeconds"] = InputCalibration.DurationSeconds,
        });
    }

    /// <summary>
    /// Saves <paramref name="picked"/> through <see cref="KeyboardButtonMapping.Apply"/> and returns the exit code: <see cref="ExitCode.Ok"/> after the save,
    /// <see cref="ExitCode.CalibrationNoPress"/> with no pick (the file is not touched) and <see cref="ExitCode.CalibrationSaveFailed"/> when <c>Apply</c> refuses
    /// the button or the file fails (the file stays as it was, because the adapter writes atomically). The call logs exactly one entry.
    /// </summary>
    public static ExitCode Finish(RawInputEntry? picked, IInputConfigFile file, ILog log)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(log);

        if (picked is null)
        {
            log.Warn(LogRawInputSink.Src, "calibrationPickFailed", Reason(
                $"no remote button came as an HID Consumer report within {InputCalibration.DurationSeconds} s, or Esc ended the mode"));
            return ExitCode.CalibrationNoPress;
        }

        try
        {
            var result = KeyboardButtonMapping.Apply(file.ReadText(), picked);
            if (result.Text is not { } text)
            {
                return SaveFailed(log, result.Error ?? "the save was refused");
            }

            file.ReplaceText(text);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Any other failure of the read, of Apply or of the write is a save failure too (code 18), not a hub failure:
            // the file is the only thing this step touches, and the adapter leaves it as it was.
            return SaveFailed(log, ex.Message);
        }

        var (section, key) = SectionAndKey(picked);
        log.Info(LogRawInputSink.Src, "calibrationPickSaved", new Dictionary<string, object?>
        {
            ["signature"] = picked.Signature,
            ["section"] = section,
            ["key"] = key,
        });
        return ExitCode.Ok;
    }

    private static ExitCode SaveFailed(ILog log, string reason)
    {
        log.Error(LogRawInputSink.Src, "calibrationPickFailed", data: Reason(reason));
        return ExitCode.CalibrationSaveFailed;
    }

    private static Dictionary<string, object?> Reason(string reason) => new() { ["reason"] = reason };

    /// <summary>The same rule as in <see cref="KeyboardButtonMapping.Apply"/>: a button with a VK goes to <c>keys</c>, one without a VK to <c>hid</c>.</summary>
    private static (string Section, string Key) SectionAndKey(RawInputEntry entry) =>
        entry is { HasVk: true, VirtualKey: { } virtualKey }
            ? ("keys", $"0x{virtualKey:X2}")
            : ("hid", $"0x{entry.UsagePage:X4}:0x{entry.Usage:X4}");
}
