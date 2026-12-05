using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.14 (AD-20, retro D1): runs <c>tools/run-gates.ps1 -SelfTest</c>. <c>ci.yml</c> calls the gate only with <c>-Ref ci</c>, so without this test
/// a regression in the TRX parsing or in the verdict of the gate would pass through CI. The self-test runs the gate as a child on stub steps (no dotnet, no
/// npm, no app, no browser, no window); it takes about three minutes, so it runs beside the other test classes in the step <c>dotnet-test</c> of the gate.
/// </summary>
public class RunGatesSelfTestTests
{
    // The self-test has 49 cases (ticket 3.29: one new case (case-fail-exit-zero); ticket 3.28: three new cases (dotnet-version-error, -missing, -garbage); ticket 3.23: one new case (build-shell-fail); ticket 3.21: one new case (no-deferred-line); deferred-skip became deferred-count-mismatch; ticket 3.6: 34 before, with nine new ones for the inventory of vitest and node and the count of the skips; ticket 3.5: 32 before that, with two new ones for the inventory;
    // ticket 3.3: 30 before that; ticket 3.1: 23 before that; ticket 2.14: 17 before that). A lower count means a case was dropped from the script.
    private const int MinimumCases = 49;

    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(15);

    [Fact]
    public void The_self_test_of_the_gate_exits_0_and_prints_SELFTEST_PASS()
    {
        var root = FindRepoRoot();
        var info = new ProcessStartInfo("pwsh")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = root,
        };
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(root, "tools", "run-gates.ps1"), "-SelfTest" })
        {
            info.ArgumentList.Add(argument);
        }

        Process process;
        try
        {
            process = Process.Start(info) ?? throw new InvalidOperationException("pwsh did not start.");
        }
        catch (Win32Exception ex)
        {
            throw new Xunit.Sdk.XunitException("pwsh (PowerShell 7) is needed to run tools/run-gates.ps1 -SelfTest, and it did not start: " + ex.Message);
        }

        using (process)
        {
            var errorTask = process.StandardError.ReadToEndAsync();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit((int)Limit.TotalMilliseconds))
            {
                process.Kill(entireProcessTree: true);
                throw new Xunit.Sdk.XunitException($"tools/run-gates.ps1 -SelfTest did not end within {Limit.TotalMinutes:0} min; its process tree was stopped.");
            }

            // WaitForExit with a time limit does not wait for the end of the redirected streams: read them after it, then the lines are whole.
            process.WaitForExit();
            var output = outputTask.GetAwaiter().GetResult();
            var error = errorTask.GetAwaiter().GetResult();
            var lines = (output + error).Split('\n').Select(line => line.TrimEnd('\r')).ToArray();

            var summary = lines.Select(line => Regex.Match(line, @"^SELFTEST PASS \((\d+) cases\)$")).FirstOrDefault(match => match.Success);
            var cases = summary is null ? -1 : int.Parse(summary.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(
                process.ExitCode == 0 && cases >= MinimumCases,
                Describe(process.ExitCode, cases, lines));
        }
    }

    // The message of a failure: the exit code, every line `FAIL selftest <case>` with the lines under it (they are indented) and the last 40 lines of the output.
    private static string Describe(int exitCode, int cases, string[] lines)
    {
        var failed = new List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith("FAIL selftest ", StringComparison.Ordinal))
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
            ? "no line SELFTEST PASS (<n> cases)"
            : cases < MinimumCases
                ? $"the line SELFTEST PASS ({cases} cases) with fewer than {MinimumCases} cases"
                : $"the line SELFTEST PASS ({cases} cases) but the exit code is not 0";
        return $"tools/run-gates.ps1 -SelfTest exited with {exitCode} and printed {expected}.{Environment.NewLine}"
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
