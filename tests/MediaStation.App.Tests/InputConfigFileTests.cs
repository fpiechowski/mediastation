using System.IO;
using System.Text;
using MediaStation.App.Calibration;
using MediaStation.Core.Cli;
using MediaStation.Core.Input;
using MediaStation.Core.Logging;

namespace MediaStation.App.Tests;

/// <summary>
/// The file adapter of <c>--calibrate-input --pick-keyboard</c> (backlog-4) on a real disk: the new text replaces <c>input.json</c> atomically,
/// the previous text stays as <c>input.json.bak</c>, no <c>.tmp</c> is left, and a refused result changes nothing. Every test works in its own
/// temporary folder; there is no window and no foreground, so the tests carry no <c>Desktop</c> trait.
/// </summary>
public sealed class InputConfigFileTests : IDisposable
{
    private const string Dongle = "VID_1915&PID_1025";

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

    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "ms-input-config-file-" + Guid.NewGuid().ToString("N"));

    public InputConfigFileTests() => Directory.CreateDirectory(_tmp);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tmp, recursive: true);
        }
        catch (IOException)
        {
            // The temporary folder is not a test result.
        }
    }

    private string InputJson => Path.Combine(_tmp, "input.json");

    private string Backup => InputJson + ".bak";

    private string Temporary => InputJson + ".tmp";

    private static RawInputEntry NoVk() => new(Dongle, null, null, 0x000C, 0x00CF, null, false, null);

    [Fact]
    public void Replace_writes_the_new_text_and_keeps_the_previous_one_as_a_backup_without_a_temporary_file()
    {
        File.WriteAllText(InputJson, "old text", new UTF8Encoding(false));

        new InputConfigFile(InputJson).ReplaceText("new text");

        Assert.Equal("new text", File.ReadAllText(InputJson));
        Assert.Equal("old text", File.ReadAllText(Backup));
        Assert.False(File.Exists(Temporary));
    }

    [Fact]
    public void Replace_writes_utf8_without_a_byte_order_mark()
    {
        File.WriteAllText(InputJson, "old", new UTF8Encoding(false));

        new InputConfigFile(InputJson).ReplaceText("ąę");

        var bytes = File.ReadAllBytes(InputJson);
        Assert.Equal(new UTF8Encoding(false).GetBytes("ąę"), bytes);
    }

    [Fact]
    public void Replace_overwrites_an_older_backup()
    {
        File.WriteAllText(InputJson, "second", new UTF8Encoding(false));
        File.WriteAllText(Backup, "first", new UTF8Encoding(false));

        new InputConfigFile(InputJson).ReplaceText("third");

        Assert.Equal("third", File.ReadAllText(InputJson));
        Assert.Equal("second", File.ReadAllText(Backup));
    }

    [Fact]
    public void Replace_without_a_target_file_throws_and_leaves_no_temporary_file()
    {
        var file = new InputConfigFile(InputJson);

        Assert.ThrowsAny<IOException>(() => file.ReplaceText("new text"));

        Assert.False(File.Exists(InputJson));
        Assert.False(File.Exists(Temporary));
        Assert.False(File.Exists(Backup));
    }

    [Fact]
    public void Read_returns_the_text_of_the_file()
    {
        File.WriteAllText(InputJson, "text", new UTF8Encoding(false));

        Assert.Equal("text", new InputConfigFile(InputJson).ReadText());
    }

    [Fact]
    public void Read_of_a_missing_file_throws_an_io_exception()
    {
        Assert.ThrowsAny<IOException>(() => new InputConfigFile(InputJson).ReadText());
    }

    [Fact]
    public void A_picked_button_without_vk_is_saved_to_hid_on_a_real_file_with_the_old_text_in_the_backup()
    {
        File.WriteAllText(InputJson, Json, new UTF8Encoding(false));
        var log = new TestLog();

        var code = KeyboardPick.Finish(NoVk(), new InputConfigFile(InputJson), log);

        Assert.Equal(ExitCode.Ok, code);
        var saved = File.ReadAllText(InputJson);
        Assert.Contains("\"0x000C:0x00CF\": \"keyboard\"", saved);
        Assert.Equal(Json, File.ReadAllText(Backup));
        Assert.False(File.Exists(Temporary));
        var entry = Assert.Single(log.Messages);
        Assert.Equal("calibrationPickSaved", entry);
    }

    [Fact]
    public void A_refused_result_leaves_the_file_byte_for_byte_and_creates_no_backup_or_temporary_file()
    {
        File.WriteAllText(InputJson, Json, new UTF8Encoding(false));
        var before = File.ReadAllBytes(InputJson);
        var stranger = new RawInputEntry("VID_AAAA&PID_BBBB", null, null, 0x000C, 0x00CF, null, false, null);

        var code = KeyboardPick.Finish(stranger, new InputConfigFile(InputJson), new TestLog());

        Assert.Equal(ExitCode.CalibrationSaveFailed, code);
        Assert.Equal(before, File.ReadAllBytes(InputJson));
        Assert.False(File.Exists(Backup));
        Assert.False(File.Exists(Temporary));
    }

    [Fact]
    public void A_missing_input_file_ends_in_the_save_failed_code_and_creates_nothing()
    {
        var code = KeyboardPick.Finish(NoVk(), new InputConfigFile(InputJson), new TestLog());

        Assert.Equal(ExitCode.CalibrationSaveFailed, code);
        Assert.Empty(Directory.GetFileSystemEntries(_tmp));
    }

    private sealed class TestLog : ILog
    {
        private readonly List<string> _messages = [];

        public IReadOnlyList<string> Messages => _messages;

        public void Write(LogLevel level, string src, string msg, IReadOnlyDictionary<string, object?>? data = null, Exception? error = null) =>
            _messages.Add(msg);
    }
}
