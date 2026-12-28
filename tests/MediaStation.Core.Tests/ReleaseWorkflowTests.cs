using System.Text.RegularExpressions;
using System.Xml.Linq;
using YamlDotNet.RepresentationModel;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 11.10 (AD-13) and ticket 2.9 (AD-20): the shape of <c>.github/workflows/release.yml</c>, the workflow that publishes a
/// GitHub Release on a tag. The gate on a push of master or release/* and on a pull request is <c>ci.yml</c>, not this file; <c>release.yml</c> calls the same
/// gate (<c>tools/run-gates.ps1</c>) and has no list of tests of its own. The workflow cannot run in a test (a tag publishes a GitHub
/// Release), so these tests parse it and keep the parts that the Updater and the release rely on: the trigger, the steps and their
/// order, and the publish step (ticket 5.1, AD-33: it only calls <c>tools/publish-release.ps1</c>, which
/// <see cref="PublishReleaseScriptTests"/> runs). <c>actionlint</c> checks the syntax; this class checks the intent. The rules of the gate
/// step, of the order and of the publish step are functions on the workflow text that return a list of problems: the same function checks the real file (zero problems)
/// and a broken copy in memory (at least one problem), so a rule that checks nothing fails the matrix tests. Ticket 5.2 (AD-33): the gate is skipped only when the step
/// right before it found a green run of <c>ci.yml</c>; <see cref="FindGreenCiRunScriptTests"/> runs that step and its script.
/// </summary>
public class ReleaseWorkflowTests
{
    private const string GateCall = "./tools/run-gates.ps1 -Ref release";

    private const string ExitCodeLine = "if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }";

    // The step of the gate as it stands in release.yml: the anchor of the broken copies.
    private const string GateStep =
        "      - name: Run the gate\n        if: steps.ci.outputs.run == ''\n        run: |\n          ./tools/run-gates.ps1 -Ref release\n          if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }\n\n";

    // Ticket 5.2 (AD-33): the condition of the gate step. It runs when the step `ci` gave no output, so every doubt runs the gate.
    private const string GateCondition = "steps.ci.outputs.run == ''";

    // Ticket 5.2: the step that looks for a green run of ci.yml, as it stands in release.yml (with the comment above it): the anchor of the broken copies.
    private static readonly string CiStep = string.Join(
        "\n",
        "      # The minutes of a private repository are limited (AD-33): a green gate of ci.yml for this commit is enough. In every other",
        "      # case, also an error of the request, the script writes no output and the gate runs.",
        "      - name: Look for a green gate of this commit",
        "        id: ci",
        "        env:",
        "          GH_TOKEN: ${{ github.token }}",
        "        run: |",
        "          ./tools/find-green-ci-run.ps1",
        "          if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }",
        "",
        "");

    // Ticket 5.1 (AD-33): the call of the publish step, as it stands in release.yml.
    private const string PublishCall = "./tools/publish-release.ps1 -Version $env:VERSION -CodeRepo $env:GITHUB_REPOSITORY -AssetsDir artifacts";

    // The whole env of the publish step: the only place of release.yml that reads a secret or a variable of the repository.
    private static readonly (string Name, string Value)[] PublishEnv =
    [
        ("GH_TOKEN", "${{ github.token }}"),
        ("RELEASES_REPO", "${{ vars.RELEASES_REPO }}"),
        ("RELEASES_TOKEN", "${{ secrets.RELEASES_TOKEN }}"),
        ("VERSION", "${{ steps.version.outputs.version }}"),
    ];

    // The allow-list of release.yml (AD-20): the keys of the file and of its job, and the only steps with their only keys.
    private static readonly string[] AllowedWorkflowKeys = ["name", "on", "permissions", "jobs"];

    private static readonly string[] AllowedJobKeys = ["runs-on", "timeout-minutes", "defaults", "steps"];

    private static readonly Dictionary<string, string[]> AllowedSteps = new(StringComparer.Ordinal)
    {
        ["Check out"] = ["name", "uses", "with"],
        ["Read the version from the tag"] = ["name", "id", "env", "run"],
        ["Check that the tag is on master or a release branch"] = ["name", "run"],
        ["Set up .NET"] = ["name", "uses", "with"],
        ["Set up Node"] = ["name", "uses", "with"],
        ["Show the Edge version"] = ["name", "run"],
        ["Look for a green gate of this commit"] = ["name", "id", "env", "run"],
        ["Run the gate"] = ["name", "if", "run"],
        ["Upload the gate logs"] = ["name", "if", "uses", "with"],
        ["Package"] = ["name", "env", "run"],
        ["Check the package"] = ["name", "env", "run"],
        ["Publish the release"] = ["name", "env", "run"],
    };

    // The step of the tag branch check as it stands in release.yml (with the comment above it): the anchor of the broken copies.
    private static readonly string OriginStep = string.Join(
        "\n",
        "      # A tag on a commit that no origin/master or origin/release/* branch holds stops the run here, before the gate (backlog-33).",
        "      # `fetch-depth: 0` of the checkout gives the history and every origin branch, so this step fetches nothing.",
        "      - name: Check that the tag is on master or a release branch",
        "        run: |",
        "          $branches = @(git for-each-ref --format='%(refname)' refs/remotes/origin/master refs/remotes/origin/release/)",
        "          if ($LASTEXITCODE -ne 0) { Write-Error \"git for-each-ref failed with exit code $LASTEXITCODE.\"; exit 1 }",
        "          if ($branches -notcontains 'refs/remotes/origin/master') { Write-Error 'The checkout has no origin/master: this check needs the full history (fetch-depth: 0).'; exit 1 }",
        "          foreach ($branch in $branches) {",
        "            git merge-base --is-ancestor $env:GITHUB_REF $branch",
        "            if ($LASTEXITCODE -eq 0) { Write-Host \"The tag $env:GITHUB_REF is on $branch.\"; exit 0 }",
        "            if ($LASTEXITCODE -ne 1) { Write-Error \"git merge-base failed with exit code $LASTEXITCODE for $branch.\"; exit 1 }",
        "          }",
        "          Write-Error \"The tag $env:GITHUB_REF is not on origin/master or an origin/release/* branch. Push the branch first, then the tag.\"",
        "          exit 1",
        "",
        "");

    // Ticket 4.24 (retro D14): the Edge version step as it stands in release.yml (with the comment above it): the anchor of the broken copies.
    private static readonly string EdgeStep = string.Join(
        "\n",
        "      # The step npm-test-edge of the gate starts the headless Edge of the runner image (the harness of web/page/edge, AD-19).",
        "      # This step only prints the version of that Edge and does not start it. A missing msedge.exe fails the job (AD-19).",
        "      - name: Show the Edge version",
        "        run: |",
        "          $edge = $null",
        "          foreach ($root in @(${env:ProgramFiles(x86)}, $env:ProgramFiles)) {",
        "            if (-not $root) { continue }",
        "            $candidate = Join-Path $root 'Microsoft\\Edge\\Application\\msedge.exe'",
        "            if (Test-Path -LiteralPath $candidate) { $edge = $candidate; break }",
        "          }",
        "          if (-not $edge) {",
        "            Write-Host 'msedge.exe was not found in Program Files (x86) or in Program Files.'",
        "            exit 1",
        "          }",
        "          Write-Host \"Edge version: $((Get-Item -LiteralPath $edge).VersionInfo.ProductVersion)\"",
        "",
        "");

    private static readonly string[] AllowedActions = ["actions/checkout", "actions/setup-dotnet", "actions/setup-node", "actions/upload-artifact"];

    // No step of release.yml has a list of tests of its own (AD-20): the gate is the only one, and it holds the Desktop filter.
    private static readonly string[] OwnTestText = ["dotnet test", "npm", "MediaStation.Core.Tests", "MediaStation.App.Tests"];

    // The keys of a step that may have no condition: the Edge version step and the tag branch check.
    private static readonly string[] AllowedGateStepKeys = ["name", "run"];

    // The keys of the gate step. Its one condition is GateCondition (the rule GreenRun).
    private static readonly string[] AllowedConditionalGateKeys = ["name", "if", "run"];

    private static readonly Dictionary<string, Func<string, string, List<string>>> Rules = new(StringComparer.Ordinal)
    {
        // Backlog-37 (AD-20, DW-416): the upload of the gate logs, with the rule of ci.yml and the ref release.
        ["Artifact"] = (workflow, _) => CiWorkflowTests.ArtifactProblems(workflow, "release"),
        ["Edge"] = (workflow, _) => EdgeProblems(workflow, CiWorkflowText()),
        ["Gate"] = GateProblems,
        ["GreenRun"] = (workflow, _) => GreenRunProblems(workflow),
        ["Order"] = (workflow, _) => OrderProblems(workflow),
        ["Origin"] = (workflow, _) => OriginProblems(workflow),
        ["Publish"] = (workflow, _) => PublishProblems(workflow),
    };

    [Fact]
    public void The_trigger_is_a_push_of_v_tags_and_nothing_else()
    {
        var root = LoadWorkflow();

        // YamlStream keeps `on` as text (no YAML 1.1 boolean), so the key is looked up as "on".
        var on = Assert.IsType<YamlMappingNode>(Get(root, "on"));
        Assert.Equal(["push"], Keys(on));
        var push = Assert.IsType<YamlMappingNode>(Get(on, "push"));
        Assert.Equal(["tags"], Keys(push));
        var tags = Assert.IsType<YamlSequenceNode>(Get(push, "tags"));
        Assert.Equal(["v*"], tags.Children.Select(Scalar).ToArray());
    }

    [Fact]
    public void One_job_runs_on_a_windows_runner()
    {
        var jobs = Assert.IsType<YamlMappingNode>(Get(LoadWorkflow(), "jobs"));

        var name = Assert.Single(Keys(jobs));
        var runsOn = Scalar(Get((YamlMappingNode)Get(jobs, name), "runs-on"));
        Assert.StartsWith("windows-", runsOn, StringComparison.Ordinal);
    }

    [Fact]
    public void The_gate_is_skipped_only_when_the_step_before_it_found_a_green_run_of_ci_yml() => AssertClean("GreenRun");

    [Fact]
    public void Only_the_four_first_party_actions_are_used()
    {
        var uses = Steps().Select(step => step.Children.TryGetValue(new YamlScalarNode("uses"), out var node) ? Scalar(node) : null)
            .Where(value => value is not null)
            .Select(value => value!)
            .ToArray();

        Assert.NotEmpty(uses);
        foreach (var action in uses)
        {
            var name = action.Split('@')[0];
            Assert.Contains(name, AllowedActions);
            Assert.Matches(@"^[^@]+@v\d+$", action);
        }
    }

    [Fact]
    public void The_steps_run_in_the_order_version_tag_branch_gate_upload_package_check_publish() => AssertClean("Order");

    [Fact]
    public void The_gate_logs_are_uploaded_by_one_step_right_after_the_gate_when_the_job_fails_or_is_cancelled() => AssertClean("Artifact");

    [Fact]
    public void The_tag_must_be_on_master_or_a_release_branch() => AssertClean("Origin");

    [Fact]
    public void The_edge_step_is_the_step_of_ci_yml_after_setup_Node_and_before_the_gate() => AssertClean("Edge");

    [Fact]
    public void The_publish_step_only_calls_the_publish_script_and_only_it_reads_the_secret_and_the_variable() => AssertClean("Publish");

    [Fact]
    public void The_gate_runs_the_tests_and_the_desktop_tests_stay_out() => AssertClean("Gate");

    [Fact]
    public void The_rule_set_is_the_one_that_the_matrix_uses()
    {
        // A rule that is not in Rules is not checked by the facts above; keep the names in one place.
        Assert.Equal(["Artifact", "Edge", "Gate", "GreenRun", "Order", "Origin", "Publish"], Rules.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("a: [")]
    [InlineData("a: 1\n---\nb: 2\n")]
    [InlineData("jobs: 3\n")]
    [InlineData("jobs:\n  release: 3\n")]
    public void A_strange_file_gives_problems_and_no_exception(string text)
    {
        foreach (var rule in Rules.Keys)
        {
            var problems = Rules[rule](text, GateScriptText());
            Assert.True(problems.Count > 0, $"rule {rule} found no problem in '{text}'");
        }
    }

    // ---- Broken copies: each row of the I/O matrix of the ticket. ----

    [Theory]
    [InlineData("no-gate")]
    [InlineData("own-dotnet-test")]
    [InlineData("own-npm")]
    [InlineData("gate-extra-switch")]
    [InlineData("gate-no-exit-code")]
    [InlineData("gate-continue-on-error")]
    [InlineData("gate-after-package")]
    [InlineData("gate-before-node")]
    [InlineData("publish-not-last")]
    [InlineData("check-without-manual")]
    [InlineData("script-without-desktop-filter")]
    [InlineData("no-origin-step")]
    [InlineData("origin-after-gate")]
    [InlineData("origin-no-exit-1")]
    [InlineData("origin-master-only")]
    [InlineData("origin-continue-on-error")]
    [InlineData("checkout-shallow")]
    [InlineData("checkout-depth-1")]
    [InlineData("publish-extra-switch")]
    [InlineData("publish-no-exit-code")]
    [InlineData("publish-continue-on-error")]
    [InlineData("publish-extra-env")]
    [InlineData("secret-in-other-step")]
    [InlineData("secret-in-job-env")]
    [InlineData("constant-releases-repo")]
    [InlineData("own-release-create")]
    [InlineData("extra-step")]
    [InlineData("edge-missing")]
    [InlineData("edge-differs")]
    [InlineData("edge-after-gate")]
    [InlineData("edge-before-node")]
    [InlineData("edge-if")]
    [InlineData("artifact-missing")]
    [InlineData("artifact-always")]
    [InlineData("artifact-failure-only")]
    [InlineData("artifact-ci-path")]
    [InlineData("artifact-before-gate")]
    [InlineData("artifact-after-package")]
    [InlineData("artifact-retention-30")]
    [InlineData("artifact-continue-on-error")]
    [InlineData("gate-no-if")]
    [InlineData("gate-if-false")]
    [InlineData("gate-if-inverted")]
    [InlineData("ci-missing")]
    [InlineData("ci-after-gate")]
    [InlineData("ci-extra-key")]
    [InlineData("ci-extra-line")]
    [InlineData("ci-other-token")]
    [InlineData("no-actions-read")]
    [InlineData("actions-write")]
    [InlineData("concurrency")]
    [InlineData("job-concurrency")]
    public void A_broken_copy_of_release_yml_is_reported_by_the_rule_for_it(string row)
    {
        var workflow = WorkflowText();
        var script = GateScriptText();
        var (brokenWorkflow, brokenScript) = Break(row, workflow, script);

        // A change that changed nothing would pass every rule: the copy must differ from the file.
        Assert.NotEqual((workflow, script), (brokenWorkflow, brokenScript));

        foreach (var (rule, expected) in Expect(row))
        {
            var problems = Rules[rule](brokenWorkflow, brokenScript);
            Assert.True(
                problems.Any(p => p.Contains(expected, StringComparison.Ordinal)),
                $"rule {rule} did not report '{expected}' for row {row}; it reported: [{string.Join(" | ", problems)}]");
        }
    }

    [Fact]
    public void A_mutation_that_changes_nothing_is_a_test_failure()
    {
        Assert.ThrowsAny<Exception>(() => Replace("abc", "missing anchor", "x"));
    }

    // ---- Simulator of the tag branch check: the script of the real step runs in a git repository in the temp directory. ----

    /// <summary>
    /// Ticket backlog-33: the rules above read the text, so they do not prove that the script works. This test takes the <c>run</c> of the
    /// tag branch check from the real <c>release.yml</c>, wraps it as GitHub does (<c>$ErrorActionPreference = 'stop'</c> before it and the exit-code
    /// line after it), and runs it with <c>pwsh</c> in a repository with branches in <c>refs/remotes/origin</c>. The workflow itself cannot run here.
    /// </summary>
    [Theory]
    [InlineData("master", true, "")]
    [InlineData("release-1.2", true, "")]
    [InlineData("release-nested", true, "")]
    [InlineData("annotated", true, "")]
    [InlineData("master-old", true, "")]
    [InlineData("unknown-tag", false, "git merge-base failed with exit code 128")]
    [InlineData("foreign", false, "origin/master or an origin/release/*")]
    [InlineData("no-branch", false, "origin/master or an origin/release/*")]
    [InlineData("release-second", true, "")]
    [InlineData("releasefoo", false, "origin/master or an origin/release/*")]
    [InlineData("no-origin-master", false, "no origin/master")]
    [InlineData("not-a-repo", false, "git for-each-ref failed with exit code")]
    public void The_tag_branch_check_passes_a_tag_on_master_or_a_release_branch_and_stops_any_other(string scenario, bool passes, string expectedText)
    {
        var checks = StepsOf(WorkflowText()).Where(step => RunOf(step).Contains("merge-base --is-ancestor", StringComparison.Ordinal)).ToArray();
        Assert.True(checks.Length == 1, $"release.yml must hold exactly one step with `git merge-base --is-ancestor` (the tag branch check), found {checks.Length}");

        var directory = Path.Combine(Path.GetTempPath(), "mediastation-tagcheck-" + Guid.NewGuid().ToString("N"));
        var repo = Path.Combine(directory, "repo");
        Directory.CreateDirectory(repo);
        try
        {
            var scriptPath = WriteStepScript(directory, RunOf(checks[0]));

            Git(repo, "init", "-q");
            var main = Commit(repo, "main");
            var tag = "v1.2.3";
            var gitRef = "refs/tags/" + tag;
            switch (scenario)
            {
                case "master":
                    UpdateRef(repo, "master", main);
                    Git(repo, "tag", tag, main);
                    break;
                case "master-old":
                    // The tag is on an older commit that master holds: the ancestor test must pass it, a test of the tip of master would not.
                    UpdateRef(repo, "master", Commit(repo, "newer", from: main));
                    Git(repo, "tag", tag, main);
                    break;
                case "unknown-tag":
                    // git merge-base cannot resolve the ref (exit 128): neither "on the branch" nor "not on the branch".
                    UpdateRef(repo, "master", main);
                    gitRef = "refs/tags/v9.9.9";
                    break;
                case "release-1.2":
                    UpdateRef(repo, "master", main);
                    UpdateRef(repo, "release/1.2", Commit(repo, "patch", from: main));
                    Git(repo, "tag", tag, Git(repo, "rev-parse", "refs/remotes/origin/release/1.2").Trim());
                    break;
                case "release-nested":
                    UpdateRef(repo, "master", main);
                    UpdateRef(repo, "release/1/2", Commit(repo, "patch", from: main));
                    Git(repo, "tag", tag, Git(repo, "rev-parse", "refs/remotes/origin/release/1/2").Trim());
                    break;
                case "annotated":
                    UpdateRef(repo, "master", main);
                    Git(repo, "tag", "-a", tag, "-m", "annotated", main);
                    break;
                case "foreign":
                    UpdateRef(repo, "master", main);
                    var foreign = Commit(repo, "feature", from: main);
                    UpdateRef(repo, "feature", foreign);
                    Git(repo, "tag", tag, foreign);
                    break;
                case "no-branch":
                    UpdateRef(repo, "master", main);
                    Git(repo, "tag", tag, Commit(repo, "loose", from: main));
                    break;
                case "release-second":
                    // Two release branches, and only the second one holds the tag: the loop must not stop after the first branch.
                    UpdateRef(repo, "master", main);
                    UpdateRef(repo, "release/1.1", Commit(repo, "old line", from: main));
                    var second = Commit(repo, "new line", from: main);
                    UpdateRef(repo, "release/1.2", second);
                    Git(repo, "tag", tag, second);
                    break;
                case "releasefoo":
                    // Catches a loose match such as the glob `release*`: origin/releasefoo is not a release branch.
                    UpdateRef(repo, "master", main);
                    var lookalike = Commit(repo, "lookalike", from: main);
                    UpdateRef(repo, "releasefoo", lookalike);
                    Git(repo, "tag", tag, lookalike);
                    break;
                case "no-origin-master":
                    // A checkout without origin/master, as a checkout without `fetch-depth: 0` gives it.
                    UpdateRef(repo, "feature", main);
                    Git(repo, "tag", tag, main);
                    break;
                case "not-a-repo":
                    // git for-each-ref fails (exit 128) outside a repository; the ceiling stops git before the parents of the directory.
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "unknown scenario");
            }

            var notARepo = scenario == "not-a-repo";
            var (exitCode, standardOutput, standardError) = RunProcess(
                "pwsh",
                RunnerArguments(scriptPath),
                notARepo ? directory : repo,
                new Dictionary<string, string?>
                {
                    ["GITHUB_REF"] = gitRef,
                    ["GIT_CEILING_DIRECTORIES"] = Path.GetDirectoryName(directory)!,
                });
            var output = standardOutput + standardError;

            if (passes)
            {
                Assert.True(exitCode == 0, $"scenario {scenario}: the check must pass (exit 0), it exited {exitCode}: {output}");
            }
            else
            {
                Assert.True(exitCode != 0, $"scenario {scenario}: the check must stop the workflow (exit not 0), it exited 0: {output}");
                // pwsh may wrap a long error message, also inside a word, and may color it: the text is compared without
                // ANSI sequences and without white space.
                var plain = Regex.Replace(Regex.Replace(output, @"\x1b\[[0-9;?]*[A-Za-z]", string.Empty), @"\s+", string.Empty);
                Assert.True(plain.Contains(Regex.Replace(expectedText, @"\s+", string.Empty), StringComparison.Ordinal), $"scenario {scenario}: the message must hold '{expectedText}'; the output was: {output}");
            }
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    /// <summary>
    /// Ticket 4.24 (retro D14): the rule above compares the text of the Edge step with ci.yml, so it does not prove what the step does. This test takes
    /// the <c>run</c> of the step from the real <c>release.yml</c>, wraps it as GitHub does, and runs it with <c>pwsh</c> on empty folders in place of
    /// <c>ProgramFiles</c> and <c>ProgramFiles(x86)</c>. The <c>msedge.exe</c> of the test is a copy of <c>whoami.exe</c>, a real PE file with a
    /// <c>ProductVersion</c>. The step only reads the file; nothing starts.
    /// </summary>
    [Theory]
    [InlineData("no-edge", false)]
    [InlineData("x86", true)]
    [InlineData("native-only", true)]
    public void The_edge_step_fails_without_msedge_and_prints_the_version_with_it(string scenario, bool passes)
    {
        var steps = StepsOf(WorkflowText()).Where(step => RunOf(step).Contains("msedge.exe", StringComparison.Ordinal)).ToArray();
        Assert.True(steps.Length == 1, $"release.yml must hold exactly one step that reads msedge.exe (the Edge version step), found {steps.Length}");

        var directory = Path.Combine(Path.GetTempPath(), "mediastation-edgestep-" + Guid.NewGuid().ToString("N"));
        var programFiles = Path.Combine(directory, "pf");
        var programFilesX86 = Path.Combine(directory, "x86");
        Directory.CreateDirectory(programFiles);
        Directory.CreateDirectory(programFilesX86);
        try
        {
            string? expectedVersion = null;
            if (passes)
            {
                var root = scenario == "x86" ? programFilesX86 : programFiles;
                var application = Path.Combine(root, "Microsoft", "Edge", "Application");
                Directory.CreateDirectory(application);
                var edge = Path.Combine(application, "msedge.exe");
                File.Copy(Path.Combine(Environment.SystemDirectory, "whoami.exe"), edge);
                expectedVersion = System.Diagnostics.FileVersionInfo.GetVersionInfo(edge).ProductVersion;
                Assert.False(string.IsNullOrEmpty(expectedVersion), "the copy of whoami.exe has no ProductVersion: the test cannot prove the version line");
            }

            var scriptPath = WriteStepScript(directory, RunOf(steps[0]));
            var (exitCode, standardOutput, standardError) = RunProcess(
                "pwsh",
                RunnerArguments(scriptPath),
                directory,
                new Dictionary<string, string?>
                {
                    ["ProgramFiles"] = programFiles,

                    // pwsh 7 sets ProgramFiles from ProgramW6432 at start, so both must point at the test folder.
                    ["ProgramW6432"] = programFiles,
                    ["ProgramFiles(x86)"] = programFilesX86,
                });
            var output = standardOutput + standardError;

            if (passes)
            {
                Assert.True(exitCode == 0, $"scenario {scenario}: the step must pass (exit 0), it exited {exitCode}: {output}");
                Assert.Contains("Edge version: " + expectedVersion, output, StringComparison.Ordinal);
            }
            else
            {
                Assert.True(exitCode == 1, $"scenario {scenario}: the step must stop with exit 1, it exited {exitCode}: {output}");
                Assert.Contains("msedge.exe was not found", output, StringComparison.Ordinal);
            }
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    // GitHub puts a line before the script and one after it, and runs the file as `pwsh -command ". '{0}'"`; the tests do the same.
    internal static string WriteStepScript(string directory, string run)
    {
        var path = Path.Combine(directory, "step.ps1");
        File.WriteAllText(path, "$ErrorActionPreference = 'stop'\n" + run + "\nif ((Test-Path -LiteralPath variable:\\LASTEXITCODE)) { exit $LASTEXITCODE }\n");
        return path;
    }

    // A single quote in the temp path (for example in the name of a user profile) is doubled, as PowerShell needs inside '...'.
    internal static string[] RunnerArguments(string scriptPath) =>
        ["-NoProfile", "-NonInteractive", "-Command", $". '{scriptPath.Replace("'", "''", StringComparison.Ordinal)}'"];

    private static void UpdateRef(string repo, string branch, string sha) => Git(repo, "update-ref", "refs/remotes/origin/" + branch, sha);

    // A commit with no content; `from` puts the HEAD on that commit first, so that each commit has the first one as its parent.
    private static string Commit(string repo, string message, string? from = null)
    {
        if (from is not null)
        {
            Git(repo, "checkout", "-q", "--detach", from);
        }

        Git(repo, "commit", "-q", "--allow-empty", "-m", message);
        return Git(repo, "rev-parse", "HEAD").Trim();
    }

    internal static string Git(string repo, params string[] arguments)
    {
        // No hooks of the user's config run on the commits of the test (the folder `no-hooks` does not exist).
        string[] identity =
        [
            "-c", "user.name=test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false", "-c", "tag.gpgsign=false",
            "-c", "core.hooksPath=no-hooks",
        ];
        var (exitCode, standardOutput, standardError) = RunProcess("git", [.. identity, .. arguments], repo, new Dictionary<string, string?>());
        Assert.True(exitCode == 0, $"git {string.Join(' ', arguments)} exited {exitCode}: {standardOutput}{standardError}");

        // Only the standard output is the value (a SHA, for example); a warning on the standard error is not part of it.
        return standardOutput;
    }

    // Variables that point git at another repository (set, for example, when the tests run from a git hook): the test repository
    // in the temp directory must be the only one that git sees.
    private static readonly string[] GitLocationVariables =
        ["GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_OBJECT_DIRECTORY", "GIT_ALTERNATE_OBJECT_DIRECTORIES", "GIT_COMMON_DIR", "GIT_NAMESPACE"];

    internal static (int ExitCode, string StandardOutput, string StandardError) RunProcess(string file, string[] arguments, string workingDirectory, Dictionary<string, string?> environment)
    {
        var info = new System.Diagnostics.ProcessStartInfo(file)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        foreach (var name in GitLocationVariables)
        {
            info.Environment.Remove(name);
        }

        // A null value takes the variable out of the environment of the child.
        foreach (var (name, value) in environment)
        {
            if (value is null)
            {
                info.Environment.Remove(name);
            }
            else
            {
                info.Environment[name] = value;
            }
        }

        System.Diagnostics.Process process;
        try
        {
            process = System.Diagnostics.Process.Start(info) ?? throw new InvalidOperationException($"{file} did not start.");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new Xunit.Sdk.XunitException($"{file} is needed by this test, and it did not start: {ex.Message}");
        }

        using (process)
        {
            var errorTask = process.StandardError.ReadToEndAsync();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(60_000))
            {
                process.Kill(entireProcessTree: true);
                throw new Xunit.Sdk.XunitException($"{file} did not end within 60 s; its process tree was stopped.");
            }

            // WaitForExit with a time limit does not wait for the end of the redirected streams.
            process.WaitForExit();
            return (process.ExitCode, outputTask.GetAwaiter().GetResult(), errorTask.GetAwaiter().GetResult());
        }
    }

    internal static void DeleteDirectory(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        // Git marks the files of its objects read-only; a read-only file stops Directory.Delete on Windows.
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(directory, recursive: true);
    }

    private static (string Workflow, string Script) Break(string row, string workflow, string script) => row switch
    {
        "no-gate" => (Replace(workflow, GateStep, string.Empty), script),
        "own-dotnet-test" => (Replace(workflow, GateStep, GateStep + "      - name: Test App\n        run: dotnet test --project tests/MediaStation.App.Tests/MediaStation.App.Tests.csproj\n\n"), script),
        "own-npm" => (Replace(workflow, GateStep, GateStep + "      - name: Test web\n        working-directory: web\n        run: npm test\n\n"), script),
        "gate-extra-switch" => (Replace(workflow, "run-gates.ps1 -Ref release", "run-gates.ps1 -Ref release -StepTimeoutMinutes 5"), script),
        "gate-no-exit-code" => (Replace(workflow, "-Ref release\n          if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }\n", "-Ref release\n"), script),
        "gate-continue-on-error" => (Replace(workflow, "      - name: Run the gate\n", "      - name: Run the gate\n        continue-on-error: true\n"), script),
        "gate-after-package" => (Replace(Replace(workflow, GateStep, string.Empty), "      - name: Check the package\n", GateStep + "      - name: Check the package\n"), script),
        "gate-before-node" => (Replace(Replace(workflow, GateStep, string.Empty), "      - name: Set up Node\n", GateStep + "      - name: Set up Node\n"), script),
        "check-without-manual" => (Replace(workflow, "win-x64.zip\" -Manual", "win-x64.zip\""), script),
        "publish-not-last" => (workflow.TrimEnd() + "\n\n      - name: After the publish\n        run: Write-Host done\n", script),
        "script-without-desktop-filter" => (workflow, BreakDotnetTestFilter(script)),
        "no-origin-step" => (Replace(workflow, OriginStep, string.Empty), script),
        "origin-after-gate" => (Replace(Replace(workflow, OriginStep, string.Empty), "      - name: Package\n", OriginStep + "      - name: Package\n"), script),
        "origin-no-exit-1" => (Replace(workflow, OriginStep, OriginStep.Replace("exit 1", "exit 0", StringComparison.Ordinal)), script),
        "origin-master-only" => (Replace(workflow, OriginStep, OriginStep.Replace(" refs/remotes/origin/release/", string.Empty, StringComparison.Ordinal)), script),
        "origin-continue-on-error" => (Replace(workflow, "      - name: Check that the tag is on master or a release branch\n", "      - name: Check that the tag is on master or a release branch\n        continue-on-error: true\n"), script),
        "checkout-shallow" => (Replace(workflow, "        uses: actions/checkout@v7\n        with:\n          fetch-depth: 0\n", "        uses: actions/checkout@v7\n"), script),
        "checkout-depth-1" => (Replace(workflow, "        with:\n          fetch-depth: 0\n", "        with:\n          fetch-depth: 1\n"), script),
        "publish-extra-switch" => (Replace(workflow, "-AssetsDir artifacts\n", "-AssetsDir artifacts -Verbose\n"), script),
        "publish-no-exit-code" => (Replace(workflow, "-AssetsDir artifacts\n          if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }\n", "-AssetsDir artifacts\n"), script),
        "publish-continue-on-error" => (Replace(workflow, "      - name: Publish the release\n", "      - name: Publish the release\n        continue-on-error: true\n"), script),
        "publish-extra-env" => (Replace(workflow, "          GH_TOKEN: ${{ github.token }}\n", "          GH_TOKEN: ${{ github.token }}\n          GH_DEBUG: api\n"), script),
        "secret-in-other-step" => (Replace(workflow, "      - name: Package\n        env:\n", "      - name: Package\n        env:\n          RELEASES_TOKEN: ${{ secrets.RELEASES_TOKEN }}\n"), script),
        "secret-in-job-env" => (Replace(workflow, "    runs-on: windows-latest\n", "    runs-on: windows-latest\n    env:\n      RELEASES_TOKEN: ${{ secrets.RELEASES_TOKEN }}\n"), script),
        "constant-releases-repo" => (Replace(workflow, "${{ vars.RELEASES_REPO }}", "some-owner/some-releases"), script),
        "own-release-create" => (Replace(workflow, "          ./tools/check-release-package.ps1 -SelfTest\n", "          gh release create v1.0.0\n          ./tools/check-release-package.ps1 -SelfTest\n"), script),
        "extra-step" => (Replace(workflow, "      - name: Package\n", "      - name: Tell someone\n        run: Write-Host done\n\n      - name: Package\n"), script),
        "edge-missing" => (Replace(workflow, EdgeStep, string.Empty), script),
        "edge-differs" => (Replace(workflow, "            exit 1\n          }\n          Write-Host \"Edge version:", "            exit 0\n          }\n          Write-Host \"Edge version:"), script),
        "edge-after-gate" => (Replace(Replace(workflow, EdgeStep, string.Empty), "      - name: Package\n", EdgeStep + "      - name: Package\n"), script),
        "edge-before-node" => (Replace(Replace(workflow, EdgeStep, string.Empty), "      - name: Set up Node\n", EdgeStep + "      - name: Set up Node\n"), script),
        "edge-if" => (Replace(workflow, "      - name: Show the Edge version\n", "      - name: Show the Edge version\n        if: false\n"), script),
        "artifact-missing" => (workflow[..workflow.IndexOf("      # The gate logs", StringComparison.Ordinal)] + workflow[workflow.IndexOf("      - name: Package\n", StringComparison.Ordinal)..], script),
        "artifact-always" => (Replace(workflow, "if: failure() || cancelled()", "if: always()"), script),
        "artifact-failure-only" => (Replace(workflow, "if: failure() || cancelled()", "if: failure()"), script),
        "artifact-ci-path" => (Replace(workflow, "mediastation-gate/release", "mediastation-gate/ci"), script),
        "artifact-before-gate" => (MoveArtifactStep(workflow, "      # The same gate as in ci.yml and on the development PC"), script),
        "artifact-after-package" => (MoveArtifactStep(workflow, "      - name: Check the package\n"), script),
        "artifact-retention-30" => (Replace(workflow, "retention-days: 7", "retention-days: 30"), script),
        "artifact-continue-on-error" => (Replace(workflow, "        if: failure() || cancelled()\n", "        if: failure() || cancelled()\n        continue-on-error: true\n"), script),
        "gate-no-if" => (Replace(workflow, "        if: steps.ci.outputs.run == ''\n", string.Empty), script),
        "gate-if-false" => (Replace(workflow, "        if: steps.ci.outputs.run == ''\n", "        if: false\n"), script),
        "gate-if-inverted" => (Replace(workflow, "steps.ci.outputs.run == ''", "steps.ci.outputs.run != ''"), script),
        "ci-missing" => (Replace(workflow, CiStep, string.Empty), script),
        "ci-after-gate" => (Replace(Replace(workflow, CiStep, string.Empty), "      - name: Package\n", CiStep + "      - name: Package\n"), script),
        "ci-extra-key" => (Replace(workflow, "        id: ci\n", "        id: ci\n        continue-on-error: true\n"), script),
        "ci-extra-line" => (Replace(workflow, "          ./tools/find-green-ci-run.ps1\n", "          ./tools/find-green-ci-run.ps1\n          'run=1' >> $env:GITHUB_OUTPUT\n"), script),
        "ci-other-token" => (Replace(workflow, CiStep, CiStep.Replace("${{ github.token }}", "${{ secrets.RELEASES_TOKEN }}", StringComparison.Ordinal)), script),
        "no-actions-read" => (Replace(workflow, "  actions: read\n", string.Empty), script),
        "actions-write" => (Replace(workflow, "  actions: read\n", "  actions: write\n"), script),
        "concurrency" => (Replace(workflow, "\njobs:\n", "\nconcurrency:\n  group: release\n  cancel-in-progress: true\n\njobs:\n"), script),
        "job-concurrency" => (Replace(workflow, "    runs-on: windows-latest\n", "    runs-on: windows-latest\n    concurrency: release\n"), script),
        _ => throw new ArgumentOutOfRangeException(nameof(row), row, "unknown row"),
    };

    // Backlog-37: the upload step (with its comment) moves to the place just before the anchor.
    private static string MoveArtifactStep(string workflow, string anchor)
    {
        var start = workflow.IndexOf("      # The gate logs", StringComparison.Ordinal);
        var end = workflow.IndexOf("      - name: Package\n", StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "release.yml has no upload step of the gate logs before the Package step");
        var step = workflow[start..end];
        var rest = workflow[..start] + workflow[end..];
        var at = rest.IndexOf(anchor, StringComparison.Ordinal);
        Assert.True(at >= 0, $"the anchor '{anchor}' is not in the text");
        return rest[..at] + step + rest[at..];
    }

    // Only the dotnet-test row loses its filter: the synopsis of the script keeps the words, so a rule that reads any text passes.
    private static string BreakDotnetTestFilter(string script)
    {
        var broken = Regex.Replace(script, "(Name = 'dotnet-test';[^\n]*)--filter \"Category!=Desktop\"", "$1--filter \"Category!=None\"");
        Assert.NotEqual(script, broken);
        return broken;
    }

    private static (string Rule, string Expected)[] Expect(string row) => row switch
    {
        "no-gate" => [("Gate", "./tools/run-gates.ps1")],
        "own-dotnet-test" => [("Gate", "dotnet test")],
        "own-npm" => [("Gate", "npm"), ("Gate", "working-directory")],
        "gate-extra-switch" => [("Gate", "gate call")],
        "gate-no-exit-code" => [("Gate", "exit-code line")],
        "gate-continue-on-error" => [("Gate", "continue-on-error")],
        "gate-after-package" => [("Order", "gate must come before the package")],
        "gate-before-node" => [("Order", "setup Node must come before the gate")],
        "publish-not-last" => [("Order", "publish must be the last step")],
        "check-without-manual" => [("Order", "the real check with -Zip must pass -Manual")],
        "script-without-desktop-filter" => [("Gate", "Category!=Desktop")],
        "no-origin-step" => [("Origin", "merge-base --is-ancestor")],
        "origin-after-gate" => [("Order", "tag branch check must come")],
        "origin-no-exit-1" => [("Origin", "exit 1")],
        "origin-master-only" => [("Origin", "refs/remotes/origin/release/")],
        "origin-continue-on-error" => [("Origin", "continue-on-error")],
        "checkout-shallow" => [("Origin", "fetch-depth: 0")],
        "checkout-depth-1" => [("Origin", "fetch-depth: 0")],
        "publish-extra-switch" => [("Publish", "the run of the publish step")],
        "publish-no-exit-code" => [("Publish", "the run of the publish step")],
        "publish-continue-on-error" => [("Publish", "continue-on-error"), ("Order", "continue-on-error")],
        "publish-extra-env" => [("Publish", "the env of the publish step")],
        "secret-in-other-step" => [("Publish", "only the env of the publish step")],
        "secret-in-job-env" => [("Publish", "`env` at the level of the job"), ("Order", "the job has the key 'env'")],
        "constant-releases-repo" => [("Publish", "the env of the publish step")],
        "own-release-create" => [("Publish", "calls `gh`")],
        "extra-step" => [("Order", "'Tell someone' is not in the list")],
        "edge-missing" => [("Edge", "exactly one step must read msedge.exe")],
        "edge-differs" => [("Edge", "differs from the Edge step of ci.yml")],
        "edge-after-gate" => [("Edge", "after setup Node and before the gate")],
        "edge-before-node" => [("Edge", "after setup Node and before the gate")],
        "edge-if" => [("Edge", "the Edge step has the key 'if'")],
        "artifact-missing" => [("Artifact", "exactly one step must use actions/upload-artifact"), ("Order", "the upload of the gate logs must come right after the gate")],
        "artifact-always" => [("Artifact", "if: failure() || cancelled()")],
        "artifact-failure-only" => [("Artifact", "if: failure() || cancelled()")],
        "artifact-ci-path" => [("Artifact", "path")],
        "artifact-before-gate" => [("Artifact", "right after the gate"), ("Order", "the upload of the gate logs must come right after the gate")],
        "artifact-after-package" => [("Artifact", "right after the gate"), ("Order", "the upload of the gate logs must come right after the gate")],
        "artifact-retention-30" => [("Artifact", "retention-days")],
        "artifact-continue-on-error" => [("Artifact", "the keys")],
        "gate-no-if" => [("GreenRun", "the gate step must have `if:")],
        "gate-if-false" => [("GreenRun", "the gate step must have `if:")],
        "gate-if-inverted" => [("GreenRun", "the gate step must have `if:")],
        "ci-missing" => [("GreenRun", "exactly one step must have the id `ci`")],
        "ci-after-gate" => [("GreenRun", "right before the gate")],
        "ci-extra-key" => [("GreenRun", "the step `ci` has the keys"), ("Order", "continue-on-error")],
        "ci-extra-line" => [("GreenRun", "the run of the step `ci`")],
        "ci-other-token" => [("GreenRun", "the env of the step `ci`"), ("Publish", "only the env of the publish step")],
        "no-actions-read" => [("GreenRun", "`actions: read`")],
        "actions-write" => [("GreenRun", "`actions: read`")],
        "concurrency" => [("Order", "the workflow has the key 'concurrency'")],
        "job-concurrency" => [("Order", "the job has the key 'concurrency'")],
        _ => throw new ArgumentOutOfRangeException(nameof(row), row, "unknown row"),
    };

    // ---- Rules. Each takes the workflow text (and the gate script text) and returns the problems found. ----

    private static List<string> GateProblems(string workflowText, string gateScriptText)
    {
        var problems = new List<string>();
        var steps = StepsOf(workflowText);

        // No own list of tests (AD-20): not a `dotnet test`, not an npm call, not a test project, not a directory change.
        foreach (var (step, i) in steps.Select((s, i) => (s, i)))
        {
            var run = RunOf(step);
            foreach (var text in OwnTestText.Where(text => run.Contains(text, StringComparison.Ordinal)))
            {
                problems.Add($"step {i + 1} runs '{text}': the gate is the only test step of release.yml");
            }
        }

        if (Regex.IsMatch(workflowText, @"^[ \t]*(-[ \t]+)?working-directory[ \t]*:", RegexOptions.Multiline))
        {
            problems.Add("the file has a `working-directory`: every step runs at the root of the repository");
        }

        var gates = steps.Where(step => RunOf(step).Contains("run-gates.ps1", StringComparison.Ordinal)).ToArray();
        if (gates.Length != 1)
        {
            problems.Add($"exactly one step must run ./tools/run-gates.ps1, found {gates.Length}");
        }
        else
        {
            var gate = gates[0];

            // The whole script is the call and the exit-code line, nothing else: no other parameter (-SelfTest, -StubCase,
            // -StepTimeoutMinutes) can turn the gate into a stub or a shorter run (AD-20: the same set as the local gate and ci.yml).
            var lines = RunOf(gate).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
            if (lines.Length == 0 || lines[0] != GateCall)
            {
                problems.Add($"the gate call must be exactly `{GateCall}`, with no other parameter");
            }

            if (!lines.Skip(1).SequenceEqual([ExitCodeLine]))
            {
                problems.Add($"the gate step needs the exit-code line `{ExitCodeLine}` right after the call, and nothing else");
            }

            // A key such as `continue-on-error` could let the gate fail unseen. The one condition is checked by the rule GreenRun.
            foreach (var key in Keys(gate).Where(k => !AllowedConditionalGateKeys.Contains(k)))
            {
                problems.Add($"the gate step has the key '{key}'; it may have only {string.Join(", ", AllowedConditionalGateKeys)}");
            }
        }

        // The tests that the gate runs must leave out the Desktop tests: a runner has no real desktop. The filter must stand in the
        // dotnet-test row of the step table; the same words in the synopsis of the script do not count.
        if (!Regex.IsMatch(gateScriptText, "Name = 'dotnet-test';[^\n]*test MediaStation\\.slnx --filter \"Category!=Desktop\""))
        {
            problems.Add("tools/run-gates.ps1 has no dotnet-test step with --filter \"Category!=Desktop\": the Desktop tests must stay out of the gate");
        }

        return problems;
    }

    // Ticket 5.2 (AD-33): the gate is skipped only for a green run of ci.yml that the step `ci` found. The step has no condition of its own and stands right
    // before the gate, so nothing can set its output later; `actions: read` lets it list the runs, and no other permission is added.
    private static List<string> GreenRunProblems(string workflowText)
    {
        var problems = new List<string>();
        var steps = StepsOf(workflowText);

        var permissions = (Child(Parse(workflowText), "permissions") as YamlMappingNode)?.Children
            .Select(pair => $"{ScalarOf(pair.Key)}: {ScalarOf(pair.Value)}")
            .Order(StringComparer.Ordinal)
            .ToArray() ?? [];
        if (!permissions.SequenceEqual(["actions: read", "contents: write"]))
        {
            problems.Add($"the permissions must be exactly `actions: read` and `contents: write`, found [{string.Join(", ", permissions)}]");
        }

        var gates = steps.Where(step => RunOf(step).Contains("run-gates.ps1", StringComparison.Ordinal)).ToArray();
        if (gates.Length != 1 || ScalarOf(Child(gates[0], "if")) != GateCondition)
        {
            problems.Add($"the gate step must have `if: {GateCondition}` and no other condition: the gate is skipped only for a green run");
        }

        var lookups = steps.Where(step => ScalarOf(Child(step, "id")) == "ci").ToArray();
        if (lookups.Length != 1)
        {
            problems.Add($"exactly one step must have the id `ci` (the search for a green run of ci.yml), found {lookups.Length}");
            return problems;
        }

        var lookup = lookups[0];
        var keys = Keys(lookup).Order(StringComparer.Ordinal).ToArray();
        if (!keys.SequenceEqual(["env", "id", "name", "run"]))
        {
            problems.Add($"the step `ci` has the keys [{string.Join(", ", keys)}], expected exactly name, id, env and run");
        }

        var env = (Child(lookup, "env") as YamlMappingNode)?.Children.Select(pair => $"{ScalarOf(pair.Key)}: {ScalarOf(pair.Value)}").ToArray() ?? [];
        if (!env.SequenceEqual(["GH_TOKEN: ${{ github.token }}"]))
        {
            problems.Add("the env of the step `ci` must be exactly `GH_TOKEN: ${{ github.token }}`");
        }

        var lines = RunOf(lookup).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0);
        if (!lines.SequenceEqual(["./tools/find-green-ci-run.ps1", ExitCodeLine]))
        {
            problems.Add($"the run of the step `ci` must be exactly `./tools/find-green-ci-run.ps1` and `{ExitCodeLine}`");
        }

        if (gates.Length != 1 || Array.IndexOf(steps, lookup) != Array.IndexOf(steps, gates[0]) - 1)
        {
            problems.Add("the step `ci` must be the step right before the gate");
        }

        return problems;
    }

    private static List<string> OrderProblems(string workflowText)
    {
        var problems = new List<string>();
        var steps = StepsOf(workflowText);

        int Find(Func<YamlMappingNode, bool> match) => Array.FindIndex(steps, step => match(step));
        bool IsAction(YamlMappingNode step, string action) => ScalarOf(Child(step, "uses")).StartsWith(action + "@", StringComparison.Ordinal);
        bool Runs(YamlMappingNode step, string text) => RunOf(step).Contains(text, StringComparison.Ordinal);

        var checkout = Find(step => IsAction(step, "actions/checkout"));
        var version = Find(step => ScalarOf(Child(step, "id")) == "version");
        var origin = Find(step => Runs(step, "merge-base --is-ancestor"));
        var dotnet = Find(step => IsAction(step, "actions/setup-dotnet"));
        var node = Find(step => IsAction(step, "actions/setup-node"));
        var gate = Find(step => Runs(step, "run-gates.ps1"));
        var package = Find(step => Runs(step, "tools/package.ps1"));
        var check = Find(step => Runs(step, "tools/check-release-package.ps1"));
        var publishes = Enumerable.Range(0, steps.Length).Where(i => Runs(steps[i], "publish-release.ps1")).ToArray();

        problems.AddRange(AllowListProblems(workflowText));

        if (new[] { checkout, version, origin, dotnet, node, gate, package, check }.Any(i => i < 0) || publishes.Length != 1)
        {
            problems.Add("the steps must hold checkout, the version, the tag branch check, setup .NET, setup Node, the gate, the package, its check and one publish");
            return problems;
        }

        var publish = publishes[0];
        if (!(checkout < version && version < dotnet && dotnet < node))
        {
            problems.Add("wrong order: expected checkout, the version, setup .NET and setup Node first");
        }

        // A tag on a foreign branch must not use the minutes of the runner: the check stands before the setup and the gate.
        // Right after it: a step between the two (a fetch, for example) could change the refs that the check reads.
        if (origin != version + 1 || origin > dotnet)
        {
            problems.Add("the tag branch check must come right after the version, before setup .NET");
        }

        // Setup .NET and Node stand before the gate: its dotnet-test step builds the App, and the BuildWeb target of the App calls npm.
        if (gate < dotnet)
        {
            problems.Add("setup .NET must come before the gate");
        }

        if (gate < node)
        {
            problems.Add("setup Node must come before the gate");
        }

        if (gate > package)
        {
            problems.Add("the gate must come before the package");
        }

        // Backlog-37 (DW-416): the upload of the gate logs is right after the gate, before the package: a failed or cancelled gate still leaves its logs.
        var upload = Find(step => IsAction(step, "actions/upload-artifact"));
        if (upload != gate + 1)
        {
            problems.Add("the upload of the gate logs must come right after the gate");
        }

        if (package > check)
        {
            problems.Add("the package must come before its check");
        }

        if (check > publish)
        {
            problems.Add("the check must come before the publish");
        }

        if (publish != steps.Length - 1)
        {
            problems.Add("the publish must be the last step");
        }

        // The self-test of the check runs first in the same step, so a loosened validator cannot pass a bad .sha256 unseen.
        var checkRun = RunOf(steps[check]);
        var selfTest = checkRun.IndexOf("check-release-package.ps1 -SelfTest", StringComparison.Ordinal);
        if (selfTest < 0 || selfTest > checkRun.IndexOf("-Zip", StringComparison.Ordinal))
        {
            problems.Add("the check step must run check-release-package.ps1 -SelfTest before the real check with -Zip");
        }

        // Ticket 6.13 (AD-21): a live check refuses outside tools/live-run.ps1, and a tag build is not under it. The tag is pushed by the user (AGENTS.md), so
        // the real check is a person's run and passes -Manual, on the same line as -Zip.
        var zipAt = checkRun.IndexOf("-Zip", StringComparison.Ordinal);
        if (zipAt >= 0)
        {
            var lineEnd = checkRun.IndexOfAny(new[] { '\r', '\n' }, zipAt);
            var zipLine = lineEnd < 0 ? checkRun[zipAt..] : checkRun[zipAt..lineEnd];
            if (!zipLine.Contains("-Manual", StringComparison.Ordinal))
            {
                problems.Add("the real check with -Zip must pass -Manual (AD-21: CI is not under tools/live-run.ps1)");
            }
        }

        return problems;
    }

    // Ticket 4.24 (retro D14): release.yml runs the same gate as ci.yml, so it shows the Edge version before the gate as ci.yml does. The step is
    // the step of ci.yml (the rules of its text are in CiWorkflowTests), after setup Node and before the gate, with the keys name and run only.
    private static List<string> EdgeProblems(string workflowText, string ciText)
    {
        var problems = new List<string>();
        var steps = StepsOf(workflowText);

        var edges = steps.Where(step => RunOf(step).Contains("msedge.exe", StringComparison.Ordinal)).ToArray();
        if (edges.Length != 1)
        {
            problems.Add($"exactly one step must read msedge.exe (the Edge version step), found {edges.Length}");
            return problems;
        }

        var edge = edges[0];
        var ciEdges = StepsOf(ciText).Where(step => RunOf(step).Contains("msedge.exe", StringComparison.Ordinal)).ToArray();
        if (ciEdges.Length != 1)
        {
            problems.Add($"ci.yml must hold exactly one step that reads msedge.exe: it is the model of the Edge step, found {ciEdges.Length}");
        }
        else if (RunOf(edge) != RunOf(ciEdges[0]))
        {
            problems.Add("the run of the Edge step differs from the Edge step of ci.yml");
        }

        var index = Array.IndexOf(steps, edge);
        var node = Array.FindIndex(steps, step => ScalarOf(Child(step, "uses")).StartsWith("actions/setup-node@", StringComparison.Ordinal));
        var gate = Array.FindIndex(steps, step => RunOf(step).Contains("run-gates.ps1", StringComparison.Ordinal));
        if (node < 0 || gate < 0 || !(node < index && index < gate))
        {
            problems.Add("the Edge step must come after setup Node and before the gate");
        }

        // A key such as `if` or `continue-on-error` could skip the step or let it fail unseen.
        foreach (var key in Keys(edge).Where(k => !AllowedGateStepKeys.Contains(k)))
        {
            problems.Add($"the Edge step has the key '{key}'; it may have only {string.Join(" and ", AllowedGateStepKeys)}");
        }

        return problems;
    }

    // Ticket backlog-33: a tag on a commit that no origin/master or origin/release/* branch holds stops the workflow before the gate.
    private static List<string> OriginProblems(string workflowText)
    {
        var problems = new List<string>();
        var steps = StepsOf(workflowText);

        var checks = steps.Where(step => RunOf(step).Contains("merge-base --is-ancestor", StringComparison.Ordinal)).ToArray();
        if (checks.Length != 1)
        {
            problems.Add($"exactly one step must run `git merge-base --is-ancestor` (the tag branch check), found {checks.Length}");
        }
        else
        {
            var check = checks[0];
            var run = RunOf(check);
            foreach (var text in new[] { "refs/remotes/origin/master", "refs/remotes/origin/release/" }.Where(text => !run.Contains(text, StringComparison.Ordinal)))
            {
                problems.Add($"the tag branch check does not read '{text}': a tag on master or on a release branch must pass");
            }

            if (!run.Split('\n').Any(line => line.Trim() == "exit 1"))
            {
                problems.Add("the tag branch check has no line `exit 1`: a tag on another branch must stop the workflow");
            }

            // A key such as `if` or `continue-on-error` could skip the check or let it fail unseen.
            foreach (var key in Keys(check).Where(k => !AllowedGateStepKeys.Contains(k)))
            {
                problems.Add($"the tag branch check has the key '{key}'; it may have only {string.Join(" and ", AllowedGateStepKeys)}");
            }
        }

        // The check reads the branches of origin from the checkout, so a shallow checkout would fail it (or pass it wrongly).
        var checkout = steps.FirstOrDefault(step => ScalarOf(Child(step, "uses")).StartsWith("actions/checkout@", StringComparison.Ordinal));
        var depth = ScalarOf(Child(Child(checkout, "with") as YamlMappingNode, "fetch-depth"));
        if (depth != "0")
        {
            problems.Add("the checkout needs `with: fetch-depth: 0`: the tag branch check reads the full history and the branches of origin");
        }

        return problems;
    }

    // Ticket 5.1 (AD-20): a step or a key outside the allow-list could publish, leak or skip something unseen.
    private static List<string> AllowListProblems(string workflowText)
    {
        var problems = new List<string>();
        var root = Parse(workflowText);
        foreach (var key in (root is null ? [] : Keys(root)).Where(k => !AllowedWorkflowKeys.Contains(k)))
        {
            problems.Add($"the workflow has the key '{key}'");
        }

        foreach (var key in ((Child(root, "jobs") as YamlMappingNode)?.Children.Values.OfType<YamlMappingNode>().SelectMany(Keys) ?? []).Where(k => !AllowedJobKeys.Contains(k)))
        {
            problems.Add($"the job has the key '{key}'");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var step in StepsOf(workflowText))
        {
            var name = ScalarOf(Child(step, "name"));
            if (!AllowedSteps.TryGetValue(name, out var allowed) || !seen.Add(name))
            {
                problems.Add($"the step '{name}' is not in the list of the steps of release.yml, or is there twice");
                continue;
            }

            foreach (var key in Keys(step).Where(k => !allowed.Contains(k)))
            {
                problems.Add($"the step '{name}' has the key '{key}'");
            }
        }

        return problems;
    }

    // Ticket 5.1 (AD-33): the publish step calls the script and nothing else; the secret and the variable stay in its env.
    private static List<string> PublishProblems(string workflowText)
    {
        var problems = new List<string>();
        var root = Parse(workflowText);
        var steps = StepsOf(workflowText);
        var publishes = steps.Where(step => RunOf(step).Contains("publish-release.ps1", StringComparison.Ordinal)).ToArray();
        if (root is null || publishes.Length != 1)
        {
            problems.Add($"exactly one step must run tools/publish-release.ps1, found {publishes.Length}");
            return problems;
        }

        var publish = publishes[0];
        var lines = RunOf(publish).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0);
        if (!lines.SequenceEqual([PublishCall, ExitCodeLine]))
        {
            problems.Add($"the run of the publish step must be exactly `{PublishCall}` and `{ExitCodeLine}`");
        }

        foreach (var key in Keys(publish).Where(k => k is not ("name" or "env" or "run")))
        {
            problems.Add($"the publish step has the key '{key}'; it may have only name, env and run");
        }

        var env = (Child(publish, "env") as YamlMappingNode)?.Children.Select(pair => (Name: ScalarOf(pair.Key), Value: ScalarOf(pair.Value))) ?? [];
        if (!env.OrderBy(e => e.Name, StringComparer.Ordinal).SequenceEqual(PublishEnv))
        {
            problems.Add($"the env of the publish step must be exactly {string.Join(", ", PublishEnv.Select(e => $"{e.Name}: {e.Value}"))}");
        }

        // The env of the publish step holds one secret and one variable (checked above), so the whole file reads exactly these two.
        var reads = Scalars(root).Sum(value => Regex.Matches(value, @"\b(secrets|vars)\b\s*[.\[)]", RegexOptions.IgnoreCase).Count);
        if (reads != 2)
        {
            problems.Add($"only the env of the publish step may read `secrets` or `vars`: expected 2 reads in the file, found {reads}");
        }

        if (Child(root, "env") is not null)
        {
            problems.Add("the file has an `env` at the level of the workflow");
        }

        var jobs = (Child(root, "jobs") as YamlMappingNode)?.Children.Values.OfType<YamlMappingNode>() ?? [];
        if (jobs.Any(job => Child(job, "env") is not null))
        {
            problems.Add("the file has an `env` at the level of the job");
        }

        foreach (var step in steps.Where(step => !ReferenceEquals(step, publish)))
        {
            if (Regex.IsMatch(RunOf(step), @"(?<![\w.-])gh(\.exe)?(?![\w.-])", RegexOptions.IgnoreCase))
            {
                problems.Add($"the step '{ScalarOf(Child(step, "name"))}' calls `gh`: only tools/publish-release.ps1 publishes");
            }
        }

        return problems;
    }

    private static IEnumerable<string> Scalars(YamlNode node) => node switch
    {
        YamlScalarNode scalar => [scalar.Value ?? string.Empty],
        YamlSequenceNode sequence => sequence.Children.SelectMany(Scalars),
        YamlMappingNode map => map.Children.SelectMany(pair => Scalars(pair.Key).Concat(Scalars(pair.Value))),
        _ => [],
    };

    [Fact]
    public void No_script_holds_an_expression()
    {
        foreach (var step in Steps())
        {
            Assert.DoesNotContain("${{", Run(step), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_version_gate_accepts_semver_tags_and_rejects_the_rest()
    {
        var run = Run(Steps().Single(step => Scalar(Get(step, "id", required: false)) == "version"));
        var pattern = Regex.Match(run, @"-cnotmatch '(?<re>[^']+)'").Groups["re"].Value;

        Assert.NotEmpty(pattern);
        var gate = new Regex(pattern, RegexOptions.CultureInvariant);
        Assert.Matches(gate, "v1.2.3");
        Assert.Matches(gate, "v0.0.0-test.1");
        Assert.Equal("1.2.3-rc.1", gate.Match("v1.2.3-rc.1").Groups[1].Value);
        Assert.DoesNotMatch(gate, "vfoo");
        Assert.DoesNotMatch(gate, "v1.2");
        Assert.DoesNotMatch(gate, "1.2.3");
        Assert.DoesNotMatch(gate, "V1.2.3");
        Assert.DoesNotMatch(gate, "v1.2.3+sha");
    }

    [Fact]
    public void There_is_one_packaging_script_and_the_workflow_calls_it()
    {
        var tools = Path.Combine(FindRepoRoot(), "tools");

        Assert.False(File.Exists(Path.Combine(tools, "package-release.ps1")), "a second packaging script would drift from tools/package.ps1");
        Assert.True(File.Exists(Path.Combine(tools, "package.ps1")));
        Assert.True(File.Exists(Path.Combine(tools, "check-release-package.ps1")));
        Assert.Contains(Steps().Select(Run), run => run.Contains("./tools/package.ps1", StringComparison.Ordinal));
    }

    /// <summary>
    /// Ticket 5.1: the publish script overwrites nothing (no upload to a release, no delete), takes no generated description and changes no
    /// setting or visibility of a repository (INV-9). <see cref="PublishReleaseScriptTests"/> checks the calls of each run path.
    /// </summary>
    [Fact]
    public void The_publish_script_has_no_call_that_overwrites_deletes_or_changes_a_repository()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "tools", "publish-release.ps1"));

        foreach (var text in new[] { "--clobber", "'upload'", "'delete'", "'DELETE'", "--generate-notes", "--visibility", "'repo'" })
        {
            Assert.DoesNotContain(text, script, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Matrix rows "wrong exe version", "no bundle" and "sha256 format": package.ps1 needs a real publish, so a test cannot run it;
    /// the check tools/check-release-package.ps1 and the E2E stage run it. This guard keeps the assertions in the script.
    /// </summary>
    [Fact]
    public void The_packaging_script_asserts_the_exe_version_the_bundle_and_writes_the_sum_last()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "tools", "package.ps1"));

        Assert.Contains("$productVersion -cne $Version", script, StringComparison.Ordinal);
        Assert.Contains(@"page\runtime.js", script, StringComparison.Ordinal);
        Assert.Contains(@"page\website.js", script, StringComparison.Ordinal);
        Assert.Contains("System.Text.UTF8Encoding($false)", script, StringComparison.Ordinal);
        Assert.Contains("Get-FileHash", script, StringComparison.Ordinal);
        Assert.Contains("$shaPath.partial", script, StringComparison.Ordinal);

        // Entry names are cut at the length of $prefix, so the paths must come from the same string (8.3 short TEMP path, found by the check of 11.10).
        Assert.Contains("[System.IO.Directory]::EnumerateFiles($publishDir", script, StringComparison.Ordinal);
        Assert.DoesNotContain("Get-ChildItem -LiteralPath $publishDir", script, StringComparison.Ordinal);

        // Ticket 5.1 (AD-33): the debug symbols and the source maps leave the publish folder before the zip is made.
        var removal = script.IndexOf(@"-match '\.(pdb|map)\z') { [System.IO.File]::Delete($path) }", StringComparison.Ordinal);
        Assert.True(removal >= 0 && removal < script.IndexOf("ZipFile]::Open(", StringComparison.Ordinal), "package.ps1 must delete .pdb and .map before it makes the zip");

        // The zip is renamed first and the sum last, and each Stop-Package comes before the zip is made.
        var stopVersion = script.IndexOf("$productVersion -cne $Version", StringComparison.Ordinal);
        var zip = script.IndexOf("ZipFile]::Open(", StringComparison.Ordinal);
        var renameSha = script.IndexOf("Move-Item -LiteralPath $partialSha", StringComparison.Ordinal);
        Assert.True(stopVersion >= 0 && stopVersion < zip, "the version assertion must come before the zip is made");
        Assert.True(renameSha > zip, "the .sha256 must be renamed after the zip is written");
    }

    /// <summary>
    /// Ticket 11.22 (RM1 of the retro of epic-deploy-resilience): <c>dotnet publish src/MediaStation.App</c> restores only the App and Core,
    /// but the BuildWeb target builds every project of its MSBuild tasks (Core.Tests). A checkout without a current restore of that project
    /// fails the package with NETSDK1004 or CS0246. package.ps1 must restore each such project, check the exit code and only then publish.
    /// </summary>
    [Fact]
    public void The_packaging_script_restores_every_project_that_the_BuildWeb_target_builds_before_it_publishes()
    {
        var root = FindRepoRoot();
        var csproj = XDocument.Load(Path.Combine(root, "src", "MediaStation.App", "MediaStation.App.csproj"));
        var script = File.ReadAllText(Path.Combine(root, "tools", "package.ps1"));

        var properties = csproj.Descendants("PropertyGroup").Elements()
            .Where(e => !e.HasElements)
            .GroupBy(e => e.Name.LocalName)
            .ToDictionary(g => g.Key, g => g.Last().Value.Trim(), StringComparer.Ordinal);
        // The only property that holds a function call: the repo root, so a path built on it is relative to the repo.
        properties["MediaStationRepoRoot"] = string.Empty;

        var buildWeb = csproj.Descendants("Target").Single(t => (string?)t.Attribute("Name") == "BuildWeb");
        var projects = buildWeb.Descendants("MSBuild")
            .Select(m => Expand((string?)m.Attribute("Projects") ?? string.Empty, properties))
            .ToArray();

        // P2 of the retro: a guard that found nothing to check must fail, not pass.
        Assert.NotEmpty(projects);

        // Calls count only at the start of a line: a call in a comment (`# & dotnet restore ...`) is not a call.
        var publishCall = Regex.Match(script, @"^[ \t]*& dotnet publish\b", RegexOptions.Multiline);
        Assert.True(publishCall.Success, "package.ps1 has no `& dotnet publish`");

        foreach (var project in projects)
        {
            Assert.False(project.Contains("$(", StringComparison.Ordinal), $"the MSBuild project '{project}' has a property that the test cannot expand");

            // package.ps1 builds the path from $repoRoot and the repo-relative path with '\'.
            var relative = project.Replace('/', '\\');
            var restoreVariable = Regex.Match(
                script, @"^[ \t]*\$(?<name>\w+)\s*=\s*Join-Path \$repoRoot '" + Regex.Escape(relative) + "'", RegexOptions.Multiline);
            Assert.True(restoreVariable.Success, $"package.ps1 does not hold the project '{relative}' in a variable built from $repoRoot");

            // The restore of this project (the whole variable name) and, on the very next line, the check of its exit code with Stop-Package,
            // so that a check after another project's restore does not stand in for this one.
            var name = Regex.Escape(restoreVariable.Groups["name"].Value);
            var restore = Regex.Match(
                script,
                @"^[ \t]*& dotnet restore \$" + name + @"\b[^\r\n]*\r?\n[ \t]*if \(\$LASTEXITCODE -ne 0\) \{ Stop-Package",
                RegexOptions.Multiline);
            Assert.True(restore.Success, $"package.ps1 must restore '{relative}' and stop with Stop-Package, on the next line, when the restore fails");
            Assert.True(restore.Index < publishCall.Index, $"package.ps1 must restore '{relative}' before `dotnet publish`");
        }
    }

    private static string Expand(string value, IReadOnlyDictionary<string, string> properties)
    {
        // Properties refer to each other (MediaStationCoreTestsProject uses MediaStationRepoRoot), so expand until nothing changes.
        for (var i = 0; i < 10; i++)
        {
            var next = Regex.Replace(value, @"\$\((\w+)\)", m => properties.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);
            if (next == value)
            {
                break;
            }

            value = next;
        }

        return value;
    }

    private static YamlMappingNode[] Steps()
    {
        var jobs = (YamlMappingNode)Get(LoadWorkflow(), "jobs");
        var job = (YamlMappingNode)jobs.Children.Values.Single();
        var steps = Assert.IsType<YamlSequenceNode>(Get(job, "steps"));
        return steps.Children.Cast<YamlMappingNode>().ToArray();
    }

    private static string Run(YamlMappingNode step) => Scalar(Get(step, "run", required: false));

    private static void AssertClean(string rule)
    {
        var problems = Rules[rule](WorkflowText(), GateScriptText());
        Assert.True(problems.Count == 0, $"rule {rule}: {string.Join(" | ", problems)}");
    }

    private static string Replace(string text, string anchor, string replacement)
    {
        Assert.True(text.Contains(anchor, StringComparison.Ordinal), $"the anchor '{anchor}' is not in the text");
        return text.Replace(anchor, replacement, StringComparison.Ordinal);
    }

    // The rules read text that may be no workflow at all, so these helpers give an empty result in place of an exception.
    internal static YamlMappingNode[] StepsOf(string text)
    {
        var jobs = Child(Parse(text), "jobs") as YamlMappingNode;
        var job = jobs?.Children.Values.OfType<YamlMappingNode>().FirstOrDefault();
        return Child(job, "steps") is YamlSequenceNode steps ? steps.Children.OfType<YamlMappingNode>().ToArray() : [];
    }

    private static YamlMappingNode? Parse(string text)
    {
        using var reader = new StringReader(text);
        var stream = new YamlStream();
        try
        {
            stream.Load(reader);
        }
        catch (YamlDotNet.Core.YamlException)
        {
            return null;
        }

        return stream.Documents.Count == 1 ? stream.Documents[0].RootNode as YamlMappingNode : null;
    }

    private static YamlNode? Child(YamlMappingNode? map, string key) =>
        map is not null && map.Children.TryGetValue(new YamlScalarNode(key), out var node) ? node : null;

    private static string ScalarOf(YamlNode? node) => (node as YamlScalarNode)?.Value ?? string.Empty;

    internal static string RunOf(YamlMappingNode step) => ScalarOf(Child(step, "run"));

    private static YamlMappingNode LoadWorkflow()
    {
        using var reader = new StreamReader(WorkflowPath());
        var stream = new YamlStream();
        stream.Load(reader);
        return Assert.IsType<YamlMappingNode>(stream.Documents.Single().RootNode);
    }

    // The checkout may hold CRLF line ends; the anchors of the broken copies hold LF.
    internal static string WorkflowText() => File.ReadAllText(WorkflowPath()).Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string CiWorkflowText()
    {
        var path = Path.Combine(FindRepoRoot(), ".github", "workflows", "ci.yml");
        Assert.True(File.Exists(path), $"no {path}");
        return File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private static string GateScriptText()
    {
        var path = Path.Combine(FindRepoRoot(), "tools", "run-gates.ps1");
        Assert.True(File.Exists(path), $"no {path}");
        return File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private static string WorkflowPath()
    {
        var path = Path.Combine(FindRepoRoot(), ".github", "workflows", "release.yml");
        Assert.True(File.Exists(path), $"no {path}");
        return path;
    }

    private static YamlNode Get(YamlMappingNode map, string key, bool required = true)
    {
        if (map.Children.TryGetValue(new YamlScalarNode(key), out var node))
        {
            return node;
        }

        return required ? throw new Xunit.Sdk.XunitException($"no key '{key}'") : new YamlScalarNode(string.Empty);
    }

    private static string[] Keys(YamlMappingNode map) => map.Children.Keys.Select(Scalar).ToArray();

    private static string Scalar(YamlNode node) => ((YamlScalarNode)node).Value ?? string.Empty;

    internal static string FindRepoRoot()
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
