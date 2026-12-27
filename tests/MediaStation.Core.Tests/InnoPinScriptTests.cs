using System.Diagnostics;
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
/// repository is checked as data. These tests start no check, no app, no browser and no window.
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
            using System.IO;

            static class Package
            {
                static int Main(string[] args)
                {
                    File.WriteAllLines(Environment.GetEnvironmentVariable("INNO_PIN_TEST_MARKER"), args);
                    foreach (string arg in args)
                    {
                        if (arg.StartsWith("/DIR=", StringComparison.Ordinal))
                        {
                            Directory.CreateDirectory(arg.Substring(5));
                            File.WriteAllText(Path.Combine(arg.Substring(5), "ISCC.exe"), "");
                        }
                    }

                    return 0;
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

        public void WritePin(string url, string sha256) =>
            File.WriteAllText(Pin, JsonSerializer.Serialize(new { version = "0.0.0", url, sha256 }), new UTF8Encoding(false));

        public Run GetInno()
        {
            var info = new ProcessStartInfo(_host) { WorkingDirectory = _root };
            foreach (var argument in new[]
            {
                "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(FindRepoRoot(), "tools", "installer", "get-inno.ps1"),
                "-Destination", Destination, "-PinFile", Pin, "-PackageFile", _package.Exe,
            })
            {
                info.ArgumentList.Add(argument);
            }

            info.Environment["TEMP"] = Temp;
            info.Environment["TMP"] = Temp;
            info.Environment["INNO_PIN_TEST_MARKER"] = Marker;
            return Start(_edition, info);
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
