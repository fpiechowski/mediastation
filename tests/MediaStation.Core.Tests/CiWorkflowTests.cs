using YamlDotNet.RepresentationModel;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.8 (AD-20, ADR-B of AD-18): the shape of <c>.github/workflows/ci.yml</c>, the workflow that runs the gate
/// (<c>tools/run-gates.ps1</c>) on every push and pull request. The workflow cannot run in a test, so these tests parse the file.
/// Each rule is a function on the workflow text that returns a list of problems. The same function checks the real file
/// (zero problems) and a broken copy in memory (at least one problem), so a rule that checks nothing fails the matrix tests.
/// </summary>
public class CiWorkflowTests
{
    private const string GateCall = "./tools/run-gates.ps1 -Ref ci";

    private static readonly string[] AllowedActions = ["actions/checkout", "actions/setup-dotnet", "actions/setup-node", "actions/upload-artifact"];

    // Text that must never appear anywhere in the file, comments included: the gate has no timer, no secret,
    // no manual trigger, no queue and no own runner (AD-20). Backlog-37: the one artifact, the gate logs, is allowed (the rule Artifact).
    private static readonly string[] ForbiddenText =
        ["schedule", "secrets.", "secrets[", "github.token", "workflow_dispatch", "concurrency", "self-hosted"];

    private static readonly string[] AllowedWorkflowKeys = ["name", "on", "permissions", "jobs"];

    private static readonly string[] AllowedJobKeys = ["name", "runs-on", "timeout-minutes", "defaults", "steps"];

    // A step has no `if`, no `continue-on-error`, no `env` and no `working-directory`: they could skip the gate or let it fail unseen.
    private static readonly string[] AllowedStepKeys = ["name", "uses", "with", "run", "shell"];

    // Backlog-37 (AD-20, DW-416): the one step that has an `if` is the upload of the gate logs, and its condition is this text. The folder is the default -LogDir of the gate on a runner.
    private const string ArtifactAction = "actions/upload-artifact";
    private const string ArtifactCondition = "failure() || cancelled()";
    private static readonly string[] ArtifactStepKeys = ["if", "name", "uses", "with"];
    private static readonly string[] ArtifactWithKeys = ["if-no-files-found", "name", "path", "retention-days"];

    private static readonly Dictionary<string, Func<string, List<string>>> Rules = new(StringComparer.Ordinal)
    {
        ["Triggers"] = TriggerProblems,
        ["Job"] = JobProblems,
        ["Permissions"] = PermissionProblems,
        ["ForbiddenText"] = ForbiddenTextProblems,
        ["Actions"] = text => ActionProblems(text, ReleaseText()),
        ["Artifact"] = text => ArtifactProblems(text, "ci"),
        ["Steps"] = StepProblems,
        ["Edge"] = EdgeProblems,
        ["Expressions"] = ExpressionProblems,
    };

    // The only `with` inputs each action may have. Checkout has none: no other ref, path or repository.
    private static readonly Dictionary<string, string[]> AllowedWithKeys = new(StringComparer.Ordinal)
    {
        ["actions/checkout"] = [],
        ["actions/setup-dotnet"] = ["global-json-file"],
        ["actions/setup-node"] = ["cache", "cache-dependency-path", "node-version"],
        [ArtifactAction] = ArtifactWithKeys,
    };

    // ---- The real file: each rule has zero problems. ----

    [Fact]
    public void The_triggers_are_a_push_of_every_branch_and_a_pull_request_and_nothing_else() => AssertClean("Triggers");

    [Fact]
    public void One_job_runs_on_windows_latest_with_pwsh_and_a_timeout() => AssertClean("Job");

    [Fact]
    public void Only_the_contents_permission_is_granted_and_it_is_read() => AssertClean("Permissions");

    [Fact]
    public void The_file_has_no_schedule_and_no_secret() => AssertClean("ForbiddenText");

    [Fact]
    public void The_gate_logs_are_uploaded_by_one_step_after_the_gate_when_the_job_fails_or_is_cancelled() => AssertClean("Artifact");

    [Fact]
    public void Only_the_four_first_party_actions_are_used_in_the_versions_of_release_yml() => AssertClean("Actions");

    [Fact]
    public void The_steps_run_checkout_dotnet_node_edge_the_gate_and_the_upload_of_its_logs() => AssertClean("Steps");

    [Fact]
    public void The_edge_step_reads_the_version_of_msedge_and_fails_when_it_is_missing() => AssertClean("Edge");

    [Fact]
    public void The_file_holds_no_expression_except_the_two_of_the_upload_step() => AssertClean("Expressions");

    [Fact]
    public void The_rule_set_is_the_one_that_the_matrix_uses()
    {
        // A rule that is not in Rules is not checked by the facts above; keep the names in one place.
        Assert.Equal(
            ["Actions", "Artifact", "Edge", "Expressions", "ForbiddenText", "Job", "Permissions", "Steps", "Triggers"],
            Rules.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("a: [")]
    [InlineData("a: 1\n---\nb: 2\n")]
    [InlineData("jobs: 3\n")]
    [InlineData("jobs:\n  gate: 3\n")]
    public void A_strange_file_gives_problems_and_no_exception(string text)
    {
        foreach (var rule in Rules.Keys)
        {
            var problems = Rules[rule](text);
            if (rule is "Triggers" or "Job" or "Permissions" or "Steps" or "Edge" or "Artifact")
            {
                Assert.True(problems.Count > 0, $"rule {rule} found no problem in '{text}'");
            }
        }
    }

    // ---- Broken copies: each row of the I/O matrix of the ticket, and one row for each rule the matrix does not reach. ----

    [Theory]
    [InlineData("secret")]
    [InlineData("schedule")]
    [InlineData("foreign-action")]
    [InlineData("other-action-version")]
    [InlineData("tags-in-push")]
    [InlineData("write-permission")]
    [InlineData("artifact")]
    [InlineData("other-runner")]
    [InlineData("no-gate")]
    [InlineData("edge-without-exit")]
    [InlineData("expression-in-run")]
    [InlineData("no-timeout")]
    [InlineData("gate-before-node")]
    [InlineData("secret-uppercase")]
    [InlineData("pull-request-filter")]
    [InlineData("dotnet-no-global-json")]
    [InlineData("node-wrong-cache")]
    [InlineData("edge-start")]
    [InlineData("edge-order")]
    [InlineData("gate-extra-switch")]
    [InlineData("gate-no-exit-code")]
    [InlineData("gate-continue-on-error")]
    [InlineData("edge-if")]
    [InlineData("extra-permission")]
    [InlineData("step-after-gate")]
    [InlineData("extra-step")]
    [InlineData("duplicate-node")]
    [InlineData("checkout-with")]
    [InlineData("expression-in-with")]
    [InlineData("dotnet-extra-input")]
    [InlineData("defaults-working-directory")]
    [InlineData("edge-invoke-item")]
    [InlineData("edge-exit-in-string")]
    [InlineData("edge-stale-comment")]
    [InlineData("artifact-always")]
    [InlineData("artifact-failure-only")]
    [InlineData("artifact-other-path")]
    [InlineData("artifact-retention-30")]
    [InlineData("artifact-warn")]
    [InlineData("artifact-before-gate")]
    [InlineData("artifact-missing")]
    [InlineData("artifact-extra-key")]
    [InlineData("artifact-expression-in-run")]
    public void A_broken_copy_is_reported_by_the_rule_for_it(string row)
    {
        var original = WorkflowText();
        var broken = Break(row, original);

        // A change that changed nothing would pass every rule: the copy must differ from the file.
        Assert.NotEqual(original, broken);

        foreach (var (rule, expected) in Expect(row))
        {
            var problems = Rules[rule](broken);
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

    private static string Break(string row, string text) => row switch
    {
        "secret" => Replace(text, "\npermissions:", "\nenv:\n  TOKEN: ${{ secrets.X }}\n\npermissions:"),
        "schedule" => Replace(text, "\non:\n", "\non:\n  schedule:\n    - cron: '0 3 * * *'\n"),
        "foreign-action" => Replace(text, "actions/setup-node@", "someone/setup-node@"),
        "other-action-version" => Replace(text, "actions/checkout@" + ReleaseActionVersion("actions/checkout"), "actions/checkout@v0"),
        "tags-in-push" => Replace(text, "    branches: ['**']", "    branches: ['**']\n    tags: ['v*']"),
        "write-permission" => Replace(text, "contents: read", "contents: write"),
        "artifact" => text.TrimEnd() + "\n\n      - uses: actions/upload-artifact@v4\n",
        "artifact-always" => Replace(text, "if: failure() || cancelled()", "if: always()"),
        "artifact-failure-only" => Replace(text, "if: failure() || cancelled()", "if: failure()"),
        "artifact-other-path" => Replace(text, "mediastation-gate/ci", "mediastation-gate/other"),
        "artifact-retention-30" => Replace(text, "retention-days: 7", "retention-days: 30"),
        "artifact-warn" => Replace(text, "if-no-files-found: error", "if-no-files-found: warn"),
        "artifact-before-gate" => MoveArtifactBeforeGate(text),
        "artifact-missing" => text[..IndexOfAnchor(text, "      - name: Upload the gate logs")].TrimEnd() + "\n",
        "artifact-extra-key" => Replace(text, "        if: failure() || cancelled()\n", "        if: failure() || cancelled()\n        continue-on-error: true\n"),
        "artifact-expression-in-run" => Replace(text, "Write-Host \"Edge version:", "Write-Host \"${{ runner.temp }} Edge version:"),
        "other-runner" => Replace(text, "windows-latest", "ubuntu-latest"),
        "no-gate" => text[..IndexOfAnchor(text, "      - name: Run the gate")].TrimEnd() + "\n",
        "edge-without-exit" => Replace(text, "exit 1", "exit 0"),
        "expression-in-run" => Replace(text, "Write-Host \"Edge version:", "Write-Host \"${{ github.sha }} Edge version:"),
        "no-timeout" => Replace(text, "    timeout-minutes: 90\n", string.Empty),
        "gate-before-node" => MoveGateBeforeNode(text),
        "secret-uppercase" => Replace(text, "\npermissions:", "\nenv:\n  TOKEN: ${{ SECRETS.X }}\n\npermissions:"),
        "pull-request-filter" => Replace(text, "  pull_request:\n", "  pull_request:\n    branches: [main]\n"),
        "dotnet-no-global-json" => Replace(text, "global-json-file: global.json", "dotnet-version: 10.0.x"),
        "node-wrong-cache" => Replace(text, "cache: npm", "cache: yarn"),
        "edge-start" => Replace(text, "          Write-Host \"Edge version:", "          Start-Process $edge --headless\n          Write-Host \"Edge version:"),
        "edge-order" => Replace(text, "@(${env:ProgramFiles(x86)}, $env:ProgramFiles)", "@($env:ProgramFiles, ${env:ProgramFiles(x86)})"),
        "gate-extra-switch" => Replace(text, "run-gates.ps1 -Ref ci", "run-gates.ps1 -Ref ci -SelfTest"),
        "gate-no-exit-code" => Replace(text, "          if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }\n", string.Empty),
        "gate-continue-on-error" => Replace(text, "      - name: Run the gate\n", "      - name: Run the gate\n        continue-on-error: true\n"),
        "edge-if" => Replace(text, "      - name: Show the Edge version\n", "      - name: Show the Edge version\n        if: false\n"),
        "extra-permission" => Replace(text, "  contents: read\n", "  contents: read\n  actions: write\n"),
        "step-after-gate" => text.TrimEnd() + "\n\n      - name: After the gate\n        run: Write-Host done\n",
        "extra-step" => Replace(text, "      - name: Run the gate\n", "      - name: Change the path\n        run: Add-Content $env:GITHUB_PATH 'C:\\other'\n\n      - name: Run the gate\n"),
        "duplicate-node" => Replace(
            text,
            "      - name: Show the Edge version\n",
            $"      - name: Set up Node again\n        uses: actions/setup-node@{ReleaseActionVersion("actions/setup-node")}\n        with:\n          node-version: '22'\n\n      - name: Show the Edge version\n"),
        "checkout-with" => Replace(text, CheckoutLine(), CheckoutLine() + "        with:\n          ref: master\n"),
        "expression-in-with" => Replace(text, CheckoutLine(), CheckoutLine() + "        with:\n          ref: ${{ github.head_ref }}\n"),
        "dotnet-extra-input" => Replace(text, "          global-json-file: global.json\n", "          global-json-file: global.json\n          dotnet-version: 9.0.x\n"),
        "defaults-working-directory" => Replace(text, "        shell: pwsh\n", "        shell: pwsh\n        working-directory: web\n"),
        "edge-invoke-item" => Replace(text, "          Write-Host \"Edge version:", "          Invoke-Item $edge\n          Write-Host \"Edge version:"),
        "edge-exit-in-string" => Replace(text, "            exit 1\n", "            Write-Host 'exit 1'\n"),
        "edge-stale-comment" => Replace(text, "      - name: Show the Edge version\n", "      # The gate runs no Edge step.\n      - name: Show the Edge version\n"),
        _ => throw new ArgumentOutOfRangeException(nameof(row), row, "unknown row"),
    };

    private static (string Rule, string Expected)[] Expect(string row) => row switch
    {
        "secret" => [("ForbiddenText", "secrets."), ("Job", "'env'")],
        "schedule" => [("Triggers", "schedule"), ("ForbiddenText", "schedule")],
        "foreign-action" => [("Actions", "someone/setup-node")],
        "other-action-version" => [("Actions", "release.yml")],
        "tags-in-push" => [("Triggers", "tags")],
        "write-permission" => [("Permissions", "write")],
        "artifact" => [("Artifact", "exactly one step must use actions/upload-artifact"), ("Actions", "differs from release.yml")],
        "artifact-always" => [("Artifact", "if: failure() || cancelled()")],
        "artifact-failure-only" => [("Artifact", "if: failure() || cancelled()")],
        "artifact-other-path" => [("Artifact", "path")],
        "artifact-retention-30" => [("Artifact", "retention-days")],
        "artifact-warn" => [("Artifact", "if-no-files-found")],
        "artifact-before-gate" => [("Artifact", "right after the gate"), ("Steps", "second last step")],
        "artifact-missing" => [("Artifact", "exactly one step must use actions/upload-artifact"), ("Steps", "exactly six steps")],
        "artifact-extra-key" => [("Artifact", "the upload step has the keys [continue-on-error")],
        "artifact-expression-in-run" => [("Expressions", "${{")],
        "other-runner" => [("Job", "ubuntu-latest")],
        "no-gate" => [("Steps", "run-gates.ps1")],
        "edge-without-exit" => [("Edge", "exit 1")],
        "expression-in-run" => [("Expressions", "${{")],
        "no-timeout" => [("Job", "timeout-minutes")],
        "gate-before-node" => [("Steps", "order")],
        "secret-uppercase" => [("ForbiddenText", "secrets.")],
        "pull-request-filter" => [("Triggers", "pull_request")],
        "dotnet-no-global-json" => [("Steps", "setup-dotnet")],
        "node-wrong-cache" => [("Steps", "setup-node")],
        "edge-start" => [("Edge", "must not start Edge")],
        "edge-order" => [("Edge", "first")],
        "gate-extra-switch" => [("Steps", "exactly")],
        "gate-no-exit-code" => [("Steps", "exactly")],
        "gate-continue-on-error" => [("Steps", "continue-on-error")],
        "edge-if" => [("Steps", "'if'")],
        "extra-permission" => [("Permissions", "expected only contents")],
        "step-after-gate" => [("Steps", "second last step"), ("Steps", "exactly six steps")],
        "extra-step" => [("Steps", "exactly six steps")],
        "duplicate-node" => [("Steps", "exactly six steps")],
        "checkout-with" => [("Steps", "actions/checkout")],
        "expression-in-with" => [("Expressions", "${{"), ("Steps", "actions/checkout")],
        "dotnet-extra-input" => [("Steps", "actions/setup-dotnet")],
        "defaults-working-directory" => [("Job", "defaults")],
        "edge-invoke-item" => [("Edge", "must not start Edge")],
        "edge-exit-in-string" => [("Edge", "exit 1")],
        "edge-stale-comment" => [("Edge", "no Edge step")],
        _ => throw new ArgumentOutOfRangeException(nameof(row), row, "unknown row"),
    };

    // ---- Rules. Each takes the workflow text and returns the problems found. ----

    private static List<string> TriggerProblems(string text)
    {
        var problems = new List<string>();
        var on = Map(Load(text), "on");
        if (on is null)
        {
            return ["there is no `on` mapping"];
        }

        // YamlStream keeps `on` as text (no YAML 1.1 boolean), so the key is looked up as "on".
        var keys = Keys(on);
        if (!keys.Order(StringComparer.Ordinal).SequenceEqual(["pull_request", "push"]))
        {
            problems.Add($"`on` has the keys [{string.Join(", ", keys)}], expected only push and pull_request");
        }

        var push = Map(on, "push");
        if (push is null)
        {
            problems.Add("`on` has no `push` mapping");
        }
        else
        {
            var pushKeys = Keys(push);
            if (!pushKeys.SequenceEqual(["branches"]))
            {
                problems.Add($"`push` has the keys [{string.Join(", ", pushKeys)}], expected only branches (no tags, no paths)");
            }

            if (Get(push, "branches") is not YamlSequenceNode branches
                || !branches.Children.Select(ScalarOf).SequenceEqual(["**"]))
            {
                problems.Add("`push.branches` is not exactly ['**']");
            }
        }

        // `pull_request:` with no value is an empty scalar; `pull_request: {}` is an empty mapping. Both mean "no filter".
        var pullRequest = Get(on, "pull_request");
        var noFilter = pullRequest is YamlScalarNode { Value: null or "" or "~" or "null" }
            || pullRequest is YamlMappingNode { Children.Count: 0 };
        if (!noFilter)
        {
            problems.Add("`pull_request` must have no filter");
        }

        return problems;
    }

    private static List<string> JobProblems(string text)
    {
        var problems = new List<string>();
        var workflow = Load(text);
        if (workflow is not null)
        {
            foreach (var key in Keys(workflow).Where(k => !AllowedWorkflowKeys.Contains(k)))
            {
                problems.Add($"the workflow has the key '{key}', which is not allowed (no env, defaults or concurrency at the top level)");
            }
        }

        var jobs = Map(workflow, "jobs");
        if (jobs is null || jobs.Children.Count != 1)
        {
            problems.Add("the workflow must have exactly one job");
            return problems;
        }

        if (jobs.Children.Values.Single() is not YamlMappingNode job)
        {
            problems.Add("the job is not a mapping");
            return problems;
        }

        var runsOn = ScalarOf(Get(job, "runs-on"));
        if (runsOn != "windows-latest")
        {
            problems.Add($"runs-on is '{runsOn}', expected windows-latest");
        }

        foreach (var key in Keys(job).Where(k => !AllowedJobKeys.Contains(k)))
        {
            problems.Add($"the job has the key '{key}', which is not allowed (no own permissions, matrix, env or needs)");
        }

        if (!int.TryParse(ScalarOf(Get(job, "timeout-minutes")), out var timeout) || timeout is < 30 or > 120)
        {
            problems.Add("timeout-minutes of the job must be a number from 30 to 120");
        }

        var defaults = Map(job, "defaults");
        var defaultsRun = Map(defaults, "run");
        var shell = ScalarOf(Get(defaultsRun, "shell"));
        if (shell != "pwsh")
        {
            problems.Add($"defaults.run.shell is '{shell}', expected pwsh");
        }

        // A job default such as working-directory would reach the gate step past the list of step keys.
        if (defaults is not null && !Keys(defaults).SequenceEqual(["run"])
            || defaultsRun is not null && !Keys(defaultsRun).SequenceEqual(["shell"]))
        {
            problems.Add("the job defaults may hold only run.shell");
        }

        return problems;
    }

    private static List<string> PermissionProblems(string text)
    {
        var permissions = Map(Load(text), "permissions");
        if (permissions is null)
        {
            return ["the workflow has no `permissions` at the top level"];
        }

        var problems = new List<string>();
        if (!Keys(permissions).SequenceEqual(["contents"]))
        {
            problems.Add($"permissions has the keys [{string.Join(", ", Keys(permissions))}], expected only contents");
        }

        var contents = ScalarOf(Get(permissions, "contents"));
        if (contents != "read")
        {
            problems.Add($"contents permission is '{contents}', expected read, not write");
        }

        return problems;
    }

    private static List<string> ForbiddenTextProblems(string text) =>
        ForbiddenText.Where(word => text.Contains(word, StringComparison.OrdinalIgnoreCase)).Select(word => $"the file holds the forbidden text '{word}'").ToList();

    private static List<string> ActionProblems(string text, string releaseText)
    {
        var problems = new List<string>();
        var release = Uses(releaseText).Select(u => u.Split('@')).Where(p => p.Length == 2).ToLookup(p => p[0], p => p[1], StringComparer.Ordinal);

        foreach (var action in Uses(text))
        {
            var parts = action.Split('@');
            if (parts.Length != 2 || !AllowedActions.Contains(parts[0]))
            {
                problems.Add($"the action '{action}' is not on the list {string.Join(", ", AllowedActions)}");
                continue;
            }

            if (!release[parts[0]].Contains(parts[1]))
            {
                problems.Add($"the action '{action}' differs from release.yml ({parts[0]}@{string.Join(" or ", release[parts[0]].DefaultIfEmpty("missing"))})");
            }
        }

        return problems;
    }

    private static List<string> StepProblems(string text)
    {
        var problems = new List<string>();
        var steps = Steps(text);

        int Find(Func<YamlMappingNode, bool> match) => Array.FindIndex(steps, step => match(step));
        bool IsAction(YamlMappingNode step, string action) => ScalarOf(Get(step, "uses")).StartsWith(action + "@", StringComparison.Ordinal);

        var checkout = Find(s => IsAction(s, "actions/checkout"));
        var dotnet = Find(s => IsAction(s, "actions/setup-dotnet"));
        var node = Find(s => IsAction(s, "actions/setup-node"));
        var edge = Find(s => Run(s).Contains("msedge.exe", StringComparison.Ordinal));
        var gates = Enumerable.Range(0, steps.Length).Where(i => Run(steps[i]).Contains("run-gates.ps1", StringComparison.Ordinal)).ToArray();

        foreach (var (step, i) in steps.Select((s, i) => (s, i)))
        {
            // Backlog-37: only the upload of the gate logs has an `if`.
            var allowedKeys = ScalarOf(Get(step, "uses")).StartsWith(ArtifactAction + "@", StringComparison.Ordinal) ? ArtifactStepKeys : AllowedStepKeys;
            foreach (var key in Keys(step).Where(k => !allowedKeys.Contains(k)))
            {
                problems.Add($"step {i + 1} has the key '{key}': a step may have only {string.Join(", ", allowedKeys)}");
            }
        }

        if (checkout < 0 || dotnet < 0 || node < 0 || edge < 0)
        {
            problems.Add("the steps must hold checkout, setup-dotnet, setup-node and the Edge version step");
        }

        // No other step: an extra one could change PATH, GITHUB_ENV or the toolchain before the gate.
        if (steps.Length != 6)
        {
            problems.Add($"the job must have exactly six steps (checkout, setup-dotnet, setup-node, Edge version, gate, upload of the gate logs), found {steps.Length}");
        }

        foreach (var step in steps)
        {
            var uses = ScalarOf(Get(step, "uses"));
            var action = uses.Split('@')[0];
            var withKeys = Get(step, "with") is YamlMappingNode with ? Keys(with).Order(StringComparer.Ordinal).ToArray() : [];
            var hasWith = Get(step, "with") is not null;
            if (uses.Length == 0)
            {
                if (hasWith)
                {
                    problems.Add("a run step must not have `with`");
                }
            }
            else if (AllowedWithKeys.TryGetValue(action, out var allowed)
                && (hasWith && Get(step, "with") is not YamlMappingNode || !withKeys.SequenceEqual(allowed)))
            {
                problems.Add($"{action} must have the inputs [{string.Join(", ", allowed)}] and no other, found [{string.Join(", ", withKeys)}]");
            }
        }

        if (gates.Length != 1)
        {
            problems.Add($"exactly one step must run ./tools/run-gates.ps1, found {gates.Length}");
        }
        else
        {
            var gate = gates[0];
            var run = Run(steps[gate]);
            // The whole script is the call and the exit-code line, nothing else: no other parameter (-SelfTest, -StubCase, -StepTimeoutMinutes)
            // can turn the gate into a stub or a shorter run (AD-20: the same set as the local gate).
            var lines = run.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
            if (!lines.SequenceEqual([GateCall, "if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }"]))
            {
                problems.Add($"the gate step must be exactly `{GateCall}` and then `if ($LASTEXITCODE -ne 0) {{ exit $LASTEXITCODE }}`");
            }

            if (gate != steps.Length - 2)
            {
                problems.Add("the gate must be the second last step, right before the upload of the gate logs");
            }

            var shell = ScalarOf(Get(steps[gate], "shell"));
            if (shell.Length > 0 && shell != "pwsh")
            {
                problems.Add($"the gate step runs in '{shell}', expected pwsh");
            }

            // Setup Node comes before the gate: the dotnet-test step of the gate builds the App, and its BuildWeb target calls npm.
            if (checkout >= 0 && dotnet >= 0 && node >= 0 && edge >= 0 && !(checkout < dotnet && dotnet < node && node < edge && edge < gate))
            {
                problems.Add("wrong order: expected checkout, setup-dotnet, setup-node, Edge version, gate");
            }
        }

        if (dotnet >= 0 && ScalarOf(Get(Map(steps[dotnet], "with"), "global-json-file")) != "global.json")
        {
            problems.Add("setup-dotnet must use `global-json-file: global.json`");
        }

        if (node >= 0)
        {
            var with = Map(steps[node], "with");
            if (ScalarOf(Get(with, "node-version")) != "24"
                || ScalarOf(Get(with, "cache")) != "npm"
                || ScalarOf(Get(with, "cache-dependency-path")) != "web/package-lock.json")
            {
                problems.Add("setup-node must use node-version '24', cache npm and cache-dependency-path web/package-lock.json");
            }
        }

        return problems;
    }

    private static List<string> EdgeProblems(string text)
    {
        var problems = new List<string>();

        // Ticket 4.8: the gate has the step npm-test-edge, so a comment that says it has no Edge step is stale. A YAML comment is not in the YAML tree, so the text of the file is read.
        if (text.Contains("no Edge step", StringComparison.Ordinal))
        {
            problems.Add("the file says `no Edge step`, but the gate has the step npm-test-edge since ticket 4.8");
        }

        var edgeSteps = Steps(text).Select(Run).Where(run => run.Contains("msedge.exe", StringComparison.Ordinal)).ToArray();
        if (edgeSteps.Length != 1)
        {
            problems.Add($"exactly one step must read msedge.exe, found {edgeSteps.Length}");
            return problems;
        }

        var run = edgeSteps[0];
        if (!run.Contains("VersionInfo.ProductVersion", StringComparison.Ordinal))
        {
            problems.Add("the Edge step must read VersionInfo.ProductVersion of the file");
        }

        var x86 = run.IndexOf("${env:ProgramFiles(x86)}", StringComparison.Ordinal);
        var native = run.IndexOf("$env:ProgramFiles", StringComparison.Ordinal);
        if (x86 < 0 || native < 0 || x86 > native)
        {
            problems.Add("the Edge step must look in ${env:ProgramFiles(x86)} first and in $env:ProgramFiles second");
        }

        // AD-19: a missing msedge.exe is a FAIL, not a skip. `exit 1` must be a line of its own in the branch, not text in a string.
        if (!System.Text.RegularExpressions.Regex.IsMatch(
                run,
                @"if \(-not \$edge\)\s*\{[^}]*^[ \t]*exit 1[ \t]*$[^}]*\}",
                System.Text.RegularExpressions.RegexOptions.Multiline))
        {
            problems.Add("the Edge step must stop with `exit 1` in the `if (-not $edge) { ... }` branch when msedge.exe is missing");
        }

        // The step reads the file. It never starts Edge, not even with --headless.
        foreach (var forbidden in new[]
                 {
                     "Start-Process", "saps ", "--headless", "Invoke-Expression", "iex ", "Invoke-Item", "ii $", "Process]::Start",
                     "start $edge", "start $candidate", "& $edge", "&$edge", "& $candidate", "&$candidate",
                 })
        {
            if (run.Contains(forbidden, StringComparison.OrdinalIgnoreCase))
            {
                problems.Add($"the Edge step must not start Edge ('{forbidden}')");
            }
        }

        return problems;
    }

    // No expression anywhere in the file, comments included (as ForbiddenText): no `with`, `name` or `run` value can read
    // secrets, a token or event data of a pull request. Backlog-37: the two lines of the upload step of the gate logs are the only exception
    // (the number of the attempt in the name, and the folder under runner.temp); they are taken out as whole lines, so the same text in another place is a problem.
    private static List<string> ExpressionProblems(string text)
    {
        var rest = System.Text.RegularExpressions.Regex.Replace(
            text,
            @"^ {10}(name: gate-logs-ci-\$\{\{ github\.run_attempt \}\}|path: \$\{\{ runner\.temp \}\}/mediastation-gate/ci)$",
            string.Empty,
            System.Text.RegularExpressions.RegexOptions.Multiline);
        return rest.Contains("${{", StringComparison.Ordinal) ? ["the file holds `${{`: the workflow uses no expression, except the two lines of the upload of the gate logs"] : [];
    }

    // Backlog-37 (AD-20, DW-416): the gate logs are the one artifact. The step is right after the gate and runs when the job fails or is cancelled (a job that reaches its time limit is cancelled),
    // it uploads the folder that the gate writes on a runner (runner.temp/mediastation-gate/<ref>) and fails when the folder is empty or missing, and it keeps the files for 7 days at most.
    // release.yml uses the same rule with its own ref.
    internal static List<string> ArtifactProblems(string text, string gateRef)
    {
        var problems = new List<string>();
        var steps = Steps(text);
        var gates = Enumerable.Range(0, steps.Length).Where(i => Run(steps[i]).Contains("run-gates.ps1", StringComparison.Ordinal)).ToArray();
        var uploads = Enumerable.Range(0, steps.Length)
            .Where(i => ScalarOf(Get(steps[i], "uses")).StartsWith(ArtifactAction + "@", StringComparison.Ordinal))
            .ToArray();
        if (uploads.Length != 1)
        {
            problems.Add($"exactly one step must use {ArtifactAction} (the upload of the gate logs), found {uploads.Length}");
            return problems;
        }

        var upload = steps[uploads[0]];
        if (gates.Length != 1 || uploads[0] != gates[0] + 1)
        {
            problems.Add("the upload of the gate logs must be the step right after the gate");
        }

        var keys = Keys(upload).Order(StringComparer.Ordinal).ToArray();
        if (!keys.SequenceEqual(ArtifactStepKeys))
        {
            problems.Add($"the upload step has the keys [{string.Join(", ", keys)}], expected exactly [{string.Join(", ", ArtifactStepKeys)}] (no continue-on-error, no env, no id)");
        }

        if (ScalarOf(Get(upload, "if")) != ArtifactCondition)
        {
            problems.Add($"the upload step must have `if: {ArtifactCondition}`: a job that fails, is cancelled or reaches its time limit keeps its logs, and a green job needs none");
        }

        var with = Map(upload, "with");
        var withKeys = with is null ? [] : Keys(with).Order(StringComparer.Ordinal).ToArray();
        if (!withKeys.SequenceEqual(ArtifactWithKeys))
        {
            problems.Add($"the upload step has the inputs [{string.Join(", ", withKeys)}], expected exactly [{string.Join(", ", ArtifactWithKeys)}]");
        }

        var expectedPath = "${{ runner.temp }}/mediastation-gate/" + gateRef;
        if (ScalarOf(Get(with, "path")) != expectedPath)
        {
            problems.Add($"the path of the upload step must be `{expectedPath}`, the default folder of logs of the gate with -Ref {gateRef} on a runner");
        }

        var expectedName = "gate-logs-" + gateRef + "-${{ github.run_attempt }}";
        if (ScalarOf(Get(with, "name")) != expectedName)
        {
            problems.Add($"the name of the upload step must be `{expectedName}`: a second attempt of a run needs its own name");
        }

        if (ScalarOf(Get(with, "if-no-files-found")) != "error")
        {
            problems.Add("if-no-files-found of the upload step must be `error`: a missing folder of logs is a problem, not a quiet pass");
        }

        if (!int.TryParse(ScalarOf(Get(with, "retention-days")), out var days) || days is < 1 or > 7)
        {
            problems.Add("retention-days of the upload step must be a number from 1 to 7");
        }

        return problems;
    }

    // ---- Helpers. ----

    private static void AssertClean(string rule)
    {
        var problems = Rules[rule](WorkflowText());
        Assert.True(problems.Count == 0, $"rule {rule}: {string.Join(" | ", problems)}");
    }

    private static string Replace(string text, string anchor, string replacement)
    {
        IndexOfAnchor(text, anchor);
        return text.Replace(anchor, replacement, StringComparison.Ordinal);
    }

    private static int IndexOfAnchor(string text, string anchor)
    {
        var index = text.IndexOf(anchor, StringComparison.Ordinal);
        Assert.True(index >= 0, $"the anchor '{anchor}' is not in the text");
        return index;
    }

    private static string MoveGateBeforeNode(string text)
    {
        var node = IndexOfAnchor(text, "      - name: Set up Node");
        var gate = IndexOfAnchor(text, "      - name: Run the gate");
        var gateStep = text[gate..].TrimEnd() + "\n";
        var rest = text[..gate].TrimEnd() + "\n";
        return rest[..node] + gateStep + "\n" + rest[node..];
    }

    private static string MoveArtifactBeforeGate(string text)
    {
        var start = IndexOfAnchor(text, "      - name: Upload the gate logs");
        var artifact = text[start..].TrimEnd() + "\n";
        var rest = text[..start].TrimEnd() + "\n";
        var gate = IndexOfAnchor(rest, "      # The same set of steps as on the development PC");
        return rest[..gate] + artifact + "\n" + rest[gate..];
    }

    private static string[] Uses(string text) =>
        Steps(text).Select(step => ScalarOf(Get(step, "uses"))).Where(value => value.Length > 0).ToArray();

    private static YamlMappingNode[] Steps(string text)
    {
        var jobs = Map(Load(text), "jobs");
        var job = jobs?.Children.Values.OfType<YamlMappingNode>().FirstOrDefault();
        return Get(job, "steps") is YamlSequenceNode steps ? steps.Children.OfType<YamlMappingNode>().ToArray() : [];
    }

    private static string Run(YamlMappingNode step) => ScalarOf(Get(step, "run"));

    private static string ReleaseActionVersion(string action)
    {
        var parts = Uses(ReleaseText()).Select(u => u.Split('@')).FirstOrDefault(p => p.Length == 2 && p[0] == action);
        Assert.True(parts is not null, $"release.yml has no step that uses {action}@<version>");
        return parts![1];
    }

    private static string CheckoutLine() => $"        uses: actions/checkout@{ReleaseActionVersion("actions/checkout")}\n";

    private static string ReleaseText() => ReadWorkflow("release.yml");

    private static string WorkflowText() => ReadWorkflow("ci.yml");

    private static string ReadWorkflow(string name)
    {
        var path = Path.Combine(FindRepoRoot(), ".github", "workflows", name);
        Assert.True(File.Exists(path), $"no {path}");
        // The checkout may hold CRLF line ends; the anchors of the broken copies hold LF.
        return File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private static YamlMappingNode? Load(string text)
    {
        // Text that is not one YAML document gives no mapping, so each rule reports a problem in place of an exception.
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

    private static YamlNode? Get(YamlMappingNode? map, string key) =>
        map is not null && map.Children.TryGetValue(new YamlScalarNode(key), out var node) ? node : null;

    private static YamlMappingNode? Map(YamlMappingNode? map, string key) => Get(map, key) as YamlMappingNode;

    private static string[] Keys(YamlMappingNode map) => map.Children.Keys.Select(ScalarOf).ToArray();

    private static string ScalarOf(YamlNode? node) => (node as YamlScalarNode)?.Value ?? string.Empty;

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
