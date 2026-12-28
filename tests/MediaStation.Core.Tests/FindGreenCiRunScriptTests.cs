namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 5.2 (AD-33, E05-REQ-08): the step <c>ci</c> of <c>release.yml</c> and <c>tools/find-green-ci-run.ps1</c>. The test takes the
/// <c>run</c> of the step from the real workflow, wraps it as GitHub does, and runs it with <c>pwsh</c> in a temporary git repository that
/// holds a copy of the script. A stub <c>gh.ps1</c> first on PATH records each call and gives the answer of the case, so no test reaches
/// GitHub. The gate step of the workflow runs when the step writes no output (<see cref="ReleaseWorkflowTests"/> checks its condition).
/// </summary>
public class FindGreenCiRunScriptTests
{
    private const string Repository = "owner/code";

    private const string Token = "token-of-the-test-5f1c9a";

    private const string OtherSha = "0123456789012345678901234567890123456789";

    private const string Stub = """
        $ErrorActionPreference = 'Stop'
        Add-Content -LiteralPath (Join-Path $env:STUB_DIR 'calls.txt') -Value (@($args | ForEach-Object { "$_" }) -join "`t")
        if (Test-Path -LiteralPath (Join-Path $env:STUB_DIR 'fail')) { [Console]::Error.WriteLine('stub gh: HTTP 403'); exit 1 }
        Get-Content -LiteralPath (Join-Path $env:STUB_DIR 'answer.json') -Raw
        exit 0
        """;

    [Theory]
    [InlineData("green")]
    [InlineData("green-and-red")]
    [InlineData("green-path-with-ref")]
    public void A_green_push_run_of_ci_yml_for_the_commit_gives_the_output_run_with_its_id(string scenario)
    {
        var result = Run(scenario);

        Assert.True(result.ExitCode == 0, $"{scenario}: exit {result.ExitCode}: {result.Output}");
        Assert.Equal(["run=101"], result.StepOutput);
        Assert.Contains("the run 101 (number 7) of ci.yml is green for " + result.Sha, result.Output, StringComparison.Ordinal);
        Assert.Contains("https://github.com/owner/code/actions/runs/101", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("the gate runs", result.Output, StringComparison.Ordinal);
        AssertOneQuery(result);
    }

    [Theory]
    [InlineData("failure", "no green run")]
    [InlineData("cancelled", "no green run")]
    [InlineData("timed_out", "no green run")]
    [InlineData("skipped", "no green run")]
    [InlineData("in_progress", "no green run")]
    [InlineData("queued", "no green run")]
    [InlineData("no-run", "(0 run(s))")]
    [InlineData("pull_request", "no green run")]
    [InlineData("other-sha", "no green run")]
    [InlineData("other-workflow", "no green run")]
    [InlineData("lookalike-workflow", "no green run")]
    [InlineData("id-not-a-number", "no green run")]
    [InlineData("gh-fails", "gh api failed with exit code 1")]
    [InlineData("not-json", "find-green-ci-run: ")]
    [InlineData("empty-answer", "no workflow_runs")]
    [InlineData("no-workflow-runs", "no workflow_runs")]
    public void Every_other_answer_gives_no_output_and_the_gate_runs(string scenario, string reason)
    {
        var result = Run(scenario);

        AssertGateRuns(result, scenario, reason);
        AssertOneQuery(result);
    }

    [Theory]
    [InlineData("no-gh", "gh")]
    [InlineData("not-a-repo", "git rev-parse HEAD failed")]
    [InlineData("no-repository", "GITHUB_REPOSITORY is not set")]
    public void A_missing_tool_or_variable_gives_no_output_and_the_gate_runs(string scenario, string reason)
    {
        var result = Run(scenario);

        AssertGateRuns(result, scenario, reason);
        Assert.Empty(result.Calls);
    }

    private static void AssertGateRuns(StepRun result, string scenario, string reason)
    {
        // Exit code 0: the step must not stop the job, the gate step after it runs.
        Assert.True(result.ExitCode == 0, $"{scenario}: exit {result.ExitCode}: {result.Output}");
        Assert.Empty(result.StepOutput);
        Assert.Contains(reason, result.Output, StringComparison.Ordinal);
        Assert.Contains("find-green-ci-run: the gate runs.", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, result.Output, StringComparison.Ordinal);
    }

    // One `gh api` call: the runs of the push event of ci.yml for the checked-out commit, and no token in an argument or in the output.
    private static void AssertOneQuery(StepRun result)
    {
        var call = Assert.Single(result.Calls);
        Assert.Equal($"api\trepos/{Repository}/actions/workflows/ci.yml/runs?head_sha={result.Sha}&event=push&per_page=100", call);
        Assert.DoesNotContain(Token, result.Output, StringComparison.Ordinal);
    }

    private static string Answer(string scenario, string sha)
    {
        static string Run(int id, string sha, string status = "completed", string? conclusion = "success", string @event = "push", string path = ".github/workflows/ci.yml", bool textId = false) =>
            $$"""{"id":{{(textId ? $"\"{id}\"" : $"{id}")}},"run_number":7,"head_sha":"{{sha}}","event":"{{@event}}","path":"{{path}}","status":"{{status}}","conclusion":{{(conclusion is null ? "null" : $"\"{conclusion}\"")}},"html_url":"https://github.com/owner/code/actions/runs/{{id}}"}""";

        static string List(params string[] runs) => $$"""{"total_count":{{runs.Length}},"workflow_runs":[{{string.Join(",", runs)}}]}""";

        return scenario switch
        {
            "green" or "no-gh" or "not-a-repo" or "no-repository" => List(Run(101, sha)),
            // The red run comes first: the green one after it must count.
            "green-and-red" => List(Run(100, sha, conclusion: "failure"), Run(101, sha)),
            "green-path-with-ref" => List(Run(101, sha, path: ".github/workflows/ci.yml@refs/heads/master")),
            "failure" or "cancelled" or "timed_out" or "skipped" => List(Run(101, sha, conclusion: scenario)),
            "in_progress" or "queued" => List(Run(101, sha, status: scenario, conclusion: null)),
            "no-run" => List(),
            "pull_request" => List(Run(101, sha, @event: "pull_request")),
            "other-sha" => List(Run(101, OtherSha)),
            "other-workflow" => List(Run(101, sha, path: ".github/workflows/release.yml")),
            "lookalike-workflow" => List(Run(101, sha, path: ".github/workflows/ci.yml.yml")),
            "id-not-a-number" => List(Run(101, sha, textId: true)),
            "gh-fails" => string.Empty,
            "not-json" => "HTTP 200 <html>",
            "empty-answer" => string.Empty,
            "no-workflow-runs" => """{"message":"Not Found"}""",
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "unknown scenario"),
        };
    }

    private sealed record StepRun(int ExitCode, string Output, string[] StepOutput, string[] Calls, string Sha);

    private static StepRun Run(string scenario)
    {
        var steps = ReleaseWorkflowTests.StepsOf(ReleaseWorkflowTests.WorkflowText())
            .Where(step => ReleaseWorkflowTests.RunOf(step).Contains("find-green-ci-run.ps1", StringComparison.Ordinal))
            .ToArray();
        Assert.True(steps.Length == 1, $"release.yml must hold exactly one step that runs find-green-ci-run.ps1, found {steps.Length}");

        var directory = Path.Combine(Path.GetTempPath(), "mediastation-greenrun-" + Guid.NewGuid().ToString("N"));
        var repo = Path.Combine(directory, "repo");
        var bin = Path.Combine(directory, "bin");
        var stub = Path.Combine(directory, "stub");
        Directory.CreateDirectory(Path.Combine(repo, "tools"));
        Directory.CreateDirectory(bin);
        Directory.CreateDirectory(stub);
        try
        {
            File.Copy(Path.Combine(ReleaseWorkflowTests.FindRepoRoot(), "tools", "find-green-ci-run.ps1"), Path.Combine(repo, "tools", "find-green-ci-run.ps1"));
            var sha = OtherSha;
            if (scenario != "not-a-repo")
            {
                ReleaseWorkflowTests.Git(repo, "init", "-q");
                ReleaseWorkflowTests.Git(repo, "commit", "-q", "--allow-empty", "-m", "release");
                sha = ReleaseWorkflowTests.Git(repo, "rev-parse", "HEAD").Trim();
            }

            File.WriteAllText(Path.Combine(bin, "gh.ps1"), Stub);
            File.WriteAllText(Path.Combine(stub, "answer.json"), Answer(scenario, sha));
            if (scenario == "gh-fails")
            {
                File.WriteAllText(Path.Combine(stub, "fail"), string.Empty);
            }

            var stepOutput = Path.Combine(directory, "github-output.txt");
            File.WriteAllText(stepOutput, string.Empty);
            var script = ReleaseWorkflowTests.WriteStepScript(directory, ReleaseWorkflowTests.RunOf(steps[0]));
            var (exitCode, standardOutput, standardError) = ReleaseWorkflowTests.RunProcess(
                "pwsh",
                ReleaseWorkflowTests.RunnerArguments(script),
                repo,
                new Dictionary<string, string?>
                {
                    // Without a stub, the PATH holds only the folder of git: a real gh of this PC is never found.
                    ["PATH"] = scenario == "no-gh" ? GitFolder() : bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
                    ["GITHUB_REPOSITORY"] = scenario == "no-repository" ? null : Repository,
                    ["GITHUB_OUTPUT"] = stepOutput,
                    // The script asks for the commit of HEAD, not for the commit of the event.
                    ["GITHUB_SHA"] = OtherSha,
                    ["GH_TOKEN"] = Token,
                    ["GH_HOST"] = "stub.invalid",
                    ["GH_CONFIG_DIR"] = stub,
                    ["STUB_DIR"] = stub,
                    ["GIT_CEILING_DIRECTORIES"] = Path.GetDirectoryName(directory)!,
                });

            var calls = Path.Combine(stub, "calls.txt");
            return new StepRun(
                exitCode,
                standardOutput + standardError,
                File.ReadAllLines(stepOutput).Where(line => line.Length > 0).ToArray(),
                File.Exists(calls) ? File.ReadAllLines(calls) : [],
                sha);
        }
        finally
        {
            ReleaseWorkflowTests.DeleteDirectory(directory);
        }
    }

    private static string GitFolder()
    {
        var folder = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(entry => File.Exists(Path.Combine(entry, "git.exe")));
        Assert.True(folder is not null, "git.exe is needed by this test, and no folder of PATH holds it");
        Assert.False(
            new[] { "gh.exe", "gh.cmd", "gh.bat", "gh.ps1" }.Any(name => File.Exists(Path.Combine(folder!, name))),
            $"the folder of git holds a gh: the case without gh would call it ({folder})");
        return folder!;
    }
}
