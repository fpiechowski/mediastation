if ($MyInvocation.InvocationName -ne '.') { throw 'report.ps1 is dot-sourced by tools/live-run.ps1; run that script.' }

# The report part of tools/live-run.ps1 (ticket 6.8, AD-22, "Raport"): the verdict of a run, its exit code, report.json, run.jsonl, the run id, the retention of
# old run folders and one function for the whole pipeline. The functions that are pure run no process and write no file, so `tools/live-run.ps1 -SelfTest`
# runs every rule on artificial results. The script that dot-sources this file has already imported tools/MediaStation.Checks.psm1 (Add-Jsonl) and
# tools/live-run/plan.ps1 (the plan and the result of each item: this file keeps no copy of their rules). `$script:LiveRunBrokenRule` is declared in plan.ps1;
# here -BreakRule `verdict`, `retention`, `report`, `idle-before-first` and `idle-between` turn one rule wrong (test only). The idle check of the pipeline (ticket 6.11) uses the functions of
# tools/live-run/idle.ps1, which the script dot-sources after this file.
#
# The rules, from AD-22:
#   - The verdict: a `fail` gives `red` (exit 1); else a `could-not-run` gives `could-not-run` (exit 2); else `green` (exit 0). `not-applicable` and `excluded` never block.
#     The number of items does not matter: a run with no item is green.
#   - The last line of the standard output of the pipeline is `LIVE-RUN <verdict> <full path of report.json>`; no other line starts with `LIVE-RUN `. Messages go to
#     the error stream before that line; a caller that merges the two streams of a child process gets no order guarantee, so it reads the last line of stdout.
#   - Times are UTC, `yyyy-MM-ddTHH:mm:ss.fffZ`. Files are UTF-8 with no BOM; run.jsonl has `\n` line ends.
#   - The retention deletes only the folders directly in the report folder whose name is a run id and whose date (read from the name) is older than 90 days.
#   - The seams (the report folder, the clock, the machine, the SHA and the call of a check) are parameters: tests give a temp folder and a fake clock.

$script:LiveRunIdPattern = '^(\d{8}T\d{6}Z)-[0-9a-f]{6}\z'
$script:LiveRunRetentionDays = 90
$script:LiveRunUtf8 = New-Object System.Text.UTF8Encoding $false

function ConvertTo-LiveRunUtc {
    # Pure. A DateTime as UTC: a Utc time stays, a Local time is converted, an Unspecified time is read as UTC.
    param([datetime]$Time)
    if ($Time.Kind -eq [System.DateTimeKind]::Local) { return $Time.ToUniversalTime() }
    return [datetime]::SpecifyKind($Time, [System.DateTimeKind]::Utc)
}

function Format-LiveRunTime {
    # Pure. `yyyy-MM-ddTHH:mm:ss.fffZ` in UTC. The format is built with the invariant culture: the colon of a custom format is the time separator of a culture.
    param([datetime]$Time)
    return (ConvertTo-LiveRunUtc -Time $Time).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", [System.Globalization.CultureInfo]::InvariantCulture)
}

function Get-LiveRunVerdict {
    # Pure. The verdict of a run from the results of its items: `red` with one `fail`, else `could-not-run` with one `could-not-run`, else `green`.
    # `not-applicable` and `excluded` do not block, and a list with no item is green (AD-22).
    param([object[]]$Results = @())
    $failed = $false
    $notRun = $false
    # -BreakRule verdict-excluded: an `excluded` result blocks like a could-not-run.
    $green = if ($script:LiveRunBrokenRule -ceq 'verdict-excluded') { @('pass', 'not-applicable') } else { @('pass', 'not-applicable', 'excluded') }
    foreach ($result in $Results) {
        # A missing row is a producer fault: never green by silence.
        if ($null -eq $result) { $notRun = $true; continue }
        if ([string]$result.Result -ceq 'fail') { $failed = $true }
        # A result that is not one of the five of AD-22 is treated as a check that did not run: never green by silence.
        elseif ($green -cnotcontains [string]$result.Result) { $notRun = $true }
    }
    if ($failed) { return 'red' }
    # -BreakRule verdict: a could-not-run gives green.
    if ($notRun -and $script:LiveRunBrokenRule -cne 'verdict') { return 'could-not-run' }
    return 'green'
}

function Get-LiveRunExitCode {
    # Pure. The exit code of a verdict: green 0, red 1, could-not-run 2.
    param([string]$Verdict)
    switch -CaseSensitive ($Verdict) {
        'green' { return 0 }
        'red' { return 1 }
        'could-not-run' { return 2 }
        default { throw "live-run: the verdict '$Verdict' is not green, red or could-not-run" }
    }
}

function New-LiveRunId {
    # The id of a run: the start time in UTC (`yyyyMMddTHHmmssZ`), a dash and 6 lower-case hex digits. The folder of the run has this name.
    param([datetime]$Now)
    $time = (ConvertTo-LiveRunUtc -Time $Now).ToString("yyyyMMdd'T'HHmmss'Z'", [System.Globalization.CultureInfo]::InvariantCulture)
    $hex = '{0:x2}{1:x2}{2:x2}' -f (Get-Random -Maximum 256), (Get-Random -Maximum 256), (Get-Random -Maximum 256)
    return "$time-$hex"
}

function Test-LiveRunTriggerScope {
    # Pure. The pairs of AD-22: `epic` with `epic-<slug>`, `backlog` with `backlog`, `probe` and `measure` with no scope. Anything else is $false.
    param([string]$Trigger, [string]$Scope = '')
    $hasScope = -not [string]::IsNullOrEmpty($Scope)
    switch -CaseSensitive ($Trigger) {
        'epic' { return ($hasScope -and $Scope -cmatch '^epic-[a-z0-9]+(-[a-z0-9]+)*\z') }
        'backlog' { return ($hasScope -and $Scope -ceq 'backlog') }
        'probe' { return (-not $hasScope) }
        'measure' { return (-not $hasScope) }
        default { return $false }
    }
}

function New-LiveRunReport {
    # Pure. The report of a run as an ordered dictionary with exactly the fields of AD-22. An empty `reason` is $null. -Results are the objects of
    # Get-LiveRunItemResults. `items` is set as a value of the property, so one item is still an array in the JSON of Windows PowerShell 5.1.
    param([string]$RunId, [string]$Trigger, [string]$Scope = '', $Machine = $null, $Sha = $null, [string]$StartedAt, [string]$EndedAt, [string]$Verdict, [object[]]$Results = @())
    $items = New-Object System.Collections.Generic.List[object]
    foreach ($result in $Results) {
        $reason = if ([string]::IsNullOrEmpty([string]$result.Reason)) { $null } else { [string]$result.Reason }
        # An empty `mapStatus` is $null: the row `no-map-item` of L5 (a class that ran with no item in the map) has no status in the map.
        $mapStatus = if ([string]::IsNullOrEmpty([string]$result.MapStatus)) { $null } else { [string]$result.MapStatus }
        $items.Add([ordered]@{ id = [string]$result.Id; mapStatus = $mapStatus; result = [string]$result.Result; reason = $reason; evidence = [string]$result.Evidence })
    }
    $report = [ordered]@{
        schemaVersion = 1
        runId = $RunId
        trigger = $Trigger
        scope = $(if ([string]::IsNullOrEmpty($Scope)) { $null } else { $Scope })
    }
    # -BreakRule report: the field `machine` is missing.
    if ($script:LiveRunBrokenRule -cne 'report') {
        $report['machine'] = [ordered]@{
            computerName = $(if ($null -ne $Machine) { $Machine.computerName } else { $null })
            board = $(if ($null -ne $Machine) { $Machine.board } else { $null })
            model = $(if ($null -ne $Machine) { $Machine.model } else { $null })
        }
    }
    $report['sha'] = $(if ([string]::IsNullOrEmpty([string]$Sha)) { $null } else { [string]$Sha })
    $report['startedAt'] = $StartedAt
    $report['endedAt'] = $EndedAt
    $report['verdict'] = $Verdict
    $report['items'] = $items.ToArray()
    return $report
}

function Get-LiveRunExpiredRuns {
    # Pure. From a list of folder names, the names of the runs older than -Days at -Now: a name of the form of a run id with a real date (read from the name,
    # not from the dates of the files) and `Now - date` more than -Days days. Exactly -Days days stays. Any other name (`tree`, a bad date) is never returned.
    param([string[]]$Names = @(), [datetime]$Now, [int]$Days = $script:LiveRunRetentionDays)
    if ($script:LiveRunBrokenRule -ceq 'retention') { return @() }
    $nowUtc = ConvertTo-LiveRunUtc -Time $Now
    $expired = New-Object System.Collections.Generic.List[string]
    foreach ($name in $Names) {
        $match = [regex]::Match([string]$name, $script:LiveRunIdPattern)
        if (-not $match.Success) { continue }
        $started = [datetime]::MinValue
        $styles = [System.Globalization.DateTimeStyles]::AssumeUniversal -bor [System.Globalization.DateTimeStyles]::AdjustToUniversal
        if (-not [datetime]::TryParseExact($match.Groups[1].Value, "yyyyMMdd'T'HHmmss'Z'", [System.Globalization.CultureInfo]::InvariantCulture, $styles, [ref]$started)) { continue }
        if (($nowUtc - $started).TotalDays -gt $Days) { $expired.Add([string]$name) }
    }
    return $expired.ToArray()
}

function Format-LiveRunLine {
    # Pure. The last line of the output: `LIVE-RUN <verdict> <full path of report.json>`; with no report the path is `none`.
    param([string]$Verdict, [string]$Path = '')
    if (@('green', 'red', 'could-not-run') -cnotcontains $Verdict) { throw "live-run: the verdict '$Verdict' is not green, red or could-not-run" }
    $shown = if ([string]::IsNullOrEmpty($Path)) { 'none' } else { $Path }
    return "LIVE-RUN $Verdict $shown"
}

function Get-LiveRunTestPipelineRefusal {
    # The guard of -TestPipeline: the reason to refuse, or '' when it may run. The paths are compared as text; the only thing it reads is whether `tools\live-run.ps1` exists
    # under -Root. It refuses a -Root that is the repository of the script or holds its own tools\live-run.ps1 (the pipeline would start real checks), a missing -ReportRoot, and
    # a -ReportRoot in %LOCALAPPDATA%\MediaStation (the guard of ticket 5.10 compares the real roots). Full paths, no case, no end separator. The caller resolves -Root and
    # -ReportRoot with the PowerShell provider first (`~`, a relative path), and gives the same resolved paths to the pipeline; it calls the guard once for each local
    # application data folder it knows (%LOCALAPPDATA% and the folder of the shell), because a parent process can change the variable.
    param([string]$Root, [string]$ReportRoot, [string]$RepoRoot, [string]$LocalAppData)
    $full = { param([string]$Path) return [System.IO.Path]::GetFullPath($Path).TrimEnd('\', '/') }
    if ([string]::IsNullOrWhiteSpace($Root)) { return 'no -Root' }
    if ([string]::IsNullOrWhiteSpace($ReportRoot)) { return 'no -ReportRoot' }
    if ([string]::IsNullOrWhiteSpace($LocalAppData)) { return 'LOCALAPPDATA is not set' }
    $rootFull = & $full $Root
    if ($rootFull -ieq (& $full $RepoRoot)) { return "-Root is the repository of the script ($rootFull)" }
    # Another checkout of the repository (the main checkout seen from a worktree, a link, a short name) holds the real tools\live-run.ps1: a test root never does.
    if (Test-Path -LiteralPath (Join-Path $rootFull 'tools\live-run.ps1') -PathType Leaf) { return "-Root holds tools\live-run.ps1, so it is a checkout of the repository ($rootFull)" }
    # An older or partial copy has no tools\live-run.ps1 but can hold the real map or be a git checkout (a folder `.git`, or a file `.git` in a worktree).
    if (Test-Path -LiteralPath (Join-Path $rootFull 'tools\coverage-map.json') -PathType Leaf) { return "-Root holds tools\coverage-map.json, so it is a copy of the repository ($rootFull)" }
    if (Test-Path -LiteralPath (Join-Path $rootFull '.git')) { return "-Root holds .git, so it is a checkout ($rootFull)" }
    $reportFull = & $full $ReportRoot
    $real = (& $full $LocalAppData) + '\MediaStation'
    if ($reportFull -ieq $real -or $reportFull.StartsWith($real + '\', [StringComparison]::OrdinalIgnoreCase)) { return "-ReportRoot is in $real ($reportFull)" }
    return ''
}

function Get-LiveRunMachine {
    # The machine of the run (AD-22): COMPUTERNAME, the board and the model. A value that cannot be read is $null.
    $board = $null
    $model = $null
    try { $board = [string](Get-CimInstance -ClassName Win32_BaseBoard -ErrorAction Stop | Select-Object -First 1).Product } catch { $board = $null }
    try { $model = [string](Get-CimInstance -ClassName Win32_ComputerSystem -ErrorAction Stop | Select-Object -First 1).Model } catch { $model = $null }
    $name = if ([string]::IsNullOrEmpty($env:COMPUTERNAME)) { $null } else { $env:COMPUTERNAME }
    return [pscustomobject]@{ computerName = $name; board = $(if ([string]::IsNullOrEmpty($board)) { $null } else { $board }); model = $(if ([string]::IsNullOrEmpty($model)) { $null } else { $model }) }
}

function Get-LiveRunSha {
    # `git -C <Root> rev-parse HEAD`: 40 hex digits, or $null when -Root is not a repository or git cannot run.
    param([string]$Root)
    $saved = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $text = ([string](& git -C $Root rev-parse HEAD 2>$null | Select-Object -First 1)).Trim()
        if ($text -cmatch '^[0-9a-f]{40}\z') { return $text }
        return $null
    }
    catch { return $null }
    finally { $ErrorActionPreference = $saved }
}

function Write-LiveRunEvent {
    # One line of run.jsonl: `ts`, `runId`, `event`, then the fields of -Data (a dictionary), through Add-Jsonl of the module (UTF-8 with no BOM, `\n`).
    param([string]$Path, [string]$RunId, [string]$Event, $Data = $null, [scriptblock]$Clock = { [datetime]::UtcNow })
    # With no -Path, Add-Jsonl would write to the evidence file of a check context: refuse.
    if ([string]::IsNullOrEmpty($Path)) { throw 'live-run: Write-LiveRunEvent needs -Path' }
    $record = [ordered]@{ ts = (Format-LiveRunTime -Time (& $Clock)); runId = $RunId; event = $Event }
    if ($null -ne $Data) {
        # GetEnumerator, not .Keys: a field named `keys` (the `stop` event) would hide the Keys property of the dictionary.
        foreach ($entry in $Data.GetEnumerator()) { if (@('ts', 'runId', 'event') -cnotcontains [string]$entry.Key) { $record[[string]$entry.Key] = $entry.Value } }
    }
    Add-Jsonl -Record $record -Path $Path
}

function Invoke-LiveRunRetention {
    # Deletes the run folders older than -Days that lie directly in -ReportRoot (see Get-LiveRunExpiredRuns). Only a folder: a file with the name of a run id stays, and so does
    # a link (deleting a link with -Recurse could reach its target). Returns { Deleted; Errors }: a deletion that fails is an entry of `Errors`, never a throw.
    param([string]$ReportRoot, [datetime]$Now, [int]$Days = $script:LiveRunRetentionDays)
    $deleted = New-Object System.Collections.Generic.List[string]
    $errors = New-Object System.Collections.Generic.List[string]
    if (Test-Path -LiteralPath $ReportRoot -PathType Container) {
        $folders = @(Get-ChildItem -LiteralPath $ReportRoot -Directory -Force)
        $expired = @(Get-LiveRunExpiredRuns -Names @($folders | ForEach-Object { $_.Name }) -Now $Now -Days $Days)
        foreach ($folder in $folders) {
            if ($expired -cnotcontains $folder.Name) { continue }
            if (($folder.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) { $errors.Add("$($folder.Name): is a link, not deleted"); continue }
            try { Remove-Item -LiteralPath $folder.FullName -Recurse -Force -ErrorAction Stop; $deleted.Add($folder.Name) }
            catch { $errors.Add("$($folder.Name): $($_.Exception.Message)") }
        }
    }
    return [pscustomobject]@{ Deleted = $deleted.ToArray(); Errors = $errors.ToArray() }
}

function Write-LiveRunReport {
    # report.json: written to `report.json.tmp` and then renamed, so a reader never sees half a file. UTF-8 with no BOM, `\n` line ends (ConvertTo-Json writes CRLF on
    # Windows); -Depth 8 (Windows PowerShell 5.1 has depth 2 by default).
    param([string]$Path, $Report)
    $tmp = $Path + '.tmp'
    [System.IO.File]::WriteAllText($tmp, ((($Report | ConvertTo-Json -Depth 8) -replace "`r`n", "`n") + "`n"), $script:LiveRunUtf8)
    Move-Item -LiteralPath $tmp -Destination $Path -Force
}

function Invoke-LiveRunPipeline {
    # The whole run, in one place (called by -TestPipeline today and by the real path of entry 17 later): checks the trigger and scope, makes `<ReportRoot>\<runId>`, runs the
    # retention, plans, decides whether the machine is idle, takes the lock, runs each invocation once through -Invoker (default: a child process, Get-LiveRunDefaultInvoker) with the input
    # of the person watched, judges the items, writes report.json and run.jsonl, prints `RESULT ...` and the last line `LIVE-RUN <verdict> <path>`, and returns the exit code. A failure of
    # the script itself (not of a check): a message on stderr, an `error` event in run.jsonl when it exists, the last line `LIVE-RUN could-not-run none` and exit code 2. A check that cannot
    # be started is an invocation with no lines, not a failure of the script.
    # The idle check (ticket 6.11, AD-21; the rules are in idle.ps1): the order is `start`, retention, plan, the decision before the first invocation (all six signals, `lock` included), the lock
    # (-Lock.Acquire), then the invocations one by one with the decision before each next one (-BetweenItems) and the watch of the input around each (-InputWatch), and the lock released in a
    # `finally`; then the report. An invocation of the plan is the "item" of AD-21. Each decision is an `idleVerdict` event; the lock is a `lock` event (`action` acquire or release, `ok`, `error`);
    # a stop is a `stop` event (`phase`, `reason`, `keys` of the invocations that did not run). A run that stops gives each invocation that did not run a stop reason (`busy`, `locked` or
    # `user-returned`), and Get-LiveRunItemResults (-Stopped) turns it into `could-not-run` of its items. Real input of a person during an invocation stops the run after that invocation, and
    # the invocation itself is `user-returned`, also with a `FAIL` line. A run with no invocation that runs makes no decision and takes no lock.
    # L5 (ticket 6.15, AD-22): the two L5 calls (plan.ps1: `l5-dotnet` and `l5-cases`) are the first invocations of the loop and go through the same decisions, lock and input watch. Each runs through -L5Invoker
    # (required, no default: param($Invocation, $OutDir), $Invocation has Key, Kind, L5Kind and Command; it returns the lines) with its own folder `<runDir>\l5\dotnet` or `<runDir>\l5\cases`; no STEP line is read and
    # the exit code is not returned. The items `desktop:` are judged by l5.ps1 (the TRX files of the `dotnet` call, the CASE lines of the `cases` call) and joined with the results of the checks in the order of the map.
    # The seams: -IdleFacts (a script block, { Phase; PreviousEndedAt; Index; Config } -> the facts of Get-IdleFacts) and -InputWatch (@{ Start; Stop }, each takes the key of the invocation; Stop
    # returns the decision events) are required: with none the script stops at the start with exit code 2, never a silent real read or a real hook. -IdleConfig is the section of the machine of
    # Read-IdleMachineConfig ($null is busy with the reason `config`). -Lock (@{ Acquire; Release }) is the seam of foreground.lock (New-LiveRunLockSeam of tools/live-run/lock.ps1, ticket 6.12; the real path comes with entry 17): the default takes nothing (`Acquire` gives $true, `Release` does nothing).
    param([object[]]$Items = @(), [object[]]$ExtraArguments = @(), [string]$Root, [string]$ReportRoot, [string]$Trigger, [string]$Scope = '',
        [scriptblock]$Invoker = $null, [scriptblock]$Clock = { [datetime]::UtcNow }, $Machine = $null, $Sha = $null,
        [scriptblock]$IdleFacts = $null, $IdleConfig = $null, $InputWatch = $null, $Lock = $null, [scriptblock]$L5Invoker = $null)
    $eventsPath = ''
    $runId = ''
    try {
        if (-not (Test-LiveRunTriggerScope -Trigger $Trigger -Scope $Scope)) { throw "live-run: the trigger '$Trigger' with the scope '$Scope' is not one of epic+epic-<slug>, backlog+backlog, probe, measure" }
        if ($null -eq $IdleFacts) { throw 'live-run: the pipeline needs -IdleFacts, the seam of the idle check' }
        $watchStart = if ($null -ne $InputWatch) { $InputWatch['Start'] } else { $null }
        $watchStop = if ($null -ne $InputWatch) { $InputWatch['Stop'] } else { $null }
        if ($null -eq $watchStart -or $null -eq $watchStop) { throw 'live-run: the pipeline needs -InputWatch, the seam of the input watch (@{ Start; Stop })' }
        # Ticket 6.15: the seam of the two L5 calls (param($Invocation, $OutDir), returns the lines of the call). No default here: the real one (Get-LiveRunDefaultL5Invoker) is given by entry 17, so that nothing starts a
        # real `dotnet test` or a window by silence.
        if ($null -eq $L5Invoker) { throw 'live-run: the pipeline needs -L5Invoker, the seam of the L5 run' }
        # The default takes no lock and gives none back. The seam of the real foreground.lock is New-LiveRunLockSeam (tools/live-run/lock.ps1, ticket 6.12); the real run of entry 17 passes it.
        $lockAcquire = if ($null -ne $Lock -and $null -ne $Lock['Acquire']) { $Lock['Acquire'] } else { { $true } }
        $lockRelease = if ($null -ne $Lock -and $null -ne $Lock['Release']) { $Lock['Release'] } else { { } }
        if ($null -eq $Invoker) { $Invoker = Get-LiveRunDefaultInvoker }
        if (-not $PSBoundParameters.ContainsKey('Machine')) { $Machine = Get-LiveRunMachine }
        if (-not $PSBoundParameters.ContainsKey('Sha')) { $Sha = Get-LiveRunSha -Root $Root }
        $startedAt = & $Clock
        $runId = New-LiveRunId -Now $startedAt
        # A relative -ReportRoot is resolved against the location of PowerShell, so the LIVE-RUN line always has a full path.
        $ReportRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReportRoot)
        $runDir = Join-Path $ReportRoot $runId
        if (Test-Path -LiteralPath $runDir) { throw "live-run: the folder of the run exists already: $runDir" }
        [void][System.IO.Directory]::CreateDirectory($runDir)
        $eventsPath = Join-Path $runDir 'run.jsonl'
        $emit = { param([string]$Name, $Data) Write-LiveRunEvent -Path $eventsPath -RunId $runId -Event $Name -Data $Data -Clock $Clock }
        & $emit 'start' ([ordered]@{ trigger = $Trigger; scope = $(if ([string]::IsNullOrEmpty($Scope)) { $null } else { $Scope }); startedAt = (Format-LiveRunTime -Time $startedAt) })

        $retention = Invoke-LiveRunRetention -ReportRoot $ReportRoot -Now $startedAt -Days $script:LiveRunRetentionDays
        & $emit 'retention' ([ordered]@{ days = $script:LiveRunRetentionDays; deleted = @($retention.Deleted); errors = @($retention.Errors) })

        $plan = Get-LiveRunPlan -Items $Items -ExtraArguments $ExtraArguments
        & $emit 'plan' ([ordered]@{ invocations = $plan.Count; run = $plan.Run; skip = $plan.Skip; bad = $plan.Bad })

        $output = New-Object 'System.Collections.Specialized.OrderedDictionary'
        # The invocations that the run stopped: key -> { Reason; Ran; Cause } (a key of an invocation that ran only with real input or a watch that could not be read).
        $stopped = New-Object 'System.Collections.Specialized.OrderedDictionary'
        $runnable = @($plan.Invocations | Where-Object { $_.Runs })
        # Ticket 6.15: the TRX files of the `dotnet` L5 call (read after the call; $null when the call did not run or threw).
        $l5Trx = $null
        $lockHeld = $false
        $watchingKey = $null
        $stopPhase = ''
        $stopReason = ''
        $stopCause = ''
        $previousEnded = $null
        try {
            for ($index = 0; $index -lt $runnable.Count; $index++) {
                $invocation = $runnable[$index]
                # The Slot is the key of the dictionaries of the stops and of the lines: the text of a check, `l5:<text>` for an L5 call.
                $slot = $invocation.Slot
                if ($stopReason.Length -gt 0) { $stopped[$slot] = [pscustomobject]@{ Reason = $stopReason; Ran = $false; Cause = $stopCause }; continue }

                if ($index -eq 0) {
                    # AD-21 steps 2 and 3: the decision with all six signals, then the lock.
                    $decision = Invoke-LiveRunIdleDecision -Facts $IdleFacts -Config $IdleConfig -Phase 'before-first-item' -Next $invocation.Key -Index 0
                    & $emit 'idleVerdict' $decision.Data
                    # -BreakRule idle-before-first: the decision before the first invocation is ignored.
                    if (-not $decision.Idle -and $script:LiveRunBrokenRule -cne 'idle-before-first') {
                        $stopPhase = 'before-first-item'
                        $stopReason = $(if ($decision.Reason.Length -gt 0) { $decision.Reason } else { 'busy' })
                        $stopped[$slot] = [pscustomobject]@{ Reason = $stopReason; Ran = $false }
                        continue
                    }
                    $acquired = $false
                    $lockError = $null
                    try { $acquired = [bool](& $lockAcquire) } catch { $acquired = $false; $lockError = $_.Exception.Message }
                    & $emit 'lock' ([ordered]@{ action = 'acquire'; ok = $acquired; error = $lockError })
                    if (-not $acquired) {
                        $stopPhase = 'before-first-item'
                        $stopReason = 'busy'
                        $stopped[$slot] = [pscustomobject]@{ Reason = $stopReason; Ran = $false }
                        continue
                    }
                    $lockHeld = $true
                }
                else {
                    # AD-21 step 5: the decision between invocations, with no `lock` signal and the threshold since the end of the invocation before.
                    $decision = Invoke-LiveRunIdleDecision -Facts $IdleFacts -Config $IdleConfig -Phase 'between-items' -PreviousEndedAt $previousEnded -Next $invocation.Key -Index $index
                    & $emit 'idleVerdict' $decision.Data
                    # -BreakRule idle-between: the decision between invocations is ignored.
                    if (-not $decision.Idle -and $script:LiveRunBrokenRule -cne 'idle-between') {
                        $stopPhase = 'between-items'
                        $stopReason = $(if ($decision.Reason.Length -gt 0) { $decision.Reason } else { 'busy' })
                        $stopped[$slot] = [pscustomobject]@{ Reason = $stopReason; Ran = $false }
                        continue
                    }
                }

                $scriptPath = Join-Path $Root ($invocation.Script -replace '/', '\')
                $arguments = [string[]]@($invocation.Arguments)
                # A watch that cannot start (no hook, for example a session with no desktop) is a signal that cannot be read: busy before this invocation.
                $watchError = $null
                try { & $watchStart $invocation.Key; $watchingKey = $invocation.Key } catch { $watchError = $_.Exception.Message }
                if ($null -ne $watchError) {
                    & $emit 'idleVerdict' (New-LiveRunDuringItemData -Key $invocation.Key -InputVerdict $null -HookError $watchError)
                    $stopPhase = 'during-item'
                    $stopReason = 'busy'
                    $stopCause = $invocation.Key
                    $stopped[$slot] = [pscustomobject]@{ Reason = $stopReason; Ran = $false; Cause = '' }
                    continue
                }
                $callStarted = & $Clock
                $lines = @()
                $problem = $null
                $trx = $null
                $outDir = ''
                $call = $null
                if ($invocation.Kind -ceq 'check') {
                    try { $lines = @(& $Invoker $scriptPath $arguments | ForEach-Object { [string]$_ }) }
                    catch { $problem = $_.Exception.Message; $lines = @() }
                }
                else {
                    # An L5 call (ticket 6.15): the folder of its files is <runDir>\l5\<dotnet|cases>; the seam gets the call, with its command, and the folder, and returns the lines. It never reads a STEP line and
                    # the exit code of the command is not returned. A seam that throws gives no line and no TRX: its items are `could-not-run no-test`.
                    $outDir = Join-Path (Join-Path $runDir 'l5') $invocation.L5Kind
                    $call = [pscustomobject]@{ Key = $invocation.Key; Kind = $invocation.Kind; L5Kind = $invocation.L5Kind; Command = (Get-LiveRunL5Command -Kind $invocation.L5Kind -Root $Root -OutDir $outDir -SystemRoot $env:SystemRoot) }
                    try {
                        [void][System.IO.Directory]::CreateDirectory($outDir)
                        $lines = @(& $L5Invoker $call $outDir | ForEach-Object { [string]$_ })
                        if ($invocation.L5Kind -ceq 'dotnet') { $trx = Read-LiveRunTrx -Folder $outDir }
                    }
                    catch { $problem = $_.Exception.Message; $lines = @(); $trx = $null }
                    if ($invocation.L5Kind -ceq 'dotnet') { $l5Trx = $trx }
                }
                $callEnded = & $Clock
                $watchEvents = @()
                $watchReadError = $null
                try { $watchEvents = @(& $watchStop $invocation.Key) } catch { $watchReadError = $_.Exception.Message }
                $watchingKey = $null
                $previousEnded = $callEnded
                $output[$slot] = $lines
                if ($invocation.Kind -ceq 'check') {
                    $data = [ordered]@{ key = $invocation.Key; script = $invocation.Script; arguments = @($arguments); lines = @($lines); startedAt = (Format-LiveRunTime -Time $callStarted); endedAt = (Format-LiveRunTime -Time $callEnded) }
                }
                else {
                    # The event of an L5 call: `kind`, the command as text, the lines, and for the `dotnet` call the TRX files that were found.
                    $data = [ordered]@{ key = $invocation.Key; kind = $invocation.Kind; command = $call.Command.Text; lines = @($lines); startedAt = (Format-LiveRunTime -Time $callStarted); endedAt = (Format-LiveRunTime -Time $callEnded) }
                    if ($invocation.L5Kind -ceq 'dotnet') { $data['trx'] = @(if ($null -ne $trx) { @(Get-ChildItem -LiteralPath $outDir -Filter '*.trx' -File -Recurse | Sort-Object -Property FullName | ForEach-Object { $_.FullName }) }) }
                }
                if ($null -ne $problem) { $data['error'] = $problem }
                & $emit 'invocation' $data

                # AD-21 step 4: the input of the invocation. Real input is `user-returned` (also with a FAIL line); an input that cannot be read is busy.
                if ($null -ne $watchReadError) {
                    & $emit 'idleVerdict' (New-LiveRunDuringItemData -Key $invocation.Key -InputVerdict $null -HookError $watchReadError)
                    $stopPhase = 'during-item'
                    $stopReason = 'busy'
                    $stopCause = $invocation.Key
                    $stopped[$slot] = [pscustomobject]@{ Reason = $stopReason; Ran = $true; Cause = '' }
                    continue
                }
                $inputVerdict = Get-LiveRunInputVerdict -Events $watchEvents
                & $emit 'idleVerdict' (New-LiveRunDuringItemData -Key $invocation.Key -InputVerdict $inputVerdict)
                if ($inputVerdict.RealInput) {
                    $stopPhase = 'during-item'
                    $stopReason = 'user-returned'
                    $stopCause = $invocation.Key
                    $stopped[$slot] = [pscustomobject]@{ Reason = $stopReason; Ran = $true; Cause = '' }
                }
            }
            if ($stopReason.Length -gt 0) {
                $notRun = @($stopped.Keys | Where-Object { -not $output.Contains($_) })
                & $emit 'stop' ([ordered]@{ phase = $stopPhase; reason = $stopReason; keys = $notRun })
            }
        }
        finally {
            # AD-21 step 6: the hook is removed and the lock is released also when the script fails; each only when it was taken.
            if ($null -ne $watchingKey) { try { [void](@(& $watchStop $watchingKey)) } catch { } }
            if ($lockHeld) {
                $releaseError = $null
                try { & $lockRelease | Out-Null } catch { $releaseError = $_.Exception.Message }
                try { & $emit 'lock' ([ordered]@{ action = 'release'; ok = ($null -eq $releaseError); error = $releaseError }) } catch { }
            }
        }

        # The results of the checks (L7, the STEP lines) and of the items `desktop:` (L5, the TRX and the CASE lines), joined in the order of the map; a class that ran with no item goes last.
        $checkResults = @(Get-LiveRunItemResults -Items $Items -Plan $plan -Output $output -Stopped $stopped)
        $caseKey = 'l5:' + $script:LiveRunL5CasesRun
        $caseLines = if ($output.Contains($caseKey)) { @($output[$caseKey]) } else { $null }
        $desktopResults = @(Get-LiveRunDesktopResults -Items $Items -Plan $plan -Trx $l5Trx -CaseLines $caseLines -Stopped $stopped)
        $results = @(Join-LiveRunResults -Items $Items -Checks $checkResults -Desktop $desktopResults)
        foreach ($result in $results) {
            & $emit 'item' ([ordered]@{ id = $result.Id; mapStatus = $result.MapStatus; result = $result.Result; reason = $(if ([string]::IsNullOrEmpty($result.Reason)) { $null } else { $result.Reason }); evidence = $result.Evidence })
        }
        $verdict = Get-LiveRunVerdict -Results $results
        $endedAt = & $Clock
        $report = New-LiveRunReport -RunId $runId -Trigger $Trigger -Scope $Scope -Machine $Machine -Sha $Sha -StartedAt (Format-LiveRunTime -Time $startedAt) -EndedAt (Format-LiveRunTime -Time $endedAt) -Verdict $verdict -Results $results
        $reportPath = Join-Path $runDir 'report.json'
        Write-LiveRunReport -Path $reportPath -Report $report
        & $emit 'end' ([ordered]@{ verdict = $verdict; report = $reportPath })
        $count = { param([string]$Name) return @($results | Where-Object { $_.Result -ceq $Name }).Count }
        Write-Host ('RESULT pass={0} fail={1} could-not-run={2} not-applicable={3} excluded={4}' -f (& $count 'pass'), (& $count 'fail'), (& $count 'could-not-run'), (& $count 'not-applicable'), (& $count 'excluded'))
        Write-Host (Format-LiveRunLine -Verdict $verdict -Path $reportPath)
        return (Get-LiveRunExitCode -Verdict $verdict)
    }
    catch {
        $message = $_.Exception.Message
        [Console]::Error.WriteLine($(if ($message.StartsWith('live-run:', [StringComparison]::Ordinal)) { $message } else { "live-run: $message" }))
        if ($eventsPath.Length -gt 0 -and (Test-Path -LiteralPath $eventsPath -PathType Leaf)) {
            try { Write-LiveRunEvent -Path $eventsPath -RunId $runId -Event 'error' -Data ([ordered]@{ message = $message }) -Clock $Clock } catch { }
        }
        Write-Host (Format-LiveRunLine -Verdict 'could-not-run' -Path '')
        return 2
    }
}
