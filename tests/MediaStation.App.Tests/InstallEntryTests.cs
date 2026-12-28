using System.IO;
using MediaStation.App.Setup;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using MediaStation.Core.Tests;
using Microsoft.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 6.2 (E06-REQ-05, AD-32): the "Apps" entry and the shortcut, and their repair after a self-update, on a private registry hive and a
/// temporary Start menu.
/// </summary>
public sealed class InstallEntryTests : IDisposable
{
    private const string Old = "1.2.0";
    private const string New = "1.3.0";

    private readonly SetupSandbox _sandbox = new();
    private readonly RecordingLog _log = new();

    public void Dispose() => _sandbox.Dispose();

    private string Exe(string version) => Path.Combine(_sandbox.DefaultInstallRoot, version, "MediaStation.exe");

    private InstallEntryValues Entry(string version) => new("MediaStation", version, Exe(version), _sandbox.DefaultInstallRoot);

    private void Installed()
    {
        SetupSandbox.Version(_sandbox.DefaultInstallRoot, Old);
        SetupSandbox.Version(_sandbox.DefaultInstallRoot, New);
        InstallEntry.Write(_sandbox.Registry, Entry(Old));
        StartMenuShortcut.Write(_sandbox.Programs, Exe(Old));
    }

    private void Refresh(RegistryKey? registry = null, string? installRoot = null, string? taskName = "MediaStation") =>
        InstallEntryRefresh.Run(
            new InstallContext(installRoot ?? _sandbox.DefaultInstallRoot, New, taskName),
            _sandbox.LocalAppData,
            registry ?? _sandbox.Registry,
            _sandbox.Programs,
            _log);

    [Fact]
    public void The_entry_has_no_uninstall_command_and_the_shortcut_launches_the_program()
    {
        SetupSandbox.Version(_sandbox.DefaultInstallRoot, Old);
        Assert.Null(InstallEntry.Read(_sandbox.Registry));
        Assert.Null(StartMenuShortcut.ReadTarget(_sandbox.Programs));

        InstallEntry.Write(_sandbox.Registry, Entry(Old));
        StartMenuShortcut.Write(_sandbox.Programs, Exe(Old));

        using (var key = _sandbox.Registry.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\MediaStation_is1"))
        {
            Assert.Equal(["DisplayIcon", "DisplayName", "DisplayVersion", "InstallLocation"], key!.GetValueNames().Order());
        }

        Assert.Equal(Entry(Old), InstallEntry.Read(_sandbox.Registry));
        Assert.Equal(Exe(Old), StartMenuShortcut.ReadTarget(_sandbox.Programs));
        var shell = Type.GetTypeFromProgID("WScript.Shell")!;
        dynamic instance = Activator.CreateInstance(shell)!;
        dynamic link = instance.CreateShortcut(Path.Combine(_sandbox.Programs, "MediaStation.lnk"));
        Assert.Equal("--launch", (string)link.Arguments);
    }

    [Theory]
    [InlineData("MediaStation")]
    [InlineData(null)]
    public void A_ready_new_version_repairs_the_entry_and_the_shortcut(string? taskName)
    {
        Installed();

        Refresh(taskName: taskName);

        Assert.Equal(Entry(New), InstallEntry.Read(_sandbox.Registry));
        Assert.Equal(Exe(New), StartMenuShortcut.ReadTarget(_sandbox.Programs));
        var info = Assert.Single(_log.Entries);
        Assert.Equal((LogLevel.Info, "arpUpdated"), (info.Level, info.Msg));
        Assert.Equal(["entry", "shortcut"], Assert.IsType<string[]>(info.Data?["parts"]));
    }

    [Theory]
    [InlineData("other", "MediaStation")]
    [InlineData(null, "Stacja")]
    public void Another_installation_writes_nothing(string? otherRoot, string taskName)
    {
        Installed();
        var before = _sandbox.Snapshot();

        Refresh(installRoot: otherRoot is null ? null : Path.Combine(_sandbox.Root, otherRoot), taskName: taskName);

        Assert.Equal(Entry(Old), InstallEntry.Read(_sandbox.Registry));
        Assert.Equal(before, _sandbox.Snapshot());
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public void Without_an_entry_and_a_shortcut_nothing_is_made()
    {
        SetupSandbox.Version(_sandbox.DefaultInstallRoot, New);

        Refresh();

        Assert.Null(InstallEntry.Read(_sandbox.Registry));
        Assert.False(Directory.Exists(_sandbox.Programs));
        Assert.Empty(_log.Entries);
    }

    [Fact]
    public void A_right_entry_and_shortcut_are_not_written_again()
    {
        Installed();
        Refresh();
        var link = Path.Combine(_sandbox.Programs, "MediaStation.lnk");
        // A write would fail on both and leave a warning.
        File.SetAttributes(link, FileAttributes.ReadOnly);
        using var readOnly = _sandbox.Registry.OpenSubKey(string.Empty, writable: false)!;
        var entries = _log.Entries.Count;

        Refresh(readOnly);

        Assert.Equal(entries, _log.Entries.Count);
    }

    [Theory]
    [InlineData("entry")]
    [InlineData("shortcut")]
    public void A_failure_of_one_part_still_repairs_the_other(string broken)
    {
        Installed();
        using var readOnly = _sandbox.Registry.OpenSubKey(string.Empty, writable: false)!;
        if (broken == "shortcut")
        {
            File.SetAttributes(Path.Combine(_sandbox.Programs, "MediaStation.lnk"), FileAttributes.ReadOnly);
        }

        Refresh(broken == "entry" ? readOnly : null);

        Assert.Equal(broken == "entry" ? Entry(Old) : Entry(New), InstallEntry.Read(_sandbox.Registry));
        Assert.Equal(broken == "entry" ? Exe(New) : Exe(Old), StartMenuShortcut.ReadTarget(_sandbox.Programs));
        var warn = Assert.Single(_log.Entries, entry => entry.Level == LogLevel.Warn);
        Assert.Equal(("arpUpdateFailed", broken), (warn.Msg, warn.Data?["part"]));
        Assert.Contains("arpUpdated", _log.Messages());
    }

    [Fact]
    public void The_repair_runs_beside_the_caller_on_an_sta_thread()
    {
        using var done = new ManualResetEventSlim();
        var apartment = ApartmentState.Unknown;
        var caller = Environment.CurrentManagedThreadId;
        var thread = caller;

        InstallEntryRefresh.RunInBackground(() =>
        {
            apartment = Thread.CurrentThread.GetApartmentState();
            thread = Environment.CurrentManagedThreadId;
            done.Set();
        }, _log);

        Assert.True(done.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));
        Assert.Equal(ApartmentState.STA, apartment);
        Assert.NotEqual(caller, thread);
    }

    // An exception that leaves a thread ends the whole app.
    [Fact]
    public void An_error_of_the_repair_is_a_log_entry()
    {
        InstallEntryRefresh.RunInBackground(() => throw new IOException("no account"), _log);

        Assert.True(SpinWait.SpinUntil(() => _log.Entries.Count > 0, TimeSpan.FromSeconds(30)));
        Assert.Equal((LogLevel.Warn, "arpUpdateFailed"), (_log.Entries[0].Level, _log.Entries[0].Msg));
    }
}
