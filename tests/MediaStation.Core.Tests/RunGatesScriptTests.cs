using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.4 (AD-20): the shape of <c>tools/run-gates.ps1</c>, the one entry to the gate. The script runs dotnet and npm, so a test cannot run it;
/// these tests read it and keep what the gate relies on: the filter that leaves out the Desktop tests, the order of the steps, the places
/// that later tickets fill, the report lines and the mutex name. The behaviour is proved by <c>run-gates.ps1 -SelfTest</c>.
/// </summary>
public class RunGatesScriptTests
{
    private static readonly string[] ExpectedSteps = ["dotnet-test", "dotnet-list-desktop", "npm-ci", "npm-contracts", "npm-typecheck", "npm-test"];

    [Fact]
    public void The_test_step_leaves_out_the_Desktop_tests_and_every_Desktop_command_only_lists()
    {
        var commands = StepLines();

        var testStep = Assert.Single(commands, line => line.Contains("Name = 'dotnet-test'", StringComparison.Ordinal));
        Assert.Contains("--filter \"Category!=Desktop\"", testStep, StringComparison.Ordinal);
        foreach (var line in commands.Where(line => line.Contains("Category=Desktop", StringComparison.Ordinal)))
        {
            Assert.True(line.Contains("--list-tests", StringComparison.Ordinal), $"a command that names Category=Desktop must only list the tests, never run them: {line.Trim()}");
        }
    }

    [Fact]
    public void The_steps_are_the_six_of_the_gate_in_their_order()
    {
        var names = StepLines()
            .Select(line => Regex.Match(line, "Name = '([^']+)'").Groups[1].Value)
            .ToArray();

        Assert.True(ExpectedSteps.SequenceEqual(names), $"the steps must be {string.Join(", ", ExpectedSteps)} in this order, but the script declares {string.Join(", ", names)}.");
    }

    [Fact]
    public void The_edge_and_map_steps_are_defined_once_and_called_once_after_the_last_step_and_before_the_report()
    {
        var script = ReadScript();

        Assert.Single(Regex.Matches(script, @"(?m)^function Invoke-EdgeStep\b"));
        Assert.Single(Regex.Matches(script, @"(?m)^function Invoke-MapStep\b"));
        var edgeCalls = Regex.Matches(script, @"(?m)^[ \t]+Invoke-EdgeStep[ \t]*\r?$");
        var mapCalls = Regex.Matches(script, @"(?m)^[ \t]+Invoke-MapStep[ \t]*\r?$");
        var edgeCall = Assert.Single(edgeCalls);
        var mapCall = Assert.Single(mapCalls);

        var lastStep = script.IndexOf("Name = 'npm-test'", StringComparison.Ordinal);
        // The report format literal, not the expected lines of -SelfTest, which also name "DOTNET passed=".
        var dotnetLine = script.IndexOf("'DOTNET passed={0}", StringComparison.Ordinal);
        Assert.True(lastStep >= 0 && dotnetLine >= 0, "the last step and the DOTNET report line must be in the script.");
        Assert.True(lastStep < edgeCall.Index, "Invoke-EdgeStep must be called after the last step is declared.");
        Assert.True(edgeCall.Index < mapCall.Index, "Invoke-EdgeStep must be called before Invoke-MapStep.");
        Assert.True(mapCall.Index < dotnetLine, "Invoke-MapStep must be called before the DOTNET report line.");
    }

    [Fact]
    public void The_report_lines_and_the_default_mutex_name_are_in_the_script()
    {
        var script = ReadScript();

        Assert.Contains("'{0} {1} {2} s'", script, StringComparison.Ordinal);
        Assert.Contains("'DOTNET passed={0} failed={1} skipped={2} desktopExcluded={3}'", script, StringComparison.Ordinal);
        // The Write-Host calls, not the bare literals: -SelfTest also names 'GATE PASS' and 'GATE FAIL' in its expected lines.
        Assert.Contains("Write-Host 'GATE PASS'", script, StringComparison.Ordinal);
        Assert.Contains("Write-Host 'GATE FAIL'", script, StringComparison.Ordinal);
        Assert.Contains("[string]$MutexName = 'Local\\MediaStation.Gate'", script, StringComparison.Ordinal);
    }

    [Fact]
    public void The_script_is_plain_ASCII_because_Windows_PowerShell_reads_a_file_without_a_BOM_as_ANSI()
    {
        var bytes = File.ReadAllBytes(ScriptPath());

        var firstNonAscii = Array.FindIndex(bytes, value => value > 0x7F);
        Assert.True(firstNonAscii < 0, $"tools/run-gates.ps1 must be ASCII only, but byte {firstNonAscii} is not.");
    }

    [Fact]
    public void The_script_starts_no_app_no_browser_no_live_check_and_no_self_test_runner()
    {
        var script = ReadScript();

        foreach (var forbidden in new[] { "msedge", "MediaStation.exe", "MediaStation.App.exe", "run-all-check-selftests" })
        {
            Assert.DoesNotContain(forbidden, script, StringComparison.OrdinalIgnoreCase);
        }

        Assert.False(Regex.IsMatch(script, @"check-[A-Za-z0-9-]+\.ps1"), "the gate must not call a tools/check-*.ps1 live check.");
    }

    private static string[] StepLines() =>
        ReadScript().Split('\n').Where(line => line.Contains("Tool = '", StringComparison.Ordinal) && line.Contains("Name = '", StringComparison.Ordinal)).ToArray();

    private static string ReadScript() => File.ReadAllText(ScriptPath());

    private static string ScriptPath()
    {
        var path = Path.Combine(FindRepoRoot(), "tools", "run-gates.ps1");
        Assert.True(File.Exists(path), "tools/run-gates.ps1 must exist.");
        return path;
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
