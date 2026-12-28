using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace MediaStation.Core.Tests;

/// <summary>
/// Backlog-67 (AD-20): <c>tools/process-pool.ps1</c>, the pool that runs the children of the gate and of the self-test runner at once. Each case runs a
/// script in Windows PowerShell 5.1 and in pwsh 7. The children of the pool are small PowerShell processes; a case that needs two of them to run at once
/// makes them wait for each other, so it does not depend on the time or on the number of processors.
/// </summary>
public class ProcessPoolScriptTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(3);

    // The start of each case script: the pool, a run of a PowerShell child with a script of its own, and the lines of its output.
    private const string Preamble = """
        param([string]$Root, [string]$Work)
        $ErrorActionPreference = 'Continue'
        . (Join-Path $Root 'tools\process-pool.ps1')
        $shell = (Get-Process -Id $PID).Path
        $w = $Work.Replace("'", "''")
        function ConvertTo-Arguments { param([string]$Text) return '-NoProfile -NonInteractive -EncodedCommand ' + [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($Text)) }
        function New-Run {
            param([string]$Name, [string]$Text, [double]$Limit = 2, [string]$Group = '')
            return [pscustomobject]@{ FilePath = $shell; ArgumentList = (ConvertTo-Arguments -Text $Text.Replace('__W__', $w)); OutPath = (Join-Path $Work "$Name.out"); ErrPath = (Join-Path $Work "$Name.err"); LimitMinutes = $Limit; Group = $Group }
        }
        function Get-Lines { param([string]$Name) return @((Read-SharedText -Path (Join-Path $Work "$Name.out")) -split "`r?`n" | Where-Object { $_ -ne '' }) -join ',' }
        # The text of a child that writes the signal <name> and waits for the signal <other>: exit 3 when it does not come.
        function Get-Meeting {
            param([string]$Name, [string]$Other)
            return "Set-Content -LiteralPath '__W__\signal-$Name' -Value x; `$until = (Get-Date).AddSeconds(60); while (-not (Test-Path -LiteralPath '__W__\signal-$Other') -and (Get-Date) -lt `$until) { Start-Sleep -Milliseconds 100 }; if (-not (Test-Path -LiteralPath '__W__\signal-$Other')) { exit 3 }"
        }

        """;

    // The functions and variables of tools/run-gates.ps1 (the statements above its -SelfTest line), without running the gate.
    private const string GateLoader = """
        $ast = [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $Root 'tools\run-gates.ps1'), [ref]$null, [ref]$null)
        foreach ($statement in $ast.EndBlock.Statements) {
            if ($statement -is [System.Management.Automation.Language.IfStatementAst] -and $statement.Clauses[0].Item1.Extent.Text -ceq '$SelfTest') { break }
            if ($statement -is [System.Management.Automation.Language.AssignmentStatementAst] -and $statement.Left.Extent.Text -ceq '$repoRoot') { continue }
            if ($statement -is [System.Management.Automation.Language.FunctionDefinitionAst] -or $statement -is [System.Management.Automation.Language.AssignmentStatementAst]) { . ([scriptblock]::Create($statement.Extent.Text)) }
        }
        $repoRoot = $Root
        $StubCase = ''
        $StepTimeoutMinutes = 30

        """;

    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void The_limit_is_half_of_the_processors_and_the_variable_can_only_lower_it(string host)
    {
        var lines = RunCase(host, """
            foreach ($processors in 20, 4, 2, 1) { "LIMIT $processors $(Get-ParallelLimit -Processors $processors -Override '')" }
            foreach ($value in '1', '3', '10', '11', '0', '-2', 'x', '') { "OVERRIDE [$value] $(Get-ParallelLimit -Processors 20 -Override $value)" }
            $env:MS_GATE_PARALLEL = '3'
            "VARIABLE $(Get-ParallelLimit -Processors 20)"
            """);

        Assert.Equal(
            new[]
            {
                "LIMIT 20 10", "LIMIT 4 2", "LIMIT 2 1", "LIMIT 1 1",
                "OVERRIDE [1] 1", "OVERRIDE [3] 3", "OVERRIDE [10] 10", "OVERRIDE [11] 10", "OVERRIDE [0] 10", "OVERRIDE [-2] 10", "OVERRIDE [x] 10", "OVERRIDE [] 10",
                "VARIABLE 3",
            },
            lines);
    }

    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void At_most_the_limit_of_runs_is_live_at_once_each_output_is_its_own_and_only_a_pool_of_more_runs_lowers_the_parallelism_of_its_children(string host)
    {
        var lines = RunCase(host, """
            $runs = @(foreach ($n in 0..5) {
                $text = "Set-Content -LiteralPath '__W__\live-$n' -Value x; Write-Output 'start $n'; "
                if ($n -lt 2) { $text += (Get-Meeting -Name "$n" -Other "$(1 - $n)") + '; ' }
                $text += "Start-Sleep -Milliseconds 300; Write-Output ('live ' + @(Get-ChildItem -LiteralPath '__W__' -Filter 'live-*').Count); Write-Output ('env ' + `$env:MS_GATE_PARALLEL + ' ' + `$env:VITEST_MAX_WORKERS); Remove-Item -LiteralPath '__W__\live-$n'; Write-Output 'end $n'"
                New-Run -Name "r$n" -Text $text
            })
            $env:MS_GATE_PARALLEL = '7'
            $results = @(Invoke-ProcessPool -Runs $runs -Limit 2)
            "RESULTS $(($results | ForEach-Object { '{0}:{1}' -f $_.Index, $_.Code }) -join ' ')"
            foreach ($n in 0..5) { "OUT $(Get-Lines -Name "r$n")" }
            "PARENT [$env:MS_GATE_PARALLEL] [$env:VITEST_MAX_WORKERS]"
            $single = @(Invoke-ProcessPool -Runs @(New-Run -Name 'single' -Text "Write-Output ('env ' + `$env:MS_GATE_PARALLEL + ' ' + `$env:VITEST_MAX_WORKERS)") -Limit 2)
            "SINGLE $($single[0].Code) $(Get-Lines -Name 'single')"
            """);

        Assert.Equal(9, lines.Length);
        Assert.Equal("RESULTS 0:0 1:0 2:0 3:0 4:0 5:0", lines[0]);
        for (var n = 0; n < 6; n++)
        {
            Assert.Matches($"^OUT start {n},live [12],env 1 1,end {n}$", lines[n + 1]);
        }

        Assert.Equal("PARENT [7] []", lines[7]);
        Assert.Equal("SINGLE 0 env 7", lines[8]);
    }

    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void Two_runs_of_one_group_never_run_at_once_and_a_run_of_another_group_runs_beside_them(string host)
    {
        var lines = RunCase(host, """
            $runs = @(foreach ($n in 0..2) {
                $text = "Set-Content -LiteralPath '__W__\grouped-$n' -Value x; "
                if ($n -eq 0) { $text += (Get-Meeting -Name 'grouped' -Other 'free') + '; ' }
                $text += "Start-Sleep -Milliseconds 300; Write-Output ('live ' + @(Get-ChildItem -LiteralPath '__W__' -Filter 'grouped-*').Count); Remove-Item -LiteralPath '__W__\grouped-$n'"
                New-Run -Name "g$n" -Text $text -Group 'shared'
            })
            $runs += New-Run -Name 'free' -Text (Get-Meeting -Name 'free' -Other 'grouped')
            $results = @(Invoke-ProcessPool -Runs $runs -Limit 4)
            "RESULTS $(($results | ForEach-Object { '{0}:{1}' -f $_.Index, $_.Code }) -join ' ')"
            foreach ($n in 0..2) { "OUT $(Get-Lines -Name "g$n")" }
            """);

        Assert.Equal(new[] { "RESULTS 0:0 1:0 2:0 3:0", "OUT live 1", "OUT live 1", "OUT live 1" }, lines);
    }

    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void The_results_come_in_the_order_of_the_list_also_when_the_runs_start_from_the_end_or_the_first_one_ends_last(string host)
    {
        var lines = RunCase(host, """
            $runs = @(foreach ($n in 0..2) { New-Run -Name "r$n" -Text "Add-Content -LiteralPath '__W__\order.txt' -Value $n" })
            "RESULTS $(@(Invoke-ProcessPool -Runs $runs -Limit 1 -StartFromEnd | ForEach-Object { $_.Index }) -join ' ')"
            "STARTED $(@(Get-Content -LiteralPath (Join-Path $Work 'order.txt')) -join ' ')"
            $slow = @(
                (New-Run -Name 'first' -Text (Get-Meeting -Name 'first' -Other 'last')),
                (New-Run -Name 'middle' -Text 'exit 0'),
                (New-Run -Name 'last' -Text "Set-Content -LiteralPath '__W__\signal-last' -Value x"))
            "SLOWFIRST $(@(Invoke-ProcessPool -Runs $slow -Limit 3 | ForEach-Object { '{0}:{1}' -f $_.Index, $_.Code }) -join ' ')"
            """);

        Assert.Equal(new[] { "RESULTS 0 1 2", "STARTED 2 1 0", "SLOWFIRST 0:0 1:0 2:0" }, lines);
    }

    // A process can read as ended before it has its end time (the year 1601); the time of a run is never below 0.
    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void The_time_of_a_run_is_never_below_zero_also_when_the_process_has_no_end_time_yet(string host)
    {
        var lines = RunCase(host, """
            $start = [datetime]'2026-01-01 10:00:00'
            "ENDED $(Get-RunSeconds -Started $start -Ended $start.AddSeconds(3) -Elapsed 9)"
            "NOEND $(Get-RunSeconds -Started $start -Ended ([datetime]::FromFileTime(0)) -Elapsed 2.5)"
            $runs = @(foreach ($n in 1..60) { [pscustomobject]@{ FilePath = $env:ComSpec; ArgumentList = '/c exit 0'; OutPath = (Join-Path $Work "c$n.out"); ErrPath = (Join-Path $Work "c$n.err"); LimitMinutes = 2 } })
            $watch = [System.Diagnostics.Stopwatch]::StartNew()
            $results = @(Invoke-ProcessPool -Runs $runs -Limit 8)
            $wall = $watch.Elapsed.TotalSeconds
            "SHORT $($results.Count) $(@($results | Where-Object { $_.Ok -and $_.Seconds -ge 0 -and $_.Seconds -le $wall }).Count)"
            """);

        Assert.Equal(new[] { "ENDED 3", "NOEND 2.5", "SHORT 60 60" }, lines);
    }

    // The cases that wait for the limit of a run are a class of their own, so that xUnit runs them beside the other cases and the step dotnet-test does
    // not get longer.
    public sealed class Limits
    {
        // REQ-10: the output file of a timed out run is held by a grandchild whose parent has ended, so the list of processes does not lead to it.
        [Theory]
        [InlineData("powershell")]
        [InlineData("pwsh")]
        public void A_run_past_its_limit_is_stopped_with_its_orphan_grandchild_and_the_next_run_goes_on(string host)
        {
            var lines = RunCase(host, """
                $grandchild = ConvertTo-Arguments -Text 'Start-Sleep -Seconds 120'
                $middle = ConvertTo-Arguments -Text ("`$g = Start-Process -FilePath '$shell' -ArgumentList '$grandchild' -NoNewWindow -PassThru; Set-Content -LiteralPath '$w\grandchild.pid' -Value `$g.Id")
                $text = "[Console]::Out.WriteLine('partial line'); [Console]::Out.Flush(); `$m = Start-Process -FilePath '$shell' -ArgumentList '$middle' -NoNewWindow -PassThru; `$m.WaitForExit(); Start-Sleep -Seconds 120"
                $results = @(Invoke-ProcessPool -Runs @((New-Run -Name 'hang' -Text $text -Limit 0.5), (New-Run -Name 'next' -Text 'exit 0')) -Limit 1)
                "HANG started=$($results[0].Started) ok=$($results[0].Ok) timedOut=$($results[0].TimedOut) code=$($results[0].Code)"
                "NEXT ok=$($results[1].Ok)"
                "OUT $(Get-Lines -Name 'hang')"
                $pidPath = Join-Path $Work 'grandchild.pid'
                if (-not (Test-Path -LiteralPath $pidPath)) { 'ORPHAN not started' }
                else {
                    $id = [int](Get-Content -LiteralPath $pidPath)
                    $until = (Get-Date).AddSeconds(10)
                    while ($null -ne (Get-Process -Id $id -ErrorAction SilentlyContinue) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 100 }
                    if ($null -eq (Get-Process -Id $id -ErrorAction SilentlyContinue)) { 'ORPHAN gone' } else { Stop-Process -Id $id -Force; 'ORPHAN alive' }
                }
                # A file that a process holds open for a write can still be read.
                $heldPath = Join-Path $Work 'held.txt'
                $holder = New-Object System.IO.FileStream($heldPath, 'Create', 'Write', 'ReadWrite')
                try { $holder.Write([byte[]](97, 98, 99), 0, 3); $holder.Flush(); "HELD $(Read-SharedText -Path $heldPath)" }
                finally { $holder.Dispose() }
                "MISSING [$(Read-SharedText -Path (Join-Path $Work 'no-such.txt'))]"
                """);

            Assert.Equal(
                new[] { "HANG started=True ok=False timedOut=True code=-1", "NEXT ok=True", "OUT partial line", "ORPHAN gone", "HELD abc", "MISSING []" },
                lines);
        }

        [Theory]
        [InlineData("powershell")]
        [InlineData("pwsh")]
        public void A_run_that_does_not_start_is_a_result_and_the_limit_of_a_run_counts_from_the_start_of_its_process(string host)
        {
            // Four runs of 8 s each, one at a time, with a limit of 30 s: together they are longer than the limit, and each has a wide margin under load.
            var lines = RunCase(host, """
                $bad = New-Run -Name 'bad' -Text 'exit 0'
                $bad.FilePath = Join-Path $Work 'no-such.exe'
                $slow = @(foreach ($n in 1..4) { New-Run -Name "s$n" -Text 'Start-Sleep -Seconds 8' -Limit 0.5 })
                $watch = [System.Diagnostics.Stopwatch]::StartNew()
                $results = @(Invoke-ProcessPool -Runs (@($bad) + $slow) -Limit 1)
                "BAD started=$($results[0].Started) ok=$($results[0].Ok) reason=$($results[0].StartError -ne '')"
                "SLOW $(@($results | Select-Object -Skip 1 | ForEach-Object { $_.Ok }) -join ' ')"
                "LONGER $($watch.Elapsed.TotalSeconds -gt 30)"
                """);

            Assert.Equal(new[] { "BAD started=False ok=False reason=True", "SLOW True True True True", "LONGER True" }, lines);
        }

        // REQ-10: without a job object (its type did not compile) the list of processes stops the tree of a run past its limit.
        [Theory]
        [InlineData("powershell")]
        [InlineData("pwsh")]
        public void Without_a_job_object_the_limit_still_stops_the_run_and_its_child(string host)
        {
            var lines = RunCase(host, """
                function Initialize-ProcessJobType { return $false }
                $child = ConvertTo-Arguments -Text 'Start-Sleep -Seconds 120'
                $text = "`$c = Start-Process -FilePath '$shell' -ArgumentList '$child' -NoNewWindow -PassThru; Set-Content -LiteralPath '__W__\child.pid' -Value `$c.Id; Start-Sleep -Seconds 120"
                $results = @(Invoke-ProcessPool -Runs @(New-Run -Name 'hang' -Text $text -Limit 0.5))
                "HANG ok=$($results[0].Ok) timedOut=$($results[0].TimedOut) code=$($results[0].Code)"
                $pidPath = Join-Path $Work 'child.pid'
                if (-not (Test-Path -LiteralPath $pidPath)) { 'CHILD not started' }
                else {
                    $id = [int](Get-Content -LiteralPath $pidPath)
                    $until = (Get-Date).AddSeconds(10)
                    while ($null -ne (Get-Process -Id $id -ErrorAction SilentlyContinue) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 100 }
                    if ($null -eq (Get-Process -Id $id -ErrorAction SilentlyContinue)) { 'CHILD gone' } else { Stop-Process -Id $id -Force; 'CHILD alive' }
                }
                """);

            Assert.Equal(new[] { "HANG ok=False timedOut=True code=-1", "CHILD gone" }, lines);
        }
    }

    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void A_caller_that_stops_in_the_middle_leaves_no_child_of_the_pool(string host)
    {
        var lines = RunCase(host, """
            $first = New-Run -Name 'first' -Text "`$until = (Get-Date).AddSeconds(60); while (-not (Test-Path -LiteralPath '__W__\long.pid') -and (Get-Date) -lt `$until) { Start-Sleep -Milliseconds 100 }"
            $long = New-Run -Name 'long' -Text "Set-Content -LiteralPath '__W__\long.tmp' -Value `$PID; Rename-Item -LiteralPath '__W__\long.tmp' -NewName 'long.pid'; Start-Sleep -Seconds 120"
            try { Invoke-ProcessPool -Runs @($first, $long) -Limit 2 | ForEach-Object { throw 'stop here' } }
            catch { "CAUGHT $($_.Exception.Message)" }
            $id = [int](Get-Content -LiteralPath (Join-Path $Work 'long.pid'))
            $until = (Get-Date).AddSeconds(10)
            while ($null -ne (Get-Process -Id $id -ErrorAction SilentlyContinue) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 100 }
            if ($null -eq (Get-Process -Id $id -ErrorAction SilentlyContinue)) { 'CHILD gone' } else { Stop-Process -Id $id -Force; 'CHILD alive' }
            """);

        Assert.Equal(new[] { "CAUGHT stop here", "CHILD gone" }, lines);
    }

    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void The_self_test_runner_reports_its_runs_in_the_order_of_its_list_also_when_the_first_one_ends_last(string host)
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "check-a.ps1"), "param([switch]$SelfTest)\r\nStart-Sleep -Seconds 3\r\nexit 0\r\n");
        File.WriteAllText(Path.Combine(folder.Path, "check-b.ps1"), "param([switch]$SelfTest)\r\nexit 0\r\n");
        File.WriteAllText(Path.Combine(folder.Path, "stub.test.mjs"), "import test from 'node:test';\ntest('stub', () => {});\n");

        var run = Run(host, Path.Combine(FindRepoRoot(), "tools", "run-all-check-selftests.ps1"), folder.Path, "-ToolsDir", folder.Path);

        var report = run.Lines.Where(line => line.StartsWith("PASS ", StringComparison.Ordinal) || line.StartsWith("FAIL ", StringComparison.Ordinal) || line.StartsWith("SELFTESTS ", StringComparison.Ordinal)).ToArray();
        var expected = new[] { "PASS check-a [5.1] ", "PASS check-a [7] ", "PASS check-b [5.1] ", "PASS check-b [7] ", "PASS node --test ", "SELFTESTS PASS: 2 checks x 2 editions + node --test (1 files), " };
        Assert.True(run.ExitCode == 0 && report.Length == expected.Length && report.Zip(expected).All(pair => pair.First.StartsWith(pair.Second, StringComparison.Ordinal)), string.Join(Environment.NewLine, run.Lines));
        Assert.Contains(run.Lines, line => line.StartsWith("ended check-a [5.1] ", StringComparison.Ordinal) && line.EndsWith(", PASS", StringComparison.Ordinal));
        Assert.Contains(run.Lines, line => line.StartsWith("ended node --test ", StringComparison.Ordinal));
        // The line of a run comes when the run ends, not at its place in the report: check-b ends before the report of the slow check-a.
        var endedB = Array.FindIndex(run.Lines, line => line.StartsWith("ended check-b [7] ", StringComparison.Ordinal));
        var reportA = Array.FindIndex(run.Lines, line => line.StartsWith("PASS check-a [5.1] ", StringComparison.Ordinal));
        Assert.True(endedB >= 0 && endedB < reportA, string.Join(Environment.NewLine, run.Lines));
    }

    // Each run of a stub writes its own lines, waits for its other edition and fails: exit code 3 means that the two editions did not run at once. With fewer
    // than 4 processors the pool has one run at a time, so the stub does not wait.
    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void The_self_test_runner_runs_its_runs_at_once_and_the_lines_under_a_fail_are_those_of_that_run(string host)
    {
        using var folder = new TempFolder();
        var checks = new[] { "check-x", "check-y" };
        foreach (var check in checks)
        {
            File.WriteAllText(Path.Combine(folder.Path, check + ".ps1"), """
                param([switch]$SelfTest)
                $name = [System.IO.Path]::GetFileNameWithoutExtension($PSCommandPath)
                $edition = if ($PSVersionTable.PSVersion.Major -ge 7) { '7' } else { '5.1' }
                $other = if ($edition -eq '7') { '5.1' } else { '7' }
                [Console]::Out.WriteLine("out of $name $edition")
                [Console]::Error.WriteLine("err of $name $edition")
                Set-Content -LiteralPath (Join-Path $PSScriptRoot "signal-$name-$edition") -Value x
                if ([Environment]::ProcessorCount -ge 4) {
                    $path = Join-Path $PSScriptRoot "signal-$name-$other"
                    $until = (Get-Date).AddSeconds(60)
                    while (-not (Test-Path -LiteralPath $path) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 100 }
                    if (-not (Test-Path -LiteralPath $path)) { exit 3 }
                }
                exit 1
                """);
        }

        var run = Run(host, Path.Combine(FindRepoRoot(), "tools", "run-all-check-selftests.ps1"), folder.Path, "-ToolsDir", folder.Path);

        var all = string.Join(Environment.NewLine, run.Lines);
        Assert.True(run.ExitCode == 1, all);
        foreach (var check in checks)
        {
            foreach (var edition in new[] { "5.1", "7" })
            {
                var at = Array.FindIndex(run.Lines, line => line.StartsWith($"FAIL {check} [{edition}] ", StringComparison.Ordinal));
                Assert.True(at >= 0, all);
                var under = run.Lines.Skip(at + 1).TakeWhile(line => line.StartsWith("     ", StringComparison.Ordinal)).Select(line => line.Trim()).ToArray();
                Assert.Equal(new[] { "exit code 1", $"out of {check} {edition}", $"err of {check} {edition}" }, under);
                Assert.Contains(run.Lines, line => line.StartsWith($"ended {check} [{edition}] ", StringComparison.Ordinal) && line.EndsWith(", FAIL", StringComparison.Ordinal));
            }
        }
    }

    // REQ-05 and DW-182: what the gate gives to the run of a pure check.
    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void The_two_log_append_checks_of_the_gate_share_a_group_and_a_pure_check_gets_its_module_path(string host)
    {
        var lines = RunCase(host, GateLoader + """
            $runs = @(Get-PureCheckSteps -TrxDir $Work -SelfTestsDir $Work | ForEach-Object { [pscustomobject]@{ Name = $_.Name; Run = (New-StepRun -Step $_ -Folder $Work) } })
            foreach ($item in $runs) { if ($item.Run.Group -ne '') { "GROUP $($item.Name) $($item.Run.Group)" } }
            "RUNS $($runs.Count) WITH-MODULE-PATH $(@($runs | Where-Object { [string]$_.Run.Environment['PSModulePath'] -ne '' }).Count)"
            $own = New-Run -Name 'own' -Text "Write-Output `$env:MS_POOL_PROBE"
            $own | Add-Member -NotePropertyName Environment -NotePropertyValue @{ MS_POOL_PROBE = 'value of the run' }
            [void]@(Invoke-ProcessPool -Runs @($own))
            "CHILD $(Get-Lines -Name 'own')"
            "PARENT [$env:MS_POOL_PROBE]"
            """);

        Assert.Equal(
            new[]
            {
                "GROUP check-log-append [5.1] log-append-build", "GROUP check-log-append [7] log-append-build",
                "RUNS 14 WITH-MODULE-PATH 14", "CHILD value of the run", "PARENT []",
            },
            lines);
    }

    // REQ-10: a step whose output cannot be read is never a pass.
    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void An_output_file_that_cannot_be_read_is_a_fail_of_the_step(string host)
    {
        var lines = RunCase(host, GateLoader + """
            $step = [pscustomobject]@{ Name = 'check-x [7]'; LogName = 'check-x-7'; HostError = ''; Pure = $true; Check = 'check-x'; Edition = '7' }
            $out = Join-Path $Work 'check-x-7.out.tmp'
            $locked = New-Object System.IO.FileStream($out, 'Create', 'Write', 'None')
            try {
                $run = [pscustomobject]@{ Started = $true; Ok = $true; Seconds = 1.0; Code = 0; TimedOut = $false; StartError = ''; LimitMinutes = 5.0 }
                $result = Invoke-GateStep -Step $step -Folder $Work -TrxDir $Work -Run $run
                "RESULT ok=$($result.Ok)"
            }
            finally { $locked.Dispose() }
            """);

        Assert.Contains("RESULT ok=False", lines);
        Assert.Contains(lines, line => line.Contains("could not read ", StringComparison.Ordinal) && line.Contains("check-x-7.out.tmp", StringComparison.Ordinal));
    }

    // REQ-10: an error of the judging of a step is a FAIL of the step with its text, so the gate goes on to the next step and to its last line.
    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void An_error_while_the_gate_judges_a_step_is_a_fail_of_that_step_with_the_text_of_the_error(string host)
    {
        var lines = RunCase(host, GateLoader + """
            function Get-CaseRecords { throw 'boom in the judging' }
            $step = [pscustomobject]@{ Name = 'check-x [7]'; LogName = 'check-x-7'; HostError = ''; Pure = $true; Check = 'check-x'; Edition = '7' }
            Set-Content -LiteralPath (Join-Path $Work 'check-x-7.out.tmp') -Value 'a line of the step'
            $run = [pscustomobject]@{ Started = $true; Ok = $true; Seconds = 1.0; Code = 0; TimedOut = $false; StartError = ''; LimitMinutes = 5.0 }
            $result = Invoke-GateStep -Step $step -Folder $Work -TrxDir $Work -Run $run
            "RESULT ok=$($result.Ok)"
            """);

        Assert.Contains("RESULT ok=False", lines);
        Assert.Contains(lines, line => line.StartsWith("FAIL check-x [7] ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("the gate could not judge the step: boom in the judging", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("a line of the step", StringComparison.Ordinal));
    }

    // REQ-10: an error of the pool itself is a FAIL of each step that has no result, so the gate still ends with its report.
    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void An_error_of_the_pool_is_a_fail_of_each_step_that_has_no_result(string host)
    {
        var lines = RunCase(host, GateLoader + """
            function Invoke-ProcessPool { throw 'boom in the pool' }
            $steps = @(Get-PureCheckSteps -TrxDir $Work -SelfTestsDir $Work)
            $single = Invoke-GateStep -Step $steps[0] -Folder $Work -TrxDir $Work
            "SINGLE ok=$($single.Ok)"
            $results = @(Invoke-PureSteps -Steps $steps -Folder $Work -TrxDir $Work)
            "ALL $($results.Count) $(@($results | Where-Object { $_.Ok }).Count)"
            """);

        Assert.Contains("SINGLE ok=False", lines);
        Assert.Contains("ALL 14 0", lines);
        Assert.Single(lines, line => line.Contains("the pool failed: boom in the pool", StringComparison.Ordinal));
        Assert.Equal(14, lines.Count(line => line.Contains("the pool gave no result for this run: boom in the pool", StringComparison.Ordinal)));
    }

    // REQ-02 and REQ-05: the script of the dev and review stages reports each pure check in both editions in the order of the table, and one red run is a
    // red script. The checks here are stubs beside copies of the scripts.
    [Theory]
    [InlineData("powershell")]
    [InlineData("pwsh")]
    public void The_pure_check_runner_reports_the_runs_in_the_order_of_the_table_and_ends_with_1_when_one_is_red(string host)
    {
        using var folder = new TempFolder();
        var tools = Directory.CreateDirectory(Path.Combine(folder.Path, "tools")).FullName;
        foreach (var file in new[] { "run-pure-checks.ps1", "run-gates.ps1", "process-pool.ps1" })
        {
            File.Copy(Path.Combine(FindRepoRoot(), "tools", file), Path.Combine(tools, file));
        }

        var checks = Regex.Matches(File.ReadAllText(Path.Combine(tools, "run-gates.ps1")), "Check = '(check-[a-z0-9-]+)'; Args = ").Select(match => match.Groups[1].Value).ToArray();
        Assert.True(checks.Length > 1, "no pure check table in run-gates.ps1");
        const string Stub = """
            param([switch]$NoDesktop)
            Write-Output 'CASE PASS stub-case'
            if ($NoDesktop) { Write-Output 'NODESKTOP excluded=0'; Write-Output 'DEFERRED excluded=0' }

            """;
        foreach (var check in checks)
        {
            File.WriteAllText(Path.Combine(tools, check + ".ps1"), Stub + "exit 0\r\n");
        }

        var runs = checks.SelectMany(check => new[] { $"{check} [5.1] ", $"{check} [7] " }).ToArray();
        var red = $"{checks[1]} [7] ";
        foreach (var fails in new[] { false, true })
        {
            if (fails)
            {
                File.WriteAllText(Path.Combine(tools, checks[1] + ".ps1"), Stub + "if ($PSVersionTable.PSVersion.Major -ge 7) { exit 1 }\r\nexit 0\r\n");
            }

            var run = Run(host, Path.Combine(tools, "run-pure-checks.ps1"), folder.Path, "-OutputDir", Path.Combine(folder.Path, "out"));

            var all = string.Join(Environment.NewLine, run.Lines);
            var report = run.Lines.Where(line => line.StartsWith("PASS ", StringComparison.Ordinal) || line.StartsWith("FAIL ", StringComparison.Ordinal) || line.StartsWith("PURE ", StringComparison.Ordinal)).ToArray();
            var expected = runs.Select(name => (fails && name == red ? "FAIL " : "PASS ") + name)
                .Append(fails ? $"PURE FAIL: {runs.Length} runs, 1 failed, " : $"PURE PASS: {runs.Length} runs, 0 failed, ").ToArray();
            Assert.True(run.ExitCode == (fails ? 1 : 0), all);
            Assert.True(report.Length == expected.Length && report.Zip(expected).All(pair => pair.First.StartsWith(pair.Second, StringComparison.Ordinal)), all);
            Assert.True(File.Exists(Path.Combine(folder.Path, "out", "inventory", "cases.jsonl")), all);
        }
    }

    // The lines of a case script after the preamble: it must end with code 0 and write all its lines.
    private static string[] RunCase(string host, string body)
    {
        using var folder = new TempFolder();
        var script = Path.Combine(folder.Path, "case.ps1");
        File.WriteAllText(script, Preamble + body + Environment.NewLine + "'DONE'" + Environment.NewLine, new UTF8Encoding(true));
        var run = Run(host, script, folder.Path, "-Root", FindRepoRoot(), "-Work", folder.Path);
        Assert.True(run.ExitCode == 0 && run.Lines.Length > 0 && run.Lines[^1] == "DONE", $"{host} ended with {run.ExitCode}:{Environment.NewLine}{string.Join(Environment.NewLine, run.Lines)}");
        return run.Lines[..^1];
    }

    private static (int ExitCode, string[] Lines) Run(string host, string script, string workingDirectory, params string[] arguments)
    {
        var info = new ProcessStartInfo(host)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory,
        };
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script }.Concat(arguments))
        {
            info.ArgumentList.Add(argument);
        }

        // DW-182: a Windows PowerShell child of pwsh 7 inherits a PSModulePath without its own modules. The two variables of the pool come from the case only.
        info.Environment.Remove("PSModulePath");
        info.Environment.Remove("MS_GATE_PARALLEL");
        info.Environment.Remove("VITEST_MAX_WORKERS");

        Process process;
        try
        {
            process = Process.Start(info) ?? throw new InvalidOperationException(host + " did not start.");
        }
        catch (Win32Exception ex)
        {
            throw new Xunit.Sdk.XunitException($"{host} is needed for this test, and it did not start: " + ex.Message);
        }

        using (process)
        {
            var errorTask = process.StandardError.ReadToEndAsync();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit((int)Limit.TotalMilliseconds))
            {
                process.Kill(entireProcessTree: true);
                throw new Xunit.Sdk.XunitException($"{host} {script} did not end within {Limit.TotalMinutes:0} min; its process tree was stopped.");
            }

            process.WaitForExit();
            var lines = (outputTask.GetAwaiter().GetResult() + errorTask.GetAwaiter().GetResult())
                .Split('\n').Select(line => line.TrimEnd()).Where(line => line.Length > 0).ToArray();
            return (process.ExitCode, lines);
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

    private sealed class TempFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("mediastation-pool-").FullName;

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A file that a child of a failed case still holds stays in the temporary folder.
            }
        }
    }
}
