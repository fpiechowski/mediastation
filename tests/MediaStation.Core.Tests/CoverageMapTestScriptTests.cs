using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 3.3 (AD-20, AD-22): runs <c>tools/test-coverage-map.ps1</c> in Windows PowerShell 5.1 and in pwsh 7. <c>-SelfTest</c> runs the negative cases of the
/// coverage map test (a removed step item, an item without a step, a gap without an owner, a bad <c>$Steps</c> and so on) on a copy of the map and on fake checks in a
/// temporary folder, never on the file of the repository. A normal run on the repository map and on a bad map in a temporary folder proves the exit code and the
/// lines that the gate step <c>coverage-map</c> reads. These tests run in the step <c>dotnet-test</c> of the gate, beside the other test classes. They start no check,
/// no app, no browser and no window.
/// </summary>
public class CoverageMapTestScriptTests
{
    // The self-test has 58 cases (ticket 3.3: 30, and 28 from its review, one for each rule that a mutation showed without a case). A lower count means a case was
    // dropped from the script.
    private const int MinimumCases = 58;

    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void The_self_test_of_the_map_test_exits_0_and_prints_SELFTEST_PASS(string host, string edition)
    {
        var (exitCode, lines) = Run(host, edition, "-SelfTest");

        var summary = lines.Select(line => Regex.Match(line, @"^SELFTEST PASS: (\d+) cases$")).FirstOrDefault(match => match.Success);
        var cases = summary is null ? -1 : int.Parse(summary.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(
            exitCode == 0 && cases >= MinimumCases,
            Describe(edition, exitCode, cases, lines));
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_run_on_the_repository_map_exits_0_and_prints_the_MAP_line_before_MAPTEST_PASS(string host, string edition)
    {
        var (exitCode, lines) = Run(host, edition);

        var mapAt = Array.FindIndex(lines, line => Regex.IsMatch(line, @"^MAP covered=\d+ live-only=\d+ gap=\d+$"));
        var last = lines.Where(line => line.Trim().Length > 0).LastOrDefault() ?? string.Empty;
        Assert.True(
            exitCode == 0 && mapAt >= 0 && last == "MAPTEST PASS" && !lines.Any(line => line.StartsWith("FAIL ", StringComparison.Ordinal)),
            $"tools/test-coverage-map.ps1 in {edition} on the repository map must exit 0, print the MAP line and end with MAPTEST PASS, but it exited with {exitCode}.{Environment.NewLine}{string.Join(Environment.NewLine, lines.TakeLast(40))}");
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_run_on_a_bad_map_exits_1_prints_FAIL_lines_and_ends_with_MAPTEST_FAIL(string host, string edition)
    {
        var folder = Path.Combine(Path.GetTempPath(), "coverage-map-bad-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var mapPath = Path.Combine(folder, "map.json");
            File.WriteAllText(mapPath, "{\"schemaVersion\":1,\"items\":[{\"id\":\"check-release-package#1\",\"status\":\"gap\",\"reason\":\"no test yet\",\"run\":\"tools/check-release-package.ps1\"}]}");

            var (exitCode, lines) = Run(host, edition, "-MapPath", mapPath);

            var last = lines.Where(line => line.Trim().Length > 0).LastOrDefault() ?? string.Empty;
            Assert.True(
                exitCode == 1
                    && lines.Any(line => line.StartsWith("FAIL check-release-package#1: a gap item needs an owner", StringComparison.Ordinal))
                    && lines.Contains("MAP covered=0 live-only=0 gap=1")
                    && Regex.IsMatch(last, @"^MAPTEST FAIL: \d+ problems$"),
                $"tools/test-coverage-map.ps1 in {edition} on a bad map must exit 1, print a FAIL line for the item and the MAP line, and end with MAPTEST FAIL, but it exited with {exitCode}.{Environment.NewLine}{string.Join(Environment.NewLine, lines.TakeLast(40))}");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_script_is_plain_ASCII_because_Windows_PowerShell_reads_a_file_without_a_BOM_as_ANSI()
    {
        var bytes = File.ReadAllBytes(Path.Combine(FindRepoRoot(), "tools", "test-coverage-map.ps1"));

        var firstNonAscii = Array.FindIndex(bytes, value => value > 0x7F);
        Assert.True(firstNonAscii < 0, $"tools/test-coverage-map.ps1 must be ASCII only, but byte {firstNonAscii} is not.");
    }

    // Runs tools/test-coverage-map.ps1 in a PowerShell host with a time limit; returns the exit code and the lines of stdout and stderr.
    private static (int ExitCode, string[] Lines) Run(string host, string edition, params string[] scriptArguments)
    {
        var root = FindRepoRoot();
        var info = new ProcessStartInfo(host)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = root,
        };
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(root, "tools", "test-coverage-map.ps1") }.Concat(scriptArguments))
        {
            info.ArgumentList.Add(argument);
        }

        Process process;
        try
        {
            process = Process.Start(info) ?? throw new InvalidOperationException($"{host} did not start.");
        }
        catch (Win32Exception ex)
        {
            throw new Xunit.Sdk.XunitException($"{edition} ({host}) is needed to run tools/test-coverage-map.ps1, and it did not start: {ex.Message}");
        }

        using (process)
        {
            var errorTask = process.StandardError.ReadToEndAsync();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit((int)Limit.TotalMilliseconds))
            {
                process.Kill(entireProcessTree: true);
                throw new Xunit.Sdk.XunitException($"tools/test-coverage-map.ps1 in {edition} did not end within {Limit.TotalMinutes:0} min; its process tree was stopped.");
            }

            // WaitForExit with a time limit does not wait for the end of the redirected streams: read them after it, then the lines are whole.
            process.WaitForExit();
            var output = outputTask.GetAwaiter().GetResult();
            var error = errorTask.GetAwaiter().GetResult();
            return (process.ExitCode, (output + error).Split('\n').Select(line => line.TrimEnd('\r')).ToArray());
        }
    }

    // The message of a failure: the exit code, every line `FAIL <case>` with the lines under it (they are indented) and the last 40 lines of the output.
    private static string Describe(string edition, int exitCode, int cases, string[] lines)
    {
        var failed = new List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith("FAIL ", StringComparison.Ordinal))
            {
                continue;
            }

            failed.Add(lines[i]);
            for (var j = i + 1; j < lines.Length && lines[j].StartsWith(' '); j++)
            {
                failed.Add(lines[j]);
            }
        }

        var expected = cases < 0
            ? "no line SELFTEST PASS: <n> cases"
            : cases < MinimumCases
                ? $"the line SELFTEST PASS: {cases} cases with fewer than {MinimumCases} cases"
                : $"the line SELFTEST PASS: {cases} cases but the exit code is not 0";
        return $"tools/test-coverage-map.ps1 -SelfTest in {edition} exited with {exitCode} and printed {expected}.{Environment.NewLine}"
            + $"Failed cases:{Environment.NewLine}{(failed.Count == 0 ? "(none)" : string.Join(Environment.NewLine, failed))}{Environment.NewLine}"
            + $"Last 40 lines:{Environment.NewLine}{string.Join(Environment.NewLine, lines.TakeLast(40))}";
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
}
