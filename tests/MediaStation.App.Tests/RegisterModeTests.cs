using System.IO;
using System.Text.Json;
using MediaStation.App.Setup;
using MediaStation.Core.Cli;
using MediaStation.Core.Install;
using MediaStation.Core.Logging;
using MediaStation.Core.Tests;
using Microsoft.Win32;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 6.2 (E06-REQ-01, E06-REQ-02, E06-REQ-04, AD-32): <c>--register</c> on the folders of a test, a private registry hive and a fake Task
/// Scheduler.
/// </summary>
public sealed class RegisterModeTests : IDisposable
{
    private const string User = @"PC\user";

    private readonly SetupSandbox _sandbox = new();
    private readonly FakeScheduler _scheduler = new() { Task = null };
    private readonly RecordingLog _log = new();
    private readonly StringWriter _error = new();
    private readonly List<string> _logFolders = [];

    public void Dispose() => _sandbox.Dispose();

    private ExitCode Run(CliMode.Register options, string versionFolder, string version = "1.2.0+abc", RegistryKey? registry = null) => RegisterMode.Run(
        options,
        versionFolder + @"\",
        version,
        new RegisterPorts(
            _scheduler.Create,
            registry ?? _sandbox.Registry,
            _sandbox.Programs,
            _sandbox.LocalAppData,
            User,
            folder =>
            {
                _logFolders.Add(folder);
                return _log;
            },
            _error));

    private string DefaultVersion(string version = "1.2.0") => SetupSandbox.Version(_sandbox.DefaultInstallRoot, version);

    private static FakeDefinition TaskFor(string versionFolder, bool logon = true)
    {
        var task = FakeDefinition.Installed(new FakeTrigger { Type = FakeDefinition.Logon, Enabled = logon });
        task.Actions.Items[0].Path = Path.Combine(versionFolder, "MediaStation.exe");
        return task;
    }

    private DataRootResolution.Resolved InstallJson(string installRoot)
    {
        var path = Path.Combine(installRoot, "install.json");
        Assert.NotEqual(0xEF, File.ReadAllBytes(path)[0]);
        return Assert.IsType<DataRootResolution.Resolved>(
            DataRootResolution.Resolve(new InstallFile.Text(File.ReadAllText(path)), _sandbox.LocalAppData));
    }

    [Fact]
    public void A_fresh_default_installation_gets_folders_install_json_entry_shortcut_and_task()
    {
        var versionFolder = DefaultVersion();
        var exe = Path.Combine(versionFolder, "MediaStation.exe");

        Assert.Equal(ExitCode.Ok, Run(new CliMode.Register(), versionFolder));

        foreach (var folder in new[] { "config", "data", "profiles", "logs" })
        {
            Assert.True(Directory.Exists(Path.Combine(_sandbox.DefaultDataRoot, folder)), folder);
        }

        var install = InstallJson(_sandbox.DefaultInstallRoot);
        Assert.Equal(_sandbox.DefaultDataRoot, install.DataRoot);
        Assert.Equal("MediaStation", install.Install?.TaskName);
        using (var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(_sandbox.DefaultInstallRoot, "install.json"))))
        {
            Assert.False(document.RootElement.TryGetProperty("dataRoot", out _));
        }

        Assert.Equal(new InstallEntryValues("MediaStation", "1.2.0", exe, _sandbox.DefaultInstallRoot), InstallEntry.Read(_sandbox.Registry));
        Assert.Equal(exe, StartMenuShortcut.ReadTarget(_sandbox.Programs));

        var (name, flags, user, password, logonType) = Assert.Single(_scheduler.Registrations);
        Assert.Equal(("MediaStation", 6, (object?)null, (object?)null, 3), (name, flags, user, password, logonType));
        var task = Assert.IsType<FakeDefinition>(_scheduler.Task);
        var trigger = Assert.Single(task.Triggers.Items);
        Assert.Equal((FakeDefinition.Logon, true, User), (trigger.Type, trigger.Enabled, trigger.UserId));
        var action = Assert.Single(task.Actions.Items);
        Assert.Equal((0, exe, "--supervise", versionFolder), (action.Type, action.Path, action.Arguments, action.WorkingDirectory));
        Assert.Equal((User, 3, 0), (task.Principal.UserId, task.Principal.LogonType, task.Principal.RunLevel));
        var settings = task.Settings;
        Assert.Equal(
            ("PT0S", 4, false, false, 2),
            (settings.ExecutionTimeLimit, settings.Priority, settings.DisallowStartIfOnBatteries, settings.StopIfGoingOnBatteries, settings.MultipleInstances));

        Assert.Equal(Path.Combine(_sandbox.DefaultDataRoot, "logs"), Assert.Single(_logFolders));
        Assert.Equal("registered", Assert.Single(_log.Entries).Msg);
        Assert.Empty(_error.ToString());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "MediaStation Test")]
    [InlineData("other", null)]
    public void Another_folder_or_task_gets_no_entry_and_no_shortcut(string? otherRoot, string? taskName)
    {
        var installRoot = otherRoot is null ? _sandbox.DefaultInstallRoot : Path.Combine(_sandbox.Root, otherRoot);
        if (otherRoot is null && taskName is null)
        {
            taskName = "Stacja";
        }

        var versionFolder = SetupSandbox.Version(installRoot, "1.2.0");
        var dataRoot = Path.Combine(_sandbox.Root, "dane stacji");

        Assert.Equal(ExitCode.Ok, Run(new CliMode.Register(DataRoot: dataRoot, TaskName: taskName), versionFolder));

        Assert.True(Directory.Exists(Path.Combine(dataRoot, "profiles")));
        Assert.False(Directory.Exists(_sandbox.DefaultDataRoot));
        var install = InstallJson(installRoot);
        Assert.Equal(dataRoot, install.DataRoot);
        Assert.Equal(taskName ?? "MediaStation", install.Install?.TaskName);
        Assert.Null(InstallEntry.Read(_sandbox.Registry));
        Assert.False(Directory.Exists(_sandbox.Programs));
        Assert.Equal(taskName ?? "MediaStation", Assert.Single(_scheduler.Registrations).Name);
    }

    [Fact]
    public void A_task_of_another_name_stays_as_it_is()
    {
        var versionFolder = SetupSandbox.Version(Path.Combine(_sandbox.Root, "other"), "1.2.0");
        _scheduler.Task = FakeDefinition.Installed();

        Assert.Equal(ExitCode.Ok, Run(new CliMode.Register(TaskName: "Stacja"), versionFolder));

        Assert.Equal(@"C:\app\0.3.0\MediaStation.exe", _scheduler.Task!.Actions.Items[0].Path);
        Assert.Equal(["MediaStation", "Stacja"], _scheduler.Tasks.Keys.Order());
    }

    [Fact]
    public void A_bad_install_json_is_repaired_and_the_data_of_the_user_stays()
    {
        var versionFolder = DefaultVersion();
        File.WriteAllText(Path.Combine(_sandbox.DefaultInstallRoot, "install.json"), "{ not json");
        var kept = new[] { @"config\apps.json", @"data\audio.json", @"profiles\netflix\Preferences" }
            .Select(relative => Path.Combine(_sandbox.DefaultDataRoot, relative))
            .ToArray();
        foreach (var file in kept)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "own " + Path.GetFileName(file));
        }

        Assert.Equal(ExitCode.Ok, Run(new CliMode.Register(), versionFolder));

        Assert.Equal("MediaStation", InstallJson(_sandbox.DefaultInstallRoot).Install?.TaskName);
        Assert.All(kept, file => Assert.Equal("own " + Path.GetFileName(file), File.ReadAllText(file)));
    }

    [Theory]
    [InlineData("dataFolders")]
    [InlineData("installFile")]
    [InlineData("entry")]
    [InlineData("shortcut")]
    public void A_failed_step_before_the_task_leaves_the_task_and_names_the_step(string step)
    {
        var versionFolder = DefaultVersion();
        _scheduler.Task = TaskFor(versionFolder);
        using var readOnly = _sandbox.Registry.OpenSubKey(string.Empty, writable: false)!;
        switch (step)
        {
            case "entry":
                break; // The registry root below refuses the write.
            case "dataFolders":
                Directory.CreateDirectory(_sandbox.DefaultDataRoot);
                File.WriteAllText(Path.Combine(_sandbox.DefaultDataRoot, "profiles"), "a file where a folder goes");
                break;
            case "installFile":
                Directory.CreateDirectory(Path.Combine(_sandbox.DefaultInstallRoot, "install.json"));
                break;
            default:
                Directory.CreateDirectory(Path.Combine(_sandbox.Programs, "MediaStation.lnk"));
                break;
        }

        Assert.Equal(ExitCode.RegisterFailed, Run(new CliMode.Register(), versionFolder, registry: step == "entry" ? readOnly : null));

        Assert.Empty(_scheduler.Registrations);
        var entry = Assert.Single(_log.Entries);
        Assert.Equal((LogLevel.Error, "registerFailed"), (entry.Level, entry.Msg));
        Assert.Equal(step, entry.Data?["step"]);
        Assert.Contains(step, _error.ToString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_task_error_leaves_the_existing_task(bool onRead)
    {
        var versionFolder = DefaultVersion();
        _scheduler.Task = FakeDefinition.Installed();
        if (onRead)
        {
            _scheduler.ReadFailure = new UnauthorizedAccessException("denied");
        }
        else
        {
            _scheduler.RegisterFailure = new UnauthorizedAccessException("denied");
        }

        Assert.Equal(ExitCode.RegisterFailed, Run(new CliMode.Register(), versionFolder));

        Assert.Equal(@"C:\app\0.3.0\MediaStation.exe", _scheduler.Task!.Actions.Items[0].Path);
        Assert.Equal("task", Assert.Single(_log.Entries).Data?["step"]);
    }

    [Theory]
    [InlineData("bin")]
    [InlineData("1.2")]
    [InlineData("1.2.0.partial")]
    public void A_program_outside_a_version_folder_writes_nothing(string folderName)
    {
        var folder = SetupSandbox.Version(_sandbox.DefaultInstallRoot, folderName);
        var before = _sandbox.Snapshot();

        var code = Run(new CliMode.Register(), folder);

        Assert.Equal(ExitCode.RegisterFailed, code);
        Assert.Equal(before, _sandbox.Snapshot());
        Assert.Null(InstallEntry.Read(_sandbox.Registry));
        Assert.Empty(_scheduler.Registrations);
        Assert.Empty(_logFolders);
        Assert.Contains("version folder", _error.ToString());
    }

    // E06-REQ-04 (DW-597): without --autostart the "at logon" trigger keeps its value.
    [Theory]
    [InlineData(null, false, false)]
    [InlineData(null, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    public void The_start_with_windows_stays_unless_the_argument_sets_it(bool? autostart, bool before, bool after)
    {
        var versionFolder = DefaultVersion();
        _scheduler.Task = TaskFor(versionFolder, before);

        Assert.Equal(ExitCode.Ok, Run(new CliMode.Register(Autostart: autostart), versionFolder));

        Assert.Equal(after, Assert.Single(_scheduler.Task!.Triggers.Items).Enabled);
    }

    [Fact]
    public void One_enabled_logon_trigger_of_several_counts_as_on()
    {
        var versionFolder = DefaultVersion();
        _scheduler.Task = FakeDefinition.Installed(
            new FakeTrigger { Type = FakeDefinition.Logon, Enabled = false },
            new FakeTrigger { Type = FakeDefinition.Logon, Enabled = true });

        Assert.Equal(ExitCode.Ok, Run(new CliMode.Register(), versionFolder));

        Assert.True(Assert.Single(_scheduler.Task!.Triggers.Items).Enabled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Without_a_task_or_a_logon_trigger_the_app_starts_with_windows(bool withTask)
    {
        var versionFolder = DefaultVersion();
        if (withTask)
        {
            _scheduler.Task = FakeDefinition.Installed(new FakeTrigger { Type = FakeDefinition.Boot, Enabled = false });
        }

        Assert.Equal(ExitCode.Ok, Run(new CliMode.Register(), versionFolder));

        var trigger = Assert.Single(_scheduler.Task!.Triggers.Items);
        Assert.Equal((FakeDefinition.Logon, true), (trigger.Type, trigger.Enabled));
    }

    // E06-REQ-02: --check asks only about the task and writes nothing, also no log.
    [Theory]
    [InlineData("2.0.0", true, ExitCode.NewerInstalled)]
    [InlineData("1.2.0", true, ExitCode.Ok)]
    [InlineData("1.1.0", true, ExitCode.Ok)]
    [InlineData("2.0.0", false, ExitCode.Ok)]
    [InlineData("tools", true, ExitCode.Ok)]
    [InlineData(null, true, ExitCode.Ok)]
    public void Check_reports_only_a_newer_version_of_the_task(string? installed, bool exeExists, ExitCode expected)
    {
        if (installed is not null)
        {
            var folder = SetupSandbox.Version(_sandbox.DefaultInstallRoot, installed);
            _scheduler.Task = TaskFor(folder);
            if (!exeExists)
            {
                File.Delete(Path.Combine(folder, "MediaStation.exe"));
            }
        }

        var self = SetupSandbox.Version(Path.Combine(_sandbox.Root, "package"), "1.2.0.partial");
        var before = _sandbox.Snapshot();

        Assert.Equal(expected, Run(new CliMode.Register(Check: true), self));

        Assert.Equal(before, _sandbox.Snapshot());
        Assert.Null(InstallEntry.Read(_sandbox.Registry));
        Assert.Empty(_scheduler.Registrations);
        Assert.Empty(_logFolders);
    }

    [Fact]
    public void Check_with_a_scheduler_that_does_not_answer_fails()
    {
        _scheduler.ReadFailure = new InvalidOperationException("The service is not available.");

        Assert.Equal(ExitCode.RegisterFailed, Run(new CliMode.Register(Check: true), DefaultVersion()));

        Assert.Contains("cannot be read", _error.ToString());
        Assert.Empty(_logFolders);
    }
}
