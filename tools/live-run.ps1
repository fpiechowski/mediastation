<#
.SYNOPSIS
    Ticket 6.6 (AD-21, AD-22): the live run script. This ticket builds its core: the plan of invocations taken from tools/coverage-map.json, one run of
    each invocation, and the result of each map item judged from the STEP lines of the invocations in its `run`. Ticket 6.11 adds the idle check before and between invocations and the watch
    of the input of a person (see below).

.DESCRIPTION
    The rules are in tools/live-run/plan.ps1 (pure functions; this script and its -SelfTest call the same ones):
      - One run per call (AD-22, "Jeden bieg na wywolanie"): the text of a `run` (trimmed, ordinal) is the invocation. Every item that names the same text shares
        one run of the check. The order is the order of the map. Only a `live-only` item puts an invocation in the plan; `desktop:*` items are judged by L5 (ticket 6.15, below).
      - Never a retry: the script does not run a call again for any result. A retry by reason is a decision of the Lead (AD-21).
      - Only the STEP lines of the invocations in the `run` of an item judge it; the exit code of a check is never read. The result is pass, fail, not-applicable
        or could-not-run, with the reason of the line for the last three. The reasons and the result of each come from tools/MediaStation.Checks.psm1.
      - A reason is required (AD-22, "Powod obowiazkowy"): NOT-APPLICABLE or COULD-NOT-RUN with no reason is `fail no-reason`.
      - A step with no STEP line in the invocation is `could-not-run no-step-line`. A line the module rejects, or two lines of one step in one invocation, is
        `fail bad-step-line`. A `run` the parser cannot split into a script path and constants is `fail bad-run` and does not start. These two reasons are
        new in this ticket; AD-22 names only no-step-line and no-reason.
      - A step that the call of the item did not select (`not-selected` in its `run`) is `fail not-selected`: the map names a call that cannot give the step. A
        not-selected line of another invocation of the same check does not touch the item.
      - An item with `needsPerson` is `not-applicable needs-person` and never waits for a person; an invocation whose items all have `needsPerson` does not run.
      - The field `excluded` (`DW-<n>`) of an item, the known red step (ticket 6.7, AD-22: the map owns the exclusion): a clean `STEP <step> FAIL` line of an invocation in the
        `run` of the item gives the result `excluded` with the reason `DW-<n>`, not `fail`. The check still prints PASS or FAIL; `excluded` is the result of the item, not of the line.
        PASS stays `pass`, the other results stay, and a fail with a reason (no-reason, bad-step-line, not-selected, bad-run) is an error of the check or of the map and stays `fail`.
        The rule of the field is Get-MapItemExclusion of tools/check-netflix-dpad/verdict.ps1 (the same one that check-netflix-dpad reads): only a `live-only` or `gap` item of
        a check step, and the whole step. A field with a problem is not applied. The rank is fail > could-not-run > excluded > not-applicable > pass.
      - An item with a list of `run` gets the worst result of the list: fail > could-not-run > excluded > not-applicable > pass; on a tie the first call of the list gives
        the reason and the evidence. A `covered` item with no `run` gets the worst result of the lines of the invocations of its check that are in the plan.
      - tools/live-run.config.json (schema 1) gives extra arguments for a script (`extraArguments`: { script, add[] }); the key of the invocation stays the text
        of the map. Today it has one row: -NonInteractive for tools/check-netflix-preflight.ps1 (DW-437).
    The result of an item never changes its `status` in the map (`MapStatus`).

    The report (ticket 6.8, AD-22 "Raport"; the functions are in tools/live-run/report.ps1): the verdict is `red` (exit 1) with one `fail`, else `could-not-run` (exit 2) with one
      `could-not-run`, else `green` (exit 0); `not-applicable` and `excluded` do not block and a run with no item is green. A run writes `<report folder>\<runId>\run.jsonl` (JSON Lines,
      UTC) and `report.json` (the fields of AD-22), and its last line of output is `LIVE-RUN <verdict> <full path of report.json>`. At the start it deletes the run folders of the
      report folder that are older than 90 days (by the date in their name; `tree` and any other name stay). The report folder, the clock, the machine, the SHA and the call of a
      check are parameters of Invoke-LiveRunPipeline: tests give a temp folder and a fake clock. The report folder of a real run, `%LOCALAPPDATA%\MediaStation\live-runs`, is set by the
      real run (ticket 6.17, below).

    The idle check (ticket 6.11, AD-21 "Between items and during an item", R4; the functions are in tools/live-run/idle.ps1 and in Invoke-LiveRunPipeline): before the first invocation
      Get-IdleVerdict of the module decides with all six signals (`busy` or `locked` ends the run with no lock: `could-not-run` with that reason, exit 2); then the lock seam is asked; before each
      next invocation it decides again with no `lock` signal and with the `input` threshold "no input since the end of the invocation before" (a check injects input itself); during each
      invocation a low-level hook records the input, and real input (a flag `injected` that is not set) ends that invocation as `could-not-run user-returned`, not `fail`, and stops the run.
      An invocation that does not run gives its items `could-not-run <reason>`. Every decision is an `idleVerdict` event of run.jsonl, a lock is a `lock` event and a stop is a `stop` event.
      The self-test compares the offsets and the bits of the hook with the Win32 structures (ticket backlog-43) and runs the decision on fake events; the desktop cases of check-checks-module.ps1 (-DesktopOnly, L5) start the hook (DW-515). Stopping the process of
      a check at real input is done by Invoke-LiveRunProcess (tools/live-run/start.ps1, ticket 6.17, DW-513).

    The lock (ticket 6.12, AD-21 "foreground.lock"; the seam is in tools/live-run/lock.ps1): this script is the only writer of foreground.lock. New-LiveRunLockSeam gives the `-Lock @{ Acquire; Release }` seam of
      Invoke-LiveRunPipeline with a real file: Acquire writes the record { pid, variant, phase, startedAt } with CreateNew and sets MS_FOREGROUND_LOCK_OWNER to the pid of the script, so each check that
      the script starts (a child process inherits the environment) sees the lock as its own (`own`, also with -OwnerPid 0); Release removes the file only when the record names this process and always
      puts the variable back, also after a failure of the script (the `finally` of the pipeline). The seam is tested on a temp path; the real run (ticket 6.17) uses the path of the module, `Context.LockPath`.

    L5 (ticket 6.15, AD-20 and AD-22; the functions are in tools/live-run/l5.ps1): the items `desktop:` have two sources, and the plan starts with one call for each of the sources that the map has an item of (`l5-dotnet`, then
      `l5-cases`; they run before the checks). `dotnet test MediaStation.slnx --filter "Category=Desktop"` writes TRX files to `<run folder>\l5\dotnet`; an item `desktop:<className>` is judged from the rows of its class
      (a theory has one row for each case; the name of a row is the TestMethod, not the testName). `tools\check-checks-module.ps1 -DesktopOnly` runs in Windows PowerShell 5.1, whatever the edition of this script; an item
      `desktop:check-checks-module#<case>` is judged from its `CASE` line. An L5 call never waits for a STEP line and its exit code is not read. A class or a case with no result is `could-not-run no-test` (never `pass`);
      a skipped test is `could-not-run skipped`, and more than one skipped row of a class with the text DW-310 or DW-311 is `fail` (AD-20, DW-347); a class that ran with no item in the map is a new row `desktop:<class>`
      with `mapStatus` null and `fail no-map-item` (DW-442); an item with a `run` that is not the source of L5 is `fail bad-run`. The two commands go through one seam, `-L5Invoker` (required, like -IdleFacts: with none the
      script stops at the start with exit 2); the self-test gives a fake one with a fake TRX and fake CASE lines, so no real `dotnet test`, no window and no desktop test runs. The real seam, Get-LiveRunDefaultL5Invoker, runs the two commands through Invoke-LiveRunProcess (ticket 6.17).

    The gate mutex (ticket 6.16, AD-21 step 5, "Done when" 6 of epic-zywy-bieg-raz-na-epike; the functions are in tools/live-run/mutex.ps1 and in Invoke-LiveRunPipeline): the two L5 calls use the same files as the gate of
      a Lead (tools/run-gates.ps1), so the run holds the named mutex of the gate (`Local\MediaStation.Gate`) while they run. The first L5 call that runs takes it, after the idle decision and the lock, with the wait rule of the
      gate (`WaitOne(0)`, then one line `waiting for <name>` and a wait of -MutexWaitMinutes, 60 by default); a mutex left by a run that ended is taken. It is given back after the last L5 call, before the first check, and
      in the `finally` of the pipeline. A mutex that is not taken within the limit gives each item `desktop:` `could-not-run busy` (the evidence names the mutex and the limit), no L5 call starts, and the checks run: it is not a
      stop of the run, and the script never waits or tries again (a retry is the decision of the Lead, AD-21). After a wait the machine is decided again, because the watch of the input did not run (`idleVerdict` with `after`
      = `gate-mutex-wait`). Each step is a `gateMutex` event of run.jsonl. The name is a required parameter of the pipeline; -SelfTest and -TestPipeline use only a name of a test (`Local\MediaStation.Gate.LiveRunTest.<guid>`),
      because the gate that runs the self-test holds the real mutex, and -TestPipeline refuses the real name. The self-test gives the mutex to a second process (a holder) and asks a third (a probe) whether it is free.

    The real run (ticket 6.17, AD-21 steps 1 to 4 and 7; the functions are in tools/live-run/start.ps1): `tools/live-run.ps1 -Trigger <trigger> [-Scope <scope>]` with no test switch. The order is fixed:
      (1) the refusal: the script reads one key of the file `_bmad/custom/fp-lead-core.toml` of the checkout, `live_run` in `[workflow]`; only a bare `true` is on, and any other form (no key, false, a string, another
      case, the key twice, a key in another section) is off. No other key of the file starts a run. Then it asks git whether the checkout is the main one: a linked worktree, or an answer that git does
      not give, is refused. A refusal prints `REFUSED <live-run-off|worktree>: <detail>`, then `LIVE-RUN could-not-run none`, exits 2 and starts nothing (no report folder, no tree, no lock, no call).
      (2) the SHA of `refs/heads/master`, and the map and the config of that commit (`git show`), so the run judges master and not the files of the checkout; (3) the idle decision, the lock, and then the worktree
      of the run, `%LOCALAPPDATA%\MediaStation\live-runs\tree` (detached on the SHA; an old tree is put on it with `checkout --force` and `clean -ffdx`; a folder that is not a worktree of the repository is not touched)
      and its build (`npm ci`, `npm run contracts`, `npm run build:page` in `web`, then `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained`; the first step that fails, or a publish with no
      MediaStation.exe, stops the build). A preparation of the tree that did not succeed (a step of the build, a folder that is not a worktree, another HEAD) gives every item `could-not-run prepare-failed` (a reason of the script; `no-build` stays the reason of a STEP line of a check); after a good build the machine is decided again (the user may have come back). (4) the items run from the
      tree: a check is a child process of the same edition with the tree as its folder, the L5 calls run in the tree. Every call goes through one runner, Invoke-LiveRunProcess: no __COMPAT_LAYER, output in files,
      a time limit (30 minutes) and a stop of the whole process tree at real input. The git calls run with no GIT_* variable of the process. The gate mutex wait is made in slices of 1 s (DW-518).
      -TestStart runs the same Invoke-LiveRunStart on a spec file (-StartSpecPath) of a temp git repository, with fake build steps and fake seams of the idle check; its guard refuses a path outside the temp folder, a path
      under %LOCALAPPDATA%\MediaStation, the repository of the script, the real gate mutex and -BreakRule. A parameter of the tests with no test switch is refused by a real run before anything is read.

    The drift probe (ticket 7.7, AD-21, AD-22, AD-23; the functions are in tools/live-run/probe.ps1): `tools/live-run.ps1 -Trigger probe` (no scope) runs the same real run, but its plan is ONE invocation, the item `drift-probe`
      (`mapStatus` probe), and the map is not planned. The order of AD-21 stays (refusal, idle decision, lock, build of the tree, the item, release in `finally`, report). Inside the item, three Node tools of the tree of the run
      run in turn, each through Invoke-LiveRunProcess (the folder of the tree, a limit of 30 minutes, no GIT_* variable, MS_FOREGROUND_LOCK_OWNER inherited from the lock): `tonight` (tools/drift-probe-summary.mjs, a report of a probe
      of this night is `could-not-run busy`; a refusal is `fail error`), the capture (tools/drift-probe-capture.mjs) and the assessment (tools/drift-probe-assess.mjs). The result comes from the field `result` of the JSON of each
      tool, never from its exit code (DW-547): `pass` is `pass`, `drift` is `fail drift`, `error` is `fail error`, `could-not-run` keeps its reason; no JSON, or an unknown `result`, is `fail error`. The `evidence` starts with the word of AD-23
      and holds the path of the dump relative to %LOCALAPPDATA%. A page after the end of the session is `could-not-run no-session` (DW-553). The item is there also after a stop of the run (`busy`, `locked`, `prepare-failed`,
      `user-returned`). The key `allowLocked` of tools/drift-probe.config.json (of the SHA of the run; only a JSON `true`) lets the probe run on a locked screen when `notification:locked` is the only busy signal; any other signal still stops it.
      The script never sets `live_run` and never registers a task (ticket 7.8).
      After the report (ticket 7.11, DW-554) the run calls `node tools/drift-probe-summary.mjs summary --config <tree>\tools\drift-probe.config.json --runs <the folder of the runs> --out <drift-probe beside it>` once, through a seam of its
      own (-ProbeSummary, probe.ps1), after the lock is released and after the event `end`. It writes the event `summary` (`result`, `alert`, `toast`, or the error) and one line `SUMMARY ...` before `RESULT`; it never changes the verdict or
      the exit code, and the last line stays `LIVE-RUN <verdict> <path>`. It does not run for another trigger, after a refusal of the start, or when the script itself failed. A real run never sets MS_DRIFT_PROBE_TOAST_FILE, so its
      toast is a real one; -SelfTest sets that variable to a temp file for the whole run, so no test shows a toast or writes to %LOCALAPPDATA%\MediaStation\drift-probe.

    The measurement of the screens (ticket 7.9, AD-21, AD-22, AD-23 "Pomiar ekranow", R11, R4; the functions are in tools/live-run/measure.ps1): `tools/live-run.ps1 -Trigger measure` (no scope) is the same real run with ONE item, `measure`
      (`mapStatus` measure), and no map. Inside the item ONE Node tool runs, `node tools/drift-probe-capture.mjs --measure`: it browses like the probe and reads the devices page of the account (the path and the markers are in
      tools/drift-probe.config.json), and says only numbers and words of a closed list: the evidence is `pass: devices <n>; activeDevices <k>; occupiesScreen yes|no|unknown; billboardVideo yes|no; capturedWhileLocked true|false;
      screenshotOrDomOk true|false; allowLockedAdvice set-true|keep-false|not-measured; dump <path>`, never a name. The measurement runs ONCE (R4): after the report, an item that is not `could-not-run` writes the marker
      %LOCALAPPDATA%\MediaStation\live-runs\measure.done (the line `MEASURE marker ...`); no code removes or overwrites it. A run that finds it ends `could-not-run busy` before the idle check (the line `MEASURE done-already ...`),
      with no decision, lock, build or child; a repeat is the decision of the user (delete the marker). `-AllowLocked` (only a person gives it) lets the measurement run on a locked screen when that is the only busy signal; with any other
      trigger it is an error of the call (`live-run: -AllowLocked is only for -Trigger measure`, exit 2, nothing starts), and the key `allowLocked` of the config has no effect on a measurement. The switch `live_run` refuses it like any run.

    -SelfTest runs every row of the I/O matrix of the ticket on a fake map, a fake config and fake checks in a temp folder (no app, no Edge, no Netflix, no
    file under %LOCALAPPDATA%\MediaStation; one case, `idle-facts-reader-reads-facts`, reads the idle facts of the machine, read only, and cases compile the type of the input hook and compare its offsets and bits with the Win32 structures, without starting it), prints `CASE PASS|FAIL <case>` lines (Write-CaseResult) and `SELFTEST PASS|FAIL: <n> cases`, exit 0 or 1.
    For each of the rules no-reason, worst-of-list, not-selected, excluded, verdict, verdict-excluded, retention, report, injected, between-threshold, idle-before-first, idle-between, lock-owner-env, lock-release, no-test, no-map-item, theory-row, gate-mutex, gate-mutex-release, live-run-key, worktree-check, build-stop, prepare-failed, call-limit, call-limit-evidence, input-stop, measure-done and summary-call it also turns the rule wrong
    and runs the group of cases of that rule in this process (backlog-45): the case of the rule must be red. Only gate-mutex-release runs as a child with -BreakRule (the wrong rule leaves the mutex taken by a thread of the process, and the child proves the command line path): it must give exit 1.

.PARAMETER SelfTest
    Run the cases and exit.

.PARAMETER ShowPlan
    Read the map and the config, print one `PLAN RUN <script> <arguments>`, `PLAN SKIP needs-person <run>` or `PLAN BAD-RUN <run>` line per invocation in the order
    of the plan, and one `PLAN L5 <run text of the source>` line for each L5 call (they come first), then `PLAN invocations=<n> run=<a> skip=<b> bad=<c> l5=<d>`. Nothing is started. Exit 0.

.PARAMETER TestPipeline
    Test only: run the whole pipeline (Invoke-LiveRunPipeline) on -MapPath, -ConfigPath, -Root and -ReportRoot, with -Trigger and -Scope. It starts the checks of the map under
    -Root, so it first asks Get-LiveRunTestPipelineRefusal, on -Root and -ReportRoot resolved once by the PowerShell provider: it refuses (`live-run: -TestPipeline refused:
    <reason>` on the error stream, the last line `LIVE-RUN could-not-run none`, exit 2, nothing starts) a -Root that is the repository of this script or holds
    tools\live-run.ps1, tools\coverage-map.json or .git (another checkout or copy), an empty -ReportRoot, a -ReportRoot under the MediaStation folder of %LOCALAPPDATA%,
    of the known local application data folder or of AppData\Local in the real user profile, and -BreakRule. Exit code 0, 1 or 2 as the verdict; the last line of stdout is `LIVE-RUN <verdict> <path>`.

.PARAMETER AllowLocked
    Only with a real run of `-Trigger measure` (ticket 7.9): the measurement may run when the only busy signal is a locked screen (`notification:locked`); any other signal still stops it. With another trigger it is an error of the call (exit 2).
    Only a person gives it; the config of the repository cannot (AD-21).

.PARAMETER ProbeAssessCases
    Test only (ticket 7.7, R6-P14): runs the real assessment of the drift probe (`node tools/drift-probe-assess.mjs`, L3 in headless Edge on fixtures) in the pipeline of a probe run, in this process, with a fake `tonight` and a fake
    capture that gives a copy of the fixtures of the repository as the dump. Two cases: a clean dump (`LIVE-RUN green`, exit 0) and a dump with `nav-home` renamed in browse.html (`LIVE-RUN red`, `fail drift`). It needs `npm ci` and
    `npm run contracts` in web/, takes about 150 s, and is not part of -SelfTest (the step `selftests` of the gate has a limit of 25 min). Prints `CASE PASS|FAIL` lines and `SELFTEST PASS|FAIL: <n> cases`.

.PARAMETER ReportRoot
    The folder of the runs (-TestPipeline): the run writes `<ReportRoot>\<runId>\run.jsonl` and `report.json`, and the retention works in it. There is no default here.

.PARAMETER Trigger
    -TestPipeline: `epic`, `backlog`, `probe` or `measure` (a real run: `epic`, `backlog`, `probe` or `measure`; `probe` and `measure` have their own plan and no scope). Allowed pairs with -Scope: epic and epic-<slug>, backlog and backlog, measure with no scope. `-TestPipeline -Trigger probe` and `-Trigger measure` are refused with `needs -ProbeRunner` (exit 2): they have their own seam, so their cases run in -SelfTest and -ProbeAssessCases.

.PARAMETER Scope
    -TestPipeline: `epic-<slug>` or `backlog`; empty for `probe` and `measure`.

.PARAMETER BreakRule
    Test only (with -SelfTest): one rule turned wrong, to prove that its case gives exit 1: no-reason, worst-of-list, not-selected, excluded, verdict (a could-not-run gives green),
    verdict-excluded (an `excluded` result blocks), retention (nothing expires), report (no `machine` field), injected (the flag of an input event is read the other way round),
    between-threshold (the threshold of the config between invocations), idle-before-first (the decision before the first invocation is ignored), idle-between (the decision between invocations
    is ignored), lock-owner-env (Acquire of the real lock seam leaves MS_FOREGROUND_LOCK_OWNER alone), lock-release (Release leaves the file), no-test (an L5 item with no TRX row or no CASE line gets `pass`),
    no-map-item (a class that ran with no item in the map is not reported), theory-row (only the first row of each test counts in the TRX), gate-mutex (the pipeline says the gate mutex is held and takes none) or
    gate-mutex-release (the pipeline does not give the gate mutex back), live-run-key (the reader of the switch reads another key of the file and not `live_run`), worktree-check (a linked worktree is the main checkout),
    build-stop (a build step that fails does not stop the build), prepare-failed (a failed preparation of the tree gives `no-build` again), call-limit (the time limit of a call is ignored), call-limit-evidence (the evidence of a step with no
    STEP line does not name the limit of the call) or input-stop (real input does not stop the process of a call) or measure-done (a measurement that finds the marker of an earlier one removes it and runs again) or summary-call (a probe run does not call `summary` after the report). -TestPipeline and -TestStart refuse it.

.PARAMETER TestStart
    Test only (ticket 6.17): run Invoke-LiveRunStart, the real start, on the spec file of -StartSpecPath: a temp git repository, fake build steps and the fake seams of the idle check. It first asks
    Get-LiveRunTestStartRefusal (a path of the spec outside the temp folder or under %LOCALAPPDATA%\MediaStation, the repository of this script or a checkout that holds tools\live-run.ps1, the real gate mutex and
    -BreakRule are refused: `live-run: -TestStart refused: <reason>`, the last line `LIVE-RUN could-not-run none`, exit 2). Otherwise the exit code is 0, 1 or 2 as for a real run.

.PARAMETER StartSpecPath
    Test only (-TestStart): a JSON file with `repoRoot`, `tree`, `reportRoot`, `lockPath` and `buildLog` (full paths in the temp folder), `idle` (the spec of New-LiveRunFakeSeams, with `lock.real` true), `build`
    (a step name -> { exit; lines; exe }, see New-LiveRunFakeStepRunner) and `callTimeoutMinutes`.

.PARAMETER MutexName
    Test only (-TestPipeline, ticket 6.16): the name of the gate mutex of the pipeline. Empty (the default) is a name of a test, `Local\MediaStation.Gate.LiveRunTest.<guid>`, that no other process holds. The real name,
    `Local\MediaStation.Gate` (any case), is refused: the gate that runs the self-test holds it.

.PARAMETER MutexWaitMinutes
    Test only (-TestPipeline, ticket 6.16): the limit of the wait for the gate mutex, in minutes (0 to 1440). Given, it replaces the limit of the fake seams (0.05 minute); not given, the fake seams decide. The limit of a real run is 60.

.PARAMETER IdleFakePath
    Test only (-TestPipeline): a JSON file with the fake facts, the fake input events and the fake lock of the idle check (the format is in New-LiveRunFakeSeams). Without it the pipeline
    gets fake seams for which everything is idle, no input event comes and there is no lock. The pipeline of -TestPipeline never reads the machine and never starts the hook.

.PARAMETER MapPath
    The coverage map (default: tools/coverage-map.json under -Root).

.PARAMETER ConfigPath
    The config (default: tools/live-run.config.json under -Root).

.PARAMETER Root
    The folder that holds `tools/` (default: the folder above this script). The invocations start `<Root>\<script path of the run>`.

.EXAMPLE
    pwsh -NoProfile -File tools/live-run.ps1 -ShowPlan

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/live-run.ps1 -SelfTest
#>
param(
    [switch]$SelfTest,
    [switch]$ShowPlan,
    [switch]$TestPipeline,
    [switch]$TestStart,
    [switch]$ProbeAssessCases,
    [ValidateSet('', 'no-reason', 'worst-of-list', 'not-selected', 'excluded', 'verdict', 'verdict-excluded', 'retention', 'report', 'injected', 'between-threshold', 'idle-before-first', 'idle-between', 'lock-owner-env', 'lock-release', 'no-test', 'no-map-item', 'theory-row', 'gate-mutex', 'gate-mutex-release', 'live-run-key', 'worktree-check', 'build-stop', 'call-limit', 'input-stop', 'prepare-failed', 'call-limit-evidence', 'measure-done', 'summary-call')][string]$BreakRule = '',
    [string]$StartSpecPath = '',
    [string]$IdleFakePath = '',
    [string]$MutexName = '',
    [ValidateRange(0, 1440)][double]$MutexWaitMinutes = 60,
    [string]$MapPath = '',
    [string]$ConfigPath = '',
    [string]$Root = '',
    [string]$ReportRoot = '',
    # No ValidateSet: a bad trigger must stop with `LIVE-RUN could-not-run none` and exit 2 (Test-LiveRunTriggerScope), not with a binding error and exit 1.
    [string]$Trigger = '',
    [string]$Scope = '',
    # Ticket 7.9: only with -Trigger measure (a real run); any other trigger is refused by Invoke-LiveRunStart. Only a person gives it (AD-21).
    [switch]$AllowLocked
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
. (Join-Path $PSScriptRoot 'live-run\plan.ps1')
. (Join-Path $PSScriptRoot 'live-run\l5.ps1')
. (Join-Path $PSScriptRoot 'live-run\report.ps1')
. (Join-Path $PSScriptRoot 'live-run\idle.ps1')
. (Join-Path $PSScriptRoot 'live-run\lock.ps1')
. (Join-Path $PSScriptRoot 'live-run\mutex.ps1')
. (Join-Path $PSScriptRoot 'live-run\start.ps1')
. (Join-Path $PSScriptRoot 'live-run\probe.ps1')
. (Join-Path $PSScriptRoot 'live-run\measure.ps1')
# The one rule of the `excluded` field of a map item (ticket 6.7, AD-22), shared with tools/check-netflix-dpad.ps1: only its functions are used here.
. (Join-Path $PSScriptRoot 'check-netflix-dpad\verdict.ps1')
$script:LiveRunBrokenRule = $BreakRule
# A list while Invoke-BreakRuleCases runs the group of a rule in this process (Add-LiveRunCase keeps the cases in it and prints nothing); $null otherwise (backlog-45).
$script:BreakRuleCapture = $null
if ($Root -eq '') { $Root = Split-Path -Parent $PSScriptRoot }
if ($MapPath -eq '') { $MapPath = Join-Path $Root 'tools\coverage-map.json' }
if ($ConfigPath -eq '') { $ConfigPath = Join-Path $Root 'tools\live-run.config.json' }

function Read-LiveRunMap {
    # The items of the coverage map (tools/coverage-map.schema.md), in the order of the file. -Text (ticket 6.17) is the text of the map, read from a commit with `git show`, with the same rules as a file; -Path then
    # only names the source in a message.
    param([string]$Path = '', [string]$Text = $null)
    $source = $(if ($PSBoundParameters.ContainsKey('Text')) { 'the map of the commit' } else { $Path })
    $map = $(if ($PSBoundParameters.ContainsKey('Text')) { $Text } else { [System.IO.File]::ReadAllText($Path) }) | ConvertFrom-Json
    if ($map.schemaVersion -ne 1 -or $null -eq $map.items) { throw "live-run: $source has schemaVersion '$($map.schemaVersion)' or no items, expected 1 and a list" }
    return @($map.items)
}

function Read-LiveRunConfig {
    # The `extraArguments` rows of tools/live-run.config.json. A missing file is no row; another schema version is an error. -Text (ticket 6.17): the text of the config of a commit (as for Read-LiveRunMap).
    param([string]$Path = '', [string]$Text = $null)
    $fromText = $PSBoundParameters.ContainsKey('Text')
    if (-not $fromText -and -not (Test-Path -LiteralPath $Path -PathType Leaf)) { return @() }
    $source = $(if ($fromText) { 'the config of the commit' } else { $Path })
    $config = $(if ($fromText) { $Text } else { [System.IO.File]::ReadAllText($Path) }) | ConvertFrom-Json
    if ($config.schemaVersion -ne 1) { throw "live-run: $source has schemaVersion '$($config.schemaVersion)', expected 1" }
    return @($config.extraArguments)
}

function Get-LiveRunPlanLines {
    # The -ShowPlan lines of a plan.
    param($Plan)
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($invocation in $Plan.Invocations) {
        if ($invocation.Kind -cne 'check') { $lines.Add('PLAN L5 ' + $invocation.Key) }
        elseif ($invocation.Runs) { $lines.Add('PLAN RUN ' + ((@($invocation.Script) + @($invocation.Arguments)) -join ' ')) }
        elseif ($invocation.SkipReason -ceq 'bad-run') { $lines.Add('PLAN BAD-RUN ' + $invocation.Key) }
        else { $lines.Add('PLAN SKIP needs-person ' + $invocation.Key) }
    }
    $lines.Add(('PLAN invocations={0} run={1} skip={2} bad={3} l5={4}' -f $Plan.Count, $Plan.Run, $Plan.Skip, $Plan.Bad, $Plan.L5))
    return $lines.ToArray()
}

function Get-LiveRunDefaultInvoker {
    # The seam of the run: a child process of the same edition, `-NoProfile -NonInteractive -ExecutionPolicy Bypass -File <script> <arguments>`.
    # Returns the lines of its output (stdout and stderr), with no carriage return. The exit code is not returned: it never judges an item.
    return {
        param([string]$ScriptPath, [string[]]$Arguments)
        $hostPath = (Get-Process -Id $PID).Path
        $saved = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try { return @(& $hostPath -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $ScriptPath @Arguments 2>&1 | ForEach-Object { ([string]$_).TrimEnd("`r") }) }
        finally { $ErrorActionPreference = $saved }
    }
}

function Invoke-LiveRunPlan {
    # Runs each invocation that `Runs`, once, in plan order, through -Invoker (a script block taking the full script path and the argument list and returning
    # lines). Returns a dictionary: the key of the invocation -> its lines. There is no retry and no limit of time here (a real run uses Invoke-LiveRunProcess of tools/live-run/start.ps1, ticket 6.17). The L5 calls of the plan are not run here (the pipeline runs them, -L5Invoker).
    param($Plan, [string]$Root, [scriptblock]$Invoker = $(Get-LiveRunDefaultInvoker))
    $output = New-Object 'System.Collections.Specialized.OrderedDictionary'
    foreach ($invocation in $Plan.Invocations) {
        if ($invocation.Kind -cne 'check' -or -not $invocation.Runs) { continue }
        $scriptPath = Join-Path $Root ($invocation.Script -replace '/', '\')
        $output[$invocation.Key] = @(& $Invoker $scriptPath ([string[]]@($invocation.Arguments)))
    }
    return $output
}

# --- Fake seams of the idle check (test only; ticket 6.11) ---

function Test-FakeHasKey {
    param($Object, [string]$Name)
    if ($null -eq $Object) { return $false }
    if ($Object -is [System.Collections.IDictionary]) { return $Object.Contains($Name) }
    return ($null -ne $Object.PSObject.Properties[$Name])
}

function Get-FakeKeys {
    param($Object)
    if ($null -eq $Object) { return @() }
    if ($Object -is [System.Collections.IDictionary]) { return @($Object.Keys | ForEach-Object { [string]$_ }) }
    return @($Object.PSObject.Properties | ForEach-Object { $_.Name })
}

function Add-FakeLockLog {
    param([string]$Path, [string]$Text)
    if ($Path.Length -gt 0) { [System.IO.File]::AppendAllText($Path, $Text + "`r`n") }
}

function New-LiveRunFakeSeams {
    # Test only (ticket 6.11): the four seams of Invoke-LiveRunPipeline on a fake spec, so that no real fact is read and no real hook starts. -Spec is a hashtable or an object from JSON
    # (the file of -IdleFakePath); $null is "everything idle, no input event, no lock, no L5 result". Returns a hashtable to splat: IdleFacts, IdleConfig, InputWatch, Lock, L5Invoker, GateMutexName, GateMutexWaitMinutes.
    #   config      the section of the machine (default: 30 minutes, process `list`, MediaStation); an explicit $null is a missing config.
    #   decisions   the facts of the i-th decision (0 is the one before the first invocation); a missing entry is idle. The names are those of Get-IdleFacts (InputIdleS, NotificationState,
    #               XInput, DisplayRequired, Processes, StreamSession, LockState); `inputReadAfterEndS` (default 60, $null for no InputReadAt) sets InputReadAt in the phase between-items to
    #               the end of the invocation before plus that many seconds; `throw` makes the seam throw with that text.
    #   input       input[k] is the list of events { kind; flags } that the watch sees during the k-th invocation that starts (counted from 0).
    #   watchFails  the numbers k of the invocations whose watch cannot start.
    #   stopFails   the numbers k of the invocations whose watch cannot be read when the invocation ends (Stop throws).
    #   l5          { trx[]; caseLines[]; throws } (ticket 6.15): the fake L5 seam. `trx` is a list of TRX texts that a call of the `dotnet` source writes to its folder; `caseLines` are the lines that a call of the `cases`
    #               source returns; `throws` makes a call throw with that text. With no `l5` a call writes no TRX and returns no line.
    #   lock        { path; log; refuse; throws; real }: Acquire makes the file `path` (CreateNew; $false when it exists or `refuse`; throws with `throws`) and adds `acquire` (or `acquire-refused`) to
    #               `log`; Release deletes the file and adds `release`. With `real` the seam is the real one of tools/live-run/lock.ps1 on `path` (New-LiveRunLockSeam; no `log`).
    #               With no `lock` the pipeline keeps its default (no lock).
    #   gateMutex   { name; waitMinutes } (ticket 6.16): the gate mutex of the pipeline, returned as GateMutexName and GateMutexWaitMinutes. The default name is `Local\MediaStation.Gate.LiveRunTest.<guid N>`, a name that
    #               no other process holds, and the default limit is 0.05 minute (3 s).
    #   afterWait   the facts of the decision after a wait for the gate mutex (the same names as `decisions`); with none the decision is idle.
    #   afterBuild  the facts of the decision after the build of the worktree of the run (ticket 6.17; the same names); with none the decision is idle.
    param($Spec = $null)
    $config = [pscustomobject]@{ InputIdleMinutes = 30; Process = 'list'; Processes = [string[]]@('MediaStation'); StreamHost = $null }
    if (Test-FakeHasKey $Spec 'config') {
        $given = Get-LiveRunPropertyValue -Object $Spec -Name 'config'
        if ($null -eq $given) { $config = $null }
        else {
            $names = Get-LiveRunPropertyValue -Object $given -Name 'Processes'
            $config = [pscustomobject]@{ InputIdleMinutes = (Get-LiveRunPropertyValue -Object $given -Name 'InputIdleMinutes'); Process = [string](Get-LiveRunPropertyValue -Object $given -Name 'Process')
                Processes = $(if ($null -ne $names) { [string[]]@($names) } else { [string[]]@() }); StreamHost = (Get-LiveRunPropertyValue -Object $given -Name 'StreamHost') }
        }
    }
    $decisions = New-Object System.Collections.Generic.List[object]
    $rawDecisions = Get-LiveRunPropertyValue -Object $Spec -Name 'decisions'
    if ($null -ne $rawDecisions) { foreach ($entry in @($rawDecisions)) { $decisions.Add($entry) } }
    $inputs = New-Object System.Collections.Generic.List[object]
    $rawInput = Get-LiveRunPropertyValue -Object $Spec -Name 'input'
    if ($null -ne $rawInput) { foreach ($entry in @($rawInput)) { $inputs.Add([object[]]@($entry | Where-Object { $null -ne $_ })) } }
    $rawFails = Get-LiveRunPropertyValue -Object $Spec -Name 'watchFails'
    $watchFails = $(if ($null -ne $rawFails) { @(@($rawFails) | Where-Object { $null -ne $_ } | ForEach-Object { [int]$_ }) } else { @() })
    $rawStopFails = Get-LiveRunPropertyValue -Object $Spec -Name 'stopFails'
    $stopFails = $(if ($null -ne $rawStopFails) { @(@($rawStopFails) | Where-Object { $null -ne $_ } | ForEach-Object { [int]$_ }) } else { @() })
    $lock = $null
    $lockSpec = Get-LiveRunPropertyValue -Object $Spec -Name 'lock'
    if ($null -ne $lockSpec) {
        $lock = @{ Path = [string](Get-LiveRunPropertyValue -Object $lockSpec -Name 'path'); Log = [string](Get-LiveRunPropertyValue -Object $lockSpec -Name 'log')
            Refuse = [bool](Get-LiveRunPropertyValue -Object $lockSpec -Name 'refuse'); Throws = [bool](Get-LiveRunPropertyValue -Object $lockSpec -Name 'throws')
            Real = [bool](Get-LiveRunPropertyValue -Object $lockSpec -Name 'real') }
    }
    $l5 = @{ Trx = @(); CaseLines = @(); Throws = '' }
    $l5Spec = Get-LiveRunPropertyValue -Object $Spec -Name 'l5'
    if ($null -ne $l5Spec) {
        $rawTrx = Get-LiveRunPropertyValue -Object $l5Spec -Name 'trx'
        if ($null -ne $rawTrx) { $l5.Trx = @(@($rawTrx) | Where-Object { $null -ne $_ } | ForEach-Object { [string]$_ }) }
        $rawCases = Get-LiveRunPropertyValue -Object $l5Spec -Name 'caseLines'
        if ($null -ne $rawCases) { $l5.CaseLines = @(@($rawCases) | Where-Object { $null -ne $_ } | ForEach-Object { [string]$_ }) }
        $l5.Throws = [string](Get-LiveRunPropertyValue -Object $l5Spec -Name 'throws')
    }
    $gateName = 'Local\MediaStation.Gate.LiveRunTest.' + [Guid]::NewGuid().ToString('N')
    $gateWait = 0.05
    $gateSpec = Get-LiveRunPropertyValue -Object $Spec -Name 'gateMutex'
    if ($null -ne $gateSpec) {
        $givenName = Get-LiveRunPropertyValue -Object $gateSpec -Name 'name'
        if ($null -ne $givenName) { $gateName = [string]$givenName }
        $givenWait = Get-LiveRunPropertyValue -Object $gateSpec -Name 'waitMinutes'
        if ($null -ne $givenWait) { $gateWait = [double]$givenWait }
    }
    $afterWaitFacts = Get-LiveRunPropertyValue -Object $Spec -Name 'afterWait'
    $afterBuildFacts = Get-LiveRunPropertyValue -Object $Spec -Name 'afterBuild'
    $script:LiveRunFakeSeam = @{ Decisions = $decisions; Input = $inputs; WatchFails = $watchFails; StopFails = $stopFails; Started = -1; Current = -1; Lock = $lock; L5 = $l5; L5Calls = (New-Object System.Collections.Generic.List[string]); AfterWait = $afterWaitFacts; AfterBuild = $afterBuildFacts; Contexts = (New-Object System.Collections.Generic.List[object]) }

    $facts = {
        param($Context)
        $state = $script:LiveRunFakeSeam
        # Ticket 6.16: each context of a decision is kept, so that a case can see what the pipeline asked (the phase, the start of the interval, whether it was after a wait).
        [void]$state.Contexts.Add($Context)
        $given = $null
        if ($Context.Index -lt $state.Decisions.Count) { $given = $state.Decisions[$Context.Index] }
        # Ticket 6.16: the decision after a wait for the gate mutex has its own facts (none is idle), whatever the index of the invocation.
        if ($Context.AfterWait) { $given = $state.AfterWait }
        # Ticket 6.17: the decision after the build of the worktree of the run has its own facts as well (none is idle).
        elseif ($Context.After -ceq 'build') { $given = $state.AfterBuild }
        if (Test-FakeHasKey $given 'throw') { throw [string](Get-LiveRunPropertyValue -Object $given -Name 'throw') }
        $slots = New-Object System.Collections.Generic.List[object]
        foreach ($slot in 1..4) { $slots.Add([object[]]@(-1)) }
        $idle = [ordered]@{ InputIdleS = 4000; InputReadAt = [DateTimeOffset]::UtcNow; NotificationState = 5; XInput = $slots; DisplayRequired = $false; Processes = [string[]]@('explorer'); StreamSession = $null; LockState = 'free' }
        $afterEnd = 60
        if (Test-FakeHasKey $given 'inputReadAfterEndS') { $afterEnd = Get-LiveRunPropertyValue -Object $given -Name 'inputReadAfterEndS' }
        if ($Context.Phase -ceq 'between-items') {
            $ended = ConvertTo-LiveRunInstant -Value $Context.PreviousEndedAt
            $idle['InputReadAt'] = $(if ($null -ne $afterEnd -and $null -ne $ended) { [DateTimeOffset]::new($ended).AddSeconds([double]$afterEnd) } else { $null })
        }
        # Ticket 6.16 (review): `inputReadNow` reads the input at the time of the decision, not at a time after the end of the invocation before, so that a case with a real clock can put the input inside a wait.
        if ((Test-FakeHasKey $given 'inputReadNow') -and (Get-LiveRunPropertyValue -Object $given -Name 'inputReadNow')) { $idle['InputReadAt'] = [DateTimeOffset]::UtcNow }
        foreach ($name in @(Get-FakeKeys $given)) {
            if (@('throw', 'inputReadAfterEndS', 'inputReadNow') -contains $name) { continue }
            $value = Get-LiveRunPropertyValue -Object $given -Name $name
            if ($name -ceq 'XInput' -and $null -ne $value) {
                $list = New-Object System.Collections.Generic.List[object]
                foreach ($slot in @($value)) { $list.Add([object[]]@($slot)) }
                $value = $list
            }
            elseif ($name -ceq 'Processes' -and $null -ne $value) { $value = [string[]]@($value) }
            $idle[$name] = $value
        }
        return $idle
    }
    $watch = @{
        Start = {
            param([string]$Key)
            $state = $script:LiveRunFakeSeam
            $state.Started++
            if ($state.WatchFails -contains $state.Started) { throw 'the fake hook cannot start' }
            $state.Current = $state.Started
        }
        Stop = {
            param([string]$Key)
            $state = $script:LiveRunFakeSeam
            if ($state.StopFails -contains $state.Current) { $state.Current = -1; throw 'the fake hook cannot be read' }
            $events = New-Object System.Collections.Generic.List[object]
            if ($state.Current -ge 0 -and $state.Current -lt $state.Input.Count) {
                foreach ($raw in @($state.Input[$state.Current])) { $events.Add((ConvertTo-LiveRunInputEvent -Kind ([string](Get-LiveRunPropertyValue -Object $raw -Name 'kind')) -Flags (Get-LiveRunPropertyValue -Object $raw -Name 'flags'))) }
            }
            $state.Current = -1
            return $events.ToArray()
        }
    }
    $lockSeam = $null
    if ($null -ne $lock -and $lock.Real) {
        # The real seam on a path the test gives (a temp folder): the record, the variable and the release are those of the run (ticket 6.12).
        $realSeam = New-LiveRunLockSeam -Path $lock.Path
        $lockSeam = @{ Acquire = $realSeam.Acquire; Release = $realSeam.Release }
    }
    elseif ($null -ne $lock) {
        $lockSeam = @{
            Acquire = {
                $held = $script:LiveRunFakeSeam.Lock
                if ($held.Throws) { throw 'the fake lock cannot be taken' }
                if ($held.Refuse) { Add-FakeLockLog -Path $held.Log -Text 'acquire-refused'; return $false }
                try { $stream = [System.IO.File]::Open($held.Path, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None); $stream.Dispose() }
                catch { Add-FakeLockLog -Path $held.Log -Text 'acquire-refused'; return $false }
                Add-FakeLockLog -Path $held.Log -Text 'acquire'
                return $true
            }
            Release = {
                $held = $script:LiveRunFakeSeam.Lock
                Remove-Item -LiteralPath $held.Path -Force -ErrorAction SilentlyContinue
                Add-FakeLockLog -Path $held.Log -Text 'release'
            }
        }
    }
    # The seam of the L5 calls (ticket 6.15): no process starts. A call of the `dotnet` source writes the fake TRX texts of `l5.trx` to its folder (Write-FakeTrxFile: <folder>\Fake<n>.Tests\net10.0_x64\fake-<n>.trx, the layout per-module of the MTP runner, ticket 6.24) and returns no line; a call of the
    # `cases` source returns the lines of `l5.caseLines`; `l5.throws` makes both throw with that text. Each call adds its Kind to `L5Calls`.
    $l5Invoker = {
        param($Invocation, [string]$OutDir)
        $state = $script:LiveRunFakeSeam
        [void]$state.L5Calls.Add([string]$Invocation.Kind)
        if ($state.L5.Throws.Length -gt 0) { throw $state.L5.Throws }
        if ($Invocation.L5Kind -ceq 'dotnet') {
            $number = 0
            foreach ($text in $state.L5.Trx) { $number++; Write-FakeTrxFile -Folder $OutDir -Number $number -Text $text }
            return @()
        }
        return @($state.L5.CaseLines)
    }
    return @{ IdleFacts = $facts; IdleConfig = $config; InputWatch = $watch; Lock = $lockSeam; L5Invoker = $l5Invoker; GateMutexName = $gateName; GateMutexWaitMinutes = $gateWait }
}

function Read-LiveRunFakeSeams {
    # Test only: the seams of -IdleFakePath (the JSON of New-LiveRunFakeSeams); an empty path is the default seams (everything idle, no input event, no lock).
    param([string]$Path = '')
    if ($Path.Length -eq 0) { return (New-LiveRunFakeSeams) }
    return (New-LiveRunFakeSeams -Spec ([System.IO.File]::ReadAllText($Path) | ConvertFrom-Json))
}

function New-LiveRunFakeStepRunner {
    # Test only (ticket 6.17): the seam of the steps of the build (-StepRunner of Invoke-LiveRunPrepare) on a fake spec, so that no `npm` and no `dotnet publish` runs. -Spec: step name -> { exit; lines; exe; timedOut }
    # (a step with no entry exits 0 with no line; `timedOut` makes the step pass its time limit with no waiting); `exe` on `dotnet-publish` makes MediaStation.exe in the publish folder of the worktree of the step. -Log is a file: the name of each step that is called
    # is added to it, so a case can see which steps ran. The state is in $script:LiveRunFakeBuild; the block is a literal of this script, so it sees its functions.
    param($Spec = $null, [string]$Log = '')
    $script:LiveRunFakeBuild = @{ Spec = $Spec; Log = $Log }
    return {
        param($Step)
        $state = $script:LiveRunFakeBuild
        if ($state.Log.Length -gt 0) { Add-FakeLockLog -Path $state.Log -Text ([string]$Step.Name) }
        $entry = Get-LiveRunPropertyValue -Object $state.Spec -Name ([string]$Step.Name)
        $exit = 0
        $lines = @()
        $makeExe = $false
        $timedOut = $false
        if ($null -ne $entry) {
            $given = Get-LiveRunPropertyValue -Object $entry -Name 'exit'
            if ($null -ne $given) { $exit = [int]$given }
            $timedOut = [bool](Get-LiveRunPropertyValue -Object $entry -Name 'timedOut')
            $text = Get-LiveRunPropertyValue -Object $entry -Name 'lines'
            if ($null -ne $text) { $lines = @(@($text) | ForEach-Object { [string]$_ }) }
            $makeExe = [bool](Get-LiveRunPropertyValue -Object $entry -Name 'exe')
        }
        if ($makeExe) {
            $exe = Get-LiveRunExePath -Tree ([string]$Step.WorkingDirectory)
            [void][System.IO.Directory]::CreateDirectory((Split-Path -Parent $exe))
            [System.IO.File]::WriteAllText($exe, 'fake')
        }
        return [pscustomobject]@{ ExitCode = $exit; Lines = $lines; TimedOut = $timedOut; Error = '' }
    }
}

# --- -SelfTest ---

function Add-LiveRunCase {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    # The one place that prints a CASE line. In capture mode (a group of a rule that Invoke-BreakRuleCases runs in this process) the case is only kept: no line, no count, no entry in the ledger.
    if ($null -ne $script:BreakRuleCapture) { $script:BreakRuleCapture.Add([pscustomobject]@{ Name = $Name; Ok = $Ok; Detail = $Detail }); return }
    $script:caseCount++
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $script:caseLedger }
    else { $script:caseFailed++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $script:caseLedger }
}

function New-FakeItem {
    param([string]$Id, [string]$Status = 'live-only', $Run = $null, [bool]$NeedsPerson = $false, $Excluded = $null)
    $item = [ordered]@{ id = $Id; status = $Status }
    if ($null -ne $Run) { $item['run'] = $Run }
    if ($NeedsPerson) { $item['needsPerson'] = $true }
    if ($null -ne $Excluded) { $item['excluded'] = $Excluded }
    return [pscustomobject]$item
}

function Get-FakeResults {
    # The plan and the results of fake items for lines given in memory: -Lines is a hashtable, run text -> lines.
    param([object[]]$Items, [hashtable]$Lines = @{}, [object[]]$Extra = @())
    $plan = Get-LiveRunPlan -Items $Items -ExtraArguments $Extra
    $output = New-Object 'System.Collections.Specialized.OrderedDictionary'
    foreach ($key in $Lines.Keys) { $output[$key] = @($Lines[$key]) }
    $byId = @{}
    foreach ($result in @(Get-LiveRunItemResults -Items $Items -Plan $plan -Output $output)) { $byId[$result.Id] = $result }
    return [pscustomobject]@{ Plan = $plan; ById = $byId }
}

function Test-FakeResult {
    # $true when the item has the result (and the reason, when -Reason is given; '' means no reason).
    param($Fake, [string]$Id, [string]$Result, [string]$Reason = '')
    if (-not $Fake.ById.ContainsKey($Id)) { return $false }
    $found = $Fake.ById[$Id]
    return ($found.Result -ceq $Result -and $found.Reason -ceq $Reason)
}

function Format-FakeResults {
    param($Fake)
    return (@($Fake.ById.Keys | Sort-Object | ForEach-Object { $r = $Fake.ById[$_]; "$_=$($r.Result) $($r.Reason)".TrimEnd() }) -join '; ')
}

function Invoke-LiveRunChild {
    # This script as a child of the same edition. Returns Code and Lines (stdout and stderr).
    param([string[]]$Arguments)
    $saved = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $lines = @(& (Get-Process -Id $PID).Path -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $PSCommandPath @Arguments 2>&1 | ForEach-Object { ([string]$_).TrimEnd("`r") })
        return [pscustomobject]@{ Code = $LASTEXITCODE; Lines = $lines }
    }
    finally { $ErrorActionPreference = $saved }
}

function Read-FakeCount {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return @() }
    return @(Get-Content -LiteralPath $Path)
}

function Invoke-RuleCases {
    # The rules of plan.ps1 on lines in memory: no process starts. -BreakRule leaves these cases and only these.
    $a = 'tools/check-fake-a.ps1'
    $b = 'tools/check-fake-b.ps1'
    $c = 'tools/check-fake-c.ps1'
    $d = 'tools/check-fake-d.ps1'

    # The parser of a `run`: one command, a script path and constants.
    $good = @{
        'tools/check-a.ps1' = @()
        'tools/check-netflix-dpad.ps1 -EpisodePrompts -IntroEpisodeId 1' = @('-EpisodePrompts', '-IntroEpisodeId', '1')
        '  tools/check-osk-netflix.ps1 -Target foreground -ForegroundApp moonlight ' = @('-Target', 'foreground', '-ForegroundApp', 'moonlight')
        'tools/check-release-package.ps1 -Version 0.0.0-test.1' = @('-Version', '0.0.0-test.1')
        'tools/check-a.ps1 -Flag:$true' = $null
    }
    $parseWrong = New-Object System.Collections.Generic.List[string]
    foreach ($text in $good.Keys) {
        $parsed = ConvertTo-LiveRunInvocation -Run $text
        if ($null -eq $good[$text]) { if ($parsed.Ok) { $parseWrong.Add("accepted: $text") } }
        elseif (-not $parsed.Ok -or ($parsed.Tokens -join '|') -cne ($good[$text] -join '|') -or $parsed.Key -cne $text.Trim()) { $parseWrong.Add("not split: $text [$($parsed.Problem)]") }
    }
    Add-LiveRunCase 'run-parser-splits-script-and-arguments' ($parseWrong.Count -eq 0) ($parseWrong -join "`n")
    $badTexts = @('$x', 'tools/check-a.ps1; tools/check-b.ps1', 'tools/check-a.ps1 | Out-Null', 'tools/check-a.ps1 $env:X', 'tools/check-a.ps1 -X (Get-Date)', 'Invoke-Expression ''tools/check-a.ps1''',
        '& tools/check-a.ps1', 'tools/check-a.ps1 > out.txt', '../tools/check-a.ps1', 'tools/sub/check-a.ps1', 'tools/check-a.ps1 -List a,b', 'tools/check-a.ps1 "two words"', '', '   ', 'tools/check-a.ps1 -X "unterminated',
        'dotnet test MediaStation.slnx')
    $badAccepted = @($badTexts | Where-Object { (ConvertTo-LiveRunInvocation -Run $_).Ok })
    Add-LiveRunCase 'run-parser-refuses-what-is-not-a-plain-call' ($badAccepted.Count -eq 0) ("accepted: " + ($badAccepted -join ' | '))

    # Plan.
    $items = @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run $a), (New-FakeItem 'check-fake-a#3' -Run "  $a  "))
    $plan = Get-LiveRunPlan -Items $items
    Add-LiveRunCase 'plan-one-invocation-for-three-items' ($plan.Count -eq 1 -and $plan.Run -eq 1 -and $plan.Invocations[0].ItemIds.Count -eq 3 -and $plan.Invocations[0].Key -ceq $a) "count $($plan.Count), items $(if ($plan.Count -gt 0) { $plan.Invocations[0].ItemIds.Count })"
    $planOther = Get-LiveRunPlan -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run "$a -X"), (New-FakeItem 'check-fake-a#3' -Run "$a -x"))
    Add-LiveRunCase 'plan-another-text-is-another-invocation' ($planOther.Count -eq 3) "count $($planOther.Count), expected 3"
    $planOrder = Get-LiveRunPlan -Items @((New-FakeItem 'x#1' -Run $a), (New-FakeItem 'x#2' -Run $b), (New-FakeItem 'x#3' -Run $a), (New-FakeItem 'x#4' -Run $c), (New-FakeItem 'x#5' -Run @($c, $d)))
    Add-LiveRunCase 'plan-order-of-the-map' (($planOrder.Invocations.Key -join ',') -ceq "$a,$b,$c,$d") "order [$($planOrder.Invocations.Key -join ',')]"
    $planUnsorted = Get-LiveRunPlan -Items @((New-FakeItem 'x#1' -Run $d), (New-FakeItem 'x#2' -Run @($b, $a)))
    Add-LiveRunCase 'plan-order-is-first-appearance-not-sorted' (($planUnsorted.Invocations.Key -join ',') -ceq "$d,$b,$a") "order [$($planUnsorted.Invocations.Key -join ',')]"
    $planCovered = Get-LiveRunPlan -Items @((New-FakeItem 'x#1' -Status 'covered' -Run $a), (New-FakeItem 'x#2' -Run $b))
    Add-LiveRunCase 'plan-covered-only-run-is-not-in-the-plan' ($planCovered.Count -eq 1 -and $planCovered.Invocations[0].Key -ceq $b) "keys [$($planCovered.Invocations.Key -join ',')]"
    $planGap = Get-LiveRunPlan -Items @((New-FakeItem 'x#1' -Status 'gap' -Run $a), (New-FakeItem 'x#2' -Status 'covered' -Run $b))
    Add-LiveRunCase 'plan-gap-item-puts-an-invocation-in-the-plan' ($planGap.Count -eq 1 -and $planGap.Invocations[0].Key -ceq $a) "keys [$($planGap.Invocations.Key -join ',')]"
    $planDesktop = Get-LiveRunPlan -Items @((New-FakeItem 'desktop:Some.Test' -Run 'dotnet test x'), (New-FakeItem 'x#1' -Run $a))
    Add-LiveRunCase 'plan-desktop-items-make-an-l5-call-not-a-check' ($planDesktop.Count -eq 2 -and $planDesktop.Run -eq 2 -and $planDesktop.L5 -eq 1 -and $planDesktop.Invocations[0].Kind -ceq 'l5-dotnet' -and $planDesktop.Invocations[0].ItemIds[0] -ceq 'desktop:Some.Test' -and $planDesktop.Invocations[1].Kind -ceq 'check' -and $planDesktop.Invocations[1].Key -ceq $a) "count $($planDesktop.Count), run $($planDesktop.Run), l5 $($planDesktop.L5), kinds [$(($planDesktop.Invocations | ForEach-Object { $_.Kind }) -join ',')]"

    # needsPerson.
    $personItems = @((New-FakeItem 'check-fake-b#1' -Run $b -NeedsPerson $true), (New-FakeItem 'check-fake-b#2' -Run $b -NeedsPerson $true))
    $personFake = Get-FakeResults -Items $personItems
    Add-LiveRunCase 'needs-person-only-invocation-does-not-run' ($personFake.Plan.Count -eq 1 -and $personFake.Plan.Run -eq 0 -and $personFake.Plan.Skip -eq 1 -and $personFake.Plan.Invocations[0].SkipReason -ceq 'needs-person' -and (Test-FakeResult $personFake 'check-fake-b#1' 'not-applicable' 'needs-person') -and (Test-FakeResult $personFake 'check-fake-b#2' 'not-applicable' 'needs-person')) (Format-FakeResults $personFake)
    $mixed = Get-FakeResults -Items @((New-FakeItem 'check-fake-b#p' -Run $b -NeedsPerson $true), (New-FakeItem 'check-fake-b#1' -Run $b)) -Lines @{ $b = @('STEP p PASS', 'STEP 1 PASS') }
    Add-LiveRunCase 'needs-person-in-a-running-invocation' ($mixed.Plan.Run -eq 1 -and (Test-FakeResult $mixed 'check-fake-b#p' 'not-applicable' 'needs-person') -and (Test-FakeResult $mixed 'check-fake-b#1' 'pass')) (Format-FakeResults $mixed)

    # Extra arguments.
    $preflight = 'tools/check-netflix-preflight.ps1'
    $row = @([pscustomobject]@{ script = $preflight; add = @('-NonInteractive') })
    $extraPlan = Get-LiveRunPlan -Items @((New-FakeItem 'check-netflix-preflight#1' -Run $preflight), (New-FakeItem 'check-fake-a#1' -Run $a)) -ExtraArguments $row
    Add-LiveRunCase 'extra-arguments-are-added-and-the-key-stays' ($extraPlan.Invocations[0].Key -ceq $preflight -and ($extraPlan.Invocations[0].Arguments -join ' ') -ceq '-NonInteractive' -and $extraPlan.Invocations[1].Arguments.Count -eq 0) "arguments [$($extraPlan.Invocations[0].Arguments -join ' ')], other [$($extraPlan.Invocations[1].Arguments -join ' ')]"
    $twicePlan = Get-LiveRunPlan -Items @((New-FakeItem 'check-netflix-preflight#1' -Run "$preflight -NonInteractive"), (New-FakeItem 'check-netflix-preflight#2' -Run "$preflight -nonInteractive:1")) -ExtraArguments $row
    Add-LiveRunCase 'extra-argument-already-present-is-not-added-twice' (($twicePlan.Invocations[0].Arguments -join ' ') -ceq '-NonInteractive' -and ($twicePlan.Invocations[1].Arguments -join ' ') -ceq '-nonInteractive:1') "arguments [$($twicePlan.Invocations[0].Arguments -join ' ')], second [$($twicePlan.Invocations[1].Arguments -join ' ')]"
    $realRows = Read-LiveRunConfig -Path $script:ConfigPath
    $realPlan = Get-LiveRunPlan -Items @((New-FakeItem 'check-netflix-preflight#1' -Run $preflight)) -ExtraArguments $realRows
    Add-LiveRunCase 'extra-arguments-real-config-row-for-preflight' ($realPlan.Invocations[0].Arguments -ccontains '-NonInteractive') "arguments [$($realPlan.Invocations[0].Arguments -join ' ')]"
    $emptyAddPlan = Get-LiveRunPlan -Items @((New-FakeItem 'check-netflix-preflight#1' -Run $preflight)) -ExtraArguments @([pscustomobject]@{ script = $preflight; add = @($null, '', '-NonInteractive') }, [pscustomobject]@{ script = $preflight })
    Add-LiveRunCase 'extra-argument-empty-add-is-skipped' (($emptyAddPlan.Invocations[0].Arguments -join '|') -ceq '-NonInteractive') "arguments [$($emptyAddPlan.Invocations[0].Arguments -join '|')]"
    $realItems = @(Read-LiveRunMap -Path $script:MapPath)
    $realMapPlan = Get-LiveRunPlan -Items $realItems -ExtraArguments $realRows
    $inRealPlan = @{}
    foreach ($invocation in $realMapPlan.Invocations) { foreach ($id in $invocation.ItemIds) { $inRealPlan[$id] = $true } }
    $notPlanned = @($realItems | Where-Object { ([string]$_.id).StartsWith('desktop:', [StringComparison]::Ordinal) -eq $false -and ([string]$_.status -ceq 'live-only' -or [string]$_.status -ceq 'gap') -and -not $inRealPlan.ContainsKey([string]$_.id) })
    $desktopNotPlanned = @($realItems | Where-Object { ([string]$_.id).StartsWith('desktop:', [StringComparison]::Ordinal) -and -not $inRealPlan.ContainsKey([string]$_.id) })
    $noScript = @($realMapPlan.Invocations | Where-Object { $_.Script.Length -eq 0 -and $_.SkipReason -cne 'bad-run' })
    $noScript = @($noScript | Where-Object { $_.Kind -ceq 'check' })
    Add-LiveRunCase 'plan-real-map-has-no-bad-run-and-every-live-item-is-planned' ($realMapPlan.Count -gt 0 -and $realMapPlan.Bad -eq 0 -and $notPlanned.Count -eq 0 -and $desktopNotPlanned.Count -eq 0 -and $noScript.Count -eq 0) "invocations $($realMapPlan.Count), bad $($realMapPlan.Bad), live-only or gap items not in the plan [$(($notPlanned | ForEach-Object { $_.id }) -join ',')], desktop items not in an L5 call [$(($desktopNotPlanned | ForEach-Object { $_.id }) -join ',')]"
    $noRowPlan = Get-LiveRunPlan -Items @((New-FakeItem 'check-netflix-preflight#1' -Run $preflight)) -ExtraArguments @()
    Add-LiveRunCase 'extra-arguments-none-without-a-row' ($noRowPlan.Invocations[0].Arguments.Count -eq 0) "arguments [$($noRowPlan.Invocations[0].Arguments -join ' ')]"

    # Lines of one invocation.
    $lineItems = @((New-FakeItem 'check-fake-a#3' -Run $a), (New-FakeItem 'check-fake-a#4' -Run $a), (New-FakeItem 'check-fake-a#5' -Run $a), (New-FakeItem 'check-fake-a#6' -Run $a), (New-FakeItem 'check-fake-a#7' -Run $a), (New-FakeItem 'check-fake-a#9' -Run $a))
    $lineFake = Get-FakeResults -Items $lineItems -Lines @{ $a = @('noise', 'STEP 3 PASS', 'STEP 4 FAIL', 'STEP 5 NOT-APPLICABLE no-content', 'STEP 6 COULD-NOT-RUN foreground-refused', 'STEP 7 COULD-NOT-RUN no-build', 'STEP 9 NOT-APPLICABLE no-hardware:moonlight') }
    Add-LiveRunCase 'line-pass-and-fail-have-no-reason' ((Test-FakeResult $lineFake 'check-fake-a#3' 'pass') -and (Test-FakeResult $lineFake 'check-fake-a#4' 'fail')) (Format-FakeResults $lineFake)
    Add-LiveRunCase 'line-reasons-of-the-module' ((Test-FakeResult $lineFake 'check-fake-a#5' 'not-applicable' 'no-content') -and (Test-FakeResult $lineFake 'check-fake-a#6' 'could-not-run' 'foreground-refused') -and (Test-FakeResult $lineFake 'check-fake-a#7' 'could-not-run' 'no-build') -and (Test-FakeResult $lineFake 'check-fake-a#9' 'not-applicable' 'no-hardware:moonlight')) (Format-FakeResults $lineFake)
    Add-LiveRunCase 'line-map-status-does-not-change' ((@($lineFake.ById.Values | Where-Object { $_.MapStatus -cne 'live-only' }).Count -eq 0)) (Format-FakeResults $lineFake)
    Add-LiveRunCase 'line-evidence-names-the-invocation-and-the-line' ($lineFake.ById['check-fake-a#4'].Evidence -ceq "${a}: STEP 4 FAIL") "evidence [$($lineFake.ById['check-fake-a#4'].Evidence)]"
    $none = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-gone#1' -Run 'tools/check-fake-gone.ps1')) -Lines @{ $a = @('STEP 2 PASS', 'step 1 PASS') }
    Add-LiveRunCase 'no-step-line' ((Test-FakeResult $none 'check-fake-a#1' 'could-not-run' 'no-step-line') -and (Test-FakeResult $none 'check-fake-gone#1' 'could-not-run' 'no-step-line')) (Format-FakeResults $none)
    # Ticket backlog-39 (REQ-03, AD-22 "Limit wywolania"): a call that the time limit stopped leaves the note of Invoke-LiveRunProcess among its lines; a step with no STEP line stays `could-not-run no-step-line` and the evidence names the limit.
    # A call that ended before the limit has no such note and no such text. The text of the note has one home, Format-LiveRunCallLimitNote (plan.ps1). With -BreakRule call-limit-evidence the evidence has no name of the limit.
    Add-IdleCase 'no-step-line-names-the-call-limit' {
        $p = New-Object System.Collections.Generic.List[string]
        $note = 'live-run: the call passed its time limit of 30 min; its process tree was stopped'
        $made = Format-LiveRunCallLimitNote -Minutes 30
        if ($made -cne $note) { $p.Add("the note of the limit is [$made], expected [$note]") }
        # The reader takes the text of the writer: a change of one of the two alone turns this red.
        $read = Get-LiveRunCallLimitText -Lines @($made)
        if ($read -cne ' (the call passed its time limit of 30 min)') { $p.Add("the reader gives [$read] for the note of the writer") }
        $limited = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run $a), (New-FakeItem 'check-fake-a#3' -Status 'covered')) -Lines @{ $a = @('STEP 1 PASS', $note) }
        foreach ($id in @('check-fake-a#2', 'check-fake-a#3')) {
            if (-not (Test-FakeResult $limited $id 'could-not-run' 'no-step-line')) { $p.Add("item $id is [$(Format-FakeResults $limited)], expected could-not-run no-step-line") }
            elseif ($limited.ById[$id].Evidence -cnotlike '*time limit of 30 min*') { $p.Add("evidence of $id is [$($limited.ById[$id].Evidence)], expected the name of the call limit and 30 min") }
        }
        if (-not (Test-FakeResult $limited 'check-fake-a#1' 'pass')) { $p.Add("item check-fake-a#1 is [$(Format-FakeResults $limited)], expected pass") }
        $early = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#2' -Run $a), (New-FakeItem 'check-fake-a#3' -Status 'covered')) -Lines @{ $a = @('STEP 1 PASS') }
        foreach ($id in @('check-fake-a#2', 'check-fake-a#3')) {
            if (-not (Test-FakeResult $early $id 'could-not-run' 'no-step-line')) { $p.Add("item $id without a note is [$(Format-FakeResults $early)], expected could-not-run no-step-line") }
            elseif ($early.ById[$id].Evidence -clike '*time limit*') { $p.Add("evidence of $id has the text of the limit without a note: [$($early.ById[$id].Evidence)]") }
        }
        $p.ToArray()
    }
    # `prepare-failed` is a reason of the script (a failed preparation of the tree), never a reason of a STEP line of the module (AD-22): a check that prints it has a bad line.
    Add-IdleCase 'prepare-failed-is-not-a-step-line-reason' {
        $p = New-Object System.Collections.Generic.List[string]
        $line = 'STEP 1 COULD-NOT-RUN prepare-failed'
        if (@(Get-StepLineProblems -Lines @($line) -Steps @('1')).Count -eq 0) { $p.Add('the module accepts a STEP line with the reason prepare-failed') }
        $fake = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a)) -Lines @{ $a = @($line) }
        if (-not (Test-FakeResult $fake 'check-fake-a#1' 'fail' 'bad-step-line')) { $p.Add("item check-fake-a#1 is [$(Format-FakeResults $fake)], expected fail bad-step-line") }
        $p.ToArray()
    }
    $noReason = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#8' -Run $a), (New-FakeItem 'check-fake-a#10' -Run $a)) -Lines @{ $a = @('STEP 8 NOT-APPLICABLE', 'STEP 10 COULD-NOT-RUN') }
    Add-LiveRunCase 'no-reason' ((Test-FakeResult $noReason 'check-fake-a#8' 'fail' 'no-reason') -and (Test-FakeResult $noReason 'check-fake-a#10' 'fail' 'no-reason')) (Format-FakeResults $noReason)
    $badLines = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run $a), (New-FakeItem 'check-fake-a#3' -Run $a), (New-FakeItem 'check-fake-a#4' -Run $a), (New-FakeItem 'check-fake-a#5' -Run $a), (New-FakeItem 'check-fake-a#6' -Run $a)) -Lines @{ $a = @(
            'STEP 1 NOT-APPLICABLE dark-room', 'STEP 2 COULD-NOT-RUN no-content', 'STEP 3 PASS needs-person', 'STEP 4 PASS', 'STEP 4 PASS', 'STEP 5 FAIL extra field', 'STEP 6 pass') }
    Add-LiveRunCase 'bad-step-line' ((Test-FakeResult $badLines 'check-fake-a#1' 'fail' 'bad-step-line') -and (Test-FakeResult $badLines 'check-fake-a#2' 'fail' 'bad-step-line') -and (Test-FakeResult $badLines 'check-fake-a#3' 'fail' 'bad-step-line') -and (Test-FakeResult $badLines 'check-fake-a#4' 'fail' 'bad-step-line') -and (Test-FakeResult $badLines 'check-fake-a#5' 'fail' 'bad-step-line') -and (Test-FakeResult $badLines 'check-fake-a#6' 'fail' 'bad-step-line')) (Format-FakeResults $badLines)
    $badRun = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run 'tools/check-fake-a.ps1 $x'), (New-FakeItem 'check-fake-a#2' -Run 'tools/check-fake-a.ps1 $x'), (New-FakeItem 'check-fake-a#3' -Run 'tools/check-fake-a.ps1; tools/check-fake-b.ps1'), (New-FakeItem 'check-fake-a#4' -Run $a)) -Lines @{ $a = @('STEP 4 PASS') }
    Add-LiveRunCase 'bad-run' ($badRun.Plan.Bad -eq 2 -and $badRun.Plan.Run -eq 1 -and (Test-FakeResult $badRun 'check-fake-a#1' 'fail' 'bad-run') -and (Test-FakeResult $badRun 'check-fake-a#2' 'fail' 'bad-run') -and (Test-FakeResult $badRun 'check-fake-a#3' 'fail' 'bad-run') -and (Test-FakeResult $badRun 'check-fake-a#4' 'pass')) ((Format-FakeResults $badRun) + " bad $($badRun.Plan.Bad) run $($badRun.Plan.Run)")

    # Two run texts that differ only in case are two invocations all the way to the result (ordinal keys).
    $caseItems = @((New-FakeItem 'check-fake-a#1' -Run "$a -X"), (New-FakeItem 'check-fake-a#2' -Run "$a -x"))
    $casePlan = Get-LiveRunPlan -Items $caseItems
    $caseOutput = New-Object 'System.Collections.Specialized.OrderedDictionary'
    $caseOutput["$a -X"] = @('STEP 1 PASS', 'STEP 2 FAIL')
    $caseOutput["$a -x"] = @('STEP 1 FAIL', 'STEP 2 PASS')
    $caseResults = @(Get-LiveRunItemResults -Items $caseItems -Plan $casePlan -Output $caseOutput)
    Add-LiveRunCase 'item-results-keep-the-case-of-the-run-text' ($casePlan.Count -eq 2 -and $caseResults.Count -eq 2 -and $caseResults[0].Result -ceq 'pass' -and $caseResults[1].Result -ceq 'pass') "results [$(($caseResults | ForEach-Object { $_.Id + '=' + $_.Result }) -join ', ')]"

    # Lines outside the `run` of an item and lists.
    $outside = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run "$a -Other")) -Lines @{ $a = @('STEP 1 PASS', 'STEP 2 FAIL'); "$a -Other" = @('STEP 1 FAIL', 'STEP 2 PASS') }
    Add-LiveRunCase 'lines-of-another-invocation-are-skipped' ((Test-FakeResult $outside 'check-fake-a#1' 'pass') -and (Test-FakeResult $outside 'check-fake-a#2' 'pass')) (Format-FakeResults $outside)
    $listItems = @((New-FakeItem 'check-fake-a#1' -Run @($a, $b)), (New-FakeItem 'check-fake-b#1' -Run $b))
    $worst = Get-FakeResults -Items $listItems -Lines @{ $a = @('STEP 1 PASS'); $b = @('STEP 1 COULD-NOT-RUN busy') }
    Add-LiveRunCase 'worst-of-list' ((Test-FakeResult $worst 'check-fake-a#1' 'could-not-run' 'busy') -and $worst.ById['check-fake-a#1'].Evidence -ceq "${b}: STEP 1 COULD-NOT-RUN busy") ((Format-FakeResults $worst) + " evidence [$($worst.ById['check-fake-a#1'].Evidence)]")
    $order = @(
        @(@('STEP 1 PASS', 'STEP 1 NOT-APPLICABLE no-content', 'STEP 1 COULD-NOT-RUN busy', 'STEP 1 FAIL'), 'fail'),
        @(@('STEP 1 PASS', 'STEP 1 NOT-APPLICABLE no-content', 'STEP 1 COULD-NOT-RUN busy'), 'could-not-run'),
        @(@('STEP 1 PASS', 'STEP 1 NOT-APPLICABLE no-content'), 'not-applicable'),
        @(@('STEP 1 PASS', 'STEP 1 PASS'), 'pass'))
    $orderWrong = New-Object System.Collections.Generic.List[string]
    foreach ($case in $order) {
        $runs = New-Object System.Collections.Generic.List[string]
        $lines = @{}
        for ($i = 0; $i -lt $case[0].Count; $i++) { $text = "tools/check-fake-l$i.ps1"; $runs.Add($text); $lines[$text] = @($case[0][$i]) }
        $fake = Get-FakeResults -Items @((New-FakeItem 'check-fake-l#1' -Run $runs.ToArray())) -Lines $lines
        if ($fake.ById['check-fake-l#1'].Result -cne $case[1]) { $orderWrong.Add("$($case[1]) expected, got $($fake.ById['check-fake-l#1'].Result)") }
    }
    Add-LiveRunCase 'worst-of-list-order-of-results' ($orderWrong.Count -eq 0) ($orderWrong -join '; ')
    $tie = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run @($a, $b))) -Lines @{ $a = @('STEP 1 COULD-NOT-RUN limit'); $b = @('STEP 1 COULD-NOT-RUN busy') }
    Add-LiveRunCase 'worst-of-list-tie-keeps-the-first-reason' (Test-FakeResult $tie 'check-fake-a#1' 'could-not-run' 'limit') (Format-FakeResults $tie)

    # not-selected.
    $notSelected = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#3' -Run $a)) -Lines @{ $a = @('STEP 3 NOT-APPLICABLE not-selected') }
    Add-LiveRunCase 'not-selected-in-run' (Test-FakeResult $notSelected 'check-fake-a#3' 'fail' 'not-selected') (Format-FakeResults $notSelected)
    $notOutside = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#3' -Run $a), (New-FakeItem 'check-fake-a#4' -Run "$a -Other")) -Lines @{ $a = @('STEP 3 PASS'); "$a -Other" = @('STEP 3 NOT-APPLICABLE not-selected', 'STEP 4 PASS') }
    Add-LiveRunCase 'not-selected-outside-the-run-of-the-item' ((Test-FakeResult $notOutside 'check-fake-a#3' 'pass') -and (Test-FakeResult $notOutside 'check-fake-a#4' 'pass')) (Format-FakeResults $notOutside)
    $dpad = 'tools/check-netflix-dpad.ps1'
    $dpadWith = "$dpad -EpisodePrompts -IntroEpisodeId 1"
    $dpadWithout = Get-FakeResults -Items @((New-FakeItem 'check-netflix-dpad#15' -Run $dpad), (New-FakeItem 'check-netflix-dpad#3' -Run $dpad)) -Lines @{ $dpad = @('STEP 15 NOT-APPLICABLE not-selected', 'STEP 3 PASS') }
    Add-LiveRunCase 'dpad-step-15-without-episode-prompts' ((Test-FakeResult $dpadWithout 'check-netflix-dpad#15' 'fail' 'not-selected') -and (Test-FakeResult $dpadWithout 'check-netflix-dpad#3' 'pass')) (Format-FakeResults $dpadWithout)
    $dpadFake = Get-FakeResults -Items @((New-FakeItem 'check-netflix-dpad#15' -Run $dpadWith), (New-FakeItem 'check-netflix-dpad#3' -Run $dpad)) -Lines @{ $dpadWith = @('STEP 15 PASS'); $dpad = @('STEP 15 NOT-APPLICABLE not-selected', 'STEP 3 PASS') }
    Add-LiveRunCase 'dpad-step-15-with-episode-prompts' ((Test-FakeResult $dpadFake 'check-netflix-dpad#15' 'pass') -and (Test-FakeResult $dpadFake 'check-netflix-dpad#3' 'pass')) (Format-FakeResults $dpadFake)

    # covered.
    $coveredWithRun = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Status 'covered' -Run $a)) -Lines @{ $a = @('STEP 1 PASS', 'STEP 2 NOT-APPLICABLE not-selected') }
    Add-LiveRunCase 'covered-with-run-is-judged-like-live-only' ((Test-FakeResult $coveredWithRun 'check-fake-a#2' 'fail' 'not-selected') -and $coveredWithRun.ById['check-fake-a#2'].MapStatus -ceq 'covered') (Format-FakeResults $coveredWithRun)
    $coveredNoRun = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#1b' -Run "$a -Other"), (New-FakeItem 'check-fake-a#2' -Status 'covered'), (New-FakeItem 'check-fake-a#3' -Status 'covered'), (New-FakeItem 'check-fake-a#4' -Status 'covered'), (New-FakeItem 'check-fake-a#5' -Status 'covered')) -Lines @{
        $a = @('STEP 2 PASS', 'STEP 3 NOT-APPLICABLE not-selected', 'STEP 4 PASS'); "$a -Other" = @('STEP 2 PASS', 'STEP 3 PASS', 'STEP 4 FAIL') }
    Add-LiveRunCase 'covered-without-run-takes-the-worst-line-of-the-check' ((Test-FakeResult $coveredNoRun 'check-fake-a#2' 'pass') -and (Test-FakeResult $coveredNoRun 'check-fake-a#3' 'pass') -and (Test-FakeResult $coveredNoRun 'check-fake-a#4' 'fail') -and (Test-FakeResult $coveredNoRun 'check-fake-a#5' 'could-not-run' 'no-step-line')) (Format-FakeResults $coveredNoRun)
    $coveredOnlyNotSelected = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#3' -Status 'covered')) -Lines @{ $a = @('STEP 3 NOT-APPLICABLE not-selected') }
    Add-LiveRunCase 'covered-without-run-only-not-selected-is-no-step-line' (Test-FakeResult $coveredOnlyNotSelected 'check-fake-a#3' 'could-not-run' 'no-step-line') (Format-FakeResults $coveredOnlyNotSelected)
    $coveredOutside = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-zz#all' -Status 'covered'), (New-FakeItem 'check-fake-zz#2' -Status 'covered' -Run 'tools/check-fake-zz.ps1')) -Lines @{ $a = @('STEP 1 PASS') }
    Add-LiveRunCase 'covered-outside-the-plan-has-no-result' (-not $coveredOutside.ById.ContainsKey('check-fake-zz#all') -and -not $coveredOutside.ById.ContainsKey('check-fake-zz#2') -and $coveredOutside.ById.Count -eq 1) (Format-FakeResults $coveredOutside)
    $desktop = Get-FakeResults -Items @((New-FakeItem 'desktop:Some.Test' -Run 'dotnet test x'), (New-FakeItem 'check-fake-a#1' -Run $a)) -Lines @{ $a = @('STEP 1 PASS') }
    Add-LiveRunCase 'item-results-leave-desktop-items-to-l5' ($desktop.ById.Count -eq 1 -and $desktop.ById.ContainsKey('check-fake-a#1')) (Format-FakeResults $desktop)

    # The `excluded` field of the map (ticket 6.7, AD-22): a known red step. The item has the run $a and `excluded` DW-94; the lines are those of the invocation.
    $excl = 'DW-94'
    $exFail = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -Excluded $excl)) -Lines @{ $a = @('STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-fail-is-excluded' ((Test-FakeResult $exFail 'check-fake-a#5' 'excluded' $excl) -and $exFail.ById['check-fake-a#5'].Evidence -ceq "${a}: STEP 5 FAIL (excluded DW-94)" -and $exFail.ById['check-fake-a#5'].MapStatus -ceq 'live-only') ((Format-FakeResults $exFail) + " evidence [$($exFail.ById['check-fake-a#5'].Evidence)]")
    $exMissing = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a)) -Lines @{ $a = @('STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-missing-fail-is-fail' (Test-FakeResult $exMissing 'check-fake-a#5' 'fail') (Format-FakeResults $exMissing)
    $exPass = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -Excluded $excl)) -Lines @{ $a = @('STEP 5 PASS') }
    Add-LiveRunCase 'excluded-pass-stays-pass' (Test-FakeResult $exPass 'check-fake-a#5' 'pass') (Format-FakeResults $exPass)
    $exOther = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -Excluded $excl), (New-FakeItem 'check-fake-a#6' -Run $a -Excluded $excl), (New-FakeItem 'check-fake-a#7' -Run $a -Excluded $excl)) -Lines @{ $a = @('STEP 5 COULD-NOT-RUN busy', 'STEP 6 NOT-APPLICABLE needs-person') }
    Add-LiveRunCase 'excluded-other-results-stay' ((Test-FakeResult $exOther 'check-fake-a#5' 'could-not-run' 'busy') -and (Test-FakeResult $exOther 'check-fake-a#6' 'not-applicable' 'needs-person') -and (Test-FakeResult $exOther 'check-fake-a#7' 'could-not-run' 'no-step-line')) (Format-FakeResults $exOther)
    $exErrors = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -Excluded $excl), (New-FakeItem 'check-fake-a#6' -Run $a -Excluded $excl), (New-FakeItem 'check-fake-a#7' -Run $a -Excluded $excl), (New-FakeItem 'check-fake-a#8' -Run 'tools/check-fake-a.ps1 $x' -Excluded $excl)) -Lines @{ $a = @('STEP 5 NOT-APPLICABLE', 'STEP 6 NOT-APPLICABLE not-selected', 'STEP 7 FAIL', 'STEP 7 FAIL') }
    Add-LiveRunCase 'excluded-check-errors-stay-fail' ((Test-FakeResult $exErrors 'check-fake-a#5' 'fail' 'no-reason') -and (Test-FakeResult $exErrors 'check-fake-a#6' 'fail' 'not-selected') -and (Test-FakeResult $exErrors 'check-fake-a#7' 'fail' 'bad-step-line') -and (Test-FakeResult $exErrors 'check-fake-a#8' 'fail' 'bad-run')) (Format-FakeResults $exErrors)
    $exCovered = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#5' -Status 'covered' -Run $a -Excluded $excl)) -Lines @{ $a = @('STEP 1 PASS', 'STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-on-covered-is-not-applied' ((Test-FakeResult $exCovered 'check-fake-a#5' 'fail') -and $exCovered.ById['check-fake-a#5'].MapStatus -ceq 'covered') (Format-FakeResults $exCovered)
    $exBad = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -Excluded '94'), (New-FakeItem 'check-fake-a#6' -Run $a -Excluded ''), (New-FakeItem 'check-fake-a#7' -Run $a -Excluded 'dw-94')) -Lines @{ $a = @('STEP 5 FAIL', 'STEP 6 FAIL', 'STEP 7 FAIL') }
    Add-LiveRunCase 'excluded-bad-dw-is-not-applied' ((Test-FakeResult $exBad 'check-fake-a#5' 'fail') -and (Test-FakeResult $exBad 'check-fake-a#6' 'fail') -and (Test-FakeResult $exBad 'check-fake-a#7' 'fail')) (Format-FakeResults $exBad)
    $exPerson = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run $a -NeedsPerson $true -Excluded $excl), (New-FakeItem 'check-fake-a#6' -Run $a)) -Lines @{ $a = @('STEP 5 FAIL', 'STEP 6 PASS') }
    Add-LiveRunCase 'excluded-with-needs-person' (Test-FakeResult $exPerson 'check-fake-a#5' 'not-applicable' 'needs-person') (Format-FakeResults $exPerson)
    $exListWrong = New-Object System.Collections.Generic.List[string]
    foreach ($listCase in @(
            @(@('STEP 5 FAIL'), @('STEP 5 PASS'), 'excluded', $excl),
            @(@('STEP 5 FAIL'), @('STEP 5 COULD-NOT-RUN busy'), 'could-not-run', 'busy'),
            @(@('STEP 5 FAIL'), @('STEP 5 NOT-APPLICABLE'), 'fail', 'no-reason'),
            @(@('STEP 5 PASS'), @('STEP 5 NOT-APPLICABLE no-content'), 'not-applicable', 'no-content'))) {
        $fake = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run @($a, $b) -Excluded $excl)) -Lines @{ $a = $listCase[0]; $b = $listCase[1] }
        if (-not (Test-FakeResult $fake 'check-fake-a#5' $listCase[2] $listCase[3])) { $exListWrong.Add("[$($listCase[0] -join ',')] + [$($listCase[1] -join ',')] expected $($listCase[2]) $($listCase[3]): $(Format-FakeResults $fake)") }
    }
    Add-LiveRunCase 'excluded-list-worst' ($exListWrong.Count -eq 0) ($exListWrong -join '; ')
    # The `excluded` of an invocation that did not fail the step, and the rank: excluded is worse than not-applicable and better than could-not-run.
    $exRank = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Run @($a, $b) -Excluded $excl)) -Lines @{ $a = @('STEP 5 NOT-APPLICABLE no-content'); $b = @('STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-rank-above-not-applicable' (Test-FakeResult $exRank 'check-fake-a#5' 'excluded' $excl) (Format-FakeResults $exRank)
    $exGap = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#5' -Status 'gap' -Run $a -Excluded $excl)) -Lines @{ $a = @('STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-on-gap-is-applied' ((Test-FakeResult $exGap 'check-fake-a#5' 'excluded' $excl) -and $exGap.ById['check-fake-a#5'].MapStatus -ceq 'gap') (Format-FakeResults $exGap)
    # An item with no `run` takes the lines of its check as they are: the field is not applied there (a live-only item with no run is an error of the map that the map test reports).
    $exNoRun = Get-FakeResults -Items @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#5' -Excluded $excl)) -Lines @{ $a = @('STEP 1 PASS', 'STEP 5 FAIL') }
    Add-LiveRunCase 'excluded-without-run-is-not-applied' (Test-FakeResult $exNoRun 'check-fake-a#5' 'fail') (Format-FakeResults $exNoRun)

    # The report (ticket 6.8, AD-22): the verdict, the exit code, report.json, the run id, the retention, the guard of -TestPipeline and the last line. All in memory.
    $rowOf = { param([string]$Id, [string]$Result, [string]$Reason = '') return [pscustomobject]@{ Id = $Id; MapStatus = 'live-only'; Result = $Result; Reason = $Reason; Evidence = "${a}: STEP $Id $Result" } }
    $verdictText = { param([object[]]$Rows) $v = Get-LiveRunVerdict -Results $Rows; return "$v/$(Get-LiveRunExitCode -Verdict $v)" }
    $greenText = & $verdictText @((& $rowOf 'a#1' 'pass'), (& $rowOf 'a#2' 'pass'))
    Add-LiveRunCase 'verdict-all-pass-is-green' ($greenText -ceq 'green/0') "got $greenText, expected green/0"
    $redText = & $verdictText @((& $rowOf 'a#1' 'pass'), (& $rowOf 'a#2' 'fail'))
    Add-LiveRunCase 'verdict-one-fail-is-red' ($redText -ceq 'red/1') "got $redText, expected red/1"
    $cnrText = & $verdictText @((& $rowOf 'a#1' 'pass'), (& $rowOf 'a#2' 'could-not-run' 'busy'))
    Add-LiveRunCase 'verdict-one-could-not-run' ($cnrText -ceq 'could-not-run/2') "got $cnrText, expected could-not-run/2"
    $naText = & $verdictText @((& $rowOf 'a#1' 'not-applicable' 'no-content'), (& $rowOf 'a#2' 'excluded' 'DW-94'))
    $naOnlyText = & $verdictText @((& $rowOf 'a#1' 'excluded' 'DW-94'))
    Add-LiveRunCase 'verdict-not-applicable-and-excluded-are-green' ($naText -ceq 'green/0' -and $naOnlyText -ceq 'green/0') "got $naText and $naOnlyText, expected green/0"
    $bothText = & $verdictText @((& $rowOf 'a#1' 'fail'), (& $rowOf 'a#2' 'could-not-run' 'busy'))
    $bothReverseText = & $verdictText @((& $rowOf 'a#2' 'could-not-run' 'busy'), (& $rowOf 'a#1' 'fail'))
    Add-LiveRunCase 'verdict-fail-beats-could-not-run' ($bothText -ceq 'red/1' -and $bothReverseText -ceq 'red/1') "got $bothText and $bothReverseText, expected red/1"
    $noneText = & $verdictText @()
    Add-LiveRunCase 'verdict-no-items-is-green' ($noneText -ceq 'green/0') "got $noneText, expected green/0"
    $unknownText = & $verdictText @((& $rowOf 'a#1' 'pass'), (& $rowOf 'a#2' 'maybe'))
    $emptyResultText = & $verdictText @((& $rowOf 'a#1' ''))
    $nullRowText = & $verdictText @((& $rowOf 'a#1' 'pass'), $null)
    Add-LiveRunCase 'verdict-unknown-result-is-could-not-run' ($unknownText -ceq 'could-not-run/2' -and $emptyResultText -ceq 'could-not-run/2' -and $nullRowText -ceq 'could-not-run/2') "got $unknownText, $emptyResultText and $nullRowText (a null row), expected could-not-run/2"
    $scriptWrong = New-Object System.Collections.Generic.List[string]
    foreach ($scriptCase in @(
            @('no-reason', 'tools/check-fake-a.ps1', @('STEP 8 NOT-APPLICABLE'), 'check-fake-a#8'),
            @('bad-step-line', 'tools/check-fake-a.ps1', @('STEP 4 PASS', 'STEP 4 PASS'), 'check-fake-a#4'),
            @('bad-run', 'tools/check-fake-a.ps1 $x', @('STEP 4 PASS'), 'check-fake-a#4'),
            @('not-selected', 'tools/check-fake-a.ps1', @('STEP 3 NOT-APPLICABLE not-selected'), 'check-fake-a#3'))) {
        $scriptFake = Get-FakeResults -Items @((New-FakeItem $scriptCase[3] -Run $scriptCase[1])) -Lines @{ $scriptCase[1] = $scriptCase[2] }
        $scriptText = & $verdictText @($scriptFake.ById.Values)
        if (-not (Test-FakeResult $scriptFake $scriptCase[3] 'fail' $scriptCase[0]) -or $scriptText -cne 'red/1') { $scriptWrong.Add("$($scriptCase[0]): $(Format-FakeResults $scriptFake) -> $scriptText") }
    }
    Add-LiveRunCase 'verdict-script-fail-reasons-are-red' ($scriptWrong.Count -eq 0) ($scriptWrong -join '; ')
    $codeWrong = New-Object System.Collections.Generic.List[string]
    foreach ($pair in @(@('green', 0), @('red', 1), @('could-not-run', 2))) { if ((Get-LiveRunExitCode -Verdict $pair[0]) -ne $pair[1]) { $codeWrong.Add("$($pair[0]) is not $($pair[1])") } }
    $unknownThrew = $false
    try { [void](Get-LiveRunExitCode -Verdict 'blue') } catch { $unknownThrew = $true }
    Add-LiveRunCase 'exit-code-of-each-verdict' ($codeWrong.Count -eq 0 -and $unknownThrew) (($codeWrong -join '; ') + $(if (-not $unknownThrew) { ' an unknown verdict did not throw' }))

    $machine = [pscustomobject]@{ computerName = 'ALDER'; board = 'B760 Pro RS/D4'; model = 'B760 Pro RS/D4' }
    $reportRows = @((& $rowOf 'check-fake-a#1' 'pass'), (& $rowOf 'check-fake-a#2' 'fail'), (& $rowOf 'check-fake-a#3' 'excluded' 'DW-1'))
    $reportOf = { param([object[]]$Rows, [string]$Trigger = 'probe', [string]$Scope = '') return (New-LiveRunReport -RunId '20261213T101500Z-3fa9c1' -Trigger $Trigger -Scope $Scope -Machine $machine -Sha $null -StartedAt '2026-12-13T10:15:00.000Z' -EndedAt '2026-12-13T10:15:04.120Z' -Verdict 'red' -Results $Rows) }
    $reportJson = (& $reportOf $reportRows) | ConvertTo-Json -Depth 8
    $reportParsed = $reportJson | ConvertFrom-Json
    $topNames = @($reportParsed.PSObject.Properties.Name) -join ','
    $itemNames = @($reportParsed.items[0].PSObject.Properties.Name) -join ','
    $reportWrong = New-Object System.Collections.Generic.List[string]
    if ($topNames -cne 'schemaVersion,runId,trigger,scope,machine,sha,startedAt,endedAt,verdict,items') { $reportWrong.Add("fields [$topNames]") }
    if ($itemNames -cne 'id,mapStatus,result,reason,evidence') { $reportWrong.Add("item fields [$itemNames]") }
    if ($reportParsed.schemaVersion -ne 1 -or $reportParsed.runId -cne '20261213T101500Z-3fa9c1' -or $reportParsed.trigger -cne 'probe' -or $reportParsed.verdict -cne 'red') { $reportWrong.Add('a plain field is wrong') }
    if ($null -ne $reportParsed.scope -or $null -ne $reportParsed.sha) { $reportWrong.Add('scope or sha is not null') }
    if (@($reportParsed.machine.PSObject.Properties.Name) -join ',' -cne 'computerName,board,model' -or $reportParsed.machine.computerName -cne 'ALDER') { $reportWrong.Add('machine is wrong') }
    if ($reportJson -cnotmatch '"startedAt":\s*"2026-12-13T10:15:00\.000Z"' -or $reportJson -cnotmatch '"endedAt":\s*"2026-12-13T10:15:04\.120Z"') { $reportWrong.Add('the times are not in the UTC text format') }
    if ($reportParsed.items.Count -ne 3 -or $null -ne $reportParsed.items[0].reason -or $null -ne $reportParsed.items[1].reason -or $reportParsed.items[2].reason -cne 'DW-1' -or $reportParsed.items[1].result -cne 'fail') { $reportWrong.Add('the items or their reasons are wrong') }
    elseif ($reportParsed.items[1].mapStatus -cne 'live-only' -or $reportParsed.items[1].evidence -cne "${a}: STEP check-fake-a#2 fail" -or $reportParsed.items[2].evidence -cne "${a}: STEP check-fake-a#3 excluded") { $reportWrong.Add('mapStatus or evidence of an item is lost') }
    $epicReport = (& $reportOf @((& $rowOf 'check-fake-a#1' 'pass')) 'epic' 'epic-fake') | ConvertTo-Json -Depth 8 | ConvertFrom-Json
    if ($epicReport.scope -cne 'epic-fake' -or $epicReport.items -isnot [System.Array] -or $epicReport.items.Count -ne 1) { $reportWrong.Add('one item is not an array or the scope is lost') }
    $emptyReport = (& $reportOf @()) | ConvertTo-Json -Depth 8 | ConvertFrom-Json
    if ($emptyReport.items -isnot [System.Array] -or $emptyReport.items.Count -ne 0) { $reportWrong.Add('no item is not an empty array') }
    Add-LiveRunCase 'report-has-all-ad22-fields' ($reportWrong.Count -eq 0) ($reportWrong -join '; ')

    $pairWrong = New-Object System.Collections.Generic.List[string]
    foreach ($good in @(@('epic', 'epic-fake'), @('epic', 'epic-a-b1'), @('backlog', 'backlog'), @('probe', ''), @('measure', ''), @('probe', $null))) {
        if (-not (Test-LiveRunTriggerScope -Trigger $good[0] -Scope $good[1])) { $pairWrong.Add("refused: $($good[0]) + $($good[1])") }
    }
    foreach ($bad in @(@('epic', ''), @('epic', 'backlog'), @('epic', 'epic-'), @('epic', 'Epic-x'), @('epic', 'epic--x'), @('epic', 'epic-x_y'), @('backlog', ''), @('backlog', 'epic-x'), @('probe', 'backlog'),
            @('measure', 'epic-x'), @('bogus', ''), @('', ''), @('EPIC', 'epic-x'))) {
        if (Test-LiveRunTriggerScope -Trigger $bad[0] -Scope $bad[1]) { $pairWrong.Add("accepted: $($bad[0]) + $($bad[1])") }
    }
    Add-LiveRunCase 'report-trigger-and-scope-pairs' ($pairWrong.Count -eq 0) ($pairWrong -join '; ')

    $clock = [datetime]::new(2026, 12, 13, 10, 15, 0, [System.DateTimeKind]::Utc)
    $ids = @(1..20 | ForEach-Object { New-LiveRunId -Now $clock })
    $idUnspecified = New-LiveRunId -Now ([datetime]::new(2026, 12, 13, 10, 15, 0))
    $idLocal = New-LiveRunId -Now ([datetime]::new(2026, 12, 13, 12, 15, 0, [System.DateTimeKind]::Utc).ToLocalTime())
    Add-LiveRunCase 'run-id-format' (@($ids | Where-Object { $_ -cnotmatch '^20261213T101500Z-[0-9a-f]{6}\z' }).Count -eq 0 -and @($ids | Select-Object -Unique).Count -gt 1 -and $idUnspecified -cmatch '^20261213T101500Z-[0-9a-f]{6}\z' -and $idLocal -cmatch '^20261213T121500Z-[0-9a-f]{6}\z') "ids [$($ids -join ',')], unspecified [$idUnspecified], local [$idLocal]"

    $nameAt = { param([datetime]$Time, [string]$Suffix = 'a1b2c3') return ($Time.ToString("yyyyMMdd'T'HHmmss'Z'", [System.Globalization.CultureInfo]::InvariantCulture) + '-' + $Suffix) }
    $older91 = & $nameAt $clock.AddDays(-91)
    $younger89 = & $nameAt $clock.AddDays(-89)
    $exact90 = & $nameAt $clock.AddDays(-90)
    $over90 = & $nameAt $clock.AddDays(-90).AddSeconds(-1)
    $today = & $nameAt $clock
    $names = @($older91, $younger89, $exact90, $over90, $today, 'tree', '20261345T101500Z-a1b2c3', '20250101T101500Z-A1B2C3', '20250101T101500Z-a1b2c', '20250101T101500Z', 'old-run', '')
    $expired = @(Get-LiveRunExpiredRuns -Names $names -Now $clock -Days 90)
    Add-LiveRunCase 'retention-selects-older-than-90-days' (($expired -join ',') -ceq "$older91,$over90") "expired [$($expired -join ',')], expected [$older91,$over90]"

    $fakeRepo = 'C:\fake\repo'
    $fakeLocal = 'C:\fake\Local'
    $guardWrong = New-Object System.Collections.Generic.List[string]
    foreach ($refuse in @(
            @('C:\fake\repo', 'C:\tmp\reports'), @('c:\FAKE\Repo\', 'C:\tmp\reports'), @('C:\fake\repo\\', 'C:\tmp\reports'), @('C:/fake/repo', 'C:\tmp\reports'), @('', 'C:\tmp\reports'),
            @('C:\tmp\root', ''), @('C:\tmp\root', '   '),
            @('C:\tmp\root', 'C:\fake\Local\MediaStation'), @('C:\tmp\root', 'c:\fake\local\mediastation\'), @('C:\tmp\root', 'C:\fake\Local\MediaStation\live-runs'), @('C:\tmp\root', 'C:\fake\Local\MediaStation\x\y'))) {
        if ((Get-LiveRunTestPipelineRefusal -Root $refuse[0] -ReportRoot $refuse[1] -RepoRoot $fakeRepo -LocalAppData $fakeLocal).Length -eq 0) { $guardWrong.Add("allowed: root [$($refuse[0])] report [$($refuse[1])]") }
    }
    if ((Get-LiveRunTestPipelineRefusal -Root 'C:\tmp\root' -ReportRoot 'C:\tmp\reports' -RepoRoot $fakeRepo -LocalAppData '').Length -eq 0) { $guardWrong.Add('allowed with no LOCALAPPDATA') }
    foreach ($allow in @(@('C:\tmp\root', 'C:\tmp\reports'), @('C:\fake\repo2', 'C:\tmp\reports'), @('C:\fake', 'C:\fake\Local\Temp\r'), @('C:\tmp\root', 'C:\fake\Local\MediaStationX'), @('C:\tmp\root', 'C:\fake\MediaStation\live-runs'))) {
        $reason = Get-LiveRunTestPipelineRefusal -Root $allow[0] -ReportRoot $allow[1] -RepoRoot $fakeRepo -LocalAppData $fakeLocal
        if ($reason.Length -gt 0) { $guardWrong.Add("refused: root [$($allow[0])] report [$($allow[1])]: $reason") }
    }
    Add-LiveRunCase 'test-pipeline-guard' ($guardWrong.Count -eq 0) ($guardWrong -join '; ')

    $lineWrong = New-Object System.Collections.Generic.List[string]
    if ((Format-LiveRunLine -Verdict 'green' -Path 'C:\r\x\report.json') -cne 'LIVE-RUN green C:\r\x\report.json') { $lineWrong.Add('green line') }
    if ((Format-LiveRunLine -Verdict 'red' -Path 'C:\r\x\report.json') -cne 'LIVE-RUN red C:\r\x\report.json') { $lineWrong.Add('red line') }
    if ((Format-LiveRunLine -Verdict 'could-not-run' -Path '') -cne 'LIVE-RUN could-not-run none') { $lineWrong.Add('line with no report') }
    $lineThrew = $false
    try { [void](Format-LiveRunLine -Verdict 'blue' -Path 'x') } catch { $lineThrew = $true }
    if (-not $lineThrew) { $lineWrong.Add('an unknown verdict did not throw') }
    Add-LiveRunCase 'live-run-line-format' ($lineWrong.Count -eq 0) ($lineWrong -join '; ')
}

function New-PipelineMap {
    # A fake map in the temp folder with the given items. Returns its path.
    param([string]$Temp, [string]$Name, [object[]]$Items)
    $path = Join-Path $Temp "$Name-map.json"
    [System.IO.File]::WriteAllText($path, ([ordered]@{ schemaVersion = 1; items = @($Items) } | ConvertTo-Json -Depth 8))
    return $path
}

function Invoke-PipelineChild {
    # -TestPipeline as a child on a fake map, with its own report folder in the temp folder (-ReportRoot overrides it). Returns Child, ReportRoot, Reports (the run folders it made).
    # -ExtraArguments (ticket 6.16): more arguments of the child, such as -MutexName and -MutexWaitMinutes.
    param([string]$Temp, [string]$Name, [object[]]$Items, [string]$Trigger = 'epic', [string]$Scope = 'epic-fake', [string]$ReportRoot = '', $IdleSpec = $null, [string[]]$ExtraArguments = @())
    if ($ReportRoot -eq '') { $ReportRoot = Join-Path $Temp "reports-$Name" }
    $config = Join-Path $Temp 'pipeline-config.json'
    [System.IO.File]::WriteAllText($config, '{ "schemaVersion": 1, "extraArguments": [] }')
    $map = New-PipelineMap -Temp $Temp -Name $Name -Items $Items
    $arguments = New-Object System.Collections.Generic.List[string]
    foreach ($argument in @('-TestPipeline', '-MapPath', $map, '-ConfigPath', $config, '-Root', $Temp, '-ReportRoot', $ReportRoot)) { $arguments.Add($argument) }
    # -IdleSpec: the fake facts, input events and lock of the child (New-LiveRunFakeSeams); with none the child uses the default fake seams (everything idle).
    if ($null -ne $IdleSpec) {
        $idleFile = Join-Path $Temp "$Name-idle.json"
        [System.IO.File]::WriteAllText($idleFile, ($IdleSpec | ConvertTo-Json -Depth 8))
        $arguments.Add('-IdleFakePath'); $arguments.Add($idleFile)
    }
    # An empty argument is dropped by a native call in Windows PowerShell 5.1, so an empty trigger or scope is not passed at all.
    if ($Trigger -ne '') { $arguments.Add('-Trigger'); $arguments.Add($Trigger) }
    if ($Scope -ne '') { $arguments.Add('-Scope'); $arguments.Add($Scope) }
    foreach ($argument in $ExtraArguments) { $arguments.Add($argument) }
    $child = Invoke-LiveRunChild -Arguments $arguments.ToArray()
    return [pscustomobject]@{ Child = $child; ReportRoot = $ReportRoot }
}

function Get-PipelineProblems {
    # What is wrong with the run of a child (an empty list when all is well): the exit code, the last line, report.json (read like a Lead reads it) and run.jsonl.
    # -Reasons: id -> the expected `reason` of an item (an item not in it has no reason check, except that `pass` has none).
    # -StoppedIds (ticket 6.11): the items that the run stopped; their evidence says that the invocation did not run or saw real input, instead of holding a STEP line. -InvocationEvents: the number of
    # `invocation` events that run.jsonl must have (-1: at least one when there is an item, as for a run that never stops).
    # -L5Ids (ticket 6.15): the items `desktop:` of the report; their evidence is a TRX or CASE line, not a STEP line, and the invocation events of their calls (`kind` `l5-...`) have a `command`, not STEP lines.
    # -NullStatusIds: the rows that no item of the map names (`no-map-item`), whose `mapStatus` is null.
    param($Run, [string]$Verdict, [hashtable]$Results, [hashtable]$Reasons = @{}, [string[]]$StoppedIds = @(), [int]$InvocationEvents = -1, [string[]]$L5Ids = @(), [string[]]$NullStatusIds = @())
    $problems = New-Object System.Collections.Generic.List[string]
    $expectedCode = Get-LiveRunExitCode -Verdict $Verdict
    $lines = @($Run.Child.Lines)
    if ($Run.Child.Code -ne $expectedCode) { $problems.Add("exit code $($Run.Child.Code), expected $expectedCode") }
    if (@($lines | Where-Object { $_ -cmatch '^LIVE-RUN ' }).Count -ne 1) { $problems.Add("lines that start with LIVE-RUN: $(@($lines | Where-Object { $_ -cmatch '^LIVE-RUN ' }).Count), expected 1") }
    $last = if ($lines.Count -gt 0) { [string]$lines[-1] } else { '' }
    $match = [regex]::Match($last, '^LIVE-RUN (green|red|could-not-run) (.+)$')
    if (-not $match.Success) { $problems.Add("the last line is [$last]"); return $problems.ToArray() }
    if ($match.Groups[1].Value -cne $Verdict) { $problems.Add("the last line says $($match.Groups[1].Value), expected $Verdict") }
    $reportPath = $match.Groups[2].Value
    if (-not (Test-Path -LiteralPath $reportPath -PathType Leaf)) { $problems.Add("report.json does not exist: $reportPath"); return $problems.ToArray() }
    $runDir = Split-Path -Parent $reportPath
    $reportRootFull = [System.IO.Path]::GetFullPath($Run.ReportRoot).TrimEnd('\')
    if ((Split-Path -Leaf $reportPath) -cne 'report.json' -or (Split-Path -Leaf $runDir) -cnotmatch '^\d{8}T\d{6}Z-[0-9a-f]{6}\z' -or [System.IO.Path]::GetFullPath((Split-Path -Parent $runDir)).TrimEnd('\') -ine $reportRootFull) {
        $problems.Add("the path is not <ReportRoot>\<runId>\report.json: $reportPath")
    }
    $bytes = [System.IO.File]::ReadAllBytes($reportPath)
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) { $problems.Add('report.json has a BOM') }
    if ($bytes -contains 13) { $problems.Add('report.json has a carriage return') }
    $raw = Get-Content -LiteralPath $reportPath -Raw -Encoding UTF8
    $report = $raw | ConvertFrom-Json
    $names = @($report.PSObject.Properties.Name) -join ','
    if ($names -cne 'schemaVersion,runId,trigger,scope,machine,sha,startedAt,endedAt,verdict,items') { $problems.Add("report fields [$names]") }
    if ($report.schemaVersion -ne 1 -or $report.runId -cne (Split-Path -Leaf $runDir) -or $report.trigger -cne 'epic' -or $report.scope -cne 'epic-fake' -or $report.verdict -cne $Verdict) { $problems.Add('a plain field of report.json is wrong') }
    if ($null -ne $report.sha) { $problems.Add("sha is [$($report.sha)], expected null for a root that is not a repository") }
    if ($report.machine.computerName -cne $env:COMPUTERNAME -or (@($report.machine.PSObject.Properties.Name) -join ',') -cne 'computerName,board,model') { $problems.Add("machine is [$($report.machine | ConvertTo-Json -Compress)]") }
    # The RESULT line before the LIVE-RUN line counts the results of the items.
    $countOf = { param([string]$Name) return @($Results.Values | Where-Object { $_ -ceq $Name }).Count }
    $expectedResultLine = 'RESULT pass={0} fail={1} could-not-run={2} not-applicable={3} excluded={4}' -f (& $countOf 'pass'), (& $countOf 'fail'), (& $countOf 'could-not-run'), (& $countOf 'not-applicable'), (& $countOf 'excluded')
    if (@($lines | Where-Object { $_ -ceq $expectedResultLine }).Count -ne 1) { $problems.Add("the RESULT line [$expectedResultLine] is not in the output") }
    # Windows PowerShell 5.1 gives the text of a time; PowerShell 7 gives a DateTime: the raw text of the file is what is checked.
    if ($raw -cnotmatch '"startedAt":\s*"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z"' -or $raw -cnotmatch '"endedAt":\s*"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z"') { $problems.Add('startedAt or endedAt is not in the UTC text format') }
    if ($null -eq $report.PSObject.Properties['startedAt'] -or $null -eq $report.PSObject.Properties['endedAt']) { $problems.Add('startedAt or endedAt is missing') }
    $items = @($report.items)
    if ($items.Count -ne $Results.Count) { $problems.Add("items: $($items.Count), expected $($Results.Count)") }
    foreach ($id in $Results.Keys) {
        $found = @($items | Where-Object { $_.id -ceq $id })
        if ($found.Count -ne 1) { $problems.Add("item $id is not in the report"); continue }
        $names = @($found[0].PSObject.Properties.Name) -join ','
        if ($names -cne 'id,mapStatus,result,reason,evidence') { $problems.Add("item $id fields [$names]") }
        if ($found[0].result -cne $Results[$id]) { $problems.Add("item $id is $($found[0].result), expected $($Results[$id])") }
        if (($Results[$id] -ceq 'pass') -and $null -ne $found[0].reason) { $problems.Add("item $id has a reason with pass") }
        if ($Reasons.ContainsKey($id) -and [string]$found[0].reason -cne $Reasons[$id]) { $problems.Add("item $id has the reason [$($found[0].reason)], expected $($Reasons[$id])") }
        if ($NullStatusIds -contains $id) { if ($null -ne $found[0].mapStatus) { $problems.Add("item $id has the mapStatus [$($found[0].mapStatus)], expected null") } }
        elseif ($found[0].mapStatus -cne 'live-only') { $problems.Add("item $id has the mapStatus [$($found[0].mapStatus)], expected live-only") }
        if ($StoppedIds -contains $id) {
            if ([string]$found[0].evidence -cnotmatch '(not run, the run stopped|real input during the invocation) \(') { $problems.Add("item $id has no stop evidence [$($found[0].evidence)]") }
        }
        elseif ($L5Ids -contains $id) { if ([string]$found[0].evidence -ceq '') { $problems.Add("item $id has no evidence") } }
        elseif ([string]$found[0].evidence -cnotmatch 'STEP ') { $problems.Add("item $id has no STEP line in its evidence [$($found[0].evidence)]") }
    }
    $eventsPath = Join-Path $runDir 'run.jsonl'
    if (-not (Test-Path -LiteralPath $eventsPath -PathType Leaf)) { $problems.Add('run.jsonl does not exist'); return $problems.ToArray() }
    $eventBytes = [System.IO.File]::ReadAllBytes($eventsPath)
    if (($eventBytes.Length -ge 3 -and $eventBytes[0] -eq 0xEF -and $eventBytes[1] -eq 0xBB -and $eventBytes[2] -eq 0xBF) -or $eventBytes -contains 13) { $problems.Add('run.jsonl has a BOM or a carriage return') }
    $eventLines = @([System.IO.File]::ReadAllLines($eventsPath) | Where-Object { $_.Length -gt 0 })
    $events = New-Object System.Collections.Generic.List[object]
    foreach ($eventLine in $eventLines) {
        try { $events.Add(($eventLine | ConvertFrom-Json)) } catch { $problems.Add("a line of run.jsonl is not JSON: $eventLine"); continue }
        if ($eventLine -cnotmatch '"ts":"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z"') { $problems.Add("a line of run.jsonl has no UTC ts: $eventLine") }
    }
    if ($events.Count -lt 3 -or $events[0].event -cne 'start' -or $events[$events.Count - 1].event -cne 'end') { $problems.Add("run.jsonl does not start with start and end with end: [$(($events | ForEach-Object { $_.event }) -join ',')]") }
    elseif ($events[$events.Count - 1].verdict -cne $Verdict -or @($events | Where-Object { $_.event -ceq 'item' }).Count -ne $Results.Count -or @($events | Where-Object { $_.event -ceq 'retention' }).Count -ne 1 -or @($events | Where-Object { $_.event -ceq 'plan' }).Count -ne 1) {
        $problems.Add("run.jsonl events are wrong: [$(($events | ForEach-Object { $_.event }) -join ',')]")
    }
    elseif ([string]$events[$events.Count - 1].report -cne $reportPath) { $problems.Add("the end event has the report [$($events[$events.Count - 1].report)], expected $reportPath") }
    # Each invocation event names its key and script and keeps the lines the check printed (here each fake check prints STEP lines).
    $invocations = @($events | Where-Object { $_.event -ceq 'invocation' })
    if ($InvocationEvents -ge 0) { if ($invocations.Count -ne $InvocationEvents) { $problems.Add("run.jsonl has $($invocations.Count) invocation events, expected $InvocationEvents") } }
    elseif ($Results.Count -gt 0 -and $invocations.Count -lt 1) { $problems.Add('run.jsonl has no invocation event') }
    foreach ($invocation in $invocations) {
        if ($null -ne $invocation.PSObject.Properties['kind'] -and [string]$invocation.kind -clike 'l5-*') {
            if ([string]::IsNullOrEmpty([string]$invocation.key) -or [string]::IsNullOrEmpty([string]$invocation.command) -or $null -eq $invocation.PSObject.Properties['lines']) { $problems.Add("an L5 invocation event has no key, command or lines: $($invocation | ConvertTo-Json -Compress)") }
            continue
        }
        if ([string]::IsNullOrEmpty([string]$invocation.key) -or [string]::IsNullOrEmpty([string]$invocation.script) -or $null -eq $invocation.PSObject.Properties['lines'] -or @(@($invocation.lines) | Where-Object { [string]$_ -cmatch '^STEP ' }).Count -eq 0) {
            $problems.Add("an invocation event has no key, script or STEP lines: $($invocation | ConvertTo-Json -Compress)")
        }
    }
    return $problems.ToArray()
}

function Invoke-ProcessCases {
    # The cases that start fake checks as child processes: a fake map, a fake config and fake checks in a temp folder; each fake check counts its calls.
    param([string]$Temp)
    $toolsDir = Join-Path $Temp 'tools'
    $counter = Join-Path $Temp 'count.txt'
    $fakes = [ordered]@{
        'check-fake-a.ps1' = "param()`r`nAdd-Content -LiteralPath `$env:LIVE_RUN_FAKE_COUNT -Value 'check-fake-a'`r`n'STEP 1 PASS'`r`n'STEP 2 FAIL'`r`n'STEP 3 NOT-APPLICABLE no-content'`r`nexit 0`r`n"
        'check-fake-b.ps1' = "param()`r`nAdd-Content -LiteralPath `$env:LIVE_RUN_FAKE_COUNT -Value 'check-fake-b'`r`n'STEP 1 PASS'`r`nexit 0`r`n"
        'check-fake-noreason.ps1' = "param()`r`nAdd-Content -LiteralPath `$env:LIVE_RUN_FAKE_COUNT -Value 'check-fake-noreason'`r`n'STEP 8 NOT-APPLICABLE'`r`n'STEP 9 COULD-NOT-RUN'`r`nexit 1`r`n"
        'check-fake-busy.ps1' = "param()`r`nAdd-Content -LiteralPath `$env:LIVE_RUN_FAKE_COUNT -Value 'check-fake-busy'`r`n'STEP 1 PASS'`r`n'STEP 2 COULD-NOT-RUN busy'`r`nexit 0`r`n"
        'check-netflix-preflight.ps1' = "param([switch]`$NonInteractive)`r`nAdd-Content -LiteralPath `$env:LIVE_RUN_FAKE_COUNT -Value ('check-netflix-preflight ' + (@(`$PSBoundParameters.Keys | Sort-Object) -join ' ')).Trim()`r`n'STEP 1 PASS'`r`n'STEP 2 FAIL'`r`n'STEP 3 COULD-NOT-RUN busy'`r`n'STEP 4 NOT-APPLICABLE no-content'`r`nif (`$NonInteractive) { 'STEP sound NOT-APPLICABLE needs-person' } else { 'STEP sound PASS' }`r`nexit 1`r`n"
    }
    [void](New-Item -ItemType Directory -Path $toolsDir -Force)
    foreach ($name in $fakes.Keys) { [System.IO.File]::WriteAllText((Join-Path $toolsDir $name), $fakes[$name]) }
    $savedCount = $env:LIVE_RUN_FAKE_COUNT
    $env:LIVE_RUN_FAKE_COUNT = $counter
    try {
        $a = 'tools/check-fake-a.ps1'
        $b = 'tools/check-fake-b.ps1'
        $noReasonRun = 'tools/check-fake-noreason.ps1'
        $preflight = 'tools/check-netflix-preflight.ps1'
        $rows = Read-LiveRunConfig -Path $script:ConfigPath
        $emptyRows = @(Read-LiveRunConfig -Path (Join-Path $Temp 'no-such-config.json'))

        # One run for three items; the exit code of the check is not read.
        $items = @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run $a), (New-FakeItem 'check-fake-a#3' -Run $a))
        $plan = Get-LiveRunPlan -Items $items -ExtraArguments $emptyRows
        $output = Invoke-LiveRunPlan -Plan $plan -Root $Temp
        $count = @(Read-FakeCount -Path $counter)
        $byId = @{}
        foreach ($result in @(Get-LiveRunItemResults -Items $items -Plan $plan -Output $output)) { $byId[$result.Id] = $result }
        Add-LiveRunCase 'run-once-for-three-items' ($count.Count -eq 1 -and $byId['check-fake-a#1'].Result -ceq 'pass' -and $byId['check-fake-a#2'].Result -ceq 'fail' -and $byId['check-fake-a#3'].Reason -ceq 'no-content') "calls [$($count -join ',')], results $(($byId.Keys | Sort-Object | ForEach-Object { $byId[$_].Result }) -join ',')"

        # An invocation of needsPerson items only does not start.
        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $personItems = @((New-FakeItem 'check-fake-b#1' -Run $b -NeedsPerson $true), (New-FakeItem 'check-fake-b#2' -Run $b -NeedsPerson $true))
        $personPlan = Get-LiveRunPlan -Items $personItems
        $personOutput = Invoke-LiveRunPlan -Plan $personPlan -Root $Temp
        $personResults = @(Get-LiveRunItemResults -Items $personItems -Plan $personPlan -Output $personOutput)
        Add-LiveRunCase 'needs-person-only-invocation-does-not-start' (@(Read-FakeCount -Path $counter).Count -eq 0 -and $personResults.Count -eq 2 -and @($personResults | Where-Object { $_.Result -ceq 'not-applicable' -and $_.Reason -ceq 'needs-person' }).Count -eq 2) "calls [$((Read-FakeCount -Path $counter) -join ',')], results $($personResults.Count)"

        # The preflight: -NonInteractive from the config row, the exit code 1 is not read, the sound step is needsPerson.
        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $pfItems = @((New-FakeItem 'check-netflix-preflight#1' -Run $preflight), (New-FakeItem 'check-netflix-preflight#2' -Run $preflight), (New-FakeItem 'check-netflix-preflight#3' -Run $preflight), (New-FakeItem 'check-netflix-preflight#4' -Run $preflight), (New-FakeItem 'check-netflix-preflight#sound' -Run $preflight -NeedsPerson $true))
        $pfPlan = Get-LiveRunPlan -Items $pfItems -ExtraArguments $rows
        $pfOutput = Invoke-LiveRunPlan -Plan $pfPlan -Root $Temp
        $pfCount = @(Read-FakeCount -Path $counter)
        $pf = @{}
        foreach ($result in @(Get-LiveRunItemResults -Items $pfItems -Plan $pfPlan -Output $pfOutput)) { $pf[$result.Id] = $result }
        Add-LiveRunCase 'extra-argument-reaches-the-check' ($pfCount.Count -eq 1 -and $pfCount[0] -ceq 'check-netflix-preflight NonInteractive') "calls [$($pfCount -join ',')]"
        Add-LiveRunCase 'exit-code-of-the-check-is-not-read' ($pf['check-netflix-preflight#1'].Result -ceq 'pass' -and $pf['check-netflix-preflight#2'].Result -ceq 'fail' -and $pf['check-netflix-preflight#3'].Result -ceq 'could-not-run' -and $pf['check-netflix-preflight#3'].Reason -ceq 'busy' -and $pf['check-netflix-preflight#4'].Reason -ceq 'no-content' -and $pf['check-netflix-preflight#sound'].Result -ceq 'not-applicable' -and $pf['check-netflix-preflight#sound'].Reason -ceq 'needs-person') (($pf.Keys | Sort-Object | ForEach-Object { "$_=$($pf[$_].Result) $($pf[$_].Reason)" }) -join '; ')

        # Without a config row the check gets no extra argument.
        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $bare = Get-LiveRunPlan -Items $pfItems -ExtraArguments $emptyRows
        [void](Invoke-LiveRunPlan -Plan $bare -Root $Temp)
        $bareCount = @(Read-FakeCount -Path $counter)
        Add-LiveRunCase 'no-extra-argument-without-a-config-row' ($bareCount.Count -eq 1 -and $bareCount[0] -ceq 'check-netflix-preflight') "calls [$($bareCount -join ',')]"

        # A line with no reason is a fail and the call is not repeated.
        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $nrItems = @((New-FakeItem 'check-fake-noreason#8' -Run $noReasonRun), (New-FakeItem 'check-fake-noreason#9' -Run $noReasonRun))
        $nrPlan = Get-LiveRunPlan -Items $nrItems
        $nrOutput = Invoke-LiveRunPlan -Plan $nrPlan -Root $Temp
        $nrResults = @(Get-LiveRunItemResults -Items $nrItems -Plan $nrPlan -Output $nrOutput)
        Add-LiveRunCase 'no-reason-is-a-fail-and-no-retry' (@(Read-FakeCount -Path $counter).Count -eq 1 -and @($nrResults | Where-Object { $_.Result -ceq 'fail' -and $_.Reason -ceq 'no-reason' }).Count -eq 2) "calls $(@(Read-FakeCount -Path $counter).Count), results [$(($nrResults | ForEach-Object { "$($_.Result) $($_.Reason)" }) -join ', ')]"

        # A map or a config of another schema, or a map with no items, is refused (it is not an empty plan).
        $badMap = Join-Path $Temp 'bad-map.json'
        $badConfig = Join-Path $Temp 'bad-config.json'
        $refused = New-Object System.Collections.Generic.List[string]
        foreach ($case in @(@('{ "schemaVersion": 2, "items": [] }', 'map'), @('{ "schemaVersion": 1 }', 'map'), @('{ "schemaVersion": 2, "extraArguments": [] }', 'config'))) {
            [System.IO.File]::WriteAllText($(if ($case[1] -ceq 'map') { $badMap } else { $badConfig }), $case[0])
            $threw = $false
            try { if ($case[1] -ceq 'map') { [void](Read-LiveRunMap -Path $badMap) } else { [void](Read-LiveRunConfig -Path $badConfig) } } catch { $threw = $true }
            if (-not $threw) { $refused.Add("$($case[1]) $($case[0])") }
        }
        Add-LiveRunCase 'map-and-config-of-another-schema-are-refused' ($refused.Count -eq 0) ("read without an error: " + ($refused -join ' | '))

        # -ShowPlan and no switch run this script as a child on the fake map: nothing starts.
        $mapPath = Join-Path $Temp 'map.json'
        $configPath = Join-Path $Temp 'config.json'
        $mapJson = '{ "schemaVersion": 1, "items": [' +
            '{ "id": "check-fake-a#1", "status": "live-only", "run": "tools/check-fake-a.ps1" },' +
            '{ "id": "check-fake-a#2", "status": "live-only", "run": "tools/check-fake-a.ps1" },' +
            '{ "id": "check-netflix-preflight#1", "status": "live-only", "run": "tools/check-netflix-preflight.ps1" },' +
            '{ "id": "check-fake-b#1", "status": "live-only", "run": "tools/check-fake-b.ps1", "needsPerson": true },' +
            '{ "id": "check-fake-c#1", "status": "live-only", "run": "tools/check-fake-c.ps1 $x" },' +
            '{ "id": "check-fake-a#3", "status": "covered", "tests": [ "selftest:x" ] },' +
            '{ "id": "desktop:Some.Test", "status": "live-only", "run": "dotnet test x" }' +
            '] }'
        [System.IO.File]::WriteAllText($mapPath, $mapJson)
        [System.IO.File]::WriteAllText($configPath, [System.IO.File]::ReadAllText($script:ConfigPath))
        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $show = Invoke-LiveRunChild -Arguments @('-ShowPlan', '-MapPath', $mapPath, '-ConfigPath', $configPath, '-Root', $Temp)
        $expected = @('PLAN L5 dotnet test MediaStation.slnx --filter "Category=Desktop"', 'PLAN RUN tools/check-fake-a.ps1', 'PLAN RUN tools/check-netflix-preflight.ps1 -NonInteractive', 'PLAN SKIP needs-person tools/check-fake-b.ps1', 'PLAN BAD-RUN tools/check-fake-c.ps1 $x', 'PLAN invocations=5 run=3 skip=1 bad=1 l5=1')
        Add-LiveRunCase 'show-plan-on-a-fake-map' ($show.Code -eq 0 -and ($show.Lines -join "`n") -ceq ($expected -join "`n") -and @(Read-FakeCount -Path $counter).Count -eq 0) "exit $($show.Code), lines [$($show.Lines -join ' | ')], calls $(@(Read-FakeCount -Path $counter).Count)"
        $bareRun = Invoke-LiveRunChild -Arguments @('-MapPath', $mapPath, '-ConfigPath', $configPath, '-Root', $Temp)
        Add-LiveRunCase 'no-switch-exit-2-and-nothing-starts' ($bareRun.Code -eq 2 -and ($bareRun.Lines -join "`n") -match 'for the tests only' -and @(Read-FakeCount -Path $counter).Count -eq 0) "exit $($bareRun.Code), lines [$($bareRun.Lines -join ' | ')], calls $(@(Read-FakeCount -Path $counter).Count)"

        # The pipeline (ticket 6.8) as a child with -TestPipeline: a fake map, fake checks, a report folder in the temp folder. Never -Root of the real repository.
        $pipelineCases = [ordered]@{
            'pipeline-green' = @{ Verdict = 'green'; Items = @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-b#1' -Run $b)); Results = @{ 'check-fake-a#1' = 'pass'; 'check-fake-b#1' = 'pass' } }
            'pipeline-fail' = @{ Verdict = 'red'; Items = @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Run $a)); Results = @{ 'check-fake-a#1' = 'pass'; 'check-fake-a#2' = 'fail' } }
            'pipeline-could-not-run' = @{ Verdict = 'could-not-run'; Items = @((New-FakeItem 'check-fake-b#1' -Run $b), (New-FakeItem 'check-fake-busy#2' -Run 'tools/check-fake-busy.ps1')); Results = @{ 'check-fake-b#1' = 'pass'; 'check-fake-busy#2' = 'could-not-run' }; Reasons = @{ 'check-fake-busy#2' = 'busy' } }
            'pipeline-not-applicable-and-excluded' = @{ Verdict = 'green'; Items = @((New-FakeItem 'check-fake-a#2' -Run $a -Excluded 'DW-1'), (New-FakeItem 'check-fake-a#3' -Run $a)); Results = @{ 'check-fake-a#2' = 'excluded'; 'check-fake-a#3' = 'not-applicable' }; Reasons = @{ 'check-fake-a#2' = 'DW-1'; 'check-fake-a#3' = 'no-content' } }
            'pipeline-no-items-is-green' = @{ Verdict = 'green'; Items = @(); Results = @{} }
        }
        foreach ($caseName in $pipelineCases.Keys) {
            $case = $pipelineCases[$caseName]
            $run = Invoke-PipelineChild -Temp $Temp -Name $caseName -Items $case.Items
            $caseReasons = if ($case.ContainsKey('Reasons')) { $case.Reasons } else { @{} }
            $problems = @(Get-PipelineProblems -Run $run -Verdict $case.Verdict -Results $case.Results -Reasons $caseReasons)
            Add-LiveRunCase $caseName ($problems.Count -eq 0) (($problems -join "`n") + "`nlines [$($run.Child.Lines -join ' | ')]")
        }

        # L5 in the pipeline (ticket 6.15): a fake map with items `desktop:`, a fake TRX and fake CASE lines through the seam of the child (-IdleFakePath, section `l5`). No real `dotnet test`, no window.
        # The check item is first in the map on purpose: the L5 calls still run first, and the results keep the order of the map with the row `no-map-item` at the end.
        $dotnetRun = $script:LiveRunL5DotnetRun
        $casesRun = $script:LiveRunL5CasesRun
        $l5Items = @((New-FakeItem 'check-fake-b#1' -Run $b), (New-FakeItem 'desktop:Ns.ClassA' -Run $dotnetRun), (New-FakeItem 'desktop:Ns.ClassB' -Run $dotnetRun), (New-FakeItem 'desktop:check-checks-module#c-pass' -Run $casesRun), (New-FakeItem 'desktop:check-checks-module#c-missing' -Run $casesRun))
        $l5Ids = @('desktop:Ns.ClassA', 'desktop:Ns.ClassB', 'desktop:check-checks-module#c-pass', 'desktop:check-checks-module#c-missing', 'desktop:Ns.Hidden')
        $l5TrxText = New-FakeTrxText -Rows ((New-FakeTrxRows 'Ns.ClassA' 'One' @('Passed')) + (New-FakeTrxRows 'Ns.ClassB' 'Theory' @('Passed', 'Failed')) + (New-FakeTrxRows 'Ns.Hidden' 'One' @('Passed')))
        $l5Seam = @{ trx = @($l5TrxText); caseLines = @('edition 5.1', 'CASE PASS c-pass', 'DESKTOPONLY cases=2') }
        $l5Read = {
            param($Run)
            $last = [string]@($Run.Child.Lines)[-1]
            $reportPath = $last -replace '^LIVE-RUN \S+ ', ''
            if (-not (Test-Path -LiteralPath $reportPath -PathType Leaf)) { return $null }
            $runDir = Split-Path -Parent $reportPath
            $events = @([System.IO.File]::ReadAllLines((Join-Path $runDir 'run.jsonl')) | Where-Object { $_.Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json })
            return [pscustomobject]@{ RunDir = $runDir; Report = (Get-Content -LiteralPath $reportPath -Raw -Encoding UTF8 | ConvertFrom-Json); Invocations = @($events | Where-Object { $_.event -ceq 'invocation' }) }
        }
        $l5Run = Invoke-PipelineChild -Temp $Temp -Name 'pipeline-l5-results-in-report' -Items $l5Items -IdleSpec @{ l5 = $l5Seam }
        $l5Results = @{ 'check-fake-b#1' = 'pass'; 'desktop:Ns.ClassA' = 'pass'; 'desktop:Ns.ClassB' = 'fail'; 'desktop:check-checks-module#c-pass' = 'pass'; 'desktop:check-checks-module#c-missing' = 'could-not-run'; 'desktop:Ns.Hidden' = 'fail' }
        $l5Problems = New-Object System.Collections.Generic.List[string]
        foreach ($problem in @(Get-PipelineProblems -Run $l5Run -Verdict 'red' -Results $l5Results -Reasons @{ 'desktop:check-checks-module#c-missing' = 'no-test'; 'desktop:Ns.Hidden' = 'no-map-item' } -InvocationEvents 3 -L5Ids $l5Ids -NullStatusIds @('desktop:Ns.Hidden'))) { $l5Problems.Add($problem) }
        $l5Out = & $l5Read $l5Run
        if ($null -eq $l5Out) { $l5Problems.Add('no report.json to read') }
        else {
            $order = (@($l5Out.Report.items | ForEach-Object { $_.id }) -join ',')
            if ($order -cne 'check-fake-b#1,desktop:Ns.ClassA,desktop:Ns.ClassB,desktop:check-checks-module#c-pass,desktop:check-checks-module#c-missing,desktop:Ns.Hidden') { $l5Problems.Add("the order of the items is [$order]") }
            $kinds = (@($l5Out.Invocations | ForEach-Object { if ($null -ne $_.PSObject.Properties['kind']) { [string]$_.kind } else { 'check' } }) -join ',')
            if ($kinds -cne 'l5-dotnet,l5-cases,check') { $l5Problems.Add("the invocation events are [$kinds], expected the two L5 calls before the check") }
            $dotnetEvent = @($l5Out.Invocations | Where-Object { $null -ne $_.PSObject.Properties['kind'] -and $_.kind -ceq 'l5-dotnet' })
            if ($dotnetEvent.Count -ne 1 -or @($dotnetEvent[0].trx).Count -ne 1 -or [string]@($dotnetEvent[0].trx)[0] -cnotlike '*\l5\dotnet\Fake1.Tests\net10.0_x64\fake-1.trx' -or [string]$dotnetEvent[0].command -cnotlike 'dotnet test *--filter Category=Desktop --report-xunit-trx --results-directory * --results-directory-layout per-module') { $l5Problems.Add("the dotnet event is wrong: $($dotnetEvent | ConvertTo-Json -Compress)") }
            $casesEvent = @($l5Out.Invocations | Where-Object { $null -ne $_.PSObject.Properties['kind'] -and $_.kind -ceq 'l5-cases' })
            if ($casesEvent.Count -ne 1 -or [string]$casesEvent[0].command -cnotlike '*powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File *check-checks-module.ps1 -DesktopOnly' -or @($casesEvent[0].lines).Count -ne 3) { $l5Problems.Add("the cases event is wrong: $($casesEvent | ConvertTo-Json -Compress)") }
            $classB = @($l5Out.Report.items | Where-Object { $_.id -ceq 'desktop:Ns.ClassB' })
            if ($classB.Count -ne 1 -or $null -ne $classB[0].reason -or [string]$classB[0].evidence -cnotlike '*Ns.ClassB.Theory (Failed)*') { $l5Problems.Add("the item of the class that failed is wrong: $($classB | ConvertTo-Json -Compress)") }
        }
        Add-LiveRunCase 'pipeline-l5-results-in-report' ($l5Problems.Count -eq 0) (($l5Problems -join "`n") + "`nlines [$($l5Run.Child.Lines -join ' | ')]")

        $busyIds = @($l5Items | ForEach-Object { [string]$_.id })
        $busyRun = Invoke-PipelineChild -Temp $Temp -Name 'pipeline-l5-stopped-busy' -Items $l5Items -IdleSpec @{ decisions = @(@{ DisplayRequired = $true }); l5 = $l5Seam }
        $busyResults = @{}
        $busyReasons = @{}
        foreach ($id in $busyIds) { $busyResults[$id] = 'could-not-run'; $busyReasons[$id] = 'busy' }
        $busyProblems = @(Get-PipelineProblems -Run $busyRun -Verdict 'could-not-run' -Results $busyResults -Reasons $busyReasons -StoppedIds $busyIds -InvocationEvents 0 -L5Ids $l5Ids)
        $busyOut = & $l5Read $busyRun
        if ($null -ne $busyOut -and (Test-Path -LiteralPath (Join-Path $busyOut.RunDir 'l5'))) { $busyProblems += 'a call of L5 made its folder in a run that stopped before the first call' }
        Add-LiveRunCase 'pipeline-l5-stopped-busy' ($busyProblems.Count -eq 0) (($busyProblems -join "`n") + "`nlines [$($busyRun.Child.Lines -join ' | ')]")

        # The slot key of a stopped L5 call on the other stop paths (review of ticket 6.15): the stop between two calls and real input during a call. A key that is not the slot would make the call look as if it ran.
        $betweenRun = Invoke-PipelineChild -Temp $Temp -Name 'pipeline-l5-stopped-busy-between' -Items $l5Items -IdleSpec @{ decisions = @($null, @{ DisplayRequired = $true }); l5 = $l5Seam }
        $betweenResults = @{ 'check-fake-b#1' = 'could-not-run'; 'desktop:Ns.ClassA' = 'pass'; 'desktop:Ns.ClassB' = 'fail'; 'desktop:check-checks-module#c-pass' = 'could-not-run'; 'desktop:check-checks-module#c-missing' = 'could-not-run'; 'desktop:Ns.Hidden' = 'fail' }
        $betweenReasons = @{ 'check-fake-b#1' = 'busy'; 'desktop:check-checks-module#c-pass' = 'busy'; 'desktop:check-checks-module#c-missing' = 'busy'; 'desktop:Ns.Hidden' = 'no-map-item' }
        $betweenStopped = @('check-fake-b#1', 'desktop:check-checks-module#c-pass', 'desktop:check-checks-module#c-missing')
        $betweenProblems = New-Object System.Collections.Generic.List[string]
        foreach ($problem in @(Get-PipelineProblems -Run $betweenRun -Verdict 'red' -Results $betweenResults -Reasons $betweenReasons -StoppedIds $betweenStopped -InvocationEvents 1 -L5Ids $l5Ids -NullStatusIds @('desktop:Ns.Hidden'))) { $betweenProblems.Add($problem) }
        $betweenOut = & $l5Read $betweenRun
        if ($null -eq $betweenOut) { $betweenProblems.Add('no report.json to read') }
        else {
            $betweenStopEvents = @([System.IO.File]::ReadAllLines((Join-Path $betweenOut.RunDir 'run.jsonl')) | Where-Object { $_.Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json } | Where-Object { $_.event -ceq 'stop' })
            if ($betweenStopEvents.Count -ne 1 -or [string]$betweenStopEvents[0].reason -cne 'busy' -or (@($betweenStopEvents[0].keys) -join '|') -cne ("l5:$casesRun|$b")) { $betweenProblems.Add("the stop event is wrong: $($betweenStopEvents | ConvertTo-Json -Compress)") }
        }
        Add-LiveRunCase 'pipeline-l5-stopped-busy-between' ($betweenProblems.Count -eq 0) (($betweenProblems -join "`n") + "`nlines [$($betweenRun.Child.Lines -join ' | ')]")

        $inputRun = Invoke-PipelineChild -Temp $Temp -Name 'pipeline-l5-real-input-during-call' -Items $l5Items -IdleSpec @{ input = @(, @(@{ kind = 'keyboard'; flags = 0 })); l5 = $l5Seam }
        $inputResults = @{ 'check-fake-b#1' = 'could-not-run'; 'desktop:Ns.ClassA' = 'could-not-run'; 'desktop:Ns.ClassB' = 'could-not-run'; 'desktop:check-checks-module#c-pass' = 'could-not-run'; 'desktop:check-checks-module#c-missing' = 'could-not-run' }
        $inputReasons = @{}
        foreach ($id in $inputResults.Keys) { $inputReasons[$id] = 'user-returned' }
        $inputIds = @($inputResults.Keys)
        $inputProblems = @(Get-PipelineProblems -Run $inputRun -Verdict 'could-not-run' -Results $inputResults -Reasons $inputReasons -StoppedIds $inputIds -InvocationEvents 1 -L5Ids $l5Ids)
        Add-LiveRunCase 'pipeline-l5-real-input-during-call' ($inputProblems.Count -eq 0) (($inputProblems -join "`n") + "`nlines [$($inputRun.Child.Lines -join ' | ')]")
        $throwItems = @((New-FakeItem 'desktop:Ns.ClassA' -Run $dotnetRun), (New-FakeItem 'desktop:check-checks-module#c-x' -Run $casesRun))
        $throwRun = Invoke-PipelineChild -Temp $Temp -Name 'pipeline-l5-invoker-throws' -Items $throwItems -IdleSpec @{ l5 = @{ throws = 'the fake L5 call failed' } }
        $throwProblems = New-Object System.Collections.Generic.List[string]
        foreach ($problem in @(Get-PipelineProblems -Run $throwRun -Verdict 'could-not-run' -Results @{ 'desktop:Ns.ClassA' = 'could-not-run'; 'desktop:check-checks-module#c-x' = 'could-not-run' } -Reasons @{ 'desktop:Ns.ClassA' = 'no-test'; 'desktop:check-checks-module#c-x' = 'no-test' } -InvocationEvents 2 -L5Ids @('desktop:Ns.ClassA', 'desktop:check-checks-module#c-x'))) { $throwProblems.Add($problem) }
        $throwOut = & $l5Read $throwRun
        if ($null -eq $throwOut) { $throwProblems.Add('no report.json to read') }
        elseif (@($throwOut.Invocations | Where-Object { [string]$_.error -ceq 'the fake L5 call failed' }).Count -ne 2) { $throwProblems.Add("the invocation events with the error: $(@($throwOut.Invocations | Where-Object { [string]$_.error -ceq 'the fake L5 call failed' }).Count), expected 2") }
        Add-LiveRunCase 'pipeline-l5-invoker-throws' ($throwProblems.Count -eq 0) (($throwProblems -join "`n") + "`nlines [$($throwRun.Child.Lines -join ' | ')]")

        # The gate mutex as the child -TestPipeline sees it (ticket 6.16): a holder in another process holds a name of a test, the child gets that name with -MutexName and a short -MutexWaitMinutes, and its report has the
        # items `desktop:` as `could-not-run busy` with the evidence that names the mutex, and the check as `pass`: the run goes on with the checks.
        # The holder here is a second process on purpose (Done when 6 of the epic, backlog-45): do not change it to Start-LiveRunThreadMutexHolder, the other cases of the gate mutex use the thread holder.
        $gateName = 'Local\MediaStation.Gate.LiveRunTest.' + [Guid]::NewGuid().ToString('N')
        $gateHolder = $null
        $gateProblems = New-Object System.Collections.Generic.List[string]
        $gateLines = ''
        try {
            $gateHolder = Start-LiveRunMutexHolder -Name $gateName -HoldSeconds 60 -Release $true -Folder $Temp
            if (-not $gateHolder.Signaled) { $gateProblems.Add('the holder did not take the mutex') }
            else {
                $gateRun = Invoke-PipelineChild -Temp $Temp -Name 'pipeline-gate-mutex-held' -Items $l5Items -IdleSpec @{ l5 = $l5Seam } -ExtraArguments @('-MutexName', $gateName, '-MutexWaitMinutes', '0.05')
                $gateLines = $gateRun.Child.Lines -join ' | '
                $gateDesktop = @('desktop:Ns.ClassA', 'desktop:Ns.ClassB', 'desktop:check-checks-module#c-pass', 'desktop:check-checks-module#c-missing')
                $gateResults = @{ 'check-fake-b#1' = 'pass' }
                $gateReasons = @{}
                foreach ($id in $gateDesktop) { $gateResults[$id] = 'could-not-run'; $gateReasons[$id] = 'busy' }
                foreach ($problem in @(Get-PipelineProblems -Run $gateRun -Verdict 'could-not-run' -Results $gateResults -Reasons $gateReasons -InvocationEvents 1 -L5Ids $gateDesktop)) { $gateProblems.Add($problem) }
                $gateOut = & $l5Read $gateRun
                if ($null -eq $gateOut) { $gateProblems.Add('no report.json to read') }
                else {
                    foreach ($id in $gateDesktop) {
                        $row = @($gateOut.Report.items | Where-Object { $_.id -ceq $id })
                        if ($row.Count -ne 1 -or [string]$row[0].evidence -cnotlike "*: not run, the gate mutex $gateName was held past 0.05 min (busy)") { $gateProblems.Add("evidence of $id is [$(if ($row.Count -gt 0) { $row[0].evidence })]") }
                    }
                    $gateEvents = @([System.IO.File]::ReadAllLines((Join-Path $gateOut.RunDir 'run.jsonl')) | Where-Object { $_.Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json } | Where-Object { $_.event -ceq 'gateMutex' -or $_.event -ceq 'stop' })
                    if ($gateEvents.Count -ne 1 -or $gateEvents[0].event -cne 'gateMutex' -or $gateEvents[0].ok -ne $false -or $gateEvents[0].name -cne $gateName) { $gateProblems.Add("the gateMutex and stop events: [$(($gateEvents | ForEach-Object { $_ | ConvertTo-Json -Compress }) -join ' | ')]") }
                    if (Test-Path -LiteralPath (Join-Path $gateOut.RunDir 'l5')) { $gateProblems.Add('an L5 call made its folder although the mutex was not taken') }
                }
                if (@($gateRun.Child.Lines | Where-Object { $_ -clike "waiting for $gateName*" }).Count -ne 1) { $gateProblems.Add('the child did not write the line `waiting for <name>`') }
            }
        }
        finally { Stop-LiveRunMutexHolder $gateHolder }
        Add-LiveRunCase 'pipeline-gate-mutex-held' ($gateProblems.Count -eq 0) (($gateProblems -join "`n") + "`nlines [$gateLines]")
        # The retention at the start of a run: the folder of a run older than 90 days goes, the younger one, `tree`, a file with the name of a run and a bad date stay.
        # An old folder with a file held open cannot be deleted: it is an entry of `errors` and the verdict stays green. A step of the host that throws (a junction that
        # cannot be made) is a CASE FAIL of this case, not the end of the self-test.
        $retentionRoot = Join-Path $Temp 'reports-retention'
        $retentionProblems = New-Object System.Collections.Generic.List[string]
        $retentionRun = $null
        $linkPath = $null
        $held = $null
        try {
            $now = [datetime]::UtcNow
            $nameAt = { param([datetime]$Time) return ($Time.ToString("yyyyMMdd'T'HHmmss'Z'", [System.Globalization.CultureInfo]::InvariantCulture) + '-a1b2c3') }
            $oldName = & $nameAt $now.AddDays(-91)
            $youngName = & $nameAt $now.AddDays(-1)
            $oldFileName = (& $nameAt $now.AddDays(-100)).Replace('a1b2c3', 'd4e5f6')
            $lockedName = (& $nameAt $now.AddDays(-120)).Replace('a1b2c3', '0f0f0f')
            $badDateName = '20261345T101500Z-a1b2c3'
            foreach ($folderName in @($oldName, $youngName, 'tree', $badDateName, $lockedName)) {
                [void](New-Item -ItemType Directory -Path (Join-Path $retentionRoot $folderName) -Force)
                [System.IO.File]::WriteAllText((Join-Path (Join-Path $retentionRoot $folderName) 'inside.txt'), 'x')
            }
            [System.IO.File]::WriteAllText((Join-Path $retentionRoot $oldFileName), 'x')
            # Ticket 7.9: the marker of the one measurement is a file of the report folder; the retention never touches it.
            [System.IO.File]::WriteAllText((Join-Path $retentionRoot 'measure.done'), '{"runId":"20261201T020000Z-abc123","date":"2026-12-01T02:00:00.000Z","result":"pass"}')
            $held = [System.IO.File]::Open((Join-Path (Join-Path $retentionRoot $lockedName) 'inside.txt'), [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::None)
            # An old folder that is a link (a junction) is not deleted: Remove-Item -Recurse on a link could reach the files of its target. It is an entry of `errors`.
            $linkTarget = Join-Path $Temp 'link-target'
            [void](New-Item -ItemType Directory -Path $linkTarget -Force)
            [System.IO.File]::WriteAllText((Join-Path $linkTarget 'keep.txt'), 'x')
            $linkName = & $nameAt $now.AddDays(-95)
            $linkPath = Join-Path $retentionRoot $linkName
            [void](New-Item -ItemType Junction -Path $linkPath -Target $linkTarget)
            $retentionRun = Invoke-PipelineChild -Temp $Temp -Name 'retention' -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -ReportRoot $retentionRoot
            $held.Dispose()
            $held = $null
            foreach ($problem in @(Get-PipelineProblems -Run $retentionRun -Verdict 'green' -Results @{ 'check-fake-b#1' = 'pass' })) { $retentionProblems.Add($problem) }
            if (Test-Path -LiteralPath (Join-Path $retentionRoot $oldName)) { $retentionProblems.Add("the folder of $oldName (91 days) is still there") }
            foreach ($stays in @($youngName, 'tree', $badDateName, $oldFileName, $linkName, $lockedName, 'measure.done')) { if (-not (Test-Path -LiteralPath (Join-Path $retentionRoot $stays))) { $retentionProblems.Add("$stays was deleted") } }
            if (-not (Test-Path -LiteralPath (Join-Path $linkTarget 'keep.txt'))) { $retentionProblems.Add('the file in the target of the link is gone') }
            if (-not (Test-Path -LiteralPath (Join-Path (Join-Path $retentionRoot 'tree') 'inside.txt'))) { $retentionProblems.Add('the content of tree is gone') }
            $known = @($oldName, $youngName, $badDateName, $linkName, $lockedName)
            $retentionEventLine = @(Get-ChildItem -LiteralPath $retentionRoot -Directory | Where-Object { $_.Name -cmatch '^\d{8}T\d{6}Z-[0-9a-f]{6}\z' -and $known -cnotcontains $_.Name } |
                    ForEach-Object { [System.IO.File]::ReadAllLines((Join-Path $_.FullName 'run.jsonl')) } | Where-Object { $_ -cmatch '"event":"retention"' })
            if ($retentionEventLine.Count -ne 1) { $retentionProblems.Add("retention events: $($retentionEventLine.Count), expected 1") }
            else {
                $retentionEvent = $retentionEventLine[0] | ConvertFrom-Json
                $retentionErrors = @($retentionEvent.errors)
                if (@($retentionEvent.deleted).Count -ne 1 -or @($retentionEvent.deleted)[0] -cne $oldName -or $retentionErrors.Count -ne 2 -or @($retentionErrors | Where-Object { $_ -clike "$linkName*" }).Count -ne 1 -or @($retentionErrors | Where-Object { $_ -clike "${lockedName}:*" }).Count -ne 1) {
                    $retentionProblems.Add("the retention event is wrong: $($retentionEventLine[0])")
                }
            }
        }
        catch { $retentionProblems.Add("the case stopped: $($_.Exception.Message)") }
        finally {
            if ($null -ne $held) { $held.Dispose() }
            if ($null -ne $linkPath -and (Test-Path -LiteralPath $linkPath)) { [System.IO.Directory]::Delete($linkPath) }
        }
        $retentionLines = if ($null -ne $retentionRun) { $retentionRun.Child.Lines -join ' | ' } else { '' }
        Add-LiveRunCase 'pipeline-retention' ($retentionProblems.Count -eq 0) (($retentionProblems -join "`n") + "`nlines [$retentionLines]")

        # A report folder that is a file: no report, the last line says could-not-run, exit 2. A pair of trigger and scope that is not allowed stops before the start.
        $fileRoot = Join-Path $Temp 'report-root-is-a-file'
        [System.IO.File]::WriteAllText($fileRoot, 'x')
        $fileRun = Invoke-PipelineChild -Temp $Temp -Name 'file-root' -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -ReportRoot $fileRoot
        $fileLines = @($fileRun.Child.Lines)
        $fileStdout = @($fileLines | Where-Object { $_ -cnotmatch '^live-run: ' })
        Add-LiveRunCase 'pipeline-report-root-is-a-file' ($fileRun.Child.Code -eq 2 -and @($fileLines | Where-Object { $_ -cmatch '^LIVE-RUN ' }).Count -eq 1 -and $fileStdout.Count -gt 0 -and $fileStdout[-1] -ceq 'LIVE-RUN could-not-run none' -and @($fileLines | Where-Object { $_ -cmatch '^live-run: ' }).Count -ge 1 -and (Test-Path -LiteralPath $fileRoot -PathType Leaf)) "exit $($fileRun.Child.Code), lines [$($fileLines -join ' | ')]"
        $pairWrong = New-Object System.Collections.Generic.List[string]
        # `bogus` and `EPIC` are not triggers: they too stop with exit 2 and the LIVE-RUN line, not with a binding error (exit 1).
        foreach ($pair in @(@('probe', 'epic-fake'), @('epic', 'backlog'), @('epic', ''), @('', ''), @('bogus', ''), @('EPIC', 'epic-fake'))) {
            $pairRun = Invoke-PipelineChild -Temp $Temp -Name "pair-$($pair[0])-$($pair[1])" -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -Trigger $pair[0] -Scope $pair[1]
            $pairStdout = @(@($pairRun.Child.Lines) | Where-Object { $_ -cnotmatch '^live-run: ' })
            $made = @(Get-ChildItem -LiteralPath $pairRun.ReportRoot -Force -ErrorAction SilentlyContinue)
            if ($pairRun.Child.Code -ne 2 -or $pairStdout.Count -eq 0 -or $pairStdout[-1] -cne 'LIVE-RUN could-not-run none' -or $made.Count -ne 0) { $pairWrong.Add("[$($pair[0]) + $($pair[1])] exit $($pairRun.Child.Code), lines [$($pairRun.Child.Lines -join ' | ')], made $($made.Count)") }
        }
        Add-LiveRunCase 'pipeline-bad-trigger-scope-pair-stops-before-the-start' ($pairWrong.Count -eq 0) ($pairWrong -join "`n")

        # The guard of -TestPipeline refuses another checkout of the repository (a -Root that holds tools\live-run.ps1), and lets the temp root of these cases pass.
        $checkout = Join-Path $Temp 'checkout'
        [void](New-Item -ItemType Directory -Path (Join-Path $checkout 'tools') -Force)
        [System.IO.File]::WriteAllText((Join-Path $checkout 'tools\live-run.ps1'), '# a fake checkout')
        $checkoutReason = Get-LiveRunTestPipelineRefusal -Root $checkout -ReportRoot (Join-Path $Temp 'reports-guard') -RepoRoot 'C:\fake\repo' -LocalAppData 'C:\fake\Local'
        $tempReason = Get-LiveRunTestPipelineRefusal -Root $Temp -ReportRoot (Join-Path $Temp 'reports-guard') -RepoRoot 'C:\fake\repo' -LocalAppData 'C:\fake\Local'
        $copy = Join-Path $Temp 'copy'
        [void](New-Item -ItemType Directory -Path (Join-Path $copy 'tools') -Force)
        [System.IO.File]::WriteAllText((Join-Path $copy 'tools\coverage-map.json'), '{}')
        $copyReason = Get-LiveRunTestPipelineRefusal -Root $copy -ReportRoot (Join-Path $Temp 'reports-guard') -RepoRoot 'C:\fake\repo' -LocalAppData 'C:\fake\Local'
        $gitCopy = Join-Path $Temp 'git-copy'
        [void](New-Item -ItemType Directory -Path $gitCopy -Force)
        [System.IO.File]::WriteAllText((Join-Path $gitCopy '.git'), 'gitdir: C:/fake/repo/.git/worktrees/x')
        $gitCopyReason = Get-LiveRunTestPipelineRefusal -Root $gitCopy -ReportRoot (Join-Path $Temp 'reports-guard') -RepoRoot 'C:\fake\repo' -LocalAppData 'C:\fake\Local'
        Add-LiveRunCase 'test-pipeline-guard-refuses-another-checkout' ($checkoutReason.Length -gt 0 -and $copyReason.Length -gt 0 -and $gitCopyReason.Length -gt 0 -and $tempReason.Length -eq 0) "checkout: [$checkoutReason], copy with the map: [$copyReason], .git: [$gitCopyReason], temp root: [$tempReason]"

        # The guard as the script calls it: each refusal is a child with -TestPipeline that stops before the map is read (no check starts, no run folder), with the message on the
        # error stream, the last line of stdout `LIVE-RUN could-not-run none` and exit 2. The fake home and %LOCALAPPDATA% of the child are in the temp folder, so a broken guard
        # writes there and never into the real %LOCALAPPDATA%\MediaStation.
        $fakeHome = Join-Path $Temp 'fake-home'
        $fakeLocal = Join-Path $fakeHome 'AppData\Local'
        [void](New-Item -ItemType Directory -Path $fakeLocal -Force)
        $refuseConfig = Join-Path $Temp 'pipeline-config.json'
        [System.IO.File]::WriteAllText($refuseConfig, '{ "schemaVersion": 1, "extraArguments": [] }')
        $refuseMap = New-PipelineMap -Temp $Temp -Name 'refuse' -Items @((New-FakeItem 'check-fake-b#1' -Run $b))
        $refuseReports = Join-Path $Temp 'reports-refuse'
        $refuseGateSpec = Join-Path $Temp 'refuse-gate-spec.json'
        [System.IO.File]::WriteAllText($refuseGateSpec, '{ "gateMutex": { "name": "Local\\MediaStation.Gate" } }')
        $refuseCases = [ordered]@{
            'no-report-root' = @('-Root', $Temp)
            'another-checkout' = @('-Root', $checkout, '-ReportRoot', $refuseReports)
            'report-root-in-localappdata' = @('-Root', $Temp, '-ReportRoot', (Join-Path $fakeLocal 'MediaStation\live-runs'))
            'break-rule' = @('-Root', $Temp, '-ReportRoot', $refuseReports, '-BreakRule', 'verdict')
            # Ticket 6.16: the real gate mutex, in any case, is refused before anything starts.
            'gate-mutex-name' = @('-Root', $Temp, '-ReportRoot', $refuseReports, '-MutexName', 'Local\MediaStation.Gate')
            'gate-mutex-name-other-case' = @('-Root', $Temp, '-ReportRoot', $refuseReports, '-MutexName', 'LOCAL\mediastation.GATE')
            # A name with no prefix is a name of the session too, so it is the real mutex as well; so is the name of the fake spec.
            'gate-mutex-name-no-prefix' = @('-Root', $Temp, '-ReportRoot', $refuseReports, '-MutexName', 'MediaStation.Gate')
            'gate-mutex-name-in-the-fake-spec' = @('-Root', $Temp, '-ReportRoot', $refuseReports, '-IdleFakePath', $refuseGateSpec)
        }
        # `~`: only in Windows PowerShell 5.1, where `~` of the child follows HOMEDRIVE and HOMEPATH into the fake home. PowerShell 7 takes `~` from the real profile, so a
        # broken guard would write into the real %LOCALAPPDATA%\MediaStation (seen in the review of 6.8): the row does not run there.
        if ($PSVersionTable.PSEdition -ceq 'Desktop') { $refuseCases['report-root-with-tilde'] = @('-Root', $Temp, '-ReportRoot', '~\AppData\Local\MediaStation\live-runs') }
        $refuseWrong = New-Object System.Collections.Generic.List[string]
        $savedLocal = $env:LOCALAPPDATA
        $savedProfile = $env:USERPROFILE
        $savedHomeDrive = $env:HOMEDRIVE
        $savedHomePath = $env:HOMEPATH
        # `~` of the child: USERPROFILE in PowerShell 7, HOMEDRIVE and HOMEPATH in Windows PowerShell 5.1.
        $env:LOCALAPPDATA = $fakeLocal
        $env:USERPROFILE = $fakeHome
        $env:HOMEDRIVE = Split-Path -Qualifier $fakeHome
        $env:HOMEPATH = Split-Path -NoQualifier $fakeHome
        try {
            foreach ($refuseName in $refuseCases.Keys) {
                Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
                $refuseRun = Invoke-LiveRunChild -Arguments (@('-TestPipeline', '-MapPath', $refuseMap, '-ConfigPath', $refuseConfig, '-Trigger', 'epic', '-Scope', 'epic-fake') + $refuseCases[$refuseName])
                $refuseStdout = @(@($refuseRun.Lines) | Where-Object { $_ -cnotmatch '^live-run: ' })
                $madeFolders = @(@($refuseReports, (Join-Path $fakeLocal 'MediaStation')) | Where-Object { Test-Path -LiteralPath $_ })
                if ($refuseRun.Code -ne 2 -or @($refuseRun.Lines | Where-Object { $_ -cmatch '^live-run: -TestPipeline refused: ' }).Count -ne 1 -or $refuseStdout.Count -eq 0 -or $refuseStdout[-1] -cne 'LIVE-RUN could-not-run none' -or @(Read-FakeCount -Path $counter).Count -ne 0 -or $madeFolders.Count -ne 0) {
                    $refuseWrong.Add("${refuseName}: exit $($refuseRun.Code), lines [$($refuseRun.Lines -join ' | ')], calls $(@(Read-FakeCount -Path $counter).Count), made [$($madeFolders -join ',')]")
                }
            }
        }
        finally {
            $env:LOCALAPPDATA = $savedLocal
            $env:USERPROFILE = $savedProfile
            $env:HOMEDRIVE = $savedHomeDrive
            $env:HOMEPATH = $savedHomePath
        }
        # A map that cannot be read stops after the guard in the same way.
        $missingRun = Invoke-LiveRunChild -Arguments @('-TestPipeline', '-MapPath', (Join-Path $Temp 'no-such-map.json'), '-ConfigPath', $refuseConfig, '-Root', $Temp, '-ReportRoot', $refuseReports, '-Trigger', 'probe')
        $missingStdout = @(@($missingRun.Lines) | Where-Object { $_ -cnotmatch '^live-run: ' })
        if ($missingRun.Code -ne 2 -or $missingStdout.Count -eq 0 -or $missingStdout[-1] -cne 'LIVE-RUN could-not-run none' -or (Test-Path -LiteralPath $refuseReports)) { $refuseWrong.Add("missing-map: exit $($missingRun.Code), lines [$($missingRun.Lines -join ' | ')]") }
        Add-LiveRunCase 'test-pipeline-refusals-in-the-script' ($refuseWrong.Count -eq 0) ($refuseWrong -join "`n")

        # The SHA of a report: git -C <root> rev-parse HEAD on a repository made here (40 hex digits), $null on a folder that is not one, and the value that a caller gives goes into the report.
        $gitRoot = Join-Path $Temp 'git-root'
        [void](New-Item -ItemType Directory -Path $gitRoot -Force)
        $savedPreference = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        # A GIT_* variable of the caller (a gate started from a git hook) would point `git -C` at another repository, and the commit could land there: they are cleared
        # for these calls. No signing and no hooks: the commit must not wait for a person or run code of the user.
        $gitVariables = @('GIT_DIR', 'GIT_WORK_TREE', 'GIT_INDEX_FILE', 'GIT_COMMON_DIR', 'GIT_OBJECT_DIRECTORY', 'GIT_CEILING_DIRECTORIES')
        $savedGit = @{}
        # Remove-Item Env: and not SetEnvironmentVariable($name, $null): PowerShell passes $null as '' to a string argument, and GIT_DIR='' breaks git.
        foreach ($name in $gitVariables) { $savedGit[$name] = [Environment]::GetEnvironmentVariable($name); Remove-Item -LiteralPath "Env:\$name" -ErrorAction SilentlyContinue }
        $expectedSha = ''
        $gotSha = $null
        $noSha = $null
        $gitMissing = $null -eq (Get-Command git -ErrorAction SilentlyContinue)
        try {
            if (-not $gitMissing) {
                [void](& git -C $gitRoot init -q 2>&1)
                [void](& git -C $gitRoot -c user.name=live-run-selftest -c user.email=live-run-selftest@example.invalid -c commit.gpgsign=false -c core.hooksPath=NUL commit -q --allow-empty -m 'selftest' 2>&1)
                $expectedSha = "$(& git -C $gitRoot rev-parse HEAD 2>$null)".Trim()
                $gotSha = Get-LiveRunSha -Root $gitRoot
                $noSha = Get-LiveRunSha -Root $Temp
            }
        }
        finally {
            $ErrorActionPreference = $savedPreference
            foreach ($name in $gitVariables) { if ($null -ne $savedGit[$name]) { Set-Item -LiteralPath "Env:\$name" -Value $savedGit[$name] } }
        }
        if ($gitMissing) { $expectedSha = 'git is not on PATH' }
        $shaReport = New-LiveRunReport -RunId '20261213T101500Z-3fa9c1' -Trigger 'probe' -Sha $expectedSha -StartedAt '2026-12-13T10:15:00.000Z' -EndedAt '2026-12-13T10:15:01.000Z' -Verdict 'green'
        Add-LiveRunCase 'report-sha-from-git' ($expectedSha -cmatch '^[0-9a-f]{40}\z' -and $gotSha -ceq $expectedSha -and $null -eq $noSha -and $shaReport['sha'] -ceq $expectedSha) "expected [$expectedSha], got [$gotSha], not a repository [$noSha]"

        # The pipeline in process with every seam given (a fake clock, a fake invoker, a fake machine, a fake SHA); `6>&1` collects what it writes to the host. An invoker that throws is
        # an invocation with no lines and an `error`, and the run goes on to a report.
        $seamRoot = Join-Path $Temp 'reports-seams'
        $script:seamNow = [datetime]::new(2026, 12, 13, 10, 15, 0, [System.DateTimeKind]::Utc)
        $seamClock = { $script:seamNow = $script:seamNow.AddSeconds(1); return $script:seamNow }
        $seamMachine = [pscustomobject]@{ computerName = 'FAKE-PC'; board = 'FAKE-BOARD'; model = 'FAKE-MODEL' }
        $seamSha = '0123456789abcdef0123456789abcdef01234567'
        $seamInvoker = { param([string]$ScriptPath, [string[]]$Arguments) throw 'cannot start the check' }
        $defaultSeams = New-LiveRunFakeSeams
        $seamOut = @(Invoke-LiveRunPipeline -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -ExtraArguments @() -Root $Temp -ReportRoot $seamRoot -Trigger 'epic' -Scope 'epic-fake' -Invoker $seamInvoker -Clock $seamClock -Machine $seamMachine -Sha $seamSha @defaultSeams 6>&1 2>$null)
        $seamCode = @($seamOut | Where-Object { $_ -is [int] } | Select-Object -Last 1)
        $seamLines = @($seamOut | Where-Object { $_ -isnot [int] } | ForEach-Object { [string]$_ })
        $seamWrong = New-Object System.Collections.Generic.List[string]
        $seamDirs = @(Get-ChildItem -LiteralPath $seamRoot -Directory -ErrorAction SilentlyContinue)
        if ($seamCode.Count -ne 1 -or $seamCode[0] -ne 2) { $seamWrong.Add("exit code [$($seamCode -join ',')], expected 2") }
        if ($seamDirs.Count -ne 1 -or $seamDirs[0].Name -cnotmatch '^20261213T101501Z-[0-9a-f]{6}\z') { $seamWrong.Add("run folders [$(($seamDirs | ForEach-Object { $_.Name }) -join ',')], expected one from the fake clock") }
        else {
            $seamReportPath = Join-Path $seamDirs[0].FullName 'report.json'
            if ($seamLines.Count -eq 0 -or $seamLines[-1] -cne "LIVE-RUN could-not-run $seamReportPath") { $seamWrong.Add("last line [$(if ($seamLines.Count -gt 0) { $seamLines[-1] })]") }
            $seamReport = Get-Content -LiteralPath $seamReportPath -Raw -Encoding UTF8 | ConvertFrom-Json
            if ($seamReport.sha -cne $seamSha -or $seamReport.machine.computerName -cne 'FAKE-PC' -or $seamReport.machine.board -cne 'FAKE-BOARD' -or $seamReport.machine.model -cne 'FAKE-MODEL') { $seamWrong.Add('sha or machine of the seams is not in the report') }
            $seamRaw = Get-Content -LiteralPath $seamReportPath -Raw -Encoding UTF8
            $seamTimes = [regex]::Matches($seamRaw, '"(?:startedAt|endedAt)":\s*"([^"]+)"')
            if ($seamTimes.Count -ne 2 -or $seamTimes[0].Groups[1].Value -cne '2026-12-13T10:15:01.000Z' -or [string]::CompareOrdinal($seamTimes[1].Groups[1].Value, $seamTimes[0].Groups[1].Value) -le 0) { $seamWrong.Add("startedAt and endedAt [$(($seamTimes | ForEach-Object { $_.Groups[1].Value }) -join ' , ')]") }
            if ($seamReport.verdict -cne 'could-not-run' -or @($seamReport.items).Count -ne 1 -or $seamReport.items[0].result -cne 'could-not-run' -or $seamReport.items[0].reason -cne 'no-step-line') { $seamWrong.Add('the item of a check that could not start is not could-not-run no-step-line') }
            $seamEvents = @([System.IO.File]::ReadAllLines((Join-Path $seamDirs[0].FullName 'run.jsonl')) | ForEach-Object { $_ | ConvertFrom-Json })
            $seamInvocation = @($seamEvents | Where-Object { $_.event -ceq 'invocation' })
            if ($seamInvocation.Count -ne 1 -or $seamInvocation[0].error -cne 'cannot start the check' -or @($seamInvocation[0].lines).Count -ne 0) { $seamWrong.Add('the invocation event has no error or has lines') }
        }
        Add-LiveRunCase 'pipeline-seams-and-an-invoker-that-throws' ($seamWrong.Count -eq 0) (($seamWrong -join "`n") + "`nlines [$($seamLines -join ' | ')]")

        # A failure of the script after the start (report.json.tmp is a folder, so the report cannot be written): an `error` event closes run.jsonl, no report.json, last line none, exit 2.
        $lateRoot = Join-Path $Temp 'reports-late'
        $lateInvoker = {
            param([string]$ScriptPath, [string[]]$Arguments)
            $dir = (@(Get-ChildItem -LiteralPath $lateRoot -Directory))[0].FullName
            [void](New-Item -ItemType Directory -Path (Join-Path $dir 'report.json.tmp'))
            return @('STEP 1 PASS')
        }
        # The message goes to the console error stream: it is caught here, so that the output of the self-test has no stray line, and it is checked.
        $savedConsoleError = [Console]::Error
        $caughtError = New-Object System.IO.StringWriter
        [Console]::SetError($caughtError)
        try { $lateOut = @(Invoke-LiveRunPipeline -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -ExtraArguments @() -Root $Temp -ReportRoot $lateRoot -Trigger 'epic' -Scope 'epic-fake' -Invoker $lateInvoker -Machine $seamMachine -Sha $null @defaultSeams 6>&1) }
        finally { [Console]::SetError($savedConsoleError) }
        $lateCode = @($lateOut | Where-Object { $_ -is [int] } | Select-Object -Last 1)
        $lateLines = @($lateOut | Where-Object { $_ -isnot [int] } | ForEach-Object { [string]$_ })
        $lateDirs = @(Get-ChildItem -LiteralPath $lateRoot -Directory -ErrorAction SilentlyContinue)
        $lateWrong = New-Object System.Collections.Generic.List[string]
        if ($lateCode.Count -ne 1 -or $lateCode[0] -ne 2) { $lateWrong.Add("exit code [$($lateCode -join ',')], expected 2") }
        if ($lateLines.Count -eq 0 -or $lateLines[-1] -cne 'LIVE-RUN could-not-run none' -or @($lateLines | Where-Object { $_ -cmatch '^LIVE-RUN ' }).Count -ne 1) { $lateWrong.Add("lines [$($lateLines -join ' | ')]") }
        if ($caughtError.ToString() -cnotmatch '^live-run: ') { $lateWrong.Add("the message on the error stream is [$($caughtError.ToString().Trim())]") }
        if ($lateDirs.Count -ne 1) { $lateWrong.Add("run folders: $($lateDirs.Count)") }
        else {
            if (Test-Path -LiteralPath (Join-Path $lateDirs[0].FullName 'report.json') -PathType Leaf) { $lateWrong.Add('report.json exists') }
            $lateEvents = @([System.IO.File]::ReadAllLines((Join-Path $lateDirs[0].FullName 'run.jsonl')) | ForEach-Object { $_ | ConvertFrom-Json })
            if ($lateEvents.Count -lt 2 -or $lateEvents[$lateEvents.Count - 1].event -cne 'error' -or ([string]$lateEvents[$lateEvents.Count - 1].message).Length -eq 0) { $lateWrong.Add("run.jsonl does not end with an error event: [$(($lateEvents | ForEach-Object { $_.event }) -join ',')]") }
        }
        Add-LiveRunCase 'pipeline-late-failure-writes-an-error-event' ($lateWrong.Count -eq 0) ($lateWrong -join "`n")

        # The idle check (ticket 6.11) in the child process with -TestPipeline -IdleFakePath: fake checks, a fake lock that is a file in the temp folder with a log. The hook runs only in the desktop cases
        # of check-checks-module.ps1 (-DesktopOnly, L5; DW-515): this self-test only compiles its type, looks at its members and compares its offsets and bits with Win32 (the two cases below); it never calls Start.
        $hookProblems = New-Object System.Collections.Generic.List[string]
        $hookType = Get-LiveRunInputHookType
        $hookMethods = @($hookType.GetMethods() | ForEach-Object { $_.Name })
        foreach ($method in @('Start', 'Stop', 'Peek')) { if ($hookMethods -cnotcontains $method) { $hookProblems.Add("the hook type has no $method") } }
        if ($hookType.FullName -cne 'MediaStationLiveRun.InputHook' -or $null -eq $hookType.GetProperty('Dropped')) { $hookProblems.Add("the hook type is [$($hookType.FullName)]") }
        $watchSeam = New-LiveRunInputHookWatch
        foreach ($member in @('Start', 'Stop', 'Peek')) { if ($watchSeam[$member] -isnot [scriptblock]) { $hookProblems.Add("the watch has no script block $member") } }
        if ((New-LiveRunIdleFactsReader -LockPath (Join-Path $Temp 'reader.lock')) -isnot [scriptblock] -or (New-LiveRunIdleFactsReader) -isnot [scriptblock]) { $hookProblems.Add('a facts reader is not a script block') }
        Add-LiveRunCase 'input-hook-type-compiles' ($hookProblems.Count -eq 0) ($hookProblems -join '; ')

        # REQ-01 (ticket backlog-43, DW-515): the hook reads the field `flags` of KBDLLHOOKSTRUCT and MSLLHOOKSTRUCT at the offsets of its two constants. The oracle is a second definition of the
        # two structures (Get-Win32HookLayoutType, the layout of winuser.h); Marshal.OffsetOf gives its offsets. The source of the hook must read `flags` only through the two constants.
        Add-IdleCase 'input-hook-flags-offsets-match-win32' {
            $p = New-Object System.Collections.Generic.List[string]
            $oracle = Get-Win32HookLayoutType
            $hook = Get-LiveRunInputHookType
            foreach ($row in @(@('KBDLLHOOKSTRUCT', 'KeyboardFlagsOffset'), @('MSLLHOOKSTRUCT', 'MouseFlagsOffset'))) {
                $win32Offset = [System.Runtime.InteropServices.Marshal]::OffsetOf($oracle[$row[0]], 'flags').ToInt32()
                $memberName = [string]$row[1]
                $hookOffset = $hook::$memberName
                if ($hookOffset -isnot [int] -or $hookOffset -ne $win32Offset) { $p.Add("$($row[0]): the hook reads flags at offset [$hookOffset] ($($row[1])), Win32 has offset $win32Offset") }
            }
            $source = [string]$script:LiveRunHookSource
            $reads = [regex]::Matches($source, 'ReadInt32\(').Count
            if ($reads -ne 2) { $p.Add("the hook source calls ReadInt32 $reads times, expected 2 (one per flags field)") }
            # Each handler reads its own field: a swap of the two constants (the keyboard reading the mouse offset) would keep both texts in the source, so the whole call of each handler is looked for.
            foreach ($call in @('Record("keyboard", (uint)Marshal.ReadInt32(lParam, KeyboardFlagsOffset))', 'Record("mouse", (uint)Marshal.ReadInt32(lParam, MouseFlagsOffset))')) {
                if (-not $source.Contains($call)) { $p.Add("the hook source has no [$call]") }
            }
            $p.ToArray()
        }

        # The reader of the facts on the real machine, read only: a short pad window and a lock path that does not exist (the real foreground.lock is never read). It is not the pipeline, and it
        # writes nothing. It runs here, once, and not in the -BreakRule children.
        $readerProblems = New-Object System.Collections.Generic.List[string]
        $reader = New-LiveRunIdleFactsReader -LockPath (Join-Path $Temp 'reader-fake.lock')
        $readerConfig = [pscustomobject]@{ InputIdleMinutes = 30; Process = 'list'; Processes = [string[]]@('MediaStation'); StreamHost = $null }
        $readerFacts = & $reader ([pscustomobject]@{ Phase = 'before-first-item'; PreviousEndedAt = $null; Index = 0; Config = $readerConfig; XInputWindowS = 0 })
        $readerNames = @($readerFacts.PSObject.Properties.Name) -join ','
        if ($readerNames -cne 'InputIdleS,InputReadAt,NotificationState,XInput,DisplayRequired,Processes,StreamSession,LockState') { $readerProblems.Add("fact fields [$readerNames]") }
        if ([string]$readerFacts.LockState -cne 'free') { $readerProblems.Add("the lock state of a path that does not exist is [$($readerFacts.LockState)]") }
        Add-LiveRunCase 'idle-facts-reader-reads-facts' ($readerProblems.Count -eq 0) ($readerProblems -join '; ')

        $idleItems = @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-b#1' -Run $b))
        $idleLockOf = { param([string]$Name) return @{ path = (Join-Path $Temp "$Name-fake.lock"); log = (Join-Path $Temp "$Name-lock-log.txt") } }
        $idleProblemsOf = {
            # The checks that the process of a case ran (the fake counter), the lock log and the idleVerdict events of its run.json.
            param([string]$Name, $Run, [string]$Verdict, [hashtable]$Results, [hashtable]$Reasons, [string[]]$StoppedIds, [int]$InvocationEvents, [string[]]$ExpectedCalls, [string[]]$ExpectedLockLog)
            $problems = New-Object System.Collections.Generic.List[string]
            foreach ($problem in @(Get-PipelineProblems -Run $Run -Verdict $Verdict -Results $Results -Reasons $Reasons -StoppedIds $StoppedIds -InvocationEvents $InvocationEvents)) { $problems.Add($problem) }
            $calls = @(Read-FakeCount -Path $counter)
            if (($calls -join ',') -cne ($ExpectedCalls -join ',')) { $problems.Add("checks that ran [$($calls -join ',')], expected [$($ExpectedCalls -join ',')]") }
            $lockLogPath = Join-Path $Temp "$Name-lock-log.txt"
            $lockLog = $(if (Test-Path -LiteralPath $lockLogPath) { @(Get-Content -LiteralPath $lockLogPath) } else { @() })
            if (($lockLog -join ',') -cne ($ExpectedLockLog -join ',')) { $problems.Add("lock log [$($lockLog -join ',')], expected [$($ExpectedLockLog -join ',')]") }
            if (Test-Path -LiteralPath (Join-Path $Temp "$Name-fake.lock")) { $problems.Add('the fake lock file still exists') }
            return $problems.ToArray()
        }
        $idleEventsOf = {
            param($Run)
            $last = [string]$Run.Child.Lines[-1]
            $match = [regex]::Match($last, '^LIVE-RUN (?:green|red|could-not-run) (.+)$')
            if (-not $match.Success) { return @() }
            return @([System.IO.File]::ReadAllLines((Join-Path (Split-Path -Parent $match.Groups[1].Value) 'run.jsonl')) | Where-Object { $_.Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json })
        }

        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $name = 'pipeline-busy-before-first-item'
        $run = Invoke-PipelineChild -Temp $Temp -Name $name -Items $idleItems -IdleSpec @{ decisions = @(@{ DisplayRequired = $true }); lock = (& $idleLockOf $name) }
        $problems = @(& $idleProblemsOf $name $run 'could-not-run' @{ 'check-fake-a#1' = 'could-not-run'; 'check-fake-b#1' = 'could-not-run' } @{ 'check-fake-a#1' = 'busy'; 'check-fake-b#1' = 'busy' } @('check-fake-a#1', 'check-fake-b#1') 0 @() @())
        $idleEvents = @(& $idleEventsOf $run | Where-Object { $_.event -ceq 'idleVerdict' })
        if ($idleEvents.Count -ne 1 -or $idleEvents[0].phase -cne 'before-first-item' -or $idleEvents[0].idle -ne $false) { $problems += "idleVerdict events in run.jsonl: $($idleEvents.Count)" }
        Add-LiveRunCase $name ($problems.Count -eq 0) (($problems -join "`n") + "`nlines [$($run.Child.Lines -join ' | ')]")

        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $name = 'pipeline-busy-between-items'
        $run = Invoke-PipelineChild -Temp $Temp -Name $name -Items $idleItems -IdleSpec @{ decisions = @($null, @{ DisplayRequired = $true }); lock = (& $idleLockOf $name) }
        $problems = @(& $idleProblemsOf $name $run 'could-not-run' @{ 'check-fake-a#1' = 'pass'; 'check-fake-b#1' = 'could-not-run' } @{ 'check-fake-b#1' = 'busy' } @('check-fake-b#1') 1 @('check-fake-a') @('acquire', 'release'))
        $idleEvents = @(& $idleEventsOf $run | Where-Object { $_.event -ceq 'idleVerdict' })
        if (($idleEvents | ForEach-Object { $_.phase }) -join ',' -cne 'before-first-item,during-item,between-items') { $problems += "idleVerdict phases [$((($idleEvents | ForEach-Object { $_.phase }) -join ','))]" }
        Add-LiveRunCase $name ($problems.Count -eq 0) (($problems -join "`n") + "`nlines [$($run.Child.Lines -join ' | ')]")

        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $name = 'pipeline-real-input-during-item'
        $run = Invoke-PipelineChild -Temp $Temp -Name $name -Items $idleItems -IdleSpec @{ input = @(, @(@{ kind = 'keyboard'; flags = 0 })); lock = (& $idleLockOf $name) }
        $problems = @(& $idleProblemsOf $name $run 'could-not-run' @{ 'check-fake-a#1' = 'could-not-run'; 'check-fake-b#1' = 'could-not-run' } @{ 'check-fake-a#1' = 'user-returned'; 'check-fake-b#1' = 'user-returned' } @('check-fake-a#1', 'check-fake-b#1') 1 @('check-fake-a') @('acquire', 'release'))
        $idleEvents = @(& $idleEventsOf $run | Where-Object { $_.event -ceq 'idleVerdict' -and $_.phase -ceq 'during-item' })
        if ($idleEvents.Count -ne 1 -or $idleEvents[0].reason -cne 'user-returned' -or $idleEvents[0].realInput -ne 1) { $problems += "during-item events in run.jsonl: $($idleEvents.Count)" }
        Add-LiveRunCase $name ($problems.Count -eq 0) (($problems -join "`n") + "`nlines [$($run.Child.Lines -join ' | ')]")

        Remove-Item -LiteralPath $counter -Force -ErrorAction SilentlyContinue
        $name = 'pipeline-injected-input-during-item'
        $run = Invoke-PipelineChild -Temp $Temp -Name $name -Items $idleItems -IdleSpec @{ input = @(, @(@{ kind = 'keyboard'; flags = 16 }, @{ kind = 'mouse'; flags = 1 })); lock = (& $idleLockOf $name) }
        $problems = @(& $idleProblemsOf $name $run 'green' @{ 'check-fake-a#1' = 'pass'; 'check-fake-b#1' = 'pass' } @{} @() 2 @('check-fake-a', 'check-fake-b') @('acquire', 'release'))
        $idleEvents = @(& $idleEventsOf $run | Where-Object { $_.event -ceq 'idleVerdict' -and $_.phase -ceq 'during-item' })
        if ($idleEvents.Count -ne 2 -or $idleEvents[0].injectedInput -ne 2 -or $idleEvents[0].realInput -ne 0) { $problems += "during-item events in run.jsonl: $($idleEvents.Count)" }
        Add-LiveRunCase $name ($problems.Count -eq 0) (($problems -join "`n") + "`nlines [$($run.Child.Lines -join ' | ')]")
        # The real lock seam (ticket 6.12) in the child process with -TestPipeline -IdleFakePath and `lock = @{ path; real = $true }`: the fake check is a child process of the run. STEP 1: the variable
        # holds the pid of the script, the record names the same pid, and Get-ForegroundLockState with -OwnerPid 0 gives `own`. STEP 2: a grandchild of the same edition that the check starts with no
        # variable sees `held`, and its Wait-ForegroundLock gives the reason `foreground.lock still held`. The lock path and the module path reach the check as the variables LIVE_RUN_FAKE_LOCK and
        # LIVE_RUN_FAKE_MODULE of this process (the pipeline starts the check without arguments here); the lock is in the temp folder (guard 5.10).
        $lockCheck = @'
param()
$ErrorActionPreference = 'Stop'
Import-Module $env:LIVE_RUN_FAKE_MODULE -Force -DisableNameChecking
$lock = $env:LIVE_RUN_FAKE_LOCK
$owner = $env:MS_FOREGROUND_LOCK_OWNER
$record = $null
try { $record = Get-Content -LiteralPath $lock -Raw | ConvertFrom-Json } catch { }
$recordPid = if ($null -ne $record) { [string]$record.pid } else { '' }
$state = Get-ForegroundLockState -Path $lock -OwnerPid 0
"detail: variable [$owner] record pid [$recordPid] state [$state]"
if ($owner -ceq $recordPid -and $recordPid -cmatch '^[1-9][0-9]*$' -and $state -ceq 'own') { 'STEP 1 PASS' } else { 'STEP 1 FAIL' }
Remove-Item -LiteralPath Env:\MS_FOREGROUND_LOCK_OWNER -ErrorAction SilentlyContinue
$command = "Import-Module '" + $env:LIVE_RUN_FAKE_MODULE + "' -Force -DisableNameChecking; Get-ForegroundLockState -Path '" + $lock + "' -OwnerPid 0; Wait-ForegroundLock -LockPath '" + $lock + "' -LockWaitMinutes 0 6>`$null"
$saved = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
$lines = @(& (Get-Process -Id $PID).Path -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command $command 2>&1 | ForEach-Object { ([string]$_).Trim() } | Where-Object { $_.Length -gt 0 })
$ErrorActionPreference = $saved
"detail: grandchild [$($lines -join '|')]"
if ($lines.Count -eq 2 -and $lines[0] -ceq 'held' -and $lines[1] -clike 'foreground.lock still held*') { 'STEP 2 PASS' } else { 'STEP 2 FAIL' }
exit 0
'@
        [System.IO.File]::WriteAllText((Join-Path $toolsDir 'check-fake-lock.ps1'), $lockCheck)
        $lockRunPath = Join-Path $Temp 'pipeline-real-lock-fake.lock'
        $lockRun = 'tools/check-fake-lock.ps1'
        $savedLock = $env:LIVE_RUN_FAKE_LOCK
        $savedModule = $env:LIVE_RUN_FAKE_MODULE
        $env:LIVE_RUN_FAKE_LOCK = $lockRunPath
        $env:LIVE_RUN_FAKE_MODULE = Join-Path $PSScriptRoot 'MediaStation.Checks.psm1'
        try {
            $name = 'pipeline-real-lock-child-sees-own'
            $run = Invoke-PipelineChild -Temp $Temp -Name $name -Items @((New-FakeItem 'check-fake-lock#1' -Run $lockRun), (New-FakeItem 'check-fake-lock#2' -Run $lockRun)) -IdleSpec @{ lock = @{ path = $lockRunPath; real = $true } }
            $problems = @(Get-PipelineProblems -Run $run -Verdict 'green' -Results @{ 'check-fake-lock#1' = 'pass'; 'check-fake-lock#2' = 'pass' } -Reasons @{} -StoppedIds @() -InvocationEvents 1)
            if (Test-Path -LiteralPath $lockRunPath) { $problems += 'the lock file is still there after the run' }
            $lockEvents = @(& $idleEventsOf $run | Where-Object { $_.event -ceq 'lock' })
            if ((($lockEvents | ForEach-Object { "$($_.action):$($_.ok)" }) -join ',') -cne 'acquire:True,release:True') { $problems += "lock events [$((($lockEvents | ForEach-Object { "$($_.action):$($_.ok)" }) -join ','))]" }
            if ($null -ne $env:MS_FOREGROUND_LOCK_OWNER) { $problems += 'the variable is set in the process of the self-test' }
            Add-LiveRunCase $name ($problems.Count -eq 0) (($problems -join "`n") + "`nlines [$($run.Child.Lines -join ' | ')]")
        }
        finally { $env:LIVE_RUN_FAKE_LOCK = $savedLock; $env:LIVE_RUN_FAKE_MODULE = $savedModule }
    }
    finally { $env:LIVE_RUN_FAKE_COUNT = $savedCount }
}

function Get-Win32HookLayoutType {
    # The oracle of input-hook-flags-offsets-match-win32 (ticket backlog-43): the two structures of the low-level hooks as winuser.h defines them (sequential layout), compiled once per process
    # (C# 5 syntax; Windows PowerShell 5.1 compiles it). Returns @{ KBDLLHOOKSTRUCT = <type>; MSLLHOOKSTRUCT = <type> }. It installs nothing.
    if (-not ('MediaStationLiveRunSelfTest.KBDLLHOOKSTRUCT' -as [type])) {
        Add-Type -Language CSharp -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

namespace MediaStationLiveRunSelfTest
{
    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT { public uint vkCode; public uint scanCode; public uint flags; public uint time; public UIntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int x; public int y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData; public uint flags; public uint time; public UIntPtr dwExtraInfo; }
}
'@
    }
    return @{ KBDLLHOOKSTRUCT = ('MediaStationLiveRunSelfTest.KBDLLHOOKSTRUCT' -as [type]); MSLLHOOKSTRUCT = ('MediaStationLiveRunSelfTest.MSLLHOOKSTRUCT' -as [type]) }
}

function Add-IdleCase {
    # One case of the idle part: -Body returns the list of problems (an empty list is a pass); an exception of the body is a problem, never the end of the self-test.
    param([string]$Name, [scriptblock]$Body)
    $problems = @()
    try { $problems = @(& $Body) }
    catch { $problems = @("exception: $($_.Exception.Message) at $($_.InvocationInfo.ScriptLineNumber): $($_.InvocationInfo.Line.Trim())") }
    Add-LiveRunCase $Name ($problems.Count -eq 0) ($problems -join '; ')
}

function New-FakeProbeSummary {
    # Test only (ticket 7.11): the seam -ProbeSummary on a fake answer. -Answer is a process ({ Lines; ExitCode; TimedOut; Stopped; Error }), a script block (param($Arguments), returns a process) or a string (the seam throws it);
    # the default answer is a healthy one (`done`, 7 nights, no alert, no toast). Each call adds { Arguments; ReportExists; LockExists } to $script:FakeSummaryCalls: whether the one run folder of -ReportRoot had its report.json,
    # and whether the file of the fake lock, -LockPath, was there at that moment. The list is made new by each call of this function.
    param([string]$ReportRoot, [string]$LockPath, $Answer = $null)
    $script:FakeSummaryCalls = New-Object System.Collections.ArrayList
    $script:FakeSummaryAnswer = $Answer
    $script:FakeSummaryReportRoot = $ReportRoot
    $script:FakeSummaryLockPath = $LockPath
    return {
        param([string[]]$Arguments)
        $reportExists = $false
        $dirs = @(Get-ChildItem -LiteralPath $script:FakeSummaryReportRoot -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -cmatch $script:LiveRunIdPattern })
        if ($dirs.Count -eq 1) { $reportExists = (Test-Path -LiteralPath (Join-Path $dirs[0].FullName 'report.json') -PathType Leaf) }
        [void]$script:FakeSummaryCalls.Add([pscustomobject]@{ Arguments = @($Arguments); ReportExists = $reportExists; LockExists = (Test-Path -LiteralPath $script:FakeSummaryLockPath) })
        $answer = $script:FakeSummaryAnswer
        if ($answer -is [scriptblock]) { return (& $answer $Arguments) }
        if ($answer -is [string]) { throw $answer }
        if ($null -ne $answer) { return $answer }
        $out = $(if (@($Arguments).Count -gt 0) { [string]@($Arguments)[-1] } else { '' })
        return (New-FakeProbeProcess -Json ([ordered]@{ result = 'done'; nights = 7; alert = 'none'; toast = 'none'; summaryPath = (Join-Path $out 'summary.json'); unreadable = @() }))
    }
}

function Invoke-FakePipeline {
    # Invoke-LiveRunPipeline in this process on the fake seams of -Spec (a hashtable, see New-LiveRunFakeSeams), a fake clock that steps 1 s, a fake invoker that counts its calls and prints
    # -Lines (by file name of the script; default `STEP 1 PASS`), and a fake lock (a file and a log in -Temp). -Drop names the seams that are left out. Returns Code, Lines, Err, Events, Report,
    # ById (item id -> `result reason`), Calls (the file names of the scripts that were started), LockLog, LockExists and RunDir.
    # -OnL5Call (ticket 6.16): a script block, param($Invocation), that runs at the start of each L5 call of the fake seam, before the seam itself (the cases of the gate mutex look at the mutex from a second process there).
    # Ticket 7.11: a probe run gets the seam of the summary, -ProbeSummary, or by default New-FakeProbeSummary on this run (-SummaryAnswer is its answer); -SummaryOut is the folder `--out`. The result has SummaryCalls
    # (the calls of that seam, see New-FakeProbeSummary).
    param([string]$Temp, [string]$Name, [object[]]$Items, $Spec = @{}, [hashtable]$Lines = @{}, [scriptblock]$Invoker = $null, [string[]]$Drop = @(), [scriptblock]$Clock = $null, [scriptblock]$OnL5Call = $null,
        [string]$Trigger = 'epic', [string]$Scope = 'epic-fake', [string]$Root = '', [scriptblock]$ProbeRunner = $null, [switch]$AllowLocked, [scriptblock]$ProbeSummary = $null, [string]$SummaryOut = '', $SummaryAnswer = $null)
    $reportRoot = Join-Path $Temp "reports-$Name"
    $lockPath = Join-Path $Temp "$Name-fake.lock"
    $lockLog = Join-Path $Temp "$Name-lock-log.txt"
    $full = @{}
    foreach ($key in @(Get-FakeKeys $Spec)) { $full[$key] = Get-LiveRunPropertyValue -Object $Spec -Name $key }
    $lockSpec = @{ path = $lockPath; log = $lockLog; refuse = $false; throws = $false }
    if ($full.ContainsKey('lock')) { foreach ($key in @(Get-FakeKeys $full['lock'])) { $lockSpec[$key] = Get-LiveRunPropertyValue -Object $full['lock'] -Name $key } }
    $full['lock'] = $lockSpec
    $seams = New-LiveRunFakeSeams -Spec $full
    foreach ($dropped in $Drop) { [void]$seams.Remove($dropped) }
    if ($null -ne $OnL5Call) {
        $script:FakeOnL5Call = $OnL5Call
        $script:FakeL5Inner = $seams['L5Invoker']
        $seams['L5Invoker'] = {
            param($Invocation, [string]$OutDir)
            & $script:FakeOnL5Call $Invocation
            return (& $script:FakeL5Inner $Invocation $OutDir)
        }
    }
    $script:FakeCalls = New-Object System.Collections.Generic.List[string]
    $script:FakeLines = $Lines
    $block = $Invoker
    if ($null -eq $block) {
        $block = {
            param([string]$ScriptPath, [string[]]$Arguments)
            $leaf = Split-Path -Leaf $ScriptPath
            $script:FakeCalls.Add($leaf)
            if ($script:FakeLines.ContainsKey($leaf)) { return @($script:FakeLines[$leaf]) }
            return @('STEP 1 PASS')
        }
    }
    # Ticket 7.7: a probe run (-Trigger probe -Scope '') gets its seam and the switch of the locked screen; -Root is the tree of the run (default -Temp).
    $probeArguments = @{}
    if ($null -ne $ProbeRunner) { $probeArguments['ProbeRunner'] = $ProbeRunner }
    if ($AllowLocked) { $probeArguments['AllowLocked'] = $true }
    # Ticket 7.11: the seam of the summary after a probe run. Another trigger gets none unless the call gives one (it must stay unused), and the calls of an earlier run are not this run's.
    if ($null -ne $ProbeSummary) { $probeArguments['ProbeSummary'] = $ProbeSummary }
    elseif ($Trigger -ceq 'probe') { $probeArguments['ProbeSummary'] = New-FakeProbeSummary -ReportRoot $reportRoot -LockPath $lockPath -Answer $SummaryAnswer }
    else { $script:FakeSummaryCalls = New-Object System.Collections.ArrayList }
    if ($SummaryOut.Length -gt 0) { $probeArguments['SummaryOut'] = $SummaryOut }
    $treeRoot = $(if ($Root.Length -gt 0) { $Root } else { $Temp })
    $script:FakeNow = [datetime]::new(2026, 12, 13, 10, 15, 0, [System.DateTimeKind]::Utc)
    $clock = $Clock
    if ($null -eq $clock) { $clock = { $script:FakeNow = $script:FakeNow.AddSeconds(1); return $script:FakeNow } }
    $machine = [pscustomobject]@{ computerName = 'FAKE-PC'; board = 'FAKE-BOARD'; model = 'FAKE-MODEL' }
    $savedConsoleError = [Console]::Error
    $caught = New-Object System.IO.StringWriter
    [Console]::SetError($caught)
    try { $out = @(Invoke-LiveRunPipeline -Items $Items -ExtraArguments @() -Root $treeRoot -ReportRoot $reportRoot -Trigger $Trigger -Scope $Scope -Invoker $block -Clock $clock -Machine $machine -Sha $null @probeArguments @seams 6>&1) }
    finally { [Console]::SetError($savedConsoleError) }
    $codes = @($out | Where-Object { $_ -is [int] })
    $outLines = @($out | Where-Object { $_ -isnot [int] } | ForEach-Object { [string]$_ })
    $events = @()
    $report = $null
    $runDir = ''
    $dirs = @(Get-ChildItem -LiteralPath $reportRoot -Directory -ErrorAction SilentlyContinue)
    if ($dirs.Count -eq 1) {
        $runDir = $dirs[0].FullName
        $events = @([System.IO.File]::ReadAllLines((Join-Path $runDir 'run.jsonl')) | Where-Object { $_.Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json })
        $reportPath = Join-Path $runDir 'report.json'
        if (Test-Path -LiteralPath $reportPath -PathType Leaf) { $report = Get-Content -LiteralPath $reportPath -Raw -Encoding UTF8 | ConvertFrom-Json }
    }
    $byId = @{}
    if ($null -ne $report) { foreach ($item in @($report.items)) { $byId[[string]$item.id] = ("$($item.result) $($item.reason)").Trim() } }
    return [pscustomobject]@{
        Code = $(if ($codes.Count -eq 1) { $codes[0] } else { -1 }); Lines = $outLines; Err = $caught.ToString(); Events = $events; Report = $report; ById = $byId; Calls = @($script:FakeCalls); SummaryCalls = @($script:FakeSummaryCalls)
        LockLog = $(if (Test-Path -LiteralPath $lockLog) { @(Get-Content -LiteralPath $lockLog) } else { @() }); LockExists = (Test-Path -LiteralPath $lockPath); RunDir = $runDir
    }
}

function Get-FakeEvents {
    param($Run, [string]$Name)
    # A caller that counts the events wraps the call in @(): Windows PowerShell 5.1 has no `.Count` on one object of type PSCustomObject.
    return @($Run.Events | Where-Object { $_.event -ceq $Name })
}

function Get-FakeEventNames {
    param($Event)
    return (@($Event.PSObject.Properties.Name) -join ',')
}

function Invoke-IdleRuleCases {
    # The rules of idle.ps1 and the idle flow of Invoke-LiveRunPipeline (ticket 6.11) on fake facts, fake input events and a fake lock, in this process: no hook, no real fact, no child process.
    # The temp folder is this function's own and goes in `finally`; -BreakRule runs these cases too.
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-idle-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $temp -Force)
    try {
        $a = 'tools/check-fake-a.ps1'
        $b = 'tools/check-fake-b.ps1'
        $keyA = $a
        $keyB = $b
        $itemA = New-FakeItem 'check-fake-a#1' -Run $a
        $itemB = New-FakeItem 'check-fake-b#1' -Run $b
        $two = @($itemA, $itemB)
        $t0 = [datetime]::new(2026, 12, 13, 10, 0, 0, [System.DateTimeKind]::Utc)
        $adFields = 'phase,next,idle,result,reason,reasons,inputIdleS,notificationState,xinput,displayRequired,processes,thresholdS,error'

        Add-IdleCase 'input-event-flags' {
            $p = New-Object System.Collections.Generic.List[string]
            $table = @(@('keyboard', 0x10, $true), @('keyboard', 0x12, $true), @('keyboard', 0x00, $false), @('keyboard', 0x01, $false),
                @('mouse', 0x01, $true), @('mouse', 0x03, $true), @('mouse', 0x00, $false), @('mouse', 0x10, $false), @('joystick', 0x10, $false), @('joystick', 0x01, $false))
            foreach ($row in $table) {
                $e = ConvertTo-LiveRunInputEvent -Kind $row[0] -Flags $row[1]
                if ($e.Injected -isnot [bool] -or $e.Injected -ne $row[2]) { $p.Add("$($row[0]) flags $($row[1]) gave injected [$($e.Injected)], expected $($row[2])") }
            }
            if ((ConvertTo-LiveRunInputEvent -Kind 'keyboard').Injected -ne $false) { $p.Add('no flags is not real') }
            if ((ConvertTo-LiveRunInputEvent -Kind 'mouse' -Flags 'x').Injected -ne $false) { $p.Add('flags that cannot be read are not real') }
            if ((ConvertTo-LiveRunInputEvent -Kind '' -Flags 0x11).Injected -ne $false) { $p.Add('an empty kind is not real') }
            $p.ToArray()
        }

        # REQ-02 (ticket backlog-43, DW-515): the bits of ConvertTo-LiveRunInputEvent are the Win32 values LLKHF_INJECTED (0x10, KBDLLHOOKSTRUCT.flags) and LLMHF_INJECTED (0x01,
        # MSLLHOOKSTRUCT.flags), written here from the Microsoft documentation, not read from idle.ps1. The Win32 bit alone is injected; every other bit is not.
        Add-IdleCase 'input-event-injected-bits-match-win32' {
            $p = New-Object System.Collections.Generic.List[string]
            $llkhfInjected = [uint32]0x10
            $llmhfInjected = [uint32]0x01
            foreach ($row in @(@('keyboard', $llkhfInjected), @('mouse', $llmhfInjected))) {
                $bit = [uint32]$row[1]
                $others = [uint32]([uint32]::MaxValue -bxor $bit)
                $withBit = ConvertTo-LiveRunInputEvent -Kind $row[0] -Flags $bit
                if ($withBit.Injected -isnot [bool] -or $withBit.Injected -ne $true) { $p.Add("$($row[0]) flags 0x$($bit.ToString('X')) (the Win32 bit) gave injected [$($withBit.Injected)], expected True") }
                $withOthers = ConvertTo-LiveRunInputEvent -Kind $row[0] -Flags $others
                if ($withOthers.Injected -isnot [bool] -or $withOthers.Injected -ne $false) { $p.Add("$($row[0]) flags 0x$($others.ToString('X')) (every bit but the Win32 bit) gave injected [$($withOthers.Injected)], expected False") }
            }
            $p.ToArray()
        }

        Add-IdleCase 'input-verdict-real-and-injected' {
            $p = New-Object System.Collections.Generic.List[string]
            $ev = { param([string]$Kind, $Flags) return (ConvertTo-LiveRunInputEvent -Kind $Kind -Flags $Flags) }
            $onlyInjected = Get-LiveRunInputVerdict -Events @((& $ev 'keyboard' 0x10), (& $ev 'mouse' 0x01))
            if ($onlyInjected.RealInput -or $onlyInjected.Real -ne 0 -or $onlyInjected.Injected -ne 2 -or $null -ne $onlyInjected.First) { $p.Add("only injected: real [$($onlyInjected.RealInput)] $($onlyInjected.Real), injected $($onlyInjected.Injected)") }
            $mixed = Get-LiveRunInputVerdict -Events @((& $ev 'keyboard' 0x10), (& $ev 'keyboard' 0), (& $ev 'mouse' 0))
            if (-not $mixed.RealInput -or $mixed.Real -ne 2 -or $mixed.Injected -ne 1 -or $mixed.First.Kind -cne 'keyboard' -or $mixed.First.Flags -ne 0) { $p.Add("mixed: real [$($mixed.RealInput)] $($mixed.Real), injected $($mixed.Injected), first $($mixed.First.Kind)") }
            $none = Get-LiveRunInputVerdict -Events @()
            if ($none.RealInput -or $none.Real -ne 0 -or $none.Injected -ne 0) { $p.Add('no event is real input') }
            $unknown = Get-LiveRunInputVerdict -Events @([pscustomobject]@{ Kind = 'keyboard'; Flags = 0x10 }, [pscustomobject]@{ Kind = 'mouse'; Injected = 'yes' }, $null)
            if (-not $unknown.RealInput -or $unknown.Real -ne 3) { $p.Add("an event with no bool flag is not real: $($unknown.Real)") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-between-threshold-since-end' {
            $p = New-Object System.Collections.Generic.List[string]
            $at = { param([double]$Seconds) return [DateTimeOffset]::new($t0).AddSeconds($Seconds) }
            $expected = @(@(60, 60), @(60.9, 60), @(0, 0), @(-5, 0), @(1, 1), @(3600, 3600))
            foreach ($row in $expected) {
                $got = Get-LiveRunBetweenThreshold -InputReadAt (& $at $row[0]) -PreviousEndedAt $t0
                if ($got -ne $row[1]) { $p.Add("read at end + $($row[0]) s gave $got, expected $($row[1])") }
            }
            if ((Get-LiveRunBetweenThreshold -InputReadAt $null -PreviousEndedAt $t0) -ne 0 -or (Get-LiveRunBetweenThreshold -InputReadAt (& $at 60) -PreviousEndedAt $null) -ne 0) { $p.Add('a missing time is not 0') }
            $seams = New-LiveRunFakeSeams -Spec @{ decisions = @($null, @{ InputIdleS = 70 }, @{ InputIdleS = 50 }, @{ inputReadAfterEndS = $null }, @{ InputIdleS = 70; LockState = 'held' }) }
            $decide = { param([int]$Index, [string]$Phase = 'between-items') return (Invoke-LiveRunIdleDecision -Facts $seams.IdleFacts -Config $seams.IdleConfig -Phase $Phase -PreviousEndedAt $t0 -Next $keyB -Index $Index) }
            $since = & $decide 1
            if (-not $since.Idle -or $since.Data.thresholdS -ne 60) { $p.Add("70 s of idle after 60 s: idle [$($since.Idle)], threshold [$($since.Data.thresholdS)], reasons [$($since.Verdict.reasons -join ',')]") }
            $after = & $decide 2
            if ($after.Idle -or $after.Verdict.reasons -cnotcontains 'input' -or $after.Data.thresholdS -ne 60) { $p.Add("50 s of idle after 60 s: idle [$($after.Idle)], reasons [$($after.Verdict.reasons -join ',')]") }
            $unreadable = & $decide 3
            if ($unreadable.Idle -or $unreadable.Verdict.reasons -cnotcontains 'input:unreadable' -or $unreadable.Data.thresholdS -ne 0) { $p.Add("no InputReadAt: reasons [$($unreadable.Verdict.reasons -join ',')], threshold [$($unreadable.Data.thresholdS)]") }
            $held = & $decide 4
            if (-not $held.Idle) { $p.Add("the lock signal counted between items: reasons [$($held.Verdict.reasons -join ',')]") }
            $first = & $decide 4 'before-first-item'
            if ($first.Idle -or $first.Verdict.reasons -cnotcontains 'lock' -or $first.Data.thresholdS -ne 1800) { $p.Add("before the first item: idle [$($first.Idle)], reasons [$($first.Verdict.reasons -join ',')], threshold [$($first.Data.thresholdS)]") }
            $run = Invoke-FakePipeline -Temp $temp -Name 'threshold' -Items $two -Spec @{ decisions = @($null, @{ InputIdleS = 70; inputReadAfterEndS = 60 }) }
            if ($run.Calls.Count -ne 2 -or $run.Code -ne 0) { $p.Add("pipeline: calls [$($run.Calls -join ',')], exit $($run.Code), 70 s of idle 60 s after the end must let the second invocation run") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-decision-error-is-busy' {
            $p = New-Object System.Collections.Generic.List[string]
            $throwing = { param($Context) throw 'cannot read the facts' }
            $d = Invoke-LiveRunIdleDecision -Facts $throwing -Config $null -Phase 'before-first-item' -Next $keyA
            if ($d.Idle -or $d.Result -cne 'busy' -or $d.Reason -cne 'busy' -or $d.Verdict.reasons -cnotcontains 'idle-check:error' -or $d.Data.error -cne 'cannot read the facts') { $p.Add("a seam that throws: idle [$($d.Idle)] $($d.Result) $($d.Reason) [$($d.Verdict.reasons -join ',')] error [$($d.Data.error)]") }
            $between = Invoke-LiveRunIdleDecision -Facts $throwing -Config $null -Phase 'between-items' -PreviousEndedAt $t0 -Next $keyB -Index 1
            if ($between.Idle -or $between.Data.phase -cne 'between-items' -or $between.Verdict.reasons -cnotcontains 'idle-check:error') { $p.Add('a seam that throws between items is not busy') }
            $seams = New-LiveRunFakeSeams -Spec @{ config = $null }
            $noConfig = Invoke-LiveRunIdleDecision -Facts $seams.IdleFacts -Config $seams.IdleConfig -Phase 'before-first-item' -Next $keyA
            if ($noConfig.Idle -or $noConfig.Verdict.reasons -cnotcontains 'config') { $p.Add("a missing config: idle [$($noConfig.Idle)] [$($noConfig.Verdict.reasons -join ',')]") }
            $run = Invoke-FakePipeline -Temp $temp -Name 'decision-error' -Items $two -Spec @{ decisions = @(@{ throw = 'boom' }) }
            $events = @(Get-FakeEvents $run 'idleVerdict')
            if ($run.Code -ne 2 -or $run.Calls.Count -ne 0 -or $run.ById['check-fake-a#1'] -cne 'could-not-run busy' -or $events.Count -ne 1 -or [string]$events[0].error -cne 'boom' -or @($events[0].reasons) -cnotcontains 'idle-check:error') {
                $p.Add("pipeline: exit $($run.Code), calls $($run.Calls.Count), a [$($run.ById['check-fake-a#1'])], events $($events.Count)")
            }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-all-idle' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'all-idle' -Items $two
            if ($run.Code -ne 0) { $p.Add("exit $($run.Code), expected 0 [$($run.Err)]") }
            if (($run.Calls -join ',') -cne 'check-fake-a.ps1,check-fake-b.ps1') { $p.Add("calls [$($run.Calls -join ',')]") }
            if ($run.ById['check-fake-a#1'] -cne 'pass' -or $run.ById['check-fake-b#1'] -cne 'pass') { $p.Add("results [$($run.ById.Values -join ',')]") }
            if (($run.LockLog -join ',') -cne 'acquire,release' -or $run.LockExists) { $p.Add("lock log [$($run.LockLog -join ',')], file exists [$($run.LockExists)]") }
            $phases = (@(Get-FakeEvents $run 'idleVerdict') | ForEach-Object { $_.phase }) -join ','
            if ($phases -cne 'before-first-item,during-item,between-items,during-item') { $p.Add("idleVerdict phases [$phases]") }
            $locks = @(Get-FakeEvents $run 'lock')
            if (($locks | ForEach-Object { "$($_.action):$($_.ok)" }) -join ',' -cne 'acquire:True,release:True') { $p.Add("lock events [$(($locks | ForEach-Object { "$($_.action):$($_.ok)" }) -join ',')]") }
            if ((@(Get-FakeEvents $run 'stop')).Count -ne 0) { $p.Add('a stop event in a run that did not stop') }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-busy-before-first-item' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'busy-first' -Items $two -Spec @{ decisions = @(@{ DisplayRequired = $true }) }
            if ($run.Code -ne 2) { $p.Add("exit $($run.Code), expected 2") }
            if ($run.Calls.Count -ne 0) { $p.Add("calls [$($run.Calls -join ',')], expected none") }
            if ($run.LockLog.Count -ne 0 -or $run.LockExists) { $p.Add("the lock was taken: [$($run.LockLog -join ',')]") }
            if ($run.ById['check-fake-a#1'] -cne 'could-not-run busy' -or $run.ById['check-fake-b#1'] -cne 'could-not-run busy') { $p.Add("results a [$($run.ById['check-fake-a#1'])] b [$($run.ById['check-fake-b#1'])]") }
            if ($null -eq $run.Report -or $run.Report.verdict -cne 'could-not-run') { $p.Add('the verdict is not could-not-run') }
            if ($run.Lines.Count -eq 0 -or $run.Lines[-1] -cne "LIVE-RUN could-not-run $($run.RunDir)\report.json") { $p.Add("last line [$(if ($run.Lines.Count -gt 0) { $run.Lines[-1] })]") }
            $events = @(Get-FakeEvents $run 'idleVerdict')
            if ($events.Count -ne 1 -or $events[0].phase -cne 'before-first-item' -or $events[0].idle -ne $false -or $events[0].displayRequired -ne $true) { $p.Add("idleVerdict events: $($events.Count)") }
            $stop = @(Get-FakeEvents $run 'stop')
            if ($stop.Count -ne 1 -or $stop[0].phase -cne 'before-first-item' -or $stop[0].reason -cne 'busy' -or @($stop[0].keys).Count -ne 2) { $p.Add("stop events: $($stop.Count)") }
            if ((@(Get-FakeEvents $run 'lock')).Count -ne 0) { $p.Add('a lock event') }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-locked-before-first-item' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'locked-first' -Items $two -Spec @{ decisions = @(@{ NotificationState = 1 }) }
            if ($run.Code -ne 2 -or $run.Calls.Count -ne 0 -or $run.LockLog.Count -ne 0) { $p.Add("exit $($run.Code), calls $($run.Calls.Count), lock log [$($run.LockLog -join ',')]") }
            if ($run.ById['check-fake-a#1'] -cne 'could-not-run locked' -or $run.ById['check-fake-b#1'] -cne 'could-not-run locked') { $p.Add("results a [$($run.ById['check-fake-a#1'])] b [$($run.ById['check-fake-b#1'])]") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-lock-signal-before-first-item' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'lock-signal-first' -Items $two -Spec @{ decisions = @(@{ LockState = 'held' }) }
            $events = @(Get-FakeEvents $run 'idleVerdict')
            if ($run.Code -ne 2 -or $run.Calls.Count -ne 0 -or $run.LockLog.Count -ne 0) { $p.Add("exit $($run.Code), calls $($run.Calls.Count), lock log [$($run.LockLog -join ',')]") }
            if ($run.ById['check-fake-a#1'] -cne 'could-not-run busy') { $p.Add("result of a [$($run.ById['check-fake-a#1'])]") }
            if ($events.Count -ne 1 -or @($events[0].reasons) -cnotcontains 'lock') { $p.Add("the event does not name the lock: [$(@($events[0].reasons) -join ',')]") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-lock-refused' {
            $p = New-Object System.Collections.Generic.List[string]
            foreach ($mode in @('refuse', 'throws')) {
                $run = Invoke-FakePipeline -Temp $temp -Name "lock-$mode" -Items $two -Spec @{ lock = @{ $mode = $true } }
                $locks = @(Get-FakeEvents $run 'lock')
                if ($run.Code -ne 2 -or $run.Calls.Count -ne 0) { $p.Add("${mode}: exit $($run.Code), calls $($run.Calls.Count) [$($run.Err)]") }
                if ($run.ById['check-fake-a#1'] -cne 'could-not-run busy' -or $run.ById['check-fake-b#1'] -cne 'could-not-run busy') { $p.Add("${mode}: results a [$($run.ById['check-fake-a#1'])] b [$($run.ById['check-fake-b#1'])]") }
                if ($locks.Count -ne 1 -or $locks[0].action -cne 'acquire' -or $locks[0].ok -ne $false) { $p.Add("${mode}: lock events $($locks.Count)") }
                if ($mode -ceq 'throws' -and ($locks.Count -ne 1 -or [string]$locks[0].error -cnotmatch 'cannot be taken')) { $p.Add('the error of the lock seam is not in the event') }
                if (@($run.LockLog | Where-Object { $_ -ceq 'release' }).Count -ne 0 -or $run.LockExists -or $null -eq $run.Report) { $p.Add("${mode}: released [$($run.LockLog -join ',')] or no report") }
            }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-busy-between-items' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'busy-between' -Items $two -Spec @{ decisions = @($null, @{ DisplayRequired = $true }) }
            if ($run.Code -ne 2) { $p.Add("exit $($run.Code), expected 2") }
            if (($run.Calls -join ',') -cne 'check-fake-a.ps1') { $p.Add("calls [$($run.Calls -join ',')], expected only the first") }
            if ($run.ById['check-fake-a#1'] -cne 'pass' -or $run.ById['check-fake-b#1'] -cne 'could-not-run busy') { $p.Add("results a [$($run.ById['check-fake-a#1'])] b [$($run.ById['check-fake-b#1'])]") }
            if (($run.LockLog -join ',') -cne 'acquire,release' -or $run.LockExists) { $p.Add("lock log [$($run.LockLog -join ',')]") }
            $stop = @(Get-FakeEvents $run 'stop')
            if ($stop.Count -ne 1 -or $stop[0].phase -cne 'between-items' -or @($stop[0].keys).Count -ne 1 -or @($stop[0].keys)[0] -cne $keyB) { $p.Add("stop event: $($stop.Count)") }
            $red = Invoke-FakePipeline -Temp $temp -Name 'busy-between-fail' -Items $two -Spec @{ decisions = @($null, @{ DisplayRequired = $true }) } -Lines @{ 'check-fake-a.ps1' = @('STEP 1 FAIL') }
            if ($red.Code -ne 1 -or $red.ById['check-fake-a#1'] -cne 'fail' -or $red.ById['check-fake-b#1'] -cne 'could-not-run busy') { $p.Add("with a fail in the first: exit $($red.Code), a [$($red.ById['check-fake-a#1'])]") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-locked-between-items' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'locked-between' -Items $two -Spec @{ decisions = @($null, @{ NotificationState = 1 }) }
            if ($run.Code -ne 2 -or ($run.Calls -join ',') -cne 'check-fake-a.ps1' -or $run.ById['check-fake-b#1'] -cne 'could-not-run locked' -or ($run.LockLog -join ',') -cne 'acquire,release') {
                $p.Add("exit $($run.Code), calls [$($run.Calls -join ',')], b [$($run.ById['check-fake-b#1'])], lock [$($run.LockLog -join ',')]")
            }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-lock-signal-skipped-between-items' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'lock-between' -Items $two -Spec @{ decisions = @($null, @{ LockState = 'held' }) }
            if ($run.Code -ne 0 -or $run.Calls.Count -ne 2 -or $run.ById['check-fake-b#1'] -cne 'pass') { $p.Add("exit $($run.Code), calls [$($run.Calls -join ',')], b [$($run.ById['check-fake-b#1'])]") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-input-after-end-is-busy' {
            $p = New-Object System.Collections.Generic.List[string]
            $cases = @(
                @('after-end', @{ InputIdleS = 50; inputReadAfterEndS = 60 }, 'input', 60),
                @('no-read-time', @{ inputReadAfterEndS = $null }, 'input:unreadable', 0),
                @('read-before-end', @{ inputReadAfterEndS = -5 }, 'input:unreadable', 0))
            foreach ($case in $cases) {
                $run = Invoke-FakePipeline -Temp $temp -Name "input-$($case[0])" -Items $two -Spec @{ decisions = @($null, $case[1]) }
                $between = @(@(Get-FakeEvents $run 'idleVerdict') | Where-Object { $_.phase -ceq 'between-items' })
                if ($run.Code -ne 2 -or ($run.Calls -join ',') -cne 'check-fake-a.ps1' -or $run.ById['check-fake-b#1'] -cne 'could-not-run busy') { $p.Add("$($case[0]): exit $($run.Code), calls [$($run.Calls -join ',')], b [$($run.ById['check-fake-b#1'])]") }
                if ($between.Count -ne 1 -or @($between[0].reasons) -cnotcontains $case[2] -or $between[0].thresholdS -ne $case[3]) { $p.Add("$($case[0]): reasons [$(@($between[0].reasons) -join ',')], threshold [$($between[0].thresholdS)]") }
            }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-real-input-during-item' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'real-input' -Items $two -Spec @{ input = @(, @(@{ kind = 'keyboard'; flags = 0 })) } -Lines @{ 'check-fake-a.ps1' = @('STEP 1 FAIL') }
            if ($run.Code -ne 2) { $p.Add("exit $($run.Code), expected 2") }
            if (($run.Calls -join ',') -cne 'check-fake-a.ps1') { $p.Add("calls [$($run.Calls -join ',')], expected only the first") }
            if ($run.ById['check-fake-a#1'] -cne 'could-not-run user-returned' -or $run.ById['check-fake-b#1'] -cne 'could-not-run user-returned') { $p.Add("results a [$($run.ById['check-fake-a#1'])] b [$($run.ById['check-fake-b#1'])]") }
            if (($run.LockLog -join ',') -cne 'acquire,release' -or $run.LockExists) { $p.Add("lock log [$($run.LockLog -join ',')]") }
            $during = @(@(Get-FakeEvents $run 'idleVerdict') | Where-Object { $_.phase -ceq 'during-item' })
            if ($during.Count -ne 1 -or $during[0].result -cne 'could-not-run' -or $during[0].reason -cne 'user-returned' -or $during[0].realInput -ne 1 -or $during[0].firstRealInput.kind -cne 'keyboard') { $p.Add("during-item events: $($during.Count)") }
            $stop = @(Get-FakeEvents $run 'stop')
            if ($stop.Count -ne 1 -or $stop[0].phase -cne 'during-item' -or $stop[0].reason -cne 'user-returned' -or @($stop[0].keys).Count -ne 1 -or @($stop[0].keys)[0] -cne $keyB) { $p.Add("stop events: $($stop.Count)") }
            if ((@(Get-FakeEvents $run 'invocation')).Count -ne 1) { $p.Add('the first invocation has no invocation event') }
            $report = $run.Report
            $itemA2 = @($report.items | Where-Object { $_.id -ceq 'check-fake-a#1' })
            if ($itemA2.Count -ne 1 -or [string]$itemA2[0].evidence -cnotmatch 'real input during the invocation') { $p.Add("evidence of a [$($itemA2[0].evidence)]") }
            $itemB3 = @($report.items | Where-Object { $_.id -ceq 'check-fake-b#1' })
            if ($itemB3.Count -ne 1 -or [string]$itemB3[0].evidence -cne "${b}: not run, the run stopped (user-returned) at $a") { $p.Add("evidence of b [$($itemB3[0].evidence)], expected it to name the invocation that saw the input") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-injected-input-during-item' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'injected-input' -Items $two -Spec @{ input = @(, @(@{ kind = 'keyboard'; flags = 0x10 }, @{ kind = 'mouse'; flags = 0x01 })) }
            $during = @(@(Get-FakeEvents $run 'idleVerdict') | Where-Object { $_.phase -ceq 'during-item' })
            if ($run.Code -ne 0 -or $run.Calls.Count -ne 2) { $p.Add("exit $($run.Code), calls [$($run.Calls -join ',')]") }
            if ($run.ById['check-fake-a#1'] -cne 'pass' -or $run.ById['check-fake-b#1'] -cne 'pass') { $p.Add("results a [$($run.ById['check-fake-a#1'])] b [$($run.ById['check-fake-b#1'])]") }
            if ($during.Count -ne 2 -or $during[0].injectedInput -ne 2 -or $during[0].realInput -ne 0 -or $during[0].idle -ne $true -or $null -ne $during[0].firstRealInput) { $p.Add("during-item events: $($during.Count), injected [$($during[0].injectedInput)], real [$($during[0].realInput)]") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-watch-cannot-start' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'watch-fails' -Items $two -Spec @{ watchFails = @(1) }
            $during = @(@(Get-FakeEvents $run 'idleVerdict') | Where-Object { $_.phase -ceq 'during-item' })
            if ($run.Code -ne 2 -or ($run.Calls -join ',') -cne 'check-fake-a.ps1') { $p.Add("exit $($run.Code), calls [$($run.Calls -join ',')]") }
            if ($run.ById['check-fake-a#1'] -cne 'pass' -or $run.ById['check-fake-b#1'] -cne 'could-not-run busy') { $p.Add("results a [$($run.ById['check-fake-a#1'])] b [$($run.ById['check-fake-b#1'])]") }
            $failed = @($during | Where-Object { $_.invocation -ceq $keyB })
            if ($failed.Count -ne 1 -or @($failed[0].reasons) -cnotcontains 'input-hook:unreadable' -or [string]$failed[0].error -cnotmatch 'cannot start') { $p.Add("the event of the watch that cannot start: $($failed.Count)") }
            if (($run.LockLog -join ',') -cne 'acquire,release') { $p.Add("lock log [$($run.LockLog -join ',')]") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-no-invocation-no-decision' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'no-invocation' -Items @((New-FakeItem 'check-fake-b#1' -Run $b -NeedsPerson $true)) -Spec @{ decisions = @(@{ DisplayRequired = $true }) }
            if ($run.Code -ne 0 -or $run.Calls.Count -ne 0 -or $run.ById['check-fake-b#1'] -cne 'not-applicable needs-person') { $p.Add("exit $($run.Code), calls $($run.Calls.Count), b [$($run.ById['check-fake-b#1'])]") }
            if ((@(Get-FakeEvents $run 'idleVerdict')).Count -ne 0 -or (@(Get-FakeEvents $run 'lock')).Count -ne 0 -or (@(Get-FakeEvents $run 'stop')).Count -ne 0 -or $run.LockLog.Count -ne 0) { $p.Add('a decision, a lock or a stop for a run with no invocation') }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-bad-run-with-busy' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'bad-run-busy' -Items @($itemA, (New-FakeItem 'check-fake-c#1' -Run 'tools/check-fake-c.ps1 $x')) -Spec @{ decisions = @(@{ DisplayRequired = $true }) }
            if ($run.Code -ne 1 -or $run.Calls.Count -ne 0 -or $run.Report.verdict -cne 'red') { $p.Add("exit $($run.Code), calls $($run.Calls.Count)") }
            if ($run.ById['check-fake-c#1'] -cne 'fail bad-run' -or $run.ById['check-fake-a#1'] -cne 'could-not-run busy') { $p.Add("results c [$($run.ById['check-fake-c#1'])] a [$($run.ById['check-fake-a#1'])]") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-lock-released-on-error' {
            $p = New-Object System.Collections.Generic.List[string]
            $errorRoot = Join-Path $temp 'reports-lock-error'
            $breaker = {
                param([string]$ScriptPath, [string[]]$Arguments)
                $dir = (@(Get-ChildItem -LiteralPath $errorRoot -Directory))[0].FullName
                [void](New-Item -ItemType Directory -Path (Join-Path $dir 'report.json.tmp'))
                return @('STEP 1 PASS')
            }
            $run = Invoke-FakePipeline -Temp $temp -Name 'lock-error' -Items @($itemA) -Invoker $breaker
            if ($run.Code -ne 2 -or $run.Lines.Count -eq 0 -or $run.Lines[-1] -cne 'LIVE-RUN could-not-run none') { $p.Add("exit $($run.Code), last line [$(if ($run.Lines.Count -gt 0) { $run.Lines[-1] })]") }
            if (($run.LockLog -join ',') -cne 'acquire,release' -or $run.LockExists) { $p.Add("lock log [$($run.LockLog -join ',')]") }
            if ($run.Events.Count -eq 0 -or $run.Events[-1].event -cne 'error') { $p.Add('run.jsonl does not end with an error event') }
            if ($null -ne $run.Report) { $p.Add('report.json exists') }
            $p.ToArray()
        }

        Add-IdleCase 'idle-stopped-items-of-every-kind' {
            # Get-LiveRunItemResults -Stopped: an item with a `run`, a `covered` item with no `run` (it takes the invocations of its check), an `excluded` item and an item of an invocation that ran.
            $p = New-Object System.Collections.Generic.List[string]
            $items = @((New-FakeItem 'check-fake-a#1' -Run $a), (New-FakeItem 'check-fake-a#2' -Status 'covered'), (New-FakeItem 'check-fake-a#3' -Run $a -Excluded 'DW-1'), (New-FakeItem 'check-fake-b#1' -Run $b))
            $plan = Get-LiveRunPlan -Items $items
            $output = New-Object 'System.Collections.Specialized.OrderedDictionary'
            $output[$b] = @('STEP 1 PASS')
            $byId = { param($Results) $map = @{}; foreach ($r in $Results) { $map[$r.Id] = $r }; return $map }
            $notRun = & $byId @(Get-LiveRunItemResults -Items $items -Plan $plan -Output $output -Stopped @{ $a = [pscustomobject]@{ Reason = 'busy'; Ran = $false; Cause = '' } })
            foreach ($id in @('check-fake-a#1', 'check-fake-a#2', 'check-fake-a#3')) {
                if (-not $notRun.ContainsKey($id) -or $notRun[$id].Result -cne 'could-not-run' -or $notRun[$id].Reason -cne 'busy' -or $notRun[$id].Evidence -cne "${a}: not run, the run stopped (busy)") { $p.Add("not run, $id : [$($notRun[$id].Result) $($notRun[$id].Reason)] [$($notRun[$id].Evidence)]") }
            }
            if ($notRun['check-fake-b#1'].Result -cne 'pass') { $p.Add("an invocation that ran is $($notRun['check-fake-b#1'].Result)") }
            $saw = & $byId @(Get-LiveRunItemResults -Items $items -Plan $plan -Output $output -Stopped @{ $a = [pscustomobject]@{ Reason = 'user-returned'; Ran = $true; Cause = '' } })
            if ($saw['check-fake-a#1'].Reason -cne 'user-returned' -or $saw['check-fake-a#1'].Evidence -cne "${a}: real input during the invocation (user-returned)") { $p.Add("ran, real input: [$($saw['check-fake-a#1'].Reason)] [$($saw['check-fake-a#1'].Evidence)]") }
            $blind = & $byId @(Get-LiveRunItemResults -Items $items -Plan $plan -Output $output -Stopped @{ $a = [pscustomobject]@{ Reason = 'busy'; Ran = $true; Cause = '' } })
            if ($blind['check-fake-a#1'].Evidence -cnotmatch 'could not be watched \(busy\)') { $p.Add("ran, hook not read: [$($blind['check-fake-a#1'].Evidence)]") }
            $caused = & $byId @(Get-LiveRunItemResults -Items $items -Plan $plan -Output $output -Stopped @{ $a = [pscustomobject]@{ Reason = 'user-returned'; Ran = $false; Cause = $b } })
            if ($caused['check-fake-a#1'].Evidence -cne "${a}: not run, the run stopped (user-returned) at $b") { $p.Add("not run after real input: [$($caused['check-fake-a#1'].Evidence)]") }
            $plain = & $byId @(Get-LiveRunItemResults -Items $items -Plan $plan -Output $output)
            if ($plain['check-fake-a#1'].Reason -cne 'no-step-line') { $p.Add("with no -Stopped the item of an invocation with no output is [$($plain['check-fake-a#1'].Result) $($plain['check-fake-a#1'].Reason)]") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-watch-cannot-be-read' {
            # The invocation ran, but its input cannot be read: its lines are not trusted, the run stops, and the stop names the invocation.
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'watch-unreadable' -Items $two -Spec @{ stopFails = @(0) }
            $during = @(@(Get-FakeEvents $run 'idleVerdict') | Where-Object { $_.phase -ceq 'during-item' })
            if ($run.Code -ne 2 -or ($run.Calls -join ',') -cne 'check-fake-a.ps1') { $p.Add("exit $($run.Code), calls [$($run.Calls -join ',')]") }
            if ($run.ById['check-fake-a#1'] -cne 'could-not-run busy' -or $run.ById['check-fake-b#1'] -cne 'could-not-run busy') { $p.Add("results a [$($run.ById['check-fake-a#1'])] b [$($run.ById['check-fake-b#1'])]") }
            if ($during.Count -ne 1 -or @($during[0].reasons) -cnotcontains 'input-hook:unreadable' -or [string]$during[0].error -cnotmatch 'cannot be read') { $p.Add("during-item events: $($during.Count)") }
            if (@(Get-FakeEvents $run 'invocation').Count -ne 1) { $p.Add('the invocation has no invocation event') }
            $stop = @(Get-FakeEvents $run 'stop')
            if ($stop.Count -ne 1 -or $stop[0].phase -cne 'during-item' -or @($stop[0].keys).Count -ne 1 -or @($stop[0].keys)[0] -cne $keyB) { $p.Add("stop events: $($stop.Count)") }
            $itemA2 = @($run.Report.items | Where-Object { $_.id -ceq 'check-fake-a#1' })
            $itemB2 = @($run.Report.items | Where-Object { $_.id -ceq 'check-fake-b#1' })
            if ($itemA2.Count -ne 1 -or [string]$itemA2[0].evidence -cnotmatch 'could not be watched' -or [string]$itemB2[0].evidence -cne "${b}: not run, the run stopped (busy) at $a") { $p.Add("evidence a [$($itemA2[0].evidence)] b [$($itemB2[0].evidence)]") }
            if (($run.LockLog -join ',') -cne 'acquire,release') { $p.Add("lock log [$($run.LockLog -join ',')]") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-lock-and-hook-released-on-error-in-loop' {
            # A failure of the script inside the loop, with the watch started and the lock held (the clock throws as soon as the watch runs): the `finally` stops the watch and releases the lock.
            $p = New-Object System.Collections.Generic.List[string]
            $failingClock = {
                if ($script:LiveRunFakeSeam.Current -ge 0) { throw 'the clock failed while the watch ran' }
                $script:FakeNow = $script:FakeNow.AddSeconds(1)
                return $script:FakeNow
            }
            $run = Invoke-FakePipeline -Temp $temp -Name 'loop-error' -Items $two -Clock $failingClock
            if ($run.Code -ne 2 -or $run.Lines.Count -eq 0 -or $run.Lines[-1] -cne 'LIVE-RUN could-not-run none') { $p.Add("exit $($run.Code), last line [$(if ($run.Lines.Count -gt 0) { $run.Lines[-1] })]") }
            if (($run.LockLog -join ',') -cne 'acquire,release' -or $run.LockExists) { $p.Add("lock log [$($run.LockLog -join ',')]") }
            if ($script:LiveRunFakeSeam.Started -ne 0 -or $script:LiveRunFakeSeam.Current -ne -1) { $p.Add("the watch: started $($script:LiveRunFakeSeam.Started) times, running [$($script:LiveRunFakeSeam.Current)]") }
            if ($run.Calls.Count -ne 0 -or $run.Events.Count -eq 0 -or $run.Events[-1].event -cne 'error' -or $null -ne $run.Report) { $p.Add("calls $($run.Calls.Count), last event [$(if ($run.Events.Count -gt 0) { $run.Events[-1].event })], report [$($null -ne $run.Report)]") }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-seams-are-required' {
            $p = New-Object System.Collections.Generic.List[string]
            foreach ($drop in @(@('IdleFacts', 'IdleConfig', 'InputWatch', 'Lock', 'L5Invoker', 'GateMutexName'), @('InputWatch'), @('IdleFacts'), @('L5Invoker'), @('GateMutexName'))) {
                $run = Invoke-FakePipeline -Temp $temp -Name "no-seam-$($drop -join '-')" -Items $two -Drop $drop
                if ($run.Code -ne 2 -or $run.Calls.Count -ne 0 -or $run.Lines.Count -eq 0 -or $run.Lines[-1] -cne 'LIVE-RUN could-not-run none' -or $run.Err -cnotmatch '^live-run: the pipeline needs -') { $p.Add("without [$($drop -join ',')]: exit $($run.Code), calls $($run.Calls.Count), err [$($run.Err.Trim())]") }
            }
            $p.ToArray()
        }

        Add-IdleCase 'idle-run-events-have-ad21-fields' {
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'fields' -Items $two
            $events = @(Get-FakeEvents $run 'idleVerdict')
            if ($events.Count -ne 4) { $p.Add("idleVerdict events: $($events.Count), expected 4") }
            else {
                $head = 'ts,runId,event'
                if ((Get-FakeEventNames $events[0]) -cne "$head,$adFields") { $p.Add("before-first-item fields [$(Get-FakeEventNames $events[0])]") }
                if ((Get-FakeEventNames $events[2]) -cne "$head,$adFields") { $p.Add("between-items fields [$(Get-FakeEventNames $events[2])]") }
                if ((Get-FakeEventNames $events[1]) -cne ("$head,$adFields" -replace 'phase,next', 'phase,invocation') + ',realInput,injectedInput,firstRealInput') { $p.Add("during-item fields [$(Get-FakeEventNames $events[1])]") }
                if ($events[0].next -cne $keyA -or $events[2].next -cne $keyB -or $events[1].invocation -cne $keyA -or $events[3].invocation -cne $keyB) { $p.Add('next or invocation does not name the invocation') }
                if ($events[0].thresholdS -ne 1800 -or $events[2].thresholdS -ne 60 -or $null -ne $events[0].error -or $events[0].idle -ne $true -or $events[0].result -cne 'idle' -or $events[0].reason -cne '') { $p.Add('a value of the first or third event is wrong') }
                if (@($events[0].xinput).Count -ne 4 -or @($events[0].xinput | Where-Object { $_ -cne 'none' }).Count -ne 0 -or $events[0].inputIdleS -ne 4000 -or $events[0].notificationState -ne 5 -or $events[0].displayRequired -ne $false) { $p.Add('the facts of the first event are wrong') }
            }
            $locks = @(Get-FakeEvents $run 'lock')
            if ($locks.Count -ne 2 -or (Get-FakeEventNames $locks[0]) -cne 'ts,runId,event,action,ok,error') { $p.Add("lock event fields [$(if ($locks.Count -gt 0) { Get-FakeEventNames $locks[0] })]") }
            $busy = Invoke-FakePipeline -Temp $temp -Name 'fields-stop' -Items $two -Spec @{ decisions = @(@{ DisplayRequired = $true }) }
            $stop = @(Get-FakeEvents $busy 'stop')
            if ($stop.Count -ne 1 -or (Get-FakeEventNames $stop[0]) -cne 'ts,runId,event,phase,reason,keys') { $p.Add("stop event fields [$(if ($stop.Count -gt 0) { Get-FakeEventNames $stop[0] })]") }
            $p.ToArray()
        }
    }
    finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
}

function Invoke-LockSeamCases {
    # The real lock seam of tools/live-run/lock.ps1 (ticket 6.12, AD-21 "foreground.lock") on a temp path, in this process: no file under %LOCALAPPDATA%\MediaStation (guard 5.10). The pipeline runs
    # on the fake seams of the idle check with `lock = @{ real = $true }`; a fake check (the invoker block) looks at the lock while it runs. The variable MS_FOREGROUND_LOCK_OWNER is cleared for
    # the cases and put back in `finally`, so a self-test that itself runs under a live run still sees the same thing. -BreakRule lock-owner-env and lock-release run these cases too.
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-lock-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $temp -Force)
    $envBefore = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
    $foreign = $null
    try {
        Set-ForegroundLockEnvOwner -Value $null
        $item = New-FakeItem 'check-fake-a#1' -Run 'tools/check-fake-a.ps1'
        $two = @($item, (New-FakeItem 'check-fake-b#1' -Run 'tools/check-fake-b.ps1'))
        $utf8 = New-Object System.Text.UTF8Encoding $false
        # A live process that is not this one (ping with its own output pipe, as in tools/check-checks-module.ps1) and the pid of a process that has ended.
        $pingInfo = New-Object System.Diagnostics.ProcessStartInfo 'ping.exe', '-n 600 127.0.0.1'
        $pingInfo.CreateNoWindow = $true
        $pingInfo.UseShellExecute = $false
        $pingInfo.RedirectStandardOutput = $true
        $foreign = [System.Diagnostics.Process]::Start($pingInfo)
        $endedInfo = New-Object System.Diagnostics.ProcessStartInfo 'cmd.exe', '/c exit'
        $endedInfo.CreateNoWindow = $true
        $endedInfo.UseShellExecute = $false
        $ended = [System.Diagnostics.Process]::Start($endedInfo)
        $ended.WaitForExit()
        $deadPid = $ended.Id
        Start-Sleep -Milliseconds 300
        $recordOf = { param([int]$OwnerPid) return ([ordered]@{ pid = $OwnerPid; variant = 'other'; phase = 'x'; startedAt = [DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json -Compress) }
        $lockPathOf = { param([string]$Name) return (Join-Path $temp "$Name-fake.lock") }
        $envNow = { return [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER') }
        # The fake check of a case: what the lock looks like to a check that runs under the script.
        $observer = {
            param([string]$ScriptPath, [string[]]$Arguments)
            $path = $script:LockSeamObservedPath
            $bytes = @()
            $record = $null
            try { $bytes = [System.IO.File]::ReadAllBytes($path); $record = $utf8.GetString($bytes) | ConvertFrom-Json } catch { }
            $script:LockSeamObserved = [pscustomobject]@{ Env = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER'); Pid = $(if ($null -ne $record) { [int]$record.pid } else { 0 })
                Fields = $(if ($null -ne $record) { @($record.PSObject.Properties.Name) -join ',' } else { '' }); Variant = $(if ($null -ne $record) { [string]$record.variant } else { '' })
                Phase = $(if ($null -ne $record) { [string]$record.phase } else { '' }); FirstByte = $(if ($bytes.Count -gt 0) { [int]$bytes[0] } else { -1 }); State = (Get-ForegroundLockState -Path $path -OwnerPid 0) }
            return @('STEP 1 PASS')
        }

        Add-IdleCase 'lock-seam-run-sets-the-owner-variable' {
            # While a check runs under the script, the lock names the script, the variable holds its pid and the lock is `own` for a check that gives -OwnerPid 0.
            $p = New-Object System.Collections.Generic.List[string]
            $script:LockSeamObservedPath = & $lockPathOf 'real-run'
            $script:LockSeamObserved = $null
            $run = Invoke-FakePipeline -Temp $temp -Name 'real-run' -Items @($item) -Spec @{ lock = @{ real = $true } } -Invoker $observer
            $seen = $script:LockSeamObserved
            if ($run.Code -ne 0) { $p.Add("exit $($run.Code), last line [$(if ($run.Lines.Count -gt 0) { $run.Lines[-1] })]") }
            if ($null -eq $seen) { $p.Add('the check did not run') }
            else {
                if ($seen.Env -cne [string]$PID) { $p.Add("the variable during the check is [$($seen.Env)], expected [$PID]") }
                if ($seen.Pid -ne $PID) { $p.Add("the record names pid $($seen.Pid), expected $PID") }
                if ($seen.State -cne 'own') { $p.Add("the lock state for the check is [$($seen.State)], expected own") }
                if ($seen.Fields -cne 'pid,variant,phase,startedAt' -or $seen.Variant -cne 'live-run' -or $seen.Phase -cne 'run') { $p.Add("the record is [$($seen.Fields)] variant [$($seen.Variant)] phase [$($seen.Phase)]") }
                if ($seen.FirstByte -ne 0x7B) { $p.Add("the first byte of the file is $($seen.FirstByte), expected 123 (no BOM)") }
            }
            if ($null -ne (& $envNow)) { $p.Add("the variable after the run is [$(& $envNow)], expected none") }
            $p.ToArray()
        }

        Add-IdleCase 'lock-seam-run-removes-the-file' {
            # After a normal run the file is gone, the variable is as before, and run.jsonl has the events acquire and release, both ok.
            $p = New-Object System.Collections.Generic.List[string]
            $run = Invoke-FakePipeline -Temp $temp -Name 'real-gone' -Items $two -Spec @{ lock = @{ real = $true } }
            if ($run.Code -ne 0) { $p.Add("exit $($run.Code)") }
            if ($run.LockExists) { $p.Add('the lock file is still there after the run') }
            if ($null -ne (& $envNow)) { $p.Add("the variable after the run is [$(& $envNow)], expected none") }
            $locks = @(Get-FakeEvents $run 'lock')
            if ((($locks | ForEach-Object { "$($_.action):$($_.ok)" }) -join ',') -cne 'acquire:True,release:True') { $p.Add("lock events [$((($locks | ForEach-Object { "$($_.action):$($_.ok)" }) -join ','))]") }
            $p.ToArray()
        }

        Add-IdleCase 'lock-seam-run-releases-on-error' {
            # A failure of the script after a check ran under the lock (the clock throws when the invocation ends): the check saw the lock as `own` with the variable set, and the `finally` still
            # removes the file and puts the variable back; the error is the one of today.
            $p = New-Object System.Collections.Generic.List[string]
            $script:LockSeamObservedPath = & $lockPathOf 'real-error'
            $script:LockSeamObserved = $null
            $failingClock = {
                # While the watch of the invocation still runs after the check (the clock of the end of the invocation); the `finally` stops the watch, so its release event gets a time.
                if ($null -ne $script:LockSeamObserved -and $script:LiveRunFakeSeam.Current -ge 0) { throw 'the clock failed after the check ran' }
                $script:FakeNow = $script:FakeNow.AddSeconds(1)
                return $script:FakeNow
            }
            $run = Invoke-FakePipeline -Temp $temp -Name 'real-error' -Items $two -Spec @{ lock = @{ real = $true } } -Clock $failingClock -Invoker $observer
            if ($null -eq $script:LockSeamObserved -or $script:LockSeamObserved.State -cne 'own' -or $script:LockSeamObserved.Env -cne [string]$PID) { $p.Add("the check under the lock saw state [$($script:LockSeamObserved.State)], variable [$($script:LockSeamObserved.Env)]") }
            if ($run.Code -ne 2 -or $run.Lines.Count -eq 0 -or $run.Lines[-1] -cne 'LIVE-RUN could-not-run none') { $p.Add("exit $($run.Code), last line [$(if ($run.Lines.Count -gt 0) { $run.Lines[-1] })]") }
            if ($run.LockExists) { $p.Add('the lock file is still there after the error') }
            if ($null -ne (& $envNow)) { $p.Add("the variable after the error is [$(& $envNow)], expected none") }
            $locks = @(Get-FakeEvents $run 'lock')
            if ((($locks | ForEach-Object { "$($_.action):$($_.ok)" }) -join ',') -cne 'acquire:True,release:True') { $p.Add("lock events [$((($locks | ForEach-Object { "$($_.action):$($_.ok)" }) -join ','))]") }
            $p.ToArray()
        }

        Add-IdleCase 'lock-seam-busy-when-a-live-process-holds-it' {
            # A live foreign pid in the file: Acquire gives $false, the run is `could-not-run busy`, the file is not touched and no check runs.
            $p = New-Object System.Collections.Generic.List[string]
            $path = & $lockPathOf 'real-busy'
            $text = & $recordOf $foreign.Id
            [System.IO.File]::WriteAllText($path, $text, $utf8)
            $run = Invoke-FakePipeline -Temp $temp -Name 'real-busy' -Items $two -Spec @{ lock = @{ real = $true } }
            if ($run.Code -ne 2 -or $run.Calls.Count -ne 0) { $p.Add("exit $($run.Code), calls $($run.Calls.Count)") }
            if ($run.ById['check-fake-a#1'] -cne 'could-not-run busy' -or $run.ById['check-fake-b#1'] -cne 'could-not-run busy') { $p.Add("results a [$($run.ById['check-fake-a#1'])] b [$($run.ById['check-fake-b#1'])]") }
            if (-not (Test-Path -LiteralPath $path) -or [System.IO.File]::ReadAllText($path) -cne $text) { $p.Add('the file of the other process was changed or removed') }
            $locks = @(Get-FakeEvents $run 'lock')
            if ($locks.Count -ne 1 -or $locks[0].action -cne 'acquire' -or $locks[0].ok -ne $false) { $p.Add("lock events $($locks.Count)") }
            if ($null -ne (& $envNow)) { $p.Add("the variable after the run is [$(& $envNow)], expected none") }
            $p.ToArray()
        }

        Add-IdleCase 'lock-seam-replaces-a-lock-of-a-dead-pid' {
            # A dead pid in the file: the lock is replaced by the record of the script and the run goes on.
            $p = New-Object System.Collections.Generic.List[string]
            $path = & $lockPathOf 'real-dead'
            [System.IO.File]::WriteAllText($path, (& $recordOf $deadPid), $utf8)
            $script:LockSeamObservedPath = $path
            $script:LockSeamObserved = $null
            $run = Invoke-FakePipeline -Temp $temp -Name 'real-dead' -Items @($item) -Spec @{ lock = @{ real = $true } } -Invoker $observer
            if ($run.Code -ne 0 -or $null -eq $script:LockSeamObserved -or $script:LockSeamObserved.Pid -ne $PID) { $p.Add("exit $($run.Code), the record during the check names pid [$($script:LockSeamObserved.Pid)], expected $PID") }
            if ($run.LockExists) { $p.Add('the lock file is still there after the run') }
            $p.ToArray()
        }

        Add-IdleCase 'lock-seam-refuses-a-run-under-a-run' {
            # The variable is set already (this run is a child of a run): Acquire gives $false and the file of the other run, here one of a dead pid that a free lock would replace, is not touched.
            $p = New-Object System.Collections.Generic.List[string]
            $path = & $lockPathOf 'real-under'
            $text = & $recordOf $deadPid
            [System.IO.File]::WriteAllText($path, $text, $utf8)
            Set-ForegroundLockEnvOwner -Value '2000000001'
            try { $run = Invoke-FakePipeline -Temp $temp -Name 'real-under' -Items $two -Spec @{ lock = @{ real = $true } } }
            finally { $after = & $envNow; Set-ForegroundLockEnvOwner -Value $null }
            if ($run.Code -ne 2 -or $run.Calls.Count -ne 0 -or $run.ById['check-fake-a#1'] -cne 'could-not-run busy') { $p.Add("exit $($run.Code), calls $($run.Calls.Count), a [$($run.ById['check-fake-a#1'])]") }
            if (-not (Test-Path -LiteralPath $path) -or [System.IO.File]::ReadAllText($path) -cne $text) { $p.Add('the file of the other run was changed or removed') }
            if ($after -cne '2000000001') { $p.Add("the variable of the outer run is [$after] after the run, expected 2000000001") }
            $p.ToArray()
        }

        Add-IdleCase 'lock-seam-direct-rules' {
            # Acquire on a file that names this process gives $false and leaves it; Release removes only a file that names this process (read from the file, never from the variable).
            $p = New-Object System.Collections.Generic.List[string]
            $path = & $lockPathOf 'real-direct'
            [System.IO.File]::WriteAllText($path, (& $recordOf $PID), $utf8)
            $seam = New-LiveRunLockSeam -Path $path
            if ((& $seam.Acquire) -ne $false) { $p.Add('Acquire took a lock that names this process') }
            if (-not (Test-Path -LiteralPath $path) -or $null -ne (& $envNow)) { $p.Add('Acquire of an own lock changed the file or the variable') }
            Remove-Item -LiteralPath $path -Force
            if ((& $seam.Acquire) -ne $true -or (& $envNow) -cne [string]$PID) { $p.Add("Acquire of a free path: variable [$(& $envNow)]") }
            $foreignText = & $recordOf $foreign.Id
            [System.IO.File]::WriteAllText($path, $foreignText, $utf8)
            & $seam.Release
            if (-not (Test-Path -LiteralPath $path) -or [System.IO.File]::ReadAllText($path) -cne $foreignText) { $p.Add('Release removed a file that names another process') }
            if ($null -ne (& $envNow)) { $p.Add("the variable after Release is [$(& $envNow)], expected none") }
            Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
            $p.ToArray()
        }

        Add-IdleCase 'lock-seam-release-retries-while-a-reader-holds-the-file' {
            # A reader that has the file open with no share for a delete makes the delete fail with an IOException: Release waits 200 ms and tries again (the reader lets go in that wait), the file goes
            # and the variable is put back. As in tools/pause-measure.ps1 the sleep is a function of this case: PowerShell finds it through the call stack before the cmdlet.
            $p = New-Object System.Collections.Generic.List[string]
            $path = & $lockPathOf 'real-reader'
            $seam = New-LiveRunLockSeam -Path $path
            if ((& $seam.Acquire) -ne $true) { $p.Add('Acquire of a free path did not take the lock'); return $p.ToArray() }
            $script:LockSeamReader = [System.IO.File]::Open($path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
            $script:LockSeamSleeps = 0
            # The shadow works only while lock.ps1 is dot-sourced into this script and Add-IdleCase calls the body with `&`; were lock.ps1 a module, the count below would be red.
            $script:LockSeamWaits = @()
            function Start-Sleep { param([int]$Milliseconds = 0, [int]$Seconds = 0) $script:LockSeamSleeps++; $script:LockSeamWaits += @($Milliseconds); $script:LockSeamReader.Dispose() }
            try { & $seam.Release }
            finally { $script:LockSeamReader.Dispose() }
            if ($script:LockSeamSleeps -ne 1) { $p.Add("Release waited $($script:LockSeamSleeps) times, expected 1") }
            if ((@($script:LockSeamWaits) -join ',') -cne '200') { $p.Add("Release waited [$(@($script:LockSeamWaits) -join ',')] ms, expected 200") }
            if (Test-Path -LiteralPath $path) { $p.Add('the lock file is still there after Release') }
            if ($null -ne (& $envNow)) { $p.Add("the variable after Release is [$(& $envNow)], expected none") }
            $p.ToArray()
        }

        Add-IdleCase 'lock-seam-release-retries-on-access-denied' {
            # A read-only lock file makes the delete fail with access denied (UnauthorizedAccessException, not an IOException): Release waits and tries again (the attribute is cleared in that
            # wait), the file goes and the variable is put back (review of 6.12).
            $p = New-Object System.Collections.Generic.List[string]
            $path = & $lockPathOf 'real-readonly'
            $seam = New-LiveRunLockSeam -Path $path
            if ((& $seam.Acquire) -ne $true) { $p.Add('Acquire of a free path did not take the lock'); return $p.ToArray() }
            [System.IO.File]::SetAttributes($path, [System.IO.FileAttributes]::ReadOnly)
            $script:LockSeamReadOnlyPath = $path
            $script:LockSeamSleeps = 0
            function Start-Sleep { param([int]$Milliseconds = 0, [int]$Seconds = 0) $script:LockSeamSleeps++; [System.IO.File]::SetAttributes($script:LockSeamReadOnlyPath, [System.IO.FileAttributes]::Normal) }
            try { & $seam.Release }
            catch { $p.Add("Release threw: $($_.Exception.Message)") }
            finally { if (Test-Path -LiteralPath $path) { [System.IO.File]::SetAttributes($path, [System.IO.FileAttributes]::Normal) } }
            if ($script:LockSeamSleeps -ne 1) { $p.Add("Release waited $($script:LockSeamSleeps) times, expected 1") }
            if (Test-Path -LiteralPath $path) { $p.Add('the lock file is still there after Release') }
            if ($null -ne (& $envNow)) { $p.Add("the variable after Release is [$(& $envNow)], expected none") }
            Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
            $p.ToArray()
        }

        Add-IdleCase 'lock-seam-acquire-throws-on-access-denied' {
            # A folder where this user may not create a file: CreateNew gives access denied on each try, and Acquire throws it after the last try (not a silent $false), so the pipeline
            # writes it as the `error` of the `lock` event. The variable stays unset and no file is made (review of 6.12).
            $p = New-Object System.Collections.Generic.List[string]
            $denied = Join-Path $temp 'denied'
            [void](New-Item -ItemType Directory -Path $denied -Force)
            # icacls, not Set-Acl: the same call works in Windows PowerShell 5.1 and in PowerShell 7. (WD) is "create files / write data".
            $sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
            $null = & icacls.exe $denied /deny "*${sid}:(WD)" 2>&1
            if ($LASTEXITCODE -ne 0) { $p.Add("icacls /deny gave exit $LASTEXITCODE"); return $p.ToArray() }
            $path = Join-Path $denied 'foreground.lock'
            $script:LockSeamSleeps = 0
            function Start-Sleep { param([int]$Milliseconds = 0, [int]$Seconds = 0) $script:LockSeamSleeps++ }
            $threw = $null
            try {
                $seam = New-LiveRunLockSeam -Path $path
                try { $taken = & $seam.Acquire; $p.Add("Acquire gave [$taken], expected an access-denied error") }
                catch { $threw = $_.Exception }
            }
            finally { $null = & icacls.exe $denied /remove:d "*${sid}" 2>&1 }
            if ($null -ne $threw -and -not ($threw -is [System.UnauthorizedAccessException] -or $threw.InnerException -is [System.UnauthorizedAccessException])) { $p.Add("Acquire threw [$($threw.GetType().FullName)], expected access denied") }
            if ($script:LockSeamSleeps -ne 5) { $p.Add("Acquire waited $($script:LockSeamSleeps) times, expected 5") }
            if (Test-Path -LiteralPath $path) { $p.Add('Acquire made a lock file in a denied folder') }
            if ($null -ne (& $envNow)) { $p.Add("the variable after the denied Acquire is [$(& $envNow)], expected none") }
            $p.ToArray()
        }
    }
    finally {
        Set-ForegroundLockEnvOwner -Value $envBefore
        if ($null -ne $foreign) { try { $foreign.Kill() } catch { } }
        Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
    }
}

# --- The gate mutex (ticket 6.16): a holder and a probe in other processes, and the cases of the pipeline ---

function ConvertTo-LiveRunChildArguments {
    # The arguments of a child of the same edition that runs a script text (encoded, so no quote of the text can break the command line).
    param([string]$ScriptText)
    return ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand ' + [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($ScriptText)))
}

function Start-LiveRunMutexHolder {
    # A child process that takes the mutex -Name, writes a signal file, holds it for -HoldSeconds and then gives it back (-Release) or ends without giving it back. Waits up to 30 s for the signal.
    # Returns Process and Signaled. The caller stops it with Stop-LiveRunMutexHolder, in a `finally`.
    param([string]$Name, [int]$HoldSeconds, [bool]$Release, [string]$Folder)
    $id = [Guid]::NewGuid().ToString('N')
    $signal = Join-Path $Folder "holder-$id.signal"
    # A quote in a value is doubled, so that a path with an apostrophe (a profile name such as O'Neil) does not break the text of the child.
    $text = '$m = New-Object System.Threading.Mutex($false, ''' + $Name.Replace('''', '''''') + '''); [void]$m.WaitOne(); Set-Content -LiteralPath ''' + $signal.Replace('''', '''''') + ''' -Value held; Start-Sleep -Seconds ' + $HoldSeconds
    if ($Release) { $text += '; $m.ReleaseMutex()' }
    $process = Start-Process -FilePath (Get-Process -Id $PID).Path -ArgumentList (ConvertTo-LiveRunChildArguments -ScriptText $text) -NoNewWindow -PassThru -RedirectStandardOutput (Join-Path $Folder "holder-$id.out.txt") -RedirectStandardError (Join-Path $Folder "holder-$id.err.txt")
    # The handle is read at once, so that the exit code and the end of the process can be read later.
    $handle = $process.Handle
    $until = (Get-Date).AddSeconds(30)
    while (-not (Test-Path -LiteralPath $signal) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 100 }
    return [pscustomobject]@{ Process = $process; Signaled = (Test-Path -LiteralPath $signal) }
}

function Stop-LiveRunMutexHolder {
    # Stops the process of a holder that is still running. Never throws.
    param($Holder)
    if ($null -eq $Holder) { return }
    try { if (-not $Holder.Process.HasExited) { $Holder.Process.Kill() } } catch { }
    try { [void]$Holder.Process.WaitForExit(5000) } catch { }
}

function Start-LiveRunThreadMutexHolder {
    # Same use as Start-LiveRunMutexHolder (Signaled, up to 30 s for the signal; -HoldSeconds may have a fraction), but the holder is a thread of this process (backlog-45): it takes the mutex -Name, holds it for -HoldSeconds
    # (or until Stop) and gives it back (-Release) or ends without giving it back (the mutex is then abandoned). Another thread of the process (the pipeline) and other processes (a probe) see it taken. The cases that
    # need a second process (`pipeline-gate-mutex-held`, Done when 6 of the epic) keep Start-LiveRunMutexHolder. The type is compiled once per process (C# 5 syntax, Windows PowerShell 5.1 compiles it).
    param([string]$Name, [double]$HoldSeconds, [bool]$Release)
    if (-not ('MediaStationLiveRunSelfTest.MutexHolder' -as [type])) {
        Add-Type -Language CSharp -TypeDefinition @'
using System;
using System.Threading;

namespace MediaStationLiveRunSelfTest
{
    public sealed class MutexHolder
    {
        private readonly string name;
        private readonly int holdMs;
        private readonly bool release;
        private readonly ManualResetEvent taken = new ManualResetEvent(false);
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private Thread thread;
        private string error = "";

        public MutexHolder(string name, int holdMs, bool release)
        {
            this.name = name;
            this.holdMs = holdMs;
            this.release = release;
        }

        public string Error { get { return error; } }

        public void Start()
        {
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Start();
        }

        public bool WaitTaken(int milliseconds) { return taken.WaitOne(milliseconds) && error.Length == 0; }

        public bool WaitEnded(int milliseconds) { return thread == null || thread.Join(milliseconds); }

        public void Stop()
        {
            stop.Set();
            WaitEnded(5000);
        }

        private void Run()
        {
            Mutex mutex = null;
            try
            {
                mutex = new Mutex(false, name);
                mutex.WaitOne();
                taken.Set();
                stop.WaitOne(holdMs);
                if (release) { mutex.ReleaseMutex(); }
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                taken.Set();
            }
            finally
            {
                if (release && mutex != null) { mutex.Dispose(); }
            }
        }
    }
}
'@
    }
    $holder = New-Object 'MediaStationLiveRunSelfTest.MutexHolder' -ArgumentList $Name, ([int]($HoldSeconds * 1000)), $Release
    $holder.Start()
    $signaled = $holder.WaitTaken(30000)
    if (-not $signaled -and $holder.Error.Length -gt 0) { throw "the thread holder of $Name failed: $($holder.Error)" }
    return [pscustomobject]@{ Holder = $holder; Signaled = $signaled }
}

function Stop-LiveRunThreadMutexHolder {
    # Ends the hold of a thread holder at once (it gives the mutex back when it was made with -Release $true, and leaves it abandoned otherwise). Never throws.
    param($Holder)
    if ($null -eq $Holder) { return }
    try { $Holder.Holder.Stop() } catch { }
}

function Get-LiveRunMutexProbe {
    # A child process that asks whether the mutex -Name is free: `free` when it takes it at once (also from a holder that ended without giving it back) and gives it back, `held` when it does not. Any other answer is
    # `unknown [<its output>]`, so a probe that failed is a problem of the case, never a `free`.
    param([string]$Name)
    $text = '$m = New-Object System.Threading.Mutex($false, ''' + $Name.Replace('''', '''''') + '''); $r = ''held''; try { if ($m.WaitOne(0)) { $r = ''free''; $m.ReleaseMutex() } } catch [System.Threading.AbandonedMutexException] { $r = ''free'' }; $r'
    $encoded = [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($text))
    $saved = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $lines = @(& (Get-Process -Id $PID).Path -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand $encoded 2>&1 | ForEach-Object { ([string]$_).Trim() }) }
    finally { $ErrorActionPreference = $saved }
    $answers = @($lines | Where-Object { $_ -ceq 'free' -or $_ -ceq 'held' })
    if ($answers.Count -eq 1) { return $answers[0] }
    return "unknown [$($lines -join ' | ')]"
}

function Test-GateMutexCaseWanted {
    # The cases of the gate mutex run in full with no -BreakRule; with -BreakRule gate-mutex or gate-mutex-release only the case of that rule runs (it is the one that must be red), and with another rule none.
    param([string]$Case)
    if ($BreakRule -eq '') { return $true }
    if ($BreakRule -ceq 'gate-mutex') { return ($Case -ceq 'gate-mutex-held-during-l5-call') }
    if ($BreakRule -ceq 'gate-mutex-release') { return ($Case -ceq 'gate-mutex-released-after-exception') }
    return $false
}

function Invoke-GateMutexCases {
    # The gate mutex of the pipeline (ticket 6.16, AD-21 step 5) on fake seams, in this process: the pipeline takes and gives back a mutex with a name of a test, and a holder (it takes the mutex; a thread of this
    # process, backlog-45) and a probe (it asks if the mutex is free; another process) take part. No case takes the real `Local\MediaStation.Gate`: the gate that runs this self-test holds it. Each case has its own name. No real `dotnet test`, no window: the L5 seam is the fake one.
    # -BreakRule gate-mutex and gate-mutex-release run only the case that must turn red (Test-GateMutexCaseWanted).
    if ($BreakRule -ne '' -and $BreakRule -cne 'gate-mutex' -and $BreakRule -cne 'gate-mutex-release') { return }
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-gate-mutex-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $temp -Force)
    try {
        $b = 'tools/check-fake-b.ps1'
        $dn = $script:LiveRunL5DotnetRun
        $cs = $script:LiveRunL5CasesRun
        $items = @((New-FakeItem 'desktop:Ns.ClassA' -Run $dn), (New-FakeItem 'desktop:check-checks-module#c-pass' -Run $cs), (New-FakeItem 'check-fake-b#1' -Run $b))
        $l5Spec = @{ trx = @(New-FakeTrxText -Rows (New-FakeTrxRows 'Ns.ClassA' 'One' @('Passed'))); caseLines = @('CASE PASS c-pass') }
        $newName = { return ('Local\MediaStation.Gate.LiveRunTest.' + [Guid]::NewGuid().ToString('N')) }
        $gateEvents = { param($Run) return @($Run.Events | Where-Object { $_.event -ceq 'gateMutex' }) }
        $itemOf = { param($Run, [string]$Id) return @($Run.Report.items | Where-Object { $_.id -ceq $Id }) }
        # The order of the events that matter: the lock, the mutex, the L5 calls, the check.
        $sequenceOf = {
            param($Run)
            $all = @($Run.Events | ForEach-Object {
                    if ($_.event -ceq 'gateMutex') { 'gate-' + $_.action }
                    elseif ($_.event -ceq 'invocation') { if ($null -ne $_.PSObject.Properties['kind']) { [string]$_.kind } else { 'check' } }
                    else { [string]$_.event }
                })
            return (@($all | Where-Object { @('lock', 'gate-acquire', 'gate-release', 'l5-dotnet', 'l5-cases', 'check') -ccontains $_ }) -join ',')
        }
        $probeOnCall = { param($Invocation) $script:GateProbes.Add((Get-LiveRunMutexProbe -Name $script:GateProbeName)) }

        # The name of the gate mutex in this script is the one of the gate (the default of -MutexName in tools/run-gates.ps1, read from its syntax tree), and no name of a test is the real one.
        if (Test-GateMutexCaseWanted 'gate-mutex-name-is-the-gate-one') {
            Add-IdleCase 'gate-mutex-name-is-the-gate-one' {
                $p = New-Object System.Collections.Generic.List[string]
                $ofGate = Get-LiveRunGateMutexNameOfGate -Path (Join-Path $PSScriptRoot 'run-gates.ps1')
                if ($ofGate.Length -eq 0 -or $ofGate -cne $script:LiveRunGateMutexName) { $p.Add("run-gates.ps1 has the default [$ofGate], this script has [$($script:LiveRunGateMutexName)]") }
                if ((Get-LiveRunGateMutexNameOfGate -Path (Join-Path $temp 'no-such-file.ps1')) -cne '' -or (Get-LiveRunGateMutexNameOfGate -Path $PSCommandPath) -cne '') { $p.Add('a file with no parameter -MutexName gave a name') }
                # The real name in any form that the session takes for it (any case, with or without `Local\`, spaces around) is the real mutex; a name of a test and `Global\` are not.
                foreach ($real in @('Local\MediaStation.Gate', 'local\MEDIASTATION.gate', 'MediaStation.Gate', ' Local\MediaStation.Gate ')) { if (-not (Test-LiveRunRealGateMutexName -Name $real)) { $p.Add("not taken for the real name: [$real]") } }
                foreach ($other in @('Local\MediaStation.Gate.LiveRunTest.x', 'Global\MediaStation.Gate', 'Local\MediaStation.Gate2', '')) { if (Test-LiveRunRealGateMutexName -Name $other) { $p.Add("taken for the real name: [$other]") } }
                $seamName = [string](New-LiveRunFakeSeams).GateMutexName
                if ($seamName -ieq $script:LiveRunGateMutexName -or $seamName -cnotlike 'Local\MediaStation.Gate.LiveRunTest.*') { $p.Add("the fake seams give the name [$seamName]") }
                $p.ToArray()
            }
        }

        # Row "Mutex wolny": the mutex is taken before the first L5 call, held during both (a second process sees it taken) and given back before the first check.
        if (Test-GateMutexCaseWanted 'gate-mutex-held-during-l5-call') {
            Add-IdleCase 'gate-mutex-held-during-l5-call' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $script:GateProbeName = $name
                $script:GateProbes = New-Object System.Collections.Generic.List[string]
                $run = Invoke-FakePipeline -Temp $temp -Name 'gm-free' -Items $items -Spec @{ gateMutex = @{ name = $name }; l5 = $l5Spec } -OnL5Call $probeOnCall
                $after = Get-LiveRunMutexProbe -Name $name
                if ($run.Code -ne 0) { $p.Add("exit $($run.Code), lines [$($run.Lines -join ' | ')], err [$($run.Err.Trim())]") }
                if ($script:GateProbes.Count -ne 2 -or @($script:GateProbes | Where-Object { $_ -cne 'held' }).Count -ne 0) { $p.Add("the probe during the L5 calls: [$($script:GateProbes -join ',')], expected held,held") }
                if ($after -cne 'free') { $p.Add("the probe after the run: [$after], expected free") }
                $events = @(& $gateEvents $run)
                if ($events.Count -ne 2) { $p.Add("gateMutex events: $($events.Count), expected 2") }
                else {
                    if ((Get-FakeEventNames $events[0]) -cne 'ts,runId,event,action,name,ok,waited,waitedS,abandoned,waitMinutes,error' -or (Get-FakeEventNames $events[1]) -cne 'ts,runId,event,action,name,ok,error') { $p.Add("gateMutex event fields [$(Get-FakeEventNames $events[0])] and [$(Get-FakeEventNames $events[1])]") }
                    if ($events[0].action -cne 'acquire' -or $events[0].ok -ne $true -or $events[0].waited -ne $false -or $events[0].abandoned -ne $false -or $events[0].name -cne $name -or $events[0].waitMinutes -ne 0.05 -or $null -ne $events[0].error) { $p.Add("the acquire event is wrong: $($events[0] | ConvertTo-Json -Compress)") }
                    if ($events[1].action -cne 'release' -or $events[1].ok -ne $true -or $events[1].name -cne $name -or $null -ne $events[1].error) { $p.Add("the release event is wrong: $($events[1] | ConvertTo-Json -Compress)") }
                }
                $sequence = & $sequenceOf $run
                if ($sequence -cne 'lock,gate-acquire,l5-dotnet,l5-cases,gate-release,check,lock') { $p.Add("the order of the events is [$sequence], expected the mutex taken after the lock, held for both L5 calls and given back before the check") }
                if (@($run.Lines | Where-Object { $_ -clike 'waiting for *' }).Count -ne 0) { $p.Add('the run waited for a mutex that no one held') }
                foreach ($id in @('desktop:Ns.ClassA', 'desktop:check-checks-module#c-pass', 'check-fake-b#1')) { if (-not (($run.ById[$id] -ceq 'pass'))) { $p.Add("the item $id is [$($run.ById[$id])], expected pass") } }
                $p.ToArray()
            }
        }

        # Row "Mutex zajety, krotki limit": past the limit each L5 item is `could-not-run busy` with the evidence that names the mutex; no L5 call starts; the check runs; no `stop` event; no second wait.
        if (Test-GateMutexCaseWanted 'gate-mutex-held-l5-could-not-run-busy') {
            Add-IdleCase 'gate-mutex-held-l5-could-not-run-busy' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $holder = $null
                try {
                    $holder = Start-LiveRunThreadMutexHolder -Name $name -HoldSeconds 60 -Release $true
                    if (-not $holder.Signaled) { $p.Add('the holder did not take the mutex'); return $p.ToArray() }
                    $run = Invoke-FakePipeline -Temp $temp -Name 'gm-held' -Items $items -Spec @{ gateMutex = @{ name = $name; waitMinutes = 0.05 }; l5 = $l5Spec }
                    $stillHeld = Get-LiveRunMutexProbe -Name $name
                }
                finally { Stop-LiveRunThreadMutexHolder $holder }
                if ($run.Code -ne 2 -or $run.Lines.Count -eq 0 -or $run.Lines[-1] -cnotmatch '^LIVE-RUN could-not-run .+' -or $run.Lines[-1] -ceq 'LIVE-RUN could-not-run none') { $p.Add("exit $($run.Code), last line [$(if ($run.Lines.Count -gt 0) { $run.Lines[-1] })]") }
                foreach ($id in @('desktop:Ns.ClassA', 'desktop:check-checks-module#c-pass')) { if (-not (($run.ById[$id] -ceq 'could-not-run busy'))) { $p.Add("the item $id is [$($run.ById[$id])], expected could-not-run busy") } }
                if (-not (($run.ById['check-fake-b#1'] -ceq 'pass'))) { $p.Add("the check is [$($run.ById['check-fake-b#1'])], expected pass: the run goes on with the checks") }
                foreach ($pair in @(@('desktop:Ns.ClassA', $dn), @('desktop:check-checks-module#c-pass', $cs))) {
                    $row = @(& $itemOf $run $pair[0])
                    $expected = "$($pair[1]): not run, the gate mutex $name was held past 0.05 min (busy)"
                    if ($row.Count -ne 1 -or [string]$row[0].evidence -cne $expected) { $p.Add("evidence of $($pair[0]) is [$(if ($row.Count -gt 0) { $row[0].evidence })], expected [$expected]") }
                }
                if ($script:LiveRunFakeSeam.L5Calls.Count -ne 0) { $p.Add("the L5 seam was called $($script:LiveRunFakeSeam.L5Calls.Count) time(s)") }
                if ($run.Calls.Count -ne 1) { $p.Add("checks started: $($run.Calls.Count), expected 1") }
                $events = @(& $gateEvents $run)
                if ($events.Count -ne 1 -or $events[0].action -cne 'acquire' -or $events[0].ok -ne $false -or $events[0].waited -ne $true -or $events[0].abandoned -ne $false) { $p.Add("gateMutex events: [$(($events | ForEach-Object { $_ | ConvertTo-Json -Compress }) -join ' | ')], expected one acquire with ok false and waited true") }
                if (@(Get-FakeEvents $run 'stop').Count -ne 0) { $p.Add('a mutex that was not taken made a stop event') }
                if (@($run.Lines | Where-Object { $_ -clike "waiting for $name*" }).Count -ne 1) { $p.Add("the lines have no one `waiting for $name` line: [$($run.Lines -join ' | ')]") }
                if ($stillHeld -cne 'held') { $p.Add("the probe after the run: [$stillHeld], expected held (the holder's mutex)") }
                # The decision before the check counts the input from the start of the wait, not from its end: the watch of the input did not run in between (the context of that decision, the last one, and the time of the acquire event).
                $contexts = @($script:LiveRunFakeSeam.Contexts | Where-Object { $_.Phase -ceq 'between-items' })
                # PowerShell 7 reads a time of the JSON as a DateTime, Windows PowerShell 5.1 as the text.
                $acquireAt = if ($events.Count -eq 0) { $null } elseif ($events[0].ts -is [datetime]) { $events[0].ts } else { [datetime]::Parse([string]$events[0].ts, [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::RoundtripKind) }
                if ($contexts.Count -ne 1 -or $contexts[0].AfterWait -ne $false -or $null -eq $acquireAt -or [datetime]$contexts[0].PreviousEndedAt -ge $acquireAt) { $p.Add("the decision before the check: $($contexts.Count) between-items decision(s), previous end [$(if ($contexts.Count -gt 0) { $contexts[0].PreviousEndedAt.ToString('o') })], the acquire event at [$(if ($null -ne $acquireAt) { $acquireAt.ToString('o') })]; the interval must start before the acquire event") }
                $p.ToArray()
            }
        }

        # Row "Mutex zwolniony w trakcie czekania": taken after a wait, with a new decision of idleness, then the L5 calls run.
        if (Test-GateMutexCaseWanted 'gate-mutex-wait-then-taken') {
            Add-IdleCase 'gate-mutex-wait-then-taken' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $script:GateProbeName = $name
                $script:GateProbes = New-Object System.Collections.Generic.List[string]
                $holder = $null
                try {
                    # 4 s: the pipeline must be waiting before the holder gives the mutex back, also on a machine under load (the holder is a thread of this process, so the pipeline starts to wait about 0.3 s later).
                    $holder = Start-LiveRunThreadMutexHolder -Name $name -HoldSeconds 4 -Release $true
                    if (-not $holder.Signaled) { $p.Add('the holder did not take the mutex'); return $p.ToArray() }
                    $run = Invoke-FakePipeline -Temp $temp -Name 'gm-wait' -Items $items -Spec @{ gateMutex = @{ name = $name; waitMinutes = 0.5 }; l5 = $l5Spec } -OnL5Call $probeOnCall
                }
                finally { Stop-LiveRunThreadMutexHolder $holder }
                $after = Get-LiveRunMutexProbe -Name $name
                if ($run.Code -ne 0) { $p.Add("exit $($run.Code), lines [$($run.Lines -join ' | ')]") }
                if (@($run.Lines | Where-Object { $_ -clike "waiting for $name*" }).Count -ne 1) { $p.Add("the lines have no one `waiting for $name` line: [$($run.Lines -join ' | ')]") }
                $events = @(& $gateEvents $run)
                if ($events.Count -ne 2 -or $events[0].ok -ne $true -or $events[0].waited -ne $true -or $events[0].waitedS -lt 1) { $p.Add("gateMutex events: [$(($events | ForEach-Object { $_ | ConvertTo-Json -Compress }) -join ' | ')], expected an acquire with ok true, waited true and waitedS of at least 1") }
                $after4 = @(Get-FakeEvents $run 'idleVerdict' | Where-Object { $null -ne $_.PSObject.Properties['after'] })
                if ($after4.Count -ne 1 -or $after4[0].after -cne 'gate-mutex-wait' -or $after4[0].phase -cne 'between-items' -or $after4[0].idle -ne $true -or $after4[0].next -cne $dn -or $after4[0].thresholdS -le 0) { $p.Add("the decision after the wait: [$($after4 | ConvertTo-Json -Compress)]") }
                if ($script:GateProbes.Count -ne 2 -or @($script:GateProbes | Where-Object { $_ -cne 'held' }).Count -ne 0) { $p.Add("the probe during the L5 calls: [$($script:GateProbes -join ',')], expected held,held") }
                if ($after -cne 'free') { $p.Add("the probe after the run: [$after], expected free") }
                if ($script:LiveRunFakeSeam.L5Calls.Count -ne 2) { $p.Add("the L5 seam was called $($script:LiveRunFakeSeam.L5Calls.Count) time(s), expected 2") }
                $p.ToArray()
            }
        }

        # Row "Uzytkownik wrocil w czasie czekania": the decision after the wait is busy, so the run stops (phase between-items, reason busy) and the mutex goes back.
        if (Test-GateMutexCaseWanted 'gate-mutex-user-returned-during-wait') {
            Add-IdleCase 'gate-mutex-user-returned-during-wait' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $holder = $null
                try {
                    $holder = Start-LiveRunThreadMutexHolder -Name $name -HoldSeconds 4 -Release $true
                    if (-not $holder.Signaled) { $p.Add('the holder did not take the mutex'); return $p.ToArray() }
                    $run = Invoke-FakePipeline -Temp $temp -Name 'gm-returned' -Items $items -Spec @{ gateMutex = @{ name = $name; waitMinutes = 0.5 }; l5 = $l5Spec; afterWait = @{ InputIdleS = 5 } }
                }
                finally { Stop-LiveRunThreadMutexHolder $holder }
                $after = Get-LiveRunMutexProbe -Name $name
                if ($run.Code -ne 2 -or $run.Lines.Count -eq 0 -or $run.Lines[-1] -cnotmatch '^LIVE-RUN could-not-run .+') { $p.Add("exit $($run.Code), last line [$(if ($run.Lines.Count -gt 0) { $run.Lines[-1] })]") }
                foreach ($id in @('desktop:Ns.ClassA', 'desktop:check-checks-module#c-pass', 'check-fake-b#1')) { if (-not (($run.ById[$id] -ceq 'could-not-run busy'))) { $p.Add("the item $id is [$($run.ById[$id])], expected could-not-run busy") } }
                $stop = @(Get-FakeEvents $run 'stop')
                if ($stop.Count -ne 1 -or $stop[0].phase -cne 'between-items' -or $stop[0].reason -cne 'busy') { $p.Add("the stop event: [$($stop | ConvertTo-Json -Compress)]") }
                $decisions = @(Get-FakeEvents $run 'idleVerdict' | Where-Object { $null -ne $_.PSObject.Properties['after'] })
                if ($decisions.Count -ne 1 -or $decisions[0].idle -ne $false -or $decisions[0].reason -cne 'busy') { $p.Add("the decision after the wait: [$($decisions | ConvertTo-Json -Compress)]") }
                if ($script:LiveRunFakeSeam.L5Calls.Count -ne 0 -or $run.Calls.Count -ne 0) { $p.Add("L5 calls $($script:LiveRunFakeSeam.L5Calls.Count), checks $($run.Calls.Count), expected none") }
                $events = @(& $gateEvents $run)
                if ($events.Count -ne 2 -or $events[0].ok -ne $true -or $events[1].action -cne 'release') { $p.Add("gateMutex events: [$(($events | ForEach-Object { $_ | ConvertTo-Json -Compress }) -join ' | ')], expected an acquire and a release") }
                if ($after -cne 'free') { $p.Add("the probe after the run: [$after], expected free") }
                $p.ToArray()
            }
        }

        # Row "Mutex porzucony": a holder that ended without giving the mutex back leaves it abandoned; the run takes it (an `info:` line) and the L5 calls run. This process keeps a handle of the mutex open
        # (it does not take it), because a mutex that no process has open is gone with its last holder and would not be abandoned.
        if (Test-GateMutexCaseWanted 'gate-mutex-abandoned-is-taken') {
            Add-IdleCase 'gate-mutex-abandoned-is-taken' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $keeper = New-Object System.Threading.Mutex($false, $name)
                $holder = $null
                try {
                    $holder = Start-LiveRunThreadMutexHolder -Name $name -HoldSeconds 1 -Release $false
                    if (-not $holder.Signaled) { $p.Add('the holder did not take the mutex'); return $p.ToArray() }
                    if (-not $holder.Holder.WaitEnded(30000)) { $p.Add('the holder did not end'); return $p.ToArray() }
                    $run = Invoke-FakePipeline -Temp $temp -Name 'gm-abandoned' -Items $items -Spec @{ gateMutex = @{ name = $name }; l5 = $l5Spec }
                    $after = Get-LiveRunMutexProbe -Name $name
                }
                finally { Stop-LiveRunThreadMutexHolder $holder; $keeper.Dispose() }
                if ($run.Code -ne 0) { $p.Add("exit $($run.Code), lines [$($run.Lines -join ' | ')]") }
                $events = @(& $gateEvents $run)
                if ($events.Count -ne 2 -or $events[0].ok -ne $true -or $events[0].abandoned -ne $true -or $events[0].waited -ne $false) { $p.Add("gateMutex events: [$(($events | ForEach-Object { $_ | ConvertTo-Json -Compress }) -join ' | ')], expected an acquire with ok true, abandoned true and waited false") }
                if (@($run.Lines | Where-Object { $_ -clike "info: $name was left*" }).Count -ne 1) { $p.Add("the lines have no one `info: $name was left` line: [$($run.Lines -join ' | ')]") }
                if ($script:LiveRunFakeSeam.L5Calls.Count -ne 2) { $p.Add("the L5 seam was called $($script:LiveRunFakeSeam.L5Calls.Count) time(s), expected 2") }
                if ($after -cne 'free') { $p.Add("the probe after the run: [$after], expected free") }
                $p.ToArray()
            }
        }

        # Row "Wyjatek w trakcie L5": the clock throws right after the first L5 call, so the exception leaves the loop; the `finally` of the pipeline gives the mutex back.
        if (Test-GateMutexCaseWanted 'gate-mutex-released-after-exception') {
            Add-IdleCase 'gate-mutex-released-after-exception' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $script:GateProbeName = $name
                $script:GateProbes = New-Object System.Collections.Generic.List[string]
                $script:GateL5Done = $false
                $failingClock = {
                    if ($script:GateL5Done) { throw 'the clock failed after the L5 call' }
                    $script:FakeNow = $script:FakeNow.AddSeconds(1)
                    return $script:FakeNow
                }
                $run = Invoke-FakePipeline -Temp $temp -Name 'gm-exception' -Items $items -Spec @{ gateMutex = @{ name = $name }; l5 = $l5Spec } -Clock $failingClock -OnL5Call { param($Invocation) $script:GateProbes.Add((Get-LiveRunMutexProbe -Name $script:GateProbeName)); $script:GateL5Done = $true }
                $after = Get-LiveRunMutexProbe -Name $name
                if ($run.Code -ne 2 -or $run.Lines.Count -eq 0 -or $run.Lines[-1] -cne 'LIVE-RUN could-not-run none') { $p.Add("exit $($run.Code), last line [$(if ($run.Lines.Count -gt 0) { $run.Lines[-1] })]") }
                if ($script:GateProbes.Count -ne 1 -or $script:GateProbes[0] -cne 'held') { $p.Add("the probe during the L5 call: [$($script:GateProbes -join ',')], expected held") }
                if ($after -cne 'free') { $p.Add("the probe after the run: [$after], expected free") }
                $p.ToArray()
            }
        }

        # Row "Mutex nie powstaje": a mutex name that another kind of object has (an event) cannot be made; the pipeline treats it like a held mutex (`busy`), with the error in the event and no exception.
        if (Test-GateMutexCaseWanted 'gate-mutex-cannot-be-made') {
            Add-IdleCase 'gate-mutex-cannot-be-made' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $blocker = New-Object System.Threading.EventWaitHandle($false, [System.Threading.EventResetMode]::ManualReset, $name)
                try { $run = Invoke-FakePipeline -Temp $temp -Name 'gm-cannot' -Items $items -Spec @{ gateMutex = @{ name = $name }; l5 = $l5Spec } }
                finally { $blocker.Dispose() }
                if ($run.Code -ne 2 -or $run.Lines.Count -eq 0 -or $run.Lines[-1] -cnotmatch '^LIVE-RUN could-not-run .+' -or $run.Lines[-1] -ceq 'LIVE-RUN could-not-run none') { $p.Add("exit $($run.Code), last line [$(if ($run.Lines.Count -gt 0) { $run.Lines[-1] })], err [$($run.Err.Trim())]") }
                foreach ($id in @('desktop:Ns.ClassA', 'desktop:check-checks-module#c-pass')) {
                    if (-not (($run.ById[$id] -ceq 'could-not-run busy'))) { $p.Add("the item $id is [$($run.ById[$id])], expected could-not-run busy") }
                    $row = @(& $itemOf $run $id)
                    if ($row.Count -ne 1 -or [string]$row[0].evidence -cnotlike "*: not run, the gate mutex $name could not be taken (*) (busy)") { $p.Add("evidence of $id is [$(if ($row.Count -gt 0) { $row[0].evidence })]") }
                }
                if (-not (($run.ById['check-fake-b#1'] -ceq 'pass'))) { $p.Add("the check is [$($run.ById['check-fake-b#1'])], expected pass") }
                $events = @(& $gateEvents $run)
                if ($events.Count -ne 1 -or $events[0].ok -ne $false -or [string]$events[0].error -ceq '') { $p.Add("gateMutex events: [$(($events | ForEach-Object { $_ | ConvertTo-Json -Compress }) -join ' | ')], expected one acquire with ok false and an error") }
                if ($script:LiveRunFakeSeam.L5Calls.Count -ne 0) { $p.Add("the L5 seam was called $($script:LiveRunFakeSeam.L5Calls.Count) time(s)") }
                $p.ToArray()
            }
        }

        # Row "Mapa bez pozycji desktop:": a run with no L5 call never touches the mutex, so a held mutex does not make it wait.
        if (Test-GateMutexCaseWanted 'gate-mutex-not-taken-without-l5') {
            Add-IdleCase 'gate-mutex-not-taken-without-l5' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $holder = $null
                try {
                    $holder = Start-LiveRunThreadMutexHolder -Name $name -HoldSeconds 60 -Release $true
                    if (-not $holder.Signaled) { $p.Add('the holder did not take the mutex'); return $p.ToArray() }
                    $run = Invoke-FakePipeline -Temp $temp -Name 'gm-no-l5' -Items @((New-FakeItem 'check-fake-b#1' -Run $b)) -Spec @{ gateMutex = @{ name = $name; waitMinutes = 30 } }
                }
                finally { Stop-LiveRunThreadMutexHolder $holder }
                if ($run.Code -ne 0 -or -not (($run.ById['check-fake-b#1'] -ceq 'pass'))) { $p.Add("exit $($run.Code), results [$(($run.ById.Keys | Sort-Object | ForEach-Object { "$_=$($run.ById[$_])" }) -join '; ')]") }
                if (@(& $gateEvents $run).Count -ne 0) { $p.Add('a run with no L5 call wrote a gateMutex event') }
                if (@($run.Lines | Where-Object { $_ -clike 'waiting for *' }).Count -ne 0) { $p.Add('the run waited for the mutex') }
                $p.ToArray()
            }
        }

        # Row "Mutex porzucony", in the wait: the holder is still there when the run starts to wait, and ends without giving the mutex back. The second `catch` of Enter-LiveRunGateMutex takes it (ok true,
        # abandoned true, waited true, the `info:` line), and the L5 calls run. This process keeps a handle open (see the case before), so that the mutex is abandoned and does not disappear.
        if (Test-GateMutexCaseWanted 'gate-mutex-abandoned-while-waiting') {
            Add-IdleCase 'gate-mutex-abandoned-while-waiting' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $keeper = New-Object System.Threading.Mutex($false, $name)
                $holder = $null
                try {
                    $holder = Start-LiveRunThreadMutexHolder -Name $name -HoldSeconds 4 -Release $false
                    if (-not $holder.Signaled) { $p.Add('the holder did not take the mutex'); return $p.ToArray() }
                    $run = Invoke-FakePipeline -Temp $temp -Name 'gm-abandoned-wait' -Items $items -Spec @{ gateMutex = @{ name = $name; waitMinutes = 0.5 }; l5 = $l5Spec }
                    $after = Get-LiveRunMutexProbe -Name $name
                }
                finally { Stop-LiveRunThreadMutexHolder $holder; $keeper.Dispose() }
                if ($run.Code -ne 0) { $p.Add("exit $($run.Code), lines [$($run.Lines -join ' | ')]") }
                $events = @(& $gateEvents $run)
                if ($events.Count -ne 2 -or $events[0].ok -ne $true -or $events[0].abandoned -ne $true -or $events[0].waited -ne $true) { $p.Add("gateMutex events: [$(($events | ForEach-Object { $_ | ConvertTo-Json -Compress }) -join ' | ')], expected an acquire with ok true, abandoned true and waited true") }
                if (@($run.Lines | Where-Object { $_ -clike "info: $name was left*" }).Count -ne 1) { $p.Add("the lines have no one `info: $name was left` line: [$($run.Lines -join ' | ')]") }
                if ($script:LiveRunFakeSeam.L5Calls.Count -ne 2) { $p.Add("the L5 seam was called $($script:LiveRunFakeSeam.L5Calls.Count) time(s), expected 2") }
                if ($after -cne 'free') { $p.Add("the probe after the run: [$after], expected free") }
                $p.ToArray()
            }
        }

        # A map with L5 items and no check: nothing comes after the L5 calls, so the mutex goes back at the end of the loop (and not at the first check).
        if (Test-GateMutexCaseWanted 'gate-mutex-released-with-only-l5-items') {
            Add-IdleCase 'gate-mutex-released-with-only-l5-items' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $run = Invoke-FakePipeline -Temp $temp -Name 'gm-only-l5' -Items @($items[0], $items[1]) -Spec @{ gateMutex = @{ name = $name }; l5 = $l5Spec }
                $after = Get-LiveRunMutexProbe -Name $name
                if ($run.Code -ne 0) { $p.Add("exit $($run.Code), lines [$($run.Lines -join ' | ')]") }
                $sequence = & $sequenceOf $run
                if ($sequence -cne 'lock,gate-acquire,l5-dotnet,l5-cases,gate-release,lock') { $p.Add("the order of the events is [$sequence], expected the mutex given back after the last L5 call and before the lock") }
                if ($after -cne 'free') { $p.Add("the probe after the run: [$after], expected free") }
                $p.ToArray()
            }
        }

        # Row "Mutex zajety", with real input during the wait (review of 6.16): the decision before the first check counts the input from the start of the failed wait, because the watch of the input did not
        # run during it. A real clock and facts read at the time of the decision: input 2 s before the decision, after a wait of 6 s, is input in the wait, so the run stops before the check. With the
        # interval counted from the end of the wait the check would run.
        if (Test-GateMutexCaseWanted 'gate-mutex-input-during-failed-wait-stops-checks') {
            Add-IdleCase 'gate-mutex-input-during-failed-wait-stops-checks' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $holder = $null
                try {
                    $holder = Start-LiveRunThreadMutexHolder -Name $name -HoldSeconds 60 -Release $true
                    if (-not $holder.Signaled) { $p.Add('the holder did not take the mutex'); return $p.ToArray() }
                    $spec = @{ gateMutex = @{ name = $name; waitMinutes = 0.1 }; l5 = $l5Spec; decisions = @(@{}, @{}, @{ inputReadNow = $true; InputIdleS = 2 }) }
                    $run = Invoke-FakePipeline -Temp $temp -Name 'gm-held-input' -Items $items -Spec $spec -Clock { [datetime]::UtcNow }
                }
                finally { Stop-LiveRunThreadMutexHolder $holder }
                if ($run.Code -ne 2 -or $run.Lines.Count -eq 0 -or $run.Lines[-1] -cnotmatch '^LIVE-RUN could-not-run .+' -or $run.Lines[-1] -ceq 'LIVE-RUN could-not-run none') { $p.Add("exit $($run.Code), last line [$(if ($run.Lines.Count -gt 0) { $run.Lines[-1] })]") }
                foreach ($id in @('desktop:Ns.ClassA', 'desktop:check-checks-module#c-pass', 'check-fake-b#1')) { if (-not (($run.ById[$id] -ceq 'could-not-run busy'))) { $p.Add("the item $id is [$($run.ById[$id])], expected could-not-run busy") } }
                if ($run.Calls.Count -ne 0 -or $script:LiveRunFakeSeam.L5Calls.Count -ne 0) { $p.Add("checks started $($run.Calls.Count), L5 calls $($script:LiveRunFakeSeam.L5Calls.Count), expected none: the input in the wait must stop the run before the check") }
                $stop = @(Get-FakeEvents $run 'stop')
                if ($stop.Count -ne 1 -or $stop[0].phase -cne 'between-items' -or $stop[0].reason -cne 'busy' -or @($stop[0].keys) -cnotcontains $b) { $p.Add("the stop event: [$($stop | ConvertTo-Json -Compress)], expected one, between-items, busy, with the check") }
                $verdicts = @(Get-FakeEvents $run 'idleVerdict' | Where-Object { $_.phase -ceq 'between-items' })
                if ($verdicts.Count -ne 1 -or $verdicts[0].idle -ne $false -or $verdicts[0].next -cne $b -or $verdicts[0].thresholdS -lt 4) { $p.Add("the decision before the check: [$($verdicts | ConvertTo-Json -Compress)], expected busy with a threshold of at least 4 s (the wait)") }
                $events = @(& $gateEvents $run)
                if ($events.Count -ne 1 -or $events[0].ok -ne $false -or $events[0].waited -ne $true) { $p.Add("gateMutex events: [$(($events | ForEach-Object { $_ | ConvertTo-Json -Compress }) -join ' | ')], expected one acquire with ok false") }
                $p.ToArray()
            }
        }

        # Row "Mutex zwolniony w trakcie czekania", with real input during the wait (review of 6.16): the decision after a wait that took the mutex counts the input from the start of the wait. A real clock
        # and facts read at the time of the decision: input 2 s before the decision, after a wait of about 5 s, is input in the wait, so the run stops before the L5 calls.
        if (Test-GateMutexCaseWanted 'gate-mutex-input-during-wait-stops-l5') {
            Add-IdleCase 'gate-mutex-input-during-wait-stops-l5' {
                $p = New-Object System.Collections.Generic.List[string]
                $name = & $newName
                $holder = $null
                try {
                    $holder = Start-LiveRunThreadMutexHolder -Name $name -HoldSeconds 5 -Release $true
                    if (-not $holder.Signaled) { $p.Add('the holder did not take the mutex'); return $p.ToArray() }
                    $spec = @{ gateMutex = @{ name = $name; waitMinutes = 0.5 }; l5 = $l5Spec; afterWait = @{ inputReadNow = $true; InputIdleS = 2 } }
                    $run = Invoke-FakePipeline -Temp $temp -Name 'gm-wait-input' -Items $items -Spec $spec -Clock { [datetime]::UtcNow }
                }
                finally { Stop-LiveRunThreadMutexHolder $holder }
                $after = Get-LiveRunMutexProbe -Name $name
                if ($run.Code -ne 2) { $p.Add("exit $($run.Code), lines [$($run.Lines -join ' | ')]") }
                if ($script:LiveRunFakeSeam.L5Calls.Count -ne 0 -or $run.Calls.Count -ne 0) { $p.Add("L5 calls $($script:LiveRunFakeSeam.L5Calls.Count), checks $($run.Calls.Count), expected none: the input in the wait must stop the run") }
                $decisions = @(Get-FakeEvents $run 'idleVerdict' | Where-Object { $null -ne $_.PSObject.Properties['after'] })
                if ($decisions.Count -ne 1 -or $decisions[0].idle -ne $false -or $decisions[0].thresholdS -lt 3) { $p.Add("the decision after the wait: [$($decisions | ConvertTo-Json -Compress)], expected busy with a threshold of at least 3 s (the wait)") }
                if ($after -cne 'free') { $p.Add("the probe after the run: [$after], expected free") }
                $p.ToArray()
            }
        }
    }
    finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
}

# --- L5 (ticket 6.15): the result of the items `desktop:` from a TRX and from CASE lines, on fake input ---

function New-FakeTrxText {
    # A fake TRX (TeamTest 2010). Each row of -Rows ({ Class; Method; Outcome; Message | StdOut }) is a UnitTest with an id of its own and one result: rows with the same Class and Method are the rows of a theory.
    param([object[]]$Rows)
    $esc = { param($Text) return [System.Security.SecurityElement]::Escape([string]$Text) }
    $units = New-Object System.Text.StringBuilder
    $results = New-Object System.Text.StringBuilder
    $number = 0
    foreach ($row in $Rows) {
        $number++
        [void]$units.Append("<UnitTest id=`"u$number`" name=`"$(& $esc $row.Method)`"><TestMethod className=`"$(& $esc $row.Class)`" name=`"$(& $esc $row.Method)`" /></UnitTest>")
        $output = ''
        if ($row.ContainsKey('Message')) { $output = "<Output><ErrorInfo><Message>$(& $esc $row.Message)</Message></ErrorInfo></Output>" }
        elseif ($row.ContainsKey('StdOut')) { $output = "<Output><StdOut>$(& $esc $row.StdOut)</StdOut></Output>" }
        [void]$results.Append("<UnitTestResult testId=`"u$number`" testName=`"$(& $esc $row.Class).$(& $esc $row.Method)(x: $number)`" outcome=`"$($row.Outcome)`">$output</UnitTestResult>")
    }
    return ('<?xml version="1.0" encoding="UTF-8"?><TestRun id="fake" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>' + $results.ToString() + '</Results><TestDefinitions>' + $units.ToString() + '</TestDefinitions></TestRun>')
}

function New-FakeTrxRows {
    # The rows of one test of one class, one for each outcome (a theory when there is more than one).
    param([string]$Class, [string]$Method, [string[]]$Outcomes, [string]$Message = $null)
    $rows = New-Object System.Collections.Generic.List[object]
    foreach ($outcome in $Outcomes) {
        $row = @{ Class = $Class; Method = $Method; Outcome = $outcome }
        if (-not [string]::IsNullOrEmpty($Message) -and $outcome -ceq 'NotExecuted') { $row['Message'] = $Message }
        $rows.Add($row)
    }
    # The comma keeps the list a list when it has one row: the caller adds lists with `+`.
    return ,$rows.ToArray()
}

function Write-FakeTrxFile {
    # Test only (ticket 6.24). Writes the fake TRX -Text of the call number -Number in the layout per-module of the MTP runner (`--results-directory-layout per-module`): <Folder>\Fake<n>.Tests\net10.0_x64\fake-<n>.trx.
    # One function for the seam of the pipeline child and for Get-FakeDesktop: one place that knows the layout. Returns the path of the file.
    param([string]$Folder, [int]$Number, [string]$Text)
    $directory = Join-Path $Folder "Fake$Number.Tests\net10.0_x64"
    [void](New-Item -ItemType Directory -Path $directory -Force)
    $path = Join-Path $directory "fake-$Number.trx"
    [System.IO.File]::WriteAllText($path, $Text)
    return $path
}

function Get-FakeDesktop {
    # The L5 judgment on fake input: -TrxTexts are the texts of TRX files that are written to a folder of -Temp (one test module each, Write-FakeTrxFile) and read by Read-LiveRunTrx ($null: the call did not run, no TRX); -CaseLines are the lines of the `cases` call; -TrxFolder is a folder that is read as it is (nothing is written).
    # Returns Plan, All (the results, in order), ById and Trx (what Read-LiveRunTrx read).
    param([object[]]$Items, [string]$Temp, [string[]]$TrxTexts = $null, [string[]]$CaseLines = $null, [System.Collections.IDictionary]$Stopped = $null, [string]$TrxFolder = '')
    $plan = Get-LiveRunPlan -Items $Items
    $trx = $null
    if ($TrxFolder.Length -gt 0) { $trx = Read-LiveRunTrx -Folder $TrxFolder }
    elseif ($null -ne $TrxTexts) {
        $folder = Join-Path $Temp ('trx-' + [Guid]::NewGuid().ToString('N'))
        [void](New-Item -ItemType Directory -Path $folder -Force)
        $number = 0
        foreach ($text in $TrxTexts) { $number++; Write-FakeTrxFile -Folder $folder -Number $number -Text $text }
        $trx = Read-LiveRunTrx -Folder $folder
    }
    $all = @(Get-LiveRunDesktopResults -Items $Items -Plan $plan -Trx $trx -CaseLines $CaseLines -Stopped $Stopped)
    $byId = @{}
    foreach ($result in $all) { $byId[$result.Id] = $result }
    return [pscustomobject]@{ Plan = $plan; All = $all; ById = $byId; Trx = $trx }
}

function Invoke-L5Cases {
    # The rules of l5.ps1 and of the L5 part of plan.ps1 on a fake TRX and fake CASE lines: no process starts, no desktop test runs. -BreakRule runs these cases too.
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-l5-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $temp -Force)
    try {
        $dn = $script:LiveRunL5DotnetRun
        $cs = $script:LiveRunL5CasesRun
        $classA = 'Ns.ClassA'
        $idA = "desktop:$classA"
        $itemA = New-FakeItem $idA -Run $dn
        $caseId = { param([string]$Case) return "desktop:check-checks-module#$Case" }
        $caseItem = { param([string]$Case) return (New-FakeItem (& $caseId $Case) -Run $cs) }

        # The kind of an item, the commands and the reasons.
        $kinds = @(((Get-LiveRunL5Kind -Item $itemA)), (Get-LiveRunL5Kind -Item (& $caseItem 'x')), (Get-LiveRunL5Kind -Item (New-FakeItem 'desktop:check-other#x' -Run $cs)), (Get-LiveRunL5Kind -Item (New-FakeItem 'check-fake-a#1' -Run 'tools/check-fake-a.ps1')))
        Add-LiveRunCase 'l5-kind-of-an-item' (($kinds -join ',') -ceq 'dotnet,cases,none,') "kinds [$($kinds -join ',')]"
        $dotnetCommand = Get-LiveRunL5Command -Kind 'dotnet' -Root 'C:\repo' -OutDir 'C:\out dir\l5\dotnet' -SystemRoot 'C:\Windows'
        $casesCommand = Get-LiveRunL5Command -Kind 'cases' -Root 'C:\repo' -OutDir 'C:\out\l5\cases' -SystemRoot 'C:\Windows'
        $commandWrong = New-Object System.Collections.Generic.List[string]
        if ($dotnetCommand.Path -cne 'dotnet' -or ($dotnetCommand.Arguments -join '|') -cne 'test|C:\repo\MediaStation.slnx|--filter|Category=Desktop|--report-xunit-trx|--results-directory|C:\out dir\l5\dotnet|--results-directory-layout|per-module') { $commandWrong.Add("dotnet: $($dotnetCommand.Path) [$($dotnetCommand.Arguments -join '|')]") }
        if ($dotnetCommand.Text -cne 'dotnet test C:\repo\MediaStation.slnx --filter Category=Desktop --report-xunit-trx --results-directory "C:\out dir\l5\dotnet" --results-directory-layout per-module') { $commandWrong.Add("dotnet text: $($dotnetCommand.Text)") }
        if ($casesCommand.Path -cne 'C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe' -or ($casesCommand.Arguments -join '|') -cne '-NoProfile|-NonInteractive|-ExecutionPolicy|Bypass|-File|C:\repo\tools\check-checks-module.ps1|-DesktopOnly') { $commandWrong.Add("cases: $($casesCommand.Path) [$($casesCommand.Arguments -join '|')]") }
        if (@($dotnetCommand.Arguments | Where-Object { $_ -ceq '--logger' }).Count -ne 0) { $commandWrong.Add('dotnet has --logger: the runner of global.json (MTP) has no such option') }
        $commandThrew = $false
        try { [void](Get-LiveRunL5Command -Kind 'none' -Root 'C:\repo' -OutDir 'C:\out' -SystemRoot 'C:\Windows') } catch { $commandThrew = $true }
        if (-not $commandThrew) { $commandWrong.Add('a kind with no source did not throw') }
        Add-LiveRunCase 'l5-command-lines' ($commandWrong.Count -eq 0) ($commandWrong -join '; ')
        $stepReasonWrong = New-Object System.Collections.Generic.List[string]
        foreach ($reason in @('no-test', 'skipped', 'no-map-item')) {
            if ((Get-StepReasonResult -Reason $reason) -cne '') { $stepReasonWrong.Add("$reason has the result $(Get-StepReasonResult -Reason $reason) in the module") }
        }
        if (@(Get-StepLineProblems -Lines @('STEP 1 COULD-NOT-RUN no-test') -Steps @('1')).Count -eq 0) { $stepReasonWrong.Add('a STEP line with the reason no-test is accepted') }
        Add-LiveRunCase 'l5-reasons-are-not-step-reasons' ($stepReasonWrong.Count -eq 0) ($stepReasonWrong -join '; ')

        # Ticket 6.24 (c): the TRX options of the L5 call are the ones of the step `dotnet-test` of the gate, read from its syntax tree. The gate is not changed: copies of it in the folder of the case are the negative cases.
        if ($BreakRule -eq '') {
            $syncProblems = New-Object System.Collections.Generic.List[string]
            $gatePath = Join-Path $PSScriptRoot 'run-gates.ps1'
            $gateArguments = Get-LiveRunGateDotnetTestArguments -Path $gatePath
            $l5Arguments = @((Get-LiveRunL5Command -Kind 'dotnet' -Root 'C:\repo' -OutDir 'C:\out dir\l5\dotnet').Arguments)
            foreach ($problem in @(Get-LiveRunL5TrxOptionProblems -GateArguments $gateArguments -L5Arguments $l5Arguments)) { $syncProblems.Add("true sources: $problem") }
            $mutatedL5 = @($l5Arguments | ForEach-Object { if ($_ -ceq '--report-xunit-trx') { '--logger'; 'trx' } else { $_ } })
            $noLayout = @($l5Arguments | Select-Object -First ($l5Arguments.Count - 2))
            $mutantProblems = [ordered]@{
                'L5 with --logger trx' = @(Get-LiveRunL5TrxOptionProblems -GateArguments $gateArguments -L5Arguments $mutatedL5)
                'L5 with no layout' = @(Get-LiveRunL5TrxOptionProblems -GateArguments $gateArguments -L5Arguments $noLayout)
            }
            $loggerProblems = @($mutantProblems['L5 with --logger trx'])
            if (@($loggerProblems | Where-Object { $_ -clike '*no ''--report-xunit-trx''*' }).Count -eq 0 -or @($loggerProblems | Where-Object { $_ -clike '*--logger is not an option*' }).Count -eq 0) { $syncProblems.Add("L5 with --logger trx: the problems do not name the missing --report-xunit-trx and the --logger [$($loggerProblems -join ' | ')]") }
            if (@($mutantProblems['L5 with no layout']).Count -eq 0) { $syncProblems.Add('L5 with no --results-directory-layout has no problem') }
            $gateText = [System.IO.File]::ReadAllText($gatePath)
            $gateCopies = [ordered]@{
                'gate with --report-trx' = $gateText.Replace('--report-xunit-trx', '--report-trx')
                'gate with no layout' = $gateText.Replace(' --results-directory-layout per-module', '')
                'gate with no dotnet-test' = $gateText.Replace("Name = 'dotnet-test'", "Name = 'dotnet-tes'")
            }
            foreach ($name in $gateCopies.Keys) {
                $copyPath = Join-Path $temp ('run-gates-copy-' + [Guid]::NewGuid().ToString('N') + '.ps1')
                [System.IO.File]::WriteAllText($copyPath, $gateCopies[$name])
                $copyProblems = @(Get-LiveRunL5TrxOptionProblems -GateArguments (Get-LiveRunGateDotnetTestArguments -Path $copyPath) -L5Arguments $l5Arguments)
                if ($gateCopies[$name] -ceq $gateText) { $syncProblems.Add("[$name] is the true gate: the text to change was not found") }
                elseif ($copyProblems.Count -eq 0) { $syncProblems.Add("[$name] has no problem") }
            }
            Add-LiveRunCase 'l5-dotnet-trx-options-are-the-gate-ones' ($syncProblems.Count -eq 0) ($syncProblems -join "`n")
        }

        # Ticket 6.24 (d), the pure part: the verdict on the exit code and the output of a call of the real command shape on an empty filter. 8 and 0 are the only good codes; a handshake failure is never good.
        $probeCases = @(
            @{ Code = 8; Lines = @(); Good = $true }, @{ Code = 0; Lines = @(); Good = $true }, @{ Code = 5; Lines = @('Handshake failures:'); Good = $false }, @{ Code = 8; Lines = @('Handshake failures:'); Good = $false }
            @{ Code = 1; Lines = @(); Good = $false }, @{ Code = -1; Lines = @('live-run: the process could not be started: dotnet (x)'); Good = $false }, @{ Code = 8; Lines = @('live-run: the call passed its time limit of 5 min; its process tree was stopped'); Good = $false })
        $probeWrong = New-Object System.Collections.Generic.List[string]
        foreach ($probe in $probeCases) {
            $found = @(Get-LiveRunL5ProbeProblems -ExitCode $probe.Code -Lines ([string[]]$probe.Lines))
            if (($found.Count -eq 0) -ne $probe.Good) { $probeWrong.Add("exit $($probe.Code), lines [$($probe.Lines -join ' | ')]: problems [$($found -join ' | ')]") }
        }
        Add-LiveRunCase 'l5-probe-verdict-on-fake-output' ($probeWrong.Count -eq 0) ($probeWrong -join '; ')

        # The map and the plan.
        $realItems = @(Read-LiveRunMap -Path $script:MapPath)
        $desktopItems = @($realItems | Where-Object { ([string]$_.id).StartsWith('desktop:', [StringComparison]::Ordinal) })
        $realWrong = New-Object System.Collections.Generic.List[string]
        foreach ($item in $desktopItems) {
            $kind = Get-LiveRunL5Kind -Item $item
            $texts = @(Get-LiveRunTexts -Item $item)
            if (@('dotnet', 'cases') -cnotcontains $kind) { $realWrong.Add("$($item.id): kind [$kind]") }
            elseif ($texts.Count -ne 1 -or $texts[0] -cne (Get-LiveRunL5ExpectedRun -Kind $kind)) { $realWrong.Add("$($item.id): run [$($texts -join ' | ')]") }
        }
        $realPlan = Get-LiveRunPlan -Items $realItems
        $l5Calls = @($realPlan.Invocations | Where-Object { $_.Kind -cne 'check' })
        if ($desktopItems.Count -eq 0) { $realWrong.Add('the real map has no item desktop:') }
        if ($realPlan.L5 -ne 2 -or $l5Calls.Count -ne 2 -or $realPlan.Bad -ne 0) { $realWrong.Add("plan: l5 $($realPlan.L5), calls $($l5Calls.Count), bad $($realPlan.Bad)") }
        elseif ($realPlan.Invocations[0].Kind -cne 'l5-dotnet' -or $realPlan.Invocations[1].Kind -cne 'l5-cases' -or @($l5Calls | ForEach-Object { $_.ItemIds.Count } | Measure-Object -Sum).Sum -ne $desktopItems.Count) { $realWrong.Add('the L5 calls are not the first two or do not hold every item desktop:') }
        Add-LiveRunCase 'l5-real-map-desktop-runs' ($realWrong.Count -eq 0) ($realWrong -join '; ')
        $noL5 = Get-LiveRunPlan -Items @((New-FakeItem 'x#1' -Run 'tools/check-fake-a.ps1'))
        $onlyCases = Get-LiveRunPlan -Items @((& $caseItem 'a'), (& $caseItem 'b'), (New-FakeItem 'x#1' -Run 'tools/check-fake-a.ps1'))
        Add-LiveRunCase 'l5-plan-has-a-call-only-for-a-source-with-an-item' ($noL5.L5 -eq 0 -and $noL5.Count -eq 1 -and $onlyCases.L5 -eq 1 -and $onlyCases.Invocations[0].Kind -ceq 'l5-cases' -and $onlyCases.Invocations[0].ItemIds.Count -eq 2 -and $onlyCases.Invocations[0].Key -ceq $cs -and $onlyCases.Count -eq 2) "no L5: $($noL5.L5)/$($noL5.Count); cases only: $($onlyCases.L5)/$($onlyCases.Count)"
        # A check with the very text of an L5 source does not share its call: the Slot and the Kind keep them apart.
        $sameText = Get-LiveRunPlan -Items @((& $caseItem 'a'), (New-FakeItem 'check-checks-module#1' -Run $cs))
        Add-LiveRunCase 'l5-call-and-check-with-the-same-text-stay-apart' ($sameText.Count -eq 2 -and $sameText.Invocations[0].Slot -cne $sameText.Invocations[1].Slot -and $sameText.Invocations[0].Kind -ceq 'l5-cases' -and $sameText.Invocations[1].Kind -ceq 'check') "kinds [$(($sameText.Invocations | ForEach-Object { $_.Kind }) -join ',')]"

        # The TRX: classes.
        $plain = New-FakeTrxText -Rows ((New-FakeTrxRows $classA 'One' @('Passed')) + (New-FakeTrxRows $classA 'Two' @('Passed')))
        $fakePlain = Get-FakeDesktop -Temp $temp -Items @($itemA) -TrxTexts @($plain)
        Add-LiveRunCase 'l5-class-green-plain' ((Test-FakeResult $fakePlain $idA 'pass') -and $fakePlain.ById[$idA].Evidence -ceq 'TRX: 2 row(s) Passed' -and $fakePlain.ById[$idA].MapStatus -ceq 'live-only') ((Format-FakeResults $fakePlain) + " evidence [$($fakePlain.ById[$idA].Evidence)]")
        $theory = New-FakeTrxText -Rows (New-FakeTrxRows $classA 'Theory' @('Passed', 'Passed', 'Passed'))
        $sharedId = '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results><UnitTestResult testId="u1" testName="Ns.ClassA.Theory(x: 1)" outcome="Passed" /><UnitTestResult testId="u1" testName="Ns.ClassA.Theory(x: 2)" outcome="Passed" /></Results><TestDefinitions><UnitTest id="u1" name="Theory"><TestMethod className="Ns.ClassA" name="Theory" /></UnitTest></TestDefinitions></TestRun>'
        $fakeTheory = Get-FakeDesktop -Temp $temp -Items @($itemA) -TrxTexts @($theory)
        $fakeShared = Get-FakeDesktop -Temp $temp -Items @($itemA) -TrxTexts @($sharedId)
        Add-LiveRunCase 'l5-class-green-theory' ((Test-FakeResult $fakeTheory $idA 'pass') -and $fakeTheory.ById[$idA].Evidence -ceq 'TRX: 3 row(s) Passed' -and (Test-FakeResult $fakeShared $idA 'pass') -and $fakeShared.ById[$idA].Evidence -ceq 'TRX: 2 row(s) Passed') ("theory: $(Format-FakeResults $fakeTheory) [$($fakeTheory.ById[$idA].Evidence)]; one testId: $(Format-FakeResults $fakeShared) [$($fakeShared.ById[$idA].Evidence)]")
        $failedTheory = New-FakeTrxText -Rows ((New-FakeTrxRows $classA 'Plain' @('Passed')) + (New-FakeTrxRows $classA 'Theory' @('Passed', 'Passed', 'Failed')))
        $fakeFailedTheory = Get-FakeDesktop -Temp $temp -Items @($itemA) -TrxTexts @($failedTheory)
        Add-LiveRunCase 'l5-theory-one-failed-row-is-fail' ((Test-FakeResult $fakeFailedTheory $idA 'fail') -and $fakeFailedTheory.ById[$idA].Evidence -clike '*1 of 4 row(s) not Passed*Ns.ClassA.Theory (Failed)*') ((Format-FakeResults $fakeFailedTheory) + " evidence [$($fakeFailedTheory.ById[$idA].Evidence)]")
        $outcomes = @('Failed', 'Error', 'Timeout', 'Aborted', 'Inconclusive')
        $outcomeItems = @($outcomes | ForEach-Object { New-FakeItem "desktop:Ns.Outcome$_" -Run $dn })
        $outcomeRows = @()
        foreach ($outcome in $outcomes) { $outcomeRows += (New-FakeTrxRows "Ns.Outcome$outcome" 'Only' @($outcome)) }
        $fakeOutcomes = Get-FakeDesktop -Temp $temp -Items $outcomeItems -TrxTexts @((New-FakeTrxText -Rows $outcomeRows))
        $outcomeWrong = @($outcomes | Where-Object { -not (Test-FakeResult $fakeOutcomes "desktop:Ns.Outcome$_" 'fail') })
        Add-LiveRunCase 'l5-outcome-other-than-passed-is-fail' ($outcomeWrong.Count -eq 0) ("not fail: $($outcomeWrong -join ', '); $(Format-FakeResults $fakeOutcomes)")

        # Nothing to judge: the class or the case has no result. Never `pass`.
        $classB = 'Ns.ClassB'
        $onlyB = New-FakeTrxText -Rows (New-FakeTrxRows $classB 'One' @('Passed'))
        $fakeMissing = Get-FakeDesktop -Temp $temp -Items @($itemA, (New-FakeItem "desktop:$classB" -Run $dn)) -TrxTexts @($onlyB)
        $fakeCaseMissing = Get-FakeDesktop -Temp $temp -Items @((& $caseItem 'present'), (& $caseItem 'gone')) -CaseLines @('edition 5.1', 'CASE PASS present', 'DESKTOPONLY cases=2', 'All module cases passed.')
        Add-LiveRunCase 'l5-class-missing-is-could-not-run' ((Test-FakeResult $fakeMissing $idA 'could-not-run' 'no-test') -and (Test-FakeResult $fakeMissing "desktop:$classB" 'pass') -and (Test-FakeResult $fakeCaseMissing (& $caseId 'gone') 'could-not-run' 'no-test') -and (Test-FakeResult $fakeCaseMissing (& $caseId 'present') 'pass')) ("class: $(Format-FakeResults $fakeMissing); case: $(Format-FakeResults $fakeCaseMissing)")
        $fakeNoFolder = Get-FakeDesktop -Temp $temp -Items @($itemA) -TrxTexts @()
        $fakeNoCall = Get-FakeDesktop -Temp $temp -Items @($itemA)
        $missingFolder = Read-LiveRunTrx -Folder (Join-Path $temp 'no-such-folder')
        Add-LiveRunCase 'l5-no-trx-file-is-no-test' ((Test-FakeResult $fakeNoFolder $idA 'could-not-run' 'no-test') -and (Test-FakeResult $fakeNoCall $idA 'could-not-run' 'no-test') -and $fakeNoFolder.ById[$idA].Evidence -ceq 'no TRX file' -and $fakeNoCall.ById[$idA].Evidence -ceq 'no TRX file' -and $missingFolder.Files -eq 0 -and @($missingFolder.Rows).Count -eq 0) "empty folder: $(Format-FakeResults $fakeNoFolder) [$($fakeNoFolder.ById[$idA].Evidence)]; no call: $(Format-FakeResults $fakeNoCall) [$($fakeNoCall.ById[$idA].Evidence)]"
        $fakeNoRow = Get-FakeDesktop -Temp $temp -Items @($itemA, (New-FakeItem "desktop:$classB" -Run $dn)) -TrxTexts @($onlyB)
        Add-LiveRunCase 'l5-class-with-no-row-says-how-many-files-ran' ($fakeNoRow.ById[$idA].Evidence -ceq 'TRX: no row of this class (1 file(s), 1 row(s))') "evidence [$($fakeNoRow.ById[$idA].Evidence)]"

        # NotRunnable and skips.
        $classC = 'Ns.ClassC'
        $notRunnable = New-FakeTrxText -Rows ((New-FakeTrxRows $classA 'One' @('Passed', 'Passed')) + (New-FakeTrxRows $classA 'Measure' @('NotRunnable')) + (New-FakeTrxRows $classB 'Measure' @('NotRunnable')))
        $fakeNotRunnable = Get-FakeDesktop -Temp $temp -Items @($itemA, (New-FakeItem "desktop:$classB" -Run $dn)) -TrxTexts @($notRunnable)
        Add-LiveRunCase 'l5-not-runnable-is-left-out-and-counted' ((Test-FakeResult $fakeNotRunnable $idA 'pass') -and $fakeNotRunnable.ById[$idA].Evidence -ceq 'TRX: 2 row(s) Passed, 1 NotRunnable left out' -and (Test-FakeResult $fakeNotRunnable "desktop:$classB" 'could-not-run' 'no-test') -and $fakeNotRunnable.ById["desktop:$classB"].Evidence -clike '*1 NotRunnable left out') (Format-FakeResults $fakeNotRunnable)
        $oneSkip = New-FakeTrxText -Rows ((New-FakeTrxRows $classA 'One' @('Passed')) + (New-FakeTrxRows $classA 'Skipped' @('NotExecuted') -Message 'No desktop session here'))
        $fakeOneSkip = Get-FakeDesktop -Temp $temp -Items @($itemA) -TrxTexts @($oneSkip)
        Add-LiveRunCase 'l5-one-skip-is-could-not-run-skipped' ((Test-FakeResult $fakeOneSkip $idA 'could-not-run' 'skipped') -and $fakeOneSkip.ById[$idA].Evidence -clike '*1 row(s) NotExecuted*Ns.ClassA.Skipped*No desktop session here*') ((Format-FakeResults $fakeOneSkip) + " evidence [$($fakeOneSkip.ById[$idA].Evidence)]")
        $foregroundTrx = New-FakeTrxText -Rows (
            (New-FakeTrxRows $classA 'First' @('NotExecuted') -Message 'Skipped: the foreground was lost (DW-310)') + (New-FakeTrxRows $classA 'Second' @('NotExecuted') -Message 'Skipped: the foreground was lost (DW-310)') +
            @(@{ Class = $classB; Method = 'First'; Outcome = 'NotExecuted'; StdOut = 'skipped, see DW-311' }, @{ Class = $classB; Method = 'Second'; Outcome = 'NotExecuted'; StdOut = 'skipped, see DW-311' }) +
            (New-FakeTrxRows $classC 'First' @('NotExecuted') -Message 'Skipped: some other reason') + (New-FakeTrxRows $classC 'Second' @('NotExecuted') -Message 'Skipped: some other reason') +
            (New-FakeTrxRows 'Ns.ClassD' 'First' @('NotExecuted') -Message 'Skipped: DW-310') + (New-FakeTrxRows 'Ns.ClassD' 'Second' @('Passed')))
        $fakeForeground = Get-FakeDesktop -Temp $temp -Items @($itemA, (New-FakeItem "desktop:$classB" -Run $dn), (New-FakeItem "desktop:$classC" -Run $dn), (New-FakeItem 'desktop:Ns.ClassD' -Run $dn)) -TrxTexts @($foregroundTrx)
        Add-LiveRunCase 'l5-two-foreground-skips-is-fail' ((Test-FakeResult $fakeForeground $idA 'fail') -and $fakeForeground.ById[$idA].Evidence -clike '*2 skipped row(s) with a foreground reason*' -and (Test-FakeResult $fakeForeground "desktop:$classB" 'fail') -and (Test-FakeResult $fakeForeground "desktop:$classC" 'could-not-run' 'skipped') -and (Test-FakeResult $fakeForeground 'desktop:Ns.ClassD' 'could-not-run' 'skipped')) ((Format-FakeResults $fakeForeground) + " evidence [$($fakeForeground.ById[$idA].Evidence)]")

        # DW-442: a class that ran with no item.
        $hidden = New-FakeTrxText -Rows ((New-FakeTrxRows $classA 'One' @('Passed')) + (New-FakeTrxRows 'Ns.Hidden' 'One' @('Passed')) + (New-FakeTrxRows 'Ns.AHidden' 'One' @('Passed', 'Passed')))
        $fakeHidden = Get-FakeDesktop -Temp $temp -Items @($itemA) -TrxTexts @($hidden)
        $hiddenIds = @($fakeHidden.All | ForEach-Object { $_.Id })
        $hiddenRow = $fakeHidden.ById['desktop:Ns.Hidden']
        Add-LiveRunCase 'l5-class-without-map-item-is-fail' (($hiddenIds -join ',') -ceq "$idA,desktop:Ns.AHidden,desktop:Ns.Hidden" -and (Test-FakeResult $fakeHidden 'desktop:Ns.Hidden' 'fail' 'no-map-item') -and (Test-FakeResult $fakeHidden 'desktop:Ns.AHidden' 'fail' 'no-map-item') -and $null -eq $hiddenRow.MapStatus -and $hiddenRow.Evidence -clike '*Ns.Hidden*DW-442*') "ids [$($hiddenIds -join ',')], $(Format-FakeResults $fakeHidden)"
        $fakeHiddenStopped = Get-FakeDesktop -Temp $temp -Items @($itemA) -TrxTexts @($hidden) -Stopped @{ "l5:$dn" = [pscustomobject]@{ Reason = 'busy'; Ran = $false; Cause = '' } }
        Add-LiveRunCase 'l5-stopped-call-reports-no-hidden-class' (@($fakeHiddenStopped.All).Count -eq 1 -and (Test-FakeResult $fakeHiddenStopped $idA 'could-not-run' 'busy') -and $fakeHiddenStopped.ById[$idA].Evidence -clike '*not run, the run stopped (busy)*') (Format-FakeResults $fakeHiddenStopped)

        # The TRX files: problems, the name of a test, results with no row.
        $files = Join-Path $temp 'trx-problems'
        [void](New-Item -ItemType Directory -Path (Join-Path $files 'sub') -Force)
        [System.IO.File]::WriteAllText((Join-Path $files 'broken.trx'), 'this is not xml')
        [System.IO.File]::WriteAllText((Join-Path $files 'sub\good.trx'), (New-FakeTrxText -Rows ((New-FakeTrxRows $classA 'One' @('Passed')) + (New-FakeTrxRows $classB 'One' @('Failed')))))
        [System.IO.File]::WriteAllText((Join-Path $files 'no-method.trx'), '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results><UnitTestResult testId="nope" testName="Ns.Lost.Test" outcome="Passed" /></Results><TestDefinitions /></TestRun>')
        $trxProblems = Read-LiveRunTrx -Folder $files
        $verdictsProblems = Get-LiveRunDesktopClassVerdicts -Rows $trxProblems.Rows -Problems $trxProblems.Problems -Files $trxProblems.Files
        $problemA = $verdictsProblems.ByClass[$classA]
        $problemB = $verdictsProblems.ByClass[$classB]
        Add-LiveRunCase 'l5-trx-problem-turns-a-pass-into-no-test' ($trxProblems.Files -eq 3 -and $trxProblems.Problems.Count -eq 2 -and $problemA.Result -ceq 'could-not-run' -and $problemA.Reason -ceq 'no-test' -and $problemA.Evidence -clike '*TRX has a problem*' -and $problemB.Result -ceq 'fail') "files $($trxProblems.Files), problems [$($trxProblems.Problems -join ' | ')], A [$($problemA.Result) $($problemA.Reason)], B [$($problemB.Result)]"
        $misleading = '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results><UnitTestResult testId="u1" testName="Other.Name.Misleading" outcome="Passed" /></Results><TestDefinitions><UnitTest id="u1" name="x"><TestMethod className="Ns.ClassA" name="Real" /></UnitTest></TestDefinitions></TestRun>'
        $fakeMisleading = Get-FakeDesktop -Temp $temp -Items @($itemA) -TrxTexts @($misleading)
        Add-LiveRunCase 'l5-name-of-a-test-comes-from-testmethod' ((Test-FakeResult $fakeMisleading $idA 'pass') -and (@($fakeMisleading.Trx.Rows | Where-Object { $_.Class -ceq 'Ns.ClassA' -and $_.Method -ceq 'Real' }).Count -eq 1)) (Format-FakeResults $fakeMisleading)

        # Ticket 6.24 (b): the layout per-module of the MTP runner, `<folder>\<module>\<tfm>_<arch>\*.trx`, with nothing in the root of the folder. A module with no file leaves its classes with no row.
        $classOfB = 'Ns.ClassB'
        $moduleFolder = Join-Path $temp 'trx-per-module'
        $moduleOne = Join-Path $moduleFolder 'Ns.One.Tests\net10.0_x64'
        $moduleTwo = Join-Path $moduleFolder 'Ns.Two.Tests\net10.0-windows_x64'
        [void](New-Item -ItemType Directory -Path $moduleOne -Force)
        [void](New-Item -ItemType Directory -Path $moduleTwo -Force)
        [System.IO.File]::WriteAllText((Join-Path $moduleOne 'user_host_2026-12-22_00_00_00.000001.trx'), (New-FakeTrxText -Rows (New-FakeTrxRows $classA 'One' @('Passed'))))
        [System.IO.File]::WriteAllText((Join-Path $moduleTwo 'user_host_2026-12-22_00_00_00.000002.trx'), (New-FakeTrxText -Rows (New-FakeTrxRows $classOfB 'One' @('Passed'))))
        $rootTrx = @(Get-ChildItem -LiteralPath $moduleFolder -Filter '*.trx' -File)
        $bothItems = @($itemA, (New-FakeItem "desktop:$classOfB" -Run $dn))
        $fakeBoth = Get-FakeDesktop -Temp $temp -Items $bothItems -TrxFolder $moduleFolder
        $lonelyFolder = Join-Path $temp 'trx-per-module-lonely'
        $lonelyOne = Join-Path $lonelyFolder 'Ns.One.Tests\net10.0_x64'
        [void](New-Item -ItemType Directory -Path $lonelyOne -Force)
        [System.IO.File]::WriteAllText((Join-Path $lonelyOne 'user_host_2026-12-22_00_00_00.000003.trx'), (New-FakeTrxText -Rows (New-FakeTrxRows $classA 'One' @('Passed'))))
        $fakeLonely = Get-FakeDesktop -Temp $temp -Items $bothItems -TrxFolder $lonelyFolder
        Add-LiveRunCase 'l5-reads-per-module-layout' ($rootTrx.Count -eq 0 -and $fakeBoth.Trx.Files -eq 2 -and (Test-FakeResult $fakeBoth $idA 'pass') -and (Test-FakeResult $fakeBoth "desktop:$classOfB" 'pass') -and $fakeLonely.Trx.Files -eq 1 -and (Test-FakeResult $fakeLonely $idA 'pass') -and (Test-FakeResult $fakeLonely "desktop:$classOfB" 'could-not-run' 'no-test')) "files in the root $($rootTrx.Count); both: files $($fakeBoth.Trx.Files), $(Format-FakeResults $fakeBoth); one module: files $($fakeLonely.Trx.Files), $(Format-FakeResults $fakeLonely)"

        # The CASE lines.
        $lines = @('edition 5.1', 'CASE PASS save-evidence-record', 'CASE FAIL save-evidence-passthru', '    detail of the failure', '    CASE PASS save-evidence-window', 'DESKTOPONLY cases=3', 'FAILED: 1 problem(s)')
        $caseItems = @((& $caseItem 'save-evidence-record'), (& $caseItem 'save-evidence-passthru'), (& $caseItem 'save-evidence-window'))
        $fakeCases = Get-FakeDesktop -Temp $temp -Items $caseItems -CaseLines $lines
        Add-LiveRunCase 'l5-case-pass-and-fail-lines' ((Test-FakeResult $fakeCases (& $caseId 'save-evidence-record') 'pass') -and (Test-FakeResult $fakeCases (& $caseId 'save-evidence-passthru') 'fail') -and (Test-FakeResult $fakeCases (& $caseId 'save-evidence-window') 'could-not-run' 'no-test') -and $fakeCases.ById[(& $caseId 'save-evidence-record')].Evidence -ceq 'CASE PASS save-evidence-record') (Format-FakeResults $fakeCases)
        Add-LiveRunCase 'l5-case-missing-says-the-last-line' ($fakeCases.ById[(& $caseId 'save-evidence-window')].Evidence -ceq 'no CASE line for save-evidence-window (last line: FAILED: 1 problem(s))') "evidence [$($fakeCases.ById[(& $caseId 'save-evidence-window')].Evidence)]"
        $stoppedCases = Get-FakeDesktop -Temp $temp -Items @((& $caseItem 'a')) -CaseLines @('edition 5.1', 'FAILED: the desktop cases stopped: no display')
        Add-LiveRunCase 'l5-case-run-that-stopped-is-no-test' ((Test-FakeResult $stoppedCases (& $caseId 'a') 'could-not-run' 'no-test') -and $stoppedCases.ById[(& $caseId 'a')].Evidence -clike '*FAILED: the desktop cases stopped: no display*') (Format-FakeResults $stoppedCases)
        $fakeSkip = Get-FakeDesktop -Temp $temp -Items @((& $caseItem 'a')) -CaseLines @('CASE SKIP a: -NoDesktop')
        Add-LiveRunCase 'l5-case-skip-is-skipped' ((Test-FakeResult $fakeSkip (& $caseId 'a') 'could-not-run' 'skipped') -and $fakeSkip.ById[(& $caseId 'a')].Evidence -ceq 'CASE SKIP a: -NoDesktop') (Format-FakeResults $fakeSkip)
        $fakeTwice = Get-FakeDesktop -Temp $temp -Items @((& $caseItem 'a'), (& $caseItem 'b'), (& $caseItem 'c')) -CaseLines @('CASE PASS a', 'CASE PASS a', 'CASE PASS b', 'CASE FAIL b', 'CASE ', 'CASE MAYBE c', 'CASE  c')
        Add-LiveRunCase 'l5-case-twice-is-fail-and-a-bad-line-makes-no-row' ((Test-FakeResult $fakeTwice (& $caseId 'a') 'fail') -and $fakeTwice.ById[(& $caseId 'a')].Evidence -clike '*printed twice*' -and (Test-FakeResult $fakeTwice (& $caseId 'b') 'fail') -and (Test-FakeResult $fakeTwice (& $caseId 'c') 'could-not-run' 'no-test') -and $fakeTwice.ById[(& $caseId 'c')].Evidence -clike '*bad CASE line: CASE *') ((Format-FakeResults $fakeTwice) + " evidence [$($fakeTwice.ById[(& $caseId 'c')].Evidence)]")
        $fakeNoLines = Get-FakeDesktop -Temp $temp -Items @((& $caseItem 'a'))
        Add-LiveRunCase 'l5-case-call-with-no-line-is-no-test' ((Test-FakeResult $fakeNoLines (& $caseId 'a') 'could-not-run' 'no-test') -and $fakeNoLines.ById[(& $caseId 'a')].Evidence -ceq 'no CASE line for a') ((Format-FakeResults $fakeNoLines) + " evidence [$($fakeNoLines.ById[(& $caseId 'a')].Evidence)]")

        # A `run` that is not the source of L5, and a stop.
        $listRun = New-FakeItem 'desktop:Ns.ListRun' -Run @($dn, "$dn --no-build")
        $fakeBadRun = Get-FakeDesktop -Temp $temp -TrxTexts @() -CaseLines @() -Items @((New-FakeItem 'desktop:Ns.OtherRun' -Run 'dotnet test x'), (New-FakeItem (& $caseId 'wrong') -Run 'tools/check-checks-module.ps1'), (New-FakeItem 'desktop:check-other#c' -Run 'tools/check-other.ps1'), $listRun, (New-FakeItem 'desktop:Ns.NoRun'), $itemA)
        Add-LiveRunCase 'l5-bad-run-of-an-item-desktop' ((Test-FakeResult $fakeBadRun 'desktop:Ns.OtherRun' 'fail' 'bad-run') -and (Test-FakeResult $fakeBadRun (& $caseId 'wrong') 'fail' 'bad-run') -and (Test-FakeResult $fakeBadRun 'desktop:check-other#c' 'fail' 'bad-run') -and $fakeBadRun.ById['desktop:check-other#c'].Evidence -ceq 'no L5 source for check-other' -and (Test-FakeResult $fakeBadRun 'desktop:Ns.ListRun' 'fail' 'bad-run') -and (Test-FakeResult $fakeBadRun 'desktop:Ns.NoRun' 'fail' 'bad-run') -and (Test-FakeResult $fakeBadRun $idA 'could-not-run' 'no-test')) (Format-FakeResults $fakeBadRun)
        $stop = @{ "l5:$dn" = [pscustomobject]@{ Reason = 'user-returned'; Ran = $true; Cause = '' } }
        $fakeStopped = Get-FakeDesktop -Temp $temp -Items @($itemA, (& $caseItem 'a')) -TrxTexts @($plain) -CaseLines @('CASE PASS a') -Stopped $stop
        Add-LiveRunCase 'l5-stopped-call-gives-could-not-run-and-reads-no-line' ((Test-FakeResult $fakeStopped $idA 'could-not-run' 'user-returned') -and $fakeStopped.ById[$idA].Evidence -clike '*real input during the invocation*' -and (Test-FakeResult $fakeStopped (& $caseId 'a') 'pass')) (Format-FakeResults $fakeStopped)

        # The join of the results in the order of the map.
        $mixedItems = @((New-FakeItem 'check-fake-a#1' -Run 'tools/check-fake-a.ps1'), $itemA, (New-FakeItem 'check-fake-a#2' -Run 'tools/check-fake-a.ps1'), (& $caseItem 'a'))
        $checkRows = @(
            [pscustomobject]@{ Id = 'check-fake-a#1'; MapStatus = 'live-only'; Result = 'pass'; Reason = ''; Evidence = '' }
            [pscustomobject]@{ Id = 'check-fake-a#2'; MapStatus = 'live-only'; Result = 'pass'; Reason = ''; Evidence = '' })
        $desktopRows = @(
            [pscustomobject]@{ Id = $idA; MapStatus = 'live-only'; Result = 'pass'; Reason = ''; Evidence = '' }
            [pscustomobject]@{ Id = (& $caseId 'a'); MapStatus = 'live-only'; Result = 'pass'; Reason = ''; Evidence = '' }
            [pscustomobject]@{ Id = 'desktop:Ns.Hidden'; MapStatus = $null; Result = 'fail'; Reason = 'no-map-item'; Evidence = '' })
        $joined = @(Join-LiveRunResults -Items $mixedItems -Checks $checkRows -Desktop $desktopRows)
        Add-LiveRunCase 'l5-results-are-joined-in-the-order-of-the-map' (($joined | ForEach-Object { $_.Id }) -join ',' -ceq "check-fake-a#1,$idA,check-fake-a#2,$(& $caseId 'a'),desktop:Ns.Hidden") "ids [$(($joined | ForEach-Object { $_.Id }) -join ',')]"
        $reportRows = (New-LiveRunReport -RunId 'r' -Trigger 'probe' -StartedAt 's' -EndedAt 'e' -Verdict 'red' -Results $desktopRows).items
        Add-LiveRunCase 'l5-report-writes-a-null-map-status' ($reportRows[0].mapStatus -ceq 'live-only' -and $null -eq $reportRows[2].mapStatus -and $reportRows[2].reason -ceq 'no-map-item') "map statuses [$(($reportRows | ForEach-Object { if ($null -eq $_.mapStatus) { 'null' } else { $_.mapStatus } }) -join ',')]"
    }
    finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
}

# Ticket 6.24 (d): a real call of the L5 command shape, on an empty filter. Test only; no test of the class `Desktop` runs, no window opens, nothing of the Netflix account is touched.

function Get-L5BuildProblems {
    # Test only (ticket 6.24). The problems of a repository folder -Root that has no build of its test projects: every `tests\<folder>\<name>.Tests.csproj` must have `<folder>\bin\Debug\*\<name>.dll`. The call of the
    # real command uses `--no-build`, so a missing build must be a red case with a reason and never a PASS. A root with no test project is a problem too.
    param([string]$Root)
    $problems = New-Object System.Collections.Generic.List[string]
    $tests = Join-Path $Root 'tests'
    $found = 0
    if (Test-Path -LiteralPath $tests -PathType Container) {
        foreach ($directory in @(Get-ChildItem -LiteralPath $tests -Directory)) {
            foreach ($project in @(Get-ChildItem -LiteralPath $directory.FullName -Filter '*.Tests.csproj' -File)) {
                $found++
                $name = [System.IO.Path]::GetFileNameWithoutExtension($project.Name)
                $bin = Join-Path $directory.FullName 'bin\Debug'
                $dlls = @()
                if (Test-Path -LiteralPath $bin -PathType Container) { $dlls = @(Get-ChildItem -LiteralPath $bin -Filter "$name.dll" -File -Recurse) }
                if ($dlls.Count -eq 0) { $problems.Add("no build: $($project.Name) has no bin\Debug\*\$name.dll; build the test projects first (dotnet build MediaStation.slnx, or the gate step dotnet-test)") }
            }
        }
    }
    if ($found -eq 0) { $problems.Add("no build: $Root has no tests\*\*.Tests.csproj") }
    return $problems.ToArray()
}

function Invoke-L5RealCommandCases {
    # Ticket 6.24 (d): the command of L5 (the real Get-LiveRunL5Command) runs for real, with `--no-build` and a filter that selects no test (`Category=Desktop&FullyQualifiedName=No.Such.Test`). The runner of global.json
    # is Microsoft.Testing.Platform: it must end with the code 8 (no test ran) or 0, with no "Handshake failure", and must write TRX files in the layout per-module with no row and no problem. A command with an
    # option that the runner does not know (`--logger trx`) ends with the code 5 and no file. Not a test of the class Desktop and not a live check: no window, no foreground, no Netflix. -Temp is the folder of the cases.
    param([string]$Temp)
    # The negative case first: no build is a red case with a reason, and no process starts.
    $buildRoot = Join-Path $Temp 'l5-build-root'
    $project = Join-Path $buildRoot 'tests\X.Tests'
    [void](New-Item -ItemType Directory -Path $project -Force)
    [System.IO.File]::WriteAllText((Join-Path $project 'X.Tests.csproj'), '<Project />')
    $noBuild = @(Get-L5BuildProblems -Root $buildRoot)
    $noTests = @(Get-L5BuildProblems -Root (Join-Path $Temp 'l5-no-such-root'))
    [void](New-Item -ItemType Directory -Path (Join-Path $project 'bin\Debug\net10.0') -Force)
    [System.IO.File]::WriteAllText((Join-Path $project 'bin\Debug\net10.0\X.Tests.dll'), 'x')
    $built = @(Get-L5BuildProblems -Root $buildRoot)
    Add-LiveRunCase 'l5-real-command-needs-a-build' ($noBuild.Count -eq 1 -and $noBuild[0] -clike 'no build: X.Tests.csproj has no bin\Debug\*\X.Tests.dll; build the test projects first*' -and $noTests.Count -eq 1 -and $noTests[0] -clike 'no build: *has no tests\*\*.Tests.csproj' -and $built.Count -eq 0) "no build [$($noBuild -join ' | ')]; no tests folder [$($noTests -join ' | ')]; built [$($built -join ' | ')]"

    $root = Split-Path -Parent $PSScriptRoot
    $problems = New-Object System.Collections.Generic.List[string]
    $buildProblems = @(Get-L5BuildProblems -Root $root)
    foreach ($problem in $buildProblems) { $problems.Add($problem) }
    $tail = @()
    if ($buildProblems.Count -eq 0) {
        $outDir = Join-Path $Temp 'l5-real\dotnet'
        $command = Get-LiveRunL5Command -Kind 'dotnet' -Root $root -OutDir $outDir
        $list = @($command.Arguments)
        $arguments = New-Object System.Collections.Generic.List[string]
        $filters = 0
        for ($i = 0; $i -lt $list.Count; $i++) {
            $argument = [string]$list[$i]
            if ($argument -ceq 'Category=Desktop' -and $i -gt 0 -and [string]$list[$i - 1] -ceq '--filter') { $argument = 'Category=Desktop&FullyQualifiedName=No.Such.Test'; $filters++ }
            $arguments.Add($argument)
            if ($argument -clike '*MediaStation.slnx') { $arguments.Add('--no-build') }
        }
        if ($filters -ne 1) { $problems.Add("the command has $filters values of --filter Category=Desktop, expected 1: [$($list -join ' ')]") }
        else {
            $dotnet = 'dotnet'
            $application = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($null -ne $application) { $dotnet = [string]$application.Source }
            $watch = [System.Diagnostics.Stopwatch]::StartNew()
            $run = Invoke-LiveRunProcess -Path $dotnet -Arguments $arguments.ToArray() -WorkingDirectory $root -TimeoutMinutes 5
            $watch.Stop()
            $tail = @($run.Lines | Select-Object -Last 6)
            foreach ($problem in @(Get-LiveRunL5ProbeProblems -ExitCode $run.ExitCode -Lines @($run.Lines))) { $problems.Add($problem) }
            $read = Read-LiveRunTrx -Folder $outDir
            if (@($read.Problems).Count -ne 0) { $problems.Add("Read-LiveRunTrx: problems [$(@($read.Problems) -join ' | ')]") }
            if (@($read.Rows).Count -ne 0) { $problems.Add("Read-LiveRunTrx: $(@($read.Rows).Count) rows, expected 0 (the filter selects no test)") }
            foreach ($file in @(Get-ChildItem -LiteralPath $outDir -Filter '*.trx' -File -Recurse -ErrorAction SilentlyContinue)) {
                $relative = $file.FullName.Substring($outDir.Length).TrimStart('\')
                if (@($relative.Split('\')).Count -ne 3) { $problems.Add("the TRX file is not in the layout per-module (<module>\<tfm>_<arch>\<file>): $relative") }
            }
            Write-Host ('L5-PROBE exit={0} seconds={1} trx={2}' -f $run.ExitCode, $watch.Elapsed.TotalSeconds.ToString('0.0', [System.Globalization.CultureInfo]::InvariantCulture), $read.Files)
        }
    }
    Add-LiveRunCase 'l5-dotnet-real-command-runs-under-mtp' ($problems.Count -eq 0) (($problems -join "`n") + "`nlast lines [$($tail -join ' | ')]")
}

# --- The start of a real run (ticket 6.17): cases on a temp git repository, fake build steps and fake checks. No real run, no `npm`, no `dotnet publish`, nothing under %LOCALAPPDATA%\MediaStation, no real gate mutex. ---

function Test-StartCaseWanted {
    # The cases of the start run in full with no -BreakRule; with one of the six rules of this group only the case of that rule runs (the one that must be red), and with another rule none.
    param([string]$Case)
    if ($BreakRule -eq '') { return $true }
    switch -CaseSensitive ($BreakRule) {
        'live-run-key' { return ($Case -ceq 'start-live-checks-does-not-switch-on') }
        'worktree-check' { return ($Case -ceq 'start-refuses-linked-worktree') }
        'build-stop' { return ($Case -ceq 'start-build-step-fails-stops') }
        'prepare-failed' { return ($Case -ceq 'start-build-step-fails-stops') }
        'call-limit' { return ($Case -ceq 'process-runner-call-limit') }
        'input-stop' { return ($Case -ceq 'process-runner-input-stop') }
        default { return $false }
    }
}

function Invoke-TestGit {
    # git in the temp repository -Repo with a fixed identity, no hooks and no CRLF conversion; the call is Invoke-LiveRunGit (no GIT_* variable). Returns its result; a failed git is a problem of the case.
    param([string]$Repo, [string[]]$Arguments)
    $options = @('-c', 'user.name=live-run-test', '-c', 'user.email=live-run-test@example.invalid', '-c', 'core.hooksPath=', '-c', 'commit.gpgsign=false', '-c', 'core.autocrlf=false', '-C', $Repo)
    return (Invoke-LiveRunGit -Arguments ($options + $Arguments))
}

function New-LiveRunTestRepo {
    # Test only (ticket 6.17): a git repository (the main checkout, branch master, one commit) in the temp folder -Folder with the files that a run reads: the switch file with -Toml, the map (a green check, a red check
    # and two items `desktop:`), the config and the two fake checks. A fake check prints what it sees: its folder, its working folder, MS_FOREGROUND_LOCK_OWNER, the record and the state of the lock, and __COMPAT_LAYER,
    # and says `STEP 1 PASS` only when the run is right (a folder of the worktree with a `.git`, the variable is the pid of the record, the lock is `own`, no __COMPAT_LAYER); the red one says `STEP 1 FAIL`.
    # -NoGit makes the folder with the files and no repository. The module and the lock reach the checks as LIVE_RUN_FAKE_MODULE and LIVE_RUN_FAKE_LOCK (Invoke-StartRun sets them).
    param([string]$Folder, [string]$Toml = "[workflow]`nlive_run = true`n", [switch]$NoGit, [string]$ConfigJson = '', [string]$ProbeConfigJson = '', [string]$ProbeAssessResult = '', [switch]$MeasureCapture)
    $map = '{ "schemaVersion": 1, "items": [' +
        '{ "id": "check-fake-green#1", "status": "live-only", "run": "tools/check-fake-green.ps1" },' +
        '{ "id": "check-fake-red#1", "status": "live-only", "run": "tools/check-fake-red.ps1" },' +
        '{ "id": "desktop:Ns.ClassA", "status": "live-only", "run": "' + $script:LiveRunL5DotnetRun.Replace('"', '\"') + '" },' +
        '{ "id": "desktop:check-checks-module#c-pass", "status": "live-only", "run": "' + $script:LiveRunL5CasesRun + '" }' +
        '] }'
    $common = @'
param()
$ErrorActionPreference = 'Stop'
Import-Module $env:LIVE_RUN_FAKE_MODULE -Force -DisableNameChecking
$tree = Split-Path -Parent $PSScriptRoot
$lock = $env:LIVE_RUN_FAKE_LOCK
$owner = [string]$env:MS_FOREGROUND_LOCK_OWNER
$record = $null
try { $record = Get-Content -LiteralPath $lock -Raw | ConvertFrom-Json } catch { }
$recordPid = if ($null -ne $record) { [string]$record.pid } else { '' }
$state = Get-ForegroundLockState -Path $lock -OwnerPid 0
$where = (Get-Location).Path
$compat = [string]$env:__COMPAT_LAYER
$gitVars = @(Get-ChildItem Env: | Where-Object { $_.Name -like 'GIT_*' }).Count
"ROOT $PSScriptRoot"
"CWD $where"
"OWNER $owner"
"RECORD $recordPid"
"LOCK $state"
"COMPAT $compat"
"GITENV $gitVars"
'@
    $green = $common + @'

$ok = ($owner -cmatch '^[1-9][0-9]*$') -and ($owner -ceq $recordPid) -and ($state -ceq 'own') -and ($where.TrimEnd('\') -ieq $tree.TrimEnd('\')) -and (Test-Path -LiteralPath (Join-Path $tree '.git')) -and ($compat.Length -eq 0) -and ($gitVars -eq 0)
if ($ok) { 'STEP 1 PASS' } else { 'STEP 1 FAIL' }
exit 0
'@
    $red = $common + "`n'STEP 1 FAIL'`nexit 0`n"
    $files = [ordered]@{
        '_bmad/custom/fp-lead-core.toml' = $Toml
        'tools/coverage-map.json' = $map
        'tools/live-run.config.json' = '{ "schemaVersion": 1, "extraArguments": [] }'
        'tools/check-fake-green.ps1' = $green
        'tools/check-fake-red.ps1' = $red
        'tools/tracked.txt' = "first`n"
        '.gitignore' = "node_modules/`n"
    }
    if ($ConfigJson.Length -gt 0) { $files['tools/live-run.config.json'] = $ConfigJson }
    if ($ProbeConfigJson.Length -gt 0) { $files['tools/drift-probe.config.json'] = $ProbeConfigJson }
    # -ProbeAssessResult (`pass` or `drift`): the three tools of the drift probe as fake `node` scripts in the repository, so the tree of a run has them (the real seam of the probe runs them).
    if ($ProbeAssessResult.Length -gt 0) {
        $dumpJson = (Join-Path $Folder 'dump').Replace('\', '\\')
        # Ticket 7.11: `summary` writes its arguments to <out>\argv.json (so a case can read what the run gave it) and answers like the real tool; `tonight` answers as before.
        $files['tools/drift-probe-summary.mjs'] = "import { mkdirSync, writeFileSync } from 'node:fs';`nconst a = process.argv.slice(2);`nif (a[0] === 'summary') {`n  const out = a[a.indexOf('--out') + 1];`n  mkdirSync(out, { recursive: true });`n  writeFileSync(out + '/argv.json', JSON.stringify(a));`n  console.log(JSON.stringify({ result: 'done', nights: 4, alert: 'none', toast: 'none', summaryPath: out + '/summary.json', unreadable: [] }));`n} else {`n  console.log(JSON.stringify({ result: 'done', ranTonight: false, runId: null }));`n}`n"
        $files['tools/drift-probe-capture.mjs'] = "console.log(JSON.stringify({ result: 'captured', reason: null, detail: null, browseCaptured: true, dumpDir: '$dumpJson' }));`n"
        $files['tools/drift-probe-assess.mjs'] = "console.log(JSON.stringify({ result: '$ProbeAssessResult', reason: null, detail: null, findings: [{ kind: 'l3-red', file: 'browse.html' }], executed: {} }));`n"
    }
    # -MeasureCapture (ticket 7.9): the capture of the measurement as a fake `node` script in the repository: it says its arguments and the lock owner it sees, so the real seam of the measurement can be tried.
    if ($MeasureCapture) {
        $dumpJson = (Join-Path $Folder 'dump').Replace('\', '\\')
        $block = "{ devicesPath: '/accountaccess', devicesKnown: true, devices: 2, activeDevices: 1, currentRows: 1, occupiesScreen: 'yes', billboardVideo: true, domOk: true }"
        $files['tools/drift-probe-capture.mjs'] = "console.log(JSON.stringify({ result: 'captured', reason: null, detail: null, browseCaptured: true, dumpDir: '$dumpJson', measure: $block, args: process.argv.slice(2), owner: process.env.MS_FOREGROUND_LOCK_OWNER ?? '' }));`n"
    }
    foreach ($name in $files.Keys) {
        $path = Join-Path $Folder ($name -replace '/', '\')
        [void][System.IO.Directory]::CreateDirectory((Split-Path -Parent $path))
        [System.IO.File]::WriteAllText($path, [string]$files[$name])
    }
    if ($NoGit) { return $Folder }
    foreach ($arguments in @(@('init', '-b', 'master'), @('add', '-A'), @('commit', '-m', 'test repository'))) {
        $answer = Invoke-TestGit -Repo $Folder -Arguments $arguments
        if ($answer.ExitCode -ne 0) { throw "the test repository could not be made: git $($arguments -join ' ') gave $($answer.ExitCode): $((@($answer.Errors) + @($answer.Lines)) -join ' | ')" }
    }
    return $Folder
}

function New-StartFixture {
    # The folders of one case: <Temp>\<Name>\repo (the test repository), \live-runs (the report folder) with \live-runs\tree (the worktree of the run, as in a real run), foreground.lock and build.log.
    param([string]$Temp, [string]$Name, [string]$Toml = "[workflow]`nlive_run = true`n", [switch]$NoGit, [string]$ConfigJson = '', [string]$ProbeConfigJson = '', [string]$ProbeAssessResult = '', [switch]$MeasureCapture)
    $base = Join-Path $Temp $Name
    $repo = Join-Path $base 'repo'
    [void](New-LiveRunTestRepo -Folder $repo -Toml $Toml -NoGit:$NoGit -ConfigJson $ConfigJson -ProbeConfigJson $ProbeConfigJson -ProbeAssessResult $ProbeAssessResult -MeasureCapture:$MeasureCapture)
    $reportRoot = Join-Path $base 'live-runs'
    return [pscustomobject]@{ Base = $base; Repo = $repo; ReportRoot = $reportRoot; Tree = (Join-Path $reportRoot 'tree'); LockPath = (Join-Path $base 'foreground.lock'); BuildLog = (Join-Path $base 'build.log'); Name = $Name }
}

function New-StartSeams {
    # The fake seams of the idle check for a start (New-LiveRunFakeSeams): the real lock seam on the lock of the fixture, a fake TRX for the class item and a CASE line for the case item. -Extra adds keys of the spec.
    param($Fixture, [hashtable]$Extra = @{})
    $spec = @{ lock = @{ real = $true; path = $Fixture.LockPath }; l5 = @{ trx = @(New-FakeTrxText -Rows (New-FakeTrxRows 'Ns.ClassA' 'One' @('Passed'))); caseLines = @('CASE PASS c-pass') } }
    foreach ($key in $Extra.Keys) { $spec[$key] = $Extra[$key] }
    return (New-LiveRunFakeSeams -Spec $spec)
}

function Invoke-StartRun {
    # Invoke-LiveRunStart in this process on the fixture: the fake seams (-Seams), the fake steps of the build (-StepRunner, default: all steps pass and the publish makes MediaStation.exe), the real runner of
    # the checks. The messages of the error stream are caught. Returns Code, Lines (stdout), Err, Events and Report of the run folder (the folder `tree` is not a run), ById (item id -> `result reason`), RunDirs,
    # Build (the names of the steps that were called) and L5Calls.
    param($Fixture, [hashtable]$Seams = $null, [scriptblock]$StepRunner = $null, [scriptblock]$Clock = $null, [string]$Trigger = 'epic', [string]$Scope = 'epic-fake', [string]$RepoRoot = '',
        [double]$CallTimeoutMinutes = 5, [scriptblock]$OnL5Call = $null, [switch]$AllowLocked)
    if ($RepoRoot -eq '') { $RepoRoot = $Fixture.Repo }
    if ($null -eq $Seams) { $Seams = New-StartSeams -Fixture $Fixture }
    if ($null -eq $StepRunner) { $StepRunner = New-LiveRunFakeStepRunner -Spec @{ 'dotnet-publish' = @{ exit = 0; exe = $true } } -Log $Fixture.BuildLog }
    # A fake clock that steps 1 s, as in Invoke-FakePipeline; a clock of a case (the one that throws) is wrapped on it.
    $script:StartNow = [datetime]::new(2026, 12, 13, 10, 15, 0, [System.DateTimeKind]::Utc)
    $script:StartClockExtra = $Clock
    $Clock = { if ($null -ne $script:StartClockExtra) { [void](& $script:StartClockExtra) }; $script:StartNow = $script:StartNow.AddSeconds(1); return $script:StartNow }
    if ($null -ne $OnL5Call) {
        $script:FakeOnL5Call = $OnL5Call
        $script:FakeL5Inner = $Seams['L5Invoker']
        $Seams['L5Invoker'] = {
            param($Invocation, [string]$OutDir)
            & $script:FakeOnL5Call $Invocation
            return (& $script:FakeL5Inner $Invocation $OutDir)
        }
    }
    # The run folders of earlier runs of the same fixture are not this run's.
    $before = @()
    if (Test-Path -LiteralPath $Fixture.ReportRoot) { $before = @(Get-ChildItem -LiteralPath $Fixture.ReportRoot -Directory | ForEach-Object { $_.Name }) }
    $savedModule = $env:LIVE_RUN_FAKE_MODULE
    $savedLock = $env:LIVE_RUN_FAKE_LOCK
    $env:LIVE_RUN_FAKE_MODULE = Join-Path $PSScriptRoot 'MediaStation.Checks.psm1'
    $env:LIVE_RUN_FAKE_LOCK = $Fixture.LockPath
    $savedConsoleError = [Console]::Error
    $caught = New-Object System.IO.StringWriter
    [Console]::SetError($caught)
    try { $out = @(Invoke-LiveRunStart -Trigger $Trigger -Scope $Scope -RepoRoot $RepoRoot -Tree $Fixture.Tree -ReportRoot $Fixture.ReportRoot -Seams $Seams -StepRunner $StepRunner -Clock $Clock -CallTimeoutMinutes $CallTimeoutMinutes -AllowLocked:$AllowLocked 6>&1) }
    finally {
        [Console]::SetError($savedConsoleError)
        $env:LIVE_RUN_FAKE_MODULE = $savedModule
        $env:LIVE_RUN_FAKE_LOCK = $savedLock
    }
    $codes = @($out | Where-Object { $_ -is [int] })
    $outLines = @($out | Where-Object { $_ -isnot [int] } | ForEach-Object { [string]$_ })
    $events = @()
    $report = $null
    $dirs = @()
    if (Test-Path -LiteralPath $Fixture.ReportRoot) { $dirs = @(Get-ChildItem -LiteralPath $Fixture.ReportRoot -Directory | Where-Object { $_.Name -cmatch $script:LiveRunIdPattern -and $before -cnotcontains $_.Name }) }
    if ($dirs.Count -eq 1) {
        $events = @([System.IO.File]::ReadAllLines((Join-Path $dirs[0].FullName 'run.jsonl')) | Where-Object { $_.Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json })
        $reportPath = Join-Path $dirs[0].FullName 'report.json'
        if (Test-Path -LiteralPath $reportPath -PathType Leaf) { $report = Get-Content -LiteralPath $reportPath -Raw -Encoding UTF8 | ConvertFrom-Json }
    }
    $byId = @{}
    if ($null -ne $report) { foreach ($item in @($report.items)) { $byId[[string]$item.id] = ("$($item.result) $($item.reason)").Trim() } }
    return [pscustomobject]@{
        Code = $(if ($codes.Count -eq 1) { $codes[0] } else { -1 }); Lines = $outLines; Err = $caught.ToString(); Events = $events; Report = $report; ById = $byId; RunDirs = $dirs.Count
        Build = $(if (Test-Path -LiteralPath $Fixture.BuildLog) { @(Get-Content -LiteralPath $Fixture.BuildLog) } else { @() }); L5Calls = @($script:LiveRunFakeSeam.L5Calls)
    }
}

function Get-StartNothingProblems {
    # The problems of a run that must have started nothing (a refusal): no report folder, no worktree, no lock file, no call of the build, of a check or of L5.
    param($Fixture, $Run)
    $p = New-Object System.Collections.Generic.List[string]
    if (Test-Path -LiteralPath $Fixture.ReportRoot) { $p.Add('the report folder was made') }
    if (Test-Path -LiteralPath $Fixture.Tree) { $p.Add('the worktree of the run was made') }
    if (Test-Path -LiteralPath $Fixture.LockPath) { $p.Add('the lock file was made') }
    if (Test-Path -LiteralPath $Fixture.BuildLog) { $p.Add('a step of the build was called') }
    if ($null -ne $Run -and @($Run.L5Calls).Count -ne 0) { $p.Add('an L5 call was made') }
    return $p.ToArray()
}

function Get-RefusalProblems {
    # The problems of the output of a refused start: `REFUSED <reason>: ...` before the last line `LIVE-RUN could-not-run none`, and exit 2.
    param([string[]]$Lines, [int]$Code, [string]$Reason)
    $p = New-Object System.Collections.Generic.List[string]
    if ($Code -ne 2) { $p.Add("exit $Code, expected 2") }
    $refused = @($Lines | Where-Object { $_ -clike 'REFUSED *' })
    if ($refused.Count -ne 1 -or $refused[0] -cnotlike "REFUSED ${Reason}: *") { $p.Add("REFUSED lines [$($refused -join ' | ')], expected one for $Reason") }
    if (@($Lines).Count -eq 0 -or [string]@($Lines)[-1] -cne 'LIVE-RUN could-not-run none') { $p.Add("the last line is [$(if (@($Lines).Count -gt 0) { @($Lines)[-1] })]") }
    if (@($Lines | Where-Object { $_ -clike 'LIVE-RUN *' }).Count -ne 1) { $p.Add('more than one line starts with LIVE-RUN') }
    return $p.ToArray()
}

function Get-StartEvents {
    param($Run, [string]$Name)
    return @($Run.Events | Where-Object { $_.event -ceq $Name })
}

function Write-StartScript {
    # A fake check of a temp folder for the cases of the process runner. -Kind `slow`: starts a grandchild that sleeps 60 s (its pid goes to LIVE_RUN_FAKE_PIDFILE), prints `STEP 1 PASS`, writes LIVE_RUN_FAKE_MARKER and sleeps
    # LIVE_RUN_FAKE_SLEEP_S seconds (20 when it is not set) and then writes LIVE_RUN_FAKE_END (when it is set), so a case sees whether the check ran to its end. `echo`: prints its arguments one by one (`ARG <value>`), a line on stderr and the working folder, and exits 3.
    param([string]$Folder, [string]$Kind)
    $path = Join-Path $Folder "check-fake-$Kind.ps1"
    if ($Kind -ceq 'slow') {
        $text = @'
$grandchild = Start-Process -FilePath (Get-Process -Id $PID).Path -ArgumentList '-NoProfile', '-NonInteractive', '-Command', 'Start-Sleep -Seconds 60' -PassThru -WindowStyle Hidden
Set-Content -LiteralPath $env:LIVE_RUN_FAKE_PIDFILE -Value $grandchild.Id
'STEP 1 PASS'
if ($env:LIVE_RUN_FAKE_MARKER) { Set-Content -LiteralPath $env:LIVE_RUN_FAKE_MARKER -Value go }
Start-Sleep -Seconds $(if ($env:LIVE_RUN_FAKE_SLEEP_S) { [int]$env:LIVE_RUN_FAKE_SLEEP_S } else { 20 })
if ($env:LIVE_RUN_FAKE_END) { Set-Content -LiteralPath $env:LIVE_RUN_FAKE_END -Value end }
'@
    }
    else {
        $text = @'
foreach ($argument in $args) { 'ARG <' + $argument + '>' }
[Console]::Error.WriteLine('err-line')
'CWD ' + (Get-Location).Path
'COMPAT [' + $env:__COMPAT_LAYER + ']'
exit 3
'@
    }
    [System.IO.File]::WriteAllText($path, $text)
    return $path
}

function Test-ProcessGone {
    # $true when the process with the pid in -PidFile is gone (waits up to 5 s for it; after a stop of the tree it goes at once); $false when it still runs; $null when the file has no pid. The process is killed in the end, so a failed case leaves none.
    param([string]$PidFile)
    $text = ''
    $until = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $until -and -not (Test-Path -LiteralPath $PidFile)) { Start-Sleep -Milliseconds 100 }
    if (Test-Path -LiteralPath $PidFile) { $text = ([string](Get-Content -LiteralPath $PidFile -ErrorAction SilentlyContinue | Select-Object -First 1)).Trim() }
    if ($text -cnotmatch '^[1-9][0-9]*$') { return $null }
    $until = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $until -and $null -ne (Get-Process -Id ([int]$text) -ErrorAction SilentlyContinue)) { Start-Sleep -Milliseconds 200 }
    $process = Get-Process -Id ([int]$text) -ErrorAction SilentlyContinue
    if ($null -ne $process) { try { $process.Kill() } catch { }; return $false }
    return $true
}

function Invoke-StartCases {
    # The start of a real run (ticket 6.17, AD-21), on a temp git repository, fake build steps, fake seams of the idle check and fake checks that are real child processes. Each case has its own folder in the temp folder
    # of the group, which goes in `finally`. -BreakRule runs the one case of that rule (Test-StartCaseWanted).
    if ($BreakRule -ne '' -and @('live-run-key', 'worktree-check', 'build-stop', 'prepare-failed', 'call-limit', 'input-stop') -cnotcontains $BreakRule) { return }
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-start-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $temp -Force)
    # The name of the key that the switch no longer reads (removed by ticket 6.18), built from two parts so that this file does not hold it as one text. The R3 cases write it into their fixtures.
    $oldKey = 'live_' + 'checks'
    $savedGitDir = $env:GIT_DIR
    $savedCompat = $env:__COMPAT_LAYER
    # A self-test that runs under a run (MS_FOREGROUND_LOCK_OWNER set) would find every lock taken: the variable is cleared for the group and put back in `finally`.
    $savedOwner = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
    Remove-Item -LiteralPath 'Env:\MS_FOREGROUND_LOCK_OWNER' -ErrorAction SilentlyContinue
    try {
        # R3: the key of the switch (the reader of the TOML) on the forms that turn it on and the forms that do not. Any doubt is off.
        if (Test-StartCaseWanted 'start-switch-reader-rules') {
            Add-IdleCase 'start-switch-reader-rules' {
                $p = New-Object System.Collections.Generic.List[string]
                $forms = [ordered]@{
                    'bare true'                    = @("[workflow]`nlive_run = true`n", $true)
                    'true with a comment'          = @("[workflow]`nlive_run = true # on`n", $true)
                    'no spaces'                    = @("[workflow]`nlive_run=true`n", $true)
                    'indented'                     = @("[workflow]`n  live_run = true`n", $true)
                    'after other keys'             = @("[workflow]`nroute = `"x`"`nlive_run = true`n[workflow.routes]`ny = 1`n", $true)
                    'after a multi-line string'    = @("[workflow]`nnotes = `"`"`"`nlive_run = false`n`"`"`"`nlive_run = true`n", $true)
                    'false'                        = @("[workflow]`nlive_run = false`n", $false)
                    'no key'                       = @("[workflow]`nroute = 1`n", $false)
                    'string true'                  = @("[workflow]`nlive_run = `"true`"`n", $false)
                    'literal string true'          = @("[workflow]`nlive_run = 'true'`n", $false)
                    'capital True'                 = @("[workflow]`nlive_run = True`n", $false)
                    'upper case TRUE'              = @("[workflow]`nlive_run = TRUE`n", $false)
                    'one'                          = @("[workflow]`nlive_run = 1`n", $false)
                    'true and more'                = @("[workflow]`nlive_run = true false`n", $false)
                    'another section'              = @("[other]`nlive_run = true`n[workflow]`nx = 1`n", $false)
                    'sub-table of workflow'        = @("[workflow.routes]`nlive_run = true`n", $false)
                    'top level'                    = @("live_run = true`n[workflow]`nx = 1`n", $false)
                    'twice'                        = @("[workflow]`nlive_run = true`nlive_run = true`n", $false)
                    'twice, false first'           = @("[workflow]`nlive_run = false`nlive_run = true`n", $false)
                    'inside a multi-line string'   = @("[workflow]`nnotes = `"`"`"`nlive_run = true`n`"`"`"`n", $false)
                    'old key only'                 = @("[workflow]`n$oldKey = true`n", $false)
                    'old key true, live_run false' = @("[workflow]`n$oldKey = true`nlive_run = false`n", $false)
                    'empty file'                   = @('', $false)
                }
                foreach ($name in $forms.Keys) {
                    $path = Join-Path $temp 'switch.toml'
                    [System.IO.File]::WriteAllText($path, [string]$forms[$name][0])
                    $read = Read-LiveRunSwitch -Path $path
                    if ($read.On -ne [bool]$forms[$name][1]) { $p.Add("[$name] is $($read.On): $($read.Detail)") }
                    if ([string]::IsNullOrEmpty([string]$read.Detail)) { $p.Add("[$name] has no detail") }
                }
                $missing = Read-LiveRunSwitch -Path (Join-Path $temp 'no-such-file.toml')
                if ($missing.On) { $p.Add('a missing file is on') }
                $p.ToArray()
            }
        }

        # R3: every form of an off switch is a refusal that does nothing else: `REFUSED live-run-off`, the last line `LIVE-RUN could-not-run none`, exit 2, no report folder, no worktree, no lock, no call of a step, a check or L5.
        if (Test-StartCaseWanted 'start-live-run-off-is-refused') {
            Add-IdleCase 'start-live-run-off-is-refused' {
                $p = New-Object System.Collections.Generic.List[string]
                $forms = [ordered]@{ 'no key' = "[workflow]`nroute = 1`n"; 'false' = "[workflow]`nlive_run = false`n"; 'string true' = "[workflow]`nlive_run = `"true`"`n"; 'True' = "[workflow]`nlive_run = True`n"
                    'outside workflow' = "[other]`nlive_run = true`n"; 'twice' = "[workflow]`nlive_run = true`nlive_run = true`n"; 'old key on' = "[workflow]`n$oldKey = true`nlive_run = false`n" }
                $number = 0
                foreach ($name in $forms.Keys) {
                    $number++
                    $fixture = New-StartFixture -Temp $temp -Name "off-$number" -Toml ([string]$forms[$name]) -NoGit
                    $run = Invoke-StartRun -Fixture $fixture
                    foreach ($problem in @(Get-RefusalProblems -Lines $run.Lines -Code $run.Code -Reason 'live-run-off') + @(Get-StartNothingProblems -Fixture $fixture -Run $run)) { $p.Add("[$name] $problem") }
                    if ($run.Err.Trim().Length -gt 0) { $p.Add("[$name] the error stream says [$($run.Err.Trim())]") }
                }
                $noFile = New-StartFixture -Temp $temp -Name 'off-no-file' -NoGit
                Remove-Item -LiteralPath (Join-Path $noFile.Repo '_bmad\custom\fp-lead-core.toml') -Force
                $run = Invoke-StartRun -Fixture $noFile
                foreach ($problem in @(Get-RefusalProblems -Lines $run.Lines -Code $run.Code -Reason 'live-run-off') + @(Get-StartNothingProblems -Fixture $noFile -Run $run)) { $p.Add("[no file] $problem") }
                $p.ToArray()
            }
        }

        # R3: the old key of the live checks (removed by ticket 6.18) never starts this run. With -BreakRule live-run-key the reader reads that key, and the refusal is gone.
        if (Test-StartCaseWanted 'start-live-checks-does-not-switch-on') {
            Add-IdleCase 'start-live-checks-does-not-switch-on' {
                $p = New-Object System.Collections.Generic.List[string]
                $folder = Join-Path $temp 'live-checks'
                [void](New-Item -ItemType Directory -Path (Join-Path $folder '_bmad\custom') -Force)
                [System.IO.File]::WriteAllText((Join-Path $folder '_bmad\custom\fp-lead-core.toml'), "[workflow]`n$oldKey = true`nlive_run = false`n")
                $refusal = Get-LiveRunStartRefusal -RepoRoot $folder
                if (-not $refusal.Refused -or $refusal.Reason -cne 'live-run-off') { $p.Add("with the old key on and live_run off: refused $($refusal.Refused), reason [$($refusal.Reason)], expected live-run-off") }
                if ((Read-LiveRunSwitch -Path (Join-Path $folder '_bmad\custom\fp-lead-core.toml')).On) { $p.Add('the reader says on') }
                $p.ToArray()
            }
        }

        # R3: a start from a linked worktree is refused (reason `worktree`), also when git does not answer; from the main checkout it is not.
        if (Test-StartCaseWanted 'start-refuses-linked-worktree') {
            Add-IdleCase 'start-refuses-linked-worktree' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'linked'
                $linked = Join-Path $fixture.Base 'linked'
                $added = Invoke-TestGit -Repo $fixture.Repo -Arguments @('worktree', 'add', '--detach', $linked, 'master')
                if ($added.ExitCode -ne 0) { $p.Add("git worktree add gave $($added.ExitCode): $((@($added.Errors) + @($added.Lines)) -join ' | ')"); return $p.ToArray() }
                $refusal = Get-LiveRunStartRefusal -RepoRoot $linked
                if (-not $refusal.Refused -or $refusal.Reason -cne 'worktree') { $p.Add("the linked worktree: refused $($refusal.Refused), reason [$($refusal.Reason)], expected worktree") }
                $main = Get-LiveRunStartRefusal -RepoRoot $fixture.Repo
                if ($main.Refused) { $p.Add("the main checkout is refused: [$($main.Reason)] $($main.Detail)") }
                $noRepo = New-StartFixture -Temp $temp -Name 'linked-no-repo' -NoGit
                $unknown = Get-LiveRunStartRefusal -RepoRoot $noRepo.Repo
                if (-not $unknown.Refused -or $unknown.Reason -cne 'worktree') { $p.Add("a folder that is not a repository: refused $($unknown.Refused), reason [$($unknown.Reason)], expected worktree") }
                # The decision on the two git folders (pure).
                $kinds = @(@('C:\r\.git', 'C:\r\.git', 'main'), @('C:/r/.git', 'C:\R\.git\', 'main'), @('C:\r\.git\worktrees\w', 'C:\r\.git', 'linked'), @('', 'C:\r\.git', 'unknown'), @('C:\r\.git', '', 'unknown'))
                foreach ($kind in $kinds) { $got = Get-LiveRunCheckoutKind -GitDir $kind[0] -CommonDir $kind[1]; if ($got -cne $kind[2]) { $p.Add("kind of [$($kind[0])] and [$($kind[1])] is [$got], expected [$($kind[2])]") } }
                if ($BreakRule -eq '') {
                    $run = Invoke-StartRun -Fixture $fixture -RepoRoot $linked
                    foreach ($problem in @(Get-RefusalProblems -Lines $run.Lines -Code $run.Code -Reason 'worktree') + @(Get-StartNothingProblems -Fixture $fixture -Run $run)) { $p.Add("[run] $problem") }
                }
                $p.ToArray()
            }
        }

        if ($BreakRule -eq '') {
            # R3: the whole run on fake build steps and fake checks that are real child processes: the worktree is on the SHA of master, the checks run in it (their folder and their working folder), with the variable of the lock
            # (the lock is `own`) and no __COMPAT_LAYER; a parent with __COMPAT_LAYER and GIT_DIR gets both back; after the run no lock file, the mutex is free and MS_FOREGROUND_LOCK_OWNER is as before.
            Add-IdleCase 'start-full-run-on-fakes' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'full'
                $master = ([string](Invoke-TestGit -Repo $fixture.Repo -Arguments @('rev-parse', 'master')).Lines[0]).Trim()
                $seams = New-StartSeams -Fixture $fixture
                $env:__COMPAT_LAYER = 'DetectorsAppHealth'
                $env:GIT_DIR = Join-Path $temp 'nowhere\.git'
                try { $run = Invoke-StartRun -Fixture $fixture -Seams $seams }
                finally { $afterCompat = $env:__COMPAT_LAYER; $afterGitDir = $env:GIT_DIR; $env:__COMPAT_LAYER = $savedCompat; $env:GIT_DIR = $savedGitDir }
                if ($afterCompat -cne 'DetectorsAppHealth' -or $afterGitDir -cne (Join-Path $temp 'nowhere\.git')) { $p.Add("the variables of the parent after the run: __COMPAT_LAYER [$afterCompat], GIT_DIR [$afterGitDir]") }
                if ($run.Code -ne 1) { $p.Add("exit $($run.Code), expected 1 (red); lines [$($run.Lines -join ' | ')], err [$($run.Err.Trim())]") }
                if (@($run.Lines).Count -eq 0 -or [string]@($run.Lines)[-1] -cnotmatch '^LIVE-RUN red .+report\.json$') { $p.Add("the last line is [$(if (@($run.Lines).Count -gt 0) { @($run.Lines)[-1] })]") }
                if ($null -eq $run.Report) { $p.Add('no report.json'); return $p.ToArray() }
                if ([string]$run.Report.sha -cne $master) { $p.Add("report sha [$($run.Report.sha)], expected the SHA of master [$master]") }
                $expected = [ordered]@{ 'check-fake-green#1' = 'pass'; 'check-fake-red#1' = 'fail'; 'desktop:Ns.ClassA' = 'pass'; 'desktop:check-checks-module#c-pass' = 'pass' }
                foreach ($id in $expected.Keys) { if ($run.ById[$id] -cne $expected[$id]) { $p.Add("item $id is [$($run.ById[$id])], expected $($expected[$id])") } }
                if ([string]$run.Report.verdict -cne 'red') { $p.Add("verdict [$($run.Report.verdict)]") }
                $head = Invoke-TestGit -Repo $fixture.Tree -Arguments @('rev-parse', 'HEAD')
                if ($head.ExitCode -ne 0 -or ([string]$head.Lines[0]).Trim() -cne $master) { $p.Add("HEAD of the worktree [$($head.Lines -join ',')], expected $master") }
                if (-not (Test-Path -LiteralPath (Get-LiveRunExePath -Tree $fixture.Tree))) { $p.Add('no MediaStation.exe in the worktree') }
                if (($run.Build -join ',') -cne 'npm-ci,npm-contracts,npm-build-page,dotnet-publish') { $p.Add("steps of the build [$($run.Build -join ',')]") }
                $build = @(Get-StartEvents $run 'build')
                if ($build.Count -ne 1 -or $build[0].ok -ne $true -or [string]$build[0].sha -cne $master -or @($build[0].steps).Count -ne 4 -or [string]$build[0].tree -cne $fixture.Tree -or (Get-FakeEventNames $build[0]) -cne 'ts,runId,event,ok,sha,tree,steps,error,startedAt,endedAt') { $p.Add("the build event: $($build | ConvertTo-Json -Compress -Depth 6)") }
                else {
                    foreach ($step in @($build[0].steps)) { if ((@($step.PSObject.Properties.Name) -join ',') -cne 'name,exitCode,seconds,timedOut,error' -or $step.exitCode -ne 0 -or $step.timedOut -ne $false) { $p.Add("a step of the build event: $($step | ConvertTo-Json -Compress)") } }
                }
                $sequence = @($run.Events | ForEach-Object { $_.event } | Where-Object { @('lock', 'build', 'invocation', 'gateMutex') -ccontains $_ }) -join ','
                if ($sequence -cne 'lock,build,gateMutex,invocation,invocation,gateMutex,invocation,invocation,lock') { $p.Add("the order of the events is [$sequence]") }
                $after = @(Get-StartEvents $run 'idleVerdict' | Where-Object { $null -ne $_.PSObject.Properties['after'] })
                if ($after.Count -ne 1 -or $after[0].after -cne 'build' -or $after[0].phase -cne 'between-items' -or $after[0].idle -ne $true) { $p.Add("the decision after the build: $($after | ConvertTo-Json -Compress)") }
                $greenEvent = @(Get-StartEvents $run 'invocation' | Where-Object { $_.key -ceq 'tools/check-fake-green.ps1' })
                if ($greenEvent.Count -ne 1) { $p.Add('no invocation event of the green check') }
                else {
                    $lines = @($greenEvent[0].lines | ForEach-Object { [string]$_ })
                    $root = @($lines | Where-Object { $_ -clike 'ROOT *' })
                    $cwd = @($lines | Where-Object { $_ -clike 'CWD *' })
                    if ($root.Count -ne 1 -or $root[0].Substring(5) -ine (Join-Path $fixture.Tree 'tools')) { $p.Add("the check ran in [$($root -join ',')], expected the worktree [$($fixture.Tree)\tools]") }
                    if ($cwd.Count -ne 1 -or $cwd[0].Substring(4).TrimEnd('\') -ine $fixture.Tree) { $p.Add("the working folder of the check is [$($cwd -join ',')], expected $($fixture.Tree)") }
                    if ($lines -cnotcontains "OWNER $PID" -or $lines -cnotcontains 'LOCK own' -or $lines -cnotcontains 'COMPAT ') { $p.Add("the check saw [$($lines -join ' | ')]; expected OWNER $PID, LOCK own and no __COMPAT_LAYER") }
                }
                if (Test-Path -LiteralPath $fixture.LockPath) { $p.Add('the lock file is still there after the run') }
                if ((Get-LiveRunMutexProbe -Name $seams.GateMutexName) -cne 'free') { $p.Add('the gate mutex is not free after the run') }
                if ($null -ne $env:MS_FOREGROUND_LOCK_OWNER) { $p.Add("MS_FOREGROUND_LOCK_OWNER is [$env:MS_FOREGROUND_LOCK_OWNER] after the run") }
                if (@($run.L5Calls).Count -ne 2) { $p.Add("L5 calls: $(@($run.L5Calls).Count)") }
                if (@(Get-ChildItem -LiteralPath $fixture.ReportRoot -Directory | Where-Object { $_.Name -ceq 'tree' }).Count -ne 1) { $p.Add('the folder `tree` is not in the report folder') }
                $p.ToArray()
            }

            # R3: a second run after a new commit of master: HEAD of the tree is the new SHA, the rubbish (an untracked file, an ignored folder, a changed tracked file) is gone; a tree whose folder was deleted (still registered) is made again.
            Add-IdleCase 'start-existing-tree-is-put-on-the-new-sha' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'again'
                $first = Invoke-StartRun -Fixture $fixture
                if ($first.Code -ne 1) { $p.Add("the first run: exit $($first.Code), lines [$($first.Lines -join ' | ')], err [$($first.Err.Trim())]"); return $p.ToArray() }
                [System.IO.File]::WriteAllText((Join-Path $fixture.Repo 'tools\tracked.txt'), "second`n")
                foreach ($arguments in @(@('add', '-A'), @('commit', '-m', 'second'))) { [void](Invoke-TestGit -Repo $fixture.Repo -Arguments $arguments) }
                $second = ([string](Invoke-TestGit -Repo $fixture.Repo -Arguments @('rev-parse', 'master')).Lines[0]).Trim()
                [void][System.IO.Directory]::CreateDirectory((Join-Path $fixture.Tree 'web\node_modules'))
                [System.IO.File]::WriteAllText((Join-Path $fixture.Tree 'web\node_modules\x'), 'junk')
                [System.IO.File]::WriteAllText((Join-Path $fixture.Tree 'tools\tracked.txt'), "changed in the tree`n")
                Remove-Item -LiteralPath $fixture.BuildLog -Force -ErrorAction SilentlyContinue
                $run = Invoke-StartRun -Fixture $fixture
                $head = ([string](Invoke-TestGit -Repo $fixture.Tree -Arguments @('rev-parse', 'HEAD')).Lines[0]).Trim()
                if ($run.Code -ne 1 -or [string]$run.Report.sha -cne $second -or $head -cne $second) { $p.Add("the second run: exit $($run.Code), report sha [$($run.Report.sha)], HEAD of the tree [$head], expected $second") }
                if (Test-Path -LiteralPath (Join-Path $fixture.Tree 'web\node_modules\x')) { $p.Add('the rubbish web\node_modules\x is still in the tree') }
                if ((Get-Content -LiteralPath (Join-Path $fixture.Tree 'tools\tracked.txt') -Raw).Trim() -cne 'second') { $p.Add('the changed tracked file was not put back') }
                # A deleted folder of a registered worktree.
                Remove-Item -LiteralPath $fixture.Tree -Recurse -Force
                $third = Invoke-StartRun -Fixture $fixture
                $head = ([string](Invoke-TestGit -Repo $fixture.Tree -Arguments @('rev-parse', 'HEAD')).Lines[0]).Trim()
                if ($third.Code -ne 1 -or $head -cne $second) { $p.Add("the run after the folder was deleted: exit $($third.Code), HEAD [$head], lines [$($third.Lines -join ' | ')], err [$($third.Err.Trim())]") }
                $p.ToArray()
            }

            # R3: a folder of the tree that is not a worktree of the repository is not touched: `prepare-failed` for every item (ticket backlog-39, AD-22).
            Add-IdleCase 'start-foreign-tree-folder-is-prepare-failed' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'foreign'
                [void][System.IO.Directory]::CreateDirectory($fixture.Tree)
                [System.IO.File]::WriteAllText((Join-Path $fixture.Tree 'keep.txt'), 'mine')
                $run = Invoke-StartRun -Fixture $fixture
                if ($run.Code -ne 2) { $p.Add("exit $($run.Code), expected 2; lines [$($run.Lines -join ' | ')], err [$($run.Err.Trim())]") }
                foreach ($id in @('check-fake-green#1', 'check-fake-red#1', 'desktop:Ns.ClassA', 'desktop:check-checks-module#c-pass')) { if ($run.ById[$id] -cne 'could-not-run prepare-failed') { $p.Add("item $id is [$($run.ById[$id])], expected could-not-run prepare-failed") } }
                $stop = @(Get-StartEvents $run 'stop')
                if ($stop.Count -ne 1 -or $stop[0].phase -cne 'build' -or $stop[0].reason -cne 'prepare-failed') { $p.Add("the stop event: $($stop | ConvertTo-Json -Compress -Depth 5)") }
                if ((Get-Content -LiteralPath (Join-Path $fixture.Tree 'keep.txt') -Raw) -cne 'mine' -or @(Get-ChildItem -LiteralPath $fixture.Tree -Force).Count -ne 1) { $p.Add('the foreign folder was changed') }
                if (Test-Path -LiteralPath $fixture.BuildLog) { $p.Add('a step of the build was called') }
                $build = @(Get-StartEvents $run 'build')
                if ($build.Count -ne 1 -or $build[0].ok -ne $false -or [string]$build[0].error -cnotlike '*is not touched*' -and [string]$build[0].error -cnotlike '*not a worktree*' -and [string]$build[0].error -cnotlike '*not touched*') { $p.Add("the build event: $($build | ConvertTo-Json -Compress -Depth 5)") }
                $p.ToArray()
            }
        }

        # R3: a step of the build that fails stops the build: the next steps are not called, the run stops with `prepare-failed` (the event `build` with ok false, the event `stop` with phase build), every item is `could-not-run prepare-failed`,
        # no check and no L5 call starts, the lock goes back; the report is `could-not-run`, the last line `LIVE-RUN could-not-run <report.json>` and the exit code 2 (ticket backlog-39, REQ-01 and REQ-04). With -BreakRule build-stop the
        # build goes on past the step that failed; with -BreakRule prepare-failed the stop reason is `no-build` again.
        if (Test-StartCaseWanted 'start-build-step-fails-stops') {
            Add-IdleCase 'start-build-step-fails-stops' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'build-fails'
                $runner = New-LiveRunFakeStepRunner -Spec @{ 'npm-ci' = @{ exit = 1; lines = @('npm ERR! network') } } -Log $fixture.BuildLog
                $run = Invoke-StartRun -Fixture $fixture -StepRunner $runner
                if ($run.Code -ne 2) { $p.Add("exit $($run.Code), expected 2; lines [$($run.Lines -join ' | ')], err [$($run.Err.Trim())]") }
                if (($run.Build -join ',') -cne 'npm-ci') { $p.Add("steps called [$($run.Build -join ',')], expected only npm-ci") }
                $build = @(Get-StartEvents $run 'build')
                if ($build.Count -ne 1 -or $build[0].ok -ne $false -or @($build[0].steps).Count -ne 1 -or $build[0].steps[0].exitCode -ne 1 -or [string]$build[0].error -cnotlike '*npm-ci*exit code 1*') { $p.Add("the build event: $($build | ConvertTo-Json -Compress -Depth 5)") }
                $stop = @(Get-StartEvents $run 'stop')
                if ($stop.Count -ne 1 -or $stop[0].phase -cne 'build' -or $stop[0].reason -cne 'prepare-failed') { $p.Add("the stop event: $($stop | ConvertTo-Json -Compress -Depth 5)") }
                foreach ($id in @('check-fake-green#1', 'check-fake-red#1', 'desktop:Ns.ClassA', 'desktop:check-checks-module#c-pass')) { if ($run.ById[$id] -cne 'could-not-run prepare-failed') { $p.Add("item $id is [$($run.ById[$id])], expected could-not-run prepare-failed") } }
                if (@(Get-StartEvents $run 'invocation').Count -ne 0 -or @($run.L5Calls).Count -ne 0) { $p.Add('a check or an L5 call started') }
                $item = @($run.Report.items | Where-Object { $_.id -ceq 'check-fake-green#1' })
                if ($item.Count -ne 1 -or [string]$item[0].evidence -cnotlike '*: not run, the tree of the run was not built (*npm-ci*') { $p.Add("evidence [$(if ($item.Count -gt 0) { $item[0].evidence })]") }
                if ($null -eq $run.Report -or [string]$run.Report.verdict -cne 'could-not-run') { $p.Add("the verdict of the report is [$(if ($null -ne $run.Report) { $run.Report.verdict })], expected could-not-run") }
                $last = $(if (@($run.Lines).Count -gt 0) { [string]@($run.Lines)[-1] } else { '' })
                if ($last -cnotmatch '^LIVE-RUN could-not-run .+report\.json$') { $p.Add("the last line is [$last]") }
                if (Test-Path -LiteralPath $fixture.LockPath) { $p.Add('the lock file is still there') }
                $lock = @(Get-StartEvents $run 'lock')
                if (($lock | ForEach-Object { "$($_.action):$($_.ok)" }) -join ',' -cne 'acquire:True,release:True') { $p.Add("lock events [$(($lock | ForEach-Object { "$($_.action):$($_.ok)" }) -join ',')]") }
                $p.ToArray()
            }
        }

        if ($BreakRule -eq '') {
            # R3: a publish that gives exit 0 and no MediaStation.exe is `prepare-failed`; a step that passes its time limit is `prepare-failed` too (ticket backlog-39, AD-22).
            Add-IdleCase 'start-publish-without-exe-is-prepare-failed' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'no-exe'
                $runner = New-LiveRunFakeStepRunner -Spec @{ 'dotnet-publish' = @{ exit = 0 } } -Log $fixture.BuildLog
                $run = Invoke-StartRun -Fixture $fixture -StepRunner $runner
                if ($run.Code -ne 2) { $p.Add("exit $($run.Code), expected 2") }
                if (($run.Build -join ',') -cne 'npm-ci,npm-contracts,npm-build-page,dotnet-publish') { $p.Add("steps called [$($run.Build -join ',')]") }
                $build = @(Get-StartEvents $run 'build')
                if ($build.Count -ne 1 -or $build[0].ok -ne $false -or [string]$build[0].error -cnotlike '*MediaStation.exe*') { $p.Add("the build event: $($build | ConvertTo-Json -Compress -Depth 5)") }
                foreach ($id in @('check-fake-green#1', 'desktop:Ns.ClassA')) { if ($run.ById[$id] -cne 'could-not-run prepare-failed') { $p.Add("item $id is [$($run.ById[$id])], expected could-not-run prepare-failed") } }
                $stop = @(Get-StartEvents $run 'stop')
                if ($stop.Count -ne 1 -or $stop[0].phase -cne 'build' -or $stop[0].reason -cne 'prepare-failed') { $p.Add("the stop event: $($stop | ConvertTo-Json -Compress -Depth 5)") }
                if (@(Get-StartEvents $run 'invocation').Count -ne 0) { $p.Add('a check started') }
                $p.ToArray()
            }

            # REQ-01: a step of the build that passes its time limit (the fake step says `timedOut`, so nothing waits) stops the build with `prepare-failed`: the steps after it are not called.
            Add-IdleCase 'start-build-step-time-limit-is-prepare-failed' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'step-limit'
                $runner = New-LiveRunFakeStepRunner -Spec @{ 'npm-contracts' = @{ timedOut = $true } } -Log $fixture.BuildLog
                $run = Invoke-StartRun -Fixture $fixture -StepRunner $runner
                if ($run.Code -ne 2) { $p.Add("exit $($run.Code), expected 2") }
                if (($run.Build -join ',') -cne 'npm-ci,npm-contracts') { $p.Add("steps called [$($run.Build -join ',')], expected npm-ci,npm-contracts") }
                $build = @(Get-StartEvents $run 'build')
                if ($build.Count -ne 1 -or $build[0].ok -ne $false -or [string]$build[0].error -cnotlike '*npm-contracts passed its time limit*') { $p.Add("the build event: $($build | ConvertTo-Json -Compress -Depth 5)") }
                $stop = @(Get-StartEvents $run 'stop')
                if ($stop.Count -ne 1 -or $stop[0].phase -cne 'build' -or $stop[0].reason -cne 'prepare-failed') { $p.Add("the stop event: $($stop | ConvertTo-Json -Compress -Depth 5)") }
                foreach ($id in @('check-fake-green#1', 'check-fake-red#1', 'desktop:Ns.ClassA', 'desktop:check-checks-module#c-pass')) { if ($run.ById[$id] -cne 'could-not-run prepare-failed') { $p.Add("item $id is [$($run.ById[$id])], expected could-not-run prepare-failed") } }
                if (@(Get-StartEvents $run 'invocation').Count -ne 0) { $p.Add('a check started') }
                $p.ToArray()
            }

            # REQ-02: with a good build, a check that prints `STEP 1 COULD-NOT-RUN no-build` keeps that reason for its item: `no-build` is a reason of the STEP line of a check, not of the preparation. The extra check and its map item
            # are committed to the test repository, as in start-existing-tree-is-put-on-the-new-sha (the run judges master).
            Add-IdleCase 'start-good-build-step-line-no-build-stays' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'step-line-no-build'
                [System.IO.File]::WriteAllText((Join-Path $fixture.Repo 'tools\check-fake-nobuild.ps1'), "'STEP 1 COULD-NOT-RUN no-build'`nexit 0`n")
                $mapPath = Join-Path $fixture.Repo 'tools\coverage-map.json'
                $map = [System.IO.File]::ReadAllText($mapPath) | ConvertFrom-Json
                $map.items = @($map.items) + @([pscustomobject]@{ id = 'check-fake-nobuild#1'; status = 'live-only'; run = 'tools/check-fake-nobuild.ps1' })
                [System.IO.File]::WriteAllText($mapPath, ($map | ConvertTo-Json -Depth 8))
                foreach ($arguments in @(@('add', '-A'), @('commit', '-m', 'a check that prints no-build'))) {
                    $made = Invoke-TestGit -Repo $fixture.Repo -Arguments $arguments
                    if ($made.ExitCode -ne 0) { return @("git $($arguments -join ' ') gave $($made.ExitCode)") }
                }
                $run = Invoke-StartRun -Fixture $fixture
                if ($run.ById['check-fake-nobuild#1'] -cne 'could-not-run no-build') { $p.Add("item check-fake-nobuild#1 is [$($run.ById['check-fake-nobuild#1'])], expected could-not-run no-build; lines [$($run.Lines -join ' | ')], err [$($run.Err.Trim())]") }
                if ($run.ById['check-fake-green#1'] -cne 'pass') { $p.Add("item check-fake-green#1 is [$($run.ById['check-fake-green#1'])], expected pass") }
                $build = @(Get-StartEvents $run 'build')
                if ($build.Count -ne 1 -or $build[0].ok -ne $true) { $p.Add("the build event: $($build | ConvertTo-Json -Compress -Depth 5)") }
                if (@(Get-StartEvents $run 'stop').Count -ne 0) { $p.Add('the run has a stop event') }
                $p.ToArray()
            }

            # R4: the user came back while the worktree was built: the decision after the build (`after` = build) is busy, the run stops between invocations, no check and no L5 call starts, the lock goes back.
            Add-IdleCase 'start-user-returned-during-build' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'returned'
                $seams = New-StartSeams -Fixture $fixture -Extra @{ afterBuild = @{ InputIdleS = 5 } }
                $run = Invoke-StartRun -Fixture $fixture -Seams $seams
                if ($run.Code -ne 2) { $p.Add("exit $($run.Code), expected 2; lines [$($run.Lines -join ' | ')], err [$($run.Err.Trim())]") }
                $after = @(Get-StartEvents $run 'idleVerdict' | Where-Object { $null -ne $_.PSObject.Properties['after'] })
                if ($after.Count -ne 1 -or $after[0].after -cne 'build' -or $after[0].idle -ne $false -or $after[0].reason -cne 'busy' -or $after[0].thresholdS -le 0) { $p.Add("the decision after the build: $($after | ConvertTo-Json -Compress -Depth 5)") }
                $stop = @(Get-StartEvents $run 'stop')
                if ($stop.Count -ne 1 -or $stop[0].phase -cne 'between-items' -or $stop[0].reason -cne 'busy') { $p.Add("the stop event: $($stop | ConvertTo-Json -Compress -Depth 5)") }
                if (@(Get-StartEvents $run 'invocation').Count -ne 0 -or @($run.L5Calls).Count -ne 0) { $p.Add('a check or an L5 call started') }
                foreach ($id in @('check-fake-green#1', 'desktop:Ns.ClassA')) { if ($run.ById[$id] -cne 'could-not-run busy') { $p.Add("item $id is [$($run.ById[$id])], expected could-not-run busy") } }
                if (Test-Path -LiteralPath $fixture.LockPath) { $p.Add('the lock file is still there') }
                $p.ToArray()
            }

            # R3: a failure after the build (the clock throws during the first L5 call) gives back the lock, the gate mutex and the variable; the last line is `LIVE-RUN could-not-run none`.
            Add-IdleCase 'start-exception-after-build-gives-everything-back' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'exception'
                $seams = New-StartSeams -Fixture $fixture
                $script:StartClockThrows = $false
                try {
                    $run = Invoke-StartRun -Fixture $fixture -Seams $seams -Clock { if ($script:StartClockThrows) { throw 'the fake clock failed' } } -OnL5Call { param($Invocation) $script:StartClockThrows = $true }
                }
                finally { $script:StartClockThrows = $false }
                if ($run.Code -ne 2 -or @($run.Lines).Count -eq 0 -or [string]@($run.Lines)[-1] -cne 'LIVE-RUN could-not-run none') { $p.Add("exit $($run.Code), last line [$(if (@($run.Lines).Count -gt 0) { @($run.Lines)[-1] })]") }
                if ($run.Err -cnotlike '*the fake clock failed*') { $p.Add("the error stream says [$($run.Err.Trim())]") }
                if (Test-Path -LiteralPath $fixture.LockPath) { $p.Add('the lock file is still there') }
                if ((Get-LiveRunMutexProbe -Name $seams.GateMutexName) -cne 'free') { $p.Add('the gate mutex is not free') }
                if ($null -ne $env:MS_FOREGROUND_LOCK_OWNER) { $p.Add("MS_FOREGROUND_LOCK_OWNER is [$env:MS_FOREGROUND_LOCK_OWNER]") }
                if (@($run.Build).Count -ne 4) { $p.Add("the build ran $(@($run.Build).Count) steps, expected 4 (the failure comes after it)") }
                $p.ToArray()
            }

            # R3: with no config in the seams, the idle config is the section of this machine in the config of the commit (`git show`, a temp file, Read-IdleMachineConfig); a commit with no section for it
            # gives `busy` (the reason `config`) and nothing starts.
            Add-IdleCase 'start-reads-the-idle-config-of-the-commit' {
                $p = New-Object System.Collections.Generic.List[string]
                $withSection = '{ "schemaVersion": 1, "extraArguments": [], "machines": { "' + $env:COMPUTERNAME + '": { "inputIdleMinutes": 30, "process": "list", "processes": [ "MediaStation" ], "streamHost": null } } }'
                $fixture = New-StartFixture -Temp $temp -Name 'config-section' -ConfigJson $withSection
                $seams = New-StartSeams -Fixture $fixture
                [void]$seams.Remove('IdleConfig')
                $run = Invoke-StartRun -Fixture $fixture -Seams $seams
                if ($run.Code -ne 1 -or $run.ById['check-fake-green#1'] -cne 'pass') { $p.Add("with a section: exit $($run.Code), green check [$($run.ById['check-fake-green#1'])], lines [$($run.Lines -join ' | ')], err [$($run.Err.Trim())]") }
                $other = '{ "schemaVersion": 1, "extraArguments": [], "machines": { "NO-SUCH-MACHINE-X": { "inputIdleMinutes": 30, "process": "list", "processes": [ "MediaStation" ], "streamHost": null } } }'
                $fixtureOther = New-StartFixture -Temp $temp -Name 'config-no-section' -ConfigJson $other
                $seamsOther = New-StartSeams -Fixture $fixtureOther
                [void]$seamsOther.Remove('IdleConfig')
                $runOther = Invoke-StartRun -Fixture $fixtureOther -Seams $seamsOther
                if ($runOther.Code -ne 2) { $p.Add("with no section for this machine: exit $($runOther.Code), expected 2; lines [$($runOther.Lines -join ' | ')]") }
                if (Test-Path -LiteralPath $fixtureOther.BuildLog) { $p.Add('with no section the build started') }
                if (Test-Path -LiteralPath $fixtureOther.Tree) { $p.Add('with no section the worktree was made') }
                if (@($runOther.L5Calls).Count -ne 0) { $p.Add('with no section an L5 call was made') }
                $p.ToArray()
            }
            # R3: no `GIT_*` variable of the process reaches git, and no __COMPAT_LAYER reaches a call of the runner; both are put back.
            Add-IdleCase 'start-git-and-compat-environment' {
                $p = New-Object System.Collections.Generic.List[string]
                $fixture = New-StartFixture -Temp $temp -Name 'environment'
                $expected = ([string](Invoke-TestGit -Repo $fixture.Repo -Arguments @('rev-parse', 'HEAD')).Lines[0]).Trim()
                $saved = @{ GIT_DIR = $env:GIT_DIR; GIT_WORK_TREE = $env:GIT_WORK_TREE; GIT_INDEX_FILE = $env:GIT_INDEX_FILE }
                $env:GIT_DIR = Join-Path $temp 'nowhere\.git'
                $env:GIT_WORK_TREE = Join-Path $temp 'nowhere'
                $env:GIT_INDEX_FILE = Join-Path $temp 'nowhere\index'
                $env:__COMPAT_LAYER = 'DetectorsAppHealth'
                try {
                    $answer = Invoke-LiveRunGit -Arguments @('-C', $fixture.Repo, 'rev-parse', 'HEAD')
                    if ($answer.ExitCode -ne 0 -or [string]@($answer.Lines)[0] -cne $expected) { $p.Add("git with GIT_DIR set: exit $($answer.ExitCode), lines [$($answer.Lines -join ',')], errors [$($answer.Errors -join ',')]") }
                    if ($env:GIT_DIR -cne (Join-Path $temp 'nowhere\.git') -or $env:GIT_WORK_TREE -cne (Join-Path $temp 'nowhere') -or $env:GIT_INDEX_FILE -cne (Join-Path $temp 'nowhere\index')) { $p.Add('a GIT_* variable was not put back') }
                    $script = Write-StartScript -Folder $temp -Kind 'echo'
                    $hostPath = (Get-Process -Id $PID).Path
                    $result = Invoke-LiveRunProcess -Path $hostPath -Arguments @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', $script) -WorkingDirectory $temp -TimeoutMinutes 2
                    if (@($result.Lines) -cnotcontains 'COMPAT []') { $p.Add("the child saw [$((@($result.Lines | Where-Object { $_ -clike 'COMPAT*' })) -join ',')], expected COMPAT []") }
                    if ($env:__COMPAT_LAYER -cne 'DetectorsAppHealth') { $p.Add('__COMPAT_LAYER was not put back') }
                }
                finally {
                    $env:__COMPAT_LAYER = $savedCompat
                    foreach ($name in $saved.Keys) { if ($null -ne $saved[$name]) { [Environment]::SetEnvironmentVariable($name, [string]$saved[$name]) } else { Remove-Item -LiteralPath "Env:\$name" -ErrorAction SilentlyContinue } }
                }
                $p.ToArray()
            }

            # The command line of a call, quoted by the rule of the C run time, and the lines, the exit code and the working folder of a call.
            Add-IdleCase 'process-runner-command-line-and-lines' {
                $p = New-Object System.Collections.Generic.List[string]
                $table = @(@('plain', 'plain'), @('a b', '"a b"'), @('', '""'), @('q"x', '"q\"x"'), @('dir with space\', '"dir with space\\"'), @('a\"b', '"a\\\"b"'), @('c:\x\y', 'c:\x\y'))
                foreach ($row in $table) { $got = ConvertTo-LiveRunCommandLine -Arguments @($row[0]); if ($got -cne $row[1]) { $p.Add("[$($row[0])] is quoted as [$got], expected [$($row[1])]") } }
                if ((ConvertTo-LiveRunCommandLine -Arguments @('a', 'b c')) -cne 'a "b c"') { $p.Add('two arguments are not joined by a space') }
                $script = Write-StartScript -Folder $temp -Kind 'echo'
                $values = @('one', 'two words', 'quote"inside', 'ends with slash\')
                $hostPath = (Get-Process -Id $PID).Path
                $result = Invoke-LiveRunProcess -Path $hostPath -Arguments (@('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', $script) + $values) -WorkingDirectory $temp -TimeoutMinutes 2
                $args = @($result.Lines | Where-Object { $_ -clike 'ARG <*' })
                $expectedArgs = @($values | ForEach-Object { "ARG <$_>" })
                if (($args -join '|') -cne ($expectedArgs -join '|')) { $p.Add("the child got [$($args -join '|')], expected [$($expectedArgs -join '|')]") }
                if ($result.ExitCode -ne 3 -or $result.TimedOut -or $result.Stopped) { $p.Add("exit $($result.ExitCode), timed out $($result.TimedOut), stopped $($result.Stopped); expected 3, no stop") }
                if (@($result.Lines) -cnotcontains 'err-line') { $p.Add('the line of stderr is missing') }
                $cwd = @($result.Lines | Where-Object { $_ -clike 'CWD *' })
                if ($cwd.Count -ne 1 -or $cwd[0].Substring(4).TrimEnd('\') -ine $temp.TrimEnd('\')) { $p.Add("the working folder is [$($cwd -join ',')], expected $temp") }
                if (@($result.Lines | Where-Object { $_ -clike 'live-run:*' }).Count -ne 0) { $p.Add('a call that ended by itself has a live-run line') }
                $missing = Invoke-LiveRunProcess -Path (Join-Path $temp 'no-such-program.exe') -Arguments @() -TimeoutMinutes 1
                if ($missing.ExitCode -ne -1 -or @($missing.Lines).Count -ne 1 -or $missing.Lines[0] -cnotlike 'live-run: the process could not be started*') { $p.Add("a program that cannot be started: exit $($missing.ExitCode), lines [$($missing.Lines -join ' | ')]") }
                $p.ToArray()
            }

            # Ticket backlog-39, REQ-03 (AD-22 "Limit wywolania"): the pipeline on real processes. A check that the call limit stops keeps `could-not-run no-step-line` for the step it has no line for, and the evidence of that item
            # names the limit and its value; a check that ends before the limit has no such text. The limit is 0.1 min (6 s), so a slow start of the check still gives its `STEP 1 PASS` before the stop; the slow check sleeps 10 s (LIVE_RUN_FAKE_SLEEP_S), its grandchild 60 s (stopped with the tree).
            Add-IdleCase 'start-call-limit-names-the-limit-in-evidence' {
                $p = New-Object System.Collections.Generic.List[string]
                $folder = Join-Path $temp 'limit-evidence'
                [void](New-Item -ItemType Directory -Path (Join-Path $folder 'tools') -Force)
                [void](Write-StartScript -Folder (Join-Path $folder 'tools') -Kind 'slow')
                [void](Write-StartScript -Folder (Join-Path $folder 'tools') -Kind 'echo')
                $pidFile = Join-Path $folder 'grandchild.pid'
                $seams = New-LiveRunFakeSeams
                $seams['Lock'] = $null
                $items = @((New-FakeItem 'check-fake-slow#1' -Run 'tools/check-fake-slow.ps1'), (New-FakeItem 'check-fake-slow#2' -Run 'tools/check-fake-slow.ps1'), (New-FakeItem 'check-fake-echo#1' -Run 'tools/check-fake-echo.ps1'))
                $savedPid = $env:LIVE_RUN_FAKE_PIDFILE
                $savedSleep = $env:LIVE_RUN_FAKE_SLEEP_S
                $env:LIVE_RUN_FAKE_PIDFILE = $pidFile
                $env:LIVE_RUN_FAKE_SLEEP_S = '10'
                $machine = [pscustomobject]@{ computerName = 'FAKE-PC'; board = 'FAKE-BOARD'; model = 'FAKE-MODEL' }
                $savedConsoleError = [Console]::Error
                $caught = New-Object System.IO.StringWriter
                [Console]::SetError($caught)
                try {
                    $invoker = New-LiveRunCheckInvoker -WorkingDirectory $folder -TimeoutMinutes 0.1
                    $out = @(Invoke-LiveRunPipeline -Items $items -ExtraArguments @() -Root $folder -ReportRoot (Join-Path $folder 'reports') -Trigger 'epic' -Scope 'epic-fake' -Invoker $invoker -Machine $machine -Sha $null @seams 6>&1)
                    $gone = Test-ProcessGone -PidFile $pidFile
                }
                finally { [Console]::SetError($savedConsoleError); $env:LIVE_RUN_FAKE_PIDFILE = $savedPid; $env:LIVE_RUN_FAKE_SLEEP_S = $savedSleep }
                $code = @($out | Where-Object { $_ -is [int] })
                $runDir = @(Get-ChildItem -LiteralPath (Join-Path $folder 'reports') -Directory)
                if ($runDir.Count -ne 1) { $p.Add("run folders: $($runDir.Count); err [$($caught.ToString().Trim())]"); return $p.ToArray() }
                $report = Get-Content -LiteralPath (Join-Path $runDir[0].FullName 'report.json') -Raw -Encoding UTF8 | ConvertFrom-Json
                $byId = @{}
                foreach ($item in @($report.items)) { $byId[[string]$item.id] = $item }
                $expected = [ordered]@{ 'check-fake-slow#1' = 'pass'; 'check-fake-slow#2' = 'could-not-run no-step-line'; 'check-fake-echo#1' = 'could-not-run no-step-line' }
                foreach ($id in $expected.Keys) {
                    $got = $(if ($byId.ContainsKey($id)) { ("$($byId[$id].result) $($byId[$id].reason)").Trim() } else { 'no item' })
                    if ($got -cne $expected[$id]) { $p.Add("item $id is [$got], expected $($expected[$id])") }
                }
                if ($byId.ContainsKey('check-fake-slow#2') -and [string]$byId['check-fake-slow#2'].evidence -cnotlike '*time limit of 0.1 min*') { $p.Add("evidence of check-fake-slow#2 is [$($byId['check-fake-slow#2'].evidence)], expected the name of the call limit and 0.1 min") }
                if ($byId.ContainsKey('check-fake-echo#1') -and [string]$byId['check-fake-echo#1'].evidence -clike '*time limit*') { $p.Add("evidence of check-fake-echo#1 has the text of the limit: [$($byId['check-fake-echo#1'].evidence)]") }
                if ($code.Count -ne 1) { $p.Add("exit [$($code -join ',')]") }
                if ($gone -ne $true) { $p.Add("the grandchild of the call is still running ($gone)") }
                $p.ToArray()
            }
        }

        # DW-513 and AD-21 step 7: a call that passes its time limit is stopped with its whole process tree (the grandchild is gone), the lines that it had come back with a `live-run:` line and no STEP line.
        # With -BreakRule call-limit the limit is ignored and the call runs to its end.
        if (Test-StartCaseWanted 'process-runner-call-limit') {
            Add-IdleCase 'process-runner-call-limit' {
                $p = New-Object System.Collections.Generic.List[string]
                $folder = Join-Path $temp 'limit'
                [void](New-Item -ItemType Directory -Path $folder -Force)
                $script = Write-StartScript -Folder $folder -Kind 'slow'
                $pidFile = Join-Path $folder 'grandchild.pid'
                $saved = $env:LIVE_RUN_FAKE_PIDFILE
                $savedSleep = $env:LIVE_RUN_FAKE_SLEEP_S
                $savedEnd = $env:LIVE_RUN_FAKE_END
                # The check sleeps 9 s and writes the end file after it; the limit is 6 s. A call that the limit stopped leaves no end file (it is not judged by the time of the wall, which depends on the load of the machine).
                $endFile = Join-Path $folder 'check.end'
                $env:LIVE_RUN_FAKE_PIDFILE = $pidFile
                $env:LIVE_RUN_FAKE_SLEEP_S = '9'
                $env:LIVE_RUN_FAKE_END = $endFile
                $watch = [System.Diagnostics.Stopwatch]::StartNew()
                try {
                    $hostPath = (Get-Process -Id $PID).Path
                    $result = Invoke-LiveRunProcess -Path $hostPath -Arguments @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', $script) -WorkingDirectory $folder -TimeoutMinutes 0.1
                    $gone = Test-ProcessGone -PidFile $pidFile
                }
                finally { $env:LIVE_RUN_FAKE_PIDFILE = $saved; $env:LIVE_RUN_FAKE_SLEEP_S = $savedSleep; $env:LIVE_RUN_FAKE_END = $savedEnd }
                if (-not $result.TimedOut) { $p.Add("the call did not time out ($([int]$watch.Elapsed.TotalSeconds) s)") }
                $notes = @($result.Lines | Where-Object { $_ -clike 'live-run:*time limit*' })
                if ($notes.Count -ne 1 -or $notes[0] -cnotlike 'live-run: the call passed its time limit of 0.1 min; its process tree was stopped') { $p.Add("lines [$($result.Lines -join ' | ')], expected one time limit line") }
                if (@($result.Lines | Where-Object { $_ -clike 'STEP *' }).Count -ne 1 -or $result.Lines[-1] -cnotlike 'live-run:*') { $p.Add('the lines the call had before the stop, then the live-run line, are expected') }
                if ($gone -ne $true) { $p.Add("the grandchild of the call is still running ($gone)") }
                if (Test-Path -LiteralPath $endFile) { $p.Add("the check ran to its end ($([int]$watch.Elapsed.TotalSeconds) s), expected a stop at 6 s") }
                $p.ToArray()
            }
        }

        # R4: real input of a person in the middle of a call stops the whole process tree before its end, and the pipeline then judges the invocation `could-not-run user-returned`. With -BreakRule input-stop
        # the watch is not asked and the call runs to its end (its lines have no `live-run: real input` line).
        if (Test-StartCaseWanted 'process-runner-input-stop') {
            Add-IdleCase 'process-runner-input-stop' {
                $p = New-Object System.Collections.Generic.List[string]
                $folder = Join-Path $temp 'input'
                [void](New-Item -ItemType Directory -Path (Join-Path $folder 'tools') -Force)
                $script = Write-StartScript -Folder (Join-Path $folder 'tools') -Kind 'slow'
                Move-Item -LiteralPath $script -Destination (Join-Path $folder 'tools\check-fake-slow.ps1') -Force
                $pidFile = Join-Path $folder 'grandchild.pid'
                $marker = Join-Path $folder 'input.marker'
                $script:StartInputMarker = $marker
                $watch = @{
                    Start = { param([string]$Key) }
                    Stop = { param([string]$Key) if (Test-Path -LiteralPath $script:StartInputMarker) { return @(ConvertTo-LiveRunInputEvent -Kind 'keyboard' -Flags 0) } return @() }
                    Peek = { param([string]$Key) if (Test-Path -LiteralPath $script:StartInputMarker) { return @(ConvertTo-LiveRunInputEvent -Kind 'keyboard' -Flags 0) } return @() }
                }
                $seams = New-LiveRunFakeSeams
                $seams['InputWatch'] = $watch
                $seams['Lock'] = $null
                $items = @(New-FakeItem 'check-fake-slow#1' -Run 'tools/check-fake-slow.ps1')
                $map = Join-Path $folder 'map.json'
                [System.IO.File]::WriteAllText($map, ([ordered]@{ schemaVersion = 1; items = @($items) } | ConvertTo-Json -Depth 8))
                $savedPid = $env:LIVE_RUN_FAKE_PIDFILE
                $savedMarker = $env:LIVE_RUN_FAKE_MARKER
                $savedSleep = $env:LIVE_RUN_FAKE_SLEEP_S
                $savedEnd = $env:LIVE_RUN_FAKE_END
                # The check sleeps 8 s and then writes the end file; the stop at the input must come before that (no end file).
                $endFile = Join-Path $folder 'check.end'
                $env:LIVE_RUN_FAKE_PIDFILE = $pidFile
                $env:LIVE_RUN_FAKE_MARKER = $marker
                $env:LIVE_RUN_FAKE_SLEEP_S = '8'
                $env:LIVE_RUN_FAKE_END = $endFile
                $machine = [pscustomobject]@{ computerName = 'FAKE-PC'; board = 'FAKE-BOARD'; model = 'FAKE-MODEL' }
                $savedConsoleError = [Console]::Error
                $caught = New-Object System.IO.StringWriter
                [Console]::SetError($caught)
                try {
                    $invoker = New-LiveRunCheckInvoker -WorkingDirectory $folder -TimeoutMinutes 5 -InputWatch $watch
                    $out = @(Invoke-LiveRunPipeline -Items $items -ExtraArguments @() -Root $folder -ReportRoot (Join-Path $folder 'reports') -Trigger 'epic' -Scope 'epic-fake' -Invoker $invoker -Machine $machine -Sha $null @seams 6>&1)
                    $gone = Test-ProcessGone -PidFile $pidFile
                }
                finally { [Console]::SetError($savedConsoleError); $env:LIVE_RUN_FAKE_PIDFILE = $savedPid; $env:LIVE_RUN_FAKE_MARKER = $savedMarker; $env:LIVE_RUN_FAKE_SLEEP_S = $savedSleep; $env:LIVE_RUN_FAKE_END = $savedEnd }
                $lines = @($out | Where-Object { $_ -isnot [int] } | ForEach-Object { [string]$_ })
                $code = @($out | Where-Object { $_ -is [int] })
                $runDir = @(Get-ChildItem -LiteralPath (Join-Path $folder 'reports') -Directory)
                if ($code.Count -ne 1 -or $code[0] -ne 2) { $p.Add("exit [$($code -join ',')], expected 2; lines [$($lines -join ' | ')], err [$($caught.ToString().Trim())]") }
                if ($runDir.Count -ne 1) { $p.Add("run folders: $($runDir.Count)"); return $p.ToArray() }
                $report = Get-Content -LiteralPath (Join-Path $runDir[0].FullName 'report.json') -Raw -Encoding UTF8 | ConvertFrom-Json
                $item = @($report.items | Where-Object { $_.id -ceq 'check-fake-slow#1' })
                if ($item.Count -ne 1 -or $item[0].result -cne 'could-not-run' -or $item[0].reason -cne 'user-returned') { $p.Add("the item: $($item | ConvertTo-Json -Compress)") }
                $events = @([System.IO.File]::ReadAllLines((Join-Path $runDir[0].FullName 'run.jsonl')) | Where-Object { $_.Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json } | Where-Object { $_.event -ceq 'invocation' })
                if ($events.Count -ne 1 -or @($events[0].lines | Where-Object { [string]$_ -ceq 'live-run: real input during the call; its process tree was stopped' }).Count -ne 1 -or @($events[0].lines | Where-Object { [string]$_ -ceq 'STEP 1 PASS' }).Count -ne 1) { $p.Add("the invocation event: $($events | ConvertTo-Json -Compress -Depth 5)") }
                if ($gone -ne $true) { $p.Add("the grandchild of the call is still running ($gone)") }
                if (Test-Path -LiteralPath $endFile) { $p.Add('the check ran to its end, expected a stop at the input long before it') }
                $p.ToArray()
            }
        }

        if ($BreakRule -eq '') {
            # DW-518: the wait for the gate mutex goes in slices of at most 1 s up to the limit (the script can be stopped meanwhile), with the same result: not taken past the limit, or taken from a holder that gives it back.
            Add-IdleCase 'gate-mutex-wait-in-slices' {
                $p = New-Object System.Collections.Generic.List[string]
                $holder = $null
                $name = 'Local\MediaStation.Gate.LiveRunTest.' + [Guid]::NewGuid().ToString('N')
                try {
                    $holder = Start-LiveRunThreadMutexHolder -Name $name -HoldSeconds 60 -Release $true
                    if (-not $holder.Signaled) { $p.Add('the holder did not take the mutex'); return $p.ToArray() }
                    $held = Enter-LiveRunGateMutex -Name $name -WaitMinutes 0.05
                    try { if ($held.Held -or -not $held.Waited -or $held.Slices -lt 3 -or $held.WaitedS -lt 2.5 -or $held.WaitedS -gt 20) { $p.Add("held mutex: Held $($held.Held), Waited $($held.Waited), Slices $($held.Slices), WaitedS $($held.WaitedS); expected a wait of about 3 s in at least 3 slices") } }
                    finally { [void](Exit-LiveRunGateMutex -Handle $held) }
                }
                finally { Stop-LiveRunThreadMutexHolder $holder }
                $holder2 = $null
                $name2 = 'Local\MediaStation.Gate.LiveRunTest.' + [Guid]::NewGuid().ToString('N')
                try {
                    $holder2 = Start-LiveRunThreadMutexHolder -Name $name2 -HoldSeconds 2 -Release $true
                    if (-not $holder2.Signaled) { $p.Add('the second holder did not take the mutex'); return $p.ToArray() }
                    $taken = Enter-LiveRunGateMutex -Name $name2 -WaitMinutes 0.5
                    try { if (-not $taken.Held -or -not $taken.Waited -or $taken.Slices -lt 1) { $p.Add("mutex given back in the wait: Held $($taken.Held), Waited $($taken.Waited), Slices $($taken.Slices)") } }
                    finally { [void](Exit-LiveRunGateMutex -Handle $taken) }
                }
                finally { Stop-LiveRunThreadMutexHolder $holder2 }
                $free = Enter-LiveRunGateMutex -Name ('Local\MediaStation.Gate.LiveRunTest.' + [Guid]::NewGuid().ToString('N')) -WaitMinutes 0.05
                try { if (-not $free.Held -or $free.Waited -or $free.Slices -ne 0) { $p.Add("a free mutex: Held $($free.Held), Waited $($free.Waited), Slices $($free.Slices)") } }
                finally { [void](Exit-LiveRunGateMutex -Handle $free) }
                $p.ToArray()
            }

            # DW-519: the wait rule of the live run is the one of the gate: both functions, read from their syntax trees, have `WaitOne(0)` and a `WaitOne` of a limit, each in a `try` with a catch of AbandonedMutexException,
            # and the line `waiting for {0}: `. A function that breaks the rule has problems.
            Add-IdleCase 'gate-mutex-rule-is-the-gate-one' {
                $p = New-Object System.Collections.Generic.List[string]
                $gate = Get-LiveRunFunctionAst -Path (Join-Path $PSScriptRoot 'run-gates.ps1') -Name 'Get-GateMutex'
                $copy = Get-LiveRunFunctionAst -Path (Join-Path $PSScriptRoot 'live-run\mutex.ps1') -Name 'Enter-LiveRunGateMutex'
                if ($null -eq $gate -or $null -eq $copy) { $p.Add("functions found: gate $($null -ne $gate), live run $($null -ne $copy)"); return $p.ToArray() }
                foreach ($problem in @(Get-LiveRunMutexRuleProblems -Ast $gate)) { $p.Add("Get-GateMutex: $problem") }
                foreach ($problem in @(Get-LiveRunMutexRuleProblems -Ast $copy)) { $p.Add("Enter-LiveRunGateMutex: $problem") }
                $parse = {
                    param([string]$Text)
                    $tokens = $null
                    $errors = $null
                    $tree = [System.Management.Automation.Language.Parser]::ParseInput($Text, [ref]$tokens, [ref]$errors)
                    return $tree.Find({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true)
                }
                $good = 'function F { param($n) try { $h = $m.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $h = $true }; if (-not $h) { Write-Host (''waiting for {0}: x'' -f $n); try { $h = $m.WaitOne(5) } catch [System.Threading.AbandonedMutexException] { $h = $true } } }'
                if (@(Get-LiveRunMutexRuleProblems -Ast (& $parse $good)).Count -ne 0) { $p.Add("a function that follows the rule has problems: $((Get-LiveRunMutexRuleProblems -Ast (& $parse $good)) -join '; ')") }
                $bad = [ordered]@{
                    'no try'            = 'function F { param($n) $h = $m.WaitOne(0); if (-not $h) { Write-Host (''waiting for {0}: x'' -f $n); $h = $m.WaitOne(5) } }'
                    'no catch'          = 'function F { param($n) try { $h = $m.WaitOne(0) } finally { }; if (-not $h) { Write-Host (''waiting for {0}: x'' -f $n); try { $h = $m.WaitOne(5) } catch [System.Threading.AbandonedMutexException] { $h = $true } } }'
                    'limit unguarded'   = 'function F { param($n) try { $h = $m.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $h = $true }; Write-Host (''waiting for {0}: x'' -f $n); $h = $m.WaitOne(5) }'
                    'no first try'      = 'function F { param($n) Write-Host (''waiting for {0}: x'' -f $n); try { $h = $m.WaitOne(5) } catch [System.Threading.AbandonedMutexException] { $h = $true } }'
                    'no limit'          = 'function F { param($n) try { $h = $m.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $h = $true }; Write-Host (''waiting for {0}: x'' -f $n) }'
                    'no waiting line'   = 'function F { param($n) try { $h = $m.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $h = $true }; try { $h = $m.WaitOne(5) } catch [System.Threading.AbandonedMutexException] { $h = $true } }'
                }
                foreach ($name in $bad.Keys) { if (@(Get-LiveRunMutexRuleProblems -Ast (& $parse $bad[$name])).Count -eq 0) { $p.Add("a function with [$name] has no problem") } }
                if (@(Get-LiveRunMutexRuleProblems -Ast $null).Count -eq 0) { $p.Add('no function has no problem') }
                $p.ToArray()
            }

            # The steps of the build and the paths of a real run (pure): the order, the folders, the commands; `contracts` and `build:page` are scripts of web/package.json.
            Add-IdleCase 'start-build-steps-and-real-paths' {
                $p = New-Object System.Collections.Generic.List[string]
                $tree = 'C:\x\live-runs\tree'
                $steps = @(Get-LiveRunBuildSteps -Tree $tree -ComSpec 'C:\Windows\System32\cmd.exe' -Dotnet 'dotnet')
                $summary = @($steps | ForEach-Object { "$($_.Name)|$($_.Path)|$($_.Arguments -join ' ')|$($_.WorkingDirectory)" })
                $expected = @('npm-ci|C:\Windows\System32\cmd.exe|/d /c npm ci|C:\x\live-runs\tree\web', 'npm-contracts|C:\Windows\System32\cmd.exe|/d /c npm run contracts|C:\x\live-runs\tree\web',
                    'npm-build-page|C:\Windows\System32\cmd.exe|/d /c npm run build:page|C:\x\live-runs\tree\web', 'dotnet-publish|dotnet|publish src/MediaStation.App -c Release -r win-x64 --self-contained|C:\x\live-runs\tree')
                if (($summary -join "`n") -cne ($expected -join "`n")) { $p.Add("steps [$($summary -join ' ; ')]") }
                $package = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $PSScriptRoot) 'web\package.json') -Raw | ConvertFrom-Json
                foreach ($script in @('contracts', 'build:page')) { if ($null -eq $package.scripts.PSObject.Properties[$script]) { $p.Add("web/package.json has no script $script") } }
                $paths = Get-LiveRunRealPaths -LocalAppData 'C:\Users\x\AppData\Local'
                if ($paths.ReportRoot -cne 'C:\Users\x\AppData\Local\MediaStation\live-runs' -or $paths.Tree -cne 'C:\Users\x\AppData\Local\MediaStation\live-runs\tree') { $p.Add("real paths [$($paths.ReportRoot)] [$($paths.Tree)]") }
                if ((Get-LiveRunExePath -Tree $tree) -cne 'C:\x\live-runs\tree\src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe') { $p.Add('the path of MediaStation.exe') }
                $p.ToArray()
            }

            # R3: the guard of -TestStart (pure on a spec in memory): a path outside the temp folder or under %LOCALAPPDATA%\MediaStation, this repository, a checkout with tools\live-run.ps1, the real gate mutex and -BreakRule are refused.
            Add-IdleCase 'start-test-start-guard' {
                $p = New-Object System.Collections.Generic.List[string]
                $tempFull = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd('\')
                $localAppData = Join-Path $tempFull 'fake-local-app-data'
                $good = [ordered]@{ repoRoot = (Join-Path $tempFull 'g\other'); tree = (Join-Path $tempFull 'g\live-runs\tree'); reportRoot = (Join-Path $tempFull 'g\live-runs'); lockPath = (Join-Path $tempFull 'g\foreground.lock') }
                $specFile = Join-Path $tempFull 'g\spec.json'
                # The repository of the script is a folder in the temp folder, so that only the rule of the repository can refuse the spec that names it.
                $scriptRepo = Join-Path $tempFull 'g\repo'
                $copyRoot = Join-Path $temp 'guard-copy'
                [void](New-Item -ItemType Directory -Path (Join-Path $copyRoot 'tools') -Force)
                [System.IO.File]::WriteAllText((Join-Path $copyRoot 'tools\live-run.ps1'), '# a copy')
                $ask = { param($Spec, [string]$SpecPath, [string]$Mutex = '', [string]$Break = '') return (Get-LiveRunTestStartRefusal -Spec ([pscustomobject]$Spec) -SpecPath $SpecPath -ScriptRepoRoot $scriptRepo -LocalAppData $localAppData -MutexName $Mutex -BreakRule $Break) }
                if ((& $ask $good $specFile) -cne '') { $p.Add("a good spec is refused: $(& $ask $good $specFile)") }
                $with = { param([string]$Key, $Value) $copy = [ordered]@{}; foreach ($k in $good.Keys) { $copy[$k] = $good[$k] }; $copy[$Key] = $Value; return $copy }
                $cases = [ordered]@{
                    'the spec file outside the temp folder' = { & $ask $good 'C:\spec.json' }
                    'a path under MediaStation of the local app data' = { & $ask (& $with 'reportRoot' (Join-Path $localAppData 'MediaStation\live-runs')) $specFile }
                    'reportRoot outside the temp folder'    = { & $ask (& $with 'reportRoot' 'C:\live-runs') $specFile }
                    'tree outside the temp folder'          = { & $ask (& $with 'tree' 'C:\tree') $specFile }
                    'lockPath outside the temp folder'      = { & $ask (& $with 'lockPath' 'C:\foreground.lock') $specFile }
                    'repoRoot is this repository'           = { & $ask (& $with 'repoRoot' $scriptRepo) $specFile }
                    'repoRoot holds tools\live-run.ps1'     = { & $ask (& $with 'repoRoot' $copyRoot) $specFile }
                    'idle lock path outside the temp folder' = { & $ask (& $with 'idle' @{ lock = @{ path = 'C:\idle.lock' } }) $specFile }
                    'idle lock log outside the temp folder' = { & $ask (& $with 'idle' @{ lock = @{ log = 'C:\idle.log' } }) $specFile }
                    'buildLog outside the temp folder'     = { & $ask (& $with 'buildLog' 'C:\build.log') $specFile }
                    'the real gate mutex in the spec'      = { & $ask (& $with 'idle' @{ gateMutex = @{ name = 'Local\MediaStation.Gate' } }) $specFile }
                    'repoRoot is not a full path'           = { & $ask (& $with 'repoRoot' 'repo') $specFile }
                    'no tree'                               = { & $ask (& $with 'tree' '') $specFile }
                    'the real gate mutex'                   = { & $ask $good $specFile 'Local\MediaStation.Gate' }
                    'a rule turned wrong'                   = { & $ask $good $specFile '' 'build-stop' }
                    'no spec path'                          = { & $ask $good '' }
                }
                foreach ($name in $cases.Keys) { if ((& $cases[$name]) -ceq '') { $p.Add("[$name] is not refused") } }
                $p.ToArray()
            }
        }
    }
    finally {
        $env:GIT_DIR = $savedGitDir
        $env:__COMPAT_LAYER = $savedCompat
        if ($null -ne $savedOwner) { [Environment]::SetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER', [string]$savedOwner) } else { Remove-Item -LiteralPath 'Env:\MS_FOREGROUND_LOCK_OWNER' -ErrorAction SilentlyContinue }
        Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
    }
}

function Invoke-StartChildCases {
    # The start as a child process, with -TestStart (the same Invoke-LiveRunStart on a spec file in the temp folder, so a self-test that runs in a main checkout with `live_run = true` never starts a real run): a refusal for
    # the switch, a refusal for a linked worktree, a whole red run, the guard, and the callers of the real path that are refused before anything is read. -Temp is the temp folder of the process cases.
    param([string]$Temp)
    $savedModule = $env:LIVE_RUN_FAKE_MODULE
    $savedLock = $env:LIVE_RUN_FAKE_LOCK
    $env:LIVE_RUN_FAKE_MODULE = Join-Path $PSScriptRoot 'MediaStation.Checks.psm1'
    try {
        $writeSpec = {
            param($Fixture, [string]$Name, [string]$RepoRoot = '')
            $specPath = Join-Path $Fixture.Base "$Name-spec.json"
            $spec = [ordered]@{
                repoRoot = $(if ($RepoRoot -ne '') { $RepoRoot } else { $Fixture.Repo }); tree = $Fixture.Tree; reportRoot = $Fixture.ReportRoot; lockPath = $Fixture.LockPath; buildLog = $Fixture.BuildLog; callTimeoutMinutes = 5
                idle = [ordered]@{ lock = [ordered]@{ real = $true; path = $Fixture.LockPath }; l5 = [ordered]@{ trx = @(New-FakeTrxText -Rows (New-FakeTrxRows 'Ns.ClassA' 'One' @('Passed'))); caseLines = @('CASE PASS c-pass') } }
                build = [ordered]@{ 'dotnet-publish' = [ordered]@{ exit = 0; exe = $true } }
            }
            [System.IO.File]::WriteAllText($specPath, ($spec | ConvertTo-Json -Depth 8))
            return $specPath
        }
        $startChild = { param([string]$SpecPath) return (Invoke-LiveRunChild -Arguments @('-TestStart', '-StartSpecPath', $SpecPath, '-Trigger', 'epic', '-Scope', 'epic-fake')) }

        Add-IdleCase 'start-child-live-run-off' {
            $fixture = New-StartFixture -Temp $Temp -Name 'child-off' -Toml "[workflow]`nroute = 1`n" -NoGit
            $env:LIVE_RUN_FAKE_LOCK = $fixture.LockPath
            $child = & $startChild (& $writeSpec $fixture 'off')
            @(Get-RefusalProblems -Lines $child.Lines -Code $child.Code -Reason 'live-run-off') + @(Get-StartNothingProblems -Fixture $fixture -Run $null)
        }

        Add-IdleCase 'start-child-linked-worktree' {
            $fixture = New-StartFixture -Temp $Temp -Name 'child-linked'
            $linked = Join-Path $fixture.Base 'linked'
            $added = Invoke-TestGit -Repo $fixture.Repo -Arguments @('worktree', 'add', '--detach', $linked, 'master')
            if ($added.ExitCode -ne 0) { return @("git worktree add gave $($added.ExitCode)") }
            $env:LIVE_RUN_FAKE_LOCK = $fixture.LockPath
            $child = & $startChild (& $writeSpec $fixture 'linked' $linked)
            @(Get-RefusalProblems -Lines $child.Lines -Code $child.Code -Reason 'worktree') + @(Get-StartNothingProblems -Fixture $fixture -Run $null)
        }

        Add-IdleCase 'start-child-full-run-red' {
            $p = New-Object System.Collections.Generic.List[string]
            $fixture = New-StartFixture -Temp $Temp -Name 'child-full'
            $master = ([string](Invoke-TestGit -Repo $fixture.Repo -Arguments @('rev-parse', 'master')).Lines[0]).Trim()
            $env:LIVE_RUN_FAKE_LOCK = $fixture.LockPath
            $child = & $startChild (& $writeSpec $fixture 'full')
            if ($child.Code -ne 1) { $p.Add("exit $($child.Code), expected 1; lines [$($child.Lines -join ' | ')]") }
            $last = $(if (@($child.Lines).Count -gt 0) { [string]@($child.Lines)[-1] } else { '' })
            $match = [regex]::Match($last, '^LIVE-RUN red (.+)$')
            if (-not $match.Success -or -not (Test-Path -LiteralPath $match.Groups[1].Value -PathType Leaf)) { $p.Add("the last line is [$last]"); return $p.ToArray() }
            $report = Get-Content -LiteralPath $match.Groups[1].Value -Raw -Encoding UTF8 | ConvertFrom-Json
            $byId = @{}
            foreach ($item in @($report.items)) { $byId[[string]$item.id] = ("$($item.result) $($item.reason)").Trim() }
            $expected = [ordered]@{ 'check-fake-green#1' = 'pass'; 'check-fake-red#1' = 'fail'; 'desktop:Ns.ClassA' = 'pass'; 'desktop:check-checks-module#c-pass' = 'pass' }
            foreach ($id in $expected.Keys) { if ($byId[$id] -cne $expected[$id]) { $p.Add("item $id is [$($byId[$id])], expected $($expected[$id])") } }
            if ([string]$report.sha -cne $master) { $p.Add("report sha [$($report.sha)], expected $master") }
            if (Test-Path -LiteralPath $fixture.LockPath) { $p.Add('the lock file is still there') }
            if (-not (Test-Path -LiteralPath (Get-LiveRunExePath -Tree $fixture.Tree))) { $p.Add('no MediaStation.exe in the worktree') }
            $p.ToArray()
        }

        Add-IdleCase 'start-child-test-start-guard' {
            $p = New-Object System.Collections.Generic.List[string]
            $outside = Join-Path $Temp 'outside-spec.json'
            [System.IO.File]::WriteAllText($outside, '{ "repoRoot": "C:\\repo", "tree": "C:\\tree", "reportRoot": "C:\\reports", "lockPath": "C:\\lock" }')
            $child = Invoke-LiveRunChild -Arguments @('-TestStart', '-StartSpecPath', $outside, '-Trigger', 'epic', '-Scope', 'epic-fake')
            if ($child.Code -ne 2 -or @($child.Lines).Count -eq 0 -or [string]@($child.Lines)[-1] -cne 'LIVE-RUN could-not-run none' -or ($child.Lines -join "`n") -cnotmatch 'live-run: -TestStart refused') { $p.Add("a spec outside the temp folder: exit $($child.Code), lines [$($child.Lines -join ' | ')]") }
            $broken = Invoke-LiveRunChild -Arguments @('-TestStart', '-StartSpecPath', $outside, '-BreakRule', 'build-stop', '-Trigger', 'epic', '-Scope', 'epic-fake')
            if ($broken.Code -ne 2 -or ($broken.Lines -join "`n") -cnotmatch '-BreakRule build-stop is only for -SelfTest') { $p.Add("-BreakRule with -TestStart: exit $($broken.Code), lines [$($broken.Lines -join ' | ')]") }
            $p.ToArray()
        }

        # The callers of the real path that are refused before anything is read: no -Trigger, a pair that is not one, and a parameter of the tests with no test switch. Nothing starts; no REFUSED line (that is for the switch).
        Add-IdleCase 'start-child-bad-caller' {
            $p = New-Object System.Collections.Generic.List[string]
            $none = Join-Path $Temp 'none.json'
            $callers = [ordered]@{
                'no trigger'                    = @()
                'epic with no scope'            = @('-Trigger', 'epic')
                'probe with a scope'            = @('-Trigger', 'probe', '-Scope', 'epic-x')
                'a map with no test switch'     = @('-Trigger', 'epic', '-Scope', 'epic-x', '-MapPath', $none)
                'a root with no test switch'    = @('-Trigger', 'epic', '-Scope', 'epic-x', '-Root', $Temp)
                'a report root with no switch'  = @('-Trigger', 'epic', '-Scope', 'epic-x', '-ReportRoot', (Join-Path $Temp 'r'))
                'a fake spec with no switch'    = @('-Trigger', 'epic', '-Scope', 'epic-x', '-IdleFakePath', $none)
                'a mutex name with no switch'   = @('-Trigger', 'epic', '-Scope', 'epic-x', '-MutexName', 'x')
                'a rule turned wrong'           = @('-Trigger', 'epic', '-Scope', 'epic-x', '-BreakRule', 'build-stop')
            }
            foreach ($name in $callers.Keys) {
                $child = Invoke-LiveRunChild -Arguments @($callers[$name])
                $text = $child.Lines -join "`n"
                if ($child.Code -ne 2 -or @($child.Lines).Count -eq 0 -or [string]@($child.Lines)[-1] -cne 'LIVE-RUN could-not-run none' -or $text -cnotmatch 'live-run: ' -or $text -cmatch 'REFUSED') { $p.Add("[$name] exit $($child.Code), lines [$($child.Lines -join ' | ')]") }
                if (@($child.Lines | Where-Object { $_ -clike 'LIVE-RUN *' }).Count -ne 1) { $p.Add("[$name] more than one line starts with LIVE-RUN") }
            }
            if (Test-Path -LiteralPath (Join-Path $Temp 'r')) { $p.Add('a report folder was made') }
            $p.ToArray()
        }
    }
    finally {
        $env:LIVE_RUN_FAKE_MODULE = $savedModule
        $env:LIVE_RUN_FAKE_LOCK = $savedLock
    }
}

# --- The drift probe (ticket 7.7, AD-21, AD-22, AD-23): cases of tools/live-run/probe.ps1 and of the probe in the pipeline and in the start. The three tools of the probe are a fake seam, except in two cases: R4-P12 runs real `node` on
# fake tools in a temp tree (the lock owner), and R4-P9 runs the real `tonight` tool on a seeded folder of runs. The real assessment (L3 in headless Edge, minutes) is not here: the step `selftests` of the gate has a limit of 25 min,
# so it runs under -ProbeAssessCases only (R6-P14). ---

function New-FakeProbeProcess {
    # Test only: the result of a process of a tool (what the seam -ProbeRunner returns): the lines are the JSON of -Json (one line), or -Lines as they are.
    param($Json = $null, [string[]]$Lines = $null, [int]$ExitCode = 0, [bool]$Stopped = $false, [bool]$TimedOut = $false)
    $all = @()
    if ($null -ne $Lines) { $all = @($Lines) }
    elseif ($null -ne $Json) { $all = @(($Json | ConvertTo-Json -Compress -Depth 8)) }
    return [pscustomobject]@{ Lines = $all; ExitCode = $ExitCode; TimedOut = $TimedOut; Stopped = $Stopped; Error = '' }
}

function New-FakeProbeRunner {
    # Test only: the seam -ProbeRunner on a table tool -> answer. An answer is a process (New-FakeProbeProcess), a script block (param($Arguments), returns a process) or a string (the seam throws it). Each call adds
    # `<tool> <arguments>` to $script:FakeProbeCalls, whatever the answer.
    param([hashtable]$Answers)
    $script:FakeProbeCalls = New-Object System.Collections.Generic.List[string]
    $script:FakeProbeAnswers = $Answers
    return {
        param([string]$Tool, [string[]]$Arguments)
        $script:FakeProbeCalls.Add(((@($Tool) + @($Arguments)) -join ' '))
        $answer = $script:FakeProbeAnswers[$Tool]
        if ($answer -is [scriptblock]) { return (& $answer $Arguments) }
        if ($answer -is [string]) { throw $answer }
        return $answer
    }
}

function Get-ProbeDumpDir {
    # Test only: the folder `raw` of a capture, under %LOCALAPPDATA% as the real tool makes it (only the text is used; no folder is made).
    $base = $(if (-not [string]::IsNullOrEmpty($env:LOCALAPPDATA)) { $env:LOCALAPPDATA } else { [System.IO.Path]::GetTempPath().TrimEnd('\') })
    return (Join-Path $base 'MediaStation\drift-probe\20261222T020000Z\raw')
}

function New-ProbeAnswers {
    # Test only: the answers of a healthy night (the probe has not run tonight, five screens captured with the browse page, no drift); a parameter replaces one answer.
    param($Tonight = $null, $Capture = $null, $Assess = $null, [string]$Dump = '')
    if ($Dump.Length -eq 0) { $Dump = Get-ProbeDumpDir }
    if ($null -eq $Tonight) { $Tonight = New-FakeProbeProcess -Json ([ordered]@{ result = 'done'; ranTonight = $false; runId = $null }) }
    if ($null -eq $Capture) { $Capture = New-FakeProbeProcess -Json ([ordered]@{ result = 'captured'; reason = $null; detail = $null; browseCaptured = $true; dumpDir = $Dump; screens = @(); counts = [ordered]@{ planned = 5; captured = 5 }; dropped = @() }) }
    if ($null -eq $Assess) { $Assess = New-FakeProbeProcess -Json ([ordered]@{ result = 'pass'; reason = $null; detail = $null; findings = @(); executed = [ordered]@{} }) }
    return @{ tonight = $Tonight; capture = $Capture; assess = $Assess }
}

function New-ProbeCaptureAnswer {
    # Test only: the answer of the capture for a result (`could-not-run` or `error`) with a reason and a detail.
    param([string]$Result, [string]$Reason, [string]$Detail = 'a detail', [int]$ExitCode = 0)
    return (New-FakeProbeProcess -Json ([ordered]@{ result = $Result; reason = $Reason; detail = $Detail; browseCaptured = $false; dumpDir = $null; screens = @(); counts = [ordered]@{ planned = 5; captured = 0 }; dropped = @() }) -ExitCode $ExitCode)
}

function Invoke-ProbeRun {
    # Test only: Invoke-FakePipeline with -Trigger probe and the fake seam of the tools. Returns Run (the result of Invoke-FakePipeline) and Calls (the calls of the seam, `<tool> <arguments>`).
    param([string]$Temp, [string]$Name, [hashtable]$Answers, [hashtable]$Spec = @{}, [switch]$AllowLocked, [object[]]$Items = @(), [string]$Trigger = 'probe', [string]$Scope = '', [scriptblock]$Runner = $null, [scriptblock]$Clock = $null,
        $SummaryAnswer = $null, [string]$SummaryOut = '', [scriptblock]$ProbeSummary = $null)
    $seam = $(if ($null -ne $Runner) { $Runner } else { New-FakeProbeRunner -Answers $Answers })
    $run = Invoke-FakePipeline -Temp $Temp -Name $Name -Items $Items -Spec $Spec -Trigger $Trigger -Scope $Scope -ProbeRunner $seam -AllowLocked:$AllowLocked -Clock $Clock -SummaryAnswer $SummaryAnswer -SummaryOut $SummaryOut -ProbeSummary $ProbeSummary
    return [pscustomobject]@{ Run = $run; Calls = @($script:FakeProbeCalls | ForEach-Object { [string]$_ }) }
}

function Get-ProbeItemProblems {
    # Test only: the problems of a probe run: the exit code, the last line, and the report (`trigger` probe, no scope, ONE item `drift-probe` with `mapStatus` probe, the result, the reason and the start of the evidence).
    param($Run, [int]$Code, [string]$Verdict, [string]$Result, [string]$Reason = '', [string]$Evidence = '')
    $p = New-Object System.Collections.Generic.List[string]
    if ($Run.Code -ne $Code) { $p.Add("exit $($Run.Code), expected $Code") }
    $expectedLast = "LIVE-RUN $Verdict $($Run.RunDir)\report.json"
    if ($Run.Lines.Count -eq 0 -or $Run.Lines[-1] -cne $expectedLast) { $p.Add("last line [$(if ($Run.Lines.Count -gt 0) { $Run.Lines[-1] })], expected [$expectedLast]") }
    if ($null -eq $Run.Report) { $p.Add("no report [$($Run.Err)]"); return $p.ToArray() }
    if ($Run.Report.trigger -cne 'probe' -or $null -ne $Run.Report.scope) { $p.Add("trigger [$($Run.Report.trigger)] scope [$($Run.Report.scope)]") }
    $items = @($Run.Report.items)
    if ($items.Count -ne 1) { $p.Add("$($items.Count) items, expected 1"); return $p.ToArray() }
    $item = $items[0]
    if ($item.id -cne 'drift-probe' -or $item.mapStatus -cne 'probe') { $p.Add("id [$($item.id)] mapStatus [$($item.mapStatus)]") }
    if ($item.result -cne $Result -or [string]$item.reason -cne $Reason) { $p.Add("result [$($item.result) $($item.reason)], expected [$Result $Reason]") }
    if (-not ([string]$item.evidence).StartsWith($Evidence, [StringComparison]::Ordinal)) { $p.Add("evidence [$($item.evidence)] does not start with [$Evidence]") }
    if (([string]$item.evidence).Length -gt 500) { $p.Add("evidence has $(([string]$item.evidence).Length) characters") }
    return $p.ToArray()
}

function Test-ProbeOutcome {
    # Test only: one probe run and its expected outcome in one call; returns the problems with the name of the run in front.
    param([string]$Temp, [string]$Name, [hashtable]$Answers, [int]$Code, [string]$Verdict, [string]$Result, [string]$Reason = '', [string]$Evidence = '', [string]$Calls)
    $r = Invoke-ProbeRun -Temp $Temp -Name $Name -Answers $Answers
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($problem in @(Get-ProbeItemProblems -Run $r.Run -Code $Code -Verdict $Verdict -Result $Result -Reason $Reason -Evidence $Evidence)) { $problems.Add("${Name}: $problem") }
    $called = (@($r.Calls | ForEach-Object { ($_ -split ' ')[0] }) -join ',')
    if ($called -cne $Calls) { $problems.Add("${Name}: tools called [$called], expected [$Calls]") }
    return $problems.ToArray()
}

function Invoke-ProbeCases {
    # The cases of the drift probe (rows R6-P1 ... R4-P13 of the matrix of ticket 7.7). Each has a negative case. -Temp is the temp folder of the process cases of the self-test.
    param([string]$Temp)
    $temp = Join-Path $Temp 'probe'
    [void](New-Item -ItemType Directory -Path $temp -Force)
    $script:ProbeToolsDir = $PSScriptRoot
    $dump = Get-ProbeDumpDir
    $dumpShown = '%LOCALAPPDATA%\MediaStation\drift-probe\20261222T020000Z\raw'
    $mapItems = @((New-FakeItem 'check-fake-a#1' -Run 'tools/check-fake-a.ps1'), (New-FakeItem 'check-fake-b#1' -Run 'tools/check-fake-b.ps1'))
    $savedOwner = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')

    # The plan, the output of a tool, the path and the config (pure).
    Add-IdleCase 'probe-plan-is-one-invocation' {
        $p = New-Object System.Collections.Generic.List[string]
        $plan = New-LiveRunProbePlan
        if ($plan.Count -ne 1 -or $plan.Run -ne 1 -or $plan.Invocations.Count -ne 1 -or $plan.L5 -ne 0) { $p.Add("plan counts $($plan.Count)/$($plan.Run)/$($plan.L5)") }
        $one = $plan.Invocations[0]
        if ($one.Key -cne 'drift-probe' -or $one.Slot -cne 'drift-probe' -or $one.Kind -cne 'probe' -or -not $one.Runs) { $p.Add("invocation $($one.Key) $($one.Slot) $($one.Kind) $($one.Runs)") }
        # Negative: the plan of the map has no probe, and a plan of the map with the same items has the checks.
        $mapPlan = Get-LiveRunPlan -Items $mapItems
        if (@($mapPlan.Invocations | Where-Object { $_.Kind -ceq 'probe' }).Count -ne 0 -or $mapPlan.Count -ne 2) { $p.Add('the plan of the map has a probe or lost a check') }
        $p.ToArray()
    }

    Add-IdleCase 'probe-output-is-the-last-json-object' {
        $p = New-Object System.Collections.Generic.List[string]
        $good = @('noise', '{"result":"old"}', 'more noise', '{"result":"pass","n":1}', 'live-run: the call passed its time limit of 30 min; its process tree was stopped')
        $json = ConvertFrom-LiveRunProbeOutput -Lines $good
        if ($null -eq $json -or $json.result -cne 'pass') { $p.Add('the last JSON object is not read') }
        # A stderr object with no `result` after the answer does not hide it; an object with no `result` is read only when it is the only one.
        $mixed = ConvertFrom-LiveRunProbeOutput -Lines @('{"result":"pass"}', '{"warning":"x"}')
        if ($null -eq $mixed -or $mixed.result -cne 'pass') { $p.Add('an object with no result hid the answer') }
        $only = ConvertFrom-LiveRunProbeOutput -Lines @('{"warning":"x"}')
        if ($null -eq $only -or $null -ne $only.PSObject.Properties['result']) { $p.Add('the only object is not read as it is') }
        # Negative: no object, a list, a broken object and a null line give nothing, never a result.
        foreach ($bad in @(@(), @('noise'), @('[1,2]'), @('{"result":'), @($null, ''), @('{not json}'))) {
            if ($null -ne (ConvertFrom-LiveRunProbeOutput -Lines @($bad))) { $p.Add("[$(@($bad) -join ' | ')] gave an object") }
        }
        $p.ToArray()
    }

    Add-IdleCase 'probe-path-and-evidence-format' {
        $p = New-Object System.Collections.Generic.List[string]
        $local = 'C:\Users\someone\AppData\Local'
        $shown = Format-LiveRunProbePath -Path "$local\MediaStation\drift-probe\20261222T020000Z\raw" -LocalAppData $local
        if ($shown -cne '%LOCALAPPDATA%\MediaStation\drift-probe\20261222T020000Z\raw') { $p.Add("path [$shown]") }
        if ((Format-LiveRunProbePath -Path 'c:\users\SOMEONE\appdata\local\MediaStation\x' -LocalAppData $local) -cne '%LOCALAPPDATA%\MediaStation\x') { $p.Add('the prefix is not compared without case') }
        # Negative: a folder that only starts with the same text is not under %LOCALAPPDATA%; another path keeps its last two parts and no account name.
        $other = Format-LiveRunProbePath -Path "$local-old\MediaStation\x" -LocalAppData $local
        if ($other -cne '...\MediaStation\x' -or $other -cmatch 'someone') { $p.Add("another path [$other]") }
        if ((Format-LiveRunProbePath -Path '' -LocalAppData $local) -cne '') { $p.Add('an empty path is not empty') }
        $base = $(if (-not [string]::IsNullOrEmpty($env:LOCALAPPDATA)) { $env:LOCALAPPDATA } else { $local })
        $long = New-LiveRunProbeOutcome -Result 'fail' -Reason 'drift' -Word 'drift' -Text ('x' * 900) -DumpDir "$base\MediaStation\a\raw"
        if ($long.Evidence.Length -gt 500 -or -not $long.Evidence.StartsWith('drift: x', [StringComparison]::Ordinal) -or -not $long.Evidence.EndsWith('; dump %LOCALAPPDATA%\MediaStation\a\raw', [StringComparison]::Ordinal)) { $p.Add("long evidence [$($long.Evidence.Length)]") }
        # No account name (review of 7.7): a path of the profile and a path of %LOCALAPPDATA% in a text, and a path of the profile alone, are named by their variable; another account is not touched.
        $profile = 'C:\Users\someone'
        if ((Format-LiveRunProbePath -Path "$profile\raw" -LocalAppData $local -UserProfile $profile) -cne '%USERPROFILE%\raw') { $p.Add('a path of the profile keeps the account name') }
        $protected = Protect-LiveRunProbeText -Text "boom at $local\x and $profile\y" -LocalAppData $local -UserProfile $profile
        if ($protected -cne 'boom at %LOCALAPPDATA%\x and %USERPROFILE%\y') { $p.Add("a text keeps the account name [$protected]") }
        if ((Protect-LiveRunProbeText -Text 'C:\Users\other\y and nothing' -LocalAppData $local -UserProfile $profile) -cne 'C:\Users\other\y and nothing') { $p.Add('another account was changed') }
        # Independent review of 7.7: the form with `/` (a Node path, a URL file:///) and the profile itself have no account name either.
        $slashed = Protect-LiveRunProbeText -Text 'at file:///C:/Users/someone/AppData/Local/x.mjs:1 and C:/Users/someone/y' -LocalAppData $local -UserProfile $profile
        if ($slashed -cne 'at file:///%LOCALAPPDATA%/x.mjs:1 and %USERPROFILE%/y') { $p.Add("a text with / keeps the account name [$slashed]") }
        if ((Format-LiveRunProbePath -Path $profile -LocalAppData $local -UserProfile $profile) -cne '%USERPROFILE%') { $p.Add('the profile folder itself keeps the account name') }
        $line = New-LiveRunProbeOutcome -Result 'pass' -Word 'pass' -Text "one`r`ntwo   three"
        if ($line.Evidence -cne 'pass: one two three') { $p.Add("white space [$($line.Evidence)]") }
        # The evidence of a stopped item is cut and has one line, as the evidence of a tool (review of 7.7).
        $stopRow = Get-LiveRunProbeItemResult -Stopped ([pscustomobject]@{ Reason = 'prepare-failed'; Ran = $false; Cause = ''; Gate = ("the build failed`r`n" + ('y' * 900)) })
        if ($stopRow.Evidence.Length -gt 500 -or $stopRow.Evidence.Contains("`n") -or $stopRow.Result -cne 'could-not-run' -or $stopRow.Reason -cne 'prepare-failed' -or -not $stopRow.Evidence.StartsWith('could-not-run: drift-probe: not run, the build failed y', [StringComparison]::Ordinal)) { $p.Add("a long stop text [$($stopRow.Evidence.Length)] [$($stopRow.Evidence.Substring(0, [Math]::Min(80, $stopRow.Evidence.Length)))]") }
        $p.ToArray()
    }

    Add-IdleCase 'probe-config-allow-locked-needs-json-true' {
        $p = New-Object System.Collections.Generic.List[string]
        if (-not (Read-LiveRunProbeConfig -Text '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": true }').AllowLocked) { $p.Add('a JSON true is not read') }
        if (-not (Read-LiveRunProbeConfig -Text ([string][char]0xFEFF + '{"allowLocked":true}')).AllowLocked) { $p.Add('a JSON true after a BOM is not read') }
        # Negative: no key, false, a string, a number, null, a list, a broken file, no file, a key of another case: all false.
        foreach ($text in @('{ "nights": 7 }', '{ "allowLocked": false }', '{ "allowLocked": "true" }', '{ "allowLocked": 1 }', '{ "allowLocked": null }', '{ "allowLocked": [true] }', '{ "AllowLocked": true }', '{ "ALLOWLOCKED": true }', '[true]', '{ "allowLocked": true', '', $null)) {
            if ((Read-LiveRunProbeConfig -Text $text).AllowLocked) { $p.Add("[$text] gave true") }
        }
        # The file of the repository: a person sets it to true after the measurement (ticket 7.9), never an agent.
        $shipped = [System.IO.File]::ReadAllText((Join-Path (Split-Path -Parent $PSScriptRoot) 'tools\drift-probe.config.json'))
        if ((Read-LiveRunProbeConfig -Text $shipped).AllowLocked) { $p.Add('tools/drift-probe.config.json has allowLocked true') }
        if ($shipped -cnotmatch '"allowLocked"\s*:\s*false') { $p.Add('tools/drift-probe.config.json has no key allowLocked with false') }
        $p.ToArray()
    }

    # R6-P1: a healthy dump is `pass`. With map items in the call the report still has one item and no check runs.
    Add-IdleCase 'probe-healthy-dump-is-pass' {
        $p = New-Object System.Collections.Generic.List[string]
        $r = Invoke-ProbeRun -Temp $temp -Name 'probe-p1' -Answers (New-ProbeAnswers) -Items $mapItems
        foreach ($problem in @(Get-ProbeItemProblems -Run $r.Run -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: ')) { $p.Add($problem) }
        if (-not ([string]$r.Run.Report.items[0].evidence).EndsWith("; dump $dumpShown", [StringComparison]::Ordinal) -and $env:LOCALAPPDATA) { $p.Add("evidence [$($r.Run.Report.items[0].evidence)] does not end with the dump path") }
        if ($r.Run.Calls.Count -ne 0) { $p.Add("checks were called: $($r.Run.Calls -join ',')") }
        if ((@($r.Calls | ForEach-Object { ($_ -split ' ')[0] }) -join ',') -cne 'tonight,capture,assess') { $p.Add("tools [$(@($r.Calls | ForEach-Object { ($_ -split ' ')[0] }) -join ',')]") }
        $assess = [string]@($r.Calls | Where-Object { $_ -clike 'assess *' })[0]
        foreach ($part in @("--dump $dump", "--work $($r.Run.RunDir)\probe-work", "--repo $temp", '--browse-captured yes')) { if (-not $assess.Contains($part)) { $p.Add("assess call [$assess] has no [$part]") } }
        $tonight = [string]@($r.Calls | Where-Object { $_ -clike 'tonight *' })[0]
        if (-not $tonight.StartsWith('tonight tonight --config ', [StringComparison]::Ordinal)) { $p.Add("tonight call [$tonight] does not start with the command tonight") }
        foreach ($part in @("--config $temp\tools\drift-probe.config.json", "--runs $temp\reports-probe-p1")) { if (-not $tonight.Contains($part)) { $p.Add("tonight call [$tonight] has no [$part]") } }
        if (($r.Run.LockLog -join ',') -cne 'acquire,release' -or $r.Run.LockExists) { $p.Add("lock log [$($r.Run.LockLog -join ',')]") }
        $invocation = @(Get-FakeEvents $r.Run 'invocation')
        if ($invocation.Count -ne 1 -or $invocation[0].key -cne 'drift-probe' -or $invocation[0].kind -cne 'probe' -or @($invocation[0].calls).Count -ne 3) { $p.Add("invocation events $($invocation.Count)") }
        $plan = @(Get-FakeEvents $r.Run 'plan')
        if ($plan.Count -ne 1 -or $plan[0].invocations -ne 1) { $p.Add('the plan event does not have one invocation') }
        # Negative: a capture without the browse page gives `--browse-captured no`.
        $noBrowse = New-FakeProbeProcess -Json ([ordered]@{ result = 'captured'; reason = $null; detail = $null; browseCaptured = $false; dumpDir = $dump })
        $r2 = Invoke-ProbeRun -Temp $temp -Name 'probe-p1-nobrowse' -Answers (New-ProbeAnswers -Capture $noBrowse)
        if (-not ([string]@($r2.Calls | Where-Object { $_ -clike 'assess *' })[0]).EndsWith('--browse-captured no', [StringComparison]::Ordinal)) { $p.Add('a capture without the browse page did not give --browse-captured no') }
        $p.ToArray()
    }

    # R6-P2: drift is `fail drift`, with the names of the files; at most 5 findings.
    Add-IdleCase 'probe-drift-is-fail-drift' {
        $p = New-Object System.Collections.Generic.List[string]
        $findings = @([ordered]@{ kind = 'kept-uia-missing'; file = 'browse.html'; screen = 'browse' }, [ordered]@{ kind = 'l3-red'; file = 'browse.html'; screen = 'browse' })
        $drift = New-FakeProbeProcess -Json ([ordered]@{ result = 'drift'; reason = $null; detail = $null; findings = $findings; executed = [ordered]@{} }) -ExitCode 1
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p2' -Answers (New-ProbeAnswers -Assess $drift) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'drift' -Evidence "drift: kept-uia-missing browse.html; l3-red browse.html; dump $dumpShown" -Calls 'tonight,capture,assess')) { $p.Add($problem) }
        $many = @(1..7 | ForEach-Object { [ordered]@{ kind = "kind$_"; file = "file$_.html"; screen = 'browse' } })
        $drift7 = New-FakeProbeProcess -Json ([ordered]@{ result = 'drift'; findings = $many }) -ExitCode 1
        $r = Invoke-ProbeRun -Temp $temp -Name 'probe-p2-many' -Answers (New-ProbeAnswers -Assess $drift7)
        $evidence = [string]$r.Run.Report.items[0].evidence
        if (-not $evidence.Contains('kind5 file5.html') -or $evidence.Contains('kind6')) { $p.Add("the evidence has not 5 findings: [$evidence]") }
        # Negative: the same run with a pass answer is green (P1), and a drift with no findings still says drift.
        $none = New-FakeProbeProcess -Json ([ordered]@{ result = 'drift'; findings = @() }) -ExitCode 1
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p2-none' -Answers (New-ProbeAnswers -Assess $none) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'drift' -Evidence 'drift: ' -Calls 'tonight,capture,assess')) { $p.Add($problem) }
        # Independent review of 7.7: a finding with no kind and no file adds no empty name.
        $blank = New-FakeProbeProcess -Json ([ordered]@{ result = 'drift'; findings = @('just text', [ordered]@{ screen = $null }, [ordered]@{ kind = 'l3-red'; file = 'a.html' }) }) -ExitCode 1
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p2-blank' -Answers (New-ProbeAnswers -Assess $blank) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'drift' -Evidence "drift: l3-red a.html; dump $dumpShown" -Calls 'tonight,capture,assess')) { $p.Add($problem) }
        $p.ToArray()
    }

    # R6-P3: an error of the assessment is `fail error`, never `pass`.
    Add-IdleCase 'probe-assess-error-is-fail-error' {
        $p = New-Object System.Collections.Generic.List[string]
        $error1 = New-FakeProbeProcess -Json ([ordered]@{ result = 'error'; reason = 'l3-timeout'; detail = 'L3 did not end in 900 s'; findings = @() }) -ExitCode 2
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p3-error' -Answers (New-ProbeAnswers -Assess $error1) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence "error: assess l3-timeout: L3 did not end in 900 s; dump $dumpShown" -Calls 'tonight,capture,assess')) { $p.Add($problem) }
        # No JSON object, a result that is not known, and a process that could not start: all `fail error` (the exit code 0 says nothing).
        $cases = [ordered]@{
            'no-json'    = (New-FakeProbeProcess -Lines @('Unhandled exception', 'at node:internal') -ExitCode 0)
            'no-output'  = (New-FakeProbeProcess -Lines @() -ExitCode 0)
            'unknown'    = (New-FakeProbeProcess -Json ([ordered]@{ result = 'maybe' }) -ExitCode 0)
            'no-result'  = (New-FakeProbeProcess -Json ([ordered]@{ detail = 'x' }) -ExitCode 0)
            'timed-out'  = (New-FakeProbeProcess -Lines @('live-run: the call passed its time limit of 30 min; its process tree was stopped') -ExitCode -1 -TimedOut $true)
        }
        foreach ($name in $cases.Keys) {
            foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name "probe-p3-$name" -Answers (New-ProbeAnswers -Assess $cases[$name]) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: assess ' -Calls 'tonight,capture,assess')) { $p.Add($problem) }
        }
        $p.ToArray()
    }

    # R6-P4: a limit page of the capture is `could-not-run limit`; the assessment is not called. Every reason of the list keeps its reason.
    Add-IdleCase 'probe-capture-could-not-run-keeps-its-reason' {
        $p = New-Object System.Collections.Generic.List[string]
        foreach ($reason in @('limit', 'no-session', 'no-profile', 'busy', 'lock', 'locked', 'user-returned', 'not-under-runner')) {
            $answers = New-ProbeAnswers -Capture (New-ProbeCaptureAnswer -Result 'could-not-run' -Reason $reason -Detail 'the reason of the capture' -ExitCode 2)
            foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name "probe-p4-$reason" -Answers $answers -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason $reason -Evidence "could-not-run: capture ${reason}: the reason of the capture" -Calls 'tonight,capture')) { $p.Add($problem) }
        }
        $p.ToArray()
    }

    # R6-P5: a page after the end of the session is `could-not-run no-session` (DW-553); a page of the site is an error.
    Add-IdleCase 'probe-logged-out-page-is-no-session' {
        $p = New-Object System.Collections.Generic.List[string]
        $number = 0
        foreach ($path in @('/', '/pl/', '/pl', '/pl-en', '/EN/', '/en-GB', '/login', '/pl/login', '/PL/Login/', '/es-419/', '/es-419/login')) {
            $number++
            $answers = New-ProbeAnswers -Capture (New-ProbeCaptureAnswer -Result 'error' -Reason 'left-allowed-paths' -Detail "the page left its allowed paths: $path" -ExitCode 2)
            foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name "probe-p5-ok$number" -Answers $answers -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'no-session' -Evidence 'could-not-run: ' -Calls 'tonight,capture')) { $p.Add("[$path] $problem") }
        }
        foreach ($path in @('/watch/80100172', '/browse', '/title/80100172', '/pl/watch/1', '/plx/', '/p/', '/pl/x', '/pllogin', '/login/x', '/loginhelp', '/pl/browse')) {
            $number++
            $answers = New-ProbeAnswers -Capture (New-ProbeCaptureAnswer -Result 'error' -Reason 'left-allowed-paths' -Detail "the page left its allowed paths: $path" -ExitCode 2)
            foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name "probe-p5-bad$number" -Answers $answers -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: capture left-allowed-paths: ' -Calls 'tonight,capture')) { $p.Add("[$path] $problem") }
        }
        # Another reason of `error`, and a detail with no path: errors.
        foreach ($reason in @('open-failed', 'bad-plan', 'navigate-failed')) {
            foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name "probe-p5-$reason" -Answers (New-ProbeAnswers -Capture (New-ProbeCaptureAnswer -Result 'error' -Reason $reason -Detail "the page left its allowed paths: /")) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence "error: capture ${reason}: " -Calls 'tonight,capture')) { $p.Add($problem) }
        }
        $p.ToArray()
    }

    # R6-P6 (DW-547): the field `result` decides, not the exit code.
    Add-IdleCase 'probe-result-field-beats-exit-code' {
        $p = New-Object System.Collections.Generic.List[string]
        $answers = New-ProbeAnswers -Capture (New-ProbeCaptureAnswer -Result 'could-not-run' -Reason 'limit' -ExitCode 1)
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p6-cnr' -Answers $answers -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'limit' -Evidence 'could-not-run: capture limit' -Calls 'tonight,capture')) { $p.Add($problem) }
        $answers = New-ProbeAnswers -Capture (New-ProbeCaptureAnswer -Result 'error' -Reason 'open-failed' -ExitCode 0)
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p6-error' -Answers $answers -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: capture open-failed' -Calls 'tonight,capture')) { $p.Add($problem) }
        $passBadCode = New-FakeProbeProcess -Json ([ordered]@{ result = 'pass'; findings = @() }) -ExitCode 1
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p6-pass' -Answers (New-ProbeAnswers -Assess $passBadCode) -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: ' -Calls 'tonight,capture,assess')) { $p.Add($problem) }
        $driftGoodCode = New-FakeProbeProcess -Json ([ordered]@{ result = 'drift'; findings = @([ordered]@{ kind = 'l3-red'; file = 'modal.html' }) }) -ExitCode 0
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p6-drift' -Answers (New-ProbeAnswers -Assess $driftGoodCode) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'drift' -Evidence 'drift: l3-red modal.html' -Calls 'tonight,capture,assess')) { $p.Add($problem) }
        # Negative: a reason of the capture that is not in the list, and a capture that says captured with no dump folder, are errors.
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p6-foo' -Answers (New-ProbeAnswers -Capture (New-ProbeCaptureAnswer -Result 'could-not-run' -Reason 'foo' -ExitCode 2)) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence "error: capture could-not-run with the reason 'foo'" -Calls 'tonight,capture')) { $p.Add($problem) }
        $noDump = New-FakeProbeProcess -Json ([ordered]@{ result = 'captured'; browseCaptured = $true; dumpDir = $null })
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p6-nodump' -Answers (New-ProbeAnswers -Capture $noDump) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: capture said captured with no dump folder' -Calls 'tonight,capture')) { $p.Add($problem) }
        $p.ToArray()
    }

    # R4-P7: a second run in one night is `could-not-run busy`; capture and assessment are not called.
    Add-IdleCase 'probe-second-run-of-the-night-is-busy' {
        $p = New-Object System.Collections.Generic.List[string]
        $ran = New-FakeProbeProcess -Json ([ordered]@{ result = 'done'; ranTonight = $true; runId = '20261222T020000Z-abc123' })
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p7' -Answers (New-ProbeAnswers -Tonight $ran) -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'busy' -Evidence 'could-not-run: a probe report of this night exists already (run 20261222T020000Z-abc123)' -Calls 'tonight')) { $p.Add($problem) }
        # Negative: `ranTonight` false runs the capture (P1); a `ranTonight` that is not a JSON boolean is an error, never a run.
        $text = New-FakeProbeProcess -Json ([ordered]@{ result = 'done'; ranTonight = 'false'; runId = $null })
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p7-text' -Answers (New-ProbeAnswers -Tonight $text) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: tonight said done' -Calls 'tonight')) { $p.Add($problem) }
        $p.ToArray()
    }

    # R4-P8: no window of the night is `fail error`; the capture does not start.
    Add-IdleCase 'probe-no-window-is-fail-error' {
        $p = New-Object System.Collections.Generic.List[string]
        $refused = New-FakeProbeProcess -Json ([ordered]@{ result = 'refused'; reason = 'no-window' }) -ExitCode 2
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p8-refused' -Answers (New-ProbeAnswers -Tonight $refused) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: the night check refused (no-window)' -Calls 'tonight')) { $p.Add($problem) }
        $failed = New-FakeProbeProcess -Json ([ordered]@{ result = 'error'; reason = 'bad-config'; detail = 'the config cannot be read' }) -ExitCode 1
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p8-error' -Answers (New-ProbeAnswers -Tonight $failed) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence "error: tonight said 'error' bad-config" -Calls 'tonight')) { $p.Add($problem) }
        $nothing = New-FakeProbeProcess -Lines @('crash') -ExitCode 1
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p8-nojson' -Answers (New-ProbeAnswers -Tonight $nothing) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: tonight gave no JSON result' -Calls 'tonight')) { $p.Add($problem) }
        $p.ToArray()
    }

    # R4-P9: the real `tonight` tool on a folder of runs: a probe report of tonight is `busy`; a report of an epic run is not a probe report.
    Add-IdleCase 'probe-real-tonight-tool' {
        $p = New-Object System.Collections.Generic.List[string]
        $now = Get-Date
        $config = Join-Path $temp 'p9-config.json'
        [System.IO.File]::WriteAllText($config, ('{ "windowStart": "' + $now.AddHours(-2).ToString('HH:mm', [System.Globalization.CultureInfo]::InvariantCulture) + '", "windowEnd": "' + $now.AddHours(2).ToString('HH:mm', [System.Globalization.CultureInfo]::InvariantCulture) + '", "nights": 7 }'))
        foreach ($trigger in @('probe', 'epic')) {
            $runs = Join-Path $temp "p9-runs-$trigger"
            $id = $now.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", [System.Globalization.CultureInfo]::InvariantCulture) + '-abc123'
            [void](New-Item -ItemType Directory -Path (Join-Path $runs $id) -Force)
            $scope = $(if ($trigger -ceq 'epic') { '"epic-x"' } else { 'null' })
            [System.IO.File]::WriteAllText((Join-Path (Join-Path $runs $id) 'report.json'), ('{ "schemaVersion": 1, "runId": "' + $id + '", "trigger": "' + $trigger + '", "scope": ' + $scope + ', "startedAt": "' + $now.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", [System.Globalization.CultureInfo]::InvariantCulture) + '", "items": [] }'))
            $script:ProbeP9 = @{ Config = $config; Runs = $runs; Dir = $temp }
            $real = {
                param($Arguments)
                $swapped = @($Arguments)
                for ($i = 0; $i -lt $swapped.Count - 1; $i++) {
                    if ($swapped[$i] -ceq '--config') { $swapped[$i + 1] = $script:ProbeP9.Config }
                    if ($swapped[$i] -ceq '--runs') { $swapped[$i + 1] = $script:ProbeP9.Runs }
                }
                $node = (Get-Command node -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
                return (Invoke-LiveRunProcess -Path $node -Arguments (@((Join-Path $script:ProbeToolsDir 'drift-probe-summary.mjs')) + $swapped) -WorkingDirectory $script:ProbeP9.Dir -TimeoutMinutes 2)
            }
            $answers = New-ProbeAnswers
            $answers['tonight'] = $real
            if ($trigger -ceq 'probe') {
                foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p9-probe' -Answers $answers -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'busy' -Evidence "could-not-run: a probe report of this night exists already (run $id)" -Calls 'tonight')) { $p.Add($problem) }
            }
            else {
                foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p9-epic' -Answers $answers -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: ' -Calls 'tonight,capture,assess')) { $p.Add($problem) }
            }
        }
        # Independent review of 7.7: the report that the pipeline itself writes for a probe run (not a text of the test) is a probe report of this night for the real tool, so the next run is `busy`.
        $written = Invoke-ProbeRun -Temp $temp -Name 'probe-p9-written' -Answers (New-ProbeAnswers) -Clock { [datetime]::UtcNow }
        if ($written.Run.Code -ne 0 -or $null -eq $written.Run.Report) { $p.Add("the written probe run: exit $($written.Run.Code) [$($written.Run.Err)]") }
        else {
            $script:ProbeP9 = @{ Config = $config; Runs = (Join-Path $temp 'reports-probe-p9-written'); Dir = $temp }
            $answers = New-ProbeAnswers
            $answers['tonight'] = $real
            foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-p9-after-written' -Answers $answers -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'busy' -Evidence "could-not-run: a probe report of this night exists already (run $($written.Run.Report.runId))" -Calls 'tonight')) { $p.Add("written report: $problem") }
        }
        $p.ToArray()
    }

    # R4-P10: `allowLocked` lets the probe run on a locked screen when that is the only busy signal.
    Add-IdleCase 'probe-allow-locked-only-for-the-locked-signal' {
        $p = New-Object System.Collections.Generic.List[string]
        $locked = @{ decisions = @(@{ NotificationState = 1 }) }
        $stopped = Invoke-ProbeRun -Temp $temp -Name 'probe-p10-off' -Answers (New-ProbeAnswers) -Spec $locked
        foreach ($problem in @(Get-ProbeItemProblems -Run $stopped.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'locked' -Evidence 'could-not-run: drift-probe: not run, the run stopped (locked)')) { $p.Add("allowLocked false: $problem") }
        if ($stopped.Calls.Count -ne 0 -or $stopped.Run.LockLog.Count -ne 0) { $p.Add("allowLocked false: the seam was called ($($stopped.Calls.Count)) or the lock was taken") }
        $ran = Invoke-ProbeRun -Temp $temp -Name 'probe-p10-on' -Answers (New-ProbeAnswers) -Spec $locked -AllowLocked
        foreach ($problem in @(Get-ProbeItemProblems -Run $ran.Run -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: ')) { $p.Add("allowLocked true: $problem") }
        $decision = @(Get-FakeEvents $ran.Run 'idleVerdict' | Where-Object { $_.phase -ceq 'before-first-item' })
        if ($decision.Count -ne 1 -or $decision[0].allowLocked -ne $true -or $decision[0].idle -ne $true -or $decision[0].result -cne 'idle' -or @($decision[0].reasons) -cnotcontains 'notification:locked') { $p.Add('the idleVerdict event of the allowed lock does not say allowLocked, idle and the reason') }
        if ($ran.Calls.Count -ne 3) { $p.Add("allowLocked true: $($ran.Calls.Count) calls") }
        # Another signal beside the lock stays busy.
        $both = Invoke-ProbeRun -Temp $temp -Name 'probe-p10-both' -Answers (New-ProbeAnswers) -Spec @{ decisions = @(@{ NotificationState = 1; DisplayRequired = $true }) } -AllowLocked
        foreach ($problem in @(Get-ProbeItemProblems -Run $both.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'busy' -Evidence 'could-not-run: ')) { $p.Add("allowLocked with a second signal: $problem") }
        $bothEvent = @(Get-FakeEvents $both.Run 'idleVerdict')
        if ($both.Calls.Count -ne 0 -or $bothEvent.Count -ne 1 -or $bothEvent[0].allowLocked -ne $true -or $bothEvent[0].idle -ne $false -or $bothEvent[0].result -cne 'busy' -or @($bothEvent[0].reasons) -cnotcontains 'display-required') { $p.Add('a second signal did not stop the probe') }
        # Another signal alone is busy with allowLocked too, and an epic run ignores the switch.
        $display = Invoke-ProbeRun -Temp $temp -Name 'probe-p10-display' -Answers (New-ProbeAnswers) -Spec @{ decisions = @(@{ DisplayRequired = $true }) } -AllowLocked
        if ($display.Run.Code -ne 2 -or $display.Calls.Count -ne 0 -or $null -ne (@(Get-FakeEvents $display.Run 'idleVerdict'))[0].allowLocked) { $p.Add('a decision without the locked signal changed with allowLocked') }
        $epic = Invoke-FakePipeline -Temp $temp -Name 'probe-p10-epic' -Items $mapItems -Spec $locked -AllowLocked
        $epicEvent = @(Get-FakeEvents $epic 'idleVerdict')
        if ($epic.Code -ne 2 -or $epic.Calls.Count -ne 0 -or $epic.ById['check-fake-a#1'] -cne 'could-not-run locked' -or $epicEvent.Count -ne 1 -or $null -ne $epicEvent[0].allowLocked) { $p.Add("an epic run with allowLocked: exit $($epic.Code), a [$($epic.ById['check-fake-a#1'])]") }
        $p.ToArray()
    }

    # R4-P11: real input of a person during the call is `could-not-run user-returned`, also when the assessment found drift.
    Add-IdleCase 'probe-real-input-is-user-returned' {
        $p = New-Object System.Collections.Generic.List[string]
        $drift = New-FakeProbeProcess -Json ([ordered]@{ result = 'drift'; findings = @([ordered]@{ kind = 'l3-red'; file = 'browse.html' }) }) -ExitCode 1
        $r = Invoke-ProbeRun -Temp $temp -Name 'probe-p11' -Answers (New-ProbeAnswers -Assess $drift) -Spec @{ input = @(, @(@{ kind = 'keyboard'; flags = 0 })) }
        foreach ($problem in @(Get-ProbeItemProblems -Run $r.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'user-returned' -Evidence 'could-not-run: drift-probe: real input during the invocation (user-returned)')) { $p.Add($problem) }
        if ($r.Calls.Count -ne 3) { $p.Add("$($r.Calls.Count) calls, expected the 3 tools to run before the stop is decided") }
        # Independent review of 7.7: what the tools said and the dump stay in the evidence of the stop.
        $stopEvidence = $(if ($null -ne $r.Run.Report -and @($r.Run.Report.items).Count -eq 1) { [string]$r.Run.Report.items[0].evidence } else { '' })
        if (-not $stopEvidence.Contains('; the tools said drift: l3-red browse.html') -or (-not $stopEvidence.EndsWith("; dump $dumpShown", [StringComparison]::Ordinal) -and $env:LOCALAPPDATA)) { $p.Add("the evidence of the stop lost the tools [$stopEvidence]") }
        # Negative: injected input (flag 0x10) is not a person; the drift stays.
        $injected = Invoke-ProbeRun -Temp $temp -Name 'probe-p11-injected' -Answers (New-ProbeAnswers -Assess $drift) -Spec @{ input = @(, @(@{ kind = 'keyboard'; flags = 0x10 })) }
        foreach ($problem in @(Get-ProbeItemProblems -Run $injected.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'drift' -Evidence 'drift: ')) { $p.Add("injected input: $problem") }
        $p.ToArray()
    }

    # R4-P12: the real seam on fake `node` tools: every child sees MS_FOREGROUND_LOCK_OWNER = the pid of this script, and the lock is gone after the run, also after an exception of the seam.
    Add-IdleCase 'probe-real-runner-children-see-the-lock-owner' {
        $p = New-Object System.Collections.Generic.List[string]
        if ($null -eq (Get-Command node -CommandType Application -ErrorAction SilentlyContinue)) { return @('node is not installed: the real runner cannot be tried') }
        $tree = Join-Path $temp 'p12'
        $tools = Join-Path $tree 'tools'
        [void](New-Item -ItemType Directory -Path $tools -Force)
        $dumpJson = (Join-Path $tree 'dump').Replace('\', '\\')
        $owner = 'owner: process.env.MS_FOREGROUND_LOCK_OWNER ?? ""'
        [System.IO.File]::WriteAllText((Join-Path $tools 'drift-probe-summary.mjs'), "console.log(JSON.stringify({ result: 'done', ranTonight: false, runId: null, $owner, argv: process.argv.slice(2) }));`n")
        [System.IO.File]::WriteAllText((Join-Path $tools 'drift-probe-capture.mjs'), "console.log(JSON.stringify({ result: 'captured', reason: null, detail: null, browseCaptured: true, dumpDir: '$dumpJson', $owner }));`n")
        [System.IO.File]::WriteAllText((Join-Path $tools 'drift-probe-assess.mjs'), "console.log(JSON.stringify({ result: 'pass', reason: null, detail: null, findings: [], executed: {}, $owner, argv: process.argv.slice(2) }));`n")
        $runner = New-LiveRunProbeRunner -Tree $tree -TimeoutMinutes 2 -InputWatch $null
        # The folder of the fake tools is the tree of the run: it is -Root of the pipeline.
        $r = Invoke-FakePipeline -Temp $temp -Name 'probe-p12-tree' -Items $mapItems -Spec @{ lock = @{ real = $true } } -Trigger 'probe' -Scope '' -ProbeRunner $runner -Root $tree
        foreach ($problem in @(Get-ProbeItemProblems -Run $r -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: ')) { $p.Add($problem) }
        $invocation = @(Get-FakeEvents $r 'invocation')
        $lines = $(if ($invocation.Count -eq 1) { @($invocation[0].lines) } else { @() })
        $owned = @($lines | Where-Object { $_ -clike '*"owner":"*' })
        if ($owned.Count -ne 3) { $p.Add("$($owned.Count) tools said their owner, expected 3 [$($lines -join ' | ')]") }
        foreach ($line in $owned) { if (-not $line.Contains('"owner":"' + $PID + '"')) { $p.Add("a child saw another owner: [$line]") } }
        if (-not ([string]@($lines | Where-Object { $_ -clike 'tonight: *' })[0]).Contains('"argv":["tonight","--config"')) { $p.Add('the command tonight did not reach the tool first') }
        if (-not ([string]@($lines | Where-Object { $_ -clike 'assess: *' })[0]).Contains('--browse-captured')) { $p.Add('the arguments of the assessment did not reach the tool') }
        if ($r.LockExists) { $p.Add('the lock file is there after the run') }
        if ([Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER') -cne $savedOwner) { $p.Add('MS_FOREGROUND_LOCK_OWNER was left in the process of the self-test') }
        # Negative: a seam that throws is `fail error`, exit 1, and the lock is released.
        $throwing = { param([string]$Tool, [string[]]$Arguments) throw 'the seam broke' }
        $thrown = Invoke-FakePipeline -Temp $temp -Name 'probe-p12-throw' -Items $mapItems -Spec @{ lock = @{ real = $true } } -Trigger 'probe' -Scope '' -ProbeRunner $throwing -Root $tree
        foreach ($problem in @(Get-ProbeItemProblems -Run $thrown -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: the probe stopped with an exception: the seam broke')) { $p.Add("a seam that throws: $problem") }
        if ($thrown.LockExists -or [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER') -cne $savedOwner) { $p.Add('a seam that throws left the lock or the variable') }
        $p.ToArray()
    }

    # Independent review of 7.7: a call of `tonight` or of the capture that was stopped for real input or passed its limit ends the item, even when it printed a JSON answer; the next tool does not start.
    Add-IdleCase 'probe-stopped-tool-ends-the-item' {
        $p = New-Object System.Collections.Generic.List[string]
        $ok = New-ProbeAnswers
        $stoppedCapture = New-FakeProbeProcess -Lines @($ok['capture'].Lines) -ExitCode -1 -Stopped $true
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-stop-capture' -Answers (New-ProbeAnswers -Capture $stoppedCapture) -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'user-returned' -Evidence 'could-not-run: the capture call was stopped for real input' -Calls 'tonight,capture')) { $p.Add($problem) }
        $lateCapture = New-FakeProbeProcess -Lines @($ok['capture'].Lines) -ExitCode -1 -TimedOut $true
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-late-capture' -Answers (New-ProbeAnswers -Capture $lateCapture) -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: the capture call passed its time limit' -Calls 'tonight,capture')) { $p.Add($problem) }
        $stoppedNight = New-FakeProbeProcess -Lines @($ok['tonight'].Lines) -ExitCode -1 -Stopped $true
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-stop-tonight' -Answers (New-ProbeAnswers -Tonight $stoppedNight) -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'user-returned' -Evidence 'could-not-run: the tonight call was stopped for real input' -Calls 'tonight')) { $p.Add($problem) }
        # Negative: the same answers from calls that were not stopped run all three tools (P1).
        foreach ($problem in @(Test-ProbeOutcome -Temp $temp -Name 'probe-stop-none' -Answers (New-ProbeAnswers) -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: ' -Calls 'tonight,capture,assess')) { $p.Add($problem) }
        $p.ToArray()
    }

    # Independent review of 7.7: the real runner gives each tool the stop at real input of its watch, its tree as the folder, its limit and `node <tree>\tools\<tool>`. Invoke-LiveRunProcess is replaced in this
    # scope (PowerShell finds the nearest function of the calling scopes), so no process starts.
    Add-IdleCase 'probe-real-runner-wires-the-input-stop' {
        $p = New-Object System.Collections.Generic.List[string]
        if ($null -eq (Get-Command node -CommandType Application -ErrorAction SilentlyContinue)) { return @('node is not installed: the real runner cannot be tried') }
        function Invoke-LiveRunProcess {
            param([string]$Path, [string[]]$Arguments = @(), [string]$WorkingDirectory = '', [double]$TimeoutMinutes = 30, [scriptblock]$StopWhen = $null)
            $script:ProbeWiring = [pscustomobject]@{ Path = $Path; Arguments = @($Arguments); WorkingDirectory = $WorkingDirectory; TimeoutMinutes = $TimeoutMinutes; StopWhen = $StopWhen }
            return [pscustomobject]@{ Lines = @(); ExitCode = 0; TimedOut = $false; Stopped = $false; Error = '' }
        }
        $tree = Join-Path $temp 'wiring-tree'
        $person = @{ Start = {}; Stop = { @() }; Peek = { param($Unused) [pscustomobject]@{ Kind = 'keyboard'; Flags = 0; Injected = $false } } }
        $runner = New-LiveRunProbeRunner -Tree $tree -TimeoutMinutes 7 -InputWatch $person
        [void](& $runner 'capture' @('--x', 'y'))
        $seen = $script:ProbeWiring
        if ($null -eq $seen) { $p.Add('the runner did not call Invoke-LiveRunProcess'); return $p.ToArray() }
        if ($seen.WorkingDirectory -cne $tree -or $seen.TimeoutMinutes -ne 7) { $p.Add("folder [$($seen.WorkingDirectory)] limit [$($seen.TimeoutMinutes)]") }
        if ((@($seen.Arguments) -join ' ') -cne ((Join-Path (Join-Path $tree 'tools') 'drift-probe-capture.mjs') + ' --x y')) { $p.Add("arguments [$(@($seen.Arguments) -join ' ')]") }
        if ($null -eq $seen.StopWhen -or -not (& $seen.StopWhen)) { $p.Add('the stop at real input is not given to the tool, or it does not see the person') }
        # Negative: injected input does not stop the tool, and a watch with no Peek gives no stop.
        $script:ProbeWiring = $null
        $injectedWatch = @{ Start = {}; Stop = { @() }; Peek = { param($Unused) [pscustomobject]@{ Kind = 'keyboard'; Flags = 0x10; Injected = $true } } }
        [void](& (New-LiveRunProbeRunner -Tree $tree -TimeoutMinutes 7 -InputWatch $injectedWatch) 'assess' @())
        if ($null -eq $script:ProbeWiring.StopWhen -or (& $script:ProbeWiring.StopWhen)) { $p.Add('injected input stopped the tool') }
        $script:ProbeWiring = $null
        [void](& (New-LiveRunProbeRunner -Tree $tree -TimeoutMinutes 7 -InputWatch @{ Start = {}; Stop = { @() } }) 'tonight' @())
        if ($null -ne $script:ProbeWiring.StopWhen) { $p.Add('a watch with no Peek gave a stop') }
        $p.ToArray()
    }

    # R4-P13: a start with -Trigger probe is refused while live_run is not true: no tree, no lock, no call of the seam.
    Add-IdleCase 'probe-start-refused-while-live-run-is-off' {
        $p = New-Object System.Collections.Generic.List[string]
        $fixture = New-StartFixture -Temp $temp -Name 'probe-p13-off' -Toml "[workflow]`nroute = 1`n" -NoGit
        $seams = New-StartSeams -Fixture $fixture
        $seams['ProbeRunner'] = New-FakeProbeRunner -Answers (New-ProbeAnswers)
        $run = Invoke-StartRun -Fixture $fixture -Seams $seams -Trigger 'probe' -Scope ''
        foreach ($problem in @(Get-RefusalProblems -Lines $run.Lines -Code $run.Code -Reason 'live-run-off')) { $p.Add($problem) }
        foreach ($problem in @(Get-StartNothingProblems -Fixture $fixture -Run $run)) { $p.Add($problem) }
        if ($script:FakeProbeCalls.Count -ne 0) { $p.Add("the seam of the probe was called $($script:FakeProbeCalls.Count) times") }
        # The same, as a child of the script with -TestStart.
        $child = New-StartFixture -Temp $temp -Name 'probe-p13-child' -Toml "[workflow]`nroute = 1`n" -NoGit
        $spec = [ordered]@{ repoRoot = $child.Repo; tree = $child.Tree; reportRoot = $child.ReportRoot; lockPath = $child.LockPath; buildLog = $child.BuildLog; callTimeoutMinutes = 5
            idle = [ordered]@{ lock = [ordered]@{ real = $true; path = $child.LockPath } }; build = [ordered]@{ 'dotnet-publish' = [ordered]@{ exit = 0; exe = $true } } }
        $specPath = Join-Path $child.Base 'probe-spec.json'
        [System.IO.File]::WriteAllText($specPath, ($spec | ConvertTo-Json -Depth 8))
        $savedModule = $env:LIVE_RUN_FAKE_MODULE
        $env:LIVE_RUN_FAKE_MODULE = Join-Path $PSScriptRoot 'MediaStation.Checks.psm1'
        try { $result = Invoke-LiveRunChild -Arguments @('-TestStart', '-StartSpecPath', $specPath, '-Trigger', 'probe') }
        finally { $env:LIVE_RUN_FAKE_MODULE = $savedModule }
        foreach ($problem in @(Get-RefusalProblems -Lines $result.Lines -Code $result.Code -Reason 'live-run-off')) { $p.Add("child: $problem") }
        foreach ($problem in @(Get-StartNothingProblems -Fixture $child -Run $null)) { $p.Add("child: $problem") }
        $p.ToArray()
    }

    # The start of a probe with no seam of the tools: the real runner of the probe (New-LiveRunProbeRunner on the tree of the run) runs the fake `node` tools that the commit holds, and the result is the field `result` of the last one.
    Add-IdleCase 'probe-start-builds-the-real-runner' {
        $p = New-Object System.Collections.Generic.List[string]
        if ($null -eq (Get-Command node -CommandType Application -ErrorAction SilentlyContinue)) { return @('node is not installed: the real runner cannot be tried') }
        foreach ($case in @(@{ Name = 'pass'; Code = 0; Result = 'pass'; Evidence = 'pass: ' }, @{ Name = 'drift'; Code = 1; Result = 'fail drift'; Evidence = 'drift: l3-red browse.html' })) {
            $fixture = New-StartFixture -Temp $temp -Name "probe-start-real-$($case.Name)" -ProbeAssessResult $case.Name
            $run = Invoke-StartRun -Fixture $fixture -Seams (New-StartSeams -Fixture $fixture) -Trigger 'probe' -Scope ''
            $evidence = $(if ($null -ne $run.Report -and @($run.Report.items).Count -eq 1) { [string]$run.Report.items[0].evidence } else { '' })
            if ($run.Code -ne $case.Code -or $run.ById['drift-probe'] -cne $case.Result -or -not $evidence.StartsWith($case.Evidence, [StringComparison]::Ordinal)) { $p.Add("$($case.Name): exit $($run.Code), result [$($run.ById['drift-probe'])], evidence [$evidence], err [$($run.Err)]") }
            # Ticket 7.11: the real runner of the summary ran the fake `summary` tool of the commit once, with the arguments of the run, and the event says `done`; the verdict above is the same as without it.
            $summaryEvents = @($run.Events | Where-Object { $_.event -ceq 'summary' })
            if ($summaryEvents.Count -ne 1 -or $summaryEvents[0].result -cne 'done' -or $summaryEvents[0].nights -ne 4) { $p.Add("$($case.Name): the summary events: $($summaryEvents.Count) [$(@($summaryEvents | ForEach-Object { "$($_.result) $($_.error)" }) -join ' | ')]") }
            $argvPath = Join-Path (Join-Path $fixture.Base 'drift-probe') 'argv.json'
            if (-not (Test-Path -LiteralPath $argvPath -PathType Leaf)) { $p.Add("$($case.Name): the summary tool did not write $argvPath") }
            else {
                # Windows PowerShell 5.1 gives the array of the JSON as one object when it is piped: the `foreach` statement walks it.
                $argv = @()
                foreach ($argument in (ConvertFrom-Json -InputObject ([System.IO.File]::ReadAllText($argvPath)))) { $argv += [string]$argument }
                $expectedArgv = 'summary --config ' + (Join-Path $fixture.Tree 'tools\drift-probe.config.json') + ' --runs ' + $fixture.ReportRoot + ' --out ' + (Join-Path $fixture.Base 'drift-probe')
                if (($argv -join ' ') -ine $expectedArgv) { $p.Add("$($case.Name): the summary arguments [$($argv -join ' ')], expected [$expectedArgv]") }
            }
            if (@($run.Lines | Where-Object { $_ -clike 'SUMMARY done *' }).Count -ne 1) { $p.Add("$($case.Name): no line SUMMARY done") }
        }
        $p.ToArray()
    }

    # The arguments that the item gives to the assessment are the ones that the real tool takes: the real `drift-probe-assess.mjs` on an empty dump says `drift` with the five missing screens, not `bad-arguments`
    # (a fast check of the contract; the real L3 run is -ProbeAssessCases). Negative: one more option makes the real tool refuse, and the item is `fail error`.
    Add-IdleCase 'probe-assess-arguments-reach-the-real-tool' {
        $p = New-Object System.Collections.Generic.List[string]
        if ($null -eq (Get-Command node -CommandType Application -ErrorAction SilentlyContinue)) { return @('node is not installed: the real tool cannot be tried') }
        $repo = Split-Path -Parent $PSScriptRoot
        $empty = Join-Path $temp 'p-contract-dump'
        [void](New-Item -ItemType Directory -Path $empty -Force)
        foreach ($case in @(@{ Name = 'plain'; Extra = @(); Code = 1; Result = 'fail drift'; Evidence = 'drift: missing browse.html' }, @{ Name = 'bogus'; Extra = @('--bogus', 'x'); Code = 1; Result = 'fail error'; Evidence = 'error: assess bad-arguments' })) {
            $script:ContractExtra = @($case.Extra)
            $script:ContractRepo = $repo
            $answers = New-ProbeAnswers -Dump $empty
            $answers['assess'] = {
                param($Arguments)
                $node = (Get-Command node -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
                return (Invoke-LiveRunProcess -Path $node -Arguments (@((Join-Path $script:ProbeToolsDir 'drift-probe-assess.mjs')) + @($Arguments) + @($script:ContractExtra)) -WorkingDirectory $script:ContractRepo -TimeoutMinutes 2)
            }
            $r = Invoke-FakePipeline -Temp $temp -Name "probe-contract-$($case.Name)" -Items @() -Trigger 'probe' -Scope '' -ProbeRunner (New-FakeProbeRunner -Answers $answers) -Root $repo
            foreach ($problem in @(Get-ProbeItemProblems -Run $r -Code $case.Code -Verdict 'red' -Result 'fail' -Reason $(if ($case.Name -ceq 'plain') { 'drift' } else { 'error' }) -Evidence $case.Evidence)) { $p.Add("$($case.Name): $problem") }
        }
        $p.ToArray()
    }

    # The start of a probe: the item runs on the built tree, and `allowLocked` comes from tools/drift-probe.config.json of the commit.
    Add-IdleCase 'probe-start-reads-allow-locked-from-the-commit' {
        $p = New-Object System.Collections.Generic.List[string]
        $locked = @{ decisions = @(@{ NotificationState = 1 }) }
        $on = New-StartFixture -Temp $temp -Name 'probe-start-on' -ProbeConfigJson '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": true }'
        $seams = New-StartSeams -Fixture $on -Extra $locked
        $seams['ProbeRunner'] = New-FakeProbeRunner -Answers (New-ProbeAnswers)
        $run = Invoke-StartRun -Fixture $on -Seams $seams -Trigger 'probe' -Scope ''
        if ($run.Code -ne 0 -or $null -eq $run.Report -or @($run.Report.items).Count -ne 1 -or $run.Report.items[0].id -cne 'drift-probe' -or $run.Report.items[0].result -cne 'pass' -or $run.Report.trigger -cne 'probe') { $p.Add("allowLocked true: exit $($run.Code), items $(@($run.Report.items).Count) [$($run.Err)]") }
        $event = @(Get-StartEvents $run 'idleVerdict' | Where-Object { $_.phase -ceq 'before-first-item' })
        if ($event.Count -ne 1 -or $event[0].allowLocked -ne $true) { $p.Add('the decision of the start did not use allowLocked') }
        if (@($run.Build).Count -ne 4 -or $script:FakeProbeCalls.Count -ne 3) { $p.Add("build steps $(@($run.Build).Count), probe calls $($script:FakeProbeCalls.Count)") }
        # The decision after the build of the tree (the one that every real start takes) has the switch too: a locked screen after the build lets the probe run, and the same facts with allowLocked false stop it.
        $afterBuild = @{ afterBuild = @{ NotificationState = 1 } }
        $afterOn = New-StartFixture -Temp $temp -Name 'probe-start-after-build-on' -ProbeConfigJson '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": true }'
        $afterOnSeams = New-StartSeams -Fixture $afterOn -Extra $afterBuild
        $afterOnSeams['ProbeRunner'] = New-FakeProbeRunner -Answers (New-ProbeAnswers)
        $afterRun = Invoke-StartRun -Fixture $afterOn -Seams $afterOnSeams -Trigger 'probe' -Scope ''
        $afterEvent = @(Get-StartEvents $afterRun 'idleVerdict' | Where-Object { $_.phase -ceq 'between-items' })
        if ($afterRun.Code -ne 0 -or $afterRun.ById['drift-probe'] -cne 'pass' -or $script:FakeProbeCalls.Count -ne 3 -or $afterEvent.Count -ne 1 -or $afterEvent[0].allowLocked -ne $true -or @($afterEvent[0].reasons) -cnotcontains 'notification:locked') { $p.Add("allowLocked after the build: exit $($afterRun.Code), result [$($afterRun.ById['drift-probe'])], probe calls $($script:FakeProbeCalls.Count), events $($afterEvent.Count)") }
        $afterOff = New-StartFixture -Temp $temp -Name 'probe-start-after-build-off' -ProbeConfigJson '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": false }'
        $afterOffSeams = New-StartSeams -Fixture $afterOff -Extra $afterBuild
        $afterOffSeams['ProbeRunner'] = New-FakeProbeRunner -Answers (New-ProbeAnswers)
        $afterStop = Invoke-StartRun -Fixture $afterOff -Seams $afterOffSeams -Trigger 'probe' -Scope ''
        if ($afterStop.Code -ne 2 -or $afterStop.ById['drift-probe'] -cne 'could-not-run locked' -or $script:FakeProbeCalls.Count -ne 0) { $p.Add("allowLocked false after the build: exit $($afterStop.Code), result [$($afterStop.ById['drift-probe'])], probe calls $($script:FakeProbeCalls.Count)") }
        # Negative: a repository with allowLocked false, and one with no such file, stop on the locked screen.
        foreach ($name in @('false', 'none')) {
            $json = $(if ($name -ceq 'false') { '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": false }' } else { '' })
            $off = New-StartFixture -Temp $temp -Name "probe-start-$name" -ProbeConfigJson $json
            $offSeams = New-StartSeams -Fixture $off -Extra $locked
            $offSeams['ProbeRunner'] = New-FakeProbeRunner -Answers (New-ProbeAnswers)
            $stopped = Invoke-StartRun -Fixture $off -Seams $offSeams -Trigger 'probe' -Scope ''
            if ($stopped.Code -ne 2 -or $stopped.ById['drift-probe'] -cne 'could-not-run locked' -or $script:FakeProbeCalls.Count -ne 0) { $p.Add("allowLocked $name`: exit $($stopped.Code), result [$($stopped.ById['drift-probe'])], probe calls $($script:FakeProbeCalls.Count)") }
        }
        $p.ToArray()
    }
}

# --- The measurement of the screens (ticket 7.9, AD-21, AD-22, AD-23 "Pomiar ekranow", R11, R4): cases of tools/live-run/measure.ps1 and of the item `measure` in the pipeline and in the start. The one tool of the
# item, `capture --measure`, is a fake seam, except in R4-M12 (real `node` on a fake tool in a temp commit: the argument and the lock owner). No case starts Edge, the app or a real run; every folder is a temp one,
# so no `measure.done` of the real report folder is ever read or written. ---

function New-MeasureBlock {
    # Test only: the block `measure` of a healthy capture (two devices, one active, the session of the measurement is the active one); -Override replaces fields.
    param([hashtable]$Override = @{})
    $block = [ordered]@{ devicesPath = '/accountaccess'; devicesKnown = $true; devices = 2; activeDevices = 1; currentRows = 1; occupiesScreen = 'yes'; billboardVideo = $true; domOk = $true }
    foreach ($key in $Override.Keys) { $block[$key] = $Override[$key] }
    return $block
}

function New-MeasureCaptureAnswer {
    # Test only: the answer of `capture --measure` as a process: a result with a reason and a detail, the block `measure` (unless -NoBlock) and the dump (unless -NoDump).
    param([string]$Result = 'captured', $Reason = $null, $Detail = $null, $Block = $null, [switch]$NoBlock, [switch]$NoDump, [int]$ExitCode = 0)
    $json = [ordered]@{ result = $Result; reason = $Reason; detail = $Detail; browseCaptured = $true; dumpDir = $(if ($NoDump) { $null } else { Get-ProbeDumpDir }); screens = @(); counts = [ordered]@{ planned = 6; captured = 5 }; dropped = @() }
    if (-not $NoBlock) { $json['measure'] = $(if ($null -ne $Block) { $Block } else { New-MeasureBlock }) }
    return (New-FakeProbeProcess -Json $json -ExitCode $ExitCode)
}

function Invoke-MeasureRun {
    # Test only: Invoke-FakePipeline with -Trigger measure and the fake seam of the one tool. -MarkerText puts a `measure.done` with that text in the report folder before the run. Returns Run, Calls (`<tool> <arguments>`),
    # ReportRoot, MarkerPath, MarkerExists and MarkerBytes ($null when there is no marker).
    param([string]$Temp, [string]$Name, $Capture = $null, $Spec = @{}, [switch]$AllowLocked, $MarkerText = $null, [scriptblock]$Runner = $null)
    $reportRoot = Join-Path $Temp "reports-$Name"
    $markerPath = Join-Path $reportRoot 'measure.done'
    if ($null -ne $MarkerText) {
        [void](New-Item -ItemType Directory -Path $reportRoot -Force)
        [System.IO.File]::WriteAllText($markerPath, [string]$MarkerText)
    }
    $seam = $(if ($null -ne $Runner) { $Runner } else { New-FakeProbeRunner -Answers @{ capture = $(if ($null -ne $Capture) { $Capture } else { New-MeasureCaptureAnswer }) } })
    $run = Invoke-FakePipeline -Temp $Temp -Name $Name -Items @() -Spec $Spec -Trigger 'measure' -Scope '' -ProbeRunner $seam -AllowLocked:$AllowLocked
    $exists = (Test-Path -LiteralPath $markerPath -PathType Leaf)
    return [pscustomobject]@{ Run = $run; Calls = @($script:FakeProbeCalls | ForEach-Object { [string]$_ }); ReportRoot = $reportRoot; MarkerPath = $markerPath; MarkerExists = $exists; MarkerBytes = $(if ($exists) { [System.IO.File]::ReadAllBytes($markerPath) } else { $null }) }
}

function Get-MeasureItemProblems {
    # Test only: the problems of a measurement run: the exit code, the last line, and the report (`trigger` measure, no scope, ONE item `measure` with `mapStatus` measure, the result, the reason and the start of the evidence).
    param($Run, [int]$Code, [string]$Verdict, [string]$Result, [string]$Reason = '', [string]$Evidence = '')
    $p = New-Object System.Collections.Generic.List[string]
    if ($Run.Code -ne $Code) { $p.Add("exit $($Run.Code), expected $Code") }
    $expectedLast = "LIVE-RUN $Verdict $($Run.RunDir)\report.json"
    if ($Run.Lines.Count -eq 0 -or $Run.Lines[-1] -cne $expectedLast) { $p.Add("last line [$(if ($Run.Lines.Count -gt 0) { $Run.Lines[-1] })], expected [$expectedLast]") }
    if ($null -eq $Run.Report) { $p.Add("no report [$($Run.Err)]"); return $p.ToArray() }
    if ($Run.Report.trigger -cne 'measure' -or $null -ne $Run.Report.scope) { $p.Add("trigger [$($Run.Report.trigger)] scope [$($Run.Report.scope)]") }
    $items = @($Run.Report.items)
    if ($items.Count -ne 1) { $p.Add("$($items.Count) items, expected 1"); return $p.ToArray() }
    $item = $items[0]
    if ($item.id -cne 'measure' -or $item.mapStatus -cne 'measure') { $p.Add("id [$($item.id)] mapStatus [$($item.mapStatus)]") }
    if ($item.result -cne $Result -or [string]$item.reason -cne $Reason) { $p.Add("result [$($item.result) $($item.reason)], expected [$Result $Reason]") }
    if (-not ([string]$item.evidence).StartsWith($Evidence, [StringComparison]::Ordinal)) { $p.Add("evidence [$($item.evidence)] does not start with [$Evidence]") }
    if (([string]$item.evidence).Length -gt 500) { $p.Add("evidence has $(([string]$item.evidence).Length) characters") }
    return $p.ToArray()
}

function Get-MeasureMarkerProblems {
    # Test only: the problems of the marker after a run: it is there (or not), with the run id of the report, a date and the result of the item; one line, no BOM.
    param($Result, [bool]$Expected, [string]$ItemResult = 'pass')
    $p = New-Object System.Collections.Generic.List[string]
    if (-not $Expected) { if ($Result.MarkerExists) { $p.Add('measure.done was written') }; return $p.ToArray() }
    if (-not $Result.MarkerExists) { $p.Add('measure.done was not written'); return $p.ToArray() }
    $bytes = $Result.MarkerBytes
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) { $p.Add('measure.done has a BOM') }
    $text = [System.Text.Encoding]::UTF8.GetString($bytes)
    if (@($text.TrimEnd("`n") -split "`n").Count -ne 1) { $p.Add("measure.done has more than one line [$text]") }
    try { $marker = $text | ConvertFrom-Json } catch { $p.Add("measure.done is not JSON [$text]"); return $p.ToArray() }
    if ($null -eq $Result.Run.Report -or [string]$marker.runId -cne [string]$Result.Run.Report.runId) { $p.Add("measure.done runId [$($marker.runId)] is not the run id of the report") }
    # The raw text: PowerShell 7 turns a date string of ConvertFrom-Json into a DateTime.
    $dateHit = [regex]::Match($text, '"date"\s*:\s*"([^"]*)"')
    if (-not $dateHit.Success -or $dateHit.Groups[1].Value -cnotmatch '^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z\z') { $p.Add("measure.done date [$($dateHit.Groups[1].Value)]") }
    if ([string]$marker.result -cne $ItemResult) { $p.Add("measure.done result [$($marker.result)], expected [$ItemResult]") }
    $line = @($Result.Run.Lines | Where-Object { $_ -clike 'MEASURE marker *' })
    if ($line.Count -ne 1 -or -not $line[0].EndsWith(" run $($Result.Run.Report.runId)", [StringComparison]::Ordinal) -or [array]::IndexOf(@($Result.Run.Lines), $line[0]) -ge ($Result.Run.Lines.Count - 1)) { $p.Add("MEASURE marker lines [$($line -join ' | ')]") }
    return $p.ToArray()
}

function Invoke-MeasureCases {
    # The cases of the measurement of the screens in the pipeline (rows R11-M1 ... R4-M10 of the matrix of ticket 7.9). Each has a negative case. No parameter: the group makes its own temp folder, so -BreakRule measure-done
    # can run it in this process (Invoke-BreakRuleCases).
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-measure-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $temp -Force)
    $dumpShown = Format-LiveRunProbePath -Path (Get-ProbeDumpDir)
    $healthy = "pass: devices 2; activeDevices 1; occupiesScreen yes; billboardVideo yes; capturedWhileLocked false; screenshotOrDomOk true; allowLockedAdvice not-measured; dump $dumpShown"
    $locked = @{ decisions = @(@{ NotificationState = 1 }) }
    $savedOwner = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
    try {
        Add-IdleCase 'measure-plan-is-one-invocation' {
            $p = New-Object System.Collections.Generic.List[string]
            $plan = New-LiveRunProbePlan -Id 'measure' -Kind 'measure'
            $one = $plan.Invocations[0]
            if ($plan.Count -ne 1 -or $plan.Run -ne 1 -or $plan.L5 -ne 0 -or $one.Key -cne 'measure' -or $one.Slot -cne 'measure' -or $one.Kind -cne 'measure' -or -not $one.Runs) { $p.Add("plan $($plan.Count)/$($plan.Run)/$($plan.L5) $($one.Key) $($one.Slot) $($one.Kind)") }
            # Negative: the plan of the probe is the same function with its own defaults, and the pairs of the trigger and the scope allow `measure` with no scope only.
            $probe = (New-LiveRunProbePlan).Invocations[0]
            if ($probe.Key -cne 'drift-probe' -or $probe.Kind -cne 'probe') { $p.Add("the plan of the probe changed: $($probe.Key) $($probe.Kind)") }
            if (-not (Test-LiveRunTriggerScope -Trigger 'measure' -Scope '') -or (Test-LiveRunTriggerScope -Trigger 'measure' -Scope 'epic-x')) { $p.Add('the trigger measure takes a scope or refuses none') }
            $row = Get-LiveRunProbeItemResult -Outcome $null -Stopped $null -Id 'measure' -MapStatus 'measure'
            $probeRow = Get-LiveRunProbeItemResult -Outcome $null -Stopped $null
            if ($row.Id -cne 'measure' -or $row.MapStatus -cne 'measure' -or $probeRow.Id -cne 'drift-probe' -or $probeRow.MapStatus -cne 'probe') { $p.Add('the rows of the item have the wrong id or mapStatus') }
            $p.ToArray()
        }

        Add-IdleCase 'measure-block-needs-numbers-and-words' {
            $p = New-Object System.Collections.Generic.List[string]
            $valid = { param($Block) Test-LiveRunMeasureBlock -Json ([pscustomobject]@{ measure = ([pscustomobject]$Block) }) }
            if (-not (& $valid (New-MeasureBlock))) { $p.Add('a healthy block is not valid') }
            foreach ($bad in @(@{ devices = '2' }, @{ devices = -1 }, @{ devices = 2.5 }, @{ activeDevices = $null }, @{ occupiesScreen = 'maybe' }, @{ occupiesScreen = 'Yes' }, @{ occupiesScreen = $true }, @{ devicesKnown = 'true' }, @{ domOk = 1 }, @{ billboardVideo = 'yes' })) {
                $block = New-MeasureBlock -Override $bad
                if (& $valid $block) { $p.Add("the block with $(@($bad.Keys)[0]) = [$(@($bad.Values)[0])] is valid") }
            }
            $missing = New-MeasureBlock
            $missing.Remove('currentRows')
            if (& $valid $missing) { $p.Add('a block with no currentRows is valid') }
            if ((Test-LiveRunMeasureBlock -Json ([pscustomobject]@{ measure = 'text' })) -or (Test-LiveRunMeasureBlock -Json ([pscustomobject]@{ other = 1 })) -or (Test-LiveRunMeasureBlock -Json $null)) { $p.Add('a value that is not a block is valid') }
            $p.ToArray()
        }

        # R11-M1: a healthy measurement is `pass`, with the numbers and no name; one call (`capture --measure`); the marker is written. Negative: a block with a text field and a number in a string is `fail error` and shows no name.
        Add-IdleCase 'measure-healthy-run-is-pass-and-writes-the-marker' {
            $p = New-Object System.Collections.Generic.List[string]
            $r = Invoke-MeasureRun -Temp $temp -Name 'm1'
            foreach ($problem in @(Get-MeasureItemProblems -Run $r.Run -Code 0 -Verdict 'green' -Result 'pass' -Evidence $healthy)) { $p.Add($problem) }
            if (([string]$r.Run.Report.items[0].evidence) -cne $healthy) { $p.Add("evidence [$($r.Run.Report.items[0].evidence)]") }
            if ($r.Calls.Count -ne 1 -or $r.Calls[0] -cne 'capture --measure') { $p.Add("calls [$($r.Calls -join ' | ')]") }
            foreach ($problem in @(Get-MeasureMarkerProblems -Result $r -Expected $true)) { $p.Add($problem) }
            if (($r.Run.LockLog -join ',') -cne 'acquire,release' -or $r.Run.LockExists) { $p.Add("lock log [$($r.Run.LockLog -join ',')]") }
            $invocation = @(Get-FakeEvents $r.Run 'invocation')
            if ($invocation.Count -ne 1 -or $invocation[0].key -cne 'measure' -or $invocation[0].kind -cne 'measure' -or @($invocation[0].calls).Count -ne 1) { $p.Add("invocation events $($invocation.Count)") }
            $plan = @(Get-FakeEvents $r.Run 'plan')
            if ($plan.Count -ne 1 -or $plan[0].invocations -ne 1) { $p.Add('the plan event does not have one invocation') }
            # Negative: a block with the name of a device and a count that is a text is not a pass, and the name is not in the report.
            $dirty = New-MeasureBlock -Override @{ name = 'Jan TV'; devices = '2' }
            $r2 = Invoke-MeasureRun -Temp $temp -Name 'm1-dirty' -Capture (New-MeasureCaptureAnswer -Block $dirty)
            foreach ($problem in @(Get-MeasureItemProblems -Run $r2.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: the measure block is not valid')) { $p.Add("dirty block: $problem") }
            $reportText = [System.IO.File]::ReadAllText((Join-Path $r2.Run.RunDir 'report.json'))
            if ($reportText.Contains('Jan TV')) { $p.Add('the report holds the name of a device') }
            foreach ($problem in @(Get-MeasureMarkerProblems -Result $r2 -Expected $true -ItemResult 'fail')) { $p.Add("dirty block: $problem") }
            # A `captured` with no block at all, and one with no dump, are errors too.
            $none = Invoke-MeasureRun -Temp $temp -Name 'm1-noblock' -Capture (New-MeasureCaptureAnswer -NoBlock)
            foreach ($problem in @(Get-MeasureItemProblems -Run $none.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: the measure block is not valid')) { $p.Add("no block: $problem") }
            $noDump = Invoke-MeasureRun -Temp $temp -Name 'm1-nodump' -Capture (New-MeasureCaptureAnswer -NoDump)
            foreach ($problem in @(Get-MeasureItemProblems -Run $noDump.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: capture said captured with no dump folder')) { $p.Add("no dump: $problem") }
            $p.ToArray()
        }

        # R11-M2: a devices page that nobody knows is `fail error` with the words of the matrix and `occupiesScreen unknown`; the marker is written.
        Add-IdleCase 'measure-unknown-devices-page-is-fail-error' {
            $p = New-Object System.Collections.Generic.List[string]
            $block = New-MeasureBlock -Override @{ devicesKnown = $false; devices = 0; activeDevices = 0; currentRows = 0; occupiesScreen = 'unknown' }
            $answer = New-MeasureCaptureAnswer -Result 'error' -Reason 'devices-page-unknown' -Detail 'the devices page is unknown (no device row); the page is saved as unexpected-devices.html' -Block $block -ExitCode 1
            $r = Invoke-MeasureRun -Temp $temp -Name 'm2' -Capture $answer
            $expected = 'error: devices page unknown (strona urz' + [char]0x0105 + 'dze' + [char]0x0144 + ' nieznana); devices 0; activeDevices 0; occupiesScreen unknown; '
            foreach ($problem in @(Get-MeasureItemProblems -Run $r.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence $expected)) { $p.Add($problem) }
            foreach ($problem in @(Get-MeasureMarkerProblems -Result $r -Expected $true -ItemResult 'fail')) { $p.Add($problem) }
            # Negative: the same reason with no valid block is the plain error of the capture, not the words of the matrix.
            $plain = Invoke-MeasureRun -Temp $temp -Name 'm2-plain' -Capture (New-MeasureCaptureAnswer -Result 'error' -Reason 'devices-page-unknown' -Detail 'the devices page is unknown' -NoBlock -ExitCode 1)
            foreach ($problem in @(Get-MeasureItemProblems -Run $plain.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: capture devices-page-unknown: the devices page is unknown')) { $p.Add("no block: $problem") }
            $p.ToArray()
        }

        # R11-M3: a limit is `could-not-run limit` and writes no marker. Negative: M1 writes it.
        Add-IdleCase 'measure-limit-is-could-not-run-and-writes-no-marker' {
            $p = New-Object System.Collections.Generic.List[string]
            foreach ($reason in @('limit', 'no-session', 'no-profile', 'busy', 'lock', 'user-returned', 'not-under-runner')) {
                $answer = New-MeasureCaptureAnswer -Result 'could-not-run' -Reason $reason -Detail 'the reason of the capture' -NoBlock -NoDump -ExitCode 2
                $r = Invoke-MeasureRun -Temp $temp -Name "m3-$reason" -Capture $answer
                foreach ($problem in @(Get-MeasureItemProblems -Run $r.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason $reason -Evidence "could-not-run: capture ${reason}: the reason of the capture; capturedWhileLocked false")) { $p.Add("[$reason] $problem") }
                foreach ($problem in @(Get-MeasureMarkerProblems -Result $r -Expected $false)) { $p.Add("[$reason] $problem") }
            }
            $p.ToArray()
        }

        # R11-M4: an error of the tool is `fail error` and writes the marker (the result is not `could-not-run`); a page after the end of the session is `could-not-run no-session` with no marker.
        Add-IdleCase 'measure-tool-error-is-fail-error-and-writes-the-marker' {
            $p = New-Object System.Collections.Generic.List[string]
            $left = New-MeasureCaptureAnswer -Result 'error' -Reason 'left-allowed-paths' -Detail 'the page left its allowed paths: /watch/<id>' -NoBlock -ExitCode 1
            $r = Invoke-MeasureRun -Temp $temp -Name 'm4-left' -Capture $left
            foreach ($problem in @(Get-MeasureItemProblems -Run $r.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: capture left-allowed-paths: the page left its allowed paths: /watch/<id>; capturedWhileLocked false')) { $p.Add($problem) }
            foreach ($problem in @(Get-MeasureMarkerProblems -Result $r -Expected $true -ItemResult 'fail')) { $p.Add($problem) }
            $lines = New-FakeProbeProcess -Lines @('Unhandled exception', 'at node:internal') -ExitCode 1
            $noJson = Invoke-MeasureRun -Temp $temp -Name 'm4-nojson' -Capture $lines
            foreach ($problem in @(Get-MeasureItemProblems -Run $noJson.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: capture gave no JSON result')) { $p.Add("no JSON: $problem") }
            foreach ($problem in @(Get-MeasureMarkerProblems -Result $noJson -Expected $true -ItemResult 'fail')) { $p.Add("no JSON: $problem") }
            # Negative: the login page after the end of the session is a missing session, and no marker.
            $login = New-MeasureCaptureAnswer -Result 'error' -Reason 'left-allowed-paths' -Detail 'the page left its allowed paths: /login' -NoBlock -ExitCode 1
            $out = Invoke-MeasureRun -Temp $temp -Name 'm4-login' -Capture $login
            foreach ($problem in @(Get-MeasureItemProblems -Run $out.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'no-session' -Evidence 'could-not-run: the profile has no session: the page went to /login')) { $p.Add("login: $problem") }
            foreach ($problem in @(Get-MeasureMarkerProblems -Result $out -Expected $false)) { $p.Add("login: $problem") }
            $p.ToArray()
        }

        # R4-M5 (the case of -BreakRule measure-done): a second run finds the marker and ends `could-not-run busy` before the idle check: no call, no decision, no lock; the marker is not changed.
        Add-IdleCase 'measure-second-run-is-busy-and-keeps-the-marker' {
            $p = New-Object System.Collections.Generic.List[string]
            $text = '{"runId":"20261201T020000Z-abc123","date":"2026-12-01T02:00:00.000Z","result":"pass"}' + "`n"
            $before = [System.Text.Encoding]::UTF8.GetBytes($text)
            $r = Invoke-MeasureRun -Temp $temp -Name 'm5' -MarkerText $text
            $evidence = 'could-not-run: the measurement ran already (run 20261201T020000Z-abc123, 2026-12-01T02:00:00.000Z); a repeat is the user''s decision: delete '
            foreach ($problem in @(Get-MeasureItemProblems -Run $r.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'busy' -Evidence $evidence)) { $p.Add($problem) }
            if ($null -ne $r.Run.Report -and -not ([string]$r.Run.Report.items[0].evidence).EndsWith('measure.done', [StringComparison]::Ordinal)) { $p.Add('the evidence does not name the file to delete') }
            if ($r.Calls.Count -ne 0) { $p.Add("the seam was called: $($r.Calls -join ' | ')") }
            if (@(Get-FakeEvents $r.Run 'idleVerdict').Count -ne 0 -or $r.Run.LockLog.Count -ne 0 -or $r.Run.LockExists -or @(Get-FakeEvents $r.Run 'lock').Count -ne 0 -or @(Get-FakeEvents $r.Run 'invocation').Count -ne 0) { $p.Add('an idle decision, a lock or an invocation was made') }
            $done = @($r.Run.Lines | Where-Object { $_ -clike 'MEASURE done-already *' })
            $line = 'MEASURE done-already run 20261201T020000Z-abc123 2026-12-01T02:00:00.000Z: a repeat is the user''s decision (delete the marker)'
            if ($done.Count -ne 1 -or $done[0] -cne $line -or [array]::IndexOf(@($r.Run.Lines), $done[0]) -ge ($r.Run.Lines.Count - 1)) { $p.Add("MEASURE lines [$($done -join ' | ')]") }
            if (@(Get-FakeEvents $r.Run 'measureDone').Count -ne 1) { $p.Add('no measureDone event') }
            if (-not $r.MarkerExists -or [System.Convert]::ToBase64String($r.MarkerBytes) -cne [System.Convert]::ToBase64String($before)) { $p.Add('the marker is gone or changed') }
            if (@($r.Run.Lines | Where-Object { $_ -clike 'MEASURE marker *' }).Count -ne 0) { $p.Add('a marker was written again') }
            # Negative: the same run with no marker calls the tool and passes.
            $fresh = Invoke-MeasureRun -Temp $temp -Name 'm5-fresh'
            if ($fresh.Run.Code -ne 0 -or $fresh.Calls.Count -ne 1) { $p.Add("no marker: exit $($fresh.Run.Code), calls $($fresh.Calls.Count)") }
            $p.ToArray()
        }

        # R4-M6: a marker that cannot be read is `busy` too, and says so; nothing from the file reaches the evidence.
        Add-IdleCase 'measure-unreadable-marker-is-busy' {
            $p = New-Object System.Collections.Generic.List[string]
            $number = 0
            foreach ($text in @('not json at all', '{"runId":"Jan TV!","date":"x y"}', '[1,2]', '{"runId":5,"date":"2026-12-01T02:00:00Z"}', '')) {
                $number++
                $r = Invoke-MeasureRun -Temp $temp -Name "m6-$number" -MarkerText $text
                foreach ($problem in @(Get-MeasureItemProblems -Run $r.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'busy' -Evidence 'could-not-run: the measurement ran already (run unreadable); a repeat is the user''s decision: delete ')) { $p.Add("[$text] $problem") }
                if ($r.Calls.Count -ne 0 -or -not $r.MarkerExists) { $p.Add("[$text] the seam was called or the file is gone") }
                if ($null -ne $r.Run.Report -and ([string]$r.Run.Report.items[0].evidence).Contains('Jan TV')) { $p.Add("[$text] the text of the file reached the evidence") }
            }
            $none = Get-LiveRunMeasureMarker -ReportRoot (Join-Path $temp 'no-such-folder')
            if ($none.Exists) { $p.Add('a missing folder has a marker') }
            $p.ToArray()
        }

        Add-IdleCase 'measure-marker-is-never-overwritten' {
            $p = New-Object System.Collections.Generic.List[string]
            $folder = Join-Path $temp 'marker-write'
            [void](New-Item -ItemType Directory -Path $folder -Force)
            $first = Write-LiveRunMeasureMarker -ReportRoot $folder -RunId 'run-a' -Date '2026-12-23T02:00:00Z' -Result 'pass'
            $second = Write-LiveRunMeasureMarker -ReportRoot $folder -RunId 'run-b' -Date '2026-12-24T02:00:00Z' -Result 'fail'
            $text = [System.IO.File]::ReadAllText((Join-Path $folder 'measure.done'))
            if (-not $first.Written -or $second.Written -or $second.Error.Length -eq 0) { $p.Add("written $($first.Written)/$($second.Written)") }
            if (-not $text.Contains('run-a') -or $text.Contains('run-b')) { $p.Add("the first marker was overwritten [$text]") }
            $read = Get-LiveRunMeasureMarker -ReportRoot $folder
            if (-not $read.Exists -or -not $read.Readable -or $read.RunId -cne 'run-a' -or $read.Date -cne '2026-12-23T02:00:00Z') { $p.Add('the marker is not read back') }
            # Negative: a folder that does not exist is a failed write with a text, never an exception.
            $lost = Write-LiveRunMeasureMarker -ReportRoot (Join-Path $temp 'no-such-folder') -RunId 'x' -Date 'y' -Result 'pass'
            if ($lost.Written -or $lost.Error.Length -eq 0) { $p.Add('a write to a missing folder did not fail with a text') }
            $p.ToArray()
        }

        # R4-M7: a locked session stops the measurement unless the call has -AllowLocked; with it the item runs and says so; a second signal still stops it.
        Add-IdleCase 'measure-locked-session-needs-the-switch' {
            $p = New-Object System.Collections.Generic.List[string]
            $stopped = Invoke-MeasureRun -Temp $temp -Name 'm7-off' -Spec $locked
            foreach ($problem in @(Get-MeasureItemProblems -Run $stopped.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'locked' -Evidence 'could-not-run: measure: not run, the run stopped (locked)')) { $p.Add("no switch: $problem") }
            if ($stopped.Calls.Count -ne 0 -or $stopped.Run.LockLog.Count -ne 0) { $p.Add('no switch: the seam was called or the lock was taken') }
            foreach ($problem in @(Get-MeasureMarkerProblems -Result $stopped -Expected $false)) { $p.Add("no switch: $problem") }
            $ran = Invoke-MeasureRun -Temp $temp -Name 'm7-on' -Spec $locked -AllowLocked
            $advice = "pass: devices 2; activeDevices 1; occupiesScreen yes; billboardVideo yes; capturedWhileLocked true; screenshotOrDomOk true; allowLockedAdvice set-true; dump $dumpShown"
            foreach ($problem in @(Get-MeasureItemProblems -Run $ran.Run -Code 0 -Verdict 'green' -Result 'pass' -Evidence $advice)) { $p.Add("switch: $problem") }
            $decision = @(Get-FakeEvents $ran.Run 'idleVerdict' | Where-Object { $_.phase -ceq 'before-first-item' })
            if ($decision.Count -ne 1 -or $decision[0].allowLocked -ne $true -or @($decision[0].reasons) -cnotcontains 'notification:locked') { $p.Add('switch: the idleVerdict event does not say allowLocked') }
            foreach ($problem in @(Get-MeasureMarkerProblems -Result $ran -Expected $true)) { $p.Add("switch: $problem") }
            # The DOM was not read on a locked screen: keep-false.
            $noDom = Invoke-MeasureRun -Temp $temp -Name 'm7-nodom' -Spec $locked -AllowLocked -Capture (New-MeasureCaptureAnswer -Block (New-MeasureBlock -Override @{ domOk = $false }))
            foreach ($problem in @(Get-MeasureItemProblems -Run $noDom.Run -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: devices 2; activeDevices 1; occupiesScreen yes; billboardVideo yes; capturedWhileLocked true; screenshotOrDomOk false; allowLockedAdvice keep-false; dump ')) { $p.Add("no DOM: $problem") }
            # A second signal beside the lock stays busy, with the switch.
            $both = Invoke-MeasureRun -Temp $temp -Name 'm7-both' -Spec @{ decisions = @(@{ NotificationState = 1; DisplayRequired = $true }) } -AllowLocked
            foreach ($problem in @(Get-MeasureItemProblems -Run $both.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'busy' -Evidence 'could-not-run: ')) { $p.Add("second signal: $problem") }
            if ($both.Calls.Count -ne 0 -or $both.MarkerExists) { $p.Add('second signal: the seam was called or a marker was written') }
            # Negative: the switch with an unlocked screen (state 5) measures `capturedWhileLocked false` and `not-measured`.
            $open = Invoke-MeasureRun -Temp $temp -Name 'm7-open' -Spec @{ decisions = @(@{ NotificationState = 5 }) } -AllowLocked
            foreach ($problem in @(Get-MeasureItemProblems -Run $open.Run -Code 0 -Verdict 'green' -Result 'pass' -Evidence $healthy)) { $p.Add("unlocked: $problem") }
            $p.ToArray()
        }

        # R4-M10: real input during the call is `could-not-run user-returned` and no marker; injected input is not a person.
        Add-IdleCase 'measure-real-input-is-user-returned' {
            $p = New-Object System.Collections.Generic.List[string]
            $r = Invoke-MeasureRun -Temp $temp -Name 'm10' -Spec @{ input = @(, @(@{ kind = 'keyboard'; flags = 0 })) }
            foreach ($problem in @(Get-MeasureItemProblems -Run $r.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'user-returned' -Evidence 'could-not-run: measure: real input during the invocation (user-returned)')) { $p.Add($problem) }
            foreach ($problem in @(Get-MeasureMarkerProblems -Result $r -Expected $false)) { $p.Add($problem) }
            $injected = Invoke-MeasureRun -Temp $temp -Name 'm10-injected' -Spec @{ input = @(, @(@{ kind = 'keyboard'; flags = 0x10 })) }
            foreach ($problem in @(Get-MeasureItemProblems -Run $injected.Run -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: ')) { $p.Add("injected: $problem") }
            $p.ToArray()
        }

        # A call that was stopped for real input or passed its limit ends the item whatever it printed; a seam that throws is `fail error`, and the lock goes back.
        Add-IdleCase 'measure-stopped-call-and-throwing-seam' {
            $p = New-Object System.Collections.Generic.List[string]
            $good = New-MeasureCaptureAnswer
            $stoppedCall = New-FakeProbeProcess -Lines @($good.Lines) -ExitCode -1 -Stopped $true
            $r = Invoke-MeasureRun -Temp $temp -Name 'm-stopped' -Capture $stoppedCall
            foreach ($problem in @(Get-MeasureItemProblems -Run $r.Run -Code 2 -Verdict 'could-not-run' -Result 'could-not-run' -Reason 'user-returned' -Evidence 'could-not-run: the capture call was stopped for real input')) { $p.Add("stopped: $problem") }
            if ($r.MarkerExists) { $p.Add('stopped: a marker was written') }
            $late = New-FakeProbeProcess -Lines @($good.Lines) -ExitCode -1 -TimedOut $true
            $l = Invoke-MeasureRun -Temp $temp -Name 'm-late' -Capture $late
            foreach ($problem in @(Get-MeasureItemProblems -Run $l.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: the capture call passed its time limit')) { $p.Add("late: $problem") }
            $throwing = { param([string]$Tool, [string[]]$Arguments) throw 'the seam broke' }
            $t = Invoke-MeasureRun -Temp $temp -Name 'm-throws' -Runner $throwing
            foreach ($problem in @(Get-MeasureItemProblems -Run $t.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'error' -Evidence 'error: the measurement stopped with an exception: the seam broke')) { $p.Add("throws: $problem") }
            if ($t.Run.LockExists -or [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER') -cne $savedOwner) { $p.Add('throws: the lock or the variable was left') }
            # Negative: the same answer from a call that was not stopped is a pass.
            $ok = Invoke-MeasureRun -Temp $temp -Name 'm-notstopped' -Capture $good
            if ($ok.Run.Code -ne 0) { $p.Add("not stopped: exit $($ok.Run.Code)") }
            $p.ToArray()
        }

        # The pipeline of a measurement has no default seam: nothing starts a real `node` by silence.
        Add-IdleCase 'measure-pipeline-needs-the-runner' {
            $p = New-Object System.Collections.Generic.List[string]
            $r = Invoke-FakePipeline -Temp $temp -Name 'm-noseam' -Items @() -Trigger 'measure' -Scope ''
            if ($r.Code -ne 2 -or $r.Lines.Count -eq 0 -or $r.Lines[-1] -cne 'LIVE-RUN could-not-run none' -or $r.Err -cnotmatch 'needs -ProbeRunner') { $p.Add("exit $($r.Code), last [$(if ($r.Lines.Count -gt 0) { $r.Lines[-1] })], err [$($r.Err.Trim())]") }
            $p.ToArray()
        }

        # The shipped config: the seed of the devices page of the measurement, and `allowLocked` false (a person sets it after the measurement).
        Add-IdleCase 'measure-config-seed-is-in-the-repo-file' {
            $p = New-Object System.Collections.Generic.List[string]
            $text = [System.IO.File]::ReadAllText((Join-Path (Split-Path -Parent $PSScriptRoot) 'tools\drift-probe.config.json'))
            $config = $text | ConvertFrom-Json
            if ([string]$config.devicesPath -cne '/manageaccountaccess') { $p.Add("devicesPath [$($config.devicesPath)]") }
            foreach ($name in @('item', 'current', 'active')) {
                $value = $(if ($null -ne $config.devicesMarkers) { [string]$config.devicesMarkers.$name } else { '' })
                if ($value -cnotmatch '^[A-Za-z0-9_-]+\z') { $p.Add("devicesMarkers.$name [$value]") }
            }
            if ($text -cnotmatch '"allowLocked"\s*:\s*false') { $p.Add('allowLocked is not false') }
            # Negative: a config with the key missing has no seed.
            if ($null -ne ('{ "allowLocked": false }' | ConvertFrom-Json).devicesPath) { $p.Add('a config with no key has a devicesPath') }
            $p.ToArray()
        }
    }
    finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
}

function Invoke-MeasureStartCases {
    # The cases of the start of a measurement (rows R4-M8, R4-M9, R4-M11 and R4-M12 of the matrix of ticket 7.9): Invoke-LiveRunStart on a temp git repository. -Temp is the temp folder of the process cases of the self-test.
    param([string]$Temp)
    $temp = Join-Path $Temp 'measure-start'
    [void](New-Item -ItemType Directory -Path $temp -Force)
    $lockedSpec = @{ decisions = @(@{ NotificationState = 1 }) }
    $allowConfig = '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": true }'

    # R4-M8: the config of the commit gives `allowLocked` to the probe, never to the measurement; the switch of the call does.
    Add-IdleCase 'measure-start-config-does-not-give-allow-locked' {
        $p = New-Object System.Collections.Generic.List[string]
        $fixture = New-StartFixture -Temp $temp -Name 'm8-config' -ProbeConfigJson $allowConfig
        $seams = New-StartSeams -Fixture $fixture -Extra $lockedSpec
        $seams['ProbeRunner'] = New-FakeProbeRunner -Answers @{ capture = (New-MeasureCaptureAnswer) }
        $run = Invoke-StartRun -Fixture $fixture -Seams $seams -Trigger 'measure' -Scope ''
        if ($run.Code -ne 2 -or $run.ById['measure'] -cne 'could-not-run locked' -or $script:FakeProbeCalls.Count -ne 0) { $p.Add("config true, no switch: exit $($run.Code), result [$($run.ById['measure'])], calls $($script:FakeProbeCalls.Count)") }
        if ($null -eq $run.Report -or $run.Report.trigger -cne 'measure' -or @($run.Report.items).Count -ne 1) { $p.Add('config true, no switch: the report is not one item of a measurement') }
        $allowed = @(Get-StartEvents $run 'idleVerdict' | Where-Object { $_.phase -ceq 'before-first-item' })
        if ($allowed.Count -ne 1 -or $null -ne $allowed[0].allowLocked) { $p.Add('the decision of the start used allowLocked of the config') }
        # Negative: the same start with the switch runs the item.
        $fixture2 = New-StartFixture -Temp $temp -Name 'm8-switch' -ProbeConfigJson $allowConfig
        $seams2 = New-StartSeams -Fixture $fixture2 -Extra $lockedSpec
        $seams2['ProbeRunner'] = New-FakeProbeRunner -Answers @{ capture = (New-MeasureCaptureAnswer) }
        $run2 = Invoke-StartRun -Fixture $fixture2 -Seams $seams2 -Trigger 'measure' -Scope '' -AllowLocked
        $event = @(Get-StartEvents $run2 'idleVerdict' | Where-Object { $_.phase -ceq 'before-first-item' })
        if ($run2.Code -ne 0 -or $run2.ById['measure'] -cne 'pass' -or $script:FakeProbeCalls.Count -ne 1 -or $event.Count -ne 1 -or $event[0].allowLocked -ne $true) { $p.Add("switch: exit $($run2.Code), result [$($run2.ById['measure'])], calls $($script:FakeProbeCalls.Count)") }
        # A repository with no config file and a switch: the same.
        $fixture3 = New-StartFixture -Temp $temp -Name 'm8-noconfig'
        $seams3 = New-StartSeams -Fixture $fixture3 -Extra $lockedSpec
        $seams3['ProbeRunner'] = New-FakeProbeRunner -Answers @{ capture = (New-MeasureCaptureAnswer) }
        $run3 = Invoke-StartRun -Fixture $fixture3 -Seams $seams3 -Trigger 'measure' -Scope '' -AllowLocked
        if ($run3.Code -ne 0 -or $run3.ById['measure'] -cne 'pass') { $p.Add("no config, switch: exit $($run3.Code), result [$($run3.ById['measure'])]") }
        $p.ToArray()
    }

    # R4-M9: -AllowLocked with another trigger is an error of the call, before anything starts.
    Add-IdleCase 'measure-start-allow-locked-is-only-for-measure' {
        $p = New-Object System.Collections.Generic.List[string]
        foreach ($case in @(@{ Trigger = 'probe'; Scope = '' }, @{ Trigger = 'epic'; Scope = 'epic-fake' }, @{ Trigger = 'backlog'; Scope = 'backlog' })) {
            $fixture = New-StartFixture -Temp $temp -Name "m9-$($case.Trigger)"
            $seams = New-StartSeams -Fixture $fixture
            $seams['ProbeRunner'] = New-FakeProbeRunner -Answers (New-ProbeAnswers)
            $run = Invoke-StartRun -Fixture $fixture -Seams $seams -Trigger $case.Trigger -Scope $case.Scope -AllowLocked
            if ($run.Code -ne 2 -or @($run.Lines).Count -eq 0 -or [string]@($run.Lines)[-1] -cne 'LIVE-RUN could-not-run none') { $p.Add("[$($case.Trigger)] exit $($run.Code), lines [$($run.Lines -join ' | ')]") }
            if ($run.Err -cnotmatch '(?m)^live-run: -AllowLocked is only for -Trigger measure\s*$') { $p.Add("[$($case.Trigger)] message [$($run.Err.Trim())]") }
            foreach ($problem in @(Get-StartNothingProblems -Fixture $fixture -Run $run)) { $p.Add("[$($case.Trigger)] $problem") }
            if ($script:FakeProbeCalls.Count -ne 0) { $p.Add("[$($case.Trigger)] the seam was called") }
        }
        # Negative: the same start with no switch runs (the probe with a healthy night).
        $fixture = New-StartFixture -Temp $temp -Name 'm9-plain'
        $seams = New-StartSeams -Fixture $fixture
        $seams['ProbeRunner'] = New-FakeProbeRunner -Answers (New-ProbeAnswers)
        $run = Invoke-StartRun -Fixture $fixture -Seams $seams -Trigger 'probe' -Scope ''
        if ($run.Code -ne 0) { $p.Add("no switch: exit $($run.Code)") }
        $p.ToArray()
    }

    # R4-M11: a start with -Trigger measure is refused while live_run is not true: no tree, no lock, no call, no marker.
    Add-IdleCase 'measure-start-refused-while-live-run-is-off' {
        $p = New-Object System.Collections.Generic.List[string]
        $fixture = New-StartFixture -Temp $temp -Name 'm11-off' -Toml "[workflow]`nroute = 1`n" -NoGit
        $seams = New-StartSeams -Fixture $fixture
        $seams['ProbeRunner'] = New-FakeProbeRunner -Answers @{ capture = (New-MeasureCaptureAnswer) }
        $run = Invoke-StartRun -Fixture $fixture -Seams $seams -Trigger 'measure' -Scope '' -AllowLocked
        foreach ($problem in @(Get-RefusalProblems -Lines $run.Lines -Code $run.Code -Reason 'live-run-off')) { $p.Add($problem) }
        foreach ($problem in @(Get-StartNothingProblems -Fixture $fixture -Run $run)) { $p.Add($problem) }
        if ($script:FakeProbeCalls.Count -ne 0) { $p.Add('the seam was called') }
        if (Test-Path -LiteralPath (Join-Path $fixture.ReportRoot 'measure.done')) { $p.Add('a marker was written') }
        $p.ToArray()
    }

    # R4-M12: the real runner: `node <tree>\tools\drift-probe-capture.mjs --measure` with the lock owner of this script; the lock is gone after the run; the marker is written, and a second start is `busy` before the build.
    Add-IdleCase 'measure-start-builds-the-real-runner' {
        $p = New-Object System.Collections.Generic.List[string]
        if ($null -eq (Get-Command node -CommandType Application -ErrorAction SilentlyContinue)) { return @('node is not installed: the real runner cannot be tried') }
        $fixture = New-StartFixture -Temp $temp -Name 'm12-real' -MeasureCapture
        $run = Invoke-StartRun -Fixture $fixture -Seams (New-StartSeams -Fixture $fixture) -Trigger 'measure' -Scope ''
        $evidence = $(if ($null -ne $run.Report -and @($run.Report.items).Count -eq 1) { [string]$run.Report.items[0].evidence } else { '' })
        if ($run.Code -ne 0 -or $run.ById['measure'] -cne 'pass' -or -not $evidence.StartsWith('pass: devices 2; ', [StringComparison]::Ordinal)) { $p.Add("exit $($run.Code), result [$($run.ById['measure'])], evidence [$evidence], err [$($run.Err)]") }
        $invocation = @(Get-StartEvents $run 'invocation')
        $said = $(if ($invocation.Count -eq 1) { [string](@($invocation[0].lines) -join "`n") } else { '' })
        if ($invocation.Count -ne 1 -or $invocation[0].kind -cne 'measure' -or @($invocation[0].calls).Count -ne 1) { $p.Add("invocation events $($invocation.Count)") }
        if (-not $said.Contains('"args":["--measure"]')) { $p.Add("the tool did not get exactly --measure [$said]") }
        if (-not $said.Contains('"owner":"' + $PID + '"')) { $p.Add("the tool did not see the lock owner [$said]") }
        if (Test-Path -LiteralPath $fixture.LockPath) { $p.Add('the lock file is there after the run') }
        if (-not (Test-Path -LiteralPath (Join-Path $fixture.ReportRoot 'measure.done') -PathType Leaf)) { $p.Add('the marker was not written') }
        # Negative: a second start in the same report folder is `busy` before the build, and the tool is not called.
        $second = Invoke-StartRun -Fixture $fixture -Seams (New-StartSeams -Fixture $fixture) -Trigger 'measure' -Scope ''
        if ($second.Code -ne 2 -or $second.ById['measure'] -cne 'could-not-run busy' -or @(Get-StartEvents $second 'invocation').Count -ne 0 -or @($second.Build).Count -ne @($run.Build).Count) { $p.Add("second start: exit $($second.Code), result [$($second.ById['measure'])], build steps $(@($second.Build).Count)/$(@($run.Build).Count)") }
        $p.ToArray()
    }

    # R4-M8 and R4-M9 on the command line: the switch of the script reaches Invoke-LiveRunStart through its own parameter block (-TestStart). With the switch a locked screen is measured; without it the item is `locked`;
    # with another trigger the call is an error (exit 2, the message, nothing started).
    Add-IdleCase 'measure-start-child-passes-the-switch' {
        $p = New-Object System.Collections.Generic.List[string]
        if ($null -eq (Get-Command node -CommandType Application -ErrorAction SilentlyContinue)) { return @('node is not installed: the real runner cannot be tried') }
        $savedModule = $env:LIVE_RUN_FAKE_MODULE
        $env:LIVE_RUN_FAKE_MODULE = Join-Path $PSScriptRoot 'MediaStation.Checks.psm1'
        try {
            $startChild = {
                param([string]$Name, [string[]]$Arguments)
                $fixture = New-StartFixture -Temp $temp -Name $Name -MeasureCapture
                $spec = [ordered]@{ repoRoot = $fixture.Repo; tree = $fixture.Tree; reportRoot = $fixture.ReportRoot; lockPath = $fixture.LockPath; buildLog = $fixture.BuildLog; callTimeoutMinutes = 5
                    idle = [ordered]@{ lock = [ordered]@{ real = $true; path = $fixture.LockPath }; decisions = @([ordered]@{ NotificationState = 1 }) }; build = [ordered]@{ 'dotnet-publish' = [ordered]@{ exit = 0; exe = $true } } }
                $specPath = Join-Path $fixture.Base 'spec.json'
                [System.IO.File]::WriteAllText($specPath, ($spec | ConvertTo-Json -Depth 8))
                return [pscustomobject]@{ Fixture = $fixture; Child = (Invoke-LiveRunChild -Arguments (@('-TestStart', '-StartSpecPath', $specPath) + $Arguments)) }
            }
            $on = & $startChild 'm8-child-on' @('-Trigger', 'measure', '-AllowLocked')
            $onLast = $(if (@($on.Child.Lines).Count -gt 0) { [string]@($on.Child.Lines)[-1] } else { '' })
            if ($on.Child.Code -ne 0 -or -not $onLast.StartsWith('LIVE-RUN green ', [StringComparison]::Ordinal) -or -not (Test-Path -LiteralPath (Join-Path $on.Fixture.ReportRoot 'measure.done') -PathType Leaf)) { $p.Add("switch: exit $($on.Child.Code), last [$onLast]") }
            # Negative: the same call with no switch stops on the locked screen and writes no marker.
            $off = & $startChild 'm8-child-off' @('-Trigger', 'measure')
            $offLast = $(if (@($off.Child.Lines).Count -gt 0) { [string]@($off.Child.Lines)[-1] } else { '' })
            if ($off.Child.Code -ne 2 -or -not $offLast.StartsWith('LIVE-RUN could-not-run ', [StringComparison]::Ordinal) -or (Test-Path -LiteralPath (Join-Path $off.Fixture.ReportRoot 'measure.done'))) { $p.Add("no switch: exit $($off.Child.Code), last [$offLast]") }
            # The switch with another trigger is an error of the call.
            $other = & $startChild 'm9-child-probe' @('-Trigger', 'probe', '-AllowLocked')
            $otherText = @($other.Child.Lines) -join "`n"
            $otherLast = $(if (@($other.Child.Lines).Count -gt 0) { [string]@($other.Child.Lines)[-1] } else { '' })
            if ($other.Child.Code -ne 2 -or $otherLast -cne 'LIVE-RUN could-not-run none' -or $otherText -cnotmatch '(?m)^live-run: -AllowLocked is only for -Trigger measure\s*$') { $p.Add("probe with the switch: exit $($other.Child.Code), last [$otherLast]") }
        }
        finally { $env:LIVE_RUN_FAKE_MODULE = $savedModule }
        $p.ToArray()
    }
}

function Invoke-ProbeAssessCases {
    # R6-P14 (-ProbeAssessCases): the real assessment (`node tools/drift-probe-assess.mjs`, L3 in headless Edge on fixtures, AD-18 and AD-19) in the pipeline of a probe run, in this process. The `tonight` and the capture are fake: the
    # capture gives a copy of the five fixtures of the repository with `probe: true` as the dump. It needs `npm ci` and `npm run contracts` in web/ and takes minutes, so the gate does not run it. Prints `CASE PASS|FAIL <case>`
    # lines and `SELFTEST PASS|FAIL: <n> cases`; returns the exit code.
    $script:caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $script:caseCount = 0
    $script:caseFailed = 0
    $repo = Split-Path -Parent $PSScriptRoot
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-probe-assess-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $temp -Force)
    try {
        $script:ProbeToolsDir = $PSScriptRoot
        $script:ProbeAssessRepo = $repo
        $fixtures = Join-Path $repo 'web\page\drivers\netflix\fixtures'
        $files = @(([System.IO.File]::ReadAllText((Join-Path $fixtures 'screens.json')) | ConvertFrom-Json) | Where-Object { $_.probe -eq $true } | ForEach-Object { [string]$_.file })
        $realAssess = {
            param($Arguments)
            $node = (Get-Command node -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
            return (Invoke-LiveRunProcess -Path $node -Arguments (@((Join-Path $script:ProbeToolsDir 'drift-probe-assess.mjs')) + @($Arguments)) -WorkingDirectory $script:ProbeAssessRepo -TimeoutMinutes 20)
        }
        foreach ($mode in @('green', 'red')) {
            Add-IdleCase "probe-real-assessment-$mode" {
                $p = New-Object System.Collections.Generic.List[string]
                $dumpDir = Join-Path $temp "dump-$mode\raw"
                [void](New-Item -ItemType Directory -Path $dumpDir -Force)
                foreach ($file in $files) { Copy-Item -LiteralPath (Join-Path $fixtures $file) -Destination (Join-Path $dumpDir $file) }
                if ($mode -ceq 'red') {
                    $browse = Join-Path $dumpDir 'browse.html'
                    $text = [System.IO.File]::ReadAllText($browse)
                    $renamed = $text.Replace('nav-home', 'nav-home-renamed')
                    if ($renamed -ceq $text) { throw 'browse.html has no nav-home to rename' }
                    [System.IO.File]::WriteAllText($browse, $renamed, (New-Object System.Text.UTF8Encoding $false))
                }
                $answers = New-ProbeAnswers -Dump $dumpDir
                $answers['assess'] = $realAssess
                $r = Invoke-FakePipeline -Temp $temp -Name "probe-assess-$mode" -Items @() -Trigger 'probe' -Scope '' -ProbeRunner (New-FakeProbeRunner -Answers $answers) -Root $repo
                if ($mode -ceq 'green') { foreach ($problem in @(Get-ProbeItemProblems -Run $r -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: ')) { $p.Add($problem) } }
                else { foreach ($problem in @(Get-ProbeItemProblems -Run $r -Code 1 -Verdict 'red' -Result 'fail' -Reason 'drift' -Evidence 'drift')) { $p.Add($problem) } }
                if ($mode -ceq 'red' -and $null -ne $r.Report -and -not ([string]$r.Report.items[0].evidence).Contains('browse.html')) { $p.Add('the evidence of the drift does not name browse.html') }
                Write-Host ("PROBE-ASSESS {0} exit={1} evidence=[{2}]" -f $mode, $r.Code, $(if ($null -ne $r.Report) { $r.Report.items[0].evidence }))
                $p.ToArray()
            }
        }
    }
    finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
    if ($script:caseFailed -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1} cases" -f $script:caseFailed, $script:caseCount); return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $script:caseCount)
    return 0
}

# --- The summary after a probe run (ticket 7.11, DW-554, AD-21, AD-22, AD-23, R4, R6): cases of Invoke-LiveRunProbeSummary and of the call of `summary` in the pipeline and in the start. The seam of the summary is a fake one,
# except in two cases: the real tool on a temp tree (it gets MS_DRIFT_PROBE_TOAST_FILE, so no toast is shown) and the real runner with Invoke-LiveRunProcess replaced (no process starts). No case writes to
# %LOCALAPPDATA%\MediaStation or starts Edge or the app. ---

function Get-SummaryCallProblems {
    # Test only (ticket 7.11): the problems of the one call of the summary seam in a probe run -Run (the result of Invoke-FakePipeline made with -Temp and -Name -RunName): called once (the text of the problem names the run and
    # the count); at the call report.json was there and the file of the fake lock was not; the arguments are `summary --config <Temp>\tools\drift-probe.config.json --runs <report folder> --out <Temp>\drift-probe`; in run.jsonl the
    # event `end` and, when the lock was taken (-LockTaken), its `lock` event with `action` release come before the one event `summary` (which says `done`); with no lock taken there is no `lock` event; on stdout the line
    # `SUMMARY done ` comes before `RESULT `, and the last line is the only one that starts with `LIVE-RUN `.
    param([string]$Label, $Run, [string]$Temp, [string]$RunName, [bool]$LockTaken)
    $p = New-Object System.Collections.Generic.List[string]
    $calls = @($Run.SummaryCalls)
    if ($calls.Count -ne 1) { $p.Add("${Label}: the summary seam was called $($calls.Count) times, expected 1"); return $p.ToArray() }
    if (-not $calls[0].ReportExists) { $p.Add("${Label}: report.json was not there when the summary seam was called") }
    if ($calls[0].LockExists) { $p.Add("${Label}: the lock file was still there when the summary seam was called") }
    $expected = (@('summary', '--config', (Join-Path $Temp 'tools\drift-probe.config.json'), '--runs', (Join-Path $Temp "reports-$RunName"), '--out', (Join-Path $Temp 'drift-probe')) -join ' ')
    if ((@($calls[0].Arguments) -join ' ') -ine $expected) { $p.Add("${Label}: the arguments [$(@($calls[0].Arguments) -join ' ')], expected [$expected]") }
    $events = @($Run.Events)
    $summaryAt = New-Object System.Collections.Generic.List[int]
    $endAt = -1
    $releaseAt = -1
    $lockEvents = 0
    for ($i = 0; $i -lt $events.Count; $i++) {
        $kind = [string]$events[$i].event
        if ($kind -ceq 'summary') { $summaryAt.Add($i) }
        elseif ($kind -ceq 'end') { $endAt = $i }
        elseif ($kind -ceq 'lock') { $lockEvents++; if ([string]$events[$i].action -ceq 'release') { $releaseAt = $i } }
    }
    if ($summaryAt.Count -ne 1) { $p.Add("${Label}: $($summaryAt.Count) summary events in run.jsonl, expected 1"); return $p.ToArray() }
    if ($endAt -lt 0 -or $endAt -gt $summaryAt[0]) { $p.Add("${Label}: the event end is not before the event summary") }
    if ($LockTaken) {
        if ($releaseAt -lt 0) { $p.Add("${Label}: no lock event with the action release") }
        elseif ($releaseAt -gt $summaryAt[0]) { $p.Add("${Label}: the lock was released after the event summary") }
    }
    elseif ($lockEvents -ne 0) { $p.Add("${Label}: $lockEvents lock events in a run that stopped before the lock") }
    $summaryEvent = $events[$summaryAt[0]]
    if ($summaryEvent.result -cne 'done' -or $summaryEvent.alert -cne 'none' -or $summaryEvent.toast -cne 'none' -or $summaryEvent.nights -ne 7 -or -not [string]::IsNullOrEmpty([string]$summaryEvent.error)) { $p.Add("${Label}: the event summary [$($summaryEvent | ConvertTo-Json -Compress)]") }
    $lines = @($Run.Lines)
    $summaryLine = -1
    $resultLine = -1
    $liveRunLines = 0
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -clike 'SUMMARY *' -and $summaryLine -lt 0) { $summaryLine = $i }
        if ($lines[$i] -clike 'RESULT *') { $resultLine = $i }
        if ($lines[$i] -clike 'LIVE-RUN *') { $liveRunLines++ }
    }
    if ($summaryLine -lt 0 -or $lines[$summaryLine] -cnotlike 'SUMMARY done *') { $p.Add("${Label}: no line SUMMARY done before the end [$($lines -join ' | ')]") }
    elseif ($resultLine -lt 0 -or $summaryLine -gt $resultLine) { $p.Add("${Label}: the line SUMMARY is not before the line RESULT") }
    if ($liveRunLines -ne 1 -or $lines.Count -eq 0 -or $lines[-1] -cnotlike 'LIVE-RUN *') { $p.Add("${Label}: $liveRunLines lines start with LIVE-RUN, and the last line is [$(if ($lines.Count -gt 0) { $lines[-1] })]") }
    return $p.ToArray()
}

function Invoke-ProbeSummaryCases {
    # The cases of the summary after a probe run (rows R4-S1 ... R6-S7 of the matrix of ticket 7.11). Each has a negative case. No parameter: the group makes its own temp folder, so -BreakRule summary-call can run it in this
    # process (Invoke-BreakRuleCases); with another rule it does not run.
    if ($BreakRule -ne '' -and $BreakRule -cne 'summary-call') { return }
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-summary-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $temp -Force)
    try {
        # R4-S1, R4-S2, R4-S3: one call after the report and after the release of the lock, for each way a probe run can end. Negative: -BreakRule summary-call leaves the call out (break-rule-summary-call-is-red).
        Add-IdleCase 'probe-summary-called-once-after-the-lock' {
            $p = New-Object System.Collections.Generic.List[string]
            $withLock = @{ lock = @{ real = $true } }
            $drift = New-FakeProbeProcess -Json ([ordered]@{ result = 'drift'; findings = @([ordered]@{ kind = 'l3-red'; file = 'browse.html' }) }) -ExitCode 1
            $scenarios = @(
                @{ Run = 'summary-pass'; Answers = (New-ProbeAnswers); Spec = $withLock; Code = 0; Verdict = 'green'; Result = 'pass'; Reason = ''; Evidence = 'pass: '; Lock = $true }
                @{ Run = 'summary-drift'; Answers = (New-ProbeAnswers -Assess $drift); Spec = $withLock; Code = 1; Verdict = 'red'; Result = 'fail'; Reason = 'drift'; Evidence = 'drift: '; Lock = $true }
                @{ Run = 'summary-limit'; Answers = (New-ProbeAnswers -Capture (New-ProbeCaptureAnswer -Result 'could-not-run' -Reason 'limit')); Spec = $withLock; Code = 2; Verdict = 'could-not-run'; Result = 'could-not-run'; Reason = 'limit'; Evidence = 'could-not-run: capture limit'; Lock = $true }
                @{ Run = 'summary-busy'; Answers = (New-ProbeAnswers); Spec = @{ lock = @{ real = $true }; decisions = @(@{ DisplayRequired = $true }) }; Code = 2; Verdict = 'could-not-run'; Result = 'could-not-run'; Reason = 'busy'; Evidence = 'could-not-run: '; Lock = $false }
                @{ Run = 'summary-locked'; Answers = (New-ProbeAnswers); Spec = @{ lock = @{ real = $true }; decisions = @(@{ NotificationState = 1 }) }; Code = 2; Verdict = 'could-not-run'; Result = 'could-not-run'; Reason = 'locked'; Evidence = 'could-not-run: '; Lock = $false }
                @{ Run = 'summary-user-returned'; Answers = (New-ProbeAnswers); Spec = @{ lock = @{ real = $true }; input = @(, @(@{ kind = 'keyboard'; flags = 0 })) }; Code = 2; Verdict = 'could-not-run'; Result = 'could-not-run'; Reason = 'user-returned'; Evidence = 'could-not-run: '; Lock = $true }
            )
            foreach ($scenario in $scenarios) {
                $r = Invoke-ProbeRun -Temp $temp -Name $scenario.Run -Answers $scenario.Answers -Spec $scenario.Spec
                foreach ($problem in @(Get-ProbeItemProblems -Run $r.Run -Code $scenario.Code -Verdict $scenario.Verdict -Result $scenario.Result -Reason $scenario.Reason -Evidence $scenario.Evidence)) { $p.Add("$($scenario.Run): $problem") }
                foreach ($problem in @(Get-SummaryCallProblems -Label $scenario.Run -Run $r.Run -Temp $temp -RunName $scenario.Run -LockTaken $scenario.Lock)) { $p.Add($problem) }
            }
            $p.ToArray()
        }

        # R4-S4: no call for another trigger, and none when the start is refused or the switch of the call is wrong. Negative: the probe run of the first case calls it.
        Add-IdleCase 'probe-summary-not-called-for-other-triggers' {
            $p = New-Object System.Collections.Generic.List[string]
            $items = @((New-FakeItem 'check-fake-a#1' -Run 'tools/check-fake-a.ps1'))
            foreach ($case in @(@{ Trigger = 'epic'; Scope = 'epic-fake' }, @{ Trigger = 'backlog'; Scope = 'backlog' }, @{ Trigger = 'measure'; Scope = '' })) {
                $runName = "summary-other-$($case.Trigger)"
                $seam = New-FakeProbeSummary -ReportRoot (Join-Path $temp "reports-$runName") -LockPath (Join-Path $temp "$runName-fake.lock")
                $isMeasure = ($case.Trigger -ceq 'measure')
                $runner = $(if ($isMeasure) { New-FakeProbeRunner -Answers @{ capture = (New-MeasureCaptureAnswer) } } else { $null })
                $r = Invoke-FakePipeline -Temp $temp -Name $runName -Items $(if ($isMeasure) { @() } else { $items }) -Trigger $case.Trigger -Scope $case.Scope -ProbeRunner $runner -ProbeSummary $seam
                if ($r.Code -ne 0 -or $null -eq $r.Report) { $p.Add("$($case.Trigger): exit $($r.Code) [$($r.Err)]") }
                if (@($script:FakeSummaryCalls).Count -ne 0) { $p.Add("$($case.Trigger): the summary seam was called $(@($script:FakeSummaryCalls).Count) times, expected 0") }
                if (@($r.Events | Where-Object { $_.event -ceq 'summary' }).Count -ne 0) { $p.Add("$($case.Trigger): an event summary is in run.jsonl") }
                if (@($r.Lines | Where-Object { $_ -clike 'SUMMARY *' }).Count -ne 0) { $p.Add("$($case.Trigger): a line SUMMARY was printed") }
            }
            # A start with live_run false is refused: nothing starts, the seam of the summary is not called.
            $off = New-StartFixture -Temp $temp -Name 'summary-off' -Toml "[workflow]`nroute = 1`n" -NoGit
            $seams = New-StartSeams -Fixture $off
            $seams['ProbeRunner'] = New-FakeProbeRunner -Answers (New-ProbeAnswers)
            $seams['ProbeSummary'] = New-FakeProbeSummary -ReportRoot $off.ReportRoot -LockPath $off.LockPath
            $refused = Invoke-StartRun -Fixture $off -Seams $seams -Trigger 'probe' -Scope ''
            foreach ($problem in @(Get-RefusalProblems -Lines $refused.Lines -Code $refused.Code -Reason 'live-run-off')) { $p.Add("live_run false: $problem") }
            foreach ($problem in @(Get-StartNothingProblems -Fixture $off -Run $refused)) { $p.Add("live_run false: $problem") }
            if (@($script:FakeSummaryCalls).Count -ne 0 -or @($refused.Lines | Where-Object { $_ -clike 'SUMMARY *' }).Count -ne 0) { $p.Add('live_run false: the summary was called') }
            # `-AllowLocked` with a probe is an error of the call (exit 2, nothing starts).
            $allow = New-StartFixture -Temp $temp -Name 'summary-allow-locked' -NoGit
            $seams2 = New-StartSeams -Fixture $allow
            $seams2['ProbeRunner'] = New-FakeProbeRunner -Answers (New-ProbeAnswers)
            $seams2['ProbeSummary'] = New-FakeProbeSummary -ReportRoot $allow.ReportRoot -LockPath $allow.LockPath
            $wrong = Invoke-StartRun -Fixture $allow -Seams $seams2 -Trigger 'probe' -Scope '' -AllowLocked
            if ($wrong.Code -ne 2 -or $wrong.Err -cnotlike '*-AllowLocked is only for -Trigger measure*') { $p.Add("probe with -AllowLocked: exit $($wrong.Code), err [$($wrong.Err)]") }
            if (@($script:FakeSummaryCalls).Count -ne 0 -or @($wrong.Lines | Where-Object { $_ -clike 'SUMMARY *' }).Count -ne 0) { $p.Add('probe with -AllowLocked: the summary was called') }
            foreach ($problem in @(Get-StartNothingProblems -Fixture $allow -Run $wrong)) { $p.Add("probe with -AllowLocked: $problem") }
            $p.ToArray()
        }

        # R6-S5: an error of `summary` (exit 1 with JSON, no JSON, the limit, an exception, a refusal) gives the event and the line, never another verdict or exit code. Negative: a healthy answer gives `done`.
        Add-IdleCase 'probe-summary-error-keeps-verdict-and-last-line' {
            $p = New-Object System.Collections.Generic.List[string]
            $failures = [ordered]@{
                'json-error' = @{ Answer = (New-FakeProbeProcess -Json ([ordered]@{ result = 'error'; reason = 'bad-config'; detail = 'the config cannot be read' }) -ExitCode 1); Text = "summary said 'error' bad-config" }
                'no-json' = @{ Answer = (New-FakeProbeProcess -Lines @('crash') -ExitCode 1); Text = 'summary gave no JSON result' }
                'timed-out' = @{ Answer = (New-FakeProbeProcess -Lines @('live-run: the call passed its limit') -ExitCode -1 -TimedOut $true); Text = 'the summary call passed its time limit of 1 min' }
                'throws' = @{ Answer = 'the seam broke'; Text = 'the summary seam threw: the seam broke' }
                'refused' = @{ Answer = (New-FakeProbeProcess -Json ([ordered]@{ result = 'refused'; reason = 'no-window' }) -ExitCode 2); Text = 'summary refused (no-window)' }
            }
            foreach ($key in $failures.Keys) {
                $failure = $failures[$key]
                $r = Invoke-ProbeRun -Temp $temp -Name "summary-error-$key" -Answers (New-ProbeAnswers) -SummaryAnswer $failure.Answer
                foreach ($problem in @(Get-ProbeItemProblems -Run $r.Run -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: ')) { $p.Add("${key}: $problem") }
                if (@($r.Run.SummaryCalls).Count -ne 1) { $p.Add("${key}: the summary seam was called $(@($r.Run.SummaryCalls).Count) times") }
                $summaryEvents = @($r.Run.Events | Where-Object { $_.event -ceq 'summary' })
                if ($summaryEvents.Count -ne 1 -or $summaryEvents[0].result -cne 'error' -or [string]::IsNullOrEmpty([string]$summaryEvents[0].error) -or ([string]$summaryEvents[0].error).IndexOf($failure.Text, [StringComparison]::Ordinal) -lt 0) {
                    $p.Add("${key}: the summary events: $($summaryEvents.Count) [$(@($summaryEvents | ForEach-Object { "$($_.result) $($_.error)" }) -join ' | ')], expected an error with [$($failure.Text)]")
                }
                $summaryLines = @($r.Run.Lines | Where-Object { $_ -clike 'SUMMARY *' })
                if ($summaryLines.Count -ne 1 -or $summaryLines[0] -cnotlike 'SUMMARY error *' -or $summaryLines[0].IndexOf($failure.Text, [StringComparison]::Ordinal) -lt 0) { $p.Add("${key}: the SUMMARY lines [$($summaryLines -join ' | ')]") }
                if ($r.Run.Report.verdict -cne 'green') { $p.Add("${key}: the verdict of the report is $($r.Run.Report.verdict)") }
            }
            # A drift with an error of `summary` stays red with exit 1.
            $drift = New-FakeProbeProcess -Json ([ordered]@{ result = 'drift'; findings = @([ordered]@{ kind = 'l3-red'; file = 'browse.html' }) }) -ExitCode 1
            $red = Invoke-ProbeRun -Temp $temp -Name 'summary-error-drift' -Answers (New-ProbeAnswers -Assess $drift) -SummaryAnswer 'the seam broke'
            foreach ($problem in @(Get-ProbeItemProblems -Run $red.Run -Code 1 -Verdict 'red' -Result 'fail' -Reason 'drift' -Evidence 'drift: ')) { $p.Add("drift: $problem") }
            # The text of the event and of the line has no name of the Windows account (DW-547).
            if (-not [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) {
                $account = Invoke-ProbeRun -Temp $temp -Name 'summary-error-account' -Answers (New-ProbeAnswers) -SummaryAnswer "failed at $env:LOCALAPPDATA\MediaStation\x"
                $shown = (@($account.Run.Events | Where-Object { $_.event -ceq 'summary' } | ForEach-Object { [string]$_.error }) + @($account.Run.Lines | Where-Object { $_ -clike 'SUMMARY *' })) -join ' | '
                if ($shown.IndexOf($env:LOCALAPPDATA, [StringComparison]::OrdinalIgnoreCase) -ge 0 -or -not $shown.Contains('%LOCALAPPDATA%\MediaStation\x')) { $p.Add("the event or the line has the folder of the account [$shown]") }
            }
            # Negative: a healthy answer is `done` and the line says so.
            $healthy = Invoke-ProbeRun -Temp $temp -Name 'summary-error-healthy' -Answers (New-ProbeAnswers)
            $doneEvents = @($healthy.Run.Events | Where-Object { $_.event -ceq 'summary' })
            if ($doneEvents.Count -ne 1 -or $doneEvents[0].result -cne 'done' -or @($healthy.Run.Lines | Where-Object { $_ -clike 'SUMMARY done alert=none toast=none nights=7' }).Count -ne 1) { $p.Add('a healthy summary is not done') }
            $p.ToArray()
        }

        # R6-S6: the real `drift-probe-summary.mjs` (a copy in a temp tree) on a folder of runs with a `drift` report of the last night and nights with no report: the night with no report is `missed`, last-alert.txt names
        # the drift and the run, and the alert goes to the file of MS_DRIFT_PROBE_TOAST_FILE (toast `file`), never to a real toast. The window of the config is [now - 2 h, now - 1 h]: a change of the clock inside that hour could
        # move the night, and this case does not try to cover it. Negative: the second call has the same alert (`same`, toast `none`) and adds no line to the file.
        Add-IdleCase 'probe-summary-real-tool-writes-missed-and-alert' {
            $p = New-Object System.Collections.Generic.List[string]
            if ($null -eq (Get-Command node -CommandType Application -ErrorAction SilentlyContinue)) { return @('node is not installed: the real summary tool cannot be tried') }
            $culture = [System.Globalization.CultureInfo]::InvariantCulture
            $savedToast = [Environment]::GetEnvironmentVariable('MS_DRIFT_PROBE_TOAST_FILE')
            if ([string]::IsNullOrWhiteSpace($savedToast)) { $p.Add('the self-test did not set MS_DRIFT_PROBE_TOAST_FILE: a real summary could show a toast') }
            $tree = Join-Path $temp 's6-tree'
            $tools = Join-Path $tree 'tools'
            [void](New-Item -ItemType Directory -Path $tools -Force)
            Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'drift-probe-summary.mjs') -Destination (Join-Path $tools 'drift-probe-summary.mjs')
            $now = Get-Date
            [System.IO.File]::WriteAllText((Join-Path $tools 'drift-probe.config.json'), ('{ "windowStart": "' + $now.AddHours(-2).ToString('HH:mm', $culture) + '", "windowEnd": "' + $now.AddHours(-1).ToString('HH:mm', $culture) + '", "nights": 3 }'))
            $runs = Join-Path $temp 's6-runs'
            $started = $now.AddMinutes(-90).ToUniversalTime()
            $runId = $started.ToString("yyyyMMdd'T'HHmmss'Z'", $culture) + '-a1b2c3'
            [void](New-Item -ItemType Directory -Path (Join-Path $runs $runId) -Force)
            [System.IO.File]::WriteAllText((Join-Path (Join-Path $runs $runId) 'report.json'), ('{ "schemaVersion": 1, "runId": "' + $runId + '", "trigger": "probe", "scope": null, "startedAt": "' + $started.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", $culture) + '", "verdict": "red", "items": [ { "id": "drift-probe", "mapStatus": "probe", "result": "fail", "reason": "drift", "evidence": "drift: l3-red browse.html" } ] }'))
            $out = Join-Path $temp 's6-out'
            $toastFile = Join-Path $temp 's6-toast.jsonl'
            $toastLines = { if (Test-Path -LiteralPath $toastFile) { @([System.IO.File]::ReadAllLines($toastFile) | Where-Object { $_.Length -gt 0 }) } else { @() } }
            try {
                [Environment]::SetEnvironmentVariable('MS_DRIFT_PROBE_TOAST_FILE', $toastFile)
                $runner = New-LiveRunProbeSummaryRunner -Tree $tree
                $first = Invoke-LiveRunProbeSummary -Run $runner -Tree $tree -ReportRoot $runs -OutDir $out
                if ($first.Result -cne 'done' -or $first.Alert -cne 'new' -or $first.Toast -cne 'file' -or $first.Nights -ne 3 -or $first.Line -cne 'SUMMARY done alert=new toast=file nights=3') { $p.Add("first call: [$($first.Result)] alert [$($first.Alert)] toast [$($first.Toast)] nights [$($first.Nights)] line [$($first.Line)] error [$($first.Error)]") }
                $summaryPath = Join-Path $out 'summary.json'
                if (-not (Test-Path -LiteralPath $summaryPath -PathType Leaf)) { $p.Add('summary.json was not written') }
                else {
                    $summary = [System.IO.File]::ReadAllText($summaryPath) | ConvertFrom-Json
                    $nights = @($summary.nights)
                    if ($nights.Count -ne 3) { $p.Add("$($nights.Count) nights in summary.json, expected 3") }
                    else {
                        if ($nights[2].outcome -cne 'drift' -or $nights[2].runId -cne $runId) { $p.Add("the last night [$($nights[2].outcome)] run [$($nights[2].runId)]") }
                        foreach ($index in @(0, 1)) { if ($nights[$index].outcome -cne 'missed' -or $null -ne $nights[$index].runId) { $p.Add("night $index is [$($nights[$index].outcome)], expected missed") } }
                    }
                }
                $alertPath = Join-Path $out 'last-alert.txt'
                if (-not (Test-Path -LiteralPath $alertPath -PathType Leaf) -or -not ([System.IO.File]::ReadAllText($alertPath)).Contains("drift in run $runId")) { $p.Add('last-alert.txt does not name the drift and the run') }
                $written = @(& $toastLines)
                if ($written.Count -ne 1) { $p.Add("the toast file has $($written.Count) lines, expected 1") }
                else {
                    $alert = $written[0] | ConvertFrom-Json
                    if ($alert.outcome -cne 'drift' -or $alert.runId -cne $runId) { $p.Add("the toast file says [$($alert.outcome)] [$($alert.runId)]") }
                }
                # Negative: the same alert again.
                $second = Invoke-LiveRunProbeSummary -Run $runner -Tree $tree -ReportRoot $runs -OutDir $out
                if ($second.Result -cne 'done' -or $second.Alert -cne 'same' -or $second.Toast -cne 'none') { $p.Add("second call: [$($second.Result)] alert [$($second.Alert)] toast [$($second.Toast)] error [$($second.Error)]") }
                if (@(& $toastLines).Count -ne 1) { $p.Add('the second call added a line to the toast file') }
            }
            finally { [Environment]::SetEnvironmentVariable('MS_DRIFT_PROBE_TOAST_FILE', $savedToast) }
            $p.ToArray()
        }

        # R4-S8: the real runner starts `node <tree>\tools\drift-probe-summary.mjs` in the tree, with the limit of 1 minute and no stop at input (Invoke-LiveRunProcess is replaced in this scope, so no process starts); a tree with
        # no tool starts nothing and gives an error in the event. Negative: the missing tool.
        Add-IdleCase 'probe-summary-real-runner-wiring' {
            $p = New-Object System.Collections.Generic.List[string]
            $node = Get-Command node -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($null -eq $node) { return @('node is not installed: the real runner cannot be tried') }
            # The pipeline with the real runner on a tree that has no tool: no process, an error event, the verdict as it was.
            $bare = Join-Path $temp 'wiring-bare'
            [void](New-Item -ItemType Directory -Path $bare -Force)
            $r = Invoke-ProbeRun -Temp $temp -Name 'summary-no-tool' -Answers (New-ProbeAnswers) -ProbeSummary (New-LiveRunProbeSummaryRunner -Tree $bare)
            foreach ($problem in @(Get-ProbeItemProblems -Run $r.Run -Code 0 -Verdict 'green' -Result 'pass' -Evidence 'pass: ')) { $p.Add("no tool: $problem") }
            $noTool = @($r.Run.Events | Where-Object { $_.event -ceq 'summary' })
            if ($noTool.Count -ne 1 -or $noTool[0].result -cne 'error' -or -not ([string]$noTool[0].error).Contains('the summary tool is not in the tree of the run')) { $p.Add("no tool: the summary events [$(@($noTool | ForEach-Object { "$($_.result) $($_.error)" }) -join ' | ')]") }
            function Invoke-LiveRunProcess {
                param([string]$Path, [string[]]$Arguments = @(), [string]$WorkingDirectory = '', [double]$TimeoutMinutes = 30, [scriptblock]$StopWhen = $null)
                $script:SummaryWiring = [pscustomobject]@{ Path = $Path; Arguments = @($Arguments); WorkingDirectory = $WorkingDirectory; TimeoutMinutes = $TimeoutMinutes; StopWhen = $StopWhen }
                return [pscustomobject]@{ Lines = @('{"result":"done","nights":2,"alert":"none","toast":"none"}'); ExitCode = 0; TimedOut = $false; Stopped = $false; Error = '' }
            }
            $tree = Join-Path $temp 'wiring-tree'
            [void](New-Item -ItemType Directory -Path (Join-Path $tree 'tools') -Force)
            [System.IO.File]::WriteAllText((Join-Path (Join-Path $tree 'tools') 'drift-probe-summary.mjs'), "// fake`n")
            $script:SummaryWiring = $null
            $answer = & (New-LiveRunProbeSummaryRunner -Tree $tree) @('summary', '--x', 'y')
            $seen = $script:SummaryWiring
            if ($null -eq $seen) { $p.Add('the runner did not call Invoke-LiveRunProcess'); return $p.ToArray() }
            if ($seen.Path -cne [string]$node.Source) { $p.Add("path [$($seen.Path)]") }
            if ((@($seen.Arguments) -join ' ') -cne ((Join-Path (Join-Path $tree 'tools') 'drift-probe-summary.mjs') + ' summary --x y')) { $p.Add("arguments [$(@($seen.Arguments) -join ' ')]") }
            if ($seen.WorkingDirectory -cne $tree -or $seen.TimeoutMinutes -ne 1) { $p.Add("folder [$($seen.WorkingDirectory)] limit [$($seen.TimeoutMinutes)]") }
            if ($null -ne $seen.StopWhen) { $p.Add('the call of the summary has a stop at input') }
            if ($answer.ExitCode -ne 0) { $p.Add("the answer of the runner has the exit code $($answer.ExitCode)") }
            # Negative: a tree with no tool starts no process and says why.
            $script:SummaryWiring = $null
            $missing = & (New-LiveRunProbeSummaryRunner -Tree $bare) @('summary')
            if ($null -ne $script:SummaryWiring) { $p.Add('Invoke-LiveRunProcess was called for a tree with no tool') }
            if ($missing.ExitCode -ne -1 -or @($missing.Lines).Count -ne 1 -or ([string]@($missing.Lines)[0]) -cnotlike 'live-run: the summary tool is not in the tree of the run: *') { $p.Add("no tool: exit $($missing.ExitCode) lines [$(@($missing.Lines) -join ' | ')]") }
            $p.ToArray()
        }

        # The folder `--out`: `drift-probe` beside the folder of the runs (`%LOCALAPPDATA%\MediaStation\drift-probe` for the real one), and the start passes the arguments of the run. Negative: -SummaryOut of the call wins.
        Add-IdleCase 'probe-summary-out-defaults-next-to-the-runs' {
            $p = New-Object System.Collections.Generic.List[string]
            $realOut = Get-LiveRunSummaryOut -ReportRoot (Get-LiveRunRealPaths -LocalAppData 'C:\L').ReportRoot
            if ($realOut -cne 'C:\L\MediaStation\drift-probe') { $p.Add("the default out of a real run is [$realOut]") }
            $fixture = New-StartFixture -Temp $temp -Name 'summary-out'
            $seams = New-StartSeams -Fixture $fixture
            $seams['ProbeRunner'] = New-FakeProbeRunner -Answers (New-ProbeAnswers)
            $seams['ProbeSummary'] = New-FakeProbeSummary -ReportRoot $fixture.ReportRoot -LockPath $fixture.LockPath
            $run = Invoke-StartRun -Fixture $fixture -Seams $seams -Trigger 'probe' -Scope ''
            $calls = @($script:FakeSummaryCalls)
            if ($run.Code -ne 0 -or $calls.Count -ne 1) { $p.Add("start: exit $($run.Code), $($calls.Count) calls [$($run.Err)]") }
            else {
                $expected = 'summary --config ' + (Join-Path $fixture.Tree 'tools\drift-probe.config.json') + ' --runs ' + $fixture.ReportRoot + ' --out ' + (Join-Path $fixture.Base 'drift-probe')
                if ((@($calls[0].Arguments) -join ' ') -ine $expected) { $p.Add("start: the arguments [$(@($calls[0].Arguments) -join ' ')], expected [$expected]") }
                if (-not $calls[0].ReportExists -or $calls[0].LockExists) { $p.Add('start: the report was not there or the lock was still there at the call') }
            }
            $custom = Join-Path $temp 'custom-out'
            $given = Invoke-ProbeRun -Temp $temp -Name 'summary-custom-out' -Answers (New-ProbeAnswers) -SummaryOut $custom
            $givenCalls = @($given.Run.SummaryCalls)
            if ($givenCalls.Count -ne 1 -or [string]@($givenCalls[0].Arguments)[-1] -cne $custom) { $p.Add("-SummaryOut of the call did not win [$(if ($givenCalls.Count -gt 0) { @($givenCalls[0].Arguments) -join ' ' })]") }
            $p.ToArray()
        }
    }
    finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
}

function Invoke-WithToastFileGuard {
    # Ticket 7.11: runs -Body with MS_DRIFT_PROBE_TOAST_FILE set to a file in the temp folder when the variable is empty, and puts it back (and removes the file) afterwards. A real `summary` that the self-test starts
    # then writes its alert to that file and shows no toast (the seam of tools/drift-probe-summary.mjs). Returns what the body returns.
    param([scriptblock]$Body)
    $variable = 'MS_DRIFT_PROBE_TOAST_FILE'
    $saved = [Environment]::GetEnvironmentVariable($variable)
    $file = ''
    if ([string]::IsNullOrWhiteSpace($saved)) {
        $file = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-toast-' + [Guid]::NewGuid().ToString('N') + '.jsonl')
        Set-Item -LiteralPath "Env:\$variable" -Value $file
    }
    try {
        # Never green by silence: a body that returns no whole number is a failure of the self-test, exit code 1.
        $result = @(& $Body) | Select-Object -Last 1
        if ($result -isnot [int]) { return 1 }
        return $result
    }
    finally {
        if ($file.Length -gt 0) {
            if ($null -eq $saved) { Remove-Item -LiteralPath "Env:\$variable" -ErrorAction SilentlyContinue } else { Set-Item -LiteralPath "Env:\$variable" -Value $saved }
            Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue
        }
    }
}

function Invoke-BreakRuleCases {
    # The negative case of each rule (backlog-45): the rule is turned wrong in this process and only the group of cases of that rule runs, in capture mode (Add-LiveRunCase keeps the cases); the case of the rule
    # ($expected) must be among them and must have failed. $script:LiveRunBrokenRule (the rule of the files of tools/live-run) and $script:BreakRule (the parameter, read by the groups) are put back afterwards. Only
    # gate-mutex-release stays a child process: the wrong rule leaves the mutex taken by a thread of the process (mutex.ps1, $script:LiveRunLeakedMutexes), and the child also proves the path of the command line
    # `-SelfTest -BreakRule <rule>`: it must give exit 1 and a CASE FAIL line of the case of the rule.
    $expected = [ordered]@{ 'no-reason' = 'no-reason'; 'worst-of-list' = 'worst-of-list'; 'not-selected' = 'not-selected-in-run'; 'excluded' = 'excluded-fail-is-excluded'
        'verdict' = 'verdict-one-could-not-run'; 'verdict-excluded' = 'verdict-not-applicable-and-excluded-are-green'; 'retention' = 'retention-selects-older-than-90-days'; 'report' = 'report-has-all-ad22-fields'
        'injected' = 'input-verdict-real-and-injected'; 'between-threshold' = 'idle-between-threshold-since-end'; 'idle-before-first' = 'idle-run-busy-before-first-item'; 'idle-between' = 'idle-run-busy-between-items'
        'lock-owner-env' = 'lock-seam-run-sets-the-owner-variable'; 'lock-release' = 'lock-seam-run-removes-the-file'
        'no-test' = 'l5-class-missing-is-could-not-run'; 'no-map-item' = 'l5-class-without-map-item-is-fail'; 'theory-row' = 'l5-theory-one-failed-row-is-fail'
        'gate-mutex' = 'gate-mutex-held-during-l5-call'; 'gate-mutex-release' = 'gate-mutex-released-after-exception'
        'live-run-key' = 'start-live-checks-does-not-switch-on'; 'worktree-check' = 'start-refuses-linked-worktree'; 'build-stop' = 'start-build-step-fails-stops'; 'call-limit' = 'process-runner-call-limit'; 'input-stop' = 'process-runner-input-stop'
        'prepare-failed' = 'start-build-step-fails-stops'; 'call-limit-evidence' = 'no-step-line-names-the-call-limit'
        'measure-done' = 'measure-second-run-is-busy-and-keeps-the-marker'; 'summary-call' = 'probe-summary-called-once-after-the-lock' }
    # The group of cases that holds the case of each rule (the order of Invoke-LiveRunSelfTest).
    $groupOf = @{ 'no-reason' = 'Invoke-RuleCases'; 'worst-of-list' = 'Invoke-RuleCases'; 'not-selected' = 'Invoke-RuleCases'; 'excluded' = 'Invoke-RuleCases'; 'verdict' = 'Invoke-RuleCases'; 'verdict-excluded' = 'Invoke-RuleCases'
        'retention' = 'Invoke-RuleCases'; 'report' = 'Invoke-RuleCases'; 'call-limit-evidence' = 'Invoke-RuleCases'
        'injected' = 'Invoke-IdleRuleCases'; 'between-threshold' = 'Invoke-IdleRuleCases'; 'idle-before-first' = 'Invoke-IdleRuleCases'; 'idle-between' = 'Invoke-IdleRuleCases'
        'lock-owner-env' = 'Invoke-LockSeamCases'; 'lock-release' = 'Invoke-LockSeamCases'
        'no-test' = 'Invoke-L5Cases'; 'no-map-item' = 'Invoke-L5Cases'; 'theory-row' = 'Invoke-L5Cases'
        'gate-mutex' = 'Invoke-GateMutexCases'
        'live-run-key' = 'Invoke-StartCases'; 'worktree-check' = 'Invoke-StartCases'; 'build-stop' = 'Invoke-StartCases'; 'prepare-failed' = 'Invoke-StartCases'; 'call-limit' = 'Invoke-StartCases'; 'input-stop' = 'Invoke-StartCases'
        'measure-done' = 'Invoke-MeasureCases'; 'summary-call' = 'Invoke-ProbeSummaryCases' }
    foreach ($rule in $expected.Keys) {
        if ($rule -ceq 'gate-mutex-release') {
            $child = Invoke-LiveRunChild -Arguments @('-SelfTest', '-BreakRule', $rule)
            $text = $child.Lines -join "`n"
            Add-LiveRunCase "break-rule-$rule-is-red" ($child.Code -eq 1 -and $text -match ('(?m)^CASE FAIL ' + [regex]::Escape($expected[$rule]) + '\s*$')) "exit $($child.Code), last lines [$((@($child.Lines | Select-Object -Last 6)) -join ' | ')]"
            continue
        }
        $savedBroken = $script:LiveRunBrokenRule
        $savedParameter = $script:BreakRule
        $thrown = ''
        $script:BreakRuleCapture = New-Object 'System.Collections.Generic.List[object]'
        try {
            $script:LiveRunBrokenRule = $rule
            $script:BreakRule = $rule
            $null = & $groupOf[$rule]
        }
        catch { $thrown = "exception of the group $($groupOf[$rule]): $($_.Exception.Message) at $($_.InvocationInfo.ScriptLineNumber): $($_.InvocationInfo.Line.Trim())" }
        finally {
            $captured = $script:BreakRuleCapture.ToArray()
            $script:BreakRuleCapture = $null
            $script:LiveRunBrokenRule = $savedBroken
            $script:BreakRule = $savedParameter
        }
        $hit = @($captured | Where-Object { $_.Name -ceq $expected[$rule] })
        $red = ($hit.Count -eq 1 -and -not $hit[0].Ok -and $thrown.Length -eq 0)
        $detail = "the case $($expected[$rule]) gave $(if ($hit.Count -eq 0) { 'no result' } elseif ($hit.Count -gt 1) { "$($hit.Count) results" } elseif ($hit[0].Ok) { 'PASS' } else { 'FAIL' }) with the rule turned wrong; the group gave $($captured.Count) case(s), $(@($captured | Where-Object { -not $_.Ok }).Count) failed"
        if ($thrown.Length -gt 0) { $detail += "; $thrown" }
        Add-LiveRunCase "break-rule-$rule-is-red" $red $detail
    }
}

function Invoke-LiveRunSelfTest {
    $script:caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $script:caseCount = 0
    $script:caseFailed = 0
    $script:BreakRuleCapture = $null
    Invoke-RuleCases
    Invoke-L5Cases
    Invoke-IdleRuleCases
    Invoke-LockSeamCases
    Invoke-GateMutexCases
    Invoke-StartCases
    # The cases of the measurement need no temp folder of this function (they make their own), so the rule `measure-done` of `-SelfTest -BreakRule measure-done` reaches them.
    Invoke-MeasureCases
    # Ticket 7.11: the cases of the summary after a probe run make their own temp folder, so the rule `summary-call` of `-SelfTest -BreakRule summary-call` reaches them.
    Invoke-ProbeSummaryCases
    if ($BreakRule -eq '') {
        $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('live-run-selftest-' + [Guid]::NewGuid().ToString('N'))
        [void](New-Item -ItemType Directory -Path $temp -Force)
        try {
            Invoke-L5RealCommandCases -Temp $temp
            Invoke-ProcessCases -Temp $temp
            Invoke-StartChildCases -Temp $temp
            Invoke-ProbeCases -Temp $temp
            Invoke-MeasureStartCases -Temp $temp
            Invoke-BreakRuleCases
        }
        finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
    }
    if ($script:caseFailed -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1} cases" -f $script:caseFailed, $script:caseCount); return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $script:caseCount)
    return 0
}

if ($SelfTest) { exit (Invoke-WithToastFileGuard { Invoke-LiveRunSelfTest }) }
# Ticket 7.7 (R6-P14): the real assessment of the drift probe on the fixtures of the repository, in-process with fake tonight and capture. It is a test switch: it never reaches the real run below.
if ($ProbeAssessCases) { exit (Invoke-WithToastFileGuard { Invoke-ProbeAssessCases }) }
if ($TestPipeline) {
    # Test only (ticket 6.8): the whole pipeline on the map, the config, the root and the report folder that the call gives. The guard comes first: this call starts the checks of the map.
    # Each stop before the pipeline (a refusal, a bad map, an error of this block) writes a `live-run: ...` message to the error stream, the last line `LIVE-RUN could-not-run none`
    # and gives exit 2: exit 1 means red, and a fault of the call is not a red product.
    $pipelineCode = $null
    try {
        $refusal = ''
        # -BreakRule turns a rule wrong (test only, with -SelfTest): a run with it could give a false green.
        if ($BreakRule -ne '') { $refusal = "-BreakRule $BreakRule is only for -SelfTest" }
        # Ticket 6.16: the real gate mutex is the mutex of the gate that may run this very script; a test waits for a name of a test only (any case, with or without `Local\`).
        if ($refusal.Length -eq 0 -and $MutexName -ne '' -and (Test-LiveRunRealGateMutexName -Name $MutexName)) { $refusal = "-MutexName $MutexName is the real gate mutex; a test uses a name of its own, such as Local\MediaStation.Gate.LiveRunTest.<guid>" }
        # The guard and the pipeline see the same paths, resolved once by the PowerShell provider (`~`, a relative path): never two ways to read one path.
        $resolvedRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
        $resolvedReportRoot = if ([string]::IsNullOrWhiteSpace($ReportRoot)) { '' } else { $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReportRoot) }
        # Three ways to the local application data folder: the variable, the known folder (it follows a changed USERPROFILE) and the real profile (it does not; PowerShell 7
        # takes `~` from it). A parent process can change the variables, so the guard asks each.
        $profileLocal = Join-Path ([Environment]::GetFolderPath('UserProfile')) 'AppData\Local'
        foreach ($localAppData in @($env:LOCALAPPDATA, [Environment]::GetFolderPath('LocalApplicationData'), $profileLocal)) {
            if ($refusal.Length -gt 0) { break }
            $refusal = Get-LiveRunTestPipelineRefusal -Root $resolvedRoot -ReportRoot $resolvedReportRoot -RepoRoot (Split-Path -Parent $PSScriptRoot) -LocalAppData $localAppData
        }
        if ($refusal.Length -gt 0) { throw "-TestPipeline refused: $refusal" }
        $pipelineItems = @(Read-LiveRunMap -Path $MapPath)
        $pipelineExtra = @(Read-LiveRunConfig -Path $ConfigPath)
        # The idle check and the input watch never read the machine here: the seams come from -IdleFakePath (a fake spec) or are the default fake ones (everything idle, no input, no lock).
        $pipelineSeams = Read-LiveRunFakeSeams -Path $IdleFakePath
        # Ticket 6.16: the name and the limit of the gate mutex of the pipeline (the fake seams give a name of a test and 0.05 minute).
        if ($MutexName -ne '') { $pipelineSeams['GateMutexName'] = $MutexName }
        if ($PSBoundParameters.ContainsKey('MutexWaitMinutes')) { $pipelineSeams['GateMutexWaitMinutes'] = $MutexWaitMinutes }
        # The name of the fake spec of -IdleFakePath (`gateMutex.name`) is refused the same way, before the pipeline starts.
        if (Test-LiveRunRealGateMutexName -Name ([string]$pipelineSeams['GateMutexName'])) { throw "-TestPipeline refused: the gate mutex of the fake spec, $($pipelineSeams['GateMutexName']), is the real gate mutex; a test uses a name of its own" }
        $pipelineCode = @(Invoke-LiveRunPipeline -Items $pipelineItems -ExtraArguments $pipelineExtra -Root $resolvedRoot -ReportRoot $resolvedReportRoot -Trigger $Trigger -Scope $Scope @pipelineSeams) | Select-Object -Last 1
    }
    catch {
        [Console]::Error.WriteLine("live-run: $($_.Exception.Message)")
        Write-Host (Format-LiveRunLine -Verdict 'could-not-run' -Path '')
        exit 2
    }
    # Never green by silence: a pipeline that returned no exit code, or not one of 0, 1 and 2, is a could-not-run.
    if (@(0, 1, 2) -notcontains $pipelineCode -or $pipelineCode -isnot [int]) { exit 2 }
    exit ([int]$pipelineCode)
}
if ($ShowPlan) {
    $plan = Get-LiveRunPlan -Items @(Read-LiveRunMap -Path $MapPath) -ExtraArguments @(Read-LiveRunConfig -Path $ConfigPath)
    foreach ($line in @(Get-LiveRunPlanLines -Plan $plan)) { Write-Host $line }
    exit 0
}
if ($TestStart) {
    # Test only (ticket 6.17): Invoke-LiveRunStart on the spec file of -StartSpecPath (a temp git repository, fake build steps, fake seams of the idle check). The guard comes first: this call starts the checks of
    # the repository of the spec and runs git in it. Each stop before the run (a refusal, a bad spec) writes `live-run: ...` to the error stream, the last line `LIVE-RUN could-not-run none` and gives exit 2.
    $startCode = $null
    try {
        if ([string]::IsNullOrWhiteSpace($StartSpecPath) -or -not (Test-Path -LiteralPath $StartSpecPath -PathType Leaf)) { throw "-TestStart needs -StartSpecPath, the spec file ($StartSpecPath)" }
        $resolvedSpecPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($StartSpecPath)
        $startSpec = [System.IO.File]::ReadAllText($resolvedSpecPath) | ConvertFrom-Json
        $profileLocal = Join-Path ([Environment]::GetFolderPath('UserProfile')) 'AppData\Local'
        $refusal = ''
        foreach ($localAppData in @($env:LOCALAPPDATA, [Environment]::GetFolderPath('LocalApplicationData'), $profileLocal)) {
            if ($refusal.Length -gt 0) { break }
            $refusal = Get-LiveRunTestStartRefusal -Spec $startSpec -SpecPath $resolvedSpecPath -ScriptRepoRoot (Split-Path -Parent $PSScriptRoot) -LocalAppData $localAppData -MutexName $MutexName -BreakRule $BreakRule
        }
        if ($refusal.Length -gt 0) { throw "-TestStart refused: $refusal" }
        $startSeams = New-LiveRunFakeSeams -Spec (Get-LiveRunPropertyValue -Object $startSpec -Name 'idle')
        if ($MutexName -ne '') { $startSeams['GateMutexName'] = $MutexName }
        if ($PSBoundParameters.ContainsKey('MutexWaitMinutes')) { $startSeams['GateMutexWaitMinutes'] = $MutexWaitMinutes }
        $startRunner = New-LiveRunFakeStepRunner -Spec (Get-LiveRunPropertyValue -Object $startSpec -Name 'build') -Log ([string](Get-LiveRunPropertyValue -Object $startSpec -Name 'buildLog'))
        $startTimeout = Get-LiveRunPropertyValue -Object $startSpec -Name 'callTimeoutMinutes'
        $startArguments = @{ Trigger = $Trigger; Scope = $Scope; AllowLocked = [bool]$AllowLocked; RepoRoot = [string]$startSpec.repoRoot; Tree = [string]$startSpec.tree; ReportRoot = [string]$startSpec.reportRoot; Seams = $startSeams; StepRunner = $startRunner }
        if ($null -ne $startTimeout) { $startArguments['CallTimeoutMinutes'] = [double]$startTimeout }
        $startCode = @(Invoke-LiveRunStart @startArguments) | Select-Object -Last 1
    }
    catch {
        [Console]::Error.WriteLine("live-run: $($_.Exception.Message)")
        Write-Host (Format-LiveRunLine -Verdict 'could-not-run' -Path '')
        exit 2
    }
    if (@(0, 1, 2) -notcontains $startCode -or $startCode -isnot [int]) { exit 2 }
    exit ([int]$startCode)
}

# The real run (ticket 6.17, AD-21): only -Trigger and -Scope. Every parameter of the tests (a map, a config, a root, a report folder, a fake spec, a mutex name, a broken rule) with no test switch is refused
# before anything is read, so that nobody sends a real run to another folder. The seams are built here (nothing starts when they are built); Invoke-LiveRunStart does the rest.
try {
    $testOnly = @('MapPath', 'ConfigPath', 'Root', 'ReportRoot', 'IdleFakePath', 'MutexName', 'MutexWaitMinutes', 'StartSpecPath', 'BreakRule') | Where-Object { $PSBoundParameters.ContainsKey($_) }
    if (@($testOnly).Count -gt 0) { throw "the parameters $((@($testOnly) | ForEach-Object { '-' + $_ }) -join ', ') are for the tests only (-SelfTest, -TestPipeline, -TestStart); a real run takes -Trigger and -Scope" }
    if (-not (Test-LiveRunTriggerScope -Trigger $Trigger -Scope $Scope)) { throw "the trigger '$Trigger' with the scope '$Scope' is not one of epic+epic-<slug>, backlog+backlog, probe, measure" }
    if ([string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)) { throw 'LOCALAPPDATA is not set' }
    $realPaths = Get-LiveRunRealPaths -LocalAppData $env:LOCALAPPDATA
    $realLockPath = [string](& (Get-Module MediaStation.Checks) { $script:Context.LockPath })
    $realSeams = New-LiveRunRealSeams -Tree $realPaths.Tree -LockPath $realLockPath
    $realCode = @(Invoke-LiveRunStart -Trigger $Trigger -Scope $Scope -RepoRoot (Split-Path -Parent $PSScriptRoot) -Tree $realPaths.Tree -ReportRoot $realPaths.ReportRoot -Seams $realSeams -AllowLocked:$AllowLocked) | Select-Object -Last 1
}
catch {
    [Console]::Error.WriteLine("live-run: $($_.Exception.Message)")
    Write-Host (Format-LiveRunLine -Verdict 'could-not-run' -Path '')
    exit 2
}
if (@(0, 1, 2) -notcontains $realCode -or $realCode -isnot [int]) { exit 2 }
exit ([int]$realCode)
