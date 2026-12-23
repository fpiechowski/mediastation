<#
.SYNOPSIS
    Ticket 11.9 check (AD-13 "Hotfix drivera", AD-17, DW-207): a changed file in `page\` of the installed version and "Restart" from the AppMenu put a new driver in place with no reinstall and no restart of the supervisor.

.DESCRIPTION
    Windows PowerShell 5.1 or PowerShell 7, no elevation. The live run installs a package of its own into a temporary folder with a test task and a
    data root of its own (`<tmp>\data`, AD-17), a `config\` of its own and one `web` tile of its own, so it never touches the install, the config,
    the profiles, the log or the apps.json of the user. `<tmp>` is `<LocalApplicationData>\Temp\ms-check-hotfix-<ts>-<pid>`, the task
    `MediaStation-Check-<same suffix>`, the version `0.0.0-check.<ts>`. The check never installs into `Programs\MediaStation`, never stops a process
    or a task that is not its own, never changes a certificate or an Edge policy, and never opens the real Netflix. Every step writes a record to steps.jsonl.
      0. Preflight: foreground.lock free, the instance mutex `Local\MediaStation.SingleInstance` free, no MediaStation.exe, Edge installed, port 9232
         free and not a cdpPort of the user's apps.json; otherwise `VERDICT could not run: <reason>` (exit 2) before anything is built.
      1. `tools/package.ps1 -Version 0.0.0-check.<ts>`.
      2. `tools/install.ps1 -Package ... -InstallRoot <tmp>\install -DataRoot <tmp>\data -TaskName ...`.
      3. `<tmp>\data\config` with one tile `{type: web, id: hotfix-check-web, service: hotfix-check, browser: edge, cdpPort: 9232}`; its driver manifest
         in `<versionDir>\page\drivers\hotfix-check` has the start page `https://hotfix-check.mediastation.invalid/`. Before the task starts the check
         starts a browser of its own on about:blank and an interceptor that answers the held document request with tools/fixtures/hotfix-standin.html.
      4. The task starts the supervisor and its child. The child adopts the browser (`appAdopted`), the page says `pageHello` with `driverVersion` 0.0.0.
      5. Facts before: the folders of `<tmp>\install`, the hash of MediaStation.exe, the pids of the supervisor and the child.
         Then the hotfix: `page\drivers\hotfix-check\manifest.json` gets `driverVersion` `0.0.0-hotfix.<ts>`, and `page\runtime.js` gets one line that adds
         `+runtime.<ts>` to the `driverVersion` of the page config. Each file is written beside the old one and moved over it.
      6. Restart: the same path as the AppMenu: long OK on the tile, OK on the first item ("Restart"). The restart is tried once more after 3 s when the first
         one is ignored or no `appStateChanged background>stopping` comes in 10 s.
      7. The log is scored (`Get-HotfixRunProblems`): `background>stopping {cause: RestartApp}`, a new `appLaunch`, `cdpConnected` with the new manifest
         version, `pageHello` with `0.0.0-hotfix.<ts>+runtime.<ts>` within 60 s, `starting>foreground`, no `start`, `stop` or supervisor entry after the
         restart, no `warn` outside the list; the facts after are the facts before (the same version folder, the same exe hash, the same supervisor and child pids, both alive).
         After the restart the start page of the stand-in cannot be reached (the new browser is not intercepted, AD-13 "Bez wyscigu"), so one
         `pageNavigateFailed` is allowed; the page runtime runs on the error page too, so the `hello` comes from there.
      8. `finally`: the task is unregistered, the interceptor is stopped by its pid, the processes of `<tmp>` are killed and nothing else, the log is
         copied to the evidence, `<tmp>` is removed, the user's log has no `start` entry of a pid of the check, the hash of the user's `config\` is the
         same, `Programs\MediaStation` was not created by the check, and the certificate stores and the Edge policies are as before.
    The physical remote and the real Netflix after a hotfix are not applicable here (the user's batch acceptance on UM760). The verdict says so.

    Evidence goes to `%LOCALAPPDATA%\MediaStation\logs\hotfix-driver-evidence-<ts>` (`steps.jsonl`, `package-output.txt`, `install-output.txt`,
    `fetch-holds.jsonl`, `check-data-logs\`).

    -SelfTest needs no app, task, browser or account: the scoring runs on `tools/fixtures/check-hotfix-driver.fixture.jsonl` and short mutations of it
    (exactly one problem each), and `Get-HotfixedRuntime` on two small scripts. Every case prints one `CASE PASS <case>` or `CASE FAIL <case>` line
    (`Write-CaseResult`, AD-20). Two more cases run this script as a child of the same edition on a `foreground.lock` that this process holds, and check the
    verdict and the STEP lines.

    Exit code: 0 = PASS, 1 = FAIL, 2 = could not run (reason in the verdict).

    Steps (AD-22): `$Steps` is the list 0 to 8 above, and a live run prints one `STEP <id> <result> [<reason>]` line for each of them at its end (`Write-RunSteps`,
    after the cleanup and before the blank line, `Evidence:` and `VERDICT`). The result of a step is the one that its `Complete-Step` recorded: PASS without a problem,
    FAIL with one. A step that began and has no result (the run stopped in it, `run aborted`) is FAIL. A step that did not begin is FAIL. When the run
    stops before step 0 ends, every step is COULD-NOT-RUN with the reason `lock` (foreground.lock held) or `busy` (the instance mutex, a MediaStation.exe, port 9232 or a cdpPort of the user's apps.json),
    and FAIL when no reason fits; NOT-APPLICABLE with the reason `no-hardware:edge` when Edge is not installed (ticket 6.23).

.PARAMETER SelfTest
    Runs the self-test and exits.

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock (default 30).

.PARAMETER LogsDir
    The log folder of the user's data root: the evidence goes there and the check asserts that it wrote nothing to it.

.PARAMETER EvidenceDir
    Evidence folder (default: <LogsDir>\hotfix-driver-evidence-<ts>).

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-hotfix-driver.ps1
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-hotfix-driver.ps1 -SelfTest
#>
param(
    [switch]$SelfTest,
    [ValidateRange(0, 1440)][int]$LockWaitMinutes = 30,
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$LockPath = (Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'),
    [string]$EvidenceDir = '',
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$Steps = @('0', '1', '2', '3', '4', '5', '6', '7', '8')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step that ended (PASS or FAIL), and the steps that began.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)

$MutexName = 'Local\MediaStation.SingleInstance'
$DataFolders = @('config', 'data', 'profiles', 'logs')
$AppId = 'hotfix-check-web'
$Service = 'hotfix-check'
$Port = 9232
$OldDriverVersion = '0.0.0'
$utf8 = New-Object System.Text.UTF8Encoding $false

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Results: step -> PASS or FAIL of a step that ended. -Begun: the steps that began. A step in -Results has that result. A step in -Begun with no result
    # is FAIL (the run stopped in it). Any other step has the result that goes with -Reason (Get-StepReasonResult: COULD-NOT-RUN lock or busy, NOT-APPLICABLE no-hardware:edge), and FAIL when there is no -Reason.
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results = $null,
        [System.Collections.Generic.HashSet[string]]$Begun = $null,
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) {
        $why[$id] = ''
        if ($null -ne $Results -and $Results.ContainsKey($id)) { $result[$id] = $Results[$id] }
        elseif ($null -ne $Begun -and $Begun.Contains($id)) { $result[$id] = 'FAIL' }
        elseif ((Get-StepReasonResult -Reason $Reason).Length -gt 0) { $result[$id] = Get-StepReasonResult -Reason $Reason; $why[$id] = $Reason }
        else { $result[$id] = 'FAIL' }
    }
    Write-StepResult -Id '0' -Result $result['0'] -Reason $why['0'] -Ledger $Ledger
    Write-StepResult -Id '1' -Result $result['1'] -Reason $why['1'] -Ledger $Ledger
    Write-StepResult -Id '2' -Result $result['2'] -Reason $why['2'] -Ledger $Ledger
    Write-StepResult -Id '3' -Result $result['3'] -Reason $why['3'] -Ledger $Ledger
    Write-StepResult -Id '4' -Result $result['4'] -Reason $why['4'] -Ledger $Ledger
    Write-StepResult -Id '5' -Result $result['5'] -Reason $why['5'] -Ledger $Ledger
    Write-StepResult -Id '6' -Result $result['6'] -Reason $why['6'] -Ledger $Ledger
    Write-StepResult -Id '7' -Result $result['7'] -Reason $why['7'] -Ledger $Ledger
    Write-StepResult -Id '8' -Result $result['8'] -Reason $why['8'] -Ledger $Ledger
}

function Stop-CouldNotRun {
    # Every "could not run" before step 0 ends here: the STEP lines (the result of -StepReason: COULD-NOT-RUN lock or busy, NOT-APPLICABLE no-hardware:edge, else FAIL), then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '')
    Write-RunSteps -Reason $StepReason -Ledger $stepLedger
    Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow
    exit 2
}

# --- Scoring: pure functions, shared by the live run and -SelfTest ---

function Get-HotfixedRuntime {
    # The text of page\runtime.js with one line that adds -Marker (for example `+runtime.20261126`) to the `driverVersion` of the page config. The bundle
    # is wrapped by the host as `(function (__msPageConfig) {<file>})(...)`, so the parameter can be assigned before `start(__msPageConfig, window)` runs.
    # The line goes after a leading `"use strict";` (and the `//` comment lines before it) when the file has one, else at the start.
    param([string]$Content, [string]$Marker)
    $escaped = $Marker.Replace('\', '\\').Replace('"', '\"')
    $line = '__msPageConfig = Object.assign({}, __msPageConfig, { driverVersion: __msPageConfig.driverVersion + "' + $escaped + '" });'
    $match = [regex]::Match($Content, '^(?:[ \t]*//[^\n]*\n)*\s*(?:"use strict"|''use strict'');?[ \t]*\r?\n')
    if ($match.Success) { return $Content.Substring(0, $match.Length) + $line + "`n" + $Content.Substring($match.Length) }
    return $line + "`n" + $Content
}

# The start page of the stand-in is on a `.invalid` host and the restarted browser is not intercepted, so its navigation fails. The text depends on the network of the
# machine: no DNS answer, no network at all or a proxy that refuses the host. Any of the three is the expected failure; a refused connection or a timeout is not.
$NavigateErrors = @('net::ERR_NAME_NOT_RESOLVED', 'net::ERR_INTERNET_DISCONNECTED', 'net::ERR_PROXY_CONNECTION_FAILED')

function Get-StateStep {
    # `from>to` of an appStateChanged entry in lower case (the log has camelCase names, an older writer had PascalCase).
    param([object]$Entry)
    return ('{0}>{1}' -f $Entry.data.from, $Entry.data.to).ToLowerInvariant()
}

function Get-HotfixRunProblems {
    # The rule for the log of the live run. -Entries are all entries of the check's data root in order; -Facts holds AppId, Mark (the time just before the
    # first Restart key), OldDriverVersion, ManifestVersion, ExpectedHelloVersion, Version, OldRootPid, and Before and After (VersionDirs, ExeHash,
    # SupervisorPid, ChildPid, SupervisorAlive, ChildAlive). Pure: every problem is one line.
    param([object[]]$Entries, [object]$Facts)
    $problems = New-Object System.Collections.Generic.List[string]
    $appId = [string]$Facts.AppId
    $mark = [DateTimeOffset]$Facts.Mark
    $before = New-Object System.Collections.Generic.List[object]
    $after = New-Object System.Collections.Generic.List[object]
    foreach ($entry in @($Entries)) {
        if ((ConvertTo-UtcOffset $entry.ts) -lt $mark) { $before.Add($entry) } else { $after.Add($entry) }
    }
    $tile = { param($e) [string]$e.data.appId -ceq $appId }

    if (@($before | Where-Object { $_.msg -ceq 'pageHello' -and (& $tile $_) -and [string]$_.data.driverVersion -ceq [string]$Facts.OldDriverVersion }).Count -lt 1) {
        $problems.Add("no pageHello with driverVersion '$($Facts.OldDriverVersion)' before the restart (the first start of the tile did not show the old driver)")
    }

    # The restart goes through the Orchestrator as a stop.
    $stopping = @($after | Where-Object { $_.msg -ceq 'appStateChanged' -and (& $tile $_) -and (Get-StateStep $_) -ceq 'background>stopping' })
    if ($stopping.Count -ne 1) { $problems.Add("$($stopping.Count) appStateChanged background>stopping entries after the restart key, expected 1") }
    elseif ([string]$stopping[0].data.cause -cne 'RestartApp') { $problems.Add("background>stopping cause '$($stopping[0].data.cause)', expected RestartApp") }
    if (@($after | Where-Object { $_.msg -ceq 'appStateChanged' -and (& $tile $_) -and (Get-StateStep $_) -ceq 'starting>foreground' }).Count -lt 1) { $problems.Add('no appStateChanged starting>foreground after the restart key') }

    # A new browser from the files on disk.
    $launches = @($after | Where-Object { $_.msg -ceq 'appLaunch' -and (& $tile $_) })
    if ($launches.Count -ne 1) { $problems.Add("$($launches.Count) appLaunch entries after the restart key, expected 1") }
    elseif ($null -ne $Facts.OldRootPid -and [int]$launches[0].data.pid -eq [int]$Facts.OldRootPid) { $problems.Add("appLaunch pid $($launches[0].data.pid) is the old browser root, the browser was not started again") }
    $connected = @($after | Where-Object { $_.msg -ceq 'cdpConnected' -and (& $tile $_) })
    if ($connected.Count -ne 1) { $problems.Add("$($connected.Count) cdpConnected entries after the restart key, expected 1") }
    elseif ([string]$connected[0].data.driverVersion -cne [string]$Facts.ManifestVersion) { $problems.Add("cdpConnected driverVersion '$($connected[0].data.driverVersion)', expected '$($Facts.ManifestVersion)' (the manifest of the hotfix)") }

    # The hello of the new document carries the marker of both files.
    $hellos = @($after | Where-Object { $_.msg -ceq 'pageHello' -and (& $tile $_) })
    $marked = @($hellos | Where-Object { [string]$_.data.driverVersion -ceq [string]$Facts.ExpectedHelloVersion })
    if ($hellos.Count -eq 0) { $problems.Add('no pageHello with the hotfix marker within 60 s of the restart key') }
    elseif ($marked.Count -eq 0) { $problems.Add("pageHello after the restart carries driverVersion '$($hellos[-1].data.driverVersion)', expected '$($Facts.ExpectedHelloVersion)'") }
    else {
        # From the stop that the restart started (a retry of the key, or a slow menu, must not eat the budget); without that entry, from the key.
        $from = if ($stopping.Count -ge 1) { ConvertTo-UtcOffset $stopping[0].ts } else { $mark }
        $seconds = ((ConvertTo-UtcOffset $marked[0].ts) - $from).TotalSeconds
        if ($seconds -gt 60) { $problems.Add("the first pageHello with the marker came $([int]$seconds) s after the restart, expected within 60 s") }
    }

    # Nothing of the supervisor or the process moved.
    $forbiddenNames = @('start', 'stop', 'supervisorChildExited', 'superviseChildExited', 'superviseChildStarted', 'mutexUnavailable', 'instanceRejected', 'mutexAbandoned')
    foreach ($name in $forbiddenNames) {
        $count = @($after | Where-Object { $_.msg -ceq $name }).Count
        if ($count -gt 0) { $problems.Add("$count '$name' entries after the restart key, expected none (the hotfix needs no new process)") }
    }

    # Warnings: appIconMissing; one pageNavigateFailed after the restart (the stand-in page cannot be reached again); RestartApp ignored once (the retry).
    $navigateAfter = 0
    $ignored = 0
    foreach ($entry in @($Entries)) {
        if (@('warn', 'error') -notcontains [string]$entry.level) { continue }
        # A forbidden message is already a problem of its own above.
        if ($forbiddenNames -ccontains [string]$entry.msg -and (ConvertTo-UtcOffset $entry.ts) -ge $mark) { continue }
        $isAfter = (ConvertTo-UtcOffset $entry.ts) -ge $mark
        $msg = [string]$entry.msg
        if ($msg -ceq 'appIconMissing') { continue }
        if ($msg -ceq 'pageNavigateFailed' -and $isAfter -and $NavigateErrors -ccontains [string]$entry.data.errorText) { $navigateAfter++; continue }
        if ($msg -ceq 'intentIgnored' -and $isAfter -and [string]$entry.data.intent -ceq 'RestartApp') { $ignored++; continue }
        $problems.Add("$($entry.level) entry '$msg' is not on the list of the run")
    }
    if ($navigateAfter -gt 1) { $problems.Add("$navigateAfter pageNavigateFailed entries after the restart key, expected at most 1") }
    if ($ignored -gt 1) { $problems.Add("$ignored intentIgnored entries for RestartApp, expected at most 1 (one retry)") }

    # The facts: the same install, the same processes.
    $factsBefore = $Facts.Before
    $factsAfter = $Facts.After
    if ((@($factsBefore.VersionDirs | Sort-Object) -join '|') -cne [string]$Facts.Version) { $problems.Add("the install folders before the hotfix are [$(@($factsBefore.VersionDirs) -join ', ')], expected only '$($Facts.Version)'") }
    if ((@($factsAfter.VersionDirs | Sort-Object) -join '|') -cne (@($factsBefore.VersionDirs | Sort-Object) -join '|')) { $problems.Add("the install folders changed: before [$(@($factsBefore.VersionDirs) -join ', ')], after [$(@($factsAfter.VersionDirs) -join ', ')]") }
    if ([string]$factsAfter.ExeHash -cne [string]$factsBefore.ExeHash) { $problems.Add("MediaStation.exe changed: hash $($factsBefore.ExeHash) before, $($factsAfter.ExeHash) after") }
    if ([int]$factsAfter.SupervisorPid -ne [int]$factsBefore.SupervisorPid) { $problems.Add("the supervisor pid changed from $($factsBefore.SupervisorPid) to $($factsAfter.SupervisorPid)") }
    elseif (-not $factsAfter.SupervisorAlive) { $problems.Add("the supervisor $($factsAfter.SupervisorPid) is not alive after the restart") }
    if ([int]$factsAfter.ChildPid -ne [int]$factsBefore.ChildPid) { $problems.Add("the child pid changed from $($factsBefore.ChildPid) to $($factsAfter.ChildPid)") }
    elseif (-not $factsAfter.ChildAlive) { $problems.Add("the child $($factsAfter.ChildPid) is not alive after the restart") }
    return $problems.ToArray()
}

# --- Self-test ---

function Invoke-SelfTest {
    $failed = New-Object System.Collections.Generic.List[string]
    $script:caseNo = 0
    # One ledger for the run: a case name cannot be printed twice (Write-CaseResult throws).
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        $script:caseNo++
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger } else { Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger; $failed.Add($Name) }
    }
    function Assert-One {
        param([string]$Name, [object[]]$Problems, [string]$Needle)
        Assert-Case $Name ($Problems.Count -eq 1 -and $Problems[0] -like "*$Needle*") "got $($Problems.Count): $($Problems -join ' | ')"
    }

    $fixture = Join-Path $PSScriptRoot 'fixtures\check-hotfix-driver.fixture.jsonl'
    $lines = [string[]]@(Get-Content -LiteralPath $fixture -Encoding UTF8 | Where-Object { $_.Trim().Length -gt 0 })
    $goodFacts = {
        [pscustomobject]@{
            AppId = $AppId
            Mark = [DateTimeOffset]::Parse('2026-11-26T12:01:00Z')
            OldDriverVersion = $OldDriverVersion
            ManifestVersion = '0.0.0-hotfix.20261126120000'
            ExpectedHelloVersion = '0.0.0-hotfix.20261126120000+runtime.20261126120000'
            Version = '0.0.0-check.20261126115900'
            OldRootPid = 6000
            Before = [pscustomobject]@{ VersionDirs = @('0.0.0-check.20261126115900'); ExeHash = 'AA11'; SupervisorPid = 5000; ChildPid = 5100; SupervisorAlive = $true; ChildAlive = $true }
            After = [pscustomobject]@{ VersionDirs = @('0.0.0-check.20261126115900'); ExeHash = 'AA11'; SupervisorPid = 5000; ChildPid = 5100; SupervisorAlive = $true; ChildAlive = $true }
        }
    }
    function Score { param([string[]]$Lines, [object]$Facts = $null) if ($null -eq $Facts) { $Facts = & $goodFacts } return @(Get-HotfixRunProblems -Entries (ConvertTo-Entries $Lines) -Facts $Facts) }
    function Drop { param([string[]]$Lines, [string]$Needle) return [string[]]@($Lines | Where-Object { $_ -notlike "*$Needle*" }) }
    function MutateLine {
        param([string[]]$Lines, [string]$Match, [string]$Old, [string]$New)
        $hit = @($Lines | Where-Object { $_.Contains($Match) -and $_.Contains($Old) })
        if ($hit.Count -lt 1) { throw "mutation anchor not found: $Match / $Old" }
        return [string[]]@($Lines | ForEach-Object { if ($_.Contains($Match) -and $_.Contains($Old)) { $_.Replace($Old, $New) } else { $_ } })
    }
    function WithFacts { param([scriptblock]$Change) $facts = & $goodFacts; & $Change $facts; return $facts }

    # The model run: no problem.
    $base = @(Score $lines)
    Assert-Case 'model run: no problem' ($base.Count -eq 0) ($base -join ' | ')

    # Mutations: exactly one problem each.
    Assert-One 'mutation: the old driverVersion in the hello after the restart' @(Score (MutateLine $lines '"pageHello"' '0.0.0-hotfix.20261126120000+runtime.20261126120000' '0.0.0')) 'carries driverVersion'
    Assert-One 'mutation: only the manifest marker in the hello (the runtime file was not read)' @(Score (MutateLine $lines '"pageHello"' '+runtime.20261126120000' '')) 'carries driverVersion'
    Assert-One 'mutation: no hello after the restart' @(Score (Drop $lines '0.0.0-hotfix.20261126120000+runtime')) 'no pageHello with the hotfix marker'
    Assert-One 'mutation: no hello before the restart' @(Score (Drop $lines '"driverVersion":"0.0.0","webdriver"')) 'before the restart'
    Assert-One 'mutation: a new start entry' @(Score ($lines + '{"ts":"2026-11-26T12:01:20.000Z","level":"info","src":"app","msg":"start","data":{"version":"0.0.0-check.20261126115900","pid":7000,"args":[]}}')) "'start'"
    Assert-One 'mutation: the supervisor logs a child exit' @(Score ($lines + '{"ts":"2026-11-26T12:01:21.000Z","level":"warn","src":"supervise","msg":"supervisorChildExited","data":{"pid":5100,"exitCode":-1,"attempt":1,"restartInMs":1000}}')) "supervisorChildExited' entries"
    Assert-One 'mutation: another supervisor pid' @(Score $lines (WithFacts { param($f) $f.After.SupervisorPid = 5001 })) 'supervisor pid changed'
    Assert-One 'mutation: another child pid' @(Score $lines (WithFacts { param($f) $f.After.ChildPid = 5101 })) 'child pid changed'
    Assert-One 'mutation: the supervisor is not alive' @(Score $lines (WithFacts { param($f) $f.After.SupervisorAlive = $false })) 'not alive'
    Assert-One 'mutation: another exe hash' @(Score $lines (WithFacts { param($f) $f.After.ExeHash = 'BB22' })) 'MediaStation.exe changed'
    Assert-One 'mutation: a second version folder' @(Score $lines (WithFacts { param($f) $f.After.VersionDirs = @('0.0.0-check.20261126115900', '0.0.1') })) 'install folders changed'
    Assert-One 'mutation: no background>stopping with RestartApp' @(Score (Drop $lines '"to":"stopping"')) 'background>stopping'
    Assert-One 'mutation: stopping with another cause' @(Score (MutateLine $lines '"to":"stopping"' 'RestartApp' 'CloseApp')) 'RestartApp'
    Assert-One 'mutation: no starting>foreground' @(Score (Drop $lines '"to":"foreground","cause":"CommandCompleted"')) 'starting>foreground'
    Assert-One 'mutation: no new appLaunch' @(Score (Drop $lines '"msg":"appLaunch"')) 'appLaunch'
    Assert-One 'mutation: no cdpConnected after the restart' @(Score (Drop $lines '"driverVersion":"0.0.0-hotfix.20261126120000","browserVersion"')) 'cdpConnected entries'
    Assert-One 'mutation: cdpConnected with the old manifest version' @(Score (MutateLine $lines '"url":"https://hotfix-check.mediastation.invalid/","driverVersion":"0.0.0-hotfix' '0.0.0-hotfix.20261126120000' '0.0.0')) 'cdpConnected driverVersion'
    Assert-One 'mutation: an unexpected warn' @(Score ($lines + '{"ts":"2026-11-26T12:01:30.000Z","level":"warn","src":"browser","msg":"cdpLost","data":{"appId":"hotfix-check-web"}}')) "'cdpLost'"
    $navigate = '{"ts":"2026-11-26T12:01:12.500Z","level":"warn","src":"browser","msg":"pageNavigateFailed","data":{"appId":"hotfix-check-web","url":"https://hotfix-check.mediastation.invalid/","errorText":"net::ERR_NAME_NOT_RESOLVED"}}'
    Assert-One 'mutation: two pageNavigateFailed' @(Score ($lines + $navigate)) 'pageNavigateFailed'
    Assert-One 'mutation: another errorText of pageNavigateFailed' @(Score (MutateLine $lines '"msg":"pageNavigateFailed"' 'net::ERR_NAME_NOT_RESOLVED' 'net::ERR_CONNECTION_REFUSED')) 'not on the list'
    Assert-Case 'an offline machine: pageNavigateFailed with ERR_INTERNET_DISCONNECTED is on the list' (@(Score (MutateLine $lines '"msg":"pageNavigateFailed"' 'net::ERR_NAME_NOT_RESOLVED' 'net::ERR_INTERNET_DISCONNECTED')).Count -eq 0)
    Assert-One 'mutation: appLaunch with the pid of the old browser root' @(Score (MutateLine $lines '"msg":"appLaunch"' '"pid":6100' '"pid":6000')) 'old browser root'
    Assert-One 'mutation: a second install folder before the hotfix' @(Score $lines (WithFacts { param($f) $f.Before.VersionDirs = @('0.0.0-check.20261126115900', '0.0.1'); $f.After.VersionDirs = @('0.0.0-check.20261126115900', '0.0.1') })) 'install folders before the hotfix'
    Assert-One 'mutation: pageNavigateFailed before the restart' @(Score ($lines + $navigate.Replace('2026-11-26T12:01:12.500Z', '2026-11-26T12:00:30.000Z'))) 'not on the list'
    Assert-One 'mutation: the hello comes after 60 s' @(Score (MutateLine $lines '+runtime.20261126120000"' '2026-11-26T12:01:13.000Z' '2026-11-26T12:02:30.000Z')) 'within 60 s'
    $ignoredEntry = '{"ts":"2026-11-26T12:01:04.000Z","level":"warn","src":"orchestrator","msg":"intentIgnored","data":{"intent":"RestartApp","appId":"hotfix-check-web","reason":"stan Starting nie pozwala na zatrzymanie"}}'
    Assert-Case 'one ignored RestartApp (the retry) is allowed' (@(Score ($lines + $ignoredEntry)).Count -eq 0)
    Assert-One 'mutation: two ignored RestartApp' @(Score ($lines + $ignoredEntry + $ignoredEntry.Replace('12:01:04.000Z', '12:01:05.000Z'))) 'intentIgnored'
    Assert-One 'mutation: another intent ignored' @(Score ($lines + $ignoredEntry.Replace('RestartApp', 'CloseApp'))) "'intentIgnored'"

    # Get-HotfixedRuntime: with and without a leading "use strict".
    $withStrict = "`"use strict`";`n(() => {`n  start(__msPageConfig, window);`n})();`n"
    $hotfixed = Get-HotfixedRuntime -Content $withStrict -Marker '+runtime.7'
    Assert-Case 'hotfixed runtime: the line comes after "use strict"' ($hotfixed.StartsWith("`"use strict`";`n__msPageConfig = Object.assign({}, __msPageConfig, { driverVersion: __msPageConfig.driverVersion + `"+runtime.7`" });`n(() => {")) $hotfixed
    Assert-Case 'hotfixed runtime: the rest of the file is as it was' ($hotfixed.EndsWith("(() => {`n  start(__msPageConfig, window);`n})();`n") -and ([regex]::Matches($hotfixed, 'runtime\.7')).Count -eq 1)
    $bundleHead = Get-HotfixedRuntime -Content "// MediaStation PageRuntime (esbuild IIFE, AD-6)`n`"use strict`";`n(() => {})();`n" -Marker '+runtime.6'
    Assert-Case 'hotfixed runtime: a comment line before "use strict" stays first (the bundle of build:page)' ($bundleHead.StartsWith("// MediaStation PageRuntime (esbuild IIFE, AD-6)`n`"use strict`";`n__msPageConfig = Object.assign(")) $bundleHead
    $plain = Get-HotfixedRuntime -Content "(() => {})();`n" -Marker '+runtime.8'
    Assert-Case 'hotfixed runtime: with no "use strict" the line is first' ($plain.StartsWith('__msPageConfig = Object.assign(') -and $plain.EndsWith("(() => {})();`n"))
    $crlf = Get-HotfixedRuntime -Content "`"use strict`";`r`nrest();`r`n" -Marker '+runtime.9'
    Assert-Case 'hotfixed runtime: a CRLF file keeps the first line' ($crlf.StartsWith("`"use strict`";`r`n__msPageConfig") -and $crlf.EndsWith("rest();`r`n"))
    $quoted = Get-HotfixedRuntime -Content 'x();' -Marker '+a"b\c'
    Assert-Case 'hotfixed runtime: a quote and a backslash in the marker are escaped' ($quoted.Contains('"+a\"b\\c"'))

    # What the run shares with the module: the preflight and the install.json rule.
    Assert-Case 'preflight: the mutex held' ((Get-PreflightReason -MutexExists $true -Processes @() -TempRoot 'C:\t') -like '*mutex*')
    Assert-Case 'preflight: a MediaStation.exe of the user' ((Get-PreflightReason -MutexExists $false -Processes @([pscustomobject]@{ ProcessId = 9; ExecutablePath = 'C:\Users\u\AppData\Local\Programs\MediaStation\1.0\MediaStation.exe' }) -TempRoot 'C:\t') -like '*already runs*')
    Assert-Case 'preflight: nothing runs' ((Get-PreflightReason -MutexExists $false -Processes @() -TempRoot 'C:\t') -eq '')
    Assert-Case 'isolation: the check shares no appId or port with the apps of the user' (@('netflix', 'chrome-test', 'moonlight-pc', 'plex') -cnotcontains $AppId -and @(9222, 9223, 9224, 9228, 9230, 9231, 9233, 9234, 9235, 9236, 9237, 9238, 9239) -notcontains $Port -and $Port -ge 9220 -and $Port -le 9239)
    Assert-Case 'the stand-in page of the fixtures exists and has its title' ((Test-Path -LiteralPath (Join-Path $PSScriptRoot 'fixtures\hotfix-standin.html')) -and (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'fixtures\hotfix-standin.html') -Raw).Contains('<title>hotfix stand-in</title>'))

    # Every command this script calls resolves: a function of its own, or one that the imported module exports, or a cmdlet. The live preflight is the
    # first code that calls some of them, and -SelfTest never reaches it (E2E attempt 1: Test-TcpPortListening was defined in the module but not exported).
    $selfAst = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$null, [ref]$null)
    $ownNames = @($selfAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true) | ForEach-Object { $_.Name })
    $called = @($selfAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true) | ForEach-Object { $_.GetCommandName() } | Where-Object { $_ } | Sort-Object -Unique)
    $unresolved = @($called | Where-Object { $ownNames -cnotcontains $_ -and $null -eq (Get-Command -Name $_ -ErrorAction SilentlyContinue) })
    Assert-Case 'every command the script calls resolves (own function, module export or cmdlet)' ($unresolved.Count -eq 0) ('not found: ' + ($unresolved -join ', '))

    # AD-22: the STEP lines of Write-RunSteps for the facts of a run, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    function Get-RunStepLines {
        param([string[]]$Pass = @(), [string[]]$Fail = @(), [string[]]$Begun = @(), [string]$Reason = '')
        $results = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Pass) { $results[$id] = 'PASS' }
        foreach ($id in $Fail) { $results[$id] = 'FAIL' }
        # Not `$begun`: a variable name has no case, so it would be the parameter $Begun.
        $begunSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Begun) { [void]$begunSet.Add($id) }
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        return @(& { Write-RunSteps -Results $results -Begun $begunSet -Reason $Reason -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
    }
    function Assert-StepLines {
        # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
        param([string]$Name, [string[]]$Lines, [string]$Default, [hashtable]$Tail = @{}, [bool]$InOrder = $true)
        $expected = @($Steps | ForEach-Object { if ($Tail.ContainsKey($_)) { "STEP $_ $($Tail[$_])" } else { "STEP $_ $Default" } })
        $problems = @(Get-StepLineProblems -Lines $Lines -Steps $Steps)
        Assert-Case $Name (($Lines -join "`n") -ceq ($expected -join "`n") -and $problems.Count -eq 0 -and $InOrder) "STEP lines [$($Lines -join ' | ')], expected [$($expected -join ' | ')], problems [$($problems -join ' | ')], before the VERDICT line $InOrder"
    }
    $all = @('0', '1', '2', '3', '4', '5', '6', '7', '8')
    Assert-StepLines 'steps: a full run' (Get-RunStepLines -Pass $all) 'PASS'
    Assert-StepLines 'steps: a problem in step 7' (Get-RunStepLines -Pass @('0', '1', '2', '3', '4', '5', '6', '8') -Fail @('7')) 'PASS' @{ '7' = 'FAIL' }
    Assert-StepLines 'steps: the first start failed' (Get-RunStepLines -Pass @('0', '1', '2', '3', '8') -Fail @('4') -Begun @('1', '2', '3', '4', '8')) 'FAIL' @{ '0' = 'PASS'; '1' = 'PASS'; '2' = 'PASS'; '3' = 'PASS'; '4' = 'FAIL'; '8' = 'PASS' }
    Assert-StepLines 'steps: run aborted in step 5' (Get-RunStepLines -Pass @('0', '1', '2', '3', '4', '8') -Begun @('1', '2', '3', '4', '5', '8')) 'PASS' @{ '5' = 'FAIL'; '6' = 'FAIL'; '7' = 'FAIL' }
    Assert-StepLines 'steps: a cleanup problem' (Get-RunStepLines -Pass @('0', '1', '2', '3', '4', '5', '6', '7') -Fail @('8')) 'PASS' @{ '8' = 'FAIL' }
    Assert-StepLines 'steps: lock' (Get-RunStepLines -Reason 'lock') 'COULD-NOT-RUN lock'
    Assert-StepLines 'steps: busy' (Get-RunStepLines -Reason 'busy') 'COULD-NOT-RUN busy'
    Assert-StepLines 'steps: no Edge' (Get-RunStepLines -Reason 'no-hardware:edge') 'NOT-APPLICABLE no-hardware:edge'
    Assert-StepLines 'steps: no step began and no reason fits' (Get-RunStepLines) 'FAIL'

    # AD-22: this script as a child of this edition on a foreground.lock that this process holds. The lock is the first step of the preflight and the run creates
    # nothing before it, so the child ends at once: exit 2, one VERDICT line, no logs and no evidence folder. The other preflight exits stay in-process
    # (the child would reject a real start of MediaStation or touch a port of this machine).
    $lockWork = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-hotfix-selftest-lock-' + [guid]::NewGuid().ToString('N'))
    try {
        [void](New-Item -ItemType Directory -Path $lockWork -Force)
        $lockFile = Join-Path $lockWork 'foreground.lock'
        [System.IO.File]::WriteAllText($lockFile, (@{ pid = $PID; startedAt = [DateTimeOffset]::UtcNow.ToString('o') } | ConvertTo-Json -Compress))
        $childOut = @()
        $childCode = -1
        $childNote = ''
        if ((Get-ForegroundLockState -Path $lockFile -OwnerPid 0) -cne 'held') { $childNote = 'the lock file is not held; the child was not started' }
        else {
            $edition = (Get-Process -Id $PID).Path
            $savedPreference = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            try {
                $childOut = @(& $edition -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Manual -LockPath $lockFile -LockWaitMinutes 0 -LogsDir (Join-Path $lockWork 'logs') -EvidenceDir (Join-Path $lockWork 'evidence') 2>&1 | ForEach-Object { [string]$_ })
                $childCode = $LASTEXITCODE
            }
            finally { $ErrorActionPreference = $savedPreference }
            $childNote = "exit $childCode, output [$($childOut -join ' | ')]"
        }
        $verdicts = @($childOut | Where-Object { $_.StartsWith('VERDICT ', [StringComparison]::Ordinal) })
        $stepLines = @($childOut | Where-Object { $_.StartsWith('STEP ', [StringComparison]::Ordinal) })
        $seenVerdict = $false
        $late = $false
        foreach ($line in $childOut) {
            if ($line.StartsWith('VERDICT ', [StringComparison]::Ordinal)) { $seenVerdict = $true }
            elseif ($seenVerdict -and $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { $late = $true }
        }
        $noFolders = -not (Test-Path -LiteralPath (Join-Path $lockWork 'evidence')) -and -not (Test-Path -LiteralPath (Join-Path $lockWork 'logs'))
        Assert-Case 'held foreground.lock' ($childCode -eq 2 -and $verdicts.Count -eq 1 -and $verdicts[0] -ceq 'VERDICT could not run: foreground.lock still held after 0 minutes' -and $noFolders) $(if ($childNote -like 'the lock file is not held*') { $childNote } else { "$childNote, evidence or logs folder left: $(-not $noFolders)" })
        if ($childNote -like 'the lock file is not held*') { Assert-Case 'steps: held foreground.lock' $false $childNote }
        else { Assert-StepLines 'steps: held foreground.lock' $stepLines 'COULD-NOT-RUN lock' @{} ($seenVerdict -and -not $late) }
    }
    finally { if (Test-Path -LiteralPath $lockWork) { Remove-Item -LiteralPath $lockWork -Recurse -Force -ErrorAction SilentlyContinue } }

    Write-Host ''
    if ($failed.Count -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1} cases" -f $failed.Count, $script:caseNo) -ForegroundColor Red; return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $script:caseNo) -ForegroundColor Green
    return 0
}

if ($SelfTest) { exit (Invoke-SelfTest) }

# --- Live run ---

$failures = New-Object System.Collections.Generic.List[string]
$stepRecord = New-StepRecord -Problems $failures
$stepResults = $stepRecord.Results
$stepsBegun = $stepRecord.Begun
$remarks = New-Object System.Collections.Generic.List[string]
$stamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$unique = "$stamp-$PID"
$localApp = [Environment]::GetFolderPath('LocalApplicationData')
$tmp = Join-Path $localApp "Temp\ms-check-hotfix-$unique"
$taskName = "MediaStation-Check-$unique"
$version = "0.0.0-check.$stamp"
$userDataRoot = Join-Path $localApp 'MediaStation'
$dataRoot = Join-Path $tmp 'data'
$checkLogsDir = Join-Path $dataRoot 'logs'
$installRoot = Join-Path $tmp 'install'
$versionDir = Join-Path $installRoot $version
$exePath = Join-Path $versionDir 'MediaStation.exe'
$user = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('hotfix-driver-evidence-' + $stamp) } else { $EvidenceDir }
$stepsJsonl = Join-Path $evidenceDir 'steps.jsonl'
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $stepsJsonl -LockPath $LockPath -LockWaitMinutes $LockWaitMinutes

function Get-TileEntries {
    # The entries of the tile after -Since (a time), as a plain array; -Msg filters by message name.
    param([DateTimeOffset]$Since, [string]$Msg)
    return @(Read-CheckLog -Folder $checkLogsDir | Where-Object { $_.msg -ceq $Msg -and [string]$_.data.appId -ceq $AppId -and (ConvertTo-UtcOffset $_.ts) -ge $Since })
}

function Get-InstallFacts {
    # What the hotfix must leave as it is: the folders of the install root, the hash of the exe, the pids of the supervisor and its child.
    param([int]$SupervisorPid, [int]$ChildPid)
    return [pscustomobject]@{
        VersionDirs = @(Get-ChildItem -LiteralPath $installRoot -Directory | ForEach-Object { $_.Name } | Sort-Object)
        ExeHash = (Get-FileHash -LiteralPath $exePath -Algorithm SHA256).Hash
        SupervisorPid = $SupervisorPid
        ChildPid = $ChildPid
        SupervisorAlive = ($null -ne (Get-Process -Id $SupervisorPid -ErrorAction SilentlyContinue))
        ChildAlive = ($null -ne (Get-Process -Id $ChildPid -ErrorAction SilentlyContinue))
    }
}

function Write-FileBeside {
    # Writes the new text next to the file and moves it over the old one, so a reader never sees half a file.
    param([string]$Path, [string]$Text)
    $next = $Path + '.hotfix-new'
    [System.IO.File]::WriteAllText($next, $Text, $utf8)
    Move-Item -LiteralPath $next -Destination $Path -Force
}

# --- Preflight (before anything is built) ---

$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }
$mutexProbe = $null
$mutexExists = [System.Threading.Mutex]::TryOpenExisting($MutexName, [ref]$mutexProbe)
if ($mutexExists) { $mutexProbe.Dispose() }
$running = @(Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe'")
$preflight = Get-PreflightReason -MutexExists $mutexExists -Processes $running -TempRoot $tmp
if ($preflight) { Stop-CouldNotRun $preflight -StepReason 'busy' }
$edgeExe = Get-CheckEdgeExe
if ($edgeExe.Length -eq 0) { Stop-CouldNotRun 'Edge is not installed' -StepReason 'no-hardware:edge' }
if (Test-TcpPortListening -Port $Port) { Stop-CouldNotRun "port $Port is busy" -StepReason 'busy' }
$configDir = Join-Path $userDataRoot 'config'
if (@(Get-UserCdpPorts -ConfigDir $configDir) -contains $Port) { Stop-CouldNotRun "port $Port is a cdpPort in the apps.json of the user" -StepReason 'busy' }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$board = Get-CimInstance Win32_BaseBoard
$system = Get-CimInstance Win32_ComputerSystem
$configHashBefore = Get-FolderHash -Folder $configDir
$userFoldersAbsent = @($DataFolders | Where-Object { -not (Test-Path -LiteralPath (Join-Path $userDataRoot $_)) })
$installRootExisted = Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation')
# What the check must leave as it found it (AD-13): no certificate and no Edge policy changes, read again in the cleanup.
$trustBefore = Get-TrustSnapshot
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '0 preflight'; status = 'pass'; computer = $env:COMPUTERNAME; board = $board.Product; model = $system.Model; version = $version; task = $taskName; tmp = $tmp; configHash = $configHashBefore; programsFolderExisted = $installRootExisted; userFoldersAbsent = $userFoldersAbsent })
Save-StepResult -Id '0'
Note ("machine {0} / {1} / {2}; version {3}; task {4}" -f $env:COMPUTERNAME, $board.Product, $system.Model, $version, $taskName)
$notBefore = [DateTimeOffset]::UtcNow.AddSeconds(-1)
$interceptor = $null
$taskRegistered = $false

try {
    [void](New-Item -ItemType Directory -Path $tmp -Force)

    # --- 1. Package ---
    Add-StepBegin -Id '1'
    $found = New-Found
    $pkgDir = Join-Path $tmp 'pkg'
    $pkg = Invoke-ToolScript (Join-Path $PSScriptRoot 'package.ps1') @('-Version', $version, '-OutDir', $pkgDir)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'package-output.txt'), [string[]]$pkg.Output, $utf8)
    $zip = Join-Path $pkgDir "MediaStation-$version-win-x64.zip"
    if ($pkg.ExitCode -ne 0) { $found.Add("package.ps1 exit $($pkg.ExitCode)") }
    elseif (-not (Test-Path -LiteralPath $zip)) { $found.Add("no zip at $zip") }
    Complete-Step -Failures $failures -Name '1 package' -Found $found -Detail $zip
    Save-StepResult -Id '1' -Found $found
    if ($found.Count -gt 0) { throw 'no package, the next steps cannot run' }

    # --- 2. Install into the data root of the check ---
    Add-StepBegin -Id '2'
    $found = New-Found
    $install = Invoke-ToolScript (Join-Path $PSScriptRoot 'install.ps1') @('-Package', $zip, '-InstallRoot', $installRoot, '-DataRoot', $dataRoot, '-TaskName', $taskName)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'install-output.txt'), [string[]]$install.Output, $utf8)
    $taskRegistered = $null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)
    if ($install.ExitCode -ne 0) { $found.Add("install.ps1 exit $($install.ExitCode)") }
    if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) { $found.Add("no $exePath") }
    foreach ($name in $DataFolders) {
        if (-not (Test-Path -LiteralPath (Join-Path $dataRoot $name) -PathType Container)) { $found.Add("no $name\ in the data root $dataRoot") }
        if ($userFoldersAbsent -contains $name -and (Test-Path -LiteralPath (Join-Path $userDataRoot $name))) { $found.Add("$name\ was created in the data of the user") }
    }
    foreach ($problem in (Get-InstallJsonProblems -Path (Join-Path $installRoot 'install.json') -DataRoot $dataRoot -TaskName $taskName)) { $found.Add($problem) }
    if (-not $taskRegistered) { $found.Add("the task $taskName is not registered") }
    else { foreach ($problem in (Get-TaskProblems -Facts (Get-TaskFacts -TaskName $taskName) -ExePath $exePath -VersionDir $versionDir -User $user)) { $found.Add($problem) } }
    Complete-Step -Failures $failures -Name '2 install' -Found $found -Detail $versionDir
    Save-StepResult -Id '2' -Found $found
    if ($found.Count -gt 0) { throw 'the install is not as the check needs it, the next steps cannot run' }

    # --- 3. The tile, its driver and the browser of the check ---
    Add-StepBegin -Id '3'
    $found = New-Found
    [void](Write-SlowPageDriver -AppDir $versionDir -Service $Service)
    $origin = Get-SlowPageOrigin -Service $Service
    $profile = Join-Path $dataRoot "profiles\$AppId"
    Write-CheckConfig -DataRoot $dataRoot -Apps @([ordered]@{ type = 'web'; id = $AppId; category = 'video'; title = 'Hotfix check page'; icon = 'hotfix-check-web.png'; service = $Service; browser = 'edge'; cdpPort = $Port })
    Set-CheckContext -LogsDir $checkLogsDir
    $inputConfig = Get-Content -LiteralPath (Join-Path $dataRoot 'config\input.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $longPressMs = if ($null -ne $inputConfig.timing -and $null -ne $inputConfig.timing.longPressMs) { [int]$inputConfig.timing.longPressMs } else { 600 }
    # The browser and its interceptor stand before the task starts: the child adopts a browser on about:blank and navigates it to the start page, which the
    # interceptor holds for 500 ms and answers with the stand-in page (AD-13 "Bez wyscigu"). It is the only page this interceptor handles.
    $browser = Start-CheckBrowser -EdgeExe $edgeExe -ProfileDir $profile -Port $Port -CheckFolder $tmp -UserConfigDir $configDir
    $holdsFile = Join-Path $evidenceDir 'fetch-holds.jsonl'
    $interceptor = Start-FetchInterceptor -Port $Port -Origin $origin -DelayMs 500 -ScriptDir (Join-Path $tmp 'fetch') -HoldsFile $holdsFile -ModulePath (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -BodyFile (Join-Path $PSScriptRoot 'fixtures\hotfix-standin.html')
    $oldRootPid = [int]$browser.rootPid
    Note ("browser pid {0}, root {1}, port {2}; interceptor pid {3}, origin {4}" -f $browser.pid, $oldRootPid, $Port, $interceptor.pid, $origin)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '3 browser'; browserPid = $browser.pid; rootPid = $oldRootPid; port = $Port; profile = $profile; interceptorPid = $interceptor.pid; origin = $origin })
    Complete-Step -Failures $failures -Name '3 tile and browser' -Found $found
    Save-StepResult -Id '3' -Found $found

    # --- 4. The first start: the child adopts the browser and the page says hello with the old driver ---
    Add-StepBegin -Id '4'
    $found = New-Found
    Note "Start-ScheduledTask $taskName"
    Start-ScheduledTask -TaskName $taskName
    $pair = $null
    $sPid = 0
    $cPid = 0
    if (-not (Wait-For -Seconds 60 -What 'the supervisor and its child' -Condition { $script:pair = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pair.Supervisor -and $null -ne $script:pair.Child })) { $found.Add('no supervisor with a child of the version folder within 60 s') }
    else {
        $sPid = [int]$pair.Supervisor.ProcessId
        $cPid = [int]$pair.Child.ProcessId
        Note "supervisor pid $sPid, child pid $cPid"
        $epoch = [DateTimeOffset]::UtcNow.AddMinutes(-10)
        if (-not (Wait-For -Seconds 60 -What 'appAdopted' -Condition { @(Get-TileEntries -Since $epoch -Msg 'appAdopted').Count -ge 1 })) { $found.Add('the child did not adopt the browser of the check within 60 s') }
        if (-not (Wait-For -Seconds 60 -What 'pageHello of the old driver' -Condition { @(Get-TileEntries -Since $epoch -Msg 'pageHello' | Where-Object { [string]$_.data.driverVersion -ceq $OldDriverVersion }).Count -ge 1 })) { $found.Add("no pageHello with driverVersion '$OldDriverVersion' within 60 s") }
        if (-not (Wait-For -Seconds 60 -What 'pageSessionReady' -Condition { @(Get-TileEntries -Since $epoch -Msg 'pageSessionReady').Count -ge 1 })) { $found.Add('no pageSessionReady within 60 s') }
        # The adoption entries after the session is ready can come a little later; the restart needs the tile in Background.
        if (-not (Wait-For -Seconds 15 -What 'the tile in background' -Condition { @(Get-TileEntries -Since $epoch -Msg 'appStateChanged' | Where-Object { [string]$_.data.to -ieq 'background' }).Count -ge 1 })) { $found.Add('the tile is not in background within 15 s of the page session') }
    }
    Complete-Step -Failures $failures -Name '4 first start (old driver)' -Found $found
    Save-StepResult -Id '4' -Found $found
    if ($found.Count -gt 0) { throw 'the first start did not reach the old driver, no hotfix to make' }

    # --- 5. Facts before, then the hotfix of the two files ---
    Add-StepBegin -Id '5'
    $found = New-Found
    $factsBefore = Get-InstallFacts -SupervisorPid $sPid -ChildPid $cPid
    $hotfixStamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
    $manifestVersion = "0.0.0-hotfix.$hotfixStamp"
    $runtimeMarker = "+runtime.$hotfixStamp"
    $expectedHello = $manifestVersion + $runtimeMarker
    $runtimePath = Join-Path $versionDir 'page\runtime.js'
    $manifestPath = Join-Path $versionDir "page\drivers\$Service\manifest.json"
    $backup = Join-Path $evidenceDir 'page-before-hotfix'
    [void](New-Item -ItemType Directory -Path $backup -Force)
    Copy-Item -LiteralPath $runtimePath -Destination (Join-Path $backup 'runtime.js') -Force
    Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $backup 'manifest.json') -Force
    $runtimeText = [System.IO.File]::ReadAllText($runtimePath, $utf8)
    if ($runtimeText.Length -eq 0) { throw 'page\runtime.js is empty, nothing to hotfix' }
    $manifest = [System.IO.File]::ReadAllText($manifestPath, $utf8) | ConvertFrom-Json
    $manifest.driverVersion = $manifestVersion
    Write-FileBeside -Path $runtimePath -Text (Get-HotfixedRuntime -Content $runtimeText -Marker $runtimeMarker)
    Write-FileBeside -Path $manifestPath -Text ($manifest | ConvertTo-Json -Depth 4)
    Note "hotfix written: manifest driverVersion $manifestVersion, runtime marker $runtimeMarker"
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '5 hotfix'; manifestVersion = $manifestVersion; runtimeMarker = $runtimeMarker; before = $factsBefore })
    Complete-Step -Failures $failures -Name '5 hotfix of page\' -Found $found
    Save-StepResult -Id '5' -Found $found

    # --- 6. Restart from the AppMenu: long OK on the tile, OK on the first item ---
    Add-StepBegin -Id '6'
    $found = New-Found
    $mark = [DateTimeOffset]::UtcNow
    $childProcess = Get-Process -Id $cPid
    $restarted = $false
    for ($attempt = 1; $attempt -le 2 -and -not $restarted; $attempt++) {
        if ($attempt -eq 2) { Note 'Restart did not start the stop; one more try after 3 s'; Start-Sleep -Seconds 3 }
        $actionsBefore = @(Read-CheckLog -Folder $checkLogsDir | Where-Object { $_.msg -ceq 'action' }).Count
        Send-ShellTileKey -App $childProcess -Vk 0x0D -Name 'long OK on the tile' -HoldMs ($longPressMs + 300)
        if (-not (Wait-For -Seconds 5 -What 'action ok long' -Condition { @(Read-CheckLog -Folder $checkLogsDir | Where-Object { $_.msg -ceq 'action' } | Select-Object -Skip $actionsBefore | Where-Object { [string]$_.data.kind -ceq 'ok' -and [string]$_.data.phase -ceq 'long' }).Count -ge 1 })) {
            Note 'no action {ok, long} within 5 s'
            continue
        }
        Send-AppMenuKey -Vk 0x0D -Name 'OK on Restart (the first item)'
        $restarted = Wait-For -Seconds 10 -What 'appStateChanged background>stopping' -Condition { @(Get-TileEntries -Since $mark -Msg 'appStateChanged' | Where-Object { ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -ceq 'background>stopping' }).Count -ge 1 }
    }
    if (-not $restarted) {
        $why = @(Read-CheckLog -Folder $checkLogsDir | Where-Object { $_.msg -ceq 'intentIgnored' -and (ConvertTo-UtcOffset $_.ts) -ge $mark } | ForEach-Object { [string]$_.data.reason })
        $found.Add("Restart did not reach background>stopping within 10 s of two tries (intentIgnored: [$($why -join '; ')])")
    }
    Complete-Step -Failures $failures -Name '6 Restart from the AppMenu' -Found $found
    Save-StepResult -Id '6' -Found $found

    # --- 7. The new document: the hello with the marker, then the score ---
    Add-StepBegin -Id '7'
    $found = New-Found
    $gotHello = Wait-For -Seconds 60 -What 'pageHello with the marker' -Condition { @(Get-TileEntries -Since $mark -Msg 'pageHello' | Where-Object { [string]$_.data.driverVersion -ceq $expectedHello }).Count -ge 1 }
    if (-not $gotHello) { Note 'no pageHello with the marker within 60 s' }
    [void](Wait-For -Seconds 15 -What 'starting>foreground' -Condition { @(Get-TileEntries -Since $mark -Msg 'appStateChanged' | Where-Object { ('{0}>{1}' -f $_.data.from, $_.data.to).ToLowerInvariant() -ceq 'starting>foreground' }).Count -ge 1 })
    Start-Sleep -Seconds 3
    $factsAfter = Get-InstallFacts -SupervisorPid $sPid -ChildPid $cPid
    $facts = [pscustomobject]@{ AppId = $AppId; Mark = $mark; OldDriverVersion = $OldDriverVersion; ManifestVersion = $manifestVersion; ExpectedHelloVersion = $expectedHello; Version = $version; OldRootPid = $oldRootPid; Before = $factsBefore; After = $factsAfter }
    foreach ($problem in (Get-HotfixRunProblems -Entries @(Read-CheckLog -Folder $checkLogsDir) -Facts $facts)) { $found.Add($problem) }
    $holds = @(Read-FetchHolds -HoldsFile $holdsFile)
    foreach ($problem in (Get-FetchHoldProblems -Holds $holds -Origin $origin -Expected 1 -MinHeldMs 400)) { $found.Add($problem) }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '7 evidence'; helloWithMarker = $gotHello; expectedHello = $expectedHello; after = $factsAfter; holds = $holds })
    Complete-Step -Failures $failures -Name '7 hotfix in place (log and facts)' -Found $found
    Save-StepResult -Id '7' -Found $found
    $remarks.Add("The physical remote (Action from InputHub through keybd_event) and the real Netflix after a hotfix: not applicable on this machine; they go to the user's batch acceptance on UM760")
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'physical remote and real Netflix'; status = 'notApplicable'; reason = "the physical remote and the real Netflix after a hotfix go to the user's batch acceptance on UM760" })
}
catch {
    $failures.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    # --- 8. Clean up: only what this run created ---
    Add-StepBegin -Id '8'
    $stepFound = New-Found
    $cleanupState = @{ CheckPids = @() }
    Invoke-RunCleanup -Actions @(
        {
            if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) {
                try { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false } catch { $stepFound.Add("could not remove the test task: $($_.Exception.Message)") }
            }
        },
        {
            # The interceptor is stopped by its own pid, nothing else.
            # A throw here would skip the rest of the cleanup, and a MediaStation.exe of the check would stay on the machine: so it is caught and reported.
            try {
                if ($null -ne $interceptor) { Stop-FetchInterceptor -InterceptorPid $interceptor.pid }
                if (-not (Stop-ProcessesUnder -Folder $tmp)) { $stepFound.Add('processes of the temporary folder are still running') }
            }
            catch { $stepFound.Add("the processes of the check could not be stopped: $($_.Exception.Message)") }
        },
        {
            try {
                $trust = Get-TrustProblems -Before $trustBefore -After (Get-TrustSnapshot)
                foreach ($problem in @($trust.Problems)) { $stepFound.Add($problem) }
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '8 trust'; problems = @($trust.Problems); notes = @($trust.Notes) })
            }
            catch { $stepFound.Add("the certificate stores and Edge policies could not be compared: $($_.Exception.Message)") }
        },
        {
            # The pids the data root of the check saw and its log, before that folder is removed.
            $cleanupState.CheckPids = @(Get-StartPids -LogsDir $checkLogsDir)
        },
        {
            try { if (Test-Path -LiteralPath $checkLogsDir) { Copy-Item -LiteralPath $checkLogsDir -Destination (Join-Path $evidenceDir 'check-data-logs') -Recurse -Force } } catch { Note "the log of the check could not be copied: $($_.Exception.Message)" }
        },
        {
            for ($try = 0; $try -lt 10 -and (Test-Path -LiteralPath $tmp); $try++) {
                try { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Seconds 1 }
            }
        },
        {
            if (Test-Path -LiteralPath $tmp) { Note "the temporary folder $tmp could not be removed"; $remarks.Add("The temporary folder $tmp could not be removed; delete it by hand") }
        },
        {
            if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) { $stepFound.Add('the test task is still registered') }
        },
        {
            if (@(Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe'" | Where-Object { Test-PathUnderFolder -Path $_.ExecutablePath -Folder $tmp }).Count -gt 0) { $stepFound.Add('a MediaStation.exe of the check is still running') }
        },
        {
            try { foreach ($problem in (Get-UserLogStartProblems -LogsDir $LogsDir -Since $notBefore -Pids $cleanupState.CheckPids)) { $stepFound.Add($problem) } }
            catch { $stepFound.Add("the log of the user could not be read after the run: $($_.Exception.Message)") }
        },
        {
            foreach ($name in $userFoldersAbsent) { if (Test-Path -LiteralPath (Join-Path $userDataRoot $name)) { $stepFound.Add("$name\ appeared in the data of the user") } }
        },
        {
            try {
                if ((Get-FolderHash -Folder $configDir) -cne $configHashBefore) { $stepFound.Add('the files of the config folder changed during the run') }
            }
            catch { $stepFound.Add("the config folder could not be hashed after the run: $($_.Exception.Message)") }
        },
        {
            if (-not $installRootExisted -and (Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation'))) { $stepFound.Add('Programs\MediaStation was created') }
        },
        {
            if (Test-TcpPortListening -Port $Port) { $stepFound.Add("port $Port still listens after the run") }
        }
    ) -OnProblem { param($Message) $stepFound.Add($Message) }
    Complete-Step -Failures $failures -Name '8 cleanup' -Found $stepFound
    Save-StepResult -Id '8' -Found $stepFound
}

Write-RunSteps -Results $stepResults -Begun $stepsBegun -Ledger $stepLedger
Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
foreach ($remark in $remarks) { Write-Host ('REMARK: ' + $remark) -ForegroundColor Yellow }
if ($failures.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $failures.Count) -ForegroundColor Red
    $failures | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}
Write-Host 'VERDICT PASS: a changed runtime.js and manifest in page\ of the installed version, and Restart from the AppMenu, gave a new pageHello with the marker of the hotfix; the version folder, the exe, the supervisor and the child were the same; nothing reached the log, the folders or the config of the user.' -ForegroundColor Green
exit 0
