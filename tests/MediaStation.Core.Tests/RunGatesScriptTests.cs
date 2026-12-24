using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 2.4 (AD-20): the shape of <c>tools/run-gates.ps1</c>, the one entry to the gate. The script runs dotnet and npm, so these tests do not run the gate;
/// they read the script and keep what the gate relies on: the filter that leaves out the Desktop tests, the order of the steps, the places
/// that later tickets fill, the report lines and the mutex name. The behaviour is proved by <c>run-gates.ps1 -SelfTest</c>, which the classes <c>RunGatesSelfTestPart1Tests</c> to <c>RunGatesSelfTestPart6Tests</c> run in parts.
/// </summary>
public class RunGatesScriptTests
{
    private static readonly string[] ExpectedSteps = ["dotnet-test", "dotnet-list-desktop", "npm-ci", "npm-contracts", "npm-build-shell", "npm-typecheck", "npm-test", "npm-test-edge", "selftests", "coverage-map"];
    private static readonly string[] ExpectedPureChecks = ["check-checks-module", "check-run-entries", "check-dpad-verdict", "check-watch-keys-prompt", "check-dpad-title-steps", "check-dpad-login-step", "check-log-append"];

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
    public void The_steps_are_the_ten_of_the_gate_in_their_order_and_coverage_map_is_the_last()
    {
        var names = StepLines()
            .Select(line => Regex.Match(line, "Name = '([^']+)'").Groups[1].Value)
            .ToArray();

        Assert.True(ExpectedSteps.SequenceEqual(names), $"the steps must be {string.Join(", ", ExpectedSteps)} in this order, but the script declares {string.Join(", ", names)}.");
    }

    [Fact]
    public void The_L3_step_is_a_row_of_the_table_right_after_npm_test_and_the_placeholders_of_the_steps_are_gone()
    {
        var script = ReadScript();

        // Ticket 3.3: the map test is the last row of the step table, so its placeholder function and its call are gone. Ticket 4.8 (DW-454 (b)): the same for L3.
        Assert.DoesNotContain("Invoke-" + "MapStep", script, StringComparison.Ordinal);
        Assert.DoesNotContain("Invoke-" + "EdgeStep", script, StringComparison.Ordinal);

        var lines = StepLines();
        var step = Assert.Single(lines, line => line.Contains("Name = 'npm-test-edge'", StringComparison.Ordinal));
        Assert.Contains("Tool = 'npm'", step, StringComparison.Ordinal);
        Assert.Contains("Dir = 'web'", step, StringComparison.Ordinal);
        Assert.Contains("Args = 'run test:edge -- --reporter=default --reporter=json \"--outputFile.json={vitestreport}\"'", step, StringComparison.Ordinal);

        var names = lines.Select(line => Regex.Match(line, "Name = '([^']+)'").Groups[1].Value).ToArray();
        var at = Array.IndexOf(names, "npm-test-edge");
        Assert.True(at > 0 && at < names.Length - 1, "the step npm-test-edge must be in the table, not first and not last.");
        Assert.Equal("npm-test", names[at - 1]);
        Assert.Equal("selftests", names[at + 1]);
        Assert.Equal("coverage-map", names[^1]);
    }

    [Fact]
    public void The_EDGE_report_line_is_reported_once_after_CHECKS_and_before_MAP_and_its_value_is_read_from_the_log_of_the_L3_step()
    {
        var script = ReadScript();

        // Ticket 4.8 (AD-20): the report literal, not the expected lines of -SelfTest. The line stands after CHECKS and before MAP.
        Assert.Single(Regex.Matches(script, Regex.Escape("'EDGE version={0}'")));
        var checksLine = script.IndexOf("'CHECKS runs={0}", StringComparison.Ordinal);
        var edgeLine = script.IndexOf("'EDGE version={0}'", StringComparison.Ordinal);
        var mapLine = script.IndexOf("'MAP covered={0} live-only={1} gap={2}'", StringComparison.Ordinal);
        Assert.True(checksLine >= 0 && checksLine < edgeLine && edgeLine < mapLine, "the EDGE report line must be in the script after the CHECKS line and before the MAP line.");

        // The value is the last line of the log, read for the runner vitest-edge only; no line is a FAIL of the step.
        Assert.Single(Regex.Matches(script, Regex.Escape(@"(?m)^EDGE version=(\S+)[ \t\r]*$")));

        // Backlog-37: on a runner the Vitest reporter writes color codes (SGR) before the line. The guard takes them out of the text first (one place), and the line pattern above is unchanged:
        // other text before the line is still a FAIL.
        var guardLine = Assert.Single(script.Split('\n'), line => line.Contains("$versionMatches = ", StringComparison.Ordinal));
        Assert.Contains(@"[regex]::Replace((Read-LogText -Path $logPath), '\x1B\[[0-9;]*m', '')", guardLine, StringComparison.Ordinal);
        Assert.Contains("if ($vitestRunner -ceq 'vitest-edge')", script, StringComparison.Ordinal);
        Assert.Contains("no line \"EDGE version=<x>\" in the log", script, StringComparison.Ordinal);

        // The help no longer says that L3 or its inventory file is missing.
        Assert.DoesNotContain("has no step yet", script, StringComparison.Ordinal);
        Assert.DoesNotContain("does not exist yet", script, StringComparison.Ordinal);
    }

    [Fact]
    public void The_code_of_the_script_has_no_function_and_no_variable_with_the_word_edge()
    {
        var script = ReadScript();

        // Ticket 4.8 (verify 3): the word Edge is in the help, in comments, in the texts of reasons and in three literals ('EDGE version={0}', 'npm-test-edge', 'vitest-edge'); the names of the code have none.
        Assert.Empty(Regex.Matches(script, @"(?im)^[ \t]*function[ \t]+\S*edge"));
        Assert.Empty(Regex.Matches(script, @"(?i)\$\w*edge"));
    }

    [Fact]
    public void The_self_test_has_the_cases_of_the_L3_step()
    {
        var script = ReadScript();

        foreach (var name in new[] { "edge-no-version-line", "edge-ansi-version-line", "edge-version-not-at-line-start", "edge-skipped" })
        {
            Assert.Single(Regex.Matches(script, Regex.Escape($"Name = '{name}'")));
        }
    }

    [Fact]
    public void The_coverage_map_step_runs_the_map_test_in_the_gate_host_and_the_MAP_line_is_reported_after_CHECKS_and_before_GATE()
    {
        var script = ReadScript();

        var step = Assert.Single(StepLines(), line => line.Contains("Name = 'coverage-map'", StringComparison.Ordinal));
        Assert.Contains("Tool = 'shell'", step, StringComparison.Ordinal);
        Assert.Contains(@"{tools}\test-coverage-map.ps1", step, StringComparison.Ordinal);
        // Ticket 3.5 (AD-22): the map test reads the inventory of this run, the folder inventory of the log folder; the gate replaces {inventory} and writes the files there.
        Assert.Contains(@"-InventoryDir ""{inventory}""", step, StringComparison.Ordinal);
        Assert.Contains("Join-Path $LogDir 'inventory'", script, StringComparison.Ordinal);
        Assert.Contains(".Replace('{inventory}'", script, StringComparison.Ordinal);
        // The report literals, not the expected lines of -SelfTest. The pure checks run after the row selftests, so the map test is the last step that runs.
        var checksLine = script.IndexOf("'CHECKS runs={0}", StringComparison.Ordinal);
        var mapLine = script.IndexOf("'MAP covered={0} live-only={1} gap={2}'", StringComparison.Ordinal);
        var gatePass = script.IndexOf("Write-Host 'GATE PASS'", StringComparison.Ordinal);
        Assert.True(checksLine >= 0 && checksLine < mapLine && mapLine < gatePass, "the MAP report line must be in the script after the CHECKS line and before 'GATE PASS'.");
        // The steps of the pure checks are added inside Get-GateSteps on the row selftests, so the last row of the table (coverage-map) is the last step that runs.
        var callLine = Assert.Single(script.Split('\n'), line => line.Contains("Get-PureCheckSteps -TrxDir", StringComparison.Ordinal) && line.Contains("foreach", StringComparison.Ordinal));
        Assert.Contains("if ($row.Name -eq 'selftests')", callLine, StringComparison.Ordinal);
    }

    [Fact]
    public void The_DOTNET_SDK_line_is_reported_once_after_MAP_and_before_GATE_and_cannot_change_the_verdict_or_the_exit_code()
    {
        var script = ReadScript();

        // Ticket 3.28 (AD-20, "Report of the gate"): the report literal, not the expected lines of -SelfTest. The line stands after MAP and before the verdict.
        Assert.Single(Regex.Matches(script, Regex.Escape("'DOTNET-SDK version={0}'")));
        var mapLine = script.IndexOf("'MAP covered={0} live-only={1} gap={2}'", StringComparison.Ordinal);
        var sdkLine = script.IndexOf("'DOTNET-SDK version={0}'", StringComparison.Ordinal);
        var gatePass = script.IndexOf("Write-Host 'GATE PASS'", StringComparison.Ordinal);
        Assert.True(mapLine >= 0 && mapLine < sdkLine && sdkLine < gatePass, "the DOTNET-SDK report line must be in the script after the MAP line and before 'GATE PASS'.");

        // One call of dotnet --version for each run: one argument literal, and one call of the function in the main body (after the exit of -SelfTest).
        Assert.Single(Regex.Matches(script, Regex.Escape("'--version'")));
        var mainStart = script.IndexOf("if ($SelfTest) { exit (Invoke-SelfTest) }", StringComparison.Ordinal);
        Assert.True(mainStart >= 0, "the main body must start after the exit of -SelfTest.");
        var calls = Regex.Matches(script[mainStart..], Regex.Escape("Get-DotnetSdkVersion "));
        Assert.Single(calls);
        Assert.Contains("$sdkVersion = Get-DotnetSdkVersion ", script[mainStart..], StringComparison.Ordinal);

        // The version is for the report line only: it is in no line of the verdict and not in the exit code.
        var versionLines = script.Split('\n').Where(line => line.Contains("$sdkVersion", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, versionLines.Length);
        Assert.DoesNotContain(versionLines, line => line.Contains("GATE PASS", StringComparison.Ordinal) || line.Contains("GATE FAIL", StringComparison.Ordinal) || line.Contains("$gateExit", StringComparison.Ordinal));

        // The function turns every error into n/a: it has a catch, and no step row and no new step name for the call.
        var body = FunctionBody(script, "Get-DotnetSdkVersion");
        Assert.Contains("catch { return 'n/a' }", body, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet-version", string.Join("\n", StepLines()), StringComparison.Ordinal);
    }

    [Fact]
    public void The_self_test_has_the_cases_of_the_DOTNET_SDK_line()
    {
        var script = ReadScript();

        foreach (var name in new[] { "dotnet-version-error", "dotnet-version-missing", "dotnet-version-garbage" })
        {
            Assert.Single(Regex.Matches(script, Regex.Escape($"Name = '{name}'")));
        }
    }

    [Fact]
    public void The_self_test_has_the_case_of_a_CASE_FAIL_line_with_exit_code_0()
    {
        var script = ReadScript();

        // Ticket 3.29 (retro D1): one case with a failed case in a self-test and in a pure check, both with exit code 0.
        Assert.Single(Regex.Matches(script, Regex.Escape("Name = 'case-fail-exit-zero'")));

        // The reason is built in two places only: the step selftests and the block of the pure checks.
        Assert.Equal(2, Regex.Matches(script, Regex.Escape("the case \"{1}\" failed")).Count);
    }

    [Fact]
    public void The_header_names_the_allowed_skips_and_no_longer_asks_for_no_skip_at_all()
    {
        // Ticket 3.29 (retro D1, D6): the green gate prints RUNNER check ... skipped=16 (30 before ticket 4.7), so the header must not promise skipped=0.
        var script = ReadScript();
        var end = script.IndexOf("\n#>", StringComparison.Ordinal);
        Assert.True(end > 0, "the script must have a help block that ends with a line #>.");

        // The lines of the help block are joined, so a sentence may be broken over two lines.
        var help = Regex.Replace(script[..end], @"\s*\r?\n\s*", " ");

        Assert.DoesNotContain("no test was skipped", help, StringComparison.Ordinal);
        Assert.DoesNotContain("skipped=0", help, StringComparison.Ordinal);

        const string sentence = "Exit code 0 = every step PASS and the line DOTNET has no failed and no skipped test; the allowed skips of check-checks-module (the reason -NoDesktop, counted in the line RUNNER check) do not change it; 1 = anything else.";
        Assert.Contains(sentence, help, StringComparison.Ordinal);
    }

    [Fact]
    public void The_header_says_that_the_node_tests_of_step_9_start_the_headless_Edge_of_l3_mutation()
    {
        // Ticket 4.24 (retro D13): since ticket 4.5 the node --test of step 9 starts the headless Edge through tools/l3-mutation.test.mjs, so the header must not say
        // that step 9 only runs the self-tests of the checks.
        var script = ReadScript();
        var end = script.IndexOf("\n#>", StringComparison.Ordinal);
        Assert.True(end > 0, "the script must have a help block that ends with a line #>.");

        // The lines of the help block are joined, so a sentence may be broken over two lines.
        var help = Regex.Replace(script[..end], @"\s*\r?\n\s*", " ");

        Assert.Contains("l3-mutation.test.mjs", help, StringComparison.Ordinal);
        Assert.DoesNotContain("step 9 runs only", help, StringComparison.Ordinal);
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
    public void The_npm_test_step_writes_the_Vitest_JSON_report_beside_the_console_reporter()
    {
        // Ticket 3.6 (AD-22): the inventory of the runner vitest comes from a reporter, not from a second run of the tests.
        var step = Assert.Single(StepLines(), line => line.Contains("Name = 'npm-test'", StringComparison.Ordinal));

        Assert.Contains("--reporter=default", step, StringComparison.Ordinal);
        Assert.Contains("--reporter=json", step, StringComparison.Ordinal);
        Assert.Contains("\"--outputFile.json={vitestreport}\"", step, StringComparison.Ordinal);
        Assert.Contains(".Replace('{vitestreport}'", ReadScript(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_RUNNER_report_line_is_in_the_script_after_the_DOTNET_line_and_before_the_CHECKS_line()
    {
        var script = ReadScript();

        var dotnetLine = script.IndexOf("'DOTNET passed={0}", StringComparison.Ordinal);
        var runnerLine = script.IndexOf("'RUNNER {0} passed={1} failed={2} skipped={3}'", StringComparison.Ordinal);
        var checksLine = script.IndexOf("'CHECKS runs={0}", StringComparison.Ordinal);
        Assert.True(dotnetLine >= 0 && dotnetLine < runnerLine && runnerLine < checksLine, "the RUNNER report line must be in the script after the DOTNET line and before the CHECKS line.");
    }

    [Fact]
    public void The_allowed_skip_reasons_are_one_list_and_the_edge_runner_has_its_step_in_the_table()
    {
        var script = ReadScript();

        Assert.Single(Regex.Matches(script, Regex.Escape("$allowedSkipReasons = @('-NoDesktop')")));
        Assert.Contains("'npm-test-edge' = 'vitest-edge'", script, StringComparison.Ordinal);
        // Ticket 4.8: the step npm-test-edge is in the table of the steps, so the gate writes vitest-edge.jsonl and prints the RUNNER vitest-edge line (the self-test case all-pass proves both).
        Assert.Single(StepLines(), line => line.Contains("Name = 'npm-test-edge'", StringComparison.Ordinal));
    }

    // Ticket 3.21 (tools/adr-gate-nodesktop-skips-headless-edge-cases.md, "Potykacz"): the list $deferredEdgeCases of tools/check-checks-module.ps1 held the Edge cases that the gate did not run (DW-409) until ticket 4.7; it is an empty literal now.
    // Ticket 4.7 emptied it (the literal @()); the trip wire below guards the step npm-test-edge, which ticket 4.8 put into the table.
    // When the step npm-test-edge is in the table of the gate, the Edge cases run there (AD-19: each SKIP of an Edge case is a FAIL), so the list must be empty.
    // The problem text, or null when the list and the table agree.
    private static string? DeferredListProblem(string[] stepLines, string checkText)
    {
        // The list in one line (@()) or in lines, the closing bracket at the end of the literal: no bracket is in a name.
        var literal = Regex.Match(checkText, @"(?m)^\$deferredEdgeCases = @\(([^)]*)\)");
        if (!literal.Success)
        {
            return "the list $deferredEdgeCases is not in tools/check-checks-module.ps1";
        }

        var names = Regex.Matches(literal.Groups[1].Value, "'([^']+)'").Select(match => match.Groups[1].Value).ToArray();
        var edgeStepInTable = stepLines.Any(line => line.Contains("Name = 'npm-test-edge'", StringComparison.Ordinal));
        if (edgeStepInTable && names.Length > 0)
        {
            return "the step npm-test-edge is in the table of the gate, but the list $deferredEdgeCases of tools/check-checks-module.ps1 still has "
                + names.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + " name(s) (" + string.Join(", ", names)
                + "); AD-19: each SKIP of an Edge case is a FAIL, so empty the list (tools/adr-gate-nodesktop-skips-headless-edge-cases.md).";
        }

        return null;
    }

    [Fact]
    public void The_deferred_list_of_check_checks_module_agrees_with_the_table_of_the_gate()
    {
        var checkPath = Path.Combine(FindRepoRoot(), "tools", "check-checks-module.ps1");
        Assert.True(File.Exists(checkPath), "tools/check-checks-module.ps1 must exist.");

        Assert.Null(DeferredListProblem(StepLines(), File.ReadAllText(checkPath)));
    }

    [Theory]
    [InlineData("l3-and-names", true, "$deferredEdgeCases = @(\n    'fetch-interceptor-live-cleanup'\n)\n", true)]
    [InlineData("l3-and-empty-list", true, "$deferredEdgeCases = @(\n)\n", false)]
    [InlineData("l3-and-empty-list-in-one-line", true, "$deferredEdgeCases = @()\n", false)]
    [InlineData("no-l3-and-names", false, "$deferredEdgeCases = @(\n    'fetch-interceptor-live-cleanup'\n)\n", false)]
    [InlineData("no-literal", true, "$desktopCases = @(\n    'save-evidence-record'\n)\n", true)]
    public void The_deferred_list_trip_wire_fails_for_an_Edge_step_with_names_and_for_no_list(string scenario, bool edgeStepInTable, string checkText, bool expectProblem)
    {
        var stepLines = edgeStepInTable
            ? new[] { "    [pscustomobject]@{ Name = 'npm-test-edge'; Tool = 'npm'; Args = 'run test:edge' }" }
            : new[] { "    [pscustomobject]@{ Name = 'npm-test'; Tool = 'npm'; Args = 'test' }" };

        var problem = DeferredListProblem(stepLines, checkText);

        Assert.True((problem is not null) == expectProblem, scenario + ": expected " + (expectProblem ? "a problem" : "no problem") + ", got " + (problem ?? "none") + ".");
    }

    [Fact]
    public void The_script_is_plain_ASCII_because_Windows_PowerShell_reads_a_file_without_a_BOM_as_ANSI()
    {
        var bytes = File.ReadAllBytes(ScriptPath());

        var firstNonAscii = Array.FindIndex(bytes, value => value > 0x7F);
        Assert.True(firstNonAscii < 0, $"tools/run-gates.ps1 must be ASCII only, but byte {firstNonAscii} is not.");
    }

    [Fact]
    public void The_script_starts_no_app_no_browser_and_no_live_check()
    {
        var script = ReadScript();

        foreach (var forbidden in new[] { "msedge", "MediaStation.exe", "MediaStation.App.exe" })
        {
            Assert.DoesNotContain(forbidden, script, StringComparison.OrdinalIgnoreCase);
        }

        // The runner of the self-tests is the one script of the tools folder that the gate may name with its extension (ticket 2.5). The pure checks (ticket 2.6)
        // are named only in the table $pureCheckTable, without the extension, and the gate builds the file name at run time.
        var withoutRunner = script.Replace("run-all-check-selftests.ps1", string.Empty, StringComparison.Ordinal);
        Assert.False(Regex.IsMatch(withoutRunner, @"check-[A-Za-z0-9-]+\.ps1"), "the gate must not call a tools/check-*.ps1 live check.");
    }

    [Fact]
    public void Exactly_one_step_runs_the_self_test_runner_in_the_gate_host_with_an_output_folder_and_no_list_of_checks()
    {
        var runnerSteps = StepLines().Where(line => line.Contains("run-all-check-selftests.ps1", StringComparison.Ordinal)).ToArray();

        var step = Assert.Single(runnerSteps);
        Assert.Contains("Name = 'selftests'", step, StringComparison.Ordinal);
        Assert.Contains("Tool = 'shell'", step, StringComparison.Ordinal);
        Assert.Contains("-OutputDir", step, StringComparison.Ordinal);
        Assert.DoesNotContain("-ToolsDir", step, StringComparison.Ordinal);
    }

    [Fact]
    public void The_self_test_of_the_gate_does_not_call_the_self_test_runner_and_the_DW_217_line_is_in_the_script()
    {
        var script = ReadScript();

        var start = script.IndexOf("function Invoke-SelfTest", StringComparison.Ordinal);
        Assert.True(start >= 0, "function Invoke-SelfTest must be in the script.");
        var functionEnd = script.IndexOf("\nfunction ", start + 1, StringComparison.Ordinal);
        var mainEnd = script.IndexOf("\nif ($SelfTest)", start + 1, StringComparison.Ordinal);
        var end = new[] { functionEnd, mainEnd }.Where(index => index > start).DefaultIfEmpty(script.Length).Min();
        Assert.DoesNotContain("run-all-check-selftests", script[start..end], StringComparison.Ordinal);
        Assert.Contains("'info: title id not applicable: node is not available'", script, StringComparison.Ordinal);
    }

    [Fact]
    public void The_pure_check_table_has_the_seven_checks_in_their_order_and_only_the_first_takes_NoDesktop()
    {
        var rows = ReadScript().Split('\n').Where(line => line.Contains("[pscustomobject]@{ Check = '", StringComparison.Ordinal)).ToArray();

        var names = rows.Select(line => Regex.Match(line, "Check = '([^']+)'").Groups[1].Value).ToArray();
        Assert.True(ExpectedPureChecks.SequenceEqual(names), $"the pure checks must be {string.Join(", ", ExpectedPureChecks)} in this order, but the table has {string.Join(", ", names)}.");
        foreach (var row in rows)
        {
            Assert.DoesNotContain("Tool = '", row, StringComparison.Ordinal);
            Assert.DoesNotContain("Name = '", row, StringComparison.Ordinal);
            var arguments = Regex.Match(row, "Args = '([^']*)'").Groups[1].Value;
            var expected = row.Contains("Check = 'check-checks-module'", StringComparison.Ordinal) ? "-NoDesktop" : string.Empty;
            Assert.True(arguments == expected, $"the arguments of this row must be '{expected}': {row.Trim()}");
        }
    }

    [Fact]
    public void The_CHECKS_report_line_is_in_the_script_after_the_DOTNET_line()
    {
        var script = ReadScript();

        var dotnetLine = script.IndexOf("'DOTNET passed={0}", StringComparison.Ordinal);
        var checksLine = script.IndexOf("'CHECKS runs={0} failed={1} desktopExcluded={2} deferred={3}'", StringComparison.Ordinal);
        Assert.True(dotnetLine >= 0 && checksLine > dotnetLine, "the CHECKS report line must be in the script after the DOTNET line.");
    }

    [Fact]
    public void Only_Initialize_GateLogDir_deletes_the_log_folder_and_it_never_deletes_a_folder_without_the_marker()
    {
        var script = ReadScript();

        Assert.Single(Regex.Matches(script, Regex.Escape("$logDirMarker = '.gate-logdir'")));
        Assert.Single(Regex.Matches(script, @"(?m)^function Initialize-GateLogDir\b"));
        var body = FunctionBody(script, "Initialize-GateLogDir");
        var foreignReturn = body.IndexOf("if (-not $hasMarker -and $children.Count -gt 0) {", StringComparison.Ordinal);
        var markerBranch = body.IndexOf("if ($hasMarker) {", StringComparison.Ordinal);
        var firstRemove = body.IndexOf("Remove-Item", StringComparison.Ordinal);
        Assert.True(foreignReturn >= 0 && markerBranch > foreignReturn, "the check 'no marker and not empty: return' must come before the branch 'if ($hasMarker)'.");
        var returnAt = body.IndexOf("return (", foreignReturn, StringComparison.Ordinal);
        Assert.True(returnAt > foreignReturn && returnAt < markerBranch, "the check 'no marker and not empty' must return the reason.");
        Assert.True(firstRemove > markerBranch, "the first Remove-Item must be inside the branch 'if ($hasMarker)', after the check that returns for a folder without the marker.");
        foreach (Match remove in Regex.Matches(body, "Remove-Item"))
        {
            Assert.True(remove.Index > markerBranch, "every Remove-Item must be inside the branch 'if ($hasMarker)'.");
            var line = body[remove.Index..].Split('\n')[0];
            Assert.Contains("-ErrorAction Stop", line, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_main_body_makes_the_log_folder_once_under_the_mutex_and_deletes_nothing_itself()
    {
        var script = ReadScript();

        var mainStart = script.IndexOf("\nif ($SelfTest) { exit (Invoke-SelfTest) }", StringComparison.Ordinal);
        Assert.True(mainStart >= 0, "the call of Invoke-SelfTest must be in the script.");
        var main = script[mainStart..];
        Assert.DoesNotContain("Remove-Item", main, StringComparison.Ordinal);
        var held = main.IndexOf("$held =", StringComparison.Ordinal);
        var call = Assert.Single(Regex.Matches(main, Regex.Escape("Initialize-GateLogDir -Path $LogDir")));
        var steps = main.IndexOf("Get-GateSteps -TrxDir", StringComparison.Ordinal);
        Assert.True(held >= 0 && held < call.Index && call.Index < steps, "Initialize-GateLogDir -Path $LogDir must be called after $held = (under the mutex) and before Get-GateSteps.");
        Assert.Contains("-Name 'gate-logdir'", main, StringComparison.Ordinal);
    }

    [Fact]
    public void The_shell_bundle_step_runs_npm_run_build_shell_in_web_after_npm_contracts_and_has_a_self_test_case()
    {
        // Ticket 3.23 (AD-20, "Bundle shella w bramce"): a Debug build only runs the typecheck, so the gate builds the bundle of the shell that a release publishes.
        var lines = StepLines();
        var row = Assert.Single(lines, line => line.Contains("Name = 'npm-build-shell'", StringComparison.Ordinal));
        Assert.Contains("Tool = 'npm'", row, StringComparison.Ordinal);
        Assert.Contains("Dir = 'web'", row, StringComparison.Ordinal);
        Assert.Contains("Args = 'run build:shell'", row, StringComparison.Ordinal);

        var contractsIndex = Array.FindIndex(lines, line => line.Contains("Name = 'npm-contracts'", StringComparison.Ordinal));
        Assert.True(contractsIndex >= 0, "the step npm-contracts must be in the table.");
        Assert.Equal(contractsIndex + 1, Array.IndexOf(lines, row));

        Assert.Single(Regex.Matches(ReadScript(), Regex.Escape("Name = 'build-shell-fail'")));
    }

    [Fact]
    public void The_self_test_has_the_cases_of_the_log_folder()
    {
        var script = ReadScript();

        foreach (var name in new[] { "logdir-stale", "logdir-empty", "logdir-foreign", "logdir-locked", "logdir-unreadable", "logdir-file", "logdir-mutex", "logdir-runner-temp" })
        {
            Assert.Single(Regex.Matches(script, Regex.Escape($"Name = '{name}'")));
        }
    }

    // Backlog-37 (AD-20, "Czas bramki", DW-410): the time of the step on the runner of the CI run 48989339342, attempt 2 (job 150704529165), in seconds. A pure check has no value: the test takes 0 for it, the worst case.
    private static readonly Dictionary<string, double> RunnerSeconds = new(StringComparer.Ordinal)
    {
        ["dotnet-test"] = 558.3,
        ["dotnet-list-desktop"] = 4.1,
        ["npm-ci"] = 8.1,
        ["npm-contracts"] = 6.0,
        ["npm-build-shell"] = 7.1,
        ["npm-typecheck"] = 6.0,
        ["npm-test"] = 58.7,
        ["npm-test-edge"] = 302.2,
        ["selftests"] = 706.9,
        ["coverage-map"] = 8.6,
    };

    [Fact]
    public void Every_step_has_its_own_time_limit_and_the_default_upper_bound_keeps_the_timeout_of_the_job_minus_30_minutes()
    {
        var script = ReadScript();
        var limits = StepLines().Concat(ReadScript().Split('\n').Where(line => line.Contains("[pscustomobject]@{ Check = '", StringComparison.Ordinal)))
            .Select(line => (Name: Regex.Match(line, "(?:Name|Check) = '([^']+)'").Groups[1].Value, Limit: Regex.Match(line, @"LimitMinutes = (\d+(?:\.\d+)?) \}")))
            .ToArray();

        // 10 steps and 7 pure checks, each one with a limit in (0, 30]: the default bound is 30 min, and the rule of AD-20 allows at most the timeout of the job minus 30 min (60 min at the 90 min of backlog-38, DW-410).
        Assert.Equal(ExpectedSteps.Length + ExpectedPureChecks.Length, limits.Length);
        foreach (var (name, limit) in limits)
        {
            Assert.True(limit.Success, $"the row {name} has no LimitMinutes.");
            var minutes = double.Parse(limit.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(minutes is > 0 and <= 30, $"the limit of {name} is {minutes} min; it must be above 0 and at most 30.");
        }

        // The upper bound (the parameter) is at most the timeout of each workflow minus 30 (backlog-38: both workflows have 90 min, so the rule allows up to 60 min and the bound stays 30), and the limit of a step is the smaller of the row and the parameter.
        var bound = double.Parse(Regex.Match(script, @"\[double\]\$StepTimeoutMinutes = (\d+(?:\.\d+)?),").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        foreach (var workflow in new[] { "ci.yml", "release.yml" })
        {
            var timeout = TimeoutMinutesOf(workflow);
            Assert.True(bound <= timeout - 30, $"-StepTimeoutMinutes defaults to {bound}, but {workflow} has timeout-minutes {timeout}: the bound must be at most {timeout - 30} (AD-20).");
            Assert.True(timeout == 90, $"{workflow} has timeout-minutes {timeout}; the user decision of 2026-12-13 (backlog-38) is 90.");
        }

        Assert.Contains("$limitMinutes = [Math]::Min([double]$Step.LimitMinutes, $StepTimeoutMinutes)", script, StringComparison.Ordinal);
    }

    [Fact]
    public void The_step_selftests_has_a_time_limit_of_30_min()
    {
        // Backlog-61 (DW-535): on a loaded ALDER the gate stopped the step at 25 min with no failed check.
        // The limit in use is the smaller of the row and -StepTimeoutMinutes, so the default of the parameter must be 30 too.
        var row = Assert.Single(StepLines(), line => line.Contains("Name = 'selftests'", StringComparison.Ordinal));

        Assert.Equal("30", Regex.Match(row, @"LimitMinutes = (\d+(?:\.\d+)?) \}").Groups[1].Value);
        Assert.Equal("30", Regex.Match(ReadScript(), @"\[double\]\$StepTimeoutMinutes = (\d+(?:\.\d+)?),").Groups[1].Value);
    }

    [Fact]
    public void A_gate_with_one_hung_step_ends_before_the_timeout_of_the_job_on_the_runner_of_the_CI_run_48989339342()
    {
        // The timeout of the job is read from both workflows (the smaller value; the other test pins it at 90 min, backlog-38).
        // The worst step is selftests: 54 + 2206 + (1800 - 706.9 + 15) = 3368.1 s, about 56 min.
        var worst = WorstGateSecondsOnTheRunner(1);
        var jobSeconds = JobTimeoutSeconds();

        Assert.Equal(3368, Math.Round(worst));
        Assert.True(worst < jobSeconds, $"one hung step would end the gate after {worst:0} s on the runner; the job has {jobSeconds} s.");
    }

    [Fact]
    public void A_gate_with_two_hung_steps_ends_before_the_timeout_of_the_job_on_the_runner_of_the_CI_run_48989339342()
    {
        // DW-493, backlog-38: the two worst steps (selftests 1800 s limit, dotnet-test 1200 s limit) hang one after the other: 54 + 2206 + (1800 - 706.9 + 15) + (1200 - 558.3 + 15) = 4024.8 s, about 67.1 min.
        // That is more than the 3600 s of the earlier job limit of 60 min and less than the 5400 s of 90 min. The test reads the limit of the job from both workflows.
        var worst = WorstGateSecondsOnTheRunner(2);
        var jobSeconds = JobTimeoutSeconds();

        Assert.Equal(4025, Math.Round(worst));
        Assert.True(worst < jobSeconds, $"two hung steps would end the gate after {worst:0} s on the runner; the job has {jobSeconds} s.");
    }

    private static int TimeoutMinutesOf(string workflow)
    {
        var text = File.ReadAllText(Path.Combine(FindRepoRoot(), ".github", "workflows", workflow));
        return int.Parse(Regex.Match(text, @"(?m)^    timeout-minutes: (\d+)\s*$").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    // The timeout of the job in seconds: the smaller value of ci.yml and release.yml.
    private static int JobTimeoutSeconds() => new[] { "ci.yml", "release.yml" }.Min(TimeoutMinutesOf) * 60;

    // The rule of the plan of backlog-37: the time before the gate (54 s), the gate of the run (2206 s), and for each hung step the time that it still takes up to its limit instead of its own time, plus 15 s
    // to stop the process tree. The worst steps are the ones with the most seconds between their limit and their time on the runner.
    private static double WorstGateSecondsOnTheRunner(int hungSteps)
    {
        const double beforeGate = 54;
        const double gate = 2206;
        const double stopTree = 15;
        var rows = StepLines().Concat(ReadScript().Split('\n').Where(line => line.Contains("[pscustomobject]@{ Check = '", StringComparison.Ordinal)))
            .Select(line => (Name: Regex.Match(line, "(?:Name|Check) = '([^']+)'").Groups[1].Value, Limit: double.Parse(Regex.Match(line, @"LimitMinutes = (\d+(?:\.\d+)?) \}").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)))
            .ToArray();

        var extra = rows.Select(row => (row.Limit * 60) - RunnerSeconds.GetValueOrDefault(row.Name, 0) + stopTree)
            .OrderByDescending(seconds => seconds)
            .Take(hungSteps)
            .Sum();
        return beforeGate + gate + extra;
    }

    [Fact]
    public void The_default_folder_of_logs_is_under_RUNNER_TEMP_on_a_runner_and_stays_in_TEMP_on_the_development_PC()
    {
        var script = ReadScript();

        // Backlog-37 (AD-20, DW-416): the folder that ci.yml and release.yml upload (the rule Artifact of their tests reads the path runner.temp/mediastation-gate/<ref>).
        Assert.Single(Regex.Matches(script, Regex.Escape("Join-Path $env:RUNNER_TEMP ('mediastation-gate\\' + $Ref)")));
        Assert.Single(Regex.Matches(script, Regex.Escape("Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-briefs\\' + $Ref + '-gate')")));
        var mainStart = script.IndexOf("\nif ($SelfTest) { exit (Invoke-SelfTest) }", StringComparison.Ordinal);
        Assert.True(script.IndexOf("$env:RUNNER_TEMP", mainStart, StringComparison.Ordinal) > mainStart, "the default folder must be chosen in the main body, after the exit of -SelfTest.");
    }

    // The text of one function of the script: from its line to the line of the next function.
    private static string FunctionBody(string script, string name)
    {
        var start = script.IndexOf($"function {name}", StringComparison.Ordinal);
        Assert.True(start >= 0, $"function {name} must be in the script.");
        var end = script.IndexOf("\nfunction ", start + 1, StringComparison.Ordinal);
        return end > start ? script[start..end] : script[start..];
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
