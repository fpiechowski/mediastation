using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using MediaStation.Core.Install;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 5.5 (AD-17, AD-18): runs the real <c>tools/install.ps1</c> in PowerShell 7 and in Windows PowerShell 5.1 on a small zip with an empty
/// <c>MediaStation.exe</c>. Each run goes through a driver script that replaces the five task commands with its own functions and gives the child process a
/// <c>LOCALAPPDATA</c> in a temporary folder, so no run touches the real Task Scheduler, the real install folders or the real data root. The tests check the
/// files and folders of the install and read <c>install.json</c> with the reader of the app (<see cref="DataRootResolution"/>). What a stub cannot show, the shape of
/// the registered task, stays in the live checks. These tests start no check, no app, no browser and no window.
/// </summary>
public class InstallScriptTests
{
    private const string Version = "0.0.0-test.1";
    private static readonly string[] DataFolders = ["config", "data", "profiles", "logs"];
    private static readonly string[] TaskCommands =
    [
        "New-ScheduledTaskAction", "New-ScheduledTaskTrigger", "New-ScheduledTaskPrincipal", "New-ScheduledTaskSettingsSet", "Register-ScheduledTask",
    ];

    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);

    // The driver puts the five task commands in its own scope as functions and refuses to call install.ps1 when one of them resolves to anything else (exit 99).
    // It takes the arguments as a hashtable splat: a text array would pass -Package as a positional value.
    private const string Driver = """
        param([string]$InstallScript, [string]$StubLog, [string]$Package, [string]$InstallRoot, [string]$DataRoot = '', [string]$TaskName)
        $ErrorActionPreference = 'Stop'
        function Write-StubRecord { param([string]$Command, $Bound)
            $p = [ordered]@{}
            foreach ($k in $Bound.Keys) { $p[$k] = [string]$Bound[$k] }
            $line = ([pscustomobject]@{ command = $Command; parameters = [pscustomobject]$p } | ConvertTo-Json -Compress -Depth 4)
            [System.IO.File]::AppendAllText($StubLog, $line + "`n")
        }
        function New-ScheduledTaskAction { param($Execute, $Argument, $WorkingDirectory) Write-StubRecord 'New-ScheduledTaskAction' $PSBoundParameters; [pscustomobject]@{ stub = 'action' } }
        function New-ScheduledTaskTrigger { param([switch]$AtLogOn, $User) Write-StubRecord 'New-ScheduledTaskTrigger' $PSBoundParameters; [pscustomobject]@{ stub = 'trigger' } }
        function New-ScheduledTaskPrincipal { param($UserId, $LogonType, $RunLevel) Write-StubRecord 'New-ScheduledTaskPrincipal' $PSBoundParameters; [pscustomobject]@{ stub = 'principal' } }
        function New-ScheduledTaskSettingsSet { param($ExecutionTimeLimit, $Priority, [switch]$AllowStartIfOnBatteries, [switch]$DontStopIfGoingOnBatteries, $MultipleInstances) Write-StubRecord 'New-ScheduledTaskSettingsSet' $PSBoundParameters; [pscustomobject]@{ stub = 'settings' } }
        function Register-ScheduledTask { param($TaskName, $Action, $Trigger, $Principal, $Settings, [switch]$Force) Write-StubRecord 'Register-ScheduledTask' $PSBoundParameters; [pscustomobject]@{ stub = 'task' } }
        foreach ($name in 'New-ScheduledTaskAction', 'New-ScheduledTaskTrigger', 'New-ScheduledTaskPrincipal', 'New-ScheduledTaskSettingsSet', 'Register-ScheduledTask') {
            $c = Get-Command $name
            if ($c.CommandType -ne 'Function' -or $c.ScriptBlock.File -ne $PSCommandPath) { [Console]::Error.WriteLine("STUB GUARD: $name resolves to $($c.CommandType) $($c.Source), not to a function of the driver"); exit 99 }
        }
        Write-StubRecord 'PSHost' @{ Major = $PSVersionTable.PSVersion.Major }
        $a = @{ Package = $Package; InstallRoot = $InstallRoot; TaskName = $TaskName }
        if ($DataRoot -ne '') { $a.DataRoot = $DataRoot }
        & $InstallScript @a
        exit $LASTEXITCODE
        """;

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_good_install_with_DataRoot_makes_the_version_folder_install_json_and_the_data_folders_only_in_the_data_root(string host, string edition)
    {
        using var scene = new Scene(host, edition);
        var before = scene.SnapshotRealDataRoot();

        var run = scene.Install(withDataRoot: true);

        scene.AssertGoodInstall(run, withDataRoot: true, expectedRegistrations: 1);
        scene.AssertRealDataRootUnchanged(before);
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_second_install_of_the_same_version_is_already_installed_and_keeps_the_exe(string host, string edition)
    {
        using var scene = new Scene(host, edition);
        var before = scene.SnapshotRealDataRoot();
        scene.AssertGoodInstall(scene.Install(withDataRoot: true), withDataRoot: true, expectedRegistrations: 1);
        var old = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(scene.ExePath, old);

        var run = scene.Install(withDataRoot: true);

        scene.AssertGoodInstall(run, withDataRoot: true, expectedRegistrations: 2);
        Assert.True(
            run.Lines.Any(line => line.Contains("already installed", StringComparison.Ordinal)),
            scene.Describe("the second run must say that the version is already installed", run));
        Assert.True(
            File.GetLastWriteTimeUtc(scene.ExePath) == old,
            scene.Describe($"the second run must keep the exe, but its write time is {File.GetLastWriteTimeUtc(scene.ExePath):O}", run));
        scene.AssertRealDataRootUnchanged(before);
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void An_install_without_DataRoot_writes_install_json_without_dataRoot_and_the_folders_in_the_default_data_root(string host, string edition)
    {
        using var scene = new Scene(host, edition);
        var before = scene.SnapshotRealDataRoot();

        var run = scene.Install(withDataRoot: false);

        scene.AssertGoodInstall(run, withDataRoot: false, expectedRegistrations: 1);
        scene.AssertRealDataRootUnchanged(before);
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void An_install_over_an_installed_version_repairs_a_bad_install_json(string host, string edition)
    {
        using var scene = new Scene(host, edition);
        var before = scene.SnapshotRealDataRoot();
        scene.AssertGoodInstall(scene.Install(withDataRoot: true), withDataRoot: true, expectedRegistrations: 1);
        var old = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(scene.ExePath, old);
        File.WriteAllText(scene.InstallJsonPath, "{\"schemaVersion\":2}", new UTF8Encoding(false));
        var broken = DataRootResolution.Resolve(new InstallFile.Text(File.ReadAllText(scene.InstallJsonPath)), scene.LocalAppData);
        Assert.True(broken is DataRootResolution.Invalid, $"the bad install.json must be Invalid before the repair, but the reader gave {broken}.");

        var run = scene.Install(withDataRoot: true);

        scene.AssertGoodInstall(run, withDataRoot: true, expectedRegistrations: 2);
        Assert.True(
            run.Lines.Any(line => line.Contains("already installed", StringComparison.Ordinal)),
            scene.Describe("the repair run must say that the version is already installed", run));
        Assert.True(
            File.GetLastWriteTimeUtc(scene.ExePath) == old,
            scene.Describe($"the repair run must keep the exe, but its write time is {File.GetLastWriteTimeUtc(scene.ExePath):O}", run));
        scene.AssertRealDataRootUnchanged(before);
    }

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MediaStation.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("MediaStation.slnx not found.");
    }

    private sealed record Run(int ExitCode, string[] Lines);

    private sealed record StubRecord(string Command, Dictionary<string, string> Parameters);

    // One temporary folder with the zip, the driver, the stub log, the install root, the data root and the LOCALAPPDATA of the child process.
    private sealed class Scene : IDisposable
    {
        private readonly string _host;
        private readonly string _edition;
        private readonly string _root;
        private readonly string _driver;
        private readonly string _package;

        public Scene(string host, string edition)
        {
            _host = host;
            _edition = edition;
            _root = Path.Combine(Path.GetTempPath(), "install-script-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            LocalAppData = Path.Combine(_root, "localappdata");
            InstallRoot = Path.Combine(_root, "install");
            DataRoot = Path.Combine(_root, "data");
            StubLog = Path.Combine(_root, "stub-log.jsonl");
            TaskName = "MediaStation-InstallTest-" + Guid.NewGuid().ToString("N");
            _driver = Path.Combine(_root, "driver.ps1");
            File.WriteAllText(_driver, Driver.ReplaceLineEndings("\r\n"), new UTF8Encoding(false));
            _package = Path.Combine(_root, $"MediaStation-{Version}-win-x64.zip");
            using (var zip = ZipFile.Open(_package, ZipArchiveMode.Create))
            {
                zip.CreateEntry("MediaStation.exe");
            }
        }

        public string LocalAppData { get; }

        public string InstallRoot { get; }

        public string DataRoot { get; }

        public string StubLog { get; }

        public string TaskName { get; }

        public string VersionDir => Path.Combine(InstallRoot, Version);

        public string ExePath => Path.Combine(VersionDir, "MediaStation.exe");

        public string InstallJsonPath => Path.Combine(InstallRoot, "install.json");

        public void Dispose()
        {
            try
            {
                Directory.Delete(_root, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        // The folders of the real data root of this process, as they exist before a run: the run must not change them.
        public Dictionary<string, bool> SnapshotRealDataRoot()
        {
            var real = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), DataRootResolution.DefaultFolderName);
            return DataFolders.ToDictionary(name => name, name => Directory.Exists(Path.Combine(real, name)));
        }

        public void AssertRealDataRootUnchanged(Dictionary<string, bool> before)
        {
            var after = SnapshotRealDataRoot();
            foreach (var name in DataFolders)
            {
                Assert.True(before[name] == after[name], $"{_edition}: the real %LOCALAPPDATA%\\{DataRootResolution.DefaultFolderName}\\{name} existed={before[name]} before the run and existed={after[name]} after it.");
            }
        }

        // Runs tools/install.ps1 through the driver; LOCALAPPDATA of the child is <tmp>\localappdata in every case.
        public Run Install(bool withDataRoot)
        {
            var root = FindRepoRoot();
            var info = new ProcessStartInfo(_host)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = root,
            };
            info.Environment["LOCALAPPDATA"] = LocalAppData;
            var arguments = new List<string>
            {
                "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", _driver,
                "-InstallScript", Path.Combine(root, "tools", "install.ps1"),
                "-StubLog", StubLog,
                "-Package", _package,
                "-InstallRoot", InstallRoot,
                "-TaskName", TaskName,
            };
            if (withDataRoot)
            {
                arguments.AddRange(["-DataRoot", DataRoot]);
            }

            foreach (var argument in arguments)
            {
                info.ArgumentList.Add(argument);
            }

            Process process;
            try
            {
                process = Process.Start(info) ?? throw new InvalidOperationException($"{_host} did not start.");
            }
            catch (Win32Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"{_edition} ({_host}) is needed to run tools/install.ps1, and it did not start: {ex.Message}");
            }

            using (process)
            {
                var errorTask = process.StandardError.ReadToEndAsync();
                var outputTask = process.StandardOutput.ReadToEndAsync();
                if (!process.WaitForExit((int)Limit.TotalMilliseconds))
                {
                    process.Kill(entireProcessTree: true);
                    throw new Xunit.Sdk.XunitException($"tools/install.ps1 in {_edition} did not end within {Limit.TotalMinutes:0} min; its process tree was stopped.");
                }

                // WaitForExit with a time limit does not wait for the end of the redirected streams: read them after it, then the lines are whole.
                process.WaitForExit();
                var output = outputTask.GetAwaiter().GetResult();
                var error = errorTask.GetAwaiter().GetResult();
                return new Run(process.ExitCode, (output + "\n" + error).Split('\n').Select(line => line.TrimEnd('\r')).ToArray());
            }
        }

        public string Describe(string problem, Run run) =>
            $"{_edition}: {problem}. tools/install.ps1 exited with {run.ExitCode}.{Environment.NewLine}Output:{Environment.NewLine}{string.Join(Environment.NewLine, run.Lines)}";

        // The matrix rows (a), (b1), (b2) and (c) share this: the state after a good run, whichever run it is.
        public void AssertGoodInstall(Run run, bool withDataRoot, int expectedRegistrations)
        {
            Assert.True(run.ExitCode == 0, Describe("the install must exit 0", run));
            Assert.True(File.Exists(ExePath), Describe($"the version folder must hold {ExePath}", run));

            Assert.True(File.Exists(InstallJsonPath), Describe($"{InstallJsonPath} must exist", run));
            var bytes = File.ReadAllBytes(InstallJsonPath);
            Assert.True(!(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF), Describe("install.json must have no UTF-8 BOM", run));
            var text = Encoding.UTF8.GetString(bytes);
            using (var document = JsonDocument.Parse(text))
            {
                var json = document.RootElement;
                Assert.True(
                    json.TryGetProperty("schemaVersion", out var schema) && schema.ValueKind == JsonValueKind.Number && schema.TryGetInt32(out var version) && version == 1,
                    Describe($"install.json must have schemaVersion 1: {text}", run));
                Assert.True(
                    json.TryGetProperty("taskName", out var task) && task.ValueKind == JsonValueKind.String && task.GetString() == TaskName,
                    Describe($"install.json must have the taskName {TaskName}: {text}", run));
                if (withDataRoot)
                {
                    Assert.True(
                        json.TryGetProperty("dataRoot", out var dataRoot) && dataRoot.ValueKind == JsonValueKind.String && dataRoot.GetString() == DataRoot,
                        Describe($"install.json must have the dataRoot {DataRoot}: {text}", run));
                }
                else
                {
                    Assert.True(!json.TryGetProperty("dataRoot", out _), Describe($"install.json must have no dataRoot: {text}", run));
                }
            }

            var expectedRoot = withDataRoot ? DataRoot : Path.Combine(LocalAppData, DataRootResolution.DefaultFolderName);
            var resolution = DataRootResolution.Resolve(new InstallFile.Text(text), LocalAppData);
            Assert.True(
                resolution == new DataRootResolution.Resolved(expectedRoot, new DataRootResolution.InstallInfo(TaskName)),
                Describe($"the reader of the app must give Resolved({expectedRoot}, InstallInfo({TaskName})), but it gave {resolution}", run));

            foreach (var name in DataFolders)
            {
                Assert.True(Directory.Exists(Path.Combine(expectedRoot, name)), Describe($"{Path.Combine(expectedRoot, name)} must exist", run));
                Assert.True(!Directory.Exists(Path.Combine(VersionDir, name)), Describe($"{name} must not be in the version folder", run));
                Assert.True(!Directory.Exists(Path.Combine(InstallRoot, name)), Describe($"{name} must not be in the install root", run));
            }

            if (withDataRoot)
            {
                Assert.True(
                    !Directory.Exists(Path.Combine(LocalAppData, DataRootResolution.DefaultFolderName)),
                    Describe("with -DataRoot nothing may be made in the default data root of the child process", run));
            }

            Assert.True(
                Directory.GetFileSystemEntries(InstallRoot).Select(Path.GetFileName).Order(StringComparer.Ordinal)
                    .SequenceEqual(new[] { Version, "install.json" }, StringComparer.Ordinal),
                Describe($"the install root must hold only {Version} and install.json (no .partial folder, no install.json.tmp), but it holds: {string.Join(", ", Directory.GetFileSystemEntries(InstallRoot).Select(Path.GetFileName))}", run));

            AssertStubs(run, expectedRegistrations);
        }

        private void AssertStubs(Run run, int expectedRegistrations)
        {
            Assert.True(File.Exists(StubLog), Describe("the driver must write the stub log", run));
            var records = File.ReadAllLines(StubLog)
                .Where(line => line.Trim().Length > 0)
                .Select(line =>
                {
                    using var document = JsonDocument.Parse(line);
                    var parameters = document.RootElement.GetProperty("parameters").EnumerateObject()
                        .ToDictionary(property => property.Name, property => property.Value.GetString() ?? string.Empty);
                    return new StubRecord(document.RootElement.GetProperty("command").GetString() ?? string.Empty, parameters);
                })
                .ToList();

            var registrations = records.Where(record => record.Command == "Register-ScheduledTask").ToList();
            Assert.True(registrations.Count == expectedRegistrations, Describe($"the stub log must hold {expectedRegistrations} Register-ScheduledTask record(s), but holds {registrations.Count}", run));
            Assert.True(
                registrations.All(record => record.Parameters.GetValueOrDefault("TaskName") == TaskName),
                Describe($"each Register-ScheduledTask record must have the TaskName {TaskName}", run));
            foreach (var command in TaskCommands)
            {
                Assert.True(records.Count(record => record.Command == command) == expectedRegistrations, Describe($"the stub log must hold {expectedRegistrations} record(s) of {command}", run));
            }

            // The values that install.ps1 hands to the cmdlets (the stubs keep them as text). What Task Scheduler stores from them stays in the live check.
            // The child runs as the user of this test process, and install.ps1 must give that user to the principal and to the trigger.
            var user = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
            var principals = records.Where(record => record.Command == "New-ScheduledTaskPrincipal").ToList();
            var triggers = records.Where(record => record.Command == "New-ScheduledTaskTrigger").ToList();
            Assert.True(
                principals.All(record =>
                    record.Parameters.GetValueOrDefault("LogonType") == "Interactive"
                    && record.Parameters.GetValueOrDefault("RunLevel") == "Limited"
                    && record.Parameters.GetValueOrDefault("UserId") == user)
                && triggers.All(record =>
                    record.Parameters.GetValueOrDefault("AtLogOn") == "True"
                    && record.Parameters.GetValueOrDefault("User") == user),
                Describe($"each principal must be interactive and limited for {user}, and each trigger must be at logon of {user}", run));
            var settings = records.Where(record => record.Command == "New-ScheduledTaskSettingsSet").ToList();
            Assert.True(
                settings.All(record =>
                    record.Parameters.GetValueOrDefault("ExecutionTimeLimit") == "00:00:00"
                    && record.Parameters.GetValueOrDefault("Priority") == "4"
                    && record.Parameters.GetValueOrDefault("MultipleInstances") == "IgnoreNew"
                    && record.Parameters.GetValueOrDefault("AllowStartIfOnBatteries") == "True"
                    && record.Parameters.GetValueOrDefault("DontStopIfGoingOnBatteries") == "True"),
                Describe("each settings set must have no time limit, priority 4, MultipleInstances IgnoreNew and the battery switches", run));
            Assert.True(
                registrations.All(record => record.Parameters.GetValueOrDefault("Force") == "True"),
                Describe("each Register-ScheduledTask record must have -Force", run));
            // Register-ScheduledTask must get the objects that the four other stubs return; a stub object as text is "@{stub=<kind>}".
            Assert.True(
                registrations.All(record =>
                    record.Parameters.GetValueOrDefault("Action") == "@{stub=action}"
                    && record.Parameters.GetValueOrDefault("Trigger") == "@{stub=trigger}"
                    && record.Parameters.GetValueOrDefault("Principal") == "@{stub=principal}"
                    && record.Parameters.GetValueOrDefault("Settings") == "@{stub=settings}"),
                Describe("each Register-ScheduledTask record must get the action, the trigger, the principal and the settings of the other stubs", run));

            // The host must be the edition that the theory row names: 7 or later for pwsh, 5 for powershell.
            var hosts = records.Where(record => record.Command == "PSHost").ToList();
            Assert.True(
                hosts.Count == expectedRegistrations
                && hosts.All(record => int.TryParse(record.Parameters.GetValueOrDefault("Major"), out var major) && (_host == "pwsh" ? major >= 7 : major == 5)),
                Describe($"the driver must run in {_edition}, but the host records are: {string.Join(", ", hosts.Select(record => record.Parameters.GetValueOrDefault("Major")))}", run));

            var actions = records.Where(record => record.Command == "New-ScheduledTaskAction").ToList();
            Assert.True(
                actions.All(record =>
                    record.Parameters.GetValueOrDefault("Execute") == ExePath
                    && record.Parameters.GetValueOrDefault("Argument") == "--supervise"
                    && record.Parameters.GetValueOrDefault("WorkingDirectory") == VersionDir),
                Describe($"each New-ScheduledTaskAction record must run {ExePath} with --supervise in {VersionDir}", run));
        }
    }
}
