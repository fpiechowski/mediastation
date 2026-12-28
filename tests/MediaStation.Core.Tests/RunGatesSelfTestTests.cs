using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// The shared code of the self-test tests of the gate. Ticket 2.14 (AD-20, retro D1): <c>ci.yml</c> calls the gate only with <c>-Ref ci</c>, so without these
/// tests a regression in the TRX parsing or in the verdict of the gate would pass through CI. The self-test runs the gate as a child on stub steps (no dotnet,
/// no npm, no app, no browser, no window). Ticket 3.30 (retro R2): one run of all cases took about five minutes and set the time of the step <c>dotnet-test</c>
/// of the gate, so the cases run in <see cref="PartCount"/> parts, each part in its own test class (xUnit runs the classes in parallel).
/// </summary>
internal static class RunGatesSelfTest
{
    // The number of parts of the self-test: the classes RunGatesSelfTestPart1Tests .. RunGatesSelfTestPart<PartCount>Tests, one for each part.
    public const int PartCount = 6;

    // The self-test has 60 cases (backlog-67: five new cases (step-timeout-orphan, step-output-held, pure-report-order, pure-fail-among-parallel, pure-timeout); backlog-37: three new cases (edge-ansi-version-line, edge-version-not-at-line-start, logdir-runner-temp); ticket 4.8: two new cases (edge-no-version-line, edge-skipped); ticket 4.7: one new case (deferred-skip-line); deferred-count-mismatch became deferred-above-zero; ticket 3.29: one new case (case-fail-exit-zero); ticket 3.28: three new cases (dotnet-version-error, -missing, -garbage); ticket 3.23: one new case (build-shell-fail); ticket 3.21: one new case (no-deferred-line); deferred-skip became deferred-count-mismatch; ticket 3.6: 34 before, with nine new ones for the inventory of vitest and node and the count of the skips; ticket 3.5: 32 before that, with two new ones for the inventory;
    // ticket 3.3: 30 before that; ticket 3.1: 23 before that; ticket 2.14: 17 before that). A lower count means a case was dropped from the script.
    public const int MinimumCases = 60;

    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(15);

    /// <summary>The exit code of a run of the script and its lines (the output and the error output, in this order).</summary>
    public sealed record RunResult(int ExitCode, string[] Lines);

    /// <summary>Runs <c>tools/run-gates.ps1 -SelfTest</c> with the extra arguments as a <c>pwsh</c> child and reads its lines.</summary>
    public static RunResult Run(params string[] extraArguments)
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
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(root, "tools", "run-gates.ps1"), "-SelfTest" }.Concat(extraArguments))
        {
            info.ArgumentList.Add(argument);
        }

        var text = "tools/run-gates.ps1 -SelfTest " + string.Join(' ', extraArguments);
        Process process;
        try
        {
            process = Process.Start(info) ?? throw new InvalidOperationException("pwsh did not start.");
        }
        catch (Win32Exception ex)
        {
            throw new Xunit.Sdk.XunitException($"pwsh (PowerShell 7) is needed to run {text}, and it did not start: " + ex.Message);
        }

        using (process)
        {
            var errorTask = process.StandardError.ReadToEndAsync();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit((int)Limit.TotalMilliseconds))
            {
                process.Kill(entireProcessTree: true);
                throw new Xunit.Sdk.XunitException($"{text} did not end within {Limit.TotalMinutes:0} min; its process tree was stopped.");
            }

            // WaitForExit with a time limit does not wait for the end of the redirected streams: read them after it, then the lines are whole.
            process.WaitForExit();
            var output = outputTask.GetAwaiter().GetResult();
            var error = errorTask.GetAwaiter().GetResult();
            var lines = (output + error).Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
            return new RunResult(process.ExitCode, lines);
        }
    }

    // At most this many parts run at once (ticket 3.30, re-drive, DW-463). All six at once took so much CPU that ordinary tests with a wall-clock wait ran 2-3 times
    // longer (HostSessionRaceTests 5 s -> 16 s, MoonlightHostTests 6 s -> 19 s) and one BrowserHostTests case passed its 10 s limit (red in the merge gate 3.30-merge).
    // Three at once bring those tests back to their old times, and the step dotnet-test stays under its 200 s limit.
    private const int MaxParallelParts = 3;

    private static readonly SemaphoreSlim PartSlots = new(MaxParallelParts, MaxParallelParts);

    /// <summary>Runs one part of the self-test (<c>-SelfTestPart</c>), after it has a slot: at most <see cref="MaxParallelParts"/> parts run at the same time.</summary>
    public static RunResult RunPart(int part)
    {
        PartSlots.Wait();
        try
        {
            return Run("-SelfTestPart", part.ToString(System.Globalization.CultureInfo.InvariantCulture), "-SelfTestParts", PartCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            PartSlots.Release();
        }
    }

    /// <summary>
    /// The case names that <c>-SelfTestList</c> prints for a part (the lines <c>SELFTEST-CASE &lt;case&gt;</c>), in the order of the script. Part 0 is all cases.
    /// The script ends the list with exit code 0 and the line <c>SELFTEST LIST (&lt;m&gt; cases...)</c>, and the count in that line must match the names.
    /// </summary>
    public static string[] ListCases(int part)
    {
        var run = Run("-SelfTestList", "-SelfTestPart", part.ToString(System.Globalization.CultureInfo.InvariantCulture), "-SelfTestParts", PartCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var names = run.Lines
            .Where(line => line.StartsWith("SELFTEST-CASE ", StringComparison.Ordinal))
            .Select(line => line["SELFTEST-CASE ".Length..])
            .ToArray();
        var summary = run.Lines.Select(line => Regex.Match(line, @"^SELFTEST LIST \((\d+) cases(?:, part (\d+) of (\d+))?\)$")).FirstOrDefault(match => match.Success);
        var summaryCount = summary is null ? -1 : int.Parse(summary.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(
            run.ExitCode == 0 && summaryCount == names.Length,
            $"tools/run-gates.ps1 -SelfTest -SelfTestList (part {part} of {PartCount}) exited with {run.ExitCode}, printed {names.Length} names and the count {summaryCount} in the line SELFTEST LIST.{Environment.NewLine}"
            + $"Last 40 lines:{Environment.NewLine}{string.Join(Environment.NewLine, run.Lines.TakeLast(40))}");
        return names;
    }

    /// <summary>
    /// Checks that the parts hold every case of the whole list exactly once. Returns one problem for each fault, with the name of the case: a case in no part,
    /// a case in two parts, a case twice in one part, a name that is not in the whole list, a case twice in the whole list; and one problem for each empty part.
    /// An empty result means the parts are a partition of the list.
    /// </summary>
    public static IReadOnlyList<string> FindPartitionProblems(IReadOnlyList<string> all, IReadOnlyList<IReadOnlyList<string>> parts)
    {
        var problems = new List<string>();
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in all)
        {
            if (!known.Add(name))
            {
                problems.Add($"the case {name} is twice in the whole list");
            }
        }

        var partsOfCase = known.ToDictionary(name => name, _ => new List<int>(), StringComparer.Ordinal);
        for (var i = 0; i < parts.Count; i++)
        {
            var part = i + 1;
            if (parts[i].Count == 0)
            {
                problems.Add($"the part {part} has no case");
            }

            var seenInPart = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in parts[i])
            {
                if (!known.Contains(name))
                {
                    problems.Add($"the case {name} is in the part {part} but not in the whole list");
                }
                else if (!seenInPart.Add(name))
                {
                    problems.Add($"the case {name} is twice in the part {part}");
                }
                else
                {
                    partsOfCase[name].Add(part);
                }
            }
        }

        foreach (var name in known.OrderBy(name => name, StringComparer.Ordinal))
        {
            var where = partsOfCase[name];
            if (where.Count == 0)
            {
                problems.Add($"the case {name} is in no part");
            }
            else if (where.Count > 1)
            {
                problems.Add($"the case {name} is in the parts {string.Join(" and ", where)}");
            }
        }

        return problems;
    }

    // The message of a failure: the exit code, every line `FAIL selftest <case>` with the lines under it (they are indented) and the last 40 lines of the output.
    public static string Describe(string command, int exitCode, string expected, string[] lines)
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

        return $"{command} exited with {exitCode}; {expected}.{Environment.NewLine}"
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

/// <summary>
/// One part of the self-test of the gate. A derived class names its part; xUnit makes each derived class its own collection, so the parts run in parallel
/// (the rows of one <c>[Theory]</c> would run one after the other). The part runs only its cases, and each case prints one line <c>PASS selftest &lt;case&gt;:</c>.
/// </summary>
public abstract class RunGatesSelfTestPartTests
{
    public abstract int Part { get; }

    [Fact]
    public void The_part_of_the_self_test_of_the_gate_exits_0_and_runs_each_of_its_cases_once()
    {
        var expectedCases = RunGatesSelfTest.ListCases(Part);
        var parts = RunGatesSelfTest.PartCount;
        var run = RunGatesSelfTest.RunPart(Part);

        var summary = run.Lines.Select(line => Regex.Match(line, $@"^SELFTEST PASS \((\d+) cases, part {Part} of {parts}\)$")).FirstOrDefault(match => match.Success);
        var summaryCount = summary is null ? -1 : int.Parse(summary.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var passed = run.Lines
            .Select(line => Regex.Match(line, @"^PASS selftest ([^\s:]+): "))
            .Where(match => match.Success)
            .Select(match => match.Groups[1].Value)
            .ToArray();

        var expected = summary is null
            ? $"no line SELFTEST PASS (<n> cases, part {Part} of {parts})"
            : $"the line SELFTEST PASS ({summaryCount} cases, part {Part} of {parts}), {passed.Length} lines PASS selftest and {expectedCases.Length} cases in the list of the part";
        var command = $"tools/run-gates.ps1 -SelfTest -SelfTestPart {Part} -SelfTestParts {parts}";
        Assert.True(
            run.ExitCode == 0
                && expectedCases.Length > 0
                && summaryCount == expectedCases.Length
                && passed.Length == expectedCases.Length
                && passed.ToHashSet(StringComparer.Ordinal).SetEquals(expectedCases),
            RunGatesSelfTest.Describe(command, run.ExitCode, expected, run.Lines));
    }
}

public sealed class RunGatesSelfTestPart1Tests : RunGatesSelfTestPartTests
{
    public override int Part => 1;
}

public sealed class RunGatesSelfTestPart2Tests : RunGatesSelfTestPartTests
{
    public override int Part => 2;
}

public sealed class RunGatesSelfTestPart3Tests : RunGatesSelfTestPartTests
{
    public override int Part => 3;
}

public sealed class RunGatesSelfTestPart4Tests : RunGatesSelfTestPartTests
{
    public override int Part => 4;
}

public sealed class RunGatesSelfTestPart5Tests : RunGatesSelfTestPartTests
{
    public override int Part => 5;
}

public sealed class RunGatesSelfTestPart6Tests : RunGatesSelfTestPartTests
{
    public override int Part => 6;
}

/// <summary>
/// The parts of the self-test of the gate must hold every case of the script exactly once. These tests only list the cases (no child process of a case starts),
/// so they take a few seconds.
/// </summary>
public class RunGatesSelfTestTests
{
    [Fact]
    public void The_parts_of_the_self_test_run_every_case_of_the_gate_exactly_once()
    {
        var all = RunGatesSelfTest.ListCases(0);
        Assert.True(all.Length >= RunGatesSelfTest.MinimumCases, $"The self-test lists {all.Length} cases; at least {RunGatesSelfTest.MinimumCases} are expected. A lower count means a case was dropped from the script.");

        var parts = Enumerable.Range(1, RunGatesSelfTest.PartCount).Select(part => (IReadOnlyList<string>)RunGatesSelfTest.ListCases(part)).ToList();
        var problems = RunGatesSelfTest.FindPartitionProblems(all, parts);
        Assert.True(problems.Count == 0, "The parts of the self-test do not hold every case exactly once:" + Environment.NewLine + string.Join(Environment.NewLine, problems));

        // Each part has its own test class: the classes derived from RunGatesSelfTestPartTests must name the parts 1..PartCount, each one once.
        var classParts = typeof(RunGatesSelfTestPartTests).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(RunGatesSelfTestPartTests)))
            .Select(type => ((RunGatesSelfTestPartTests)Activator.CreateInstance(type)!).Part)
            .OrderBy(part => part)
            .ToArray();
        Assert.True(
            classParts.SequenceEqual(Enumerable.Range(1, RunGatesSelfTest.PartCount)),
            $"The test classes of the parts name the parts [{string.Join(", ", classParts)}]; expected 1..{RunGatesSelfTest.PartCount}, each once.");

        var outside = RunGatesSelfTest.Run("-SelfTestList", "-SelfTestPart", (RunGatesSelfTest.PartCount + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), "-SelfTestParts", RunGatesSelfTest.PartCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var expectedLine = $"SELFTEST FAIL (the part {RunGatesSelfTest.PartCount + 1} is not in 1..{RunGatesSelfTest.PartCount})";
        Assert.True(
            outside.ExitCode == 1 && outside.Lines.Contains(expectedLine) && !outside.Lines.Any(line => line.StartsWith("SELFTEST-CASE ", StringComparison.Ordinal)),
            $"A part past the last one must give exit code 1 and the line {expectedLine}, and list no case; it gave {outside.ExitCode}.{Environment.NewLine}{string.Join(Environment.NewLine, outside.Lines.TakeLast(10))}");
    }

    [Fact]
    public void The_partition_check_finds_a_missing_a_repeated_and_an_unknown_case()
    {
        string[] all = ["a", "b", "c", "d"];

        Assert.Empty(RunGatesSelfTest.FindPartitionProblems(all, [["a", "c"], ["b", "d"]]));

        // A case in no part.
        Assert.Contains(RunGatesSelfTest.FindPartitionProblems(all, [["a"], ["b", "d"]]), problem => problem.Contains("the case c is in no part", StringComparison.Ordinal));

        // A case in two parts.
        Assert.Contains(RunGatesSelfTest.FindPartitionProblems(all, [["a", "c"], ["b", "c", "d"]]), problem => problem.Contains("the case c is in the parts 1 and 2", StringComparison.Ordinal));

        // A case twice in one part.
        Assert.Contains(RunGatesSelfTest.FindPartitionProblems(all, [["a", "c", "c"], ["b", "d"]]), problem => problem.Contains("the case c is twice in the part 1", StringComparison.Ordinal));

        // A name that is not in the whole list.
        Assert.Contains(RunGatesSelfTest.FindPartitionProblems(all, [["a", "c"], ["b", "d", "x"]]), problem => problem.Contains("the case x is in the part 2 but not in the whole list", StringComparison.Ordinal));

        // An empty part, and a case twice in the whole list.
        Assert.Contains(RunGatesSelfTest.FindPartitionProblems(all, [["a", "b", "c", "d"], []]), problem => problem.Contains("the part 2 has no case", StringComparison.Ordinal));
        Assert.Contains(RunGatesSelfTest.FindPartitionProblems(["a", "a"], [["a"]]), problem => problem.Contains("the case a is twice in the whole list", StringComparison.Ordinal));
    }
}
