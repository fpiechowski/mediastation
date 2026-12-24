using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket backlog-55 (DW-542, AD-21): builds the plan of a live run from <c>tools/coverage-map.json</c> with <c>tools/live-run.ps1 -ShowPlan</c>, which starts
/// nothing and does not read the switch <c>live_run</c>. One assessment reads the plan of the repository map and of bad copies of it: a <c>run</c> that the parser
/// of the plan rejects, or two lines <c>PLAN RUN</c> with the same text (ordinal), is red here before the first live run. No count and no list of calls is pinned,
/// because the map grows. Each run has an empty temporary folder as <c>LOCALAPPDATA</c>, where the lock and the reports of a live run go.
/// </summary>
public class LiveRunPlanScriptTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);

    [Theory]
    [InlineData("pwsh", "PowerShell 7")]
    [InlineData("powershell", "Windows PowerShell 5.1")]
    public void The_plan_of_the_repository_map_has_no_rejected_run_and_no_call_twice(string host, string edition)
    {
        var (exitCode, lines) = ShowPlan(host, edition);

        var problems = Assess(exitCode, lines);

        Assert.True(problems.Count == 0, Describe(edition, exitCode, problems, lines));
    }

    [Fact]
    public void A_run_that_the_parser_rejects_is_a_problem_although_the_script_exits_0()
    {
        const string run = "tools/check-fake.ps1 $x";

        var (exitCode, lines) = ShowPlan("pwsh", "PowerShell 7", folder => CopyOfTheMapWith(folder, run));

        var problems = Assess(exitCode, lines);
        var message = Describe("PowerShell 7", exitCode, problems, lines);
        Assert.True(exitCode == 0, message);
        Assert.True(problems.Contains("bad=1, expected 0"), message);
        Assert.True(problems.Contains("a run that the parser rejects: PLAN BAD-RUN " + run), message);
    }

    [Fact]
    public void The_same_call_from_two_run_texts_is_a_problem()
    {
        // The key of the plan is the text of `run`, and the line PLAN RUN joins the tokens: two spaces give a second invocation with the same line.
        var (exitCode, lines) = ShowPlan("pwsh", "PowerShell 7", folder => CopyOfTheMapWith(folder, "tools/check-fake.ps1 -A", "tools/check-fake.ps1  -A"));

        var problems = Assess(exitCode, lines);
        var message = Describe("PowerShell 7", exitCode, problems, lines);
        Assert.True(exitCode == 0, message);
        Assert.True(problems.Contains("a line occurs 2 times: PLAN RUN tools/check-fake.ps1 -A"), message);
    }

    [Fact]
    public void A_plan_with_no_call_of_a_check_is_a_problem()
    {
        var (exitCode, lines) = ShowPlan("pwsh", "PowerShell 7", folder =>
        {
            var path = Path.Combine(folder, "map.json");
            File.WriteAllText(path, "{\"schemaVersion\":1,\"items\":[]}");
            return path;
        });

        var problems = Assess(exitCode, lines);
        var message = Describe("PowerShell 7", exitCode, problems, lines);
        Assert.True(exitCode == 0, message);
        Assert.True(problems.Contains("run=0, expected above 0"), message);
        Assert.True(problems.Contains("no line PLAN RUN"), message);
    }

    [Fact]
    public void A_script_that_gives_no_plan_is_a_problem()
    {
        var (exitCode, lines) = ShowPlan("pwsh", "PowerShell 7", folder => Path.Combine(folder, "no-such-map.json"));

        var problems = Assess(exitCode, lines);
        var message = Describe("PowerShell 7", exitCode, problems, lines);
        Assert.True(exitCode != 0, message);
        Assert.True(problems.Contains($"the script exited with {exitCode}, expected 0"), message);
        Assert.True(problems.Contains("0 summary lines \"PLAN invocations=...\", expected 1"), message);
    }

    // The problems of the output of -ShowPlan; an empty list is a good plan. `run` of the summary also counts the L5 calls, so a plan needs a line PLAN RUN too.
    private static List<string> Assess(int exitCode, string[] lines)
    {
        var problems = new List<string>();
        if (exitCode != 0)
        {
            problems.Add($"the script exited with {exitCode}, expected 0");
        }

        var summaries = lines
            .Select(line => Regex.Match(line, @"^PLAN invocations=\d+ run=(\d+) skip=\d+ bad=(\d+) l5=\d+$"))
            .Where(match => match.Success)
            .ToArray();
        if (summaries.Length != 1)
        {
            problems.Add($"{summaries.Length} summary lines \"PLAN invocations=...\", expected 1");
        }
        else
        {
            var run = int.Parse(summaries[0].Groups[1].Value, CultureInfo.InvariantCulture);
            var bad = int.Parse(summaries[0].Groups[2].Value, CultureInfo.InvariantCulture);
            if (bad != 0)
            {
                problems.Add($"bad={bad}, expected 0");
            }

            if (run == 0)
            {
                problems.Add("run=0, expected above 0");
            }
        }

        problems.AddRange(lines
            .Where(line => line.StartsWith("PLAN BAD-RUN ", StringComparison.Ordinal))
            .Select(line => "a run that the parser rejects: " + line));

        var calls = lines.Where(line => line.StartsWith("PLAN RUN ", StringComparison.Ordinal)).ToArray();
        if (calls.Length == 0)
        {
            problems.Add("no line PLAN RUN");
        }

        problems.AddRange(calls
            .GroupBy(line => line, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => $"a line occurs {group.Count()} times: {group.Key}"));
        return problems;
    }

    // A copy of the map of the repository with one new gap item for each `run`; the items of the map do not change.
    private static string CopyOfTheMapWith(string folder, params string[] runs)
    {
        var map = JsonNode.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "tools", "coverage-map.json")))!;
        var items = map["items"]!.AsArray();
        for (var i = 0; i < runs.Length; i++)
        {
            items.Add(new JsonObject { ["id"] = $"check-fake#{i + 1}", ["status"] = "gap", ["run"] = runs[i] });
        }

        var path = Path.Combine(folder, "map.json");
        File.WriteAllText(path, map.ToJsonString(), new UTF8Encoding(false));
        return path;
    }

    // Runs tools/live-run.ps1 -ShowPlan and no other mode, with LOCALAPPDATA set to an empty temporary folder, and fails when the run made the folder of the lock and
    // of the reports there. prepareMap writes into the temporary folder and returns the -MapPath; without it, the script reads the map of the repository.
    private static (int ExitCode, string[] Lines) ShowPlan(string host, string edition, Func<string, string>? prepareMap = null)
    {
        var folder = Path.Combine(Path.GetTempPath(), "live-run-plan-" + Guid.NewGuid().ToString("N"));
        var localAppData = Path.Combine(folder, "localappdata");
        Directory.CreateDirectory(localAppData);
        try
        {
            string[] mapArguments = prepareMap is null ? [] : ["-MapPath", prepareMap(folder)];
            var result = Run(host, edition, localAppData, ["-ShowPlan", .. mapArguments]);
            Assert.False(
                Directory.Exists(Path.Combine(localAppData, "MediaStation")),
                $"tools/live-run.ps1 -ShowPlan in {edition} made the folder MediaStation in LOCALAPPDATA, where the lock and the reports of a live run go.");
            return result;
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // Runs tools/live-run.ps1 in a PowerShell host with a time limit; returns the exit code and the lines of stdout and stderr.
    private static (int ExitCode, string[] Lines) Run(string host, string edition, string localAppData, string[] scriptArguments)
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
        info.Environment["LOCALAPPDATA"] = localAppData;
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(root, "tools", "live-run.ps1") }.Concat(scriptArguments))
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
            throw new Xunit.Sdk.XunitException($"{edition} ({host}) is needed to run tools/live-run.ps1, and it did not start: {ex.Message}");
        }

        using (process)
        {
            var errorTask = process.StandardError.ReadToEndAsync();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit((int)Limit.TotalMilliseconds))
            {
                process.Kill(entireProcessTree: true);
                throw new Xunit.Sdk.XunitException($"tools/live-run.ps1 -ShowPlan in {edition} did not end within {Limit.TotalMinutes:0} min; its process tree was stopped.");
            }

            // WaitForExit with a time limit does not wait for the end of the redirected streams: read them after it, then the lines are whole.
            process.WaitForExit();
            var output = outputTask.GetAwaiter().GetResult();
            var error = errorTask.GetAwaiter().GetResult();
            return (process.ExitCode, (output + error).Split('\n').Select(line => line.TrimEnd('\r')).ToArray());
        }
    }

    private static string Describe(string edition, int exitCode, List<string> problems, string[] lines) =>
        $"tools/live-run.ps1 -ShowPlan in {edition} exited with {exitCode}.{Environment.NewLine}"
        + $"Problems:{Environment.NewLine}{(problems.Count == 0 ? "(none)" : string.Join(Environment.NewLine, problems))}{Environment.NewLine}"
        + $"Output:{Environment.NewLine}{string.Join(Environment.NewLine, lines)}";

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
