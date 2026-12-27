using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 6.1 (AD-32): runs the real <c>tools/installer/get-inno.ps1</c> in PowerShell 7 and in Windows PowerShell 5.1 with a package and a pin file of
/// its own, so no run needs the network or the Inno Setup compiler. The package is a small program that csc.exe of the .NET Framework compiles: when the
/// script runs it, it writes a marker file with its arguments and makes <c>ISCC.exe</c> in its <c>/DIR</c> folder. So a run of a refused package shows in the
/// marker, and the good case shows that the marker does appear. The child gets <c>TEMP</c> and <c>TMP</c> in the folder of the test. The pin file of the
/// repository is checked as data. The cleanup of <c>trial-inno.ps1</c> runs on its own, with a registry key of the test in place of the "Apps" key.
/// These tests start no check, no app, no browser and no window.
/// </summary>
public class InnoPinScriptTests(InnoPinScriptTests.PackageFixture package) : IClassFixture<InnoPinScriptTests.PackageFixture>
{
    private const string UrlPrefix = "https://github.com/jrsoftware/issrc/releases/download/";
    private const string GoodUrl = UrlPrefix + "is-0_0_0/innosetup-test.exe";
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_package_with_the_pinned_sum_is_unpacked_silently_and_only_the_path_of_ISCC_goes_to_stdout(string host, string edition)
    {
        using var scene = new Scene(host, edition, package);
        scene.WritePin(GoodUrl, package.Sha256);

        var run = scene.GetInno();

        Assert.True(run.ExitCode == 0, run.Describe("the script must exit 0"));
        Assert.True(run.OutputLines.SequenceEqual(new[] { Path.Combine(scene.Destination, "ISCC.exe") }), run.Describe("stdout must hold only the path of ISCC.exe"));
        Assert.True(File.Exists(scene.Marker), run.Describe("the package must run"));
        var arguments = File.ReadAllLines(scene.Marker);
        foreach (var argument in new[] { "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CURRENTUSER", "/PORTABLE=1", "/DIR=" + scene.Destination })
        {
            Assert.True(arguments.Contains(argument, StringComparer.Ordinal), run.Describe($"the package must get {argument}, but got: {string.Join(' ', arguments)}"));
        }

        scene.AssertNoDownloadFolder(run);
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_package_with_another_sum_is_refused_and_never_runs(string host, string edition)
    {
        using var scene = new Scene(host, edition, package);
        var pinned = new string('0', 64);
        scene.WritePin(GoodUrl, pinned);

        var run = scene.GetInno();

        Assert.True(run.ExitCode == 1, run.Describe("the script must exit 1"));
        Assert.True(
            run.ErrorText.Contains($"get-inno: the SHA-256 does not match: expected {pinned}, found {package.Sha256}", StringComparison.Ordinal),
            run.Describe("stderr must give the expected and the found sum"));
        scene.AssertNothingRanOrStayed(run);
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7", "https://example.invalid/innosetup-test.exe")]
    [InlineData("pwsh", "PowerShell 7", UrlPrefix + "../../../../other/repo/releases/download/x/innosetup-test.exe")]
    [InlineData("powershell", "Windows PowerShell 5.1", "https://example.invalid/innosetup-test.exe")]
    [InlineData("powershell", "Windows PowerShell 5.1", UrlPrefix + "../../../../other/repo/releases/download/x/innosetup-test.exe")]
    public void A_url_outside_the_releases_of_jrsoftware_issrc_is_refused(string host, string edition, string url)
    {
        using var scene = new Scene(host, edition, package);
        // The package has the pinned sum, so only the url can stop the script; a script that misses the url runs it and uses no network.
        scene.WritePin(url, package.Sha256);

        var run = scene.GetInno();

        Assert.True(run.ExitCode == 1, run.Describe("the script must exit 1"));
        Assert.True(run.ErrorText.Contains($"get-inno: the url of the pin file is not below {UrlPrefix}: {url}", StringComparison.Ordinal), run.Describe("stderr must give the reason"));
        scene.AssertNothingRanOrStayed(run);
    }

    // The package makes its /DIR folder and then fails: the script must not take it as a compiler, and it removes the folder that it made.
    [Theory]
    [InlineData("pwsh", "PowerShell 7", "exit-7", "the unpack ended with exit code 7")]
    [InlineData("pwsh", "PowerShell 7", "no-iscc", "ISCC.exe is not in the destination after the unpack")]
    [InlineData("powershell", "Windows PowerShell 5.1", "exit-7", "the unpack ended with exit code 7")]
    [InlineData("powershell", "Windows PowerShell 5.1", "no-iscc", "ISCC.exe is not in the destination after the unpack")]
    public void A_failed_unpack_is_an_error_and_leaves_no_destination(string host, string edition, string mode, string reason)
    {
        using var scene = new Scene(host, edition, package);
        scene.WritePin(GoodUrl, package.Sha256);

        var run = scene.GetInno(mode);

        scene.AssertFailedUnpack(run, reason);
    }

    // A folder of the caller stays, but the files of the failed package do not: the next run must not refuse it as "not empty".
    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void An_empty_destination_is_kept_and_emptied_after_a_failed_unpack_and_used_by_the_next_run(string host, string edition)
    {
        using var scene = new Scene(host, edition, package);
        scene.WritePin(GoodUrl, package.Sha256);
        Directory.CreateDirectory(scene.Destination);

        var failed = scene.GetInno("exit-7");

        Assert.True(failed.ExitCode == 1, failed.Describe("the script must exit 1"));
        Assert.True(failed.ErrorText.Contains("get-inno: the unpack ended with exit code 7", StringComparison.Ordinal), failed.Describe("stderr must give the reason"));
        Assert.True(Directory.Exists(scene.Destination), failed.Describe("the folder of the caller must stay"));
        Assert.True(Directory.GetFileSystemEntries(scene.Destination).Length == 0, failed.Describe("the files of the package must be removed"));

        var run = scene.GetInno();

        Assert.True(run.ExitCode == 0, run.Describe("the script must take an empty folder"));
        Assert.True(File.Exists(Path.Combine(scene.Destination, "ISCC.exe")), run.Describe("the compiler must be in the folder"));
    }

    // trial-inno.ps1 gives no -PinFile: the script takes the inno.json beside it.
    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void Without_PinFile_the_inno_json_beside_the_script_is_the_pin(string host, string edition)
    {
        using var scene = new Scene(host, edition, package);
        var script = scene.WriteScriptCopyWithOwnPin(GoodUrl, new string('0', 64));
        var refused = scene.GetInno(script: script, pin: "");
        Assert.True(refused.ExitCode == 1, refused.Describe("the script must exit 1"));
        Assert.True(refused.ErrorText.Contains("get-inno: the SHA-256 does not match", StringComparison.Ordinal), refused.Describe("the sum of inno.json must count"));
        scene.AssertNothingRanOrStayed(refused);

        scene.WriteScriptCopyWithOwnPin(GoodUrl, package.Sha256);
        var run = scene.GetInno(script: script, pin: "");
        Assert.True(run.ExitCode == 0, run.Describe("the script must exit 0"));
        Assert.True(File.Exists(scene.Marker), run.Describe("the package must run"));
    }

    public static TheoryData<string, string, string, string> Refusals()
    {
        var data = new TheoryData<string, string, string, string>();
        foreach (var (host, edition) in new[] { ("pwsh", "PowerShell 7"), ("powershell", "Windows PowerShell 5.1") })
        {
            data.Add(host, edition, "no-pin", "the pin file does not exist: ");
            data.Add(host, edition, "no-version", "the pin file has no version: ");
            data.Add(host, edition, "no-url", "the pin file has no url: ");
            data.Add(host, edition, "no-sha256", "the pin file has no sha256: ");
            data.Add(host, edition, "bad-sha256", "the sha256 of the pin file is not 64 hex digits: abc");
            data.Add(host, edition, "url-without-file", "the url of the pin file does not name an .exe file: " + UrlPrefix + "is-0_0_0/");
            data.Add(host, edition, "no-package", "the package file does not exist: ");
            data.Add(host, edition, "destination-file", "the destination is a file: ");
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    public void A_wrong_input_is_refused_with_its_reason_and_nothing_runs(string host, string edition, string input, string reason)
    {
        using var scene = new Scene(host, edition, package);
        // Everything but the named input is good, so only its own check can stop the script.
        scene.WritePin(
            input switch { "no-url" => "", "url-without-file" => UrlPrefix + "is-0_0_0/", _ => GoodUrl },
            input switch { "no-sha256" => "", "bad-sha256" => "abc", _ => package.Sha256 },
            input == "no-version" ? "" : "0.0.0");
        if (input == "destination-file")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(scene.Destination)!);
            File.WriteAllText(scene.Destination, "own");
        }

        var run = scene.GetInno(
            pin: input == "no-pin" ? scene.Missing : null,
            packageFile: input == "no-package" ? scene.Missing : null);

        Assert.True(run.ExitCode == 1, run.Describe("the script must exit 1"));
        Assert.True(run.ErrorText.Contains("get-inno: " + reason, StringComparison.Ordinal), run.Describe($"stderr must give the reason '{reason}'"));
        scene.AssertNothingRanOrStayed(run);
        if (input == "destination-file")
        {
            Assert.True(File.ReadAllText(scene.Destination) == "own", run.Describe("the file of the caller must stay as it was"));
        }
    }

    // The state after a trial that stopped half way: a process that still runs, the entry in "Apps" and the folder. An entry with another id stays.
    [Theory]
    [InlineData("pwsh", "PowerShell 7", false)]
    [InlineData("pwsh", "PowerShell 7", true)]
    [InlineData("powershell", "Windows PowerShell 5.1", false)]
    [InlineData("powershell", "Windows PowerShell 5.1", true)]
    public void The_cleanup_of_the_trial_removes_its_process_its_entry_and_its_folder_also_when_WMI_fails(string host, string edition, bool wmiFails)
    {
        using var scene = new Scene(host, edition, package);

        var run = scene.CleanTrial(wmiFails);

        Assert.True(run.ExitCode == 0, run.Describe("the cleanup must not throw"));
        Assert.True(
            run.OutputLines[^1] == "before entry=True folder=True process=" + !wmiFails + " after entry=False folder=False process=False other=True",
            run.Describe("the cleanup must remove what the trial made and nothing else"));
    }

    // The unpack limit of a copy of the script is 8 s. The package starts a child process and both hang: the script must stop the whole tree.
    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void An_unpack_over_the_time_limit_stops_the_whole_process_tree(string host, string edition)
    {
        using var scene = new Scene(host, edition, package);
        scene.WritePin(GoodUrl, package.Sha256);

        var run = scene.GetInno("hang", scene.WriteScriptCopyWithUnpackLimit(8000));

        scene.AssertFailedUnpack(run, "the unpack did not end in 8 s");
        Assert.True(File.Exists(scene.Marker + ".child"), run.Describe("the package must start its child before the limit"));
        var child = int.Parse(File.ReadAllText(scene.Marker + ".child"), CultureInfo.InvariantCulture);
        // Windows can take a moment to end a stopped process, and it can give the id to a new process with another name.
        var gone = SpinWait.SpinUntil(() => Process.GetProcessesByName("innosetup-test").All(process => process.Id != child), TimeSpan.FromSeconds(10));
        Assert.True(gone, run.Describe($"the child process {child} of the package must be stopped"));
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_destination_that_is_not_empty_is_refused_and_kept(string host, string edition)
    {
        using var scene = new Scene(host, edition, package);
        scene.WritePin(GoodUrl, package.Sha256);
        Directory.CreateDirectory(scene.Destination);
        var own = Path.Combine(scene.Destination, "own.txt");
        File.WriteAllText(own, "own");

        var run = scene.GetInno();

        Assert.True(run.ExitCode == 1, run.Describe("the script must exit 1"));
        Assert.True(run.ErrorText.Contains("get-inno: the destination is not empty", StringComparison.Ordinal), run.Describe("stderr must give the reason"));
        Assert.True(!File.Exists(scene.Marker), run.Describe("the package must not run"));
        Assert.True(Directory.GetFileSystemEntries(scene.Destination).SequenceEqual(new[] { own }), run.Describe("the destination must stay as it was"));
    }

    [Fact]
    public void The_pin_file_of_the_repo_names_Inno_Setup_7_1_1_of_the_jrsoftware_release()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "tools", "installer", "inno.json")));
        var pin = document.RootElement;

        Assert.Equal("7.1.1", pin.GetProperty("version").GetString());
        Assert.StartsWith(UrlPrefix + "is-7_1_1/", pin.GetProperty("url").GetString(), StringComparison.Ordinal);
        Assert.Matches(new Regex("^[0-9a-f]{64}$"), pin.GetProperty("sha256").GetString()!);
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

    private sealed record Run(string Edition, int ExitCode, string[] OutputLines, string ErrorText)
    {
        public string Describe(string problem) =>
            $"{Edition}: {problem}. get-inno.ps1 exited with {ExitCode}.{Environment.NewLine}stdout:{Environment.NewLine}{string.Join(Environment.NewLine, OutputLines)}{Environment.NewLine}stderr:{Environment.NewLine}{ErrorText}";
    }

    private static Run Start(string edition, ProcessStartInfo info)
    {
        info.RedirectStandardOutput = true;
        info.RedirectStandardError = true;
        info.UseShellExecute = false;
        info.CreateNoWindow = true;
        using var process = Process.Start(info) ?? throw new InvalidOperationException($"{info.FileName} did not start.");
        var errorTask = process.StandardError.ReadToEndAsync();
        var outputTask = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit((int)Limit.TotalMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            throw new Xunit.Sdk.XunitException($"{info.FileName} did not end within {Limit.TotalMinutes:0} min; its process tree was stopped.");
        }

        process.WaitForExit();
        var lines = outputTask.GetAwaiter().GetResult().Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0).ToArray();
        return new Run(edition, process.ExitCode, lines, errorTask.GetAwaiter().GetResult());
    }

    /// <summary>The package of the tests, compiled once for the class.</summary>
    public sealed class PackageFixture : IDisposable
    {
        private const string Source = """
            using System;
            using System.Diagnostics;
            using System.IO;
            using System.Threading;

            static class Package
            {
                static int Main(string[] args)
                {
                    if (args.Length == 1 && args[0] == "child")
                    {
                        Thread.Sleep(60000);
                        return 0;
                    }

                    string marker = Environment.GetEnvironmentVariable("INNO_PIN_TEST_MARKER");
                    string mode = Environment.GetEnvironmentVariable("INNO_PIN_TEST_MODE");
                    File.WriteAllLines(marker, args);
                    foreach (string arg in args)
                    {
                        if (arg.StartsWith("/DIR=", StringComparison.Ordinal))
                        {
                            Directory.CreateDirectory(arg.Substring(5));
                            if (mode != "no-iscc")
                            {
                                File.WriteAllText(Path.Combine(arg.Substring(5), "ISCC.exe"), "");
                            }
                        }
                    }

                    if (mode == "hang")
                    {
                        Process child = Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "child") { UseShellExecute = false });
                        File.WriteAllText(marker + ".child", child.Id.ToString());
                        Thread.Sleep(60000);
                    }

                    return mode == "exit-7" ? 7 : 0;
                }
            }
            """;

        private readonly string _root = Path.Combine(Path.GetTempPath(), "inno-pin-package-" + Guid.NewGuid().ToString("N"));

        public PackageFixture()
        {
            Directory.CreateDirectory(_root);
            var source = Path.Combine(_root, "package.cs");
            File.WriteAllText(source, Source, new UTF8Encoding(false));
            Exe = Path.Combine(_root, "package.exe");
            var compiler = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Microsoft.NET", "Framework64", "v4.0.30319", "csc.exe");
            var info = new ProcessStartInfo(compiler);
            foreach (var argument in new[] { "/nologo", "/target:winexe", "/out:" + Exe, source })
            {
                info.ArgumentList.Add(argument);
            }

            var run = Start("csc", info);
            Assert.True(run.ExitCode == 0 && File.Exists(Exe), $"csc.exe must compile the package, but it exited with {run.ExitCode}: {string.Join(' ', run.OutputLines)} {run.ErrorText}");
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Exe)));
        }

        public string Exe { get; }

        public string Sha256 { get; }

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
    }

    // One temporary folder with the pin file, the destination, the marker and the TEMP of the child process.
    private sealed class Scene : IDisposable
    {
        private readonly string _host;
        private readonly string _edition;
        private readonly PackageFixture _package;
        private readonly string _root = Path.Combine(Path.GetTempPath(), "inno-pin-" + Guid.NewGuid().ToString("N"));

        public Scene(string host, string edition, PackageFixture package)
        {
            _host = host;
            _edition = edition;
            _package = package;
            Directory.CreateDirectory(Temp);
        }

        private string Temp => Path.Combine(_root, "tmp");

        private string Pin => Path.Combine(_root, "pin.json");

        public string Marker => Path.Combine(_root, "ran.txt");

        // Spaces, and longer than a console line: the path must reach the package as one argument and stdout as one line.
        public string Destination => Path.Combine(_root, "a destination folder with spaces and a name long enough to pass a console line", "inno");

        public string Missing => Path.Combine(_root, "missing.file");

        public void WritePin(string url, string sha256, string version = "0.0.0") => WritePinTo(Pin, url, sha256, version);

        private static void WritePinTo(string path, string url, string sha256, string version) =>
            File.WriteAllText(path, JsonSerializer.Serialize(new { version, url, sha256 }), new UTF8Encoding(false));

        // Runs tools/installer/get-inno.ps1 (or the copy that the caller names); mode is the behaviour of the package. An empty pin leaves -PinFile out.
        public Run GetInno(string mode = "", string? script = null, string? pin = null, string? packageFile = null)
        {
            var info = new ProcessStartInfo(_host) { WorkingDirectory = _root };
            foreach (var argument in new[]
            {
                "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script ?? ScriptPath,
                "-Destination", Destination, "-PackageFile", packageFile ?? _package.Exe,
            })
            {
                info.ArgumentList.Add(argument);
            }

            if (pin != "")
            {
                info.ArgumentList.Add("-PinFile");
                info.ArgumentList.Add(pin ?? Pin);
            }

            info.Environment["TEMP"] = Temp;
            info.Environment["TMP"] = Temp;
            info.Environment["INNO_PIN_TEST_MARKER"] = Marker;
            info.Environment["INNO_PIN_TEST_MODE"] = mode;
            return Start(_edition, info);
        }

        private static string ScriptPath => Path.Combine(FindRepoRoot(), "tools", "installer", "get-inno.ps1");

        // A copy of get-inno.ps1 in the folder of the test with a shorter unpack limit. The file in the repository does not change.
        public string WriteScriptCopyWithUnpackLimit(int milliseconds)
        {
            const string anchor = "$UnpackLimitMs = 120000";
            var text = File.ReadAllText(ScriptPath);
            Assert.True(text.Split(anchor).Length == 2, $"get-inno.ps1 must hold exactly one '{anchor}'.");
            var copy = Path.Combine(_root, "get-inno.ps1");
            File.WriteAllText(copy, text.Replace(anchor, "$UnpackLimitMs = " + milliseconds.ToString(CultureInfo.InvariantCulture)), new UTF8Encoding(false));
            return copy;
        }

        // A copy of get-inno.ps1 with an inno.json of the test beside it.
        public string WriteScriptCopyWithOwnPin(string url, string sha256)
        {
            var folder = Directory.CreateDirectory(Path.Combine(_root, "script")).FullName;
            WritePinTo(Path.Combine(folder, "inno.json"), url, sha256, "0.0.0");
            var copy = Path.Combine(folder, "get-inno.ps1");
            File.Copy(ScriptPath, copy, overwrite: true);
            return copy;
        }

        // Runs only the cleanup functions of trial-inno.ps1, on a folder, a process and a registry key of this test.
        public Run CleanTrial(bool wmiFails)
        {
            var id = Guid.NewGuid().ToString("N");
            var folder = Path.Combine(Temp, "mediastation-inno-trial-" + id);
            Directory.CreateDirectory(Path.Combine(folder, "app"));
            var program = Path.Combine(folder, "app", "stub.exe");
            File.Copy(_package.Exe, program);
            var driver = Path.Combine(_root, "clean.ps1");
            File.WriteAllText(driver, CleanDriver, new UTF8Encoding(false));

            var info = new ProcessStartInfo(_host) { WorkingDirectory = _root };
            foreach (var argument in new[]
            {
                "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", driver,
                "-Script", Path.Combine(FindRepoRoot(), "tools", "installer", "trial-inno.ps1"), "-Folder", folder, "-Program", program,
                "-Keys", @"HKCU:\Software\MediaStationInnoPinTest-" + id, "-WmiFails", wmiFails ? "1" : "0",
            })
            {
                info.ArgumentList.Add(argument);
            }

            return Start(_edition, info);
        }

        private const string CleanDriver = """
            param([string]$Script, [string]$Folder, [string]$Program, [string]$Keys, [string]$WmiFails)
            $ErrorActionPreference = 'Stop'
            $ast = [System.Management.Automation.Language.Parser]::ParseFile($Script, [ref]$null, [ref]$null)
            foreach ($name in 'Get-TrialProcess', 'Remove-TrialLeftover') {
                $found = @($ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq $name }, $true))
                if ($found.Count -ne 1) { throw "trial-inno.ps1 must hold exactly one function $name" }
                . ([scriptblock]::Create($found[0].Extent.Text))
            }
            $UninstallKeys = $Keys
            $child = $null
            function Test-Child { $null -ne $child -and -not $child.HasExited }
            try {
                New-Item -Path "$Keys\Trial_is1" -Force | Out-Null
                New-Item -Path "$Keys\Other_is1" -Force | Out-Null
                if ($WmiFails -eq '1') { function Get-CimInstance { throw 'no WMI' } }
                else {
                    $start = New-Object System.Diagnostics.ProcessStartInfo $Program, 'child'
                    $start.UseShellExecute = $false
                    $child = [System.Diagnostics.Process]::Start($start)
                }
                $before = "before entry=$(Test-Path "$Keys\Trial_is1") folder=$(Test-Path -LiteralPath $Folder) process=$(Test-Child)"
                Remove-TrialLeftover 'Trial' $Folder
                Write-Output "$before after entry=$(Test-Path "$Keys\Trial_is1") folder=$(Test-Path -LiteralPath $Folder) process=$(Test-Child) other=$(Test-Path "$Keys\Other_is1")"
            }
            finally {
                if (Test-Child) { $child.Kill() }
                if (Test-Path -LiteralPath $Keys) { Remove-Item -LiteralPath $Keys -Recurse -Force }
            }
            """;

        public void AssertFailedUnpack(Run run, string reason)
        {
            Assert.True(run.ExitCode == 1, run.Describe("the script must exit 1"));
            Assert.True(run.ErrorText.Contains($"get-inno: {reason}", StringComparison.Ordinal), run.Describe($"stderr must give the reason '{reason}'"));
            Assert.True(File.Exists(Marker), run.Describe("the package must run"));
            Assert.True(!Directory.Exists(Destination), run.Describe("the destination that the script made must be removed"));
            Assert.True(run.OutputLines.Length == 0, run.Describe("stdout must be empty"));
            AssertNoDownloadFolder(run);
        }

        public void AssertNoDownloadFolder(Run run) =>
            Assert.True(Directory.GetDirectories(Temp, "mediastation-inno-*").Length == 0, run.Describe("the download folder must be removed"));

        public void AssertNothingRanOrStayed(Run run)
        {
            Assert.True(!File.Exists(Marker), run.Describe("the package must not run"));
            Assert.True(!Directory.Exists(Destination), run.Describe("the destination must not be made"));
            Assert.True(run.OutputLines.Length == 0, run.Describe("stdout must be empty"));
            AssertNoDownloadFolder(run);
        }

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
    }
}
