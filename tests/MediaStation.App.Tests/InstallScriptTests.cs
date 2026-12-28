using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using MediaStation.Core.Install;

namespace MediaStation.App.Tests;

/// <summary>
/// Ticket 5.5 and 6.2 (AD-17, AD-18, AD-32): runs the real <c>tools/install.ps1</c> in PowerShell 7 and in Windows PowerShell 5.1 on a small zip with an
/// empty <c>MediaStation.exe</c>. Each run goes through a driver script that replaces <c>Start-Process</c> with its own function and gives the child
/// process a <c>LOCALAPPDATA</c> in a temporary folder. That function records the call and runs the exe of this test project in its place
/// (<see cref="RegisterStandIn"/>): the real <c>--register</c> on the folder of the test, with a fake Task Scheduler. So no run touches the real Task
/// Scheduler, the real install folders, the real data root, the registry or the Start menu. The driver replaces every command of the
/// <c>ScheduledTasks</c> module, <c>schtasks</c> and <c>schtasks.exe</c> with a stub that stops the process with exit code 99.
/// After each run the tests compare the whole tree (entries, sizes, write times) of the real data root and of the default install root under the real
/// <c>LOCALAPPDATA</c> with the tree from before the run, so a leak fails the test and names the entry. The shape of the registered task is in
/// <see cref="RegisterModeTests"/> and in the live checks. These tests start no check, no app, no browser and no window.
/// </summary>
public class InstallScriptTests
{
    private const string Version = "0.0.0-test.1";
    private static readonly string[] DataFolders = ["config", "data", "profiles", "logs"];
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);

    // The driver puts Start-Process in its own scope as a function: it records the call and starts the stand-in of the program with the same
    // argument line. Every command of the ScheduledTasks module, schtasks and schtasks.exe become one deny function that ends the process with exit
    // code 99 ([Environment]::Exit, because install.ps1 catches exceptions and turns them into exit code 1). The driver refuses to call install.ps1
    // when one of these names resolves to anything else (exit 99). The startup hook is set only around the stand-in, because PowerShell 7 is a .NET
    // process too. It takes the arguments as a hashtable splat: a text array would pass -Package as a positional value.
    private const string Driver = """
        param([string]$InstallScript, [string]$StubLog, [string]$Package, [string]$InstallRoot, [string]$DataRoot = '', [string]$TaskName,
            [string]$StandInExe, [string]$StandInHook, [string]$StandInFolder, [string]$StandInExit = '')
        $ErrorActionPreference = 'Stop'
        $module = @(Get-Command -Module ScheduledTasks -ErrorAction SilentlyContinue | ForEach-Object Name)
        if ($module -notcontains 'Register-ScheduledTask') { [Console]::Error.WriteLine('STUB GUARD: the ScheduledTasks module is not there to deny'); exit 99 }
        function Write-StubRecord { param([string]$Command, $Bound)
            $p = [ordered]@{}
            foreach ($k in $Bound.Keys) { $p[$k] = [string]$Bound[$k] }
            $line = ([pscustomobject]@{ command = $Command; parameters = [pscustomobject]$p } | ConvertTo-Json -Compress -Depth 4)
            [System.IO.File]::AppendAllText($StubLog, $line + "`n")
        }
        function Start-Process { param($FilePath, $ArgumentList, [switch]$Wait, [switch]$PassThru, [switch]$NoNewWindow)
            Write-StubRecord 'Start-Process' $PSBoundParameters
            $env:MEDIASTATION_TEST_REGISTER_STANDIN = $StandInFolder
            $env:MEDIASTATION_TEST_REGISTER_EXE = $FilePath
            $env:MEDIASTATION_TEST_REGISTER_EXIT = $StandInExit
            $env:DOTNET_STARTUP_HOOKS = $StandInHook
            try { Microsoft.PowerShell.Management\Start-Process -FilePath $StandInExe -ArgumentList $ArgumentList -Wait:$Wait -PassThru:$PassThru -NoNewWindow:$NoNewWindow }
            finally { $env:DOTNET_STARTUP_HOOKS = $null }
        }
        $deny = { [Console]::Error.WriteLine("STUB GUARD: install.ps1 called $($MyInvocation.MyCommand.Name), which the test does not allow"); [Environment]::Exit(99) }
        $denied = @($module) + @('schtasks', 'schtasks.exe')
        foreach ($n in $denied) { Set-Item -LiteralPath "function:script:$n" -Value $deny }
        foreach ($name in @($denied) + @('Start-Process')) {
            $c = Get-Command $name | Select-Object -First 1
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

        var run = scene.Install(withDataRoot: true);

        scene.AssertGoodInstall(run, withDataRoot: true, expectedRuns: 1);
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_second_install_of_the_same_version_is_already_installed_and_keeps_the_exe(string host, string edition)
    {
        using var scene = new Scene(host, edition);
        scene.AssertGoodInstall(scene.Install(withDataRoot: true), withDataRoot: true, expectedRuns: 1);
        var old = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(scene.ExePath, old);

        var run = scene.Install(withDataRoot: true);

        scene.AssertGoodInstall(run, withDataRoot: true, expectedRuns: 2);
        Assert.True(
            run.Lines.Any(line => line.Contains("already installed", StringComparison.Ordinal)),
            scene.Describe("the second run must say that the version is already installed", run));
        Assert.True(
            File.GetLastWriteTimeUtc(scene.ExePath) == old,
            scene.Describe($"the second run must keep the exe, but its write time is {File.GetLastWriteTimeUtc(scene.ExePath):O}", run));
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void An_install_without_DataRoot_writes_install_json_without_dataRoot_and_the_folders_in_the_default_data_root(string host, string edition)
    {
        using var scene = new Scene(host, edition);

        var run = scene.Install(withDataRoot: false);

        scene.AssertGoodInstall(run, withDataRoot: false, expectedRuns: 1);
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void An_install_over_an_installed_version_repairs_a_bad_install_json(string host, string edition)
    {
        using var scene = new Scene(host, edition);
        scene.AssertGoodInstall(scene.Install(withDataRoot: true), withDataRoot: true, expectedRuns: 1);
        var old = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(scene.ExePath, old);
        File.WriteAllText(scene.InstallJsonPath, "{\"schemaVersion\":2}", new UTF8Encoding(false));
        var broken = DataRootResolution.Resolve(new InstallFile.Text(File.ReadAllText(scene.InstallJsonPath)), scene.LocalAppData);
        Assert.True(broken is DataRootResolution.Invalid, $"the bad install.json must be Invalid before the repair, but the reader gave {broken}.");

        var run = scene.Install(withDataRoot: true);

        scene.AssertGoodInstall(run, withDataRoot: true, expectedRuns: 2);
        Assert.True(
            run.Lines.Any(line => line.Contains("already installed", StringComparison.Ordinal)),
            scene.Describe("the repair run must say that the version is already installed", run));
        Assert.True(
            File.GetLastWriteTimeUtc(scene.ExePath) == old,
            scene.Describe($"the repair run must keep the exe, but its write time is {File.GetLastWriteTimeUtc(scene.ExePath):O}", run));
    }

    // DW-597 (E06-REQ-04): the script gives no --autostart, so a start with Windows that the user turned off stays off.
    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_second_install_keeps_the_start_with_Windows_that_the_user_turned_off(string host, string edition)
    {
        using var scene = new Scene(host, edition);
        scene.AssertGoodInstall(scene.Install(withDataRoot: true), withDataRoot: true, expectedRuns: 1);
        var tasks = RegisterStandIn.ReadTasks(scene.Root);
        tasks[scene.TaskName] = tasks[scene.TaskName] with { Enabled = false };
        RegisterStandIn.WriteTasks(scene.Root, tasks);

        var run = scene.Install(withDataRoot: true);

        Assert.True(run.ExitCode == 0, scene.Describe("the second install must exit 0", run));
        Assert.False(RegisterStandIn.ReadTasks(scene.Root)[scene.TaskName].Enabled, scene.Describe("the trigger must stay off", run));
    }

    // Both editions build one command line: a value with a space, a quote or a backslash at its end must reach the program as it was given.
    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void Values_with_spaces_quotes_and_an_end_backslash_reach_the_program_unchanged(string host, string edition)
    {
        using var scene = new Scene(host, edition);
        scene.TaskName = "Stacja \"A\" " + Guid.NewGuid().ToString("N");
        scene.DataRoot = Path.Combine(scene.Root, "dane stacji") + "\\";

        var run = scene.Install(withDataRoot: true);

        Assert.True(run.ExitCode == 0, scene.Describe("the install must exit 0", run));
        Assert.Equal(["--register", "--task-name", scene.TaskName, "--data-root", scene.DataRoot], Assert.Single(scene.Calls()));
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7", "22", "exit code 22")]
    [InlineData("pwsh", "PowerShell 7", "2", "older than this script")]
    [InlineData("powershell", "Windows PowerShell 5.1", "22", "exit code 22")]
    [InlineData("powershell", "Windows PowerShell 5.1", "2", "older than this script")]
    public void A_failure_of_the_program_fails_the_install_and_names_the_code(string host, string edition, string exit, string reason)
    {
        using var scene = new Scene(host, edition);
        scene.StandInExit = exit;

        var run = scene.Install(withDataRoot: true);

        Assert.True(run.ExitCode == 1, scene.Describe("the install must exit 1", run));
        Assert.True(
            run.Lines.Any(line => line.Contains(reason, StringComparison.Ordinal)),
            scene.Describe($"the output must say '{reason}'", run));
        Assert.Single(scene.Calls());
    }

    // A command of the ScheduledTasks module or schtasks (ticket 5.10): the copy of install.ps1 calls it after it starts the program, and the driver
    // must end the process with exit code 99. The copy lives in the scene folder, so the file in the repo does not change.
    [Theory]
    [InlineData("pwsh", "PowerShell 7", "Start-ScheduledTask -TaskName $TaskName")]
    [InlineData("pwsh", "PowerShell 7", "Register-ScheduledTask -TaskName $TaskName")]
    [InlineData("pwsh", "PowerShell 7", "schtasks /Run /TN $TaskName")]
    [InlineData("pwsh", "PowerShell 7", "schtasks.exe /Run /TN $TaskName")]
    [InlineData("powershell", "Windows PowerShell 5.1", "Start-ScheduledTask -TaskName $TaskName")]
    [InlineData("powershell", "Windows PowerShell 5.1", "Register-ScheduledTask -TaskName $TaskName")]
    [InlineData("powershell", "Windows PowerShell 5.1", "schtasks /Run /TN $TaskName")]
    [InlineData("powershell", "Windows PowerShell 5.1", "schtasks.exe /Run /TN $TaskName")]
    public void A_task_command_in_the_install_stops_it_with_the_guard_code(string host, string edition, string line)
    {
        using var scene = new Scene(host, edition);
        var copy = scene.WriteInstallScriptCopyWithLineAfterTheStart(line);
        var name = line.Split(' ')[0];

        var run = scene.Install(withDataRoot: true, installScript: copy);

        Assert.True(run.ExitCode == 99, scene.Describe($"a call of {name} must end the process with the guard code 99", run));
        Assert.True(
            run.Lines.Any(text => text.Contains($"STUB GUARD: install.ps1 called {name},", StringComparison.Ordinal)),
            scene.Describe($"the output must hold the line 'STUB GUARD: install.ps1 called {name},'", run));
    }

    [Fact]
    public void The_tree_snapshot_sees_added_removed_and_changed_entries()
    {
        var root = Path.Combine(Path.GetTempPath(), "install-script-snapshot-" + Guid.NewGuid().ToString("N"));
        try
        {
            var absent = SnapshotTree(root);
            Assert.True(absent.Count == 0, "a root that does not exist must give an empty snapshot.");

            Directory.CreateDirectory(root);
            Assert.Equal(new[] { "added ." }, CompareTrees(absent, SnapshotTree(root)));

            var old = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Directory.CreateDirectory(Path.Combine(root, "kept"));
            File.WriteAllText(Path.Combine(root, "a.txt"), "aaa");
            File.WriteAllText(Path.Combine(root, "b.txt"), "bbb");
            File.WriteAllText(Path.Combine(root, "kept", "c.txt"), "ccc");
            foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                File.SetLastWriteTimeUtc(path, old);
            }

            var start = SnapshotTree(root);
            Assert.Equal(new[] { ".", "a.txt", "b.txt", "kept", "kept/c.txt" }, start.Keys);
            Assert.Empty(CompareTrees(start, SnapshotTree(root)));

            File.SetLastWriteTimeUtc(Path.Combine(root, "a.txt"), old.AddDays(1));
            Assert.Equal(new[] { "changed a.txt" }, CompareTrees(start, SnapshotTree(root)));
            File.SetLastWriteTimeUtc(Path.Combine(root, "a.txt"), old);
            Assert.Empty(CompareTrees(start, SnapshotTree(root)));

            File.WriteAllText(Path.Combine(root, "b.txt"), "bbbbbb");
            File.SetLastWriteTimeUtc(Path.Combine(root, "b.txt"), old);
            Assert.Equal(new[] { "changed b.txt" }, CompareTrees(start, SnapshotTree(root)));
            File.WriteAllText(Path.Combine(root, "b.txt"), "bbb");
            File.SetLastWriteTimeUtc(Path.Combine(root, "b.txt"), old);

            File.WriteAllText(Path.Combine(root, "new.txt"), "n");
            Directory.CreateDirectory(Path.Combine(root, "newdir"));
            File.Delete(Path.Combine(root, "kept", "c.txt"));
            var diffs = CompareTrees(start, SnapshotTree(root));
            Assert.Contains("added new.txt", diffs);
            Assert.Contains("added newdir", diffs);
            Assert.Contains("removed kept/c.txt", diffs);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    // The tree of a root as one entry per line: the path relative to the root ('.' is the root, '/' separates), then 'dir|<write ticks>' or 'file|<size>|<write ticks>'.
    // A root that does not exist gives an empty snapshot, so its creation is 'added .'. Hidden and system entries count, and an unreadable entry fails the run.
    internal static SortedDictionary<string, string> SnapshotTree(string root)
    {
        var snapshot = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (!Directory.Exists(root))
        {
            return snapshot;
        }

        var top = new DirectoryInfo(root);
        snapshot["."] = $"dir|{top.LastWriteTimeUtc.Ticks}";
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };
        foreach (var entry in top.EnumerateFileSystemInfos("*", options))
        {
            var key = Path.GetRelativePath(root, entry.FullName).Replace('\\', '/');
            snapshot[key] = entry is FileInfo file ? $"file|{file.Length}|{file.LastWriteTimeUtc.Ticks}" : $"dir|{entry.LastWriteTimeUtc.Ticks}";
        }

        return snapshot;
    }

    // The differences between two snapshots, in ordinal order of the path: 'added <path>', 'removed <path>', 'changed <path>'. No differences give an empty list.
    internal static List<string> CompareTrees(SortedDictionary<string, string> before, SortedDictionary<string, string> after)
    {
        var differences = new List<string>();
        foreach (var key in before.Keys.Union(after.Keys).Order(StringComparer.Ordinal))
        {
            var inBefore = before.TryGetValue(key, out var was);
            var inAfter = after.TryGetValue(key, out var now);
            if (inBefore && !inAfter)
            {
                differences.Add($"removed {key}");
            }
            else if (!inBefore && inAfter)
            {
                differences.Add($"added {key}");
            }
            else if (was != now)
            {
                differences.Add($"changed {key}");
            }
        }

        return differences;
    }

    // The roots that a run of install.ps1 must not change: the real data root and the default install root, under the real LOCALAPPDATA of this process.
    private static string[] RealRoots()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return [Path.Combine(local, DataRootResolution.DefaultFolderName), Path.Combine(local, "Programs", "MediaStation")];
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
            LocalAppData = Path.Combine(_root, RegisterStandIn.LocalAppDataFolder);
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

        /// <summary>The folder of the scene; the stand-in keeps its account here.</summary>
        public string Root => _root;

        public string LocalAppData { get; }

        public string InstallRoot { get; }

        public string DataRoot { get; set; }

        public string StubLog { get; }

        public string TaskName { get; set; }

        public string StandInExit { get; set; } = string.Empty;

        public List<string[]> Calls()
        {
            var path = Path.Combine(_root, RegisterStandIn.CallsFile);
            return File.Exists(path) ? [.. File.ReadAllLines(path).Select(line => JsonSerializer.Deserialize<string[]>(line)!)] : [];
        }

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

        // A copy of tools/install.ps1 in the scene folder, under the same file name, with one more line after the only line that starts the program.
        // The bytes of the file keep their BOM and their line endings. The file in the repo does not change.
        public string WriteInstallScriptCopyWithLineAfterTheStart(string extraLine)
        {
            const string anchor = "Start-Process -FilePath $exePath";
            var original = File.ReadAllBytes(Path.Combine(FindRepoRoot(), "tools", "install.ps1"));
            var hasBom = original.Length >= 3 && original[0] == 0xEF && original[1] == 0xBB && original[2] == 0xBF;
            var lines = new UTF8Encoding(false).GetString(original, hasBom ? 3 : 0, original.Length - (hasBom ? 3 : 0)).Split('\n').ToList();
            var anchors = Enumerable.Range(0, lines.Count).Where(index => lines[index].Contains(anchor, StringComparison.Ordinal)).ToList();
            Assert.True(anchors.Count == 1, $"tools/install.ps1 must hold exactly one line with '{anchor}', but it holds {anchors.Count}.");
            lines.Insert(anchors[0] + 1, extraLine + (lines[anchors[0]].EndsWith('\r') ? "\r" : string.Empty));
            var copyBytes = (hasBom ? new byte[] { 0xEF, 0xBB, 0xBF } : Array.Empty<byte>()).Concat(new UTF8Encoding(false).GetBytes(string.Join('\n', lines))).ToArray();
            Assert.True(!copyBytes.SequenceEqual(original), "the copy of install.ps1 must differ from the original.");
            var folder = Path.Combine(_root, "install-script-copy");
            Directory.CreateDirectory(folder);
            var copy = Path.Combine(folder, "install.ps1");
            File.WriteAllBytes(copy, copyBytes);
            return copy;
        }

        // Runs tools/install.ps1 (or the copy that the caller names) through the driver; LOCALAPPDATA of the child is <tmp>\localappdata in every case.
        // The real data root and the default install root under the real LOCALAPPDATA must be the same after the run as before it, whatever the exit code is;
        // this check comes before any other assertion of the run, so a leak gives its own message with the entries.
        public Run Install(bool withDataRoot, string? installScript = null)
        {
            var root = FindRepoRoot();
            var realBefore = RealRoots().ToDictionary(real => real, SnapshotTree);
            var run = Start(root, withDataRoot, installScript ?? Path.Combine(root, "tools", "install.ps1"));
            foreach (var (real, before) in realBefore)
            {
                var differences = CompareTrees(before, SnapshotTree(real));
                Assert.True(differences.Count == 0, $"{_edition}: the run changed the real {real}: {string.Join(", ", differences)}");
            }

            return run;
        }

        private Run Start(string root, bool withDataRoot, string installScript)
        {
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
                "-InstallScript", installScript,
                "-StubLog", StubLog,
                "-Package", _package,
                "-InstallRoot", InstallRoot,
                "-TaskName", TaskName,
                "-StandInExe", Path.ChangeExtension(typeof(RegisterStandIn).Assembly.Location, ".exe"),
                "-StandInHook", typeof(RegisterStandIn).Assembly.Location,
                "-StandInFolder", _root,
            };
            if (StandInExit.Length > 0)
            {
                arguments.AddRange(["-StandInExit", StandInExit]);
            }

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
        public void AssertGoodInstall(Run run, bool withDataRoot, int expectedRuns)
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

            AssertStubs(run, expectedRuns, withDataRoot);
        }

        private void AssertStubs(Run run, int expectedRuns, bool withDataRoot)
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

            var starts = records.Where(record => record.Command == "Start-Process").ToList();
            Assert.True(starts.Count == expectedRuns, Describe($"the stub log must hold {expectedRuns} start(s) of the program, but holds {starts.Count}", run));
            Assert.True(
                starts.All(record =>
                    record.Parameters.GetValueOrDefault("FilePath") == ExePath
                    && record.Parameters.GetValueOrDefault("Wait") == "True"
                    && record.Parameters.GetValueOrDefault("PassThru") == "True"),
                Describe($"each start must run {ExePath} and wait for its exit code", run));

            string[] arguments = withDataRoot
                ? ["--register", "--task-name", TaskName, "--data-root", DataRoot]
                : ["--register", "--task-name", TaskName];
            var calls = Calls();
            Assert.True(
                calls.Count == expectedRuns && calls.All(call => call.SequenceEqual(arguments)),
                Describe($"the program must get {string.Join(' ', arguments)} {expectedRuns} time(s), but got: {string.Join(" | ", calls.Select(call => string.Join(' ', call)))}", run));

            var user = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
            var task = Assert.Single(RegisterStandIn.ReadTasks(_root));
            Assert.Equal(TaskName, task.Key);
            Assert.Equal(new StandInTask(ExePath, "--supervise", VersionDir, true, user), task.Value);

            // The host must be the edition that the theory row names: 7 or later for pwsh, 5 for powershell.
            var hosts = records.Where(record => record.Command == "PSHost").ToList();
            Assert.True(
                hosts.Count == expectedRuns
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
