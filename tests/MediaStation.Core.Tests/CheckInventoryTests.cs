using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.6 (AD-20, R8): the inventory of <c>tools/check-*.ps1</c>. Every check file is in exactly one of three sets: it has a <c>-SelfTest</c>
/// (so <c>tools/run-all-check-selftests.ps1</c> runs it, step <c>selftests</c> of the gate), it is in the pure-check table of
/// <c>tools/run-gates.ps1</c> (the gate runs it), or it is live-only (a person or the epic acceptance runs it). A new check that is in none of them,
/// or in more than one, fails here, so the gate cannot lose a check without anyone deciding it.
/// </summary>
public class CheckInventoryTests
{
    // Decision of Sofia, 2026-12-02 (the command of the ticket's `## Verification`): the checks with no -SelfTest that the gate does not run, because they
    // need the running app or a real browser or account. A check joins this list only on a decision that names it; a pure check joins the gate table instead.
    private static readonly string[] LiveOnly = ["check-browserhost-action", "check-browserhost-reload", "check-netflix-playback"];

    [Fact]
    public void Every_check_script_of_the_tools_folder_has_a_self_test_or_is_in_the_gate_table_or_is_live_only_and_no_list_keeps_a_check_that_is_gone()
    {
        var root = FindRepoRoot();
        var files = Directory.GetFiles(Path.Combine(root, "tools"), "check-*.ps1", SearchOption.TopDirectoryOnly)
            .Select(path => Path.GetFileName(path))
            .ToArray();
        var withSelfTest = ListChecksWithSelfTest(root);
        var gateList = GateTableChecks(root);

        Assert.NotEmpty(files);
        Assert.NotEmpty(withSelfTest);
        Assert.NotEmpty(gateList);
        var problems = FindProblems(files, withSelfTest, gateList, LiveOnly);

        Assert.True(problems.Count == 0, "the tools/check-*.ps1 files and the three sets do not agree:" + Environment.NewLine + string.Join(Environment.NewLine, problems));
    }

    /// <summary>
    /// Ticket 1.2 of epic-ustawienia-w-aplikacji (E01-REQ-16): the Moonlight probe is not a <c>check-*</c> file, so its self-test runs only while the runner
    /// names it. Without this test the gate loses it without anyone deciding it.
    /// </summary>
    [Fact]
    public void The_runner_of_the_self_tests_lists_the_Moonlight_probe()
    {
        Assert.Contains("probe-moonlight", ListChecksWithSelfTest(FindRepoRoot()));
    }

    /// <summary>
    /// Ticket 1.3 of epic-ustawienia-w-aplikacji (E01-REQ-16): the same rule for the probe of the tiles.
    /// </summary>
    [Fact]
    public void The_runner_of_the_self_tests_lists_the_tiles_probe()
    {
        Assert.Contains("probe-tiles", ListChecksWithSelfTest(FindRepoRoot()));
    }

    [Fact]
    public void A_new_check_file_that_is_in_no_set_is_a_problem_named_after_the_file()
    {
        var problems = FindProblems(["check-x.ps1"], withSelfTest: [], gateList: [], liveOnly: []);

        var problem = Assert.Single(problems);
        Assert.Contains("check-x.ps1", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void A_check_file_with_a_self_test_that_is_also_in_the_gate_table_is_a_problem_named_after_the_file()
    {
        var problems = FindProblems(["check-y.ps1"], withSelfTest: ["check-y"], gateList: ["check-y"], liveOnly: []);

        var problem = Assert.Single(problems);
        Assert.Contains("check-y.ps1", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void A_gate_table_entry_with_no_file_is_a_problem_named_after_the_entry()
    {
        var problems = FindProblems([], withSelfTest: [], gateList: ["check-z"], liveOnly: []);

        var problem = Assert.Single(problems);
        Assert.Contains("check-z", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void A_live_only_entry_with_no_file_is_a_problem_named_after_the_entry()
    {
        var problems = FindProblems([], withSelfTest: [], gateList: [], liveOnly: ["check-z"]);

        var problem = Assert.Single(problems);
        Assert.Contains("check-z", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Files_that_are_each_in_exactly_one_set_make_no_problem()
    {
        var problems = FindProblems(["check-a.ps1", "check-b.ps1", "check-c.ps1"], withSelfTest: ["check-a"], gateList: ["check-b"], liveOnly: ["check-c"]);

        Assert.Empty(problems);
    }

    /// <summary>The rule, a pure function on names: every file in exactly one set, every entry of the gate list and of the live-only list a file.</summary>
    /// <param name="files">File names such as <c>check-x.ps1</c>.</param>
    /// <param name="withSelfTest">Check names without the extension that the self-test runner lists.</param>
    /// <param name="gateList">Check names without the extension in the pure-check table of the gate.</param>
    /// <param name="liveOnly">Check names without the extension that only a person runs.</param>
    internal static IReadOnlyList<string> FindProblems(IReadOnlyCollection<string> files, IReadOnlyCollection<string> withSelfTest, IReadOnlyCollection<string> gateList, IReadOnlyCollection<string> liveOnly)
    {
        var problems = new List<string>();
        var names = files.Select(file => file.EndsWith(".ps1", StringComparison.Ordinal) ? file[..^4] : file).ToHashSet(StringComparer.Ordinal);
        foreach (var file in files.OrderBy(file => file, StringComparer.Ordinal))
        {
            var name = file.EndsWith(".ps1", StringComparison.Ordinal) ? file[..^4] : file;
            var sets = new List<string>();
            if (withSelfTest.Contains(name))
            {
                sets.Add("has a -SelfTest (the runner of the self-tests lists it)");
            }

            if (gateList.Contains(name))
            {
                sets.Add("is in the pure-check table of tools/run-gates.ps1");
            }

            if (liveOnly.Contains(name))
            {
                sets.Add("is in the live-only list of this test");
            }

            if (sets.Count == 0)
            {
                problems.Add($"{file}: has no -SelfTest, is not in the pure-check table of tools/run-gates.ps1 and is not live-only; add a -SelfTest, put it in the table or (by a decision that names it) in the live-only list.");
            }
            else if (sets.Count > 1)
            {
                problems.Add($"{file}: is in more than one set (it {string.Join("; it ", sets)}); keep it in exactly one.");
            }
        }

        foreach (var entry in gateList.Where(entry => !names.Contains(entry)))
        {
            problems.Add($"{entry}: is in the pure-check table of tools/run-gates.ps1 but tools/{entry}.ps1 does not exist.");
        }

        foreach (var entry in liveOnly.Where(entry => !names.Contains(entry)))
        {
            problems.Add($"{entry}: is in the live-only list of this test but tools/{entry}.ps1 does not exist.");
        }

        return problems;
    }

    private static string[] GateTableChecks(string root)
    {
        var script = File.ReadAllText(Path.Combine(root, "tools", "run-gates.ps1"));
        return script.Split('\n')
            .Where(line => line.Contains("[pscustomobject]@{ Check = '", StringComparison.Ordinal))
            .Select(line => Regex.Match(line, "Check = '([^']+)'").Groups[1].Value)
            .ToArray();
    }

    /// <summary>
    /// The checks with a <c>[switch]$SelfTest</c> parameter, as the runner of the self-tests finds them (AST). This test has no PowerShell parser, and the runner is
    /// the one that picks the checks of the gate, so the test asks it: <c>-List</c> prints one check name per line and runs nothing.
    /// </summary>
    private static string[] ListChecksWithSelfTest(string root)
    {
        var info = new ProcessStartInfo("pwsh")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = root,
        };
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(root, "tools", "run-all-check-selftests.ps1"), "-List" })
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
            throw new Xunit.Sdk.XunitException("pwsh (PowerShell 7) is needed to list the checks with a -SelfTest, and it did not start: " + ex.Message);
        }

        using (process)
        {
            var error = process.StandardError.ReadToEndAsync();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(120_000))
            {
                process.Kill(entireProcessTree: true);
                throw new Xunit.Sdk.XunitException("tools/run-all-check-selftests.ps1 -List did not end within 120 s.");
            }

            var output = outputTask.GetAwaiter().GetResult();
            Assert.True(process.ExitCode == 0, $"tools/run-all-check-selftests.ps1 -List exited with {process.ExitCode}: {output} {error.GetAwaiter().GetResult()}");
            return output.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();
        }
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
