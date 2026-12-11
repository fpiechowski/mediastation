using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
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
    // The self-test has 142 cases (ticket 4.14: 1 for a vitest-edge name that is not in the inventory; ticket 3.22: 23 for the live and pure checks (strict mode), four cases of 3.3 changed in place; ticket 3.21: 14 for the desktop cases of a check, one of them in place of a case of 3.20; ticket 3.3: 30, and 28 from its review, one for each rule that a mutation showed without a case; ticket 3.5: 18 for the inventory and the encoding
    // of the map; ticket 3.6: 10 more for the inventory files of vitest, vitest-edge and node; ticket 3.19: 1 for needsPerson without status; ticket 3.20: 10 for the reader of the Desktop
    // classes and 9 for the desktop: bijection, one of them in place of a case of 3.3). A lower count means a case was dropped from the script.
    private const int MinimumCases = 142;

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
        // Ticket 3.5: the names of the map need an inventory, so the test makes one that has each of them as passed (the gate writes the real one in <LogDir>\inventory).
        var folder = Path.Combine(Path.GetTempPath(), "coverage-map-inventory-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            WriteInventoryOfTheMap(folder);

            var (exitCode, lines) = Run(host, edition, "-InventoryDir", folder);

            var mapAt = Array.FindIndex(lines, line => Regex.IsMatch(line, @"^MAP covered=\d+ live-only=\d+ gap=\d+$"));
            var last = lines.Where(line => line.Trim().Length > 0).LastOrDefault() ?? string.Empty;
            Assert.True(
                exitCode == 0 && mapAt >= 0 && last == "MAPTEST PASS" && !lines.Any(line => line.StartsWith("FAIL ", StringComparison.Ordinal)),
                $"tools/test-coverage-map.ps1 in {edition} on the repository map must exit 0, print the MAP line and end with MAPTEST PASS, but it exited with {exitCode}.{Environment.NewLine}{string.Join(Environment.NewLine, lines.TakeLast(40))}");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_run_on_the_repository_map_without_an_inventory_folder_fails_each_name_with_no_inventory_for_runner(string host, string edition)
    {
        var (exitCode, lines) = Run(host, edition);

        var names = MapTestNames().Count;
        var noInventory = lines.Count(line => line.StartsWith("FAIL ", StringComparison.Ordinal) && line.Contains(": no inventory for runner ", StringComparison.Ordinal));
        var last = lines.Where(line => line.Trim().Length > 0).LastOrDefault() ?? string.Empty;
        Assert.True(
            exitCode == 1 && names > 0 && noInventory == names && last == $"MAPTEST FAIL: {names} problems",
            $"tools/test-coverage-map.ps1 in {edition} without -InventoryDir must exit 1 with one line \"FAIL <id>: no inventory for runner <runner>\" for each of the {names} test names of the map, but it exited with {exitCode} and printed {noInventory} such lines.{Environment.NewLine}{string.Join(Environment.NewLine, lines.TakeLast(40))}");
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

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void A_map_with_a_name_of_vitest_vitest_edge_and_node_passes_when_the_inventory_of_each_runner_has_it(string host, string edition)
    {
        // Ticket 3.6 (DW-428 of the brief of ticket 3.4): WriteInventoryOfTheMap knows the three runners that the map of the repository does not name yet. The map here is a copy with one name of each
        // runner at check-release-package#2, and the inventory has the five files of the gate (dotnet, cases, vitest, vitest-edge, node).
        var folder = Path.Combine(Path.GetTempPath(), "coverage-map-runners-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var mapPath = Path.Combine(folder, "map.json");
            var map = JsonNode.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "tools", "coverage-map.json")))!;
            var item = map["items"]!.AsArray().First(entry => entry!["id"]!.GetValue<string>() == "check-release-package#2")!;
            var tests = item["tests"]!.AsArray();
            foreach (var name in new[] { "vitest:shell/src/a.test.ts#a > b", "vitest-edge:shell/src/a.test.ts#a > b", "node:tools/a.test.mjs#a" })
            {
                tests.Add(name);
            }

            File.WriteAllText(mapPath, map.ToJsonString(), new UTF8Encoding(false));
            var inventory = Path.Combine(folder, "inventory");
            Directory.CreateDirectory(inventory);
            WriteInventoryOfTheMap(inventory, mapPath);

            var (exitCode, lines) = Run(host, edition, "-MapPath", mapPath, "-InventoryDir", inventory);

            var last = lines.Where(line => line.Trim().Length > 0).LastOrDefault() ?? string.Empty;
            Assert.True(
                exitCode == 0 && last == "MAPTEST PASS" && !lines.Any(line => line.StartsWith("FAIL ", StringComparison.Ordinal)),
                $"tools/test-coverage-map.ps1 in {edition} on a map with a name of vitest, vitest-edge and node must exit 0 and end with MAPTEST PASS, but it exited with {exitCode}.{Environment.NewLine}{string.Join(Environment.NewLine, lines.TakeLast(40))}");
            Assert.True(
                new[] { "dotnet", "cases", "vitest", "vitest-edge", "node" }.All(file => File.Exists(Path.Combine(inventory, file + ".jsonl"))),
                "the inventory of the test must have the five files of the gate.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // The test names of the covered items of a map (default: tools/coverage-map.json).
    private static List<string> MapTestNames(string? mapPath = null)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(mapPath ?? Path.Combine(FindRepoRoot(), "tools", "coverage-map.json")));
        var names = new List<string>();
        foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
        {
            if (item.TryGetProperty("tests", out var tests))
            {
                names.AddRange(tests.EnumerateArray().Select(test => test.GetString() ?? string.Empty));
            }
        }

        return names;
    }

    // Writes dotnet.jsonl, vitest.jsonl, vitest-edge.jsonl, node.jsonl and cases.jsonl (the five files of the gate, also when empty) with every test name of the map as passed (a selftest or check
    // name in 5.1 and in 7), in the form that tools/run-gates.ps1 writes. Ticket 3.6: the three runners vitest, vitest-edge and node have a file of their own, as dotnet has.
    private static void WriteInventoryOfTheMap(string folder, string? mapPath = null)
    {
        var byRunner = new[] { "dotnet", "vitest", "vitest-edge", "node" }.ToDictionary(runner => runner, _ => new StringBuilder());
        var cases = new StringBuilder();
        foreach (var name in MapTestNames(mapPath))
        {
            var colon = name.IndexOf(':', StringComparison.Ordinal);
            var runner = name[..colon];
            var id = name[(colon + 1)..];
            if (byRunner.TryGetValue(runner, out var file))
            {
                file.Append(JsonSerializer.Serialize(new Dictionary<string, object> { ["runner"] = runner, ["test"] = id, ["result"] = "PASS", ["rows"] = 1 })).Append('\n');
            }
            else if (runner is "selftest" or "check")
            {
                var hash = id.IndexOf('#', StringComparison.Ordinal);
                foreach (var edition in new[] { "5.1", "7" })
                {
                    cases.Append(JsonSerializer.Serialize(new Dictionary<string, object> { ["runner"] = runner, ["check"] = id[..hash], ["edition"] = edition, ["case"] = id[(hash + 1)..], ["result"] = "PASS" })).Append('\n');
                }
            }
        }

        foreach (var (runner, text) in byRunner)
        {
            File.WriteAllText(Path.Combine(folder, runner + ".jsonl"), text.ToString(), new UTF8Encoding(false));
        }

        File.WriteAllText(Path.Combine(folder, "cases.jsonl"), cases.ToString(), new UTF8Encoding(false));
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
