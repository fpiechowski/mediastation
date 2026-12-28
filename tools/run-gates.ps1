<#
.SYNOPSIS
    Tickets 2.4, 2.5, 2.6 and 4.8 (AD-20): the one entry to the gate. It runs the levels L0, L1, L2, L3 and L4 of AD-18.
    L0 (the source guards) and L1 (the xUnit tests without the trait Desktop) run in step 1, dotnet-test.
    L2 (the Vitest tests of web/) runs in step 7, npm-test.
    L3 (the page contract in Edge with --headless=new, on fixtures) runs in step 8, npm-test-edge (ticket 4.8).
    L4 (the self-tests of the checks, node --test and the pure checks) runs in steps 9 and 10, selftests and the pure checks.
    The coverage map test (AD-22) is the last step, step 11, coverage-map.
    The script runs the build and test steps, prints one report and exits 0 only when every step passes and the dotnet tests have no failed and no skipped test. The only allowed skips are the cases that check-checks-module leaves out with -NoDesktop (the reason -NoDesktop).
    ci.yml and release.yml call it (tickets 8 and 9).

.DESCRIPTION
    The script takes the mutex `Local\MediaStation.Gate` (it waits when another gate run holds it) and runs these steps in this order, each one as a
    child process with its whole output in `<LogDir>\<step>.log` and a time limit (the column LimitMinutes of the tables, 5 to 30 min, and never more than -StepTimeoutMinutes; past it the script stops the process tree of
    its own child and the step is a FAIL with its name and the reason). The output of a step is written to <LogDir>\<step>.out.tmp and <step>.err.tmp while the step runs, and joined into the log when it ends (also past the limit),
    so a job that is cancelled in the middle of a step leaves the partial output. Every step runs, whatever the verdict of the steps before it, so one run gives the whole picture:

    Backlog-67 (REQ-10): the child of a step is in a Windows job object, so the stop at the limit also ends a descendant whose parent ended. The output files are read with a shared
    read, so a process that still holds one does not stop the gate; a file that cannot be read, and an error while a step is judged, are a FAIL of the step with the reason, and the gate
    goes on. The child processes, the stop and the read are in tools/process-pool.ps1.

      1. dotnet-test          dotnet test MediaStation.slnx --filter "Category!=Desktop" with xUnit TRX files in <LogDir>\trx (once)
      2. dotnet-list-desktop  the list of the tests that step 1 left out (the xUnit trait Desktop), from the test platform, never run
      3. npm-ci               npm ci, in web/
      4. npm-contracts        npm run contracts, in web/
      5. npm-build-shell      npm run build:shell, in web/ (ticket 3.23, AD-20): npm run typecheck and vite build shell into web/shell/dist
                              (git-ignored), the bundle that a release publishes; Debug builds only run the typecheck
      6. npm-typecheck        npm run typecheck, in web/
      7. npm-test             npm test, in web/, with the Vitest reporters default and json (ticket 3.6: the JSON report is <LogDir>\npm-test.vitest.json)
      8. npm-test-edge        npm run test:edge, in web/ (ticket 4.8, AD-19, AD-20): L3, the page contract in headless Edge (--headless=new) on fixtures, with the same Vitest reporters as step 7
                              (the JSON report is <LogDir>\npm-test-edge.vitest.json). The harness of web/page/edge starts Edge, not this script; the step needs the line `EDGE version=<x>` in its log (the color codes of the Vitest reporter, SGR, before the line are ignored)
      9. selftests            tools/run-all-check-selftests.ps1 -OutputDir <LogDir>\selftests (ticket 2.5): the -SelfTest of every live check in
                              Windows PowerShell 5.1 and in pwsh 7, and node --test (ticket 3.6: with the JUnit report <LogDir>\selftests\node-test.junit.xml);
                              the same PowerShell host as this script. node --test runs the tools/*.test.mjs files; tools/l3-mutation.test.mjs (ticket 4.5) starts the Vitest of web/ with the headless Edge of L3 on fixtures

     10. the pure checks (ticket 2.6): seven checks that start no window and no account (only check-checks-module starts a headless Edge on a temp profile, for its 7 Edge cases), each one in Windows PowerShell 5.1 and in pwsh 7
                              (14 steps, named `<check> [5.1]` and `<check> [7]`, the log in <LogDir>\<check>-<5.1|7>.log): check-checks-module (with
                              -NoDesktop), check-run-entries, check-dpad-verdict, check-watch-keys-prompt, check-dpad-title-steps, check-dpad-login-step and
                              check-log-append. The table is $pureCheckTable. The children get the Machine and User PSModulePath (DW-182). A missing PowerShell
                              host is a FAIL of the step with the reason, and the gate goes on.
                              Backlog-67: these 14 runs run at once, at most half of the processors (at least 1; the variable MS_GATE_PARALLEL can only lower it), each with its own log and
                              its own time limit from the start of its process. Two runs of one group of $pureCheckGroups never run at once (check-log-append [5.1] and [7] build the same
                              project). The gate judges and reports them one by one in the order of the table, so the time on a line is the time of that run, not the wall time. In a
                              pool each child gets MS_GATE_PARALLEL=1 and VITEST_MAX_WORKERS=1. The step npm-test-edge runs alone and starts up to 6 test files at once
                              (web/vitest.edge.config.ts: a third of the processors, 1 to 6); VITEST_MAX_WORKERS changes that number, MS_GATE_PARALLEL does not.
     11. coverage-map         tools/test-coverage-map.ps1 (ticket 3.3, AD-20, AD-22): the coverage map test, the last step of the gate. It reads
                              tools/coverage-map.json and the `$Steps` of the checks (no run of a check) and prints `MAP covered=<n> live-only=<n> gap=<n>`
                              before its verdict. A map problem is a FAIL of the step; `gap` items alone are not.

    The counts come from the TRX files, not from the console text: `dotnet test` exits 0 when tests are skipped (DW-347). passed = Passed;
    failed = Failed, Error, Timeout, Aborted and any other outcome; skipped = NotExecuted and NotRunnable. No TRX file or no result at all fails the step dotnet-test.
    desktopExcluded is the count in the last total line of step 2, in one of two forms: `Discovered <n> tests in <m> assemblies.` (a solution) or
    `Discovered <n> tests.` (one project); a line `Discovered <n> tests in assembly - <path> ...` is not a total. No total line fails step 2, and
    desktopExcluded=0 is a valid state (PASS).

    The -LogDir folder (ticket 3.1, DW-418): the script owns the whole folder. Under the mutex, before step 1, it makes the folder new, so no file of an earlier
    run reaches the counts: in a folder that has the marker file `.gate-logdir` (the script writes it) all contents except the marker are deleted, then the
    folder and the marker are made (the folder itself is kept). A folder
    without the marker that is not empty is not touched: the run prints `FAIL gate-logdir` with the reason and `GATE FAIL`, and no step runs. An empty folder
    without the marker is allowed. A file that cannot be deleted (it is held open) gives the same `FAIL gate-logdir` after 3 tries, and so does a folder that cannot
    be read or made (for example, the path is a file). A run that cannot take the mutex does not touch the folder.

    Step 9 (R10, DW-217): the runner prints the output of a self-test only for a FAIL, so the script makes <LogDir>\selftests new before step 1 (it is inside the
    folder that the script makes new) and the runner writes the output files of every run there. After the step the script reads `check-netflix-pause-5.1.out.txt` and `check-netflix-pause-7.out.txt`
    (and the `.err.txt` files): a missing `.out.txt` file fails the step, and so does the line `info: title id not applicable: node is not available` in any
    of them (the reason starts with `DW-217:` and names the file). The reasons add up: the exit code of the runner and the DW-217 problem are both in the
    report. The whole console of the runner (`PASS|FAIL <check> [5.1|7]`, `PASS|FAIL node --test`, `SELFTESTS ...`) is in <LogDir>\selftests.log.

    Step 10: check-checks-module with -NoDesktop leaves out one list of cases (ticket 3.21, ticket 4.7): the 8 cases that need a desktop (the window, the screenshot), with one line
    `CASE SKIP <case>: -NoDesktop` for each. The 7 Edge cases of DW-409 (fetch-interceptor-live) run in this step as the other cases do, and with no Edge each is a `CASE FAIL`. It prints, last,
    the two lines `NODESKTOP excluded=<n>` and `DEFERRED excluded=<n>`. The script reads both lines from the log of each of the two runs: a run without one of them is a FAIL
    of its step (a guard that finds nothing fails; a missing DEFERRED line is not 0), and so is a run with `DEFERRED excluded=<n>` for n above 0 (no Edge case may be deferred; DW-409 is closed).

    Step 11 (ticket 3.3): the step coverage-map has the same time limit, log (<LogDir>\coverage-map.log), `PASS|FAIL` line and share in `GATE` as the other steps.
    Ticket 3.5: it runs with -InventoryDir <LogDir>\inventory, so it also checks that every test named in the map was executed and passed in this run.

    The inventory of the gate (ticket 3.5, AD-22, "Inventory of the gate"): the steps that have result files write what ran into <LogDir>\inventory (new for each run: the folder of the
    run is made new, see above). No step is added. All files are UTF-8 without a BOM, one JSON object in each line, the keys in the order shown.
      dotnet.jsonl   written by the step dotnet-test from the TRX files: one record for each name `className.name` of a TestMethod (the id of the UnitTest is the testId of the result), as
                     {"runner":"dotnet","test":"<Namespace.Class.Method>","result":"PASS|FAIL|SKIP","rows":<n>}. A theory has many rows with one name: PASS when every row is Passed; FAIL when a row
                     has an outcome other than Passed, NotExecuted and NotRunnable; else SKIP. A result whose testId has no TestMethod is a FAIL of the step (the reason has `has no TestMethod`)
                     and no file is written.
      cases.jsonl    made by the step selftests (also empty: a missing file means that the step did not run) with the lines `CASE` of <LogDir>\selftests\check-*-<5.1|7>.out.txt, as
                     {"runner":"selftest","check":"<check>","edition":"5.1|7","case":"<case>","result":"PASS|FAIL|SKIP"}; each pure check appends the lines `CASE` of its log, with "runner":"check".
                     A SKIP record has the field "reason" after "result". A line that starts with `CASE ` but is not a line of Write-CaseResult, and a case that a log prints twice, are a FAIL of the
                     step that read the log (the step goes on, so does the gate). A record `FAIL` of a step is a FAIL of that step, also when its exit code is 0 (ticket 3.29, like Vitest and node).
      vitest.jsonl   (ticket 3.6) written by the step npm-test from its Vitest JSON report: one record for each name `<path from web/>#<describe and it names joined with ' > '>`, as
                     {"runner":"vitest","test":"<name>","result":"PASS|FAIL|SKIP","rows":<n>}. The status passed is PASS; failed (and any status not named here) is FAIL; skipped, pending and todo are SKIP.
                     A name that a report has twice is one record (rows = 2): PASS when every row is PASS, FAIL when a row is FAIL, else SKIP. Names are compared ordinally.
                     vitest-edge.jsonl (ticket 4.8) has the same form with "runner":"vitest-edge"; it is written by the step npm-test-edge from <LogDir>\npm-test-edge.vitest.json (the same reporters and guards as npm-test).
      node.jsonl     (ticket 3.6) written by the step selftests from <LogDir>\selftests\node-test.junit.xml (the JUnit reporter of node --test): one record for each <testcase>, the name is
                     `<file from the repository root>#<names of the <testsuite> and <testcase> elements above it (a subtest has the name of its parent test first) and its own name, joined
                     with ' > '>`; a child <skipped> (skip or todo) is SKIP, a <failure> or an
                     <error> is FAIL, else PASS. Same form and same rule for a name that is reported twice.
    The step coverage-map reads these files (tools/test-coverage-map.ps1 -InventoryDir). The guards that find nothing fail: no Vitest report, no node report, a report without a test, a Vitest
    test file without a test (a load error: status failed) and a test file outside web/ are a FAIL of the step npm-test, npm-test-edge or selftests (reason `no Vitest JSON report`, `no node --test report`, ...).

    Skips of every runner (ticket 3.6, AD-20): a skipped test is not a pass, whatever the runner. A skipped, pending or todo Vitest test is a FAIL of the step npm-test and of the step npm-test-edge; a skip or a todo of node --test, and
    any line `CASE SKIP` in the output of a self-test, are a FAIL of the step selftests. A line `CASE SKIP <case>: <reason>` of a pure check is a FAIL of its step, except in check-checks-module with
    the reason `-NoDesktop` (the list $allowedSkipReasons); a line with the reason `deferred DW-409` is a FAIL like any other reason (ticket 4.7). DW-428: in check-checks-module the number of lines
    `CASE SKIP ...: -NoDesktop` must be the number n of its line `NODESKTOP excluded=<n>`; a different count is a FAIL of that step.
    The skips of dotnet are as before: the line `DOTNET ... skipped=<n>` with n > 0 is `GATE FAIL` and the step dotnet-test is not a FAIL. The tests are not run again: only their reporters are on.

    Report: `PASS|FAIL <step> <s> s` after each step (for a FAIL the last 20 lines of its log, and for dotnet-test one `failed: <test>` line per
    failed test), then `DOTNET passed=<n> failed=<n> skipped=<n> desktopExcluded=<n>` (`n/a` for a value the script does not know), then
    one line `RUNNER <runner> passed=<n> failed=<n> skipped=<n>` for each runner in the order dotnet, vitest, vitest-edge, node, selftest, check (ticket 3.6; ticket 4.8: vitest-edge follows vitest, from the
    step npm-test-edge): the numbers are the records of the inventory files of this run (the names of the tests, not the rows of the TRX files; selftest and check count the
    cases in each edition), and all three are `n/a` when the file of the runner is not there, then
    `CHECKS runs=<n> failed=<n> desktopExcluded=<n> deferred=<n>` (runs = the steps of the pure checks, failed = how many of them are a FAIL, desktopExcluded = the sum of the
    NODESKTOP counts of the two runs of check-checks-module, deferred = the sum of their DEFERRED counts (ticket 3.21; deferred above 0 is a FAIL of the step since ticket 4.7), each `n/a` when one run
    has no count; desktopExcluded is not the number of the DOTNET line, which counts xUnit tests), then `EDGE version=<x>` (ticket 4.8: the last line `EDGE version=<x>` of <LogDir>\npm-test-edge.log, which the harness of web/page/edge prints at each start of Edge; `n/a` when the log has none, and the step npm-test-edge is a FAIL then; the line alone does not change the verdict), then `MAP covered=<n> live-only=<n> gap=<n>` (the counts from the log of the step coverage-map, `n/a` for all three when the log has no such line; the
    step is a FAIL then), then `DOTNET-SDK version=<x>` (ticket 3.28: the output of one `dotnet --version` in the repo folder, run after the steps; `n/a` when the call does not start, runs over 1 min,
    ends with a code other than 0 or does not print exactly one line that is a version; its log is dotnet-version.log; it never changes the verdict or the exit code; a run that could not run has no such line),
    then `GATE PASS` or `GATE FAIL` as the last line. Exit code 0 = every step PASS and the line DOTNET has no failed and no skipped test; the allowed skips of check-checks-module (the reason -NoDesktop, counted in the line RUNNER check) do not change it; 1 = anything else.

    The script starts no app, no account and no live check, and no browser itself. The only browser is the headless Edge without a window (--headless=new) on a temp profile: the harness of L3 starts it in step 8
    (npm run test:edge), the node --test of step 9 starts it through tools/l3-mutation.test.mjs (ticket 4.5), and the 7 Edge cases of check-checks-module start it in step 10 (AD-18, AD-19; step 9 also runs the `-SelfTest` of the checks, through their runner; step 10 runs only the pure checks), and it never runs the tests of the Desktop trait. It always runs the whole
    set; it does not choose steps by the changed paths.

    -SelfTest runs this script as a child process for each case of the I/O matrix, on stub steps (no dotnet, no npm, no runner of the self-tests), with a mutex name and a log
    folder of its own per case (the cases logdir-* first put files in that folder), and checks the exit code and the lines of the result. It does not take the gate mutex.
    Backlog-67: each child of a case gets MS_GATE_PARALLEL=2.
    Ticket 3.30: -SelfTestPart k -SelfTestParts n runs only part k of n (the cases whose position, from 0, modulo n is k-1), so the xUnit tests can run the parts in parallel;
    -SelfTestList only prints the chosen case names, with no child process.

.PARAMETER Ref
    A label of the run: the ticket or the commit (default `local`). It names the default log folder.

.PARAMETER LogDir
    The folder of the logs, the TRX files and the output files of the self-tests (default `%TEMP%\mediastation-briefs\<Ref>-gate\`; when the variable RUNNER_TEMP is set, as on a runner of GitHub Actions,
    `<RUNNER_TEMP>\mediastation-gate\<Ref>\`, the folder that ci.yml and release.yml upload as an artifact). The script owns it: it deletes
    all contents of the folder at the start when the folder has the file `.gate-logdir`, and it makes the folder and that file again. It does not touch a folder that has no
    such file and is not empty (`FAIL gate-logdir`).

.PARAMETER StepTimeoutMinutes
    The upper bound of the time limit of one step, in minutes (default 30; the rule of AD-20 is the upper bound: the `timeout-minutes` of the job minus 30, that is 60 at the 90 min of backlog-38, DW-410; a fraction is allowed). The limit of a step is the smaller of this value and the
    LimitMinutes of its row in the tables.

.PARAMETER MutexName
    The name of the gate mutex (default `Local\MediaStation.Gate`).

.PARAMETER MutexWaitMinutes
    How long to wait for the mutex (default 120; a fraction is allowed). Past it the run is `FAIL gate-mutex` and no step runs.

.PARAMETER SelfTest
    Run the cases of the I/O matrix on stub steps and print `PASS|FAIL selftest <case>` and `SELFTEST PASS|FAIL (<n> cases)` (with -SelfTestPart: `SELFTEST PASS|FAIL (<n> cases, part <k> of <n>)`).

.PARAMETER StubCase
    For -SelfTest only: the name of the case whose fixtures the stub steps write. With it, the steps are short PowerShell processes, not dotnet and npm.

.PARAMETER SelfTestPart
    For -SelfTest only: the part k of the cases to run (1 to -SelfTestParts). The cases of the part are those whose position in the list, from 0, modulo -SelfTestParts is k-1.
    The default 0 runs all cases. A part past -SelfTestParts is `SELFTEST FAIL (the part <k> is not in 1..<n>)` and no case runs.

.PARAMETER SelfTestParts
    For -SelfTest only: into how many parts the cases are split (default 1). It has no effect with -SelfTestPart 0.

.PARAMETER SelfTestList
    For -SelfTest only: print `SELFTEST-CASE <case>` for each chosen case and `SELFTEST LIST (<m> cases[, part <k> of <n>])`, start no child process and end with code 0.

.EXAMPLE
    pwsh -NoProfile -File tools/run-gates.ps1 -Ref 2.4

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-gates.ps1 -SelfTest

.EXAMPLE
    pwsh -NoProfile -File tools/run-gates.ps1 -SelfTest -SelfTestPart 2 -SelfTestParts 6
#>
param(
    [string]$Ref = 'local',
    [string]$LogDir = '',
    [ValidateRange(0.01, 600)][double]$StepTimeoutMinutes = 30,
    [string]$MutexName = 'Local\MediaStation.Gate',
    [ValidateRange(0, 1440)][double]$MutexWaitMinutes = 120,
    [switch]$SelfTest,
    [string]$StubCase = '',
    [ValidateRange(0, 64)][int]$SelfTestPart = 0,
    [ValidateRange(1, 64)][int]$SelfTestParts = 1,
    [switch]$SelfTestList
)

# Windows PowerShell 5.1 turns a line a native child writes to stderr into a terminating error under 'Stop', which would end this run and hide the other steps.
$ErrorActionPreference = 'Continue'
$invariant = [System.Globalization.CultureInfo]::InvariantCulture
$repoRoot = Split-Path -Parent $PSScriptRoot
# Backlog-67: the children of the steps, the stop of a process tree and the read of a held output file.
. (Join-Path $PSScriptRoot 'process-pool.ps1')

# Step 9 (DW-217): the line that check-netflix-pause prints when node is not in PATH, and the check whose output files the gate reads.
$dw217Line = 'info: title id not applicable: node is not available'
$dw217Check = 'check-netflix-pause'

# Ticket 3.1 (DW-418, AD-20): the name of the marker file. The script owns the whole -LogDir folder, but it deletes only a folder that has this file.
$logDirMarker = '.gate-logdir'

# The steps, in this order. Tool is the program ('dotnet', 'npm', 'shell' = the PowerShell host of this script, or a stub), Dir is 'repo' or 'web',
# {trx} is the TRX folder, {tools} is <repo>\tools and {selftests} is the folder of the output files of the self-tests. The pure checks ($pureCheckTable) run after the row selftests,
# so the last row, coverage-map (ticket 3.3), is the last step of the gate.
# Backlog-37 (AD-20, "Czas bramki"): LimitMinutes is the time limit of the step: about 2 times its time on the runner of the CI run 48989339342 (attempt 2: dotnet-test 558 s, npm-test-edge 302 s,
# selftests 707 s, each other step under 125 s), at least 5 min and at most 30 min. selftests has the upper bound of 30 min (backlog-61, DW-535). The parameter -StepTimeoutMinutes (default 30) is the upper bound. One step that hangs then ends the gate in about 56 min on that runner and two such steps
# (selftests and dotnet-test) in about 67 min (DW-493), both before the 90 min of the job (backlog-38, DW-410). The same column is in $pureCheckTable.
$stepTable = @(
    [pscustomobject]@{ Name = 'dotnet-test'; Tool = 'dotnet'; Dir = 'repo'; Args = 'test MediaStation.slnx --filter "Category!=Desktop" --report-xunit-trx --results-directory "{trx}" --results-directory-layout per-module'; LimitMinutes = 20 }
    [pscustomobject]@{ Name = 'dotnet-list-desktop'; Tool = 'dotnet'; Dir = 'repo'; Args = 'test MediaStation.slnx --no-build --list-tests --filter "Category=Desktop" --ignore-exit-code 8'; LimitMinutes = 5 }
    [pscustomobject]@{ Name = 'npm-ci'; Tool = 'npm'; Dir = 'web'; Args = 'ci'; LimitMinutes = 5 }
    [pscustomobject]@{ Name = 'npm-contracts'; Tool = 'npm'; Dir = 'web'; Args = 'run contracts'; LimitMinutes = 5 }
    [pscustomobject]@{ Name = 'npm-build-shell'; Tool = 'npm'; Dir = 'web'; Args = 'run build:shell'; LimitMinutes = 5 }
    [pscustomobject]@{ Name = 'npm-typecheck'; Tool = 'npm'; Dir = 'web'; Args = 'run typecheck'; LimitMinutes = 5 }
    [pscustomobject]@{ Name = 'npm-test'; Tool = 'npm'; Dir = 'web'; Args = 'test -- --reporter=default --reporter=json "--outputFile.json={vitestreport}"'; LimitMinutes = 5 }
    [pscustomobject]@{ Name = 'npm-test-edge'; Tool = 'npm'; Dir = 'web'; Args = 'run test:edge -- --reporter=default --reporter=json "--outputFile.json={vitestreport}"'; LimitMinutes = 12 }
    [pscustomobject]@{ Name = 'selftests'; Tool = 'shell'; Dir = 'repo'; Args = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{tools}\run-all-check-selftests.ps1" -OutputDir "{selftests}"'; LimitMinutes = 30 }
    [pscustomobject]@{ Name = 'coverage-map'; Tool = 'shell'; Dir = 'repo'; Args = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{tools}\test-coverage-map.ps1" -InventoryDir "{inventory}"'; LimitMinutes = 5 }
)

# Ticket 3.5 (AD-22, "Inventory of the gate"): the forms of a CASE line. The same forms as Write-CaseResult of the module (ticket 3.4). The name of a case may have ': ',
# the reason of a SKIP has no colon, so a SKIP line is split at its last ': '.
$casePassFailPattern = '^CASE (PASS|FAIL) (\S(?:.*\S)?)\z'
$caseSkipPattern = '^CASE SKIP (\S(?:.*\S)?): ([^:\s](?:[^:\r\n]*[^:\s])?)\z'

# Ticket 3.6 (AD-20, "Skips of every runner"): the only skips that the gate allows are the CASE SKIP records of the pure check $noDesktopCheck with one of these reasons. Any other skip
# of any runner is a FAIL of the step that read it. The reason is the one of its NODESKTOP line (ticket 3.6, DW-428). The reason `deferred DW-409` was the second one until ticket 4.7: DW-409 is closed,
# so a line with it is a FAIL, and so is a DEFERRED line with a count above 0.
$allowedSkipReasons = @('-NoDesktop')
# Ticket 3.6 (AD-22): the steps that write a Vitest JSON report (<LogDir>\<step>.vitest.json) and the inventory runner of each. Ticket 4.8: the step npm-test-edge is L3 (Edge with --headless=new on
# fixtures, started by the harness of web/page/edge); its runner is `vitest-edge`, with its own inventory file and RUNNER line.
$vitestStepRunners = [ordered]@{ 'npm-test' = 'vitest'; 'npm-test-edge' = 'vitest-edge' }
# The order of the RUNNER lines of the report. The runners selftest and check are the records of cases.jsonl with that runner.
$runnerOrder = @('dotnet', 'vitest', 'vitest-edge', 'node', 'selftest', 'check')

# Ticket 2.6: the pure checks (no window, no account; no browser except the headless Edge of the 7 Edge cases of check-checks-module), each one run in Windows PowerShell 5.1 and in pwsh 7 after the step selftests. Check is the name of
# the script in tools without its extension; Args is what follows -File <script>. The script of the first row takes -NoDesktop: it leaves out its cases that need a desktop.
$pureCheckTable = @(
    [pscustomobject]@{ Check = 'check-checks-module'; Args = '-NoDesktop'; LimitMinutes = 5 }
    [pscustomobject]@{ Check = 'check-run-entries'; Args = ''; LimitMinutes = 5 }
    [pscustomobject]@{ Check = 'check-dpad-verdict'; Args = ''; LimitMinutes = 5 }
    [pscustomobject]@{ Check = 'check-watch-keys-prompt'; Args = ''; LimitMinutes = 5 }
    [pscustomobject]@{ Check = 'check-dpad-title-steps'; Args = ''; LimitMinutes = 5 }
    [pscustomobject]@{ Check = 'check-dpad-login-step'; Args = ''; LimitMinutes = 5 }
    [pscustomobject]@{ Check = 'check-log-append'; Args = ''; LimitMinutes = 5 }
)
# The check whose log the gate reads for the lines `NODESKTOP excluded=<n>` and `DEFERRED excluded=<n>` (a missing line is a FAIL of the step).
$noDesktopCheck = 'check-checks-module'
# Backlog-67: the pure checks that share a resource, by the group of the pool: two runs of one group never run at once. check-log-append builds the same Release project in both editions.
$pureCheckGroups = @{ 'check-log-append' = 'log-append-build' }

function Format-Seconds { param([double]$Value) return $Value.ToString('0.0', $invariant) }

function Get-ShellPath {
    # The PowerShell host of this process: the stub steps and the self-test children run in the same edition as their parent.
    return (Get-Process -Id $PID).Path
}

function Read-LogText {
    # Backlog-67 (REQ-10): a file of a step can still be held by a process that outlived the step, so the read shares it.
    param([string]$Path)
    return Read-SharedText -Path $Path
}

function Merge-StepLog {
    # The log of a step is its stdout, then its stderr, in one file. Returns '' or the reasons why a file was not read or the log not written; it does not throw.
    # The two files stay when there is a reason: they are then the only full record of the step.
    param([string]$OutPath, [string]$ErrPath, [string]$LogPath)
    $problems = New-Object System.Collections.Generic.List[string]
    $text = ''
    foreach ($path in @($OutPath, $ErrPath)) {
        try { $text += Read-LogText -Path $path }
        catch { $problems.Add(('could not read {0}: {1}' -f $path, ($_.Exception.Message -replace '\s+', ' '))) }
    }
    try { [System.IO.File]::WriteAllText($LogPath, $text, (New-Object System.Text.UTF8Encoding($false))) }
    catch { $problems.Add(('could not write {0}: {1}' -f $LogPath, ($_.Exception.Message -replace '\s+', ' '))) }
    if ($problems.Count -eq 0) { Remove-Item -LiteralPath $OutPath, $ErrPath -Force -ErrorAction SilentlyContinue }
    return ($problems.ToArray() -join '; ')
}

function Get-TrxCounts {
    # The counts of all *.trx files under a folder (recursive). Files = how many files, Results = how many results, Parsed = false when a file is not readable XML.
    # Ticket 3.5 (AD-22): Records = the lines of dotnet.jsonl, one for each name `className.name` of a TestMethod (a theory has one name for all its rows) and
    # Problems = the results whose testId has no TestMethod (a guard that finds nothing fails). Both come from the files that parse.
    # The rows go to Get-RunnerRecords (Test = the name, Result = PASS for Passed, SKIP for NotExecuted and NotRunnable, else FAIL), the one place that groups rows into records.
    param([string]$TrxDir)
    $files = @()
    if (Test-Path -LiteralPath $TrxDir) { $files = @(Get-ChildItem -LiteralPath $TrxDir -Filter '*.trx' -File -Recurse) }
    $passed = 0; $failed = 0; $skipped = 0; $parsed = $true
    $failedNames = New-Object System.Collections.Generic.List[string]
    $problems = New-Object System.Collections.Generic.List[string]
    $rows = New-Object System.Collections.Generic.List[object]
    foreach ($file in $files) {
        try {
            $doc = New-Object System.Xml.XmlDocument
            $doc.Load($file.FullName)
            # The name of a test comes from the element TestMethod of its UnitTest (the id of the UnitTest is the testId of the result), not from the attribute testName of the result.
            $methods = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
            foreach ($unit in @($doc.GetElementsByTagName('UnitTest'))) {
                foreach ($child in @($unit.ChildNodes)) {
                    if ($child.LocalName -eq 'TestMethod') { $methods[$unit.GetAttribute('id')] = $child.GetAttribute('className') + '.' + $child.GetAttribute('name'); break }
                }
            }
            foreach ($result in @($doc.GetElementsByTagName('UnitTestResult'))) {
                $outcome = $result.GetAttribute('outcome')
                $verdict = 'FAIL'
                switch ($outcome) {
                    'Passed' { $passed++; $verdict = 'PASS' }
                    { $_ -in @('NotExecuted', 'NotRunnable') } { $skipped++; $verdict = 'SKIP' }
                    default { $failed++; $failedNames.Add($result.GetAttribute('testName')) }
                }
                $testId = $result.GetAttribute('testId')
                $name = ''
                if (-not $methods.TryGetValue($testId, [ref]$name)) { $problems.Add(('{0}: the result "{1}" (testId {2}) has no TestMethod in TestDefinitions' -f $file.Name, $result.GetAttribute('testName'), $testId)); continue }
                $rows.Add([pscustomobject]@{ Test = $name; Result = $verdict })
            }
        }
        catch {
            $parsed = $false
        }
    }
    # PASS = every row is Passed; FAIL = a row has an outcome other than Passed, NotExecuted and NotRunnable; else SKIP (the rule of Get-RunnerRecords).
    $grouped = Get-RunnerRecords -Runner 'dotnet' -Rows $rows
    return [pscustomobject]@{ Files = $files.Count; Results = ($passed + $failed + $skipped); Passed = $passed; Failed = $failed; Skipped = $skipped; FailedNames = $failedNames.ToArray(); Parsed = $parsed; Records = $grouped.Records; Problems = $problems.ToArray() }
}

function Get-CaseRecords {
    # Ticket 3.5 (AD-22): the records of cases.jsonl from the text of one output: one for each line `CASE ...` (a line that starts with `CASE ` but has not the form of
    # Write-CaseResult is a problem, and so is a name that is printed twice). Lines with other text, and the detail lines under a FAIL (they start with spaces), are left out.
    param([string]$Text, [string]$Runner, [string]$Check, [string]$Edition, [string]$Where)
    # Ticket 3.6: Skips = one object (Case, Reason) for each line `CASE SKIP` that was recorded, for the rule of the skips and the count of DW-428.
    $records = New-Object System.Collections.Generic.List[string]
    $problems = New-Object System.Collections.Generic.List[string]
    $skips = New-Object System.Collections.Generic.List[object]
    # Ticket 3.29 (retro D1): Fails = the name of each case with the line `CASE FAIL`, in the order of the lines, for the rule that a failed case is a FAIL of the step (also with exit code 0).
    $fails = New-Object System.Collections.Generic.List[string]
    $seen = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $number = 0
    foreach ($raw in ($Text -split "`n")) {
        $number++
        $line = $raw.TrimEnd("`r")
        if (-not $line.StartsWith('CASE ', [System.StringComparison]::Ordinal)) { continue }
        $reason = ''
        if ($line -cmatch $casePassFailPattern) { $result = $Matches[1]; $name = $Matches[2] }
        elseif ($line -cmatch $caseSkipPattern) { $result = 'SKIP'; $name = $Matches[1]; $reason = $Matches[2] }
        else {
            $shown = if ($line.Length -gt 60) { $line.Substring(0, 60) + '...' } else { $line }
            $problems.Add(('{0} line {1}: "{2}" is not a CASE line of the form "CASE PASS|FAIL <case>" or "CASE SKIP <case>: <reason>"' -f $Where, $number, $shown))
            continue
        }
        if (-not $seen.Add($name)) { $problems.Add(('{0} line {1}: the case "{2}" is printed twice' -f $Where, $number, $name)); continue }
        $record = [ordered]@{ runner = $Runner; check = $Check; edition = $Edition; case = $name; result = $result }
        if ($result -ceq 'FAIL') { $fails.Add($name) }
        if ($result -ceq 'SKIP') { $record['reason'] = $reason; $skips.Add([pscustomobject]@{ Case = $name; Reason = $reason }) }
        $records.Add((ConvertTo-Json -InputObject $record -Compress))
    }
    return [pscustomobject]@{ Records = $records.ToArray(); Problems = $problems.ToArray(); Skips = $skips.ToArray(); Fails = $fails.ToArray() }
}

function Get-PathBelow {
    # Ticket 3.6: the part of a path below a folder, with `/` as the separator, or '' when the path is not below it. The folder part is compared without case (Windows paths) and the rest is kept as it is.
    param([string]$Path, [string]$Root)
    $slashed = $Path.Replace('\', '/')
    $prefix = $Root.Replace('\', '/').TrimEnd('/') + '/'
    if ($slashed.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase) -and $slashed.Length -gt $prefix.Length) { return $slashed.Substring($prefix.Length) }
    return ''
}

function Get-RunnerRecords {
    # Ticket 3.6 (AD-22): the records of one runner file from rows of (Test, Result). A name is one record (ordinal: /WATCH/1 and /watch/1 are two names); Rows = how many rows have it.
    # PASS when every row is PASS; FAIL when a row is FAIL; else SKIP. Passed, Failed and Skipped count the names; SkippedNames and FailedNames list them in the order of the report.
    param([string]$Runner, $Rows)
    $order = New-Object System.Collections.Generic.List[string]
    $byName = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    foreach ($row in $Rows) {
        if (-not $byName.ContainsKey($row.Test)) { $byName[$row.Test] = [pscustomobject]@{ Rows = 0; Passed = 0; Bad = 0 }; $order.Add($row.Test) }
        $entry = $byName[$row.Test]
        $entry.Rows++
        if ($row.Result -ceq 'PASS') { $entry.Passed++ } elseif ($row.Result -ceq 'FAIL') { $entry.Bad++ }
    }
    $records = New-Object System.Collections.Generic.List[string]
    $skippedNames = New-Object System.Collections.Generic.List[string]
    $failedNames = New-Object System.Collections.Generic.List[string]
    foreach ($name in $order) {
        $entry = $byName[$name]
        $verdict = if ($entry.Bad -gt 0) { 'FAIL' } elseif ($entry.Passed -eq $entry.Rows) { 'PASS' } else { 'SKIP' }
        if ($verdict -ceq 'SKIP') { $skippedNames.Add($name) } elseif ($verdict -ceq 'FAIL') { $failedNames.Add($name) }
        $records.Add((ConvertTo-Json -InputObject ([ordered]@{ runner = $Runner; test = $name; result = $verdict; rows = $entry.Rows }) -Compress))
    }
    return [pscustomobject]@{ Records = $records.ToArray(); SkippedNames = $skippedNames.ToArray(); FailedNames = $failedNames.ToArray() }
}

function Get-ResultProblems {
    # Ticket 3.6 (AD-20, "Skips of every runner"): the problems of the results of one runner: a skipped test (skipped, pending or todo) and a failed one are a FAIL of the step. A test name list is cut at 3.
    param([string]$Label, $Grouped)
    $problems = New-Object System.Collections.Generic.List[string]
    if (@($Grouped.SkippedNames).Count -gt 0) { $problems.Add(('{0}: {1} test(s) skipped, pending or todo, and the gate allows no skip here: {2}' -f $Label, @($Grouped.SkippedNames).Count, ((@($Grouped.SkippedNames | Select-Object -First 3)) -join ' | '))) }
    if (@($Grouped.FailedNames).Count -gt 0) { $problems.Add(('{0}: {1} test(s) failed: {2}' -f $Label, @($Grouped.FailedNames).Count, ((@($Grouped.FailedNames | Select-Object -First 3)) -join ' | '))) }
    return $problems.ToArray()
}

function Get-VitestInventory {
    # Ticket 3.6 (AD-22): the inventory of a Vitest JSON report (--reporter=json). Grouped is $null when there is no report or it is not readable JSON (no file is written then), else the rows (Test, Result) for Get-RunnerRecords, which makes the lines of
    # <runner>.jsonl, one for each name `<path from web/>#<ancestorTitles and title joined with ' > '>`. Status passed = PASS; failed = FAIL; skipped, pending and todo = SKIP; any other status = FAIL.
    # A guard that finds nothing fails: no report, a report without a test, a test file without a test (a load error has the status failed and a message) and a file outside web/ are problems.
    param([string]$ReportPath, [string]$WebDir)
    $problems = New-Object System.Collections.Generic.List[string]
    if (-not (Test-Path -LiteralPath $ReportPath -PathType Leaf)) { return [pscustomobject]@{ Grouped = $null; Problems = @('no Vitest JSON report: ' + $ReportPath) } }
    $report = $null
    try { $report = (Read-SharedText -Path $ReportPath) | ConvertFrom-Json }
    catch { return [pscustomobject]@{ Grouped = $null; Problems = @('the Vitest JSON report is not readable JSON: ' + ($_.Exception.Message -replace '\s+', ' ')) } }
    if ($null -eq $report -or -not $report.PSObject.Properties['testResults']) { return [pscustomobject]@{ Grouped = $null; Problems = @('the Vitest JSON report has no testResults') } }
    $rows = New-Object System.Collections.Generic.List[object]
    foreach ($file in @($report.testResults)) {
        $relative = Get-PathBelow -Path ([string]$file.name) -Root $WebDir
        if ($relative -eq '') { $problems.Add(('the test file "{0}" is not below {1}' -f $file.name, $WebDir)); continue }
        $assertions = @()
        if ($file.PSObject.Properties['assertionResults']) { $assertions = @($file.assertionResults) }
        if ($assertions.Count -eq 0) {
            $message = if ($file.PSObject.Properties['message'] -and [string]$file.message -ne '') { ' (' + (([string]$file.message -split "`n")[0].Trim()) + ')' } else { '' }
            $problems.Add(('{0}: the file has status {1} and no test{2}' -f $relative, $file.status, $message))
            continue
        }
        foreach ($assertion in $assertions) {
            $titles = New-Object System.Collections.Generic.List[string]
            if ($assertion.PSObject.Properties['ancestorTitles']) { foreach ($title in @($assertion.ancestorTitles)) { if ($null -ne $title) { $titles.Add([string]$title) } } }
            $titles.Add([string]$assertion.title)
            $result = switch ([string]$assertion.status) { 'passed' { 'PASS' } { $_ -in @('skipped', 'pending', 'todo') } { 'SKIP' } default { 'FAIL' } }
            $rows.Add([pscustomobject]@{ Test = ($relative + '#' + ($titles -join ' > ')); Result = $result })
        }
    }
    if ($rows.Count -eq 0 -and $problems.Count -eq 0) { $problems.Add('the Vitest JSON report has no test') }
    return [pscustomobject]@{ Grouped = $rows; Problems = $problems.ToArray() }
}

function Get-NodeInventory {
    # Ticket 3.6 (AD-22): the inventory of the JUnit report of `node --test` (--test-reporter=junit). One row for each <testcase>: the name is `<file from the repository root>#<names of the
    # <testsuite> and <testcase> elements above it and its own name, joined with ' > '>`. A child <skipped> (type skip or todo) = SKIP, a child <failure> or <error> = FAIL, else PASS.
    # Same guards as Get-VitestInventory: no report, a report that is not XML, a report without a test and a testcase without a file below the repository root are problems.
    param([string]$ReportPath, [string]$RepoDir)
    $problems = New-Object System.Collections.Generic.List[string]
    if (-not (Test-Path -LiteralPath $ReportPath -PathType Leaf)) { return [pscustomobject]@{ Grouped = $null; Problems = @('no node --test report: ' + $ReportPath) } }
    $doc = New-Object System.Xml.XmlDocument
    try { $doc.Load($ReportPath) }
    catch { return [pscustomobject]@{ Grouped = $null; Problems = @('the node --test report is not readable XML: ' + ($_.Exception.Message -replace '\s+', ' ')) } }
    $rows = New-Object System.Collections.Generic.List[object]
    foreach ($case in @($doc.GetElementsByTagName('testcase'))) {
        $file = $case.GetAttribute('file')
        $relative = if ($file -ne '') { Get-PathBelow -Path $file -Root $RepoDir } else { '' }
        if ($relative -eq '') { $problems.Add(('the test "{0}" has no file below {1} (file="{2}")' -f $case.GetAttribute('name'), $RepoDir, $file)); continue }
        $names = New-Object System.Collections.Generic.List[string]
        $names.Add($case.GetAttribute('name'))
        for ($parent = $case.ParentNode; $null -ne $parent -and $parent.NodeType -eq [System.Xml.XmlNodeType]::Element -and $parent.LocalName -in @('testsuite', 'testcase'); $parent = $parent.ParentNode) { $names.Insert(0, $parent.GetAttribute('name')) }
        $result = 'PASS'
        foreach ($child in @($case.ChildNodes)) {
            if ($child.NodeType -ne [System.Xml.XmlNodeType]::Element) { continue }
            if ($child.LocalName -in @('failure', 'error')) { $result = 'FAIL'; break }
            if ($child.LocalName -eq 'skipped') { $result = 'SKIP' }
        }
        $rows.Add([pscustomobject]@{ Test = ($relative + '#' + ($names -join ' > ')); Result = $result })
    }
    if ($rows.Count -eq 0 -and $problems.Count -eq 0) { $problems.Add('the node --test report has no test') }
    return [pscustomobject]@{ Grouped = $rows; Problems = $problems.ToArray() }
}

function Get-InventoryCounts {
    # Ticket 3.6: the counts of the results in one inventory file, for the line RUNNER. -Runner picks the records of that runner (cases.jsonl has two); an empty -Runner counts every line.
    # $null when the file is not there (the line RUNNER has n/a then). A record is a line, so the counts are names (dotnet, vitest, node) or cases in one edition (selftest, check).
    param([string]$Path, [string]$Runner)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return $null }
    $counts = @{ PASS = 0; FAIL = 0; SKIP = 0 }
    $start = if ($Runner -ne '') { '{"runner":"' + $Runner + '"' } else { '' }
    foreach ($line in ((Read-SharedText -Path $Path) -split "`n")) {
        if ($line.Length -eq 0) { continue }
        if ($start -ne '' -and -not $line.StartsWith($start, [System.StringComparison]::Ordinal)) { continue }
        $found = [regex]::Match($line, '"result":"(PASS|FAIL|SKIP)"[,}]')
        if ($found.Success) { $counts[$found.Groups[1].Value]++ }
    }
    return [pscustomobject]@{ Passed = $counts['PASS']; Failed = $counts['FAIL']; Skipped = $counts['SKIP'] }
}

function Write-InventoryFile {
    # Ticket 3.5: the lines of one inventory file, UTF-8 without a BOM, one record in each line and a line feed after the last one. -Append adds to the file.
    # Returns '' or the reason it failed (the caller makes the step a FAIL; the gate goes on).
    param([string]$Path, [string[]]$Lines, [switch]$Append)
    try {
        [void][System.IO.Directory]::CreateDirectory((Split-Path -Parent $Path))
        $text = if (@($Lines).Count -gt 0) { (@($Lines) -join "`n") + "`n" } else { '' }
        $encoding = New-Object System.Text.UTF8Encoding($false)
        if ($Append) { [System.IO.File]::AppendAllText($Path, $text, $encoding) } else { [System.IO.File]::WriteAllText($Path, $text, $encoding) }
    }
    catch { return ('could not write {0}: {1}' -f $Path, $_.Exception.Message) }
    return ''
}

function Join-Problems {
    # The reason of a step: the problems, at most 5 of them, and the count of the rest.
    param([string[]]$Problems)
    $shown = @($Problems | Select-Object -First 5)
    $text = $shown -join '; '
    if (@($Problems).Count -gt 5) { $text += ('; and {0} more' -f (@($Problems).Count - 5)) }
    return $text
}

function Get-DiscoveredCount {
    # The count of the last total line of a log, or $null when there is none (read from the whole text: the console breaks long lines).
    # A total line is `Discovered <n> test(s) in <m> assembly|assemblies.` (a solution) or `Discovered <n> test(s).` (one project);
    # `Discovered <n> tests in assembly - <path> ...` is the line of one assembly, not a total.
    param([string]$Text)
    $found = @([regex]::Matches($Text, 'Discovered\s+(\d+)\s+tests?(?:\s+in\s+\d+\s+assembl(?:y|ies))?\.'))
    if ($found.Count -eq 0) { return $null }
    return [int]$found[$found.Count - 1].Groups[1].Value
}

function Get-CountLine {
    # Ticket 3.6 (DW-428): the count of the last line `<Name> excluded=<n>` of a log, or $null when there is none (NODESKTOP and DEFERRED have this form).
    param([string]$Text, [string]$Name)
    $found = @([regex]::Matches($Text, '(?m)^' + [regex]::Escape($Name) + ' excluded=(\d+)[ \t\r]*$'))
    if ($found.Count -eq 0) { return $null }
    return [int]$found[$found.Count - 1].Groups[1].Value
}

function Get-MapCounts {
    # Ticket 3.3: the counts of the last line `MAP covered=<n> live-only=<n> gap=<n>` of the log of the step coverage-map, or $null when there is none.
    param([string]$Text)
    $found = @([regex]::Matches($Text, '(?m)^MAP covered=(\d+) live-only=(\d+) gap=(\d+)[ \t\r]*$'))
    if ($found.Count -eq 0) { return $null }
    $last = $found[$found.Count - 1]
    return [pscustomobject]@{ Covered = [int]$last.Groups[1].Value; LiveOnly = [int]$last.Groups[2].Value; Gap = [int]$last.Groups[3].Value }
}

function ConvertTo-StubArguments {
    # The arguments of a PowerShell child that runs a script text (encoded, so no quote of the text can break the command line).
    param([string]$ScriptText)
    $encoded = [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($ScriptText))
    return '-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand ' + $encoded
}

function Get-StubVitestReport {
    # Ticket 3.6: the text of the Vitest JSON report that the stub of npm-test writes, for a case of the self-test. The default is one test that passed. The files are below <repo>/web/ with `/`, as Vitest writes them.
    # Ticket 4.8: for the step npm-test-edge (L3) the one file is page/edge/stub.edge.test.ts with the suite `stub edge suite`; the case edge-skipped adds a skipped test.
    param([string]$Case, [string]$Step = 'npm-test')
    $webDir = (Join-Path $repoRoot 'web').Replace('\', '/')
    $assertion = { param($status, $title, $suite = 'stub suite') [ordered]@{ ancestorTitles = @($suite); fullName = ($suite + ' ' + $title); status = $status; title = $title } }
    if ($Step -ceq 'npm-test-edge') {
        $pageTests = New-Object System.Collections.Generic.List[object]
        $pageTests.Add((& $assertion 'passed' 'passes' 'stub edge suite'))
        if ($Case -ceq 'edge-skipped') { $pageTests.Add((& $assertion 'skipped' 'is skipped' 'stub edge suite')) }
        $pageFiles = @(, [ordered]@{ name = ($webDir + '/page/edge/stub.edge.test.ts'); status = 'passed'; assertionResults = $pageTests.ToArray() })
        return (ConvertTo-Json -InputObject ([ordered]@{ success = $true; testResults = @($pageFiles) }) -Depth 8 -Compress)
    }
    $files = switch ($Case) {
        'vitest-skipped' { @(, [ordered]@{ name = ($webDir + '/shell/src/stub.test.ts'); status = 'passed'; assertionResults = @((& $assertion 'passed' 'passes'), (& $assertion 'skipped' 'is skipped')) }) }
        'vitest-pending-todo' { @(, [ordered]@{ name = ($webDir + '/shell/src/stub.test.ts'); status = 'passed'; assertionResults = @((& $assertion 'pending' 'is pending'), (& $assertion 'todo' 'is todo')) }) }
        # A test file that did not load: the status failed, a message and no test (the other file is good).
        'vitest-file-error' { @([ordered]@{ name = ($webDir + '/shell/src/stub.test.ts'); status = 'passed'; assertionResults = @(, (& $assertion 'passed' 'passes')) }, [ordered]@{ name = ($webDir + '/shell/src/broken.test.ts'); status = 'failed'; message = 'Failed to load the stub file'; assertionResults = @() }) }
        default { @(, [ordered]@{ name = ($webDir + '/shell/src/stub.test.ts'); status = 'passed'; assertionResults = @(, (& $assertion 'passed' 'passes')) }) }
    }
    return (ConvertTo-Json -InputObject ([ordered]@{ success = $true; testResults = @($files) }) -Depth 8 -Compress)
}

function Get-StubScript {
    # What a stub step does: writes the fixture of the case (TRX files, the list lines or the pause output files) and ends with the code of the case.
    param([string]$Step, [string]$Case, [string]$TrxDir, [string]$SelfTestsDir, [string]$VitestReport = '')
    $code = 0
    $text = "Write-Output 'stub $Step ($Case)'"
    if ($Step -eq 'dotnet-test') {
        $files = @(switch ($Case) {
            'skipped' { @(, @('ModA', 'Passed', 'Passed', 'NotExecuted')) }
            'not-runnable' { @(, @('ModA', 'Passed', 'Passed', 'NotRunnable')) }
            'failed-test' { $code = 2; @(, @('ModA', 'Passed', 'Passed', 'Failed')) }
            'no-trx' { @() }
            'two-trx' { @(@('ModA', 'Passed', 'Passed'), @('ModB', 'Passed', 'Passed')) }
            # Ticket 2.14: the exit code of the stub is 0 in these cases, so the FAIL comes from the outcome in the TRX file only.
            'trx-error' { @(, @('ModA', 'Passed', 'Passed', 'Error')) }
            'trx-timeout' { @(, @('ModA', 'Passed', 'Passed', 'Timeout')) }
            'trx-aborted' { @(, @('ModA', 'Passed', 'Passed', 'Aborted')) }
            # A good file and a file whose text is not XML (the marker 'bad-xml' in place of the results).
            'bad-trx' { @(@('ModA', 'Passed', 'Passed', 'Passed'), @('ModB', 'bad-xml')) }
            # Ticket 3.5: the third result has a testId that is not in TestDefinitions (the marker Passed:nodef: outcome Passed, no UnitTest).
            'trx-no-testmethod' { @(, @('ModA', 'Passed', 'Passed', 'Passed:nodef')) }
            default { @(, @('ModA', 'Passed', 'Passed', 'Passed')) }
        })
        foreach ($file in $files) {
            $dir = Join-Path $TrxDir ($file[0] + '\net10.0_x64')
            $results = ''
            $definitions = ''
            for ($i = 1; $i -lt $file.Count; $i++) {
                # Ticket 3.5: every result has a testId and, except for the marker nodef, a UnitTest with a TestMethod (the name of a test in the inventory is className.name).
                # The case failed-test has a theory: its second row is Passed and has the name of the failed row (Probe.Class.Breaks), so the record is FAIL with rows=2.
                $outcome = ($file[$i] -split ':')[0]
                $breaks = ($outcome -notin @('Passed', 'NotExecuted', 'NotRunnable')) -or ($Case -eq 'failed-test' -and $i -eq 2)
                $name = if ($breaks) { 'Probe.Breaks' } else { 'Probe.Test' + $i }
                $method = if ($breaks) { 'Breaks' } else { 'Test' + $i }
                $testId = $file[0] + '-' + $i
                $results += '<UnitTestResult testId="' + $testId + '" testName="' + $name + '" outcome="' + $outcome + '" />'
                if ($file[$i] -ne 'Passed:nodef') { $definitions += '<UnitTest id="' + $testId + '"><TestMethod className="Probe.Class" name="' + $method + '" /></UnitTest>' }
            }
            $xml = '<?xml version="1.0" encoding="UTF-8"?><TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>' + $results + '</Results><TestDefinitions>' + $definitions + '</TestDefinitions></TestRun>'
            if ($file[1] -eq 'bad-xml') { $xml = 'this text is not XML, it is a stub of a broken TRX file' }
            $text += "; New-Item -ItemType Directory -Force -Path '" + $dir.Replace("'", "''") + "' | Out-Null"
            $text += "; Set-Content -LiteralPath '" + (Join-Path $dir 'stub.trx').Replace("'", "''") + "' -Value '" + $xml + "' -Encoding UTF8"
        }
    }
    elseif ($Step -eq 'dotnet-list-desktop') {
        $lines = switch ($Case) {
            'no-list-line' { @('Discovered 2 tests in assembly - C:\probe\Probe.Tests.dll (net10.0|x64)') }
            'zero-desktop' { @('Discovered 0 tests in assembly - C:\probe\Probe.App.Tests.dll (net10.0|x64)', 'Discovered 0 tests in assembly - C:\probe\Probe.Core.Tests.dll (net10.0|x64)', 'Discovered 0 tests in 2 assemblies.') }
            'one-assembly' { @('Discovered 1 test in assembly - C:\probe\Probe.Tests.dll (net10.0|x64)', 'Discovered 1 test.') }
            default { @('Discovered 2 tests in 1 assemblies.') }
        }
        foreach ($line in $lines) { $text += "; Write-Output '" + $line + "'" }
    }
    elseif ($Step -eq 'selftests') {
        # The output files of the pause check in both editions, as the runner leaves them (none in the case no-pause-output); ticket 3.5: each has a line CASE.
        $text += "; New-Item -ItemType Directory -Force -Path '" + $SelfTestsDir.Replace("'", "''") + "' | Out-Null"
        if ($Case -ne 'no-pause-output') {
            foreach ($edition in @('5.1', '7')) {
                $line = if ($Case -eq 'dw217' -and $edition -eq '7') { $dw217Line } else { 'stub output of the pause self-test' }
                # Ticket 3.6: the case case-skip has a skipped case in the self-test of edition 7 (no skip is allowed in a self-test).
                $extra = if ($Case -eq 'bad-case-line' -and $edition -eq '7') { ", 'CASE OK stub-selftest-case'" } elseif ($Case -eq 'case-skip' -and $edition -eq '7') { ", 'CASE SKIP stub-selftest-skip: why'" } elseif ($Case -eq 'case-fail-exit-zero' -and $edition -eq '7') { ", 'CASE FAIL stub-selftest-fail'" } else { '' }
                $text += "; Set-Content -LiteralPath '" + (Join-Path $SelfTestsDir ($dw217Check + '-' + $edition + '.out.txt')).Replace("'", "''") + "' -Value @('" + $line + "', 'CASE PASS stub-selftest-case'" + $extra + ')'
            }
        }
        # Ticket 3.6: the JUnit report of node --test that the runner of the self-tests writes (none in the case no-node-report). The case node-todo has a test with a todo.
        if ($Case -ne 'no-node-report') {
            $nodeFile = [System.Security.SecurityElement]::Escape((Join-Path $repoRoot 'tools\stub.test.mjs'))
            $nodeXml = '<?xml version="1.0" encoding="utf-8"?><testsuites><testcase name="stub node test" time="0.001" classname="test" file="' + $nodeFile + '"/>'
            if ($Case -eq 'node-todo') { $nodeXml += '<testcase name="stub node todo" time="0" classname="test" file="' + $nodeFile + '"><skipped type="todo"/></testcase>' }
            $nodeXml += '</testsuites>'
            $text += "; [System.IO.File]::WriteAllText('" + (Join-Path $SelfTestsDir 'node-test.junit.xml').Replace("'", "''") + "', '" + $nodeXml.Replace("'", "''") + "', (New-Object System.Text.UTF8Encoding(`$false)))"
        }
    }
    elseif ($Step -eq 'npm-build-shell') {
        # Ticket 3.23 (AD-20, "Bundle shella w bramce"): the case build-shell-fail prints an error line like the one of Vite and ends with code 1. Any other case keeps the default line and code 0.
        if ($Case -eq 'build-shell-fail') { $code = 1; $text += "; Write-Output 'stub vite error: Could not resolve ""./does-not-exist.css"" from ""shell/src/main.tsx""'" }
    }
    elseif ($Step -eq 'coverage-map') {
        # Ticket 3.3: the map test prints the line `MAP covered=<n> live-only=<n> gap=<n>`; the case map-fail ends with code 1 and a gap, the case no-map-line prints no line.
        if ($Case -eq 'map-fail') { $code = 1; $text += "; Write-Output 'MAP covered=1 live-only=2 gap=1'" }
        elseif ($Case -ne 'no-map-line') { $text += "; Write-Output 'MAP covered=1 live-only=2 gap=0'" }
    }
    elseif ($Step -ceq 'npm-test-edge') {
        # Ticket 4.8 (AD-20): the step of L3 writes the Vitest JSON report in every case and prints the line that the harness prints at each start of Edge (no line in the case edge-no-version-line).
        $text += "; New-Item -ItemType Directory -Force -Path '" + (Split-Path -Parent $VitestReport).Replace("'", "''") + "' | Out-Null"
        $text += "; [System.IO.File]::WriteAllText('" + $VitestReport.Replace("'", "''") + "', '" + (Get-StubVitestReport -Case $Case -Step $Step).Replace("'", "''") + "', (New-Object System.Text.UTF8Encoding(`$false)))"
        # Backlog-37: edge-ansi-version-line prints the line as the Vitest reporter leaves it on a runner (the reset codes of the header `stdout | <file> > <test>` before it, a reset code after it);
        # edge-version-not-at-line-start prints text that is not a color code before it.
        # The line goes through [Console]::Out: pwsh 7 takes the escape characters out of the text of Write-Output when its output is redirected to a file.
        if ($Case -eq 'edge-ansi-version-line') { $text += "; [Console]::Out.WriteLine([string][char]27 + '[22m' + [char]27 + '[39mEDGE version=158.0.4370.61' + [char]27 + '[0m')" }
        elseif ($Case -eq 'edge-version-not-at-line-start') { $text += "; Write-Output 'xEDGE version=158.0.4370.61'" }
        elseif ($Case -ne 'edge-no-version-line') { $text += "; Write-Output 'EDGE version=158.0.0.0-stub'" }
    }
    elseif ($Step -eq 'npm-test' -and $Case -ceq 'step-timeout-orphan') {
        # Backlog-67 (REQ-10): the step starts a middle process that starts a grandchild and ends, so the list of processes has no path to the grandchild, which holds the
        # output file of the step. Then the step sleeps past the time limit.
        $pidPath = Join-Path (Split-Path -Parent $TrxDir) 'stub-grandchild.pid'
        $shell = (Get-ShellPath).Replace("'", "''")
        $middle = "`$g = Start-Process -FilePath '$shell' -ArgumentList '$(ConvertTo-StubArguments -ScriptText 'Start-Sleep -Seconds 120')' -NoNewWindow -PassThru; Set-Content -LiteralPath '" + $pidPath.Replace("'", "''") + "' -Value `$g.Id"
        $text += "; Write-Output 'stub npm-test partial log line before the sleep'; `$m = Start-Process -FilePath '$shell' -ArgumentList '$(ConvertTo-StubArguments -ScriptText $middle)' -NoNewWindow -PassThru; `$m.WaitForExit(); Start-Sleep -Seconds 120"
    }
    elseif ($Step -eq 'npm-test' -and $Case -ceq 'step-output-held') {
        # Backlog-67 (REQ-10): the step sleeps past the time limit while a process of the self-test holds its output file open for a write.
        $text += "; Write-Output 'stub npm-test partial log line before the sleep'; Start-Sleep -Seconds 120"
    }
    elseif ($Step -eq 'npm-test' -and $Case -ne 'step-timeout') {
        # Ticket 3.6: the step writes the Vitest JSON report (none in the case no-vitest-report) and ends with code 1 in the case step-fail.
        if ($Case -eq 'step-fail') { $code = 1 }
        if ($Case -ne 'no-vitest-report') {
            $text += "; New-Item -ItemType Directory -Force -Path '" + (Split-Path -Parent $VitestReport).Replace("'", "''") + "' | Out-Null"
            $text += "; [System.IO.File]::WriteAllText('" + $VitestReport.Replace("'", "''") + "', '" + (Get-StubVitestReport -Case $Case).Replace("'", "''") + "', (New-Object System.Text.UTF8Encoding(`$false)))"
        }
    }
    elseif ($Step -eq 'npm-test' -and $Case -eq 'step-timeout') {
        # Ticket 2.14: the step starts a grandchild in the same console (it writes the pid of the grandchild to <LogDir>\stub-grandchild.pid) and sleeps past the time limit.
        # The self-test then checks that the limit stopped the whole process tree: the grandchild must be gone.
        $pidPath = Join-Path (Split-Path -Parent $TrxDir) 'stub-grandchild.pid'
        $text += "; `$g = Start-Process -FilePath (Get-Process -Id `$PID).Path -ArgumentList '-NoProfile -NonInteractive -Command Start-Sleep -Seconds 120' -NoNewWindow -PassThru"
        # Backlog-37: the step prints a line before it sleeps; the log must keep it after the time limit (the log is written while the step runs).
        $text += "; Write-Output 'stub npm-test partial log line before the sleep'; Set-Content -LiteralPath '" + $pidPath.Replace("'", "''") + "' -Value `$g.Id; Start-Sleep -Seconds 120"
    }
    elseif ($Step -match '^check-[a-z0-9-]+ \[(5\.1|7)\]$') {
        # A pure check: exit 0 unless the case says otherwise; the check of the NODESKTOP line prints it, except in the case that leaves it out of one edition.
        $failsHere = $Case -in @('pure-fail', 'pure-fail-among-parallel') -and $Step -eq 'check-dpad-verdict [7]'
        if ($failsHere) { $code = 1 }
        # Backlog-67: pure-fail-among-parallel writes two lines of its own with a wait between them, so that the outputs of the runs that run at once could mix (REQ-07).
        if ($Case -eq 'pure-fail-among-parallel') { $text += "; Write-Output 'MARK $Step start'; Start-Sleep -Milliseconds 300; Write-Output 'MARK $Step end'" }
        # Backlog-67: pure-timeout: one check sleeps past the time limit; the others end.
        if ($Case -eq 'pure-timeout' -and $Step -eq 'check-run-entries [5.1]') { $text += "; Start-Sleep -Seconds 120" }
        # Backlog-67: pure-report-order: the first run of the table waits for a marker of the second one, which starts beside it, and then 1 s more, so a later run
        # ends before it. With 4 processors or more the pool has 2 runs at once, so a missing marker means that the runs did not run at once; with fewer the pool
        # runs one at a time and the first run does not wait.
        $marker = (Join-Path (Split-Path -Parent $TrxDir) 'stub-second.marker').Replace("'", "''")
        if ($Case -eq 'pure-report-order' -and $Step -eq ($noDesktopCheck + ' [5.1]')) { $text += "; if ([Environment]::ProcessorCount -ge 4) { `$until = (Get-Date).AddSeconds(60); while (-not (Test-Path -LiteralPath '$marker') -and (Get-Date) -lt `$until) { Start-Sleep -Milliseconds 100 }; if (-not (Test-Path -LiteralPath '$marker')) { Write-Output 'stub: the second check did not run beside the first'; exit 1 }; Start-Sleep -Seconds 1 }" }
        if ($Case -eq 'pure-report-order' -and $Step -eq ($noDesktopCheck + ' [7]')) { $text += "; Set-Content -LiteralPath '$marker' -Value done" }
        # Ticket 3.5: every pure check prints a line CASE. The case bad-case-line prints a line that is not a CASE line in one step and the same case twice in another.
        if ($Case -eq 'bad-case-line' -and $Step -eq 'check-dpad-verdict [7]') { $text += "; Write-Output 'CASE OK stub-case'" }
        elseif ($failsHere) { $text += "; Write-Output 'CASE FAIL stub-case'; Write-Output '    stub detail of the failure'" }
        elseif ($Case -eq 'bad-case-line' -and $Step -eq 'check-dpad-login-step [5.1]') { $text += "; Write-Output 'CASE PASS stub-case'; Write-Output 'CASE PASS stub-case'" }
        # Ticket 3.29: the case case-fail-exit-zero prints a failed case and keeps the exit code 0 (only the case pure-fail sets the code 1 in this branch).
        elseif ($Case -eq 'case-fail-exit-zero' -and $Step -eq 'check-dpad-verdict [5.1]') { $text += "; Write-Output 'CASE FAIL stub-case'" }
        else { $text += "; Write-Output 'CASE PASS stub-case'" }
        # A case that the check leaves out with -NoDesktop is a line CASE SKIP with the reason (ticket 3.5: the record of it has the field reason). Ticket 3.6, 3.21: 8 cases of
        # the reason -NoDesktop, with their own names, as the real check, so that the count of the lines can be compared with the line NODESKTOP (DW-428). The case nodesktop-count-mismatch has
        # 7 lines -NoDesktop in edition 7. Ticket 4.7: the real check has no deferred case (DEFERRED excluded=0); the case deferred-skip-line prints one line `CASE SKIP stub-deferred-case-1: deferred DW-409`
        # in edition 7, a reason that the gate does not allow any more.
        if ($Step.StartsWith($noDesktopCheck + ' ')) {
            $skipCount = if ($Case -eq 'nodesktop-count-mismatch' -and $Step -eq ($noDesktopCheck + ' [7]')) { 7 } else { 8 }
            for ($k = 1; $k -le $skipCount; $k++) { $text += "; Write-Output 'CASE SKIP stub-skipped-case-" + $k + ": -NoDesktop'" }
            if ($Case -eq 'deferred-skip-line' -and $Step -eq ($noDesktopCheck + ' [7]')) { $text += "; Write-Output 'CASE SKIP stub-deferred-case-1: deferred DW-409'" }
        }
        # The last lines of the check. The case no-nodesktop-line leaves out the line NODESKTOP, and the case no-deferred-line the line DEFERRED, in edition 5.1. The line DEFERRED has the count 0,
        # and the case deferred-above-zero has the count 1 in edition 7 (ticket 4.7: a count above 0 is a FAIL of the step).
        if ($Step.StartsWith($noDesktopCheck + ' ') -and -not ($Case -eq 'no-nodesktop-line' -and $Step -eq ($noDesktopCheck + ' [5.1]'))) { $text += "; Write-Output 'NODESKTOP excluded=8'" }
        if ($Step.StartsWith($noDesktopCheck + ' ') -and -not ($Case -eq 'no-deferred-line' -and $Step -eq ($noDesktopCheck + ' [5.1]'))) {
            $deferredLineCount = if ($Case -eq 'deferred-above-zero' -and $Step -eq ($noDesktopCheck + ' [7]')) { 1 } else { 0 }
            $text += "; Write-Output 'DEFERRED excluded=" + $deferredLineCount + "'"
        }
        # The case case-skip: a check other than the one of the allowed skips prints a skip (a tool that it needs is missing).
        if ($Case -eq 'case-skip' -and $Step -eq 'check-dpad-verdict [5.1]') { $text += "; Write-Output 'CASE SKIP stub-skip: pwsh is not installed'" }
    }
    return $text + "; exit $code"
}

function Get-PureCheckHosts {
    # The PowerShell hosts of the pure checks: Windows PowerShell 5.1 and pwsh 7, each a full path or '' when it is not found.
    # Same host choice as run-all-check-selftests.ps1 (copied, not imported).
    $windowsPowerShell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    if (-not (Test-Path -LiteralPath $windowsPowerShell)) { $found = Get-Command powershell.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1; $windowsPowerShell = if ($found) { $found.Source } else { '' } }
    $pwshCommand = Get-Command pwsh.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    $pwshPath = if ($null -ne $pwshCommand) { $pwshCommand.Source } else { '' }
    return [pscustomobject]@{ WindowsPowerShell = $windowsPowerShell; Pwsh = $pwshPath }
}

function Get-PureCheckSteps {
    # Ticket 2.6: the pure checks, two steps each. A host that is missing is a FAIL of the step with the reason. Ticket 2.14: the hosts are looked up in a stub run too
    # (the stub steps still run in the shell of this script), so that the self-test case no-host can check the real lookup.
    param([string]$TrxDir, [string]$SelfTestsDir)
    $steps = New-Object System.Collections.Generic.List[object]
    $hosts = Get-PureCheckHosts
    foreach ($row in $pureCheckTable) {
        foreach ($edition in @('5.1', '7')) {
            $name = '{0} [{1}]' -f $row.Check, $edition
            $hostPath = if ($edition -eq '5.1') { $hosts.WindowsPowerShell } else { $hosts.Pwsh }
            $hostError = ''
            if ($hostPath -eq '') { $hostError = if ($edition -eq '5.1') { 'powershell.exe (Windows PowerShell 5.1) not found' } else { 'pwsh.exe (PowerShell 7) not found' } }
            if ($StubCase -ne '') {
                $filePath = Get-ShellPath
                $arguments = ConvertTo-StubArguments -ScriptText (Get-StubScript -Step $name -Case $StubCase -TrxDir $TrxDir -SelfTestsDir $SelfTestsDir)
            }
            else {
                $filePath = $hostPath
                $arguments = ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{0}" {1}' -f (Join-Path (Join-Path $repoRoot 'tools') ($row.Check + '.ps1')), $row.Args).TrimEnd()
            }
            $steps.Add([pscustomobject]@{ Name = $name; LogName = ('{0}-{1}' -f $row.Check, $edition); FilePath = $filePath; Args = $arguments; Dir = $repoRoot; Pure = $true; Check = $row.Check; Edition = $edition; HostError = $hostError; LimitMinutes = $row.LimitMinutes })
        }
    }
    return $steps.ToArray()
}

function Get-GateSteps {
    # The steps of this run: the table, with the program, the folder and the arguments filled in (stubs in a self-test child).
    # Ticket 3.3: the 14 steps of the pure checks follow the row selftests, so the last row of the table (coverage-map) is the last step.
    param([string]$TrxDir, [string]$SelfTestsDir, [string]$InventoryDir, [string]$LogDir)
    $dotnet = Get-Command dotnet.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    $npm = Get-Command npm.cmd -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    $steps = New-Object System.Collections.Generic.List[object]
    foreach ($row in $stepTable) {
        $dir = if ($row.Dir -eq 'web') { Join-Path $repoRoot 'web' } else { $repoRoot }
        # Ticket 3.6: the Vitest JSON report of a step of $vitestStepRunners is <LogDir>\<step>.vitest.json (outside the folder inventory); Invoke-GateStep reads it from the same place.
        $vitestReport = Join-Path $LogDir ($row.Name + '.vitest.json')
        if ($StubCase -ne '') {
            $filePath = Get-ShellPath
            $arguments = ConvertTo-StubArguments -ScriptText (Get-StubScript -Step $row.Name -Case $StubCase -TrxDir $TrxDir -SelfTestsDir $SelfTestsDir -VitestReport $vitestReport)
        }
        elseif ($row.Tool -eq 'shell') {
            $filePath = Get-ShellPath
            $arguments = $row.Args.Replace('{tools}', (Join-Path $repoRoot 'tools')).Replace('{selftests}', $SelfTestsDir).Replace('{inventory}', $InventoryDir)
        }
        else {
            $tool = if ($row.Tool -eq 'dotnet') { $dotnet } else { $npm }
            $filePath = if ($null -ne $tool) { $tool.Source } else { $row.Tool }
            $arguments = $row.Args.Replace('{trx}', $TrxDir).Replace('{vitestreport}', $vitestReport)
        }
        $steps.Add([pscustomobject]@{ Name = $row.Name; LogName = $row.Name; FilePath = $filePath; Args = $arguments; Dir = $dir; Pure = $false; Check = ''; Edition = ''; HostError = ''; LimitMinutes = $row.LimitMinutes })
        if ($row.Name -eq 'selftests') { foreach ($pureStep in @(Get-PureCheckSteps -TrxDir $TrxDir -SelfTestsDir $SelfTestsDir)) { $steps.Add($pureStep) } }
    }
    return $steps.ToArray()
}

function Get-DotnetSdkVersion {
    # Ticket 3.28 (AD-20, "Report of the gate"): the SDK this run used, for the line `DOTNET-SDK version=<x>`. One call of `dotnet --version` in the repo folder (global.json is there).
    # <x> is the one non-empty line of stdout when the process started, ended in time with code 0 and the line is a version; any other result is `n/a`. The whole output goes to dotnet-version.log.
    # The result is for the report only: nothing in this function can fail the gate. In a self-test child ($StubCase) a stub replaces the program.
    param([string]$Folder)
    try {
        $outPath = Join-Path $Folder 'dotnet-version.out.tmp'
        $errPath = Join-Path $Folder 'dotnet-version.err.tmp'
        $logPath = Join-Path $Folder 'dotnet-version.log'
        if ($StubCase -ne '') {
            $stubText = switch ($StubCase) {
                'dotnet-version-error' { "[Console]::Error.WriteLine('stub: the SDK of global.json is not installed'); exit 1" }
                'dotnet-version-garbage' { "Write-Output 'stub'; Write-Output 'not a version'" }
                default { "Write-Output '10.0.999-stub'" }
            }
            # dotnet-version-missing: the program is not there, so the process does not start.
            $filePath = if ($StubCase -eq 'dotnet-version-missing') { Join-Path $Folder 'no-such-dotnet.exe' } else { Get-ShellPath }
            $arguments = ConvertTo-StubArguments -ScriptText $stubText
        }
        else {
            $dotnet = Get-Command dotnet.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
            $filePath = if ($null -ne $dotnet) { $dotnet.Source } else { 'dotnet' }
            $arguments = '--version'
        }
        $run = Invoke-TimedChild -FilePath $filePath -ArgumentList $arguments -WorkingDirectory $repoRoot -OutPath $outPath -ErrPath $errPath -LimitMinutes 1
        $stdout = Read-LogText -Path $outPath
        [void](Merge-StepLog -OutPath $outPath -ErrPath $errPath -LogPath $logPath)
        if (-not $run.Started) { [System.IO.File]::AppendAllText($logPath, 'could not start ' + $filePath + ': ' + $run.StartError + "`n") }
        if (-not $run.Ok) { return 'n/a' }
        $lines = @($stdout -split "`r?`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ -ne '' })
        if ($lines.Count -ne 1 -or $lines[0] -notmatch '^\d+\.\d+\.\d+(?:[-+][0-9A-Za-z.+-]+)?$') { return 'n/a' }
        return $lines[0]
    }
    catch { return 'n/a' }
}

function Write-StepVerdict {
    # `PASS|FAIL <step> <s> s`; for a FAIL the reason and the last 20 lines of the log of the step.
    param([string]$Name, [double]$Seconds, [bool]$Ok, [string]$Reason, [string]$LogPath)
    $verdict = if ($Ok) { 'PASS' } else { 'FAIL' }
    Write-Host ('{0} {1} {2} s' -f $verdict, $Name, (Format-Seconds $Seconds))
    if (-not $Ok) {
        if ($Reason -ne '') { Write-Host ('     ' + $Reason) }
        if ($LogPath -ne '' -and (Test-Path -LiteralPath $LogPath)) {
            # The log is UTF-8 without a BOM; Windows PowerShell 5.1 reads such a file as ANSI unless told.
            try { foreach ($line in @(Get-Content -LiteralPath $LogPath -Tail 20 -Encoding UTF8 -ErrorAction Stop)) { Write-Host ('     ' + $line) } }
            catch { Write-Host ('     could not read the log: ' + ($_.Exception.Message -replace '\s+', ' ')) }
        }
    }
}

function Get-PauseOutputProblems {
    # DW-217 (R10): the problems in the output files that the runner of the self-tests left in a folder, for the pause check in each edition.
    # A missing .out.txt file is a problem (the guard that finds nothing fails), and so is the DW-217 line in a .out.txt or .err.txt file.
    param([string]$Folder)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($edition in @('5.1', '7')) {
        $outName = '{0}-{1}.out.txt' -f $dw217Check, $edition
        $errName = '{0}-{1}.err.txt' -f $dw217Check, $edition
        if (-not (Test-Path -LiteralPath (Join-Path $Folder $outName))) { $problems.Add('no output file ' + $outName + ' of the self-test in ' + $Folder); continue }
        foreach ($name in @($outName, $errName)) {
            if ((Read-LogText -Path (Join-Path $Folder $name)).Contains($dw217Line)) { $problems.Add('DW-217: ' + $name + ' has the line "' + $dw217Line + '"') }
        }
    }
    return $problems.ToArray()
}

function New-StepRun {
    # The run of a step for the pool: its program, its output files (<step>.out.tmp and <step>.err.tmp), its time limit and, for a pure check, its group and PSModulePath.
    param($Step, [string]$Folder)
    # Backlog-37 (AD-20, "Czas bramki"): each step has a time limit of its own (the column LimitMinutes of the tables); -StepTimeoutMinutes is the upper bound. The step logs are written while the step runs (<step>.out.tmp and
    # <step>.err.tmp), so a job that is cancelled in the middle of a step leaves the partial log of it.
    $limitMinutes = [Math]::Min([double]$Step.LimitMinutes, $StepTimeoutMinutes)
    $environment = @{}
    $group = ''
    if ($Step.Pure) {
        # DW-182: a Windows PowerShell child started from pwsh 7 inherits a PSModulePath without its own modules; the pure checks get the Machine and User values.
        $environment['PSModulePath'] = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
        $group = [string]$pureCheckGroups[$Step.Check]
    }
    return [pscustomobject]@{ FilePath = $Step.FilePath; ArgumentList = $Step.Args; WorkingDirectory = $Step.Dir; OutPath = (Join-Path $Folder ($Step.LogName + '.out.tmp')); ErrPath = (Join-Path $Folder ($Step.LogName + '.err.tmp')); LimitMinutes = $limitMinutes; Group = $group; Environment = $environment }
}

function Invoke-GateStep {
    # Runs one step, or takes the run that the pool already made (-Run), then judges it and writes its verdict. Returns Ok, Seconds and, for the two dotnet steps, their counts (Trx or Desktop). The step selftests also reads <Folder>\selftests. Ticket 4.8: Version is the value of the last line `EDGE version=<x>` of the log of the step npm-test-edge ($null for any other step, or when the log has none).
    param($Step, [string]$Folder, [string]$TrxDir, $Run = $null)
    $logPath = Join-Path $Folder ($Step.LogName + '.log')
    $outPath = Join-Path $Folder ($Step.LogName + '.out.tmp')
    $errPath = Join-Path $Folder ($Step.LogName + '.err.tmp')
    $inventoryDir = Join-Path $Folder 'inventory'
    if ($Step.HostError -ne '') {
        # The PowerShell host of a pure check is missing: a FAIL of the step with the reason, the gate goes on.
        Write-StepVerdict -Name $Step.Name -Seconds 0 -Ok $false -Reason $Step.HostError -LogPath ''
        return [pscustomobject]@{ Name = $Step.Name; Ok = $false; Seconds = 0.0; Trx = $null; Desktop = $null; Pure = $Step.Pure; Check = $Step.Check; Excluded = $null; Deferred = $null; Map = $null; Version = $null }
    }
    if ($null -eq $Run) {
        # An error of the pool itself is a FAIL of the step with its text, so the gate still ends with its report (REQ-10).
        try { $Run = @(Invoke-ProcessPool -Runs @(New-StepRun -Step $Step -Folder $Folder))[0] }
        catch { $Run = [pscustomobject]@{ Started = $false; Ok = $false; Seconds = 0.0; Code = $null; TimedOut = $false; StartError = ('the pool failed: ' + ($_.Exception.Message -replace '\s+', ' ')); LimitMinutes = 0.0 } }
    }
    $mergeProblem = Merge-StepLog -OutPath $outPath -ErrPath $errPath -LogPath $logPath
    $ok = $Run.Ok
    $reason = ''
    $trx = $null
    $desktop = $null
    $excluded = $null
    $deferred = $null
    $map = $null
    $browserVersion = $null
    if (-not $run.Started) { $reason = 'the process did not start: ' + $run.StartError }
    elseif ($run.TimedOut) { $reason = 'timed out after {0} min, the process tree was stopped' -f $run.LimitMinutes.ToString($invariant) }
    elseif (-not $run.Ok) { $reason = 'exit code {0}' -f $run.Code }
    # Backlog-67 (REQ-10): an output file that could not be read is a FAIL of the step, never a silent loss of its text.
    if ($mergeProblem -ne '') { $ok = $false; $reason = (@($reason, $mergeProblem) | Where-Object { $_ -ne '' }) -join '; ' }
    # Backlog-67 (REQ-10): an error of the judging is a FAIL of the step with its text, and the gate goes on.
    try {
        if ($Step.Name -eq 'dotnet-test') {
            $trx = Get-TrxCounts -TrxDir $TrxDir
            if ($trx.Files -eq 0 -or $trx.Results -eq 0 -or -not $trx.Parsed) {
                $ok = $false
                if ($reason -eq '') { $reason = 'no TRX result found under ' + $TrxDir }
            }
            elseif ($trx.Failed -gt 0 -and $reason -eq '') { $ok = $false; $reason = '{0} test(s) failed' -f $trx.Failed }
            elseif ($trx.Failed -gt 0) { $ok = $false }
            # Ticket 3.5 (AD-22): the inventory of the tests of this run. A result without a TestMethod is a FAIL of the step and no file is written (the map test then
            # says "no inventory for runner dotnet"); a TRX that cannot be read is already a FAIL above.
            if ($trx.Files -gt 0 -and $trx.Results -gt 0 -and $trx.Parsed) {
                $inventoryProblems = @($trx.Problems)
                if ($inventoryProblems.Count -eq 0) {
                    $writeProblem = Write-InventoryFile -Path (Join-Path $inventoryDir 'dotnet.jsonl') -Lines $trx.Records
                    if ($writeProblem -ne '') { $inventoryProblems = @($writeProblem) }
                }
                if ($inventoryProblems.Count -gt 0) { $ok = $false; $reason = (@($reason) + (Join-Problems -Problems $inventoryProblems) | Where-Object { $_ -ne '' }) -join '; ' }
            }
        }
        elseif ($Step.Name -eq 'dotnet-list-desktop') {
            $desktop = Get-DiscoveredCount -Text (Read-LogText -Path $logPath)
            if ($null -eq $desktop) {
                $ok = $false
                if ($reason -eq '') { $reason = 'no total line "Discovered <n> tests in <m> assemblies." or "Discovered <n> tests." in the log' }
            }
        }
        elseif ($vitestStepRunners.Contains($Step.Name)) {
            # Ticket 3.6 (AD-22, AD-20): the inventory of the Vitest JSON report of this step (no new run of the tests: only the reporter). A skipped, pending or todo test is a FAIL of the step, and so is a
            # report that is not there, a test file without a test and a test file outside web/. The inventory file is written when the report is JSON, so the other steps and the map test still go on.
            $vitestRunner = $vitestStepRunners[$Step.Name]
            $found = Get-VitestInventory -ReportPath (Join-Path $Folder ($Step.LogName + '.vitest.json')) -WebDir (Join-Path $repoRoot 'web')
            $vitestProblems = New-Object System.Collections.Generic.List[string]
            foreach ($problem in $found.Problems) { $vitestProblems.Add($problem) }
            if ($null -ne $found.Grouped) {
                $grouped = Get-RunnerRecords -Runner $vitestRunner -Rows $found.Grouped
                foreach ($problem in (Get-ResultProblems -Label $vitestRunner -Grouped $grouped)) { $vitestProblems.Add($problem) }
                $writeProblem = Write-InventoryFile -Path (Join-Path $inventoryDir ($vitestRunner + '.jsonl')) -Lines $grouped.Records
                if ($writeProblem -ne '') { $vitestProblems.Add($writeProblem) }
            }
            if ($vitestRunner -ceq 'vitest-edge') {
                # Ticket 4.8 (AD-20): the last line `EDGE version=<x>` of the log of the step is the version of the browser that the harness started; the report prints it. No line: the guard that finds nothing fails.
                # Backlog-37: on a runner the Vitest reporter writes color codes (SGR, `ESC[<n>m`), and the codes that close the color of its header `stdout | <file> > <test>` come before the line of the harness.
                # The guard takes the SGR codes out of the text first, then needs the same line from its start: other text before the line, or an empty version, is still a FAIL.
                $versionMatches = @([regex]::Matches(([regex]::Replace((Read-LogText -Path $logPath), '\x1B\[[0-9;]*m', '')), '(?m)^EDGE version=(\S+)[ \t\r]*$'))
                if ($versionMatches.Count -gt 0) { $browserVersion = $versionMatches[$versionMatches.Count - 1].Groups[1].Value }
                else { $vitestProblems.Add('no line "EDGE version=<x>" in the log') }
            }
            if ($vitestProblems.Count -gt 0) { $ok = $false; $reason = (@($reason) + (Join-Problems -Problems $vitestProblems.ToArray()) | Where-Object { $_ -ne '' }) -join '; ' }
        }
        elseif ($Step.Name -eq 'selftests') {
            $problems = @(Get-PauseOutputProblems -Folder (Join-Path $Folder 'selftests'))
            if ($problems.Count -gt 0) { $ok = $false; $reason = (@($reason) + $problems | Where-Object { $_ -ne '' }) -join '; ' }
            # Ticket 3.6 (AD-22, AD-20): the inventory of the runner node, from the JUnit report that the runner of the self-tests writes. A skip or a todo of node --test is a FAIL of this step.
            $nodeFound = Get-NodeInventory -ReportPath (Join-Path (Join-Path $Folder 'selftests') 'node-test.junit.xml') -RepoDir $repoRoot
            $nodeProblems = New-Object System.Collections.Generic.List[string]
            foreach ($problem in $nodeFound.Problems) { $nodeProblems.Add($problem) }
            if ($null -ne $nodeFound.Grouped) {
                $nodeGrouped = Get-RunnerRecords -Runner 'node' -Rows $nodeFound.Grouped
                foreach ($problem in (Get-ResultProblems -Label 'node' -Grouped $nodeGrouped)) { $nodeProblems.Add($problem) }
                $writeProblem = Write-InventoryFile -Path (Join-Path $inventoryDir 'node.jsonl') -Lines $nodeGrouped.Records
                if ($writeProblem -ne '') { $nodeProblems.Add($writeProblem) }
            }
            if ($nodeProblems.Count -gt 0) { $ok = $false; $reason = (@($reason) + (Join-Problems -Problems $nodeProblems.ToArray()) | Where-Object { $_ -ne '' }) -join '; ' }
            # Ticket 3.5 (AD-22): cases.jsonl is made here, also when it stays empty (no file means the step did not run); the pure checks append to it. One record for each
            # line CASE of the file <check>-<edition>.out.txt of a self-test (the files of node --test do not have that name).
            $caseRecords = New-Object System.Collections.Generic.List[string]
            $caseProblems = New-Object System.Collections.Generic.List[string]
            $selftestsFolder = Join-Path $Folder 'selftests'
            if (Test-Path -LiteralPath $selftestsFolder -PathType Container) {
                foreach ($outFile in @(Get-ChildItem -LiteralPath $selftestsFolder -Filter '*.out.txt' -File | Sort-Object Name)) {
                    if ($outFile.Name -cmatch '^(check-[a-z0-9-]+)-(5\.1|7)\.out\.txt\z') { $selfCheck = $Matches[1]; $selfEdition = $Matches[2] } else { continue }
                    $found = Get-CaseRecords -Text (Read-LogText -Path $outFile.FullName) -Runner 'selftest' -Check $selfCheck -Edition $selfEdition -Where $outFile.Name
                    foreach ($record in $found.Records) { $caseRecords.Add($record) }
                    foreach ($problem in $found.Problems) { $caseProblems.Add($problem) }
                    # Ticket 3.6 (AD-20, "Skips of every runner"): no skip is allowed in a self-test, whatever its reason.
                    foreach ($skip in $found.Skips) { $caseProblems.Add(('{0}: the case "{1}" is skipped ({2}), and the gate allows no skip in a self-test' -f $outFile.Name, $skip.Case, $skip.Reason)) }
                    # Ticket 3.29 (retro D1): a CASE FAIL record is a FAIL of this step, also when the exit code is 0 (like Vitest and node).
                    foreach ($failedCase in $found.Fails) { $caseProblems.Add(('{0}: the case "{1}" failed' -f $outFile.Name, $failedCase)) }
                }
            }
            $writeProblem = Write-InventoryFile -Path (Join-Path $inventoryDir 'cases.jsonl') -Lines $caseRecords.ToArray()
            if ($writeProblem -ne '') { $caseProblems.Add($writeProblem) }
            if ($caseProblems.Count -gt 0) { $ok = $false; $reason = (@($reason) + (Join-Problems -Problems $caseProblems.ToArray()) | Where-Object { $_ -ne '' }) -join '; ' }
        }
        elseif ($Step.Name -eq 'coverage-map') {
            # Ticket 3.3: the last line `MAP covered=<n> live-only=<n> gap=<n>` of the log (the map test prints it before its verdict). No line: the guard that finds nothing fails.
            $map = Get-MapCounts -Text (Read-LogText -Path $logPath)
            if ($null -eq $map) {
                $ok = $false
                $reason = (@($reason) + 'no line "MAP covered=<n> live-only=<n> gap=<n>" in the log' | Where-Object { $_ -ne '' }) -join '; '
            }
        }
        elseif ($Step.Check -eq $noDesktopCheck) {
            # The last line `NODESKTOP excluded=<n>` of the log: how many desktop cases this run of the check left out; and the last line `DEFERRED excluded=<n>` (ticket 3.21): how many deferred
            # Edge cases it left out. No line: the guard that finds nothing fails (a missing DEFERRED line is not 0). Ticket 4.7: n above 0 is a FAIL too, because no Edge case may be deferred.
            $excludedText = Read-LogText -Path $logPath
            $excluded = Get-CountLine -Text $excludedText -Name 'NODESKTOP'
            $deferred = Get-CountLine -Text $excludedText -Name 'DEFERRED'
            if ($null -eq $excluded) {
                $ok = $false
                $reason = (@($reason) + 'no line "NODESKTOP excluded=<n>" in the log' | Where-Object { $_ -ne '' }) -join '; '
            }
            if ($null -eq $deferred) {
                $ok = $false
                $reason = (@($reason) + 'no line "DEFERRED excluded=<n>" in the log' | Where-Object { $_ -ne '' }) -join '; '
            }
            elseif ($deferred -gt 0) {
                $ok = $false
                $reason = (@($reason) + ('the line "DEFERRED excluded={0}": no Edge case may be deferred (DW-409 is closed)' -f $deferred) | Where-Object { $_ -ne '' }) -join '; '
            }
        }
        if ($Step.Pure) {
            # Ticket 3.5 (AD-22): one record for each line CASE of the log of a pure check, appended to cases.jsonl (also for check-checks-module: not an elseif of the chain above).
            $found = Get-CaseRecords -Text (Read-LogText -Path $logPath) -Runner 'check' -Check $Step.Check -Edition $Step.Edition -Where $Step.Name
            $caseProblems = New-Object System.Collections.Generic.List[string]
            foreach ($problem in $found.Problems) { $caseProblems.Add($problem) }
            # Ticket 3.6 (AD-20, "Skips of every runner"): the only allowed skips are the cases that check-checks-module leaves out with a reason of $allowedSkipReasons. Any other skip is a FAIL of this step.
            $reasonCounts = @{}
            foreach ($skip in $found.Skips) {
                if ($Step.Check -ceq $noDesktopCheck -and ($allowedSkipReasons -ccontains $skip.Reason)) { $reasonCounts[$skip.Reason] = 1 + [int]$reasonCounts[$skip.Reason] }
                else { $caseProblems.Add(('{0}: the case "{1}" is skipped with the reason "{2}", which is not an allowed skip (the only ones are "{3}" in {4})' -f $Step.Name, $skip.Case, $skip.Reason, ($allowedSkipReasons -join '" and "'), $noDesktopCheck)) }
            }
            # Ticket 3.29 (retro D1): a CASE FAIL record of this step is a FAIL of this step, also when the exit code is 0 (like Vitest and node).
            foreach ($failedCase in $found.Fails) { $caseProblems.Add(('{0}: the case "{1}" failed' -f $Step.Name, $failedCase)) }
            if ($Step.Check -ceq $noDesktopCheck) {
                # DW-428: the number of the lines CASE SKIP -NoDesktop must be the number that the check prints in its own line NODESKTOP excluded=<n>. Ticket 4.7: no other reason is allowed, so the
                # line DEFERRED excluded=<n> is not compared with any lines (a count above 0 is a FAIL above). A missing NODESKTOP line is already a FAIL above, and its count is not compared.
                if ($null -ne $excluded -and [int]$reasonCounts['-NoDesktop'] -ne $excluded) { $caseProblems.Add(('{0}: {1} lines "CASE SKIP <case>: -NoDesktop" but the line "NODESKTOP excluded={2}"' -f $Step.Name, [int]$reasonCounts['-NoDesktop'], $excluded)) }
            }
            $writeProblem = Write-InventoryFile -Path (Join-Path $inventoryDir 'cases.jsonl') -Lines $found.Records -Append
            if ($writeProblem -ne '') { $caseProblems.Add($writeProblem) }
            if ($caseProblems.Count -gt 0) { $ok = $false; $reason = (@($reason) + (Join-Problems -Problems $caseProblems.ToArray()) | Where-Object { $_ -ne '' }) -join '; ' }
        }
    }
    catch {
        $ok = $false
        $reason = (@($reason) + ('the gate could not judge the step: ' + ($_.Exception.Message -replace '\s+', ' ')) | Where-Object { $_ -ne '' }) -join '; '
    }
    Write-StepVerdict -Name $Step.Name -Seconds $run.Seconds -Ok $ok -Reason $reason -LogPath $logPath
    if ($null -ne $trx -and -not $ok) {
        foreach ($name in $trx.FailedNames) { Write-Host ('     failed: ' + $name) }
    }
    return [pscustomobject]@{ Name = $Step.Name; Ok = $ok; Seconds = $run.Seconds; Trx = $trx; Desktop = $desktop; Pure = $Step.Pure; Check = $Step.Check; Excluded = $excluded; Deferred = $deferred; Map = $map; Version = $browserVersion }
}

function Invoke-PureSteps {
    # Backlog-67: the pure checks run in the pool, at most Get-ParallelLimit at once, and are judged and reported one by one in the order of the table. Each one
    # writes its own log. A step with no PowerShell host is judged without a run. A step for which the pool gave no result is a FAIL.
    param([object[]]$Steps, [string]$Folder, [string]$TrxDir)
    $runs = @(foreach ($step in $Steps) { if ($step.HostError -eq '') { New-StepRun -Step $step -Folder $Folder } })
    $at = 0
    $poolError = ''
    try {
        Invoke-ProcessPool -Runs $runs -Limit (Get-ParallelLimit) | ForEach-Object {
            $done = $_
            while ($at -lt $Steps.Count -and $Steps[$at].HostError -ne '') { Invoke-GateStep -Step $Steps[$at] -Folder $Folder -TrxDir $TrxDir; $at++ }
            Invoke-GateStep -Step $Steps[$at] -Folder $Folder -TrxDir $TrxDir -Run $done
            $at++
        }
    }
    # An error of the pool itself must not end the gate with no report (REQ-10): each step that has no result yet is a FAIL with its text.
    catch { $poolError = ': ' + ($_.Exception.Message -replace '\s+', ' ') }
    for (; $at -lt $Steps.Count; $at++) {
        $lost = [pscustomobject]@{ Started = $false; Ok = $false; Seconds = 0.0; Code = $null; TimedOut = $false; StartError = ('the pool gave no result for this run' + $poolError); LimitMinutes = 0.0 }
        Invoke-GateStep -Step $Steps[$at] -Folder $Folder -TrxDir $TrxDir -Run $lost
    }
}

function Get-GateMutex {
    # Takes the named mutex, waits for it (one line when it is held) and takes it over from a run that ended without releasing it.
    # The mutex belongs to the thread that took it, so the caller releases it on the same thread.
    param([string]$Name, [double]$WaitMinutes)
    $mutex = New-Object System.Threading.Mutex($false, $Name)
    $held = $false
    $abandoned = $false
    try { $held = $mutex.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $held = $true; $abandoned = $true }
    if (-not $held) {
        Write-Host ('waiting for {0}: another gate run holds it' -f $Name)
        try { $held = $mutex.WaitOne([int]($WaitMinutes * 60 * 1000)) } catch [System.Threading.AbandonedMutexException] { $held = $true; $abandoned = $true }
    }
    if ($abandoned) { Write-Host ('info: {0} was left by a gate run that ended without releasing it; taken' -f $Name) }
    return [pscustomobject]@{ Mutex = $mutex; Held = $held }
}

function Initialize-GateLogDir {
    # Ticket 3.1 (DW-418): makes the -LogDir folder new for this run. Called under the gate mutex, before the first step. Returns '' or the reason it failed.
    # A folder that has the marker file is a folder of an earlier gate run: all its contents except the marker are deleted. The folder itself and the marker stay,
    # so a failed delete leaves a folder that the next run can clean, and a shell whose current folder is -LogDir does not stop the delete.
    # A folder without the marker that is not empty is not ours: it is not touched. An empty folder without the marker is allowed. Then the folder and the marker are made.
    param([string]$Path)
    $markerPath = Join-Path $Path $logDirMarker
    if (Test-Path -LiteralPath $Path -PathType Container) {
        $hasMarker = Test-Path -LiteralPath $markerPath -PathType Leaf
        # A folder that cannot be read is not a folder that is empty: the gate must not write its marker in it (the next run would delete it).
        $children = @()
        try { $children = @(Get-ChildItem -LiteralPath $Path -Force -ErrorAction Stop) }
        catch { return ('could not read {0}: {1}' -f $Path, $_.Exception.Message) }
        if (-not $hasMarker -and $children.Count -gt 0) {
            return ('{0} has no {1} file and is not empty, so it is not a folder of the gate: give another -LogDir, or examine it and delete it by hand if it is a gate folder from before ticket 3.1' -f $Path, $logDirMarker)
        }
        if ($hasMarker) {
            # Up to 3 tries, 500 ms apart: a short hold of a file (an indexer, an antivirus) is not a FAIL.
            $deleteFailed = $false
            $deleteError = ''
            for ($attempt = 1; $attempt -le 3; $attempt++) {
                $deleteFailed = $false
                $deleteError = ''
                try {
                    foreach ($child in @(Get-ChildItem -LiteralPath $Path -Force -ErrorAction Stop | Where-Object { $_.Name -ne $logDirMarker })) { Remove-Item -LiteralPath $child.FullName -Recurse -Force -ErrorAction Stop }
                }
                catch { $deleteFailed = $true; $deleteError = $_.Exception.Message }
                if (-not $deleteFailed) { break }
                if ($attempt -lt 3) { Start-Sleep -Milliseconds 500 }
            }
            if ($deleteFailed) { return ('could not delete the contents of {0} after 3 tries: {1}' -f $Path, $deleteError) }
        }
    }
    try {
        [void][System.IO.Directory]::CreateDirectory($Path)
        [System.IO.File]::WriteAllText($markerPath, 'This folder belongs to tools/run-gates.ps1. The next gate run with this -LogDir deletes all its contents.')
    }
    catch { return ('could not make {0}: {1}' -f $Path, $_.Exception.Message) }
    return ''
}

function Start-MutexHolder {
    # A child that takes the mutex, writes the signal file, holds it for some seconds and then releases it (or ends without releasing it).
    param([string]$Name, [int]$HoldSeconds, [bool]$Release, [string]$SignalPath, [string]$Folder)
    $text = "`$m = New-Object System.Threading.Mutex(`$false, '{0}'); [void]`$m.WaitOne(); Set-Content -LiteralPath '{1}' -Value held; Start-Sleep -Seconds {2}" -f $Name, $SignalPath, $HoldSeconds
    if ($Release) { $text += '; $m.ReleaseMutex()' }
    $process = Start-Process -FilePath (Get-ShellPath) -ArgumentList (ConvertTo-StubArguments -ScriptText $text) -NoNewWindow -PassThru -RedirectStandardOutput (Join-Path $Folder 'holder.out.txt') -RedirectStandardError (Join-Path $Folder 'holder.err.txt')
    $handle = $process.Handle
    $until = (Get-Date).AddSeconds(30)
    while (-not (Test-Path -LiteralPath $SignalPath) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 100 }
    return $process
}

function Start-FileHolder {
    # Backlog-67 (REQ-10): a process outside the tree of the gate that waits for a file with text, opens it for a write (as a process that outlived a step holds its
    # output), writes the signal file and holds it until the self-test stops it.
    param([string]$Path, [string]$SignalPath, [string]$Folder)
    $template = @'
$stream = $null
$until = (Get-Date).AddSeconds(120)
while ($null -eq $stream -and (Get-Date) -lt $until) {
    try {
        $opened = New-Object System.IO.FileStream('__PATH__', 'Open', 'Write', 'ReadWrite')
        if ($opened.Length -gt 0) { $stream = $opened } else { $opened.Dispose() }
    }
    catch { }
    Start-Sleep -Milliseconds 100
}
if ($null -ne $stream) { Set-Content -LiteralPath '__SIGNAL__' -Value held; Start-Sleep -Seconds 120 }
'@
    $text = $template.Replace('__PATH__', $Path.Replace("'", "''")).Replace('__SIGNAL__', $SignalPath.Replace("'", "''"))
    $process = Start-Process -FilePath (Get-ShellPath) -ArgumentList (ConvertTo-StubArguments -ScriptText $text) -NoNewWindow -PassThru -RedirectStandardOutput (Join-Path $Folder 'holder.out.txt') -RedirectStandardError (Join-Path $Folder 'holder.err.txt')
    $handle = $process.Handle
    return $process
}

function Remove-PureCheckHostFromPath {
    # Ticket 2.14: a PATH value without the folders that have a pwsh.exe, for the self-test case no-host.
    param([string]$PathValue)
    $kept = foreach ($entry in @($PathValue -split ';')) {
        if ($entry -eq '') { continue }
        $hasPwsh = $false
        try { $hasPwsh = [System.IO.File]::Exists([System.IO.Path]::Combine($entry, 'pwsh.exe')) } catch { $hasPwsh = $false }
        if (-not $hasPwsh) { $entry }
    }
    return (@($kept) -join ';')
}

function Stop-LeftoverGrandchild {
    # Ticket 2.14: the self-test case step-timeout. The stub wrote the pid of its grandchild to a file. Returns a problem text, or '' when the grandchild is gone.
    # A process that is still there and started before the file was written is the grandchild: it is stopped. A later one has a pid that was reused: it is left alone.
    param([string]$PidPath)
    if (-not (Test-Path -LiteralPath $PidPath)) { return 'no pid file of the grandchild: ' + $PidPath }
    $grandchildPid = 0
    if (-not [int]::TryParse((Read-LogText -Path $PidPath).Trim(), [ref]$grandchildPid)) { return 'the pid file of the grandchild has no pid: ' + $PidPath }
    $process = Get-Process -Id $grandchildPid -ErrorAction SilentlyContinue
    if ($null -eq $process) { return '' }
    $started = $null
    try { $started = $process.StartTime.ToUniversalTime() } catch { $started = $null }
    $written = (Get-Item -LiteralPath $PidPath).LastWriteTimeUtc
    if ($null -ne $started -and $started -gt $written) { return '' }
    Stop-Process -Id $grandchildPid -Force -ErrorAction SilentlyContinue
    return ('the grandchild {0} is still running after the time limit' -f $grandchildPid)
}

function Resolve-GatePath {
    # Ticket 3.1: a path under the folder of a self-test case; `.` is the folder itself.
    param([string]$Root, [string]$Relative)
    if ($Relative -eq '.') { return $Root }
    return (Join-Path $Root $Relative)
}

function Set-LogDirListDenied {
    # Ticket 3.1 (review): adds or removes an ACL rule that denies the current user the right to list the folder, for the self-test case logdir-unreadable.
    param([string]$Path, [bool]$Denied)
    $user = [System.Security.Principal.WindowsIdentity]::GetCurrent().User
    $rule = New-Object System.Security.AccessControl.FileSystemAccessRule($user, [System.Security.AccessControl.FileSystemRights]::ListDirectory, [System.Security.AccessControl.AccessControlType]::Deny)
    $acl = Get-Acl -LiteralPath $Path
    if ($Denied) { $acl.AddAccessRule($rule) } else { [void]$acl.RemoveAccessRule($rule) }
    Set-Acl -LiteralPath $Path -AclObject $acl
}

function New-LogDirSeed {
    # Ticket 3.1: the state of the -LogDir folder before the child runs, for the self-test cases logdir-*. Seeds: stale (a folder of an earlier run: marker, old files, an old
    # inventory file with the test Old.Stale (ticket 3.5), an old TRX file with a Failed result), empty (a folder with no file), foreign (a folder with one file and no marker), locked (a folder with the marker and a file that this process
    # holds open with FileShare.None), unreadable (a folder with one file and no marker that the current user cannot list) and file (the -LogDir path is a file). Returns the open FileStream for locked, and $null for the others: the caller closes it.
    param([string]$Seed, [string]$GateDir)
    if ($Seed -eq 'file') {
        [System.IO.File]::WriteAllText($GateDir, 'this file is not a folder')
        return $null
    }
    [void](New-Item -ItemType Directory -Path $GateDir -Force)
    if ($Seed -eq 'empty') { return $null }
    if ($Seed -eq 'foreign') {
        [System.IO.File]::WriteAllText((Join-Path $GateDir 'foreign.txt'), 'foreign file')
        return $null
    }
    if ($Seed -eq 'unreadable') {
        # A foreign folder that this user cannot list: the caller removes the rule (Set-LogDirListDenied -Denied $false) before the checks.
        [System.IO.File]::WriteAllText((Join-Path $GateDir 'foreign.txt'), 'foreign file')
        Set-LogDirListDenied -Path $GateDir -Denied $true
        return $null
    }
    [System.IO.File]::WriteAllText((Join-Path $GateDir $logDirMarker), 'marker of an earlier gate run')
    if ($Seed -eq 'locked') {
        $oldDir = Join-Path $GateDir 'trx\Old'
        [void](New-Item -ItemType Directory -Path $oldDir -Force)
        return (New-Object System.IO.FileStream((Join-Path $oldDir 'locked.trx'), [System.IO.FileMode]::Create, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None))
    }
    # stale
    [System.IO.File]::WriteAllText((Join-Path $GateDir 'stale-old-run.txt'), 'a file of an earlier run')
    [void](New-Item -ItemType Directory -Path (Join-Path $GateDir 'inventory') -Force)
    [System.IO.File]::WriteAllText((Join-Path $GateDir 'inventory\dotnet.jsonl'), '{"runner":"dotnet","test":"Old.Stale","result":"PASS","rows":1}' + "`n")
    $trxDir = Join-Path $GateDir 'trx\Old\net10.0_x64'
    [void](New-Item -ItemType Directory -Path $trxDir -Force)
    [System.IO.File]::WriteAllText((Join-Path $trxDir 'old.trx'), '<?xml version="1.0" encoding="UTF-8"?><TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results><UnitTestResult testName="Old.Breaks" outcome="Failed" /></Results></TestRun>')
    return $null
}

function Invoke-SelfTest {
    # The cases of the I/O matrix. Each one runs this script as a child on stub steps and checks its exit code and its lines.
    # The lines `PASS <check> [5.1|7] ` of the 14 steps of the pure checks (the case all-pass).
    $pureStepNames = @(foreach ($row in $pureCheckTable) { foreach ($edition in @('5.1', '7')) { 'PASS {0} [{1}] ' -f $row.Check, $edition } })
    $cases = @(
        [pscustomobject]@{ Name = 'all-pass'; Stub = 'all-pass'; Exit = 'zero'; Has = @('PASS dotnet-test ', 'PASS dotnet-list-desktop ', 'PASS npm-ci ', 'PASS npm-contracts ', 'PASS npm-build-shell ', 'PASS npm-typecheck ', 'PASS npm-test ', 'PASS npm-test-edge ', 'PASS selftests ', 'PASS coverage-map ', 'DOTNET passed=3 failed=0 skipped=0 desktopExcluded=2', 'CHECKS runs=14 failed=0 desktopExcluded=16 deferred=0', 'MAP covered=1 live-only=2 gap=0', 'GATE PASS', 'RUNNER dotnet passed=3 failed=0 skipped=0', 'RUNNER vitest passed=1 failed=0 skipped=0', 'RUNNER vitest-edge passed=1 failed=0 skipped=0', 'EDGE version=158.0.0.0-stub', 'RUNNER node passed=1 failed=0 skipped=0', 'RUNNER selftest passed=2 failed=0 skipped=0', 'RUNNER check passed=14 failed=0 skipped=16', 'DOTNET-SDK version=10.0.999-stub') + $pureStepNames; Not = @('FAIL '); LogFile = 'selftests.log'; LogHas = 'stub selftests (all-pass)'; Present = @('.gate-logdir', 'inventory\dotnet.jsonl', 'inventory\cases.jsonl', 'inventory\vitest.jsonl', 'inventory\vitest-edge.jsonl', 'inventory\node.jsonl', 'dotnet-version.log'); FileHas = @(@{ Path = 'inventory\dotnet.jsonl'; Text = '"test":"Probe.Class.Test1","result":"PASS"' }, @{ Path = 'inventory\cases.jsonl'; Text = '"runner":"selftest","check":"check-netflix-pause","edition":"5.1"' }, @{ Path = 'inventory\cases.jsonl'; Text = '"runner":"check","check":"check-dpad-verdict","edition":"7","case":"stub-case","result":"PASS"' }, @{ Path = 'inventory\cases.jsonl'; Text = '"runner":"check","check":"check-checks-module","edition":"5.1","case":"stub-skipped-case-1","result":"SKIP","reason":"-NoDesktop"' }); FileRecord = @(@{ Path = 'inventory\vitest.jsonl'; Match = @{ runner = 'vitest'; test = 'shell/src/stub.test.ts#stub suite > passes'; result = 'PASS'; rows = '1' } }, @{ Path = 'inventory\vitest-edge.jsonl'; Match = @{ runner = 'vitest-edge'; test = 'page/edge/stub.edge.test.ts#stub edge suite > passes'; result = 'PASS'; rows = '1' } }, @{ Path = 'inventory\node.jsonl'; Match = @{ runner = 'node'; test = 'tools/stub.test.mjs#stub node test'; result = 'PASS'; rows = '1' } }); Order = @('PASS npm-contracts ', 'PASS npm-build-shell ', 'PASS npm-typecheck ', 'PASS npm-test ', 'PASS npm-test-edge ', 'PASS selftests ', 'PASS check-log-append [7] ', 'PASS coverage-map ', 'DOTNET passed=', 'RUNNER dotnet ', 'RUNNER vitest ', 'RUNNER vitest-edge ', 'RUNNER node ', 'RUNNER selftest ', 'RUNNER check ', 'CHECKS runs=', 'EDGE version=', 'MAP covered=', 'DOTNET-SDK version=', 'GATE PASS') }
        [pscustomobject]@{ Name = 'skipped'; Stub = 'skipped'; Exit = 'nonzero'; Has = @('PASS dotnet-test ', 'DOTNET passed=2 failed=0 skipped=1 desktopExcluded=2', 'GATE FAIL'); Not = @('FAIL dotnet-test'); FileHas = @(@{ Path = 'inventory\dotnet.jsonl'; Text = '"test":"Probe.Class.Test3","result":"SKIP","rows":1' }) }
        [pscustomobject]@{ Name = 'not-runnable'; Stub = 'not-runnable'; Exit = 'nonzero'; Has = @('PASS dotnet-test ', 'skipped=1', 'GATE FAIL'); Not = @('FAIL dotnet-test'); FileHas = @(@{ Path = 'inventory\dotnet.jsonl'; Text = '"test":"Probe.Class.Test3","result":"SKIP","rows":1' }) }
        [pscustomobject]@{ Name = 'step-fail'; Stub = 'step-fail'; Exit = 'nonzero'; Has = @('FAIL npm-test ', 'stub npm-test (step-fail)', 'DOTNET-SDK version=10.0.999-stub', 'GATE FAIL'); Not = @('GATE PASS'); Order = @('MAP covered=', 'DOTNET-SDK version=10.0.999-stub', 'GATE FAIL') }
        # Ticket 3.23 (AD-20, "Bundle shella w bramce"): the step npm-build-shell has the same time limit, log, line and share in GATE as the other steps. build-shell-fail: its stub prints an error line of Vite and ends
        # with code 1, so the step is a FAIL with the reason and the last log lines, the steps before and after it still run, and the order of the lines shows the place of the step.
        [pscustomobject]@{ Name = 'build-shell-fail'; Stub = 'build-shell-fail'; Exit = 'nonzero'; Has = @('FAIL npm-build-shell ', 'exit code 1', 'stub vite error: Could not resolve "./does-not-exist.css" from "shell/src/main.tsx"', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'FAIL npm-typecheck', 'FAIL npm-test', 'FAIL coverage-map', 'GATE PASS'); Order = @('PASS npm-contracts ', 'FAIL npm-build-shell ', 'PASS npm-typecheck ') }
        [pscustomobject]@{ Name = 'failed-test'; Stub = 'failed-test'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', 'failed: Probe.Breaks', 'DOTNET passed=2 failed=1 skipped=0', 'GATE FAIL'); Not = @('GATE PASS'); FileHas = @(@{ Path = 'inventory\dotnet.jsonl'; Text = '"test":"Probe.Class.Breaks","result":"FAIL","rows":2' }) }
        [pscustomobject]@{ Name = 'no-trx'; Stub = 'no-trx'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', 'DOTNET passed=n/a', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'no-list-line'; Stub = 'no-list-line'; Exit = 'nonzero'; Has = @('FAIL dotnet-list-desktop ', 'desktopExcluded=n/a', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'zero-desktop'; Stub = 'zero-desktop'; Exit = 'zero'; Has = @('PASS dotnet-list-desktop ', 'desktopExcluded=0', 'GATE PASS'); Not = @('FAIL ') }
        [pscustomobject]@{ Name = 'one-assembly'; Stub = 'one-assembly'; Exit = 'zero'; Has = @('PASS dotnet-list-desktop ', 'desktopExcluded=1', 'GATE PASS'); Not = @('FAIL ') }
        [pscustomobject]@{ Name = 'dw217'; Stub = 'dw217'; Exit = 'nonzero'; Has = @('FAIL selftests ', 'DW-217:', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS') }
        [pscustomobject]@{ Name = 'no-pause-output'; Stub = 'no-pause-output'; Exit = 'nonzero'; Has = @('FAIL selftests ', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'two-trx'; Stub = 'two-trx'; Exit = 'zero'; Has = @('DOTNET passed=4 failed=0 skipped=0 desktopExcluded=2', 'GATE PASS'); Not = @('FAIL ') }
        [pscustomobject]@{ Name = 'pure-fail'; Stub = 'pure-fail'; Exit = 'nonzero'; Has = @('FAIL check-dpad-verdict [7]', 'stub check-dpad-verdict [7] (pure-fail)', 'CHECKS runs=14 failed=1 desktopExcluded=16 deferred=0', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS'); FileHas = @(@{ Path = 'inventory\cases.jsonl'; Text = '"runner":"check","check":"check-dpad-verdict","edition":"7","case":"stub-case","result":"FAIL"' }) }
        [pscustomobject]@{ Name = 'no-nodesktop-line'; Stub = 'no-nodesktop-line'; Exit = 'nonzero'; Has = @('FAIL check-checks-module [5.1]', 'no line "NODESKTOP excluded=<n>" in the log', 'CHECKS runs=14 failed=1 desktopExcluded=n/a deferred=0', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS') }
        # Ticket 3.3 (AD-20, AD-22): the step coverage-map is the last step; its line `MAP covered=<n> live-only=<n> gap=<n>` is in the report before the verdict.
        # map-fail: the stub ends with code 1 and a gap, so the step is a FAIL and the report has the counts of the step. no-map-line: the stub ends with code 0 and prints no line, so the guard fails the step.
        # Keep Order in map-fail: the FAIL of the step prints the last 20 lines of its log, which also has the MAP line, so only the place after `CHECKS runs=` proves the report line.
        [pscustomobject]@{ Name = 'map-fail'; Stub = 'map-fail'; Exit = 'nonzero'; Has = @('FAIL coverage-map ', 'stub coverage-map (map-fail)', 'MAP covered=1 live-only=2 gap=1', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS'); Order = @('FAIL coverage-map ', 'CHECKS runs=', 'MAP covered=1 live-only=2 gap=1', 'GATE FAIL') }
        [pscustomobject]@{ Name = 'no-map-line'; Stub = 'no-map-line'; Exit = 'nonzero'; Has = @('FAIL coverage-map ', 'no line "MAP covered=<n> live-only=<n> gap=<n>" in the log', 'MAP covered=n/a live-only=n/a gap=n/a', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS') }
        [pscustomobject]@{ Name = 'mutex-wait'; Stub = 'all-pass'; Exit = 'zero'; Has = @('waiting for ', 'PASS dotnet-test ', 'GATE PASS'); Not = @('FAIL '); Holder = 'release'; WaitMinutes = '1'; MinSeconds = 3 }
        [pscustomobject]@{ Name = 'mutex-timeout'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('waiting for ', 'FAIL gate-mutex ', 'GATE FAIL'); Not = @('PASS dotnet-test', 'DOTNET-SDK version='); Holder = 'long'; WaitMinutes = '0.05' }
        [pscustomobject]@{ Name = 'mutex-abandoned'; Stub = 'all-pass'; Exit = 'zero'; Has = @('info: ', 'PASS dotnet-test ', 'GATE PASS'); Not = @('FAIL '); Holder = 'abandon'; WaitMinutes = '1' }
        # Ticket 2.14 (retro D2): the limit of a step, a missing host, a TRX that is not XML and the TRX outcomes Error, Timeout and Aborted.
        # step-timeout: the limit is 15 s a step; the stub of npm-test starts a grandchild and sleeps, so the step times out and the tree must be stopped.
        [pscustomobject]@{ Name = 'step-timeout'; Stub = 'step-timeout'; Exit = 'nonzero'; Has = @('FAIL npm-test ', 'timed out after 0.25 min, the process tree was stopped', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS'); StepTimeoutMinutes = '0.25'; MinSeconds = 15; GoneFile = 'stub-grandchild.pid'; LogFile = 'npm-test.log'; LogHas = 'stub npm-test partial log line before the sleep'; Present = @('npm-test.log') }
        # no-host: the child runs with a PATH that has no folder with pwsh.exe, so the seven steps [7] are a FAIL with the reason and the steps [5.1] are not.
        [pscustomobject]@{ Name = 'no-host'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('FAIL check-dpad-verdict [7] ', 'pwsh.exe (PowerShell 7) not found', 'CHECKS runs=14 failed=7 desktopExcluded=n/a deferred=n/a', 'GATE FAIL'); Not = @('FAIL check-dpad-verdict [5.1]', 'FAIL dotnet-test', 'GATE PASS'); HidePwsh = $true; Order = @(foreach ($row in $pureCheckTable) { 'PASS {0} [5.1] ' -f $row.Check; 'FAIL {0} [7] ' -f $row.Check }) }
        # Backlog-67 (REQ-10): the limit of a step ends with a report. step-timeout-orphan: a grandchild whose parent ended holds the output file of the step; the job object
        # of the step stops it. step-output-held: a process of the self-test, outside the tree of the step, holds the file open for a write; the step log still has its text.
        # In both the next steps run.
        [pscustomobject]@{ Name = 'step-timeout-orphan'; Stub = 'step-timeout-orphan'; Exit = 'nonzero'; Has = @('FAIL npm-test ', 'timed out after 0.25 min, the process tree was stopped', 'PASS npm-test-edge ', 'PASS selftests ', 'PASS coverage-map ', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'could not read', 'GATE PASS'); Order = @('FAIL npm-test ', 'PASS npm-test-edge ', 'PASS coverage-map ', 'GATE FAIL'); StepTimeoutMinutes = '0.25'; MinSeconds = 15; GoneFile = 'stub-grandchild.pid'; LogFile = 'npm-test.log'; LogHas = 'stub npm-test partial log line before the sleep' }
        [pscustomobject]@{ Name = 'step-output-held'; Stub = 'step-output-held'; Exit = 'nonzero'; Has = @('FAIL npm-test ', 'timed out after 0.25 min, the process tree was stopped', 'PASS npm-test-edge ', 'PASS coverage-map ', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'could not read', 'GATE PASS'); Order = @('FAIL npm-test ', 'PASS npm-test-edge ', 'PASS coverage-map ', 'GATE FAIL'); StepTimeoutMinutes = '0.25'; MinSeconds = 15; HoldFile = 'npm-test.out.tmp'; LogFile = 'npm-test.log'; LogHas = 'stub npm-test partial log line before the sleep' }
        # Backlog-67: the pure checks run at once. pure-report-order: the first run of the table ends last and the lines are still in the order of the table.
        # pure-fail-among-parallel: one red run of the 14 is a FAIL with its log lines, the others run to their end, and each log has only the lines of its own run.
        # pure-timeout: the limit of a run counts from the start of its process and stops only that run.
        [pscustomobject]@{ Name = 'pure-report-order'; Stub = 'pure-report-order'; Exit = 'zero'; Has = @('GATE PASS') + $pureStepNames; Not = @('FAIL ', 'did not run beside the first'); Order = $pureStepNames + @('PASS coverage-map ', 'CHECKS runs=14 failed=0 ', 'GATE PASS') }
        [pscustomobject]@{ Name = 'pure-fail-among-parallel'; Stub = 'pure-fail-among-parallel'; Exit = 'nonzero'; Has = @('FAIL check-dpad-verdict [7] ', 'the case "stub-case" failed', 'PASS check-dpad-verdict [5.1] ', 'PASS check-log-append [7] ', 'CHECKS runs=14 failed=1 desktopExcluded=16 deferred=0', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'FAIL check-dpad-verdict [5.1]', 'GATE PASS'); OwnMarks = $true }
        [pscustomobject]@{ Name = 'pure-timeout'; Stub = 'pure-timeout'; Exit = 'nonzero'; Has = @('FAIL check-run-entries [5.1] ', 'timed out after 0.25 min, the process tree was stopped', 'PASS check-run-entries [7] ', 'PASS check-log-append [7] ', 'PASS coverage-map ', 'CHECKS runs=14 failed=1 ', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'FAIL check-run-entries [7]', 'GATE PASS'); StepTimeoutMinutes = '0.25'; MinSeconds = 15 }
        [pscustomobject]@{ Name = 'bad-trx'; Stub = 'bad-trx'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', 'DOTNET passed=n/a', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'trx-error'; Stub = 'trx-error'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', '1 test(s) failed', 'failed: Probe.Breaks', 'DOTNET passed=2 failed=1 skipped=0', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'trx-timeout'; Stub = 'trx-timeout'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', '1 test(s) failed', 'failed: Probe.Breaks', 'DOTNET passed=2 failed=1 skipped=0', 'GATE FAIL'); Not = @('GATE PASS') }
        [pscustomobject]@{ Name = 'trx-aborted'; Stub = 'trx-aborted'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', '1 test(s) failed', 'failed: Probe.Breaks', 'DOTNET passed=2 failed=1 skipped=0', 'GATE FAIL'); Not = @('GATE PASS') }
        # Ticket 3.5 (AD-22, "Inventory of the gate"): the inventory of the run. trx-no-testmethod: a result whose testId has no TestMethod fails the step and no dotnet.jsonl is written.
        # bad-case-line: a line that starts with "CASE " but is not a CASE line, and a case printed twice, fail the step of the pure check that printed them; the other steps still run.
        [pscustomobject]@{ Name = 'trx-no-testmethod'; Stub = 'trx-no-testmethod'; Exit = 'nonzero'; Has = @('FAIL dotnet-test ', 'has no TestMethod', 'GATE FAIL'); Not = @('GATE PASS'); Present = @('inventory\cases.jsonl'); Absent = @('inventory\dotnet.jsonl') }
        [pscustomobject]@{ Name = 'bad-case-line'; Stub = 'bad-case-line'; Exit = 'nonzero'; Has = @('FAIL check-dpad-verdict [7] ', 'not a CASE line of the form', 'FAIL check-dpad-login-step [5.1] ', 'printed twice', 'FAIL selftests ', 'CHECKS runs=14 failed=2', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS') }
        # Ticket 3.6 (AD-22, AD-20 "Skips of every runner", DW-428): the inventory of the runners vitest and node and the count of the skips. The stub of npm-test writes a Vitest JSON report and the stub of
        # selftests writes node-test.junit.xml. A skipped, pending or todo test, a skipped case and a count of the lines CASE SKIP that is not the count of the line NODESKTOP or DEFERRED are a FAIL of the step that read them.
        [pscustomobject]@{ Name = 'vitest-skipped'; Stub = 'vitest-skipped'; Exit = 'nonzero'; Has = @('FAIL npm-test ', '1 test(s) skipped, pending or todo', 'RUNNER vitest passed=1 failed=0 skipped=1', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'FAIL selftests', 'GATE PASS'); FileRecord = @(@{ Path = 'inventory\vitest.jsonl'; Match = @{ runner = 'vitest'; test = 'shell/src/stub.test.ts#stub suite > is skipped'; result = 'SKIP'; rows = '1' } }) }
        [pscustomobject]@{ Name = 'vitest-pending-todo'; Stub = 'vitest-pending-todo'; Exit = 'nonzero'; Has = @('FAIL npm-test ', '2 test(s) skipped, pending or todo', 'RUNNER vitest passed=0 failed=0 skipped=2', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS') }
        [pscustomobject]@{ Name = 'vitest-file-error'; Stub = 'vitest-file-error'; Exit = 'nonzero'; Has = @('FAIL npm-test ', 'shell/src/broken.test.ts: the file has status failed and no test (Failed to load the stub file)', 'RUNNER vitest passed=1 failed=0 skipped=0', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS') }
        [pscustomobject]@{ Name = 'no-vitest-report'; Stub = 'no-vitest-report'; Exit = 'nonzero'; Has = @('FAIL npm-test ', 'no Vitest JSON report', 'RUNNER vitest passed=n/a failed=n/a skipped=n/a', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS'); Absent = @('inventory\vitest.jsonl') }
        # Ticket 4.8 (AD-19, AD-20): the step npm-test-edge (L3) has the guards of npm-test and one more, the line `EDGE version=<x>` of its log. edge-no-version-line: the report is green but the log has no such line, so the step
        # is a FAIL, the line of the report is n/a and the inventory file is still written. edge-skipped: a skipped test of L3 is a FAIL like a skipped test of L2 (the record SKIP is in vitest-edge.jsonl).
        [pscustomobject]@{ Name = 'edge-no-version-line'; Stub = 'edge-no-version-line'; Exit = 'nonzero'; Has = @('FAIL npm-test-edge ', 'no line "EDGE version=<x>" in the log', 'EDGE version=n/a', 'RUNNER vitest-edge passed=1 failed=0 skipped=0', 'PASS npm-test ', 'PASS dotnet-test ', 'GATE FAIL'); Not = @('FAIL npm-test ', 'FAIL dotnet-test', 'GATE PASS'); Present = @('inventory\vitest-edge.jsonl'); Order = @('FAIL npm-test-edge ', 'CHECKS runs=', 'EDGE version=n/a', 'MAP covered=', 'GATE FAIL') }
        # Backlog-37: on a runner the Vitest reporter writes color codes, and the codes that close the color of its header come before the line of the harness. The guard drops the SGR codes and then needs the
        # same line from its start. edge-ansi-version-line: the step is a PASS and the report has the real version, with no code. edge-version-not-at-line-start: other text before the line is still a FAIL.
        [pscustomobject]@{ Name = 'edge-ansi-version-line'; Stub = 'edge-ansi-version-line'; Exit = 'zero'; Has = @('PASS npm-test-edge ', 'RUNNER vitest-edge passed=1 failed=0 skipped=0', 'EDGE version=158.0.4370.61', 'PASS npm-test ', 'GATE PASS'); Not = @('FAIL ', 'no line "EDGE version=<x>"', 'EDGE version=n/a', [string][char]27); Order = @('PASS npm-test-edge ', 'CHECKS runs=', 'EDGE version=158.0.4370.61', 'MAP covered=', 'GATE PASS') }
        [pscustomobject]@{ Name = 'edge-version-not-at-line-start'; Stub = 'edge-version-not-at-line-start'; Exit = 'nonzero'; Has = @('FAIL npm-test-edge ', 'no line "EDGE version=<x>" in the log', 'EDGE version=n/a', 'RUNNER vitest-edge passed=1 failed=0 skipped=0', 'GATE FAIL'); Not = @('FAIL npm-test ', 'FAIL dotnet-test', 'GATE PASS'); Present = @('inventory\vitest-edge.jsonl') }
        [pscustomobject]@{ Name = 'edge-skipped'; Stub = 'edge-skipped'; Exit = 'nonzero'; Has = @('FAIL npm-test-edge ', '1 test(s) skipped, pending or todo', 'RUNNER vitest-edge passed=1 failed=0 skipped=1', 'EDGE version=158.0.0.0-stub', 'PASS npm-test ', 'GATE FAIL'); Not = @('FAIL npm-test ', 'FAIL dotnet-test', 'GATE PASS'); FileRecord = @(@{ Path = 'inventory\vitest-edge.jsonl'; Match = @{ runner = 'vitest-edge'; test = 'page/edge/stub.edge.test.ts#stub edge suite > is skipped'; result = 'SKIP'; rows = '1' } }) }
        [pscustomobject]@{ Name = 'node-todo'; Stub = 'node-todo'; Exit = 'nonzero'; Has = @('FAIL selftests ', '1 test(s) skipped, pending or todo', 'RUNNER node passed=1 failed=0 skipped=1', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'FAIL npm-test', 'GATE PASS'); FileRecord = @(@{ Path = 'inventory\node.jsonl'; Match = @{ runner = 'node'; test = 'tools/stub.test.mjs#stub node todo'; result = 'SKIP'; rows = '1' } }) }
        [pscustomobject]@{ Name = 'no-node-report'; Stub = 'no-node-report'; Exit = 'nonzero'; Has = @('FAIL selftests ', 'no node --test report', 'RUNNER node passed=n/a failed=n/a skipped=n/a', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'GATE PASS'); Absent = @('inventory\node.jsonl') }
        [pscustomobject]@{ Name = 'case-skip'; Stub = 'case-skip'; Exit = 'nonzero'; Has = @('FAIL selftests ', 'the case "stub-selftest-skip" is skipped (why)', 'FAIL check-dpad-verdict [5.1]', 'is not an allowed skip', 'PASS check-checks-module [5.1]', 'PASS check-checks-module [7]', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'FAIL check-checks-module', 'GATE PASS') }
        [pscustomobject]@{ Name = 'nodesktop-count-mismatch'; Stub = 'nodesktop-count-mismatch'; Exit = 'nonzero'; Has = @('FAIL check-checks-module [7]', '7 lines "CASE SKIP <case>: -NoDesktop" but the line "NODESKTOP excluded=8"', 'PASS check-checks-module [5.1]', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'FAIL check-checks-module [5.1]', 'GATE PASS') }
        # Ticket 4.7 (DW-409 closed): a DEFERRED line with a count above 0 is a FAIL of its step, and so is a line CASE SKIP with the reason deferred DW-409 (it is not an allowed skip any more).
        [pscustomobject]@{ Name = 'deferred-above-zero'; Stub = 'deferred-above-zero'; Exit = 'nonzero'; Has = @('FAIL check-checks-module [7]', 'the line "DEFERRED excluded=1": no Edge case may be deferred', 'PASS check-checks-module [5.1]', 'CHECKS runs=14 failed=1 desktopExcluded=16 deferred=1', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'FAIL check-checks-module [5.1]', 'GATE PASS') }
        [pscustomobject]@{ Name = 'deferred-skip-line'; Stub = 'deferred-skip-line'; Exit = 'nonzero'; Has = @('FAIL check-checks-module [7]', 'the case "stub-deferred-case-1" is skipped with the reason "deferred DW-409", which is not an allowed skip', 'PASS check-checks-module [5.1]', 'CHECKS runs=14 failed=1 desktopExcluded=16 deferred=0', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'FAIL check-checks-module [5.1]', 'GATE PASS') }
        # Ticket 3.21: a run of the check without the line DEFERRED is a FAIL of its step (no line is not 0), and the sum of the CHECKS line is n/a.
        [pscustomobject]@{ Name = 'no-deferred-line'; Stub = 'no-deferred-line'; Exit = 'nonzero'; Has = @('FAIL check-checks-module [5.1]', 'no line "DEFERRED excluded=<n>" in the log', 'CHECKS runs=14 failed=1 desktopExcluded=16 deferred=n/a', 'PASS check-checks-module [7]', 'GATE FAIL'); Not = @('FAIL dotnet-test', 'FAIL check-checks-module [7]', 'GATE PASS') }
        # Ticket 3.29 (retro D1): a line CASE FAIL is a FAIL of its step also when the exit code is 0 (like Vitest and node). The stub of the step selftests has a failed case in the pause self-test of edition 7,
        # and the stub of check-dpad-verdict [5.1] has a failed case; both end with code 0. The reason of the step has no text "exit code", and the other steps run on.
        [pscustomobject]@{ Name = 'case-fail-exit-zero'; Stub = 'case-fail-exit-zero'; Exit = 'nonzero'; Has = @('FAIL selftests ', 'the case "stub-selftest-fail" failed', 'FAIL check-dpad-verdict [5.1] ', 'the case "stub-case" failed', 'PASS check-dpad-verdict [7] ', 'RUNNER selftest passed=2 failed=1 skipped=0', 'RUNNER check passed=13 failed=1 skipped=16', 'CHECKS runs=14 failed=1 desktopExcluded=16 deferred=0', 'GATE FAIL'); Not = @('exit code', 'FAIL dotnet-test', 'FAIL check-dpad-verdict [7]', 'GATE PASS'); FileHas = @(@{ Path = 'inventory\cases.jsonl'; Text = '"runner":"check","check":"check-dpad-verdict","edition":"5.1","case":"stub-case","result":"FAIL"' }) }
        # Ticket 3.1 (DW-418): the gate owns the -LogDir folder. Seed = the state of the folder before the child runs; Present and Absent = paths under the folder after it (`.` = the folder itself);
        # KeepFile and KeepText = a file that must keep its text.
        # logdir-stale: a folder of an earlier run (marker, old files, an old TRX file with a Failed result, an old inventory file with the test Old.Stale) is deleted, so no old file reaches the counts or the inventory (ticket 3.5, verify 4).
        [pscustomobject]@{ Name = 'logdir-stale'; Stub = 'all-pass'; Exit = 'zero'; Has = @('PASS dotnet-test ', 'DOTNET passed=3 failed=0 skipped=0', 'GATE PASS'); Not = @('FAIL '); Seed = 'stale'; Present = @('.gate-logdir', 'dotnet-test.log', 'inventory\dotnet.jsonl'); Absent = @('stale-old-run.txt', 'trx\Old\net10.0_x64\old.trx'); FileNot = @(@{ Path = 'inventory\dotnet.jsonl'; Text = 'Old.Stale' }) }
        # logdir-empty: an empty folder without the marker is allowed; the gate writes the marker.
        [pscustomobject]@{ Name = 'logdir-empty'; Stub = 'all-pass'; Exit = 'zero'; Has = @('PASS dotnet-test ', 'GATE PASS'); Not = @('FAIL '); Seed = 'empty'; Present = @('.gate-logdir', 'dotnet-test.log') }
        # logdir-foreign: a folder that is not empty and has no marker is not touched: FAIL gate-logdir and no step runs.
        [pscustomobject]@{ Name = 'logdir-foreign'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('FAIL gate-logdir ', 'has no .gate-logdir file and is not empty', 'GATE FAIL'); Not = @('PASS dotnet-test', 'DOTNET passed=', 'DOTNET-SDK version=', 'GATE PASS'); Seed = 'foreign'; Present = @('foreign.txt'); Absent = @('.gate-logdir', 'dotnet-test.log'); KeepFile = 'foreign.txt'; KeepText = 'foreign file' }
        # logdir-locked: a file that another process holds open cannot be deleted: FAIL gate-logdir after 3 tries, the marker stays and no step runs.
        [pscustomobject]@{ Name = 'logdir-locked'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('FAIL gate-logdir ', 'could not delete ', ' after 3 tries: ', 'GATE FAIL'); Not = @('PASS dotnet-test', 'DOTNET passed=', 'DOTNET-SDK version=', 'GATE PASS'); Seed = 'locked'; Present = @('.gate-logdir', 'trx\Old\locked.trx'); Absent = @('dotnet-test.log'); MinSeconds = 1 }
        # logdir-unreadable: a folder without the marker that cannot be listed is not an empty folder: FAIL gate-logdir, no marker is written and no step runs.
        [pscustomobject]@{ Name = 'logdir-unreadable'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('FAIL gate-logdir ', 'could not read ', 'GATE FAIL'); Not = @('PASS dotnet-test', 'DOTNET passed=', 'DOTNET-SDK version=', 'GATE PASS'); Seed = 'unreadable'; Present = @('foreign.txt'); Absent = @('.gate-logdir', 'dotnet-test.log'); KeepFile = 'foreign.txt'; KeepText = 'foreign file' }
        # logdir-file: the -LogDir path is a file, so the folder cannot be made: FAIL gate-logdir and the file is not touched.
        [pscustomobject]@{ Name = 'logdir-file'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('FAIL gate-logdir ', 'could not make ', 'GATE FAIL'); Not = @('PASS dotnet-test', 'DOTNET passed=', 'DOTNET-SDK version=', 'GATE PASS'); Seed = 'file'; Present = @('.'); KeepFile = '.'; KeepText = 'this file is not a folder' }
        # logdir-mutex: a run that cannot take the mutex does not touch the folder of the run that holds it (the I/O matrix row "mutex busy").
        [pscustomobject]@{ Name = 'logdir-mutex'; Stub = 'all-pass'; Exit = 'nonzero'; Has = @('waiting for ', 'FAIL gate-mutex ', 'GATE FAIL'); Not = @('FAIL gate-logdir', 'PASS dotnet-test', 'DOTNET-SDK version=', 'GATE PASS'); Holder = 'long'; WaitMinutes = '0.05'; Seed = 'stale'; Present = @('.gate-logdir', 'stale-old-run.txt', 'inventory\dotnet.jsonl', 'trx\Old\net10.0_x64\old.trx'); Absent = @('dotnet-test.log') }
        # Backlog-37 (AD-20, DW-416): with RUNNER_TEMP set and no -LogDir, the logs go to <RUNNER_TEMP>\mediastation-gate\<Ref>, the folder that ci.yml and release.yml upload; the step logs are there.
        [pscustomobject]@{ Name = 'logdir-runner-temp'; Stub = 'all-pass'; Exit = 'zero'; Has = @('PASS dotnet-test ', 'GATE PASS'); Not = @('FAIL '); RunnerTemp = $true; Present = @('.gate-logdir', 'dotnet-test.log', 'npm-test-edge.log', 'inventory\dotnet.jsonl') }
        # Ticket 3.28 (AD-20, "Report of the gate"): the line `DOTNET-SDK version=<x>` stands after MAP and before the verdict; a read error is `n/a` and changes neither the verdict nor the exit code.
        # dotnet-version-error: the stub of `dotnet --version` writes to stderr and ends with code 1 (the SDK of global.json is not installed); the text is only in dotnet-version.log.
        # dotnet-version-missing: the program does not exist, so the process does not start. dotnet-version-garbage: code 0 but two lines, so no version.
        [pscustomobject]@{ Name = 'dotnet-version-error'; Stub = 'dotnet-version-error'; Exit = 'zero'; Has = @('DOTNET-SDK version=n/a', 'GATE PASS'); Not = @('FAIL ', 'DOTNET-SDK version=10.0.999-stub', 'the SDK of global.json is not installed'); LogFile = 'dotnet-version.log'; LogHas = 'stub: the SDK of global.json is not installed'; Order = @('MAP covered=', 'DOTNET-SDK version=n/a', 'GATE PASS') }
        [pscustomobject]@{ Name = 'dotnet-version-missing'; Stub = 'dotnet-version-missing'; Exit = 'zero'; Has = @('DOTNET-SDK version=n/a', 'GATE PASS'); Not = @('FAIL ', 'DOTNET-SDK version=10.0.999-stub') }
        [pscustomobject]@{ Name = 'dotnet-version-garbage'; Stub = 'dotnet-version-garbage'; Exit = 'zero'; Has = @('DOTNET-SDK version=n/a', 'GATE PASS'); Not = @('FAIL ', 'DOTNET-SDK version=10.0.999-stub') }
    )
    # Ticket 3.30 (retro R2): xUnit runs the self-test in parts, in parallel. Part k of n = the cases whose position (from 0) modulo n is k-1.
    if ($SelfTestPart -gt $SelfTestParts) { Write-Host ('SELFTEST FAIL (the part {0} is not in 1..{1})' -f $SelfTestPart, $SelfTestParts); return 1 }
    $partText = ''
    if ($SelfTestPart -gt 0) {
        $allCases = $cases
        $cases = @(for ($i = 0; $i -lt $allCases.Count; $i++) { if ($i % $SelfTestParts -eq $SelfTestPart - 1) { $allCases[$i] } })
        $partText = ', part {0} of {1}' -f $SelfTestPart, $SelfTestParts
    }
    if ($SelfTestList) {
        foreach ($listed in $cases) { Write-Host ('SELFTEST-CASE ' + $listed.Name) }
        Write-Host ('SELFTEST LIST ({0} cases{1})' -f $cases.Count, $partText)
        return 0
    }
    $base = Join-Path ([System.IO.Path]::GetTempPath()) ('run-gates-selftest-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $base -Force)
    $failures = 0
    try {
        foreach ($case in $cases) {
            $folder = Join-Path $base $case.Name
            [void](New-Item -ItemType Directory -Path $folder -Force)
            # Backlog-37: a case with RunnerTemp starts the child with no -LogDir and RUNNER_TEMP set, so the folder of the logs is the default one under RUNNER_TEMP.
            $runnerTemp = if ($case.PSObject.Properties['RunnerTemp']) { Join-Path $folder 'runner-temp' } else { '' }
            $gateDir = if ($runnerTemp -ne '') { Join-Path $runnerTemp ('mediastation-gate\selftest-' + $case.Name) } else { Join-Path $folder 'gate' }
            $name = 'Local\MediaStation.Gate.SelfTest.' + [Guid]::NewGuid().ToString('N')
            $holder = $null
            $problems = New-Object System.Collections.Generic.List[string]
            $run = $null
            $text = ''
            $goneProblem = ''
            $seedStream = $null
            try {
                if ($case.PSObject.Properties['Seed']) { $seedStream = New-LogDirSeed -Seed $case.Seed -GateDir $gateDir }
                if ($case.PSObject.Properties['Holder']) {
                    $hold = switch ($case.Holder) { 'release' { 4 } 'long' { 60 } default { 6 } }
                    $holder = Start-MutexHolder -Name $name -HoldSeconds $hold -Release ($case.Holder -eq 'release') -SignalPath (Join-Path $folder 'holder.signal') -Folder $folder
                    if (-not (Test-Path -LiteralPath (Join-Path $folder 'holder.signal'))) { $problems.Add('the holder did not take the mutex') }
                }
                $waitMinutes = if ($case.PSObject.Properties['WaitMinutes']) { $case.WaitMinutes } else { '1' }
                $arguments = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{0}" -Ref selftest-{1}{2} -MutexName "{3}" -MutexWaitMinutes {4} -StubCase {5}' -f $PSCommandPath, $case.Name, $(if ($runnerTemp -ne '') { '' } else { ' -LogDir "' + $gateDir + '"' }), $name, $waitMinutes, $case.Stub
                if ($case.PSObject.Properties['StepTimeoutMinutes']) { $arguments += ' -StepTimeoutMinutes ' + $case.StepTimeoutMinutes }
                if ($case.PSObject.Properties['HoldFile']) { $holder = Start-FileHolder -Path (Join-Path $gateDir $case.HoldFile) -SignalPath (Join-Path $folder 'hold.signal') -Folder $folder }
                $outPath = Join-Path $folder 'child.out.txt'
                $errPath = Join-Path $folder 'child.err.txt'
                $savedPath = $env:PATH
                $savedRunnerTemp = $env:RUNNER_TEMP
                $savedParallel = $env:MS_GATE_PARALLEL
                $childHost = Get-ShellPath
                try {
                    # Backlog-67: the pure checks of a case run 2 at once on a machine with 4 processors or more, also when this self-test is a run of a pool.
                    $env:MS_GATE_PARALLEL = '2'
                    if ($runnerTemp -ne '') { $env:RUNNER_TEMP = $runnerTemp }
                    if ($case.PSObject.Properties['HidePwsh']) {
                        # A pwsh child puts its own folders into PATH when it starts, so this child is Windows PowerShell 5.1, which does not.
                        $childHost = (Get-PureCheckHosts).WindowsPowerShell
                        $env:PATH = Remove-PureCheckHostFromPath -PathValue $savedPath
                    }
                    $run = Invoke-TimedChild -FilePath $childHost -ArgumentList $arguments -WorkingDirectory $repoRoot -OutPath $outPath -ErrPath $errPath -LimitMinutes 5
                }
                finally { $env:PATH = $savedPath; $env:RUNNER_TEMP = $savedRunnerTemp; $env:MS_GATE_PARALLEL = $savedParallel }
                $text = (Read-LogText -Path $outPath) + (Read-LogText -Path $errPath)
            }
            finally {
                # The file that the case logdir-locked holds open is closed before the check of the files and before the folder of the run is deleted.
                if ($null -ne $seedStream) { $seedStream.Dispose() }
                # The rule of the case logdir-unreadable is removed before the check of the files and before the folder of the run is deleted.
                if ($case.PSObject.Properties['Seed'] -and $case.Seed -eq 'unreadable') { Set-LogDirListDenied -Path (Join-Path $folder 'gate') -Denied $false }
                if ($null -ne $holder) { Stop-OwnTree -RootPid $holder.Id }
                # The grandchild of the case step-timeout is stopped in any case; a grandchild that the time limit left alive is a problem of the case.
                if ($case.PSObject.Properties['GoneFile']) { $goneProblem = Stop-LeftoverGrandchild -PidPath (Join-Path $gateDir $case.GoneFile) }
            }
            if ($goneProblem -ne '') { $problems.Add($goneProblem) }
            if ($case.PSObject.Properties['HoldFile'] -and -not (Test-Path -LiteralPath (Join-Path $folder 'hold.signal'))) { $problems.Add('the holder did not hold the file ' + $case.HoldFile) }
            if ($case.PSObject.Properties['OwnMarks']) {
                # Backlog-67 (REQ-07): the log of each pure check has its two marked lines and no marked line of another run.
                foreach ($row in $pureCheckTable) {
                    foreach ($edition in @('5.1', '7')) {
                        $logName = '{0}-{1}.log' -f $row.Check, $edition
                        $marks = @((Read-LogText -Path (Join-Path $gateDir $logName)) -split "`r?`n" | Where-Object { $_.StartsWith('MARK ') })
                        $wanted = @(('MARK {0} [{1}] start' -f $row.Check, $edition), ('MARK {0} [{1}] end' -f $row.Check, $edition))
                        if (($marks -join '|') -cne ($wanted -join '|')) { $problems.Add(('{0} has the marked lines [{1}], expected [{2}]' -f $logName, ($marks -join '|'), ($wanted -join '|'))) }
                    }
                }
            }
            if ($null -ne $run) {
                if (-not $run.Started) { $problems.Add('the child did not start: ' + $run.StartError) }
                elseif ($run.TimedOut) { $problems.Add('the child timed out') }
                elseif ($case.Exit -eq 'zero' -and $run.Code -ne 0) { $problems.Add('expected exit 0') }
                elseif ($case.Exit -eq 'nonzero' -and $run.Code -eq 0) { $problems.Add('expected an exit code other than 0') }
                foreach ($want in $case.Has) { if (-not $text.Contains($want)) { $problems.Add('missing: ' + $want) } }
                foreach ($unwanted in $case.Not) { if ($text.Contains($unwanted)) { $problems.Add('unexpected: ' + $unwanted) } }
                if ($case.PSObject.Properties['Order']) {
                    # Each text must come after the one before it (the first place of it after the place of the one before).
                    $at = 0
                    foreach ($next in $case.Order) {
                        $found = $text.IndexOf($next, $at, [System.StringComparison]::Ordinal)
                        if ($found -lt 0) { $problems.Add('not in this order: ' + ($case.Order -join ' < ') + ' (stops at: ' + $next + ')'); break }
                        $at = $found + $next.Length
                    }
                }
                if ($case.PSObject.Properties['LogFile'] -and -not (Read-LogText -Path (Join-Path $gateDir $case.LogFile)).Contains($case.LogHas)) { $problems.Add('missing in ' + $case.LogFile + ': ' + $case.LogHas) }
                if ($case.PSObject.Properties['Present']) { foreach ($relative in $case.Present) { if (-not (Test-Path -LiteralPath (Resolve-GatePath -Root $gateDir -Relative $relative))) { $problems.Add('missing path after the run: ' + $relative) } } }
                if ($case.PSObject.Properties['Absent']) { foreach ($relative in $case.Absent) { if (Test-Path -LiteralPath (Resolve-GatePath -Root $gateDir -Relative $relative)) { $problems.Add('unexpected path after the run: ' + $relative) } } }
                if ($case.PSObject.Properties['KeepFile']) {
                    $keepPath = Resolve-GatePath -Root $gateDir -Relative $case.KeepFile
                    if (-not (Test-Path -LiteralPath $keepPath -PathType Leaf)) { $problems.Add('the file ' + $case.KeepFile + ' is gone or is not a file') }
                    elseif ([System.IO.File]::ReadAllText($keepPath) -ne $case.KeepText) { $problems.Add('the text of ' + $case.KeepFile + ' changed') }
                }
                if ($case.PSObject.Properties['FileHas']) {
                    foreach ($want in $case.FileHas) { $wantPath = Resolve-GatePath -Root $gateDir -Relative $want.Path; if (-not (Test-Path -LiteralPath $wantPath -PathType Leaf) -or -not (Read-LogText -Path $wantPath).Contains($want.Text)) { $problems.Add('missing in ' + $want.Path + ': ' + $want.Text) } }
                }
                if ($case.PSObject.Properties['FileRecord']) {
                    # Ticket 3.6: a record of a JSONL file is found by its fields, not by its text, because Windows PowerShell 5.1 writes `>` as > and pwsh 7 does not. Every field of Match must be equal (ordinal).
                    foreach ($want in $case.FileRecord) {
                        $wantPath = Resolve-GatePath -Root $gateDir -Relative $want.Path
                        $recordFound = $false
                        if (Test-Path -LiteralPath $wantPath -PathType Leaf) {
                            foreach ($recordLine in ((Read-LogText -Path $wantPath) -split "`n")) {
                                if ($recordLine.Trim() -eq '') { continue }
                                $record = $null
                                try { $record = $recordLine | ConvertFrom-Json } catch { $record = $null }
                                if ($null -eq $record) { continue }
                                $allEqual = $true
                                foreach ($key in $want.Match.Keys) { if (-not $record.PSObject.Properties[$key] -or -not ([string]$record.$key -ceq [string]$want.Match[$key])) { $allEqual = $false } }
                                if ($allEqual) { $recordFound = $true; break }
                            }
                        }
                        if (-not $recordFound) { $problems.Add('no record in ' + $want.Path + ' with ' + ((@($want.Match.Keys) | ForEach-Object { $_ + '=' + $want.Match[$_] }) -join ', ')) }
                    }
                }
                if ($case.PSObject.Properties['FileNot']) {
                    foreach ($unwanted in $case.FileNot) { $unwantedPath = Resolve-GatePath -Root $gateDir -Relative $unwanted.Path; if (-not (Test-Path -LiteralPath $unwantedPath -PathType Leaf)) { $problems.Add('no file to read: ' + $unwanted.Path) } elseif ((Read-LogText -Path $unwantedPath).Contains($unwanted.Text)) { $problems.Add('unexpected in ' + $unwanted.Path + ': ' + $unwanted.Text) } }
                }
                if ($case.PSObject.Properties['MinSeconds'] -and $run.Seconds -lt $case.MinSeconds) { $problems.Add(('ran {0} s, expected at least {1} s' -f (Format-Seconds $run.Seconds), $case.MinSeconds)) }
            }
            $lines = @($text -split "`r?`n" | Where-Object { $_.Trim() -ne '' })
            $last = if ($lines.Count -gt 0) { $lines[$lines.Count - 1] } else { '' }
            $code = if ($null -ne $run -and $null -ne $run.Code) { $run.Code } else { 'n/a' }
            $ok = $problems.Count -eq 0
            if (-not $ok) { $failures++ }
            Write-Host ('{0} selftest {1}: exit {2}, {3}' -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $case.Name, $code, $last)
            if (-not $ok) {
                foreach ($problem in $problems) { Write-Host ('     ' + $problem) }
                foreach ($line in @($lines | Select-Object -Last 20)) { Write-Host ('     | ' + $line) }
            }
        }
    }
    finally {
        Remove-Item -LiteralPath $base -Recurse -Force -ErrorAction SilentlyContinue
    }
    Write-Host ('SELFTEST {0} ({1} cases{2})' -f $(if ($failures -eq 0) { 'PASS' } else { 'FAIL' }), $cases.Count, $partText)
    return $(if ($failures -eq 0) { 0 } else { 1 })
}

if ($SelfTest) { exit (Invoke-SelfTest) }

# Backlog-37 (AD-20, DW-416): on a runner of GitHub Actions (RUNNER_TEMP is set) the default folder is <RUNNER_TEMP>\mediastation-gate\<Ref>, the folder that ci.yml and release.yml upload as an artifact.
if ($LogDir -eq '') {
    if ($env:RUNNER_TEMP) { $LogDir = Join-Path $env:RUNNER_TEMP ('mediastation-gate\' + $Ref) }
    else { $LogDir = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-briefs\' + $Ref + '-gate') }
}
# The children run in the repo folder, so a relative folder would mean two places: make it a full path first.
if (-not [System.IO.Path]::IsPathRooted($LogDir)) { $LogDir = Join-Path (Get-Location).ProviderPath $LogDir }
$LogDir = [System.IO.Path]::GetFullPath($LogDir)
$trxDir = Join-Path $LogDir 'trx'
$selftestsDir = Join-Path $LogDir 'selftests'
$inventoryDir = Join-Path $LogDir 'inventory'
$gateExit = 1
$lock = $null
$lockError = ''
$waitWatch = [System.Diagnostics.Stopwatch]::StartNew()
try { $lock = Get-GateMutex -Name $MutexName -WaitMinutes $MutexWaitMinutes } catch { $lockError = $_.Exception.Message }
$waitWatch.Stop()
$held = $null -ne $lock -and $lock.Held
try {
    if (-not $held) {
        $reason = if ($lockError -ne '') { 'could not create {0}: {1}' -f $MutexName, $lockError } else { 'could not take {0} in {1} min' -f $MutexName, $MutexWaitMinutes.ToString($invariant) }
        Write-StepVerdict -Name 'gate-mutex' -Seconds $waitWatch.Elapsed.TotalSeconds -Ok $false -Reason $reason -LogPath ''
        Write-Host 'GATE FAIL'
    }
    else {
        # Ticket 3.1 (DW-418): under the mutex, before the first step, the gate makes the whole -LogDir folder new. A folder that it cannot make or delete is a FAIL, and no step runs.
        $logDirWatch = [System.Diagnostics.Stopwatch]::StartNew()
        $logDirProblem = Initialize-GateLogDir -Path $LogDir
        $logDirWatch.Stop()
        if ($logDirProblem -ne '') {
            Write-StepVerdict -Name 'gate-logdir' -Seconds $logDirWatch.Elapsed.TotalSeconds -Ok $false -Reason $logDirProblem -LogPath ''
            Write-Host 'GATE FAIL'
        }
        else {
            $results = New-Object System.Collections.Generic.List[object]
            $steps = @(Get-GateSteps -TrxDir $trxDir -SelfTestsDir $selftestsDir -InventoryDir $inventoryDir -LogDir $LogDir)
            # Backlog-67: the pure checks run together (Invoke-PureSteps), at the place of the first one; each other step runs alone, in the order of the table.
            $pureSteps = @($steps | Where-Object { $_.Pure })
            foreach ($step in $steps) {
                if (-not $step.Pure) { $results.Add((Invoke-GateStep -Step $step -Folder $LogDir -TrxDir $trxDir)) }
                elseif ($step.Name -ceq $pureSteps[0].Name) { foreach ($result in @(Invoke-PureSteps -Steps $pureSteps -Folder $LogDir -TrxDir $trxDir)) { $results.Add($result) } }
            }
            $trxResult = @($results | Where-Object { $_.Name -eq 'dotnet-test' })[0].Trx
            $desktopResult = @($results | Where-Object { $_.Name -eq 'dotnet-list-desktop' })[0].Desktop
            $known = $null -ne $trxResult -and $trxResult.Files -gt 0 -and $trxResult.Results -gt 0 -and $trxResult.Parsed
            $passedText = if ($known) { [string]$trxResult.Passed } else { 'n/a' }
            $failedText = if ($known) { [string]$trxResult.Failed } else { 'n/a' }
            $skippedText = if ($known) { [string]$trxResult.Skipped } else { 'n/a' }
            $desktopText = if ($null -ne $desktopResult) { [string]$desktopResult } else { 'n/a' }
            Write-Host ('DOTNET passed={0} failed={1} skipped={2} desktopExcluded={3}' -f $passedText, $failedText, $skippedText, $desktopText)
            # Ticket 3.6 (AD-22): one line for each runner, counted from the inventory files that this run wrote (n/a for a runner whose file is not there). A runner of $vitestStepRunners has a line only when the table
            # of the steps has its step; ticket 4.8 put npm-test-edge into the table, so `vitest-edge` has its line after `vitest`. The line DOTNET above counts the rows of the TRX files, this one counts the names of the tests.
            foreach ($runnerName in $runnerOrder) {
                $stepOfRunner = @($vitestStepRunners.Keys | Where-Object { $vitestStepRunners[$_] -ceq $runnerName })
                if ($stepOfRunner.Count -gt 0 -and @($stepTable | Where-Object { $_.Name -ceq $stepOfRunner[0] }).Count -eq 0) { continue }
                $fileName = if ($runnerName -ceq 'selftest' -or $runnerName -ceq 'check') { 'cases.jsonl' } else { $runnerName + '.jsonl' }
                $runnerCounts = Get-InventoryCounts -Path (Join-Path $inventoryDir $fileName) -Runner $(if ($fileName -ceq 'cases.jsonl') { $runnerName } else { '' })
                if ($null -ne $runnerCounts) { Write-Host ('RUNNER {0} passed={1} failed={2} skipped={3}' -f $runnerName, $runnerCounts.Passed, $runnerCounts.Failed, $runnerCounts.Skipped) }
                else { Write-Host ('RUNNER {0} passed=n/a failed=n/a skipped=n/a' -f $runnerName) }
            }
            # Ticket 2.6: runs = the steps of the pure checks, failed = how many of them are a FAIL, desktopExcluded = the sum of the cases the two runs of the check left out (n/a when a run printed no count).
            $pureResults = @($results | Where-Object { $_.Pure })
            $noDesktopResults = @($pureResults | Where-Object { $_.Check -eq $noDesktopCheck })
            $excludedText = if ($noDesktopResults.Count -gt 0 -and @($noDesktopResults | Where-Object { $null -eq $_.Excluded }).Count -eq 0) { [string](@($noDesktopResults | ForEach-Object { $_.Excluded } | Measure-Object -Sum).Sum) } else { 'n/a' }
            # Ticket 3.21: deferred = the sum of the DEFERRED counts of the same two runs, with the same rule. Ticket 4.7: deferred above 0 is a FAIL of its step, and the step is counted in failed.
            $deferredText = if ($noDesktopResults.Count -gt 0 -and @($noDesktopResults | Where-Object { $null -eq $_.Deferred }).Count -eq 0) { [string](@($noDesktopResults | ForEach-Object { $_.Deferred } | Measure-Object -Sum).Sum) } else { 'n/a' }
            Write-Host ('CHECKS runs={0} failed={1} desktopExcluded={2} deferred={3}' -f $pureResults.Count, @($pureResults | Where-Object { -not $_.Ok }).Count, $excludedText, $deferredText)
            # Ticket 4.8 (AD-20): the version of the browser of L3 = the last line of the log of the step npm-test-edge that the harness prints at each start of Edge; n/a when the step gave none (the step is a FAIL then).
            # The line alone does not change the verdict.
            $versionResults = @($results | Where-Object { $_.Name -ceq 'npm-test-edge' -and $null -ne $_.Version })
            $versionText = if ($versionResults.Count -gt 0) { [string]$versionResults[0].Version } else { 'n/a' }
            Write-Host ('EDGE version={0}' -f $versionText)
            # Ticket 3.3 (AD-22): the counts of the map test, from the log of the step coverage-map; n/a when the step has no line (it is a FAIL then).
            $mapResult = @($results | Where-Object { $_.Name -eq 'coverage-map' })[0].Map
            if ($null -ne $mapResult) { Write-Host ('MAP covered={0} live-only={1} gap={2}' -f $mapResult.Covered, $mapResult.LiveOnly, $mapResult.Gap) }
            else { Write-Host 'MAP covered=n/a live-only=n/a gap=n/a' }
            # Ticket 3.28: the SDK of this run, one call after the steps; the value is for the line only and is not in the verdict or in $gateExit.
            $sdkVersion = Get-DotnetSdkVersion -Folder $LogDir
            Write-Host ('DOTNET-SDK version={0}' -f $sdkVersion)
            $allPass = @($results | Where-Object { -not $_.Ok }).Count -eq 0
            if ($allPass -and $known -and $trxResult.Failed -eq 0 -and $trxResult.Skipped -eq 0) { Write-Host 'GATE PASS'; $gateExit = 0 }
            else { Write-Host 'GATE FAIL' }
        }
    }
}
finally {
    if ($held) { $lock.Mutex.ReleaseMutex() }
    if ($null -ne $lock) { $lock.Mutex.Dispose() }
}
exit $gateExit
