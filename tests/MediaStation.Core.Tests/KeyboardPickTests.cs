using MediaStation.Core.Cli;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;
using Microsoft.Extensions.Time.Testing;

namespace MediaStation.Core.Tests;

/// <summary>
/// The save of the pick of <c>--calibrate-input --pick-keyboard</c> (backlog-4): <see cref="KeyboardPick.Finish"/> on a fake <c>input.json</c>
/// in memory, the exit codes and exactly one log entry per event (start, save, failure).
/// </summary>
public class KeyboardPickTests
{
    private const string Dongle = "VID_1915&PID_1025";

    private const string DonglePath =
        @"\\?\HID#VID_1915&PID_1025&MI_01#7&2a3b4c5d&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";

    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private const string Json = """
        {
          "devices": [
            { "signature": "VID_1915&PID_1025", "source": "remote",
              "keys": { "0x0D": "ok", "0xA6": "back", "0xAC": "home" } },
            { "signature": "*", "source": "keyboard", "keys": { "0x0D": "ok" } }
          ],
          "gamepadHome": [ "back", "start" ]
        }
        """;

    private const string JsonWithOldPick = """
        {
          "devices": [
            { "signature": "VID_1915&PID_1025", "source": "remote",
              "keys": { "0x0D": "ok" },
              "hid": { "0x000C:0x00E9": "keyboard" } },
            { "signature": "*", "source": "keyboard", "keys": { "0x0D": "ok" } }
          ],
          "gamepadHome": [ "back", "start" ]
        }
        """;

    private static RawInputEntry NoVk(int usage = 0x00CF) => new(Dongle, null, null, 0x000C, usage, null, false, null);

    private static RawInputEntry WithVk(int vk = 0xB3) => new(Dongle, vk, 0x6A, 0x000C, 0x00B0, true, true, 4);

    [Fact]
    public void Start_logs_one_entry_with_the_wait_time()
    {
        var log = new RecordingLog();

        KeyboardPick.LogStart(log);

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("input", entry.Src);
        Assert.Equal("calibrationPickStart", entry.Msg);
        Assert.Equal(InputCalibration.DurationSeconds, entry.Data!["waitSeconds"]);
    }

    [Fact]
    public void Button_with_vk_is_saved_to_keys_and_logged_once()
    {
        var file = new FakeInputFile(Json);
        var log = new RecordingLog();

        var code = KeyboardPick.Finish(WithVk(), file, log);

        Assert.Equal(ExitCode.Ok, code);
        Assert.Equal(1, file.ReplaceCalls);
        Assert.Contains("\"0xB3\": \"keyboard\"", file.Text);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Info, entry.Level);
        Assert.Equal("input", entry.Src);
        Assert.Equal("calibrationPickSaved", entry.Msg);
        Assert.Equal(Dongle, entry.Data!["signature"]);
        Assert.Equal("keys", entry.Data["section"]);
        Assert.Equal("0xB3", entry.Data["key"]);
    }

    [Fact]
    public void Button_without_vk_is_saved_to_hid_and_logged_once()
    {
        var file = new FakeInputFile(Json);
        var log = new RecordingLog();

        var code = KeyboardPick.Finish(NoVk(), file, log);

        Assert.Equal(ExitCode.Ok, code);
        Assert.Equal(1, file.ReplaceCalls);
        Assert.Contains("\"hid\"", file.Text);
        Assert.Contains("\"0x000C:0x00CF\": \"keyboard\"", file.Text);
        var entry = Assert.Single(log.Entries);
        Assert.Equal("calibrationPickSaved", entry.Msg);
        Assert.Equal(Dongle, entry.Data!["signature"]);
        Assert.Equal("hid", entry.Data["section"]);
        Assert.Equal("0x000C:0x00CF", entry.Data["key"]);
    }

    [Fact]
    public void Previous_keyboard_button_in_the_section_is_replaced()
    {
        var file = new FakeInputFile(JsonWithOldPick);

        var code = KeyboardPick.Finish(NoVk(), file, new RecordingLog());

        Assert.Equal(ExitCode.Ok, code);
        Assert.DoesNotContain("0x000C:0x00E9", file.Text);
        Assert.Contains("\"0x000C:0x00CF\": \"keyboard\"", file.Text);
    }

    [Fact]
    public void No_press_leaves_the_file_alone_and_returns_the_no_press_code_with_a_warning()
    {
        var file = new FakeInputFile(Json);
        var log = new RecordingLog();

        var code = KeyboardPick.Finish(null, file, log);

        Assert.Equal(ExitCode.CalibrationNoPress, code);
        Assert.Equal(0, file.ReadCalls);
        Assert.Equal(0, file.ReplaceCalls);
        Assert.Equal(Json, file.Text);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warn, entry.Level);
        Assert.Equal("input", entry.Src);
        Assert.Equal("calibrationPickFailed", entry.Msg);
        Assert.False(string.IsNullOrWhiteSpace((string?)entry.Data!["reason"]));
    }

    [Fact]
    public void Missing_remote_device_is_refused_with_the_reason_and_the_file_is_not_written()
    {
        var file = new FakeInputFile(Json);
        var log = new RecordingLog();
        var stranger = new RawInputEntry("VID_AAAA&PID_BBBB", null, null, 0x000C, 0x00CF, null, false, null);

        var code = KeyboardPick.Finish(stranger, file, log);

        Assert.Equal(ExitCode.CalibrationSaveFailed, code);
        Assert.Equal(0, file.ReplaceCalls);
        Assert.Equal(Json, file.Text);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("calibrationPickFailed", entry.Msg);
        Assert.Contains("VID_AAAA&PID_BBBB", (string)entry.Data!["reason"]!);
    }

    [Fact]
    public void Key_that_already_holds_another_action_is_refused_and_the_file_is_not_written()
    {
        var file = new FakeInputFile(Json);
        var log = new RecordingLog();

        // 0x0D is "ok" in the config: Apply refuses to overwrite another Action.
        var code = KeyboardPick.Finish(WithVk(0x0D), file, log);

        Assert.Equal(ExitCode.CalibrationSaveFailed, code);
        Assert.Equal(0, file.ReplaceCalls);
        Assert.Equal(Json, file.Text);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("calibrationPickFailed", entry.Msg);
        Assert.Contains("0x0D", (string)entry.Data!["reason"]!);
    }

    [Fact]
    public void Result_that_fails_the_schema_is_refused_and_the_file_is_not_written()
    {
        var file = new FakeInputFile(Json);
        var log = new RecordingLog();

        // A usage beyond 16 bits gives a hid key that the config validation does not accept.
        var code = KeyboardPick.Finish(new RawInputEntry(Dongle, null, null, 0x000C, 0x1_0000, null, false, null), file, log);

        Assert.Equal(ExitCode.CalibrationSaveFailed, code);
        Assert.Equal(0, file.ReplaceCalls);
        Assert.Equal(Json, file.Text);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("calibrationPickFailed", entry.Msg);
    }

    [Fact]
    public void Unreadable_file_returns_the_save_failed_code()
    {
        var file = new FakeInputFile(Json) { ReadFailure = new IOException("disk gone") };
        var log = new RecordingLog();

        var code = KeyboardPick.Finish(NoVk(), file, log);

        Assert.Equal(ExitCode.CalibrationSaveFailed, code);
        Assert.Equal(0, file.ReplaceCalls);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("calibrationPickFailed", entry.Msg);
        Assert.Contains("disk gone", (string)entry.Data!["reason"]!);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(NotSupportedException))]
    public void Failing_write_returns_the_save_failed_code_and_logs_no_saved_entry(Type failure)
    {
        var file = new FakeInputFile(Json) { ReplaceFailure = (Exception)Activator.CreateInstance(failure, "write refused")! };
        var log = new RecordingLog();

        var code = KeyboardPick.Finish(NoVk(), file, log);

        Assert.Equal(ExitCode.CalibrationSaveFailed, code);
        Assert.Equal(1, file.ReplaceCalls);
        Assert.Equal(Json, file.Text);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("calibrationPickFailed", entry.Msg);
        Assert.Contains("write refused", (string)entry.Data!["reason"]!);
    }

    [Fact]
    public void Injected_hid_consumer_report_without_vk_ends_in_a_saved_hid_mapping()
    {
        var time = new FakeTimeProvider(T0);
        var calibration = new InputCalibration(Config(), time, new NullSink(), pickKeyboard: true);
        var file = new FakeInputFile(Json);
        var log = new RecordingLog();

        calibration.OnHidConsumer(new HidConsumerReport(DonglePath, 1000, 0x0C, 0x00CF));
        time.Advance(TimeSpan.FromMilliseconds(InputCalibration.MergeWindowMs));
        calibration.OnTimer(time.GetUtcNow());
        var code = KeyboardPick.Finish(calibration.Picked, file, log);

        Assert.Equal(ExitCode.Ok, code);
        Assert.Contains("\"0x000C:0x00CF\": \"keyboard\"", file.Text);
        Assert.Equal("calibrationPickSaved", Assert.Single(log.Entries).Msg);
    }

    [Fact]
    public void Injected_hid_consumer_report_with_vk_ends_in_a_saved_keys_mapping()
    {
        var time = new FakeTimeProvider(T0);
        var calibration = new InputCalibration(Config(), time, new NullSink(), pickKeyboard: true);
        var file = new FakeInputFile(Json);

        calibration.OnHidConsumer(new HidConsumerReport(DonglePath, 1000, 0x0C, 0x00B0));
        calibration.OnRawKeyboard(new RawKeyboardInput(DonglePath, 1001, 0xB3, 0x6A, Down: true));
        time.Advance(TimeSpan.FromMilliseconds(InputCalibration.MergeWindowMs));
        calibration.OnTimer(time.GetUtcNow());
        var code = KeyboardPick.Finish(calibration.Picked, file, new RecordingLog());

        Assert.Equal(ExitCode.Ok, code);
        Assert.Contains("\"0xB3\": \"keyboard\"", file.Text);
    }

    [Fact]
    public void Calibration_without_a_press_ends_in_the_no_press_code()
    {
        var time = new FakeTimeProvider(T0);
        var calibration = new InputCalibration(Config(), time, new NullSink(), pickKeyboard: true);
        var file = new FakeInputFile(Json);

        time.Advance(TimeSpan.FromSeconds(InputCalibration.DurationSeconds));
        calibration.OnTimer(time.GetUtcNow());
        var code = KeyboardPick.Finish(calibration.Picked, file, new RecordingLog());

        Assert.Equal(ExitCode.CalibrationNoPress, code);
        Assert.Equal(Json, file.Text);
    }

    private static InputConfig Config() => new(
        [
            new InputDevice(
                Dongle,
                ActionSource.Remote,
                new Dictionary<string, ActionKind> { ["0x0D"] = ActionKind.Ok }),
        ],
        [GamepadButton.Back, GamepadButton.Start]);

    private sealed class NullSink : IRawInputSink
    {
        public void Deliver(RawInputEntry entry)
        {
        }

        public void DeliverUnknownDevice(string signature)
        {
        }
    }

    /// <summary>An <c>input.json</c> in memory: it counts reads and writes and can throw an I/O exception.</summary>
    private sealed class FakeInputFile(string text) : IInputConfigFile
    {
        public string Text { get; private set; } = text;

        public int ReadCalls { get; private set; }

        public int ReplaceCalls { get; private set; }

        public Exception? ReadFailure { get; init; }

        public Exception? ReplaceFailure { get; init; }

        public string ReadText()
        {
            ReadCalls++;
            if (ReadFailure is not null)
            {
                throw ReadFailure;
            }

            return Text;
        }

        public void ReplaceText(string newText)
        {
            ReplaceCalls++;
            if (ReplaceFailure is not null)
            {
                throw ReplaceFailure;
            }

            Text = newText;
        }
    }
}
