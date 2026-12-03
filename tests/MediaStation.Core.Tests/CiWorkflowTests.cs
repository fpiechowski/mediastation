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

    private static readonly string[] AllowedActions = ["actions/checkout", "actions/setup-dotnet", "actions/setup-node"];

    // Text that must never appear anywhere in the file, comments included: the gate has no timer, no secret, no artifact,
    // no manual trigger, no queue and no own runner (AD-20).
    private static readonly string[] ForbiddenText =
        ["schedule", "secrets.", "upload-artifact", "workflow_dispatch", "concurrency", "self-hosted"];

    private static readonly string[] AllowedJobKeys = ["name", "runs-on", "timeout-minutes", "defaults", "steps"];

    private static readonly Dictionary<string, Func<string, List<string>>> Rules = new(StringComparer.Ordinal)
    {
        ["Triggers"] = TriggerProblems,
        ["Job"] = JobProblems,
        ["Permissions"] = PermissionProblems,
        ["ForbiddenText"] = ForbiddenTextProblems,
        ["Actions"] = text => ActionProblems(text, ReleaseText()),
        ["Steps"] = StepProblems,
        ["Edge"] = EdgeProblems,
        ["RunExpressions"] = RunExpressionProblems,
    };

    // ---- The real file: each rule has zero problems. ----

    [Fact]
    public void The_triggers_are_a_push_of_every_branch_and_a_pull_request_and_nothing_else() => AssertClean("Triggers");

    [Fact]
    public void One_job_runs_on_windows_latest_with_pwsh_and_a_timeout() => AssertClean("Job");

    [Fact]
    public void Only_the_contents_permission_is_granted_and_it_is_read() => AssertClean("Permissions");

    [Fact]
    public void The_file_has_no_schedule_no_secret_and_no_artifact() => AssertClean("ForbiddenText");

    [Fact]
    public void Only_the_three_first_party_actions_are_used_in_the_versions_of_release_yml() => AssertClean("Actions");

    [Fact]
    public void The_steps_run_checkout_dotnet_node_edge_and_then_the_gate_last() => AssertClean("Steps");

    [Fact]
    public void The_edge_step_reads_the_version_of_msedge_and_fails_when_it_is_missing() => AssertClean("Edge");

    [Fact]
    public void No_script_holds_an_expression() => AssertClean("RunExpressions");

    [Fact]
    public void The_rule_set_is_the_one_that_the_matrix_uses()
    {
        // A rule that is not in Rules is not checked by the facts above; keep the names in one place.
        Assert.Equal(
            ["Actions", "Edge", "ForbiddenText", "Job", "Permissions", "RunExpressions", "Steps", "Triggers"],
            Rules.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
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
        "other-runner" => Replace(text, "windows-latest", "ubuntu-latest"),
        "no-gate" => text[..IndexOfAnchor(text, "      - name: Run the gate")].TrimEnd() + "\n",
        "edge-without-exit" => Replace(text, "exit 1", "exit 0"),
        "expression-in-run" => Replace(text, "Write-Host \"Edge version:", "Write-Host \"${{ github.sha }} Edge version:"),
        "no-timeout" => Replace(text, "    timeout-minutes: 60\n", string.Empty),
        "gate-before-node" => MoveGateBeforeNode(text),
        _ => throw new ArgumentOutOfRangeException(nameof(row), row, "unknown row"),
    };

    private static (string Rule, string Expected)[] Expect(string row) => row switch
    {
        "secret" => [("ForbiddenText", "secrets.")],
        "schedule" => [("Triggers", "schedule"), ("ForbiddenText", "schedule")],
        "foreign-action" => [("Actions", "someone/setup-node")],
        "other-action-version" => [("Actions", "release.yml")],
        "tags-in-push" => [("Triggers", "tags")],
        "write-permission" => [("Permissions", "write")],
        "artifact" => [("Actions", "upload-artifact"), ("ForbiddenText", "upload-artifact")],
        "other-runner" => [("Job", "ubuntu-latest")],
        "no-gate" => [("Steps", "run-gates.ps1")],
        "edge-without-exit" => [("Edge", "exit 1")],
        "expression-in-run" => [("RunExpressions", "${{")],
        "no-timeout" => [("Job", "timeout-minutes")],
        "gate-before-node" => [("Steps", "order")],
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
        var jobs = Map(Load(text), "jobs");
        if (jobs is null || jobs.Children.Count != 1)
        {
            return ["the workflow must have exactly one job"];
        }

        var job = Assert.IsType<YamlMappingNode>(jobs.Children.Values.Single());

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

        var shell = ScalarOf(Get(Map(Map(job, "defaults"), "run"), "shell"));
        if (shell != "pwsh")
        {
            problems.Add($"defaults.run.shell is '{shell}', expected pwsh");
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
        ForbiddenText.Where(word => text.Contains(word, StringComparison.Ordinal)).Select(word => $"the file holds the forbidden text '{word}'").ToList();

    private static List<string> ActionProblems(string text, string releaseText)
    {
        var problems = new List<string>();
        var release = Uses(releaseText).Select(u => u.Split('@')).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1], StringComparer.Ordinal);

        foreach (var action in Uses(text))
        {
            var parts = action.Split('@');
            if (parts.Length != 2 || !AllowedActions.Contains(parts[0]))
            {
                problems.Add($"the action '{action}' is not on the list {string.Join(", ", AllowedActions)}");
                continue;
            }

            if (!release.TryGetValue(parts[0], out var version) || parts[1] != version)
            {
                problems.Add($"the action '{action}' differs from release.yml ({parts[0]}@{(release.TryGetValue(parts[0], out var v) ? v : "missing")})");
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

        if (checkout < 0 || dotnet < 0 || node < 0 || edge < 0)
        {
            problems.Add("the steps must hold checkout, setup-dotnet, setup-node and the Edge version step");
        }

        if (gates.Length != 1)
        {
            problems.Add($"exactly one step must run ./tools/run-gates.ps1, found {gates.Length}");
        }
        else
        {
            var gate = gates[0];
            var run = Run(steps[gate]);
            if (!run.Contains(GateCall, StringComparison.Ordinal))
            {
                problems.Add($"the gate step must run `{GateCall}`");
            }

            if (run.Contains("-StepTimeoutMinutes", StringComparison.Ordinal) || run.Replace(GateCall, string.Empty, StringComparison.Ordinal).Contains("-Ref", StringComparison.Ordinal))
            {
                problems.Add("the gate step must pass only -Ref ci: the same set as the local gate (AD-20)");
            }

            if (!run.Contains("if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }", StringComparison.Ordinal))
            {
                problems.Add("the gate step must pass on the exit code of the gate: `if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }`");
            }

            if (gate != steps.Length - 1)
            {
                problems.Add("the gate must be the last step");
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
        var edgeSteps = Steps(text).Select(Run).Where(run => run.Contains("msedge.exe", StringComparison.Ordinal)).ToArray();
        if (edgeSteps.Length != 1)
        {
            return [$"exactly one step must read msedge.exe, found {edgeSteps.Length}"];
        }

        var problems = new List<string>();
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

        // AD-19: a missing msedge.exe is a FAIL, not a skip.
        if (!run.Contains("exit 1", StringComparison.Ordinal))
        {
            problems.Add("the Edge step must stop with `exit 1` when msedge.exe is missing");
        }

        // The step reads the file. It never starts Edge, not even with --headless.
        foreach (var forbidden in new[] { "Start-Process", "--headless", "Invoke-Expression", "& $edge", "& $candidate" })
        {
            if (run.Contains(forbidden, StringComparison.Ordinal))
            {
                problems.Add($"the Edge step must not start Edge ('{forbidden}')");
            }
        }

        return problems;
    }

    private static List<string> RunExpressionProblems(string text) =>
        Steps(text).Select((step, i) => (step, i)).Where(x => Run(x.step).Contains("${{", StringComparison.Ordinal))
            .Select(x => $"the run script of step {x.i + 1} holds `${{{{` ")
            .ToList();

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

    private static string[] Uses(string text) =>
        Steps(text).Select(step => ScalarOf(Get(step, "uses"))).Where(value => value.Length > 0).ToArray();

    private static YamlMappingNode[] Steps(string text)
    {
        var jobs = Map(Load(text), "jobs");
        var job = jobs?.Children.Values.OfType<YamlMappingNode>().FirstOrDefault();
        return Get(job, "steps") is YamlSequenceNode steps ? steps.Children.OfType<YamlMappingNode>().ToArray() : [];
    }

    private static string Run(YamlMappingNode step) => ScalarOf(Get(step, "run"));

    private static string ReleaseActionVersion(string action) =>
        Uses(ReleaseText()).Select(u => u.Split('@')).Single(p => p[0] == action)[1];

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
        using var reader = new StringReader(text);
        var stream = new YamlStream();
        stream.Load(reader);
        return stream.Documents.Single().RootNode as YamlMappingNode;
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
