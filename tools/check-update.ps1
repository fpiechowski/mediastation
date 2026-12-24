<#
.SYNOPSIS
    Tickets 11.13 and 11.14 check (AD-4, AD-14, AD-16, AD-17): the Updater of the running MediaStation.exe asks a stand-in `releases/latest`, offers a newer version, downloads it, checks the sha256 and
    unpacks it into a version folder; the home screen shows the update button from the `update` field of the snapshot, and one OK on it (the keys Up, Up, Left, Enter through the InputHub) downloads the
    version, applies it (the handoff of the supervisor) and ends on the home screen of the new version.

.DESCRIPTION
    Windows PowerShell 5.1 or PowerShell 7, no elevation. The live run installs a package of its own into a temporary folder with a test task and a data root of its own
    (`<tmp>\data`, from `install.json`, AD-17), and a `config\` of its own, so it never touches the install, the config, the profiles or the log of the user. `<tmp>` is
    `<LocalApplicationData>\Temp\ms-check-update-<ts>-<pid>`, the task `MediaStation-Check-<same suffix>`, the versions `0.0.0-check.<ts>` (N, installed) and `0.0.1-check.<ts>` (N+1, served).
    The user's `config\` is never read or written. `update.repo` is `check-owner/mediastation-check` in `settings.json` of the check's data root (the Updater needs an installed exe,
    AD-17). The real exe is started with `Start-Process` from the folder of N (never with a task start; run A with `--supervise`, the other runs with no supervisor) with
    `MEDIASTATION_UPDATE_API=http://localhost:<port>` (a loopback origin, the only override the Updater accepts) and `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=<port>` for its shell
    (read only: the probe of the home screen), both removed from this process at once after the start.
    Every step writes a record to steps.jsonl in the evidence folder.
      0. Preflight as check-install: foreground.lock free, the instance mutex `Local\MediaStation.SingleInstance` free, no MediaStation.exe outside `<tmp>`; otherwise `VERDICT could not run: <reason>`
         (exit 2) before anything is built. The hash of the user's `config\` and whether `Programs\MediaStation` exists are recorded.
      1. `tools/package.ps1` twice: N and N+1 (zip and `.sha256`).
      2. `tools/install.ps1 -Package <N> -InstallRoot <tmp>\install -DataRoot <tmp>\data -TaskName MediaStation-Check-<suffix>` (the task is never started); the check's own `config\` (one `native` tile
         whose exe does not exist, `update.repo` as above).
      3. The stand-in server: an `HttpListener` on `http://localhost:<free port>/` in a runspace of its own. `GET /repos/check-owner/mediastation-check/releases/latest` answers the JSON of the current state
         file (tag, `draft` false, `prerelease` false, both assets at `http://localhost:<port>/download/<name>`) or 404; `GET /download/<name>` answers a file. Every request (method, path, status,
         `User-Agent`, whether an `Authorization` header came) goes to `requests.jsonl`.
      A. Run A (a good package, one OK, under a supervisor): N+1 is served and `<tmp>\install\N\MediaStation.exe --supervise` is started. The child of N logs `updateApiOverride`, `updateCheck`,
         `updateAvailable {version: N+1}`. The probe of the home screen (DOM of the shell through CDP `Runtime.evaluate`, read only) finds the button `download` "Zaktualizuj" with the line "Nowa wersja N+1",
         no focus on the button and one focused tile (screenshot `A-offer.png`). The keys Up and Up (focus on the button, `A-focused.png`) and Enter go through the InputHub (`Send-ShellTileKey`; the
         Intent is never sent through CDP). The child of N logs `updateState` with the causes `UpdateAvailable`, `InstallUpdate`, `UpdateStaged`, the phases idle > downloading > applying, `updateDownload`,
         `updateStaged`, `applyUpdate {version: N+1}` and `stop {exitCode: 15}`; the supervisor logs `superviseHandoff {fromVersion N, toVersion N+1, rollbackTo N, breakaway}`. With
         `breakaway: true` it ends with 0; with `false` (the job refused the breakaway, AD-17) it logged `superviseBreakawayRefused {win32Error: 5}` before, logs
         `superviseHandoffWaiting {supervisorPid: S'}` after, is alive when S' is found and ends after S' with its code; the number of `--supervise` processes is then 2, else 1. The test task
         (registered, never started) then runs `<tmp>\install\N+1\MediaStation.exe --supervise`. S' (`--supervise --rollback-to N`) starts the child of N+1: its `start` entry has the version N+1
         (the source of the version of the home screen), `readySignaled`, every snapshot has `update.available` false and the probe finds no button (`A-after.png`). `ProductVersion` of the exe of N+1 is N+1; no
         `.partial-*` folder, no zip or `.sha256` left in `staging\`; the server saw `User-Agent: MediaStation/N` (and `/N+1` from the new child) and no `Authorization`. The window of N+1 is closed and S' ends with 0.
      B. Run B (a wrong sum): the `.sha256` of N+1 has its first character changed; the exe of N runs with no supervisor (the failure comes before `ApplyUpdate`). Up, Up, Left and Enter by the keys; the probe finds the
         focus on the button, then the state `failed` (icon `error`, the error line, `B-failed.png`). `updateChecksumMismatch` (warn, with `expected` and `actual`), `commandFailed` with `updateChecksumMismatch`,
         no `updateStaged`, no `<tmp>\install\N+1\`, no `.partial-*`, nothing in `staging\`. A second Enter (the focus stays on the button) retries: the phases are `idle`, `downloading`, `failed`,
         `downloading`, `failed`, and the process of N is alive 10 s after the second failure.
      C. Run C (the same version): the server answers the tag of N. `updateCheckNoUpdate {reason: notNewer}`, no `updateAvailable` for 15 s, the snapshot never has `available`, the probe finds no button
         (`C-no-button.png`).
      R. Run R (a rejected version): `<tmp>\data\rejected-versions.json` names N+1, the server offers it. `updateCheckNoUpdate {reason: rejected}`, no `updateAvailable`.
      S. The requests of runs A, B, C and R (read after run R): at least 8 requests of `releases/latest` (A 3, B 3, C 1, R 1), at least one request with the `User-Agent` of N+1 (the child of
         N+1 checked for updates), at least 2 answered requests of the `.sha256` and 2 of the zip (A and B), and `Get-UpdateRequestProblems` on all of them; the file goes to the evidence.
      D. Run D (no network): the server is stopped. `updateCheckFailed` on `warn` with `reason` `network`, no `updateAvailable`, the process is alive 10 s after the entry.
      G. Run G (only with -GitHub, best effort): no `MEDIASTATION_UPDATE_API`, the default `update.repo` (`fpiechowski/mediastation`): the exe makes one read-only `GET` of the public `releases/latest`.
         Within 60 s exactly one of `updateCheckNoRelease`, `updateCheckNoUpdate`, `updateAvailable` and `updateCheckFailed` is logged; which one goes to a REMARK. Nothing is downloaded.
      Warnings: in every run `warn`/`error` entries only from the list of the run (`appIconMissing` always; B adds `updateChecksumMismatch` and `commandFailed`; D and G add `updateCheckFailed`;
      the child of N+1 in run A adds `mutexAbandoned`; the supervisors of run A log none, except `superviseBreakawayRefused` of S on the path of a refused breakaway).
      The server never sees an `Authorization` header, a method other than GET, or a path other than `releases/latest` and `/download/<N+1 package>`.
      Z. `finally`: both variables are removed, the test task is unregistered, the server is stopped, the processes of `<tmp>` are killed and nothing else, the pids of the check's data root are taken from its log,
         `<tmp>` is removed; the user's log has no `start` entry of those pids, `config\` of the user has the hash of step 0 and `Programs\MediaStation` was not created.
    Not live (the gate and the wiring have unit tests): an exe without `install.json` (it would run on the data of the user, which AD-17 forbids), the other branches of the matrix of the Updater,
    OK while `downloading` or `applying` (the window lasts a fraction of a second), a rejected `ApplyUpdate` (it needs a broken install), the offer that goes away under the focus on the button, the
    on-screen keyboard over a home screen with an offer, a physical remote (the dongle) and a real GitHub release.
    A real GitHub release `v<semver>` is the user's decision (AGENTS.md) and goes to the batch acceptance on UM760.

    Evidence goes to `%LOCALAPPDATA%\MediaStation\logs\update-evidence-<ts>` (`steps.jsonl`, `requests.jsonl`, the log of `<tmp>\data\logs`, the slices of each run, the screenshots
    `A-offer.png`, `A-focused.png`, `A-after.png`, `B-failed.png`, `C-no-button.png`).

    -SelfTest needs no app, no server and no log of the user: the scoring runs on `tools/fixtures/check-update.fixture.jsonl` and short mutations of it (one problem each), the probe of the home screen
    on artificial views, the requests and the install tree on artificial data. Every case prints one `CASE PASS <case>` or `CASE FAIL <case>` line (`Write-CaseResult`, AD-20).
    Two more cases run this script as a child of the same edition on a `foreground.lock` that this process holds, and check the verdict and the STEP lines.

    Exit code: 0 = PASS, 1 = FAIL, 2 = could not run (reason in the verdict).

    Steps (AD-22): `$Steps` is the list 0, 1, 2, 3, A, B, C, R, S, D, G, Z above, and a live run prints one `STEP <id> <result> [<reason>]` line for each of them at its end (`Write-RunSteps`,
    after the cleanup and before the blank line, `Evidence:` and `VERDICT`). The result of a step is the one that its `Complete-Step` recorded: PASS without a problem, FAIL with one.
    A step that began and has no result (the run stopped in it, `run aborted`) is FAIL. A step that did not begin is FAIL. Step G is NOT-APPLICABLE `not-selected` without -GitHub, in every run,
    also when the run stops before step 0 ends. In that last case every other step is COULD-NOT-RUN with the reason `lock` (foreground.lock held) or `busy` (the instance mutex or a MediaStation.exe).

.PARAMETER SelfTest
    Runs the self-test and exits.

.PARAMETER GitHub
    Adds run G: one real read-only request to the public API of the default repo (best effort).

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock (default 30).

.PARAMETER LogsDir
    The user's log folder (default %LOCALAPPDATA%\MediaStation\logs); only read, for the check that the run left nothing there.

.PARAMETER LockPath
    The foreground lock file.

.PARAMETER EvidenceDir
    Evidence folder (default: <LogsDir>\update-evidence-<ts>).

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-update.ps1 -SelfTest
    pwsh -NoProfile -File tools/check-update.ps1 -GitHub
#>
param(
    [switch]$SelfTest,
    [switch]$GitHub,
    [ValidateRange(0, 1440)][int]$LockWaitMinutes = 30,
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$LockPath = (Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'),
    [string]$EvidenceDir = '',
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$Steps = @('0', '1', '2', '3', 'A', 'B', 'C', 'R', 'S', 'D', 'G', 'Z')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
# The facts of the run that Write-RunSteps reads: the STEP lines printed, the result of each step that ended (PASS or FAIL), the steps that began, and the steps that do not apply.
$stepLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
$stepsNotApplicable = @(if ($GitHub) { @() } else { @('G') })

$repoRoot = Split-Path -Parent $PSScriptRoot
$MutexName = 'Local\MediaStation.SingleInstance'
$CheckRepo = 'check-owner/mediastation-check'
$ShellHost = 'shell.mediastation.example'
$utf8 = New-Object System.Text.UTF8Encoding $false

function Write-RunSteps {
    # AD-22: one STEP line for each step of $Steps, from the facts of the run; it prints nothing else and starts nothing, so -SelfTest runs it on artificial facts.
    # -Results: step -> PASS or FAIL of a step that ended. -Begun: the steps that began. -NotApplicable: the steps that do not apply to this run (G without -GitHub).
    # A step in -Results has that result. A step in -Begun with no result is FAIL (the run stopped in it). A step in -NotApplicable is NOT-APPLICABLE not-selected.
    # Any other step is COULD-NOT-RUN with -Reason ('lock' or 'busy'), and FAIL when there is no -Reason.
    param(
        [System.Collections.Generic.Dictionary[string,string]]$Results = $null,
        [System.Collections.Generic.HashSet[string]]$Begun = $null,
        [string[]]$NotApplicable = @(),
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    $result = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    $why = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($id in $Steps) {
        $why[$id] = ''
        if ($null -ne $Results -and $Results.ContainsKey($id)) { $result[$id] = $Results[$id] }
        elseif ($null -ne $Begun -and $Begun.Contains($id)) { $result[$id] = 'FAIL' }
        elseif ($NotApplicable -ccontains $id) { $result[$id] = 'NOT-APPLICABLE'; $why[$id] = 'not-selected' }
        elseif ($Reason.Length -gt 0) { $result[$id] = 'COULD-NOT-RUN'; $why[$id] = $Reason }
        else { $result[$id] = 'FAIL' }
    }
    Write-StepResult -Id '0' -Result $result['0'] -Reason $why['0'] -Ledger $Ledger
    Write-StepResult -Id '1' -Result $result['1'] -Reason $why['1'] -Ledger $Ledger
    Write-StepResult -Id '2' -Result $result['2'] -Reason $why['2'] -Ledger $Ledger
    Write-StepResult -Id '3' -Result $result['3'] -Reason $why['3'] -Ledger $Ledger
    Write-StepResult -Id 'A' -Result $result['A'] -Reason $why['A'] -Ledger $Ledger
    Write-StepResult -Id 'B' -Result $result['B'] -Reason $why['B'] -Ledger $Ledger
    Write-StepResult -Id 'C' -Result $result['C'] -Reason $why['C'] -Ledger $Ledger
    Write-StepResult -Id 'R' -Result $result['R'] -Reason $why['R'] -Ledger $Ledger
    Write-StepResult -Id 'S' -Result $result['S'] -Reason $why['S'] -Ledger $Ledger
    Write-StepResult -Id 'D' -Result $result['D'] -Reason $why['D'] -Ledger $Ledger
    Write-StepResult -Id 'G' -Result $result['G'] -Reason $why['G'] -Ledger $Ledger
    Write-StepResult -Id 'Z' -Result $result['Z'] -Reason $why['Z'] -Ledger $Ledger
}

function Stop-CouldNotRun {
    # Every "could not run" before step 0 ends here: the STEP lines (COULD-NOT-RUN with -StepReason 'lock' or 'busy', else FAIL; G NOT-APPLICABLE not-selected without -GitHub), then the VERDICT line, then exit 2.
    param([string]$Reason, [string]$StepReason = '')
    Write-RunSteps -NotApplicable $stepsNotApplicable -Reason $StepReason -Ledger $stepLedger
    Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow
    exit 2
}

# --- Scoring: pure functions, shared by the live run and -SelfTest ---

function Get-UpdatePhaseSequence {
    # The `update` of every snapshotPublished entry, as 'available|version|phase', a repeat folded into the one before it.
    param([object[]]$Entries)
    $sequence = New-Object System.Collections.Generic.List[string]
    foreach ($entry in $Entries) {
        if ($entry.msg -cne 'snapshotPublished' -or $null -eq $entry.data -or $null -eq $entry.data.update) { continue }
        $update = $entry.data.update
        $item = '{0}|{1}|{2}' -f ([string]$update.available).ToLowerInvariant(), [string]$update.version, [string]$update.phase
        if ($sequence.Count -eq 0 -or $sequence[$sequence.Count - 1] -cne $item) { $sequence.Add($item) }
    }
    return $sequence.ToArray()
}

function Get-UpdateRunProblems {
    # The entries of one run of the exe (start .. stop). Kind A = a good package (the child of the supervisor, one cycle: one OK), B = a wrong sum (two cycles: the OK and a retry from
    # failed), C = the same version, R = a rejected version, D = no network.
    param([object[]]$Entries, [ValidateSet('A', 'B', 'C', 'R', 'D')][string]$Kind, [string]$Current, [string]$Next, [string]$Api, [DateTimeOffset]$NotBefore)
    $problems = New-Object System.Collections.Generic.List[string]
    # The comma keeps a single entry an array, so `.Count` works in Windows PowerShell 5.1.
    function Select-Msg { param([string]$Msg) return , @($Entries | Where-Object { $_.msg -ceq $Msg }) }

    $starts = Select-Msg 'start'
    if ($starts.Count -eq 0) { $problems.Add('no start entry') }
    else {
        $argList = @($starts[0].data.args | ForEach-Object { [string]$_ })
        if ($argList.Count -ne 0) { $problems.Add("start args [$($argList -join ' ')], expected none") }
        if ([string]$starts[0].data.version -cne $Current) { $problems.Add("start version '$($starts[0].data.version)', expected '$Current'") }
        if ((ConvertTo-UtcOffset $starts[0].ts) -lt $NotBefore) { $problems.Add('the start entry is older than this check') }
    }

    $disabled = Select-Msg 'updateChecksDisabled'
    if ($disabled.Count -ne 0) { $problems.Add("updateChecksDisabled (reason $($disabled[0].data.reason)): the Updater was off") }
    $overrides = Select-Msg 'updateApiOverride'
    if ($overrides.Count -ne 1) { $problems.Add("$($overrides.Count) updateApiOverride entries, expected 1") }
    elseif ([string]$overrides[0].data.api -cne $Api) { $problems.Add("updateApiOverride api '$($overrides[0].data.api)', expected '$Api'") }
    $checks = Select-Msg 'updateCheck'
    if ($checks.Count -lt 1) { $problems.Add('no updateCheck entry') }
    else {
        if ([string]$checks[0].data.api -cne $Api) { $problems.Add("updateCheck api '$($checks[0].data.api)', expected '$Api'") }
        if ([string]$checks[0].data.current -cne $Current) { $problems.Add("updateCheck current '$($checks[0].data.current)', expected '$Current'") }
    }

    $available = Select-Msg 'updateAvailable'
    $noUpdate = Select-Msg 'updateCheckNoUpdate'
    $failedChecks = Select-Msg 'updateCheckFailed'
    $states = Select-Msg 'updateState'
    $phases = @(Get-UpdatePhaseSequence $Entries)
    $none = 'false||idle'
    $offer = "true|$Next|idle"
    $downloading = "true|$Next|downloading"

    if ($Kind -ceq 'A' -or $Kind -ceq 'B') {
        if ($available.Count -lt 1) { $problems.Add('no updateAvailable entry') }
        elseif ([string]$available[0].data.version -cne $Next) { $problems.Add("updateAvailable version '$($available[0].data.version)', expected '$Next'") }
        elseif ([string]$available[0].data.current -cne $Current) { $problems.Add("updateAvailable current '$($available[0].data.current)', expected '$Current'") }
        $last = if ($Kind -ceq 'A') { "true|$Next|applying" } else { "true|$Next|failed" }
        $cycles = if ($Kind -ceq 'A') { 1 } else { 2 }
        # The snapshot before the offer is optional: a fast stand-in answers before the first snapshot is published (E2E 2), and the Updater is correct then.
        $expected = if ($Kind -ceq 'A') { @($offer, $downloading, $last) } else { @($offer, $downloading, $last, $downloading, $last) }
        $seen = if ($phases.Count -gt 0 -and $phases[0] -ceq $none) { @($phases | Select-Object -Skip 1) } else { $phases }
        if (($seen -join ' > ') -cne ($expected -join ' > ')) { $problems.Add("snapshot phases [$($phases -join ' > ')], expected [$none >] $($expected -join ' > ')") }
        $causes = @($states | ForEach-Object { [string]$_.data.cause })
        $expectedCauses = if ($Kind -ceq 'A') { @('UpdateAvailable', 'InstallUpdate', 'UpdateStaged') } else { @('UpdateAvailable', 'InstallUpdate', 'CommandFailed', 'InstallUpdate', 'CommandFailed') }
        if (($causes -join ',') -cne ($expectedCauses -join ',')) { $problems.Add("updateState causes [$($causes -join ',')], expected [$($expectedCauses -join ',')]") }
        if ((Select-Msg 'installUpdateIgnored').Count -ne 0) { $problems.Add('installUpdateIgnored: the Intent found nothing to do') }
        $downloads = Select-Msg 'updateDownload'
        if ($downloads.Count -ne $cycles) { $problems.Add("$($downloads.Count) updateDownload entries, expected $cycles") }
        else { foreach ($download in $downloads) { if ([string]$download.data.version -cne $Next) { $problems.Add("updateDownload version '$($download.data.version)', expected '$Next'") } } }
        $staged = Select-Msg 'updateStaged'
        $mismatch = Select-Msg 'updateChecksumMismatch'
        $failedCommands = Select-Msg 'commandFailed'
        if ($Kind -ceq 'A') {
            if ($staged.Count -ne 1) { $problems.Add("$($staged.Count) updateStaged entries, expected 1") }
            else {
                if ([string]$staged[0].data.version -cne $Next) { $problems.Add("updateStaged version '$($staged[0].data.version)', expected '$Next'") }
                if (-not ([string]$staged[0].data.path).EndsWith("\$Next")) { $problems.Add("updateStaged path '$($staged[0].data.path)' does not end in \$Next") }
            }
            if ($mismatch.Count -ne 0 -or $failedCommands.Count -ne 0 -or (Select-Msg 'updateDownloadFailed').Count -ne 0) { $problems.Add('a failure entry in a good run (updateChecksumMismatch, commandFailed or updateDownloadFailed)') }
        }
        else {
            if ($staged.Count -ne 0) { $problems.Add('updateStaged although the sum was wrong') }
            if ($mismatch.Count -ne $cycles) { $problems.Add("$($mismatch.Count) updateChecksumMismatch entries, expected $cycles") }
            foreach ($entry in $mismatch) {
                $data = $entry.data
                if ($entry.level -cne 'warn') { $problems.Add("updateChecksumMismatch on '$($entry.level)', expected warn") }
                if ([string]$data.version -cne $Next) { $problems.Add("updateChecksumMismatch version '$($data.version)', expected '$Next'") }
                if ([string]$data.expected -cnotmatch '^[0-9a-f]{64}$' -or [string]$data.actual -cnotmatch '^[0-9a-f]{64}$') { $problems.Add('updateChecksumMismatch expected or actual is not a sha256') }
                elseif ([string]$data.expected -ceq [string]$data.actual) { $problems.Add('updateChecksumMismatch has the same expected and actual sum') }
            }
            if ($failedCommands.Count -ne $cycles) { $problems.Add("$($failedCommands.Count) commandFailed entries, expected $cycles") }
            foreach ($entry in $failedCommands) {
                if ([string]$entry.data.errorCode -cne 'updateChecksumMismatch') { $problems.Add("commandFailed errorCode '$($entry.data.errorCode)', expected 'updateChecksumMismatch'") }
            }
        }
    }
    else {
        if ($available.Count -ne 0) { $problems.Add("$($available.Count) updateAvailable entries, expected none") }
        if ($states.Count -ne 0) { $problems.Add('updateState entries although there was no offer') }
        if (($phases -join ' > ') -cne $none) { $problems.Add("snapshot phases [$($phases -join ' > ')], expected only [$none]") }
        if ($Kind -ceq 'C' -or $Kind -ceq 'R') {
            $reason = if ($Kind -ceq 'C') { 'notNewer' } else { 'rejected' }
            if ($noUpdate.Count -lt 1) { $problems.Add('no updateCheckNoUpdate entry') }
            elseif ([string]$noUpdate[0].data.reason -cne $reason) { $problems.Add("updateCheckNoUpdate reason '$($noUpdate[0].data.reason)', expected '$reason'") }
            if ($failedChecks.Count -ne 0) { $problems.Add('updateCheckFailed in a run that was answered') }
        }
        else {
            if ($failedChecks.Count -lt 1) { $problems.Add('no updateCheckFailed entry') }
            else {
                if ($failedChecks[0].level -cne 'warn') { $problems.Add("updateCheckFailed on '$($failedChecks[0].level)', expected warn") }
                if ([string]$failedChecks[0].data.reason -cne 'network') { $problems.Add("updateCheckFailed reason '$($failedChecks[0].data.reason)', expected 'network'") }
            }
        }
    }

    $allowed = @('appIconMissing')
    if ($Kind -ceq 'B') { $allowed += @('updateChecksumMismatch', 'commandFailed') }
    if ($Kind -ceq 'D') { $allowed += 'updateCheckFailed' }
    foreach ($entry in $Entries) {
        if (($entry.level -ceq 'warn' -or $entry.level -ceq 'error') -and $allowed -cnotcontains [string]$entry.msg) { $problems.Add("$($entry.level) entry '$($entry.msg)' is not in the list of run $Kind") }
    }
    return $problems.ToArray()
}

function Get-GitHubRunProblems {
    # Run G: exactly one of the four outcomes, and no download.
    param([object[]]$Entries)
    $problems = New-Object System.Collections.Generic.List[string]
    $outcomes = @($Entries | Where-Object { @('updateCheckNoRelease', 'updateCheckNoUpdate', 'updateAvailable', 'updateCheckFailed') -ccontains [string]$_.msg })
    if ($outcomes.Count -ne 1) { $problems.Add("$($outcomes.Count) outcome entries, expected exactly 1") }
    if (@($Entries | Where-Object { $_.msg -ceq 'updateDownload' }).Count -ne 0) { $problems.Add('a download in run G') }
    if (@($Entries | Where-Object { $_.msg -ceq 'updateApiOverride' }).Count -ne 0) { $problems.Add('updateApiOverride in run G: the override was set') }
    if (@($Entries | Where-Object { $_.msg -ceq 'updateChecksDisabled' }).Count -ne 0) { $problems.Add('updateChecksDisabled in run G') }
    return $problems.ToArray()
}

function Split-UpdateSupervisorRuns {
    # The entries of the log (parsed, in order) as one object per supervisor run: S's own entries (its `start`, everything of src `supervise`, its `stop`) and one segment per child
    # (from its `start`). Two supervisors write at once (AD-17: a handoff), and the envelope of an entry has the `pid` of its writer (ticket backlog-52), so an entry goes to the
    # newest owner of that pid, and its first `stop` is the owner's `Stop`; an entry of a pid with no `start` goes to no run. An entry without `pid` (a log of an older build)
    # keeps the order rule: the first `stop` after a child's `start` is the child's, a later one the supervisor's. Shaped like Split-SupervisorRuns of check-supervise.ps1.
    param([object[]]$Entries)
    $runs = New-Object System.Collections.Generic.List[object]
    $owners = @{}
    $run = $null
    $child = $null
    foreach ($entry in @($Entries)) {
        if ($entry.msg -ceq 'start' -and (@($entry.data.args | ForEach-Object { [string]$_ }) -contains '--supervise')) {
            $run = [pscustomobject]@{ Pid = [int]$entry.data.pid; Start = $entry; SEntries = (New-Object System.Collections.Generic.List[object]); Children = (New-Object System.Collections.Generic.List[object]); Stop = $null }
            $run.SEntries.Add($entry)
            $runs.Add($run)
            $child = $null
            $owners[[int]$entry.data.pid] = [pscustomobject]@{ Run = $run; Child = $null }
            continue
        }
        if ($null -eq $run) { continue }
        if ($entry.msg -ceq 'start') {
            $child = [pscustomobject]@{ Pid = [int]$entry.data.pid; Entries = (New-Object System.Collections.Generic.List[object]); Stop = $null }
            $child.Entries.Add($entry)
            $run.Children.Add($child)
            $owners[[int]$entry.data.pid] = [pscustomobject]@{ Run = $run; Child = $child }
            continue
        }
        if ($null -ne $entry.PSObject.Properties['pid']) {
            $owner = $owners[[int]$entry.pid]
            if ($null -eq $owner) { continue }
            if ($null -ne $owner.Child) {
                $owner.Child.Entries.Add($entry)
                if ($entry.msg -ceq 'stop' -and $null -eq $owner.Child.Stop) { $owner.Child.Stop = $entry }
            }
            else {
                $owner.Run.SEntries.Add($entry)
                if ($entry.msg -ceq 'stop' -and $null -eq $owner.Run.Stop) { $owner.Run.Stop = $entry }
            }
            continue
        }
        if ([string]$entry.src -ceq 'supervise') { $run.SEntries.Add($entry); continue }
        if ($entry.msg -ceq 'stop') {
            if ($null -ne $child -and $null -eq $child.Stop) { $child.Stop = $entry; $child.Entries.Add($entry) }
            else { $run.Stop = $entry; $run.SEntries.Add($entry) }
            continue
        }
        if ($null -ne $child) { $child.Entries.Add($entry) } else { $run.SEntries.Add($entry) }
    }
    # Plain arrays for the callers: @() over a List held in a custom object fails in PowerShell 7.
    foreach ($finished in $runs) {
        foreach ($c in $finished.Children) { $c.Entries = $c.Entries.ToArray() }
        $finished.SEntries = $finished.SEntries.ToArray()
        $finished.Children = $finished.Children.ToArray()
    }
    return $runs.ToArray()
}

function Get-UpdateChildEntries {
    # The entries of the newest child of one pid, by the split. Get-RunEntries ends the slice of the child at a `stop` of another process, and the old supervisor writes
    # its `stop` after the start of the child of N+1 (AD-17).
    param([object[]]$Entries, [int]$ChildPid, [string]$Msg = '')
    $child = @(foreach ($run in @(Split-UpdateSupervisorRuns -Entries $Entries)) { foreach ($c in @($run.Children)) { if ($c.Pid -eq $ChildPid) { $c } } }) | Select-Object -Last 1
    if ($null -eq $child) { return @() }
    return @($child.Entries | Where-Object { $Msg.Length -eq 0 -or $_.msg -ceq $Msg })
}

function Test-SwitchRefused {
    # AD-17: `breakaway: false` on the switch entry says that the job refused the breakaway: the old supervisor waits for the new one.
    param([object]$SwitchEntry)
    return ($null -ne $SwitchEntry -and $SwitchEntry.data.breakaway -is [bool] -and -not $SwitchEntry.data.breakaway)
}

function Get-SwitchPathProblems {
    # The rules of the old supervisor of one switch against the path that the `breakaway` field of the switch entry names (AD-17). With the breakaway the old supervisor
    # ends by itself with 0 and logs nothing about a refusal. Without it: `superviseBreakawayRefused` (warn, win32Error 5) before the switch entry, `superviseHandoffWaiting`
    # with the pid of the new supervisor after it, and the old supervisor ends only after the new one, with its code. The same rules as in check-supervise.ps1.
    param([object]$OldRun, [object]$NewRun, [object]$SwitchEntry, [object]$OldStop, [string]$Label)
    $problems = New-Object System.Collections.Generic.List[string]
    $s = @($OldRun.SEntries)
    if (-not ($SwitchEntry.data.breakaway -is [bool])) { $problems.Add("${Label}: $($SwitchEntry.msg) has no boolean breakaway field") }
    if (-not (Test-SwitchRefused -SwitchEntry $SwitchEntry)) {
        foreach ($name in @('superviseBreakawayRefused', 'superviseHandoffWaiting', 'superviseHandoffWaitFailed')) {
            if (@($s | Where-Object { $_.msg -ceq $name }).Count -ne 0) { $problems.Add("${Label}: a $name entry on the path with the breakaway") }
        }
        if ($null -eq $OldStop) { $problems.Add("${Label}: no stop entry of its own") }
        elseif ([int]$OldStop.data.exitCode -ne 0) { $problems.Add("${Label}: stop exitCode $($OldStop.data.exitCode), expected 0 (an intended end)") }
        return $problems.ToArray()
    }
    $switchAt = -1
    for ($i = 0; $i -lt $s.Count; $i++) { if ($s[$i].msg -ceq $SwitchEntry.msg) { $switchAt = $i; break } }
    foreach ($name in @('superviseBreakawayRefused', 'superviseHandoffWaiting')) {
        $positions = @(for ($i = 0; $i -lt $s.Count; $i++) { if ($s[$i].msg -ceq $name) { $i } })
        if ($positions.Count -ne 1) { $problems.Add("${Label}: $($positions.Count) $name entries, expected 1"); continue }
        $entry = $s[$positions[0]]
        if ($name -ceq 'superviseBreakawayRefused') {
            if ([string]$entry.level -cne 'warn') { $problems.Add("${Label}: $name is level '$($entry.level)', expected warn") }
            if ([int]$entry.data.win32Error -ne 5) { $problems.Add("${Label}: $name win32Error $($entry.data.win32Error), expected 5") }
            if ($positions[0] -gt $switchAt) { $problems.Add("${Label}: $name is after $($SwitchEntry.msg)") }
        }
        else {
            if ([int]$entry.data.supervisorPid -ne [int]$NewRun.Pid) { $problems.Add("${Label}: $name supervisorPid $($entry.data.supervisorPid), expected the new supervisor $($NewRun.Pid)") }
            if ($positions[0] -lt $switchAt) { $problems.Add("${Label}: $name is before $($SwitchEntry.msg)") }
        }
    }
    if (@($s | Where-Object { $_.msg -ceq 'superviseHandoffWaitFailed' }).Count -ne 0) { $problems.Add("${Label}: a superviseHandoffWaitFailed entry") }
    if ($null -eq $NewRun.Stop) {
        if ($null -ne $OldStop) { $problems.Add("${Label}: a stop entry although the new supervisor has none (it waits for the new one)") }
    }
    elseif ($null -eq $OldStop) { $problems.Add("${Label}: no stop entry of its own") }
    else {
        if ([int]$OldStop.data.exitCode -ne [int]$NewRun.Stop.data.exitCode) { $problems.Add("${Label}: stop exitCode $($OldStop.data.exitCode), expected the code $($NewRun.Stop.data.exitCode) of the new supervisor") }
        if ((ConvertTo-UtcOffset $OldStop.ts) -lt (ConvertTo-UtcOffset $NewRun.Stop.ts)) { $problems.Add("${Label}: the stop entry is before the new one (the old supervisor did not wait)") }
    }
    return $problems.ToArray()
}

function Get-SupervisorCountProblems {
    # AD-17: a switch with a refused breakaway leaves the old supervisor waiting, so N refused switches leave N + 1 `--supervise` processes.
    param([int]$Actual, [object[]]$Switches)
    $expected = 1 + @(@($Switches) | Where-Object { Test-SwitchRefused -SwitchEntry $_ }).Count
    if ($Actual -ne $expected) { return @("$Actual --supervise processes, expected $expected (one more for each switch with a refused breakaway)") }
    return @()
}

function Get-OneOkRunProblems {
    # Run A, the one-OK flow (ticket 11.14, AD-17), as two supervisor runs from Split-UpdateSupervisorRuns. -Supervisor = S (`--supervise`, version N): one child of N that scores as run A
    # (the offer, `InstallUpdate`, `UpdateStaged`, the phases idle > downloading > applying), reports readiness, logs `applyUpdate {version N+1}` and ends with exit code 15; S logs
    # `superviseHandoffRequested`, `superviseTaskRepointed` (the exe of N+1), `superviseHandoff {fromVersion N, toVersion N+1, rollbackTo N, supervisorPid = S', breakaway}` and
    # ends as Get-SwitchPathProblems says; it restarts nothing and logs no failure. -NewSupervisor = S' (`--supervise --rollback-to N`, version N+1): one ready child of N+1 (its `start` carries the version: the source of the
    # version of the home screen after the switch) whose every snapshot has `update.available` false, closed with 0 and passed on by S' with 0.
    param([object]$Supervisor, [object]$NewSupervisor, [string]$Current, [string]$Next, [string]$Api, [DateTimeOffset]$NotBefore)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $Supervisor) { return @('the log has no supervisor run of N') }
    $s = @($Supervisor.SEntries)
    $startArgs = @($Supervisor.Start.data.args | ForEach-Object { [string]$_ })
    if (($startArgs -join ' ') -cne '--supervise') { $problems.Add("supervisor: start args [$($startArgs -join ' ')], expected [--supervise]") }
    if ([string]$Supervisor.Start.data.version -cne $Current) { $problems.Add("supervisor: start version '$($Supervisor.Start.data.version)', expected '$Current'") }
    if ((ConvertTo-UtcOffset $Supervisor.Start.ts) -lt $NotBefore) { $problems.Add('supervisor: the start entry is older than this check') }
    $children = @($Supervisor.Children)
    if ($children.Count -ne 1) { $problems.Add("supervisor: $($children.Count) children, expected 1 (nothing restarts before a handoff)") }
    else {
        $old = $children[0]
        $entries = @($old.Entries)
        foreach ($problem in (Get-UpdateRunProblems -Entries $entries -Kind 'A' -Current $Current -Next $Next -Api $Api -NotBefore $NotBefore)) { $problems.Add("child of N: $problem") }
        $ready = @($entries | Where-Object { $_.msg -ceq 'readySignaled' })
        if ($ready.Count -ne 1) { $problems.Add("child of N: $($ready.Count) readySignaled entries, expected 1") }
        elseif ([int]$ready[0].data.supervisorPid -ne [int]$Supervisor.Pid) { $problems.Add("child of N: readySignaled supervisorPid $($ready[0].data.supervisorPid), expected $($Supervisor.Pid)") }
        $applied = @($entries | Where-Object { $_.msg -ceq 'applyUpdate' })
        if ($applied.Count -ne 1) { $problems.Add("child of N: $($applied.Count) applyUpdate entries, expected 1") }
        elseif ([string]$applied[0].data.version -cne $Next) { $problems.Add("child of N: applyUpdate version '$($applied[0].data.version)', expected '$Next'") }
        foreach ($name in @('applyUpdateRejected', 'applyUpdateFailed')) {
            if (@($entries | Where-Object { $_.msg -ceq $name }).Count -ne 0) { $problems.Add("child of N: an $name entry") }
        }
        if ($null -eq $old.Stop) { $problems.Add('child of N: no stop entry') }
        elseif ([int]$old.Stop.data.exitCode -ne 15) { $problems.Add("child of N: stop exitCode $($old.Stop.data.exitCode), expected 15 (apply update)") }
        $readyOfS = @($s | Where-Object { $_.msg -ceq 'superviseChildReady' -and [int]$_.data.pid -eq [int]$old.Pid })
        if ($readyOfS.Count -ne 1) { $problems.Add("supervisor: $($readyOfS.Count) superviseChildReady entries for the child of N, expected 1") }
    }
    foreach ($name in @('supervisorChildExited', 'superviseChildExited', 'superviseHandoffFailed')) {
        if (@($s | Where-Object { $_.msg -ceq $name }).Count -ne 0) { $problems.Add("supervisor: a $name entry, expected none (the handoff is not a failure and not an intended end of the child)") }
    }
    $requested = @($s | Where-Object { $_.msg -ceq 'superviseHandoffRequested' })
    if ($requested.Count -ne 1) { $problems.Add("supervisor: $($requested.Count) superviseHandoffRequested entries, expected 1") }
    elseif ([string]$requested[0].data.version -cne $Next) { $problems.Add("supervisor: superviseHandoffRequested version '$($requested[0].data.version)', expected $Next") }
    $repointed = @($s | Where-Object { $_.msg -ceq 'superviseTaskRepointed' })
    if ($repointed.Count -ne 1) { $problems.Add("supervisor: $($repointed.Count) superviseTaskRepointed entries, expected 1") }
    elseif (-not ([string]$repointed[0].data.exe).EndsWith("\$Next\MediaStation.exe", [StringComparison]::OrdinalIgnoreCase)) { $problems.Add("supervisor: superviseTaskRepointed exe '$($repointed[0].data.exe)' is not the exe of $Next") }
    $handoff = @($s | Where-Object { $_.msg -ceq 'superviseHandoff' })
    if ($handoff.Count -ne 1) { $problems.Add("supervisor: $($handoff.Count) superviseHandoff entries, expected 1") }
    else {
        $d = $handoff[0].data
        if ([string]$d.fromVersion -cne $Current) { $problems.Add("supervisor: superviseHandoff fromVersion '$($d.fromVersion)', expected $Current") }
        if ([string]$d.toVersion -cne $Next) { $problems.Add("supervisor: superviseHandoff toVersion '$($d.toVersion)', expected $Next") }
        if ([string]$d.rollbackTo -cne $Current) { $problems.Add("supervisor: superviseHandoff rollbackTo '$($d.rollbackTo)', expected $Current") }
        if ($null -ne $NewSupervisor -and [int]$d.supervisorPid -ne [int]$NewSupervisor.Pid) { $problems.Add("supervisor: superviseHandoff supervisorPid $($d.supervisorPid), expected the new supervisor $($NewSupervisor.Pid)") }
    }
    if ($handoff.Count -eq 1 -and $null -ne $NewSupervisor) { foreach ($problem in (Get-SwitchPathProblems -OldRun $Supervisor -NewRun $NewSupervisor -SwitchEntry $handoff[0] -OldStop $Supervisor.Stop -Label 'supervisor')) { $problems.Add($problem) } }
    elseif ($null -eq $Supervisor.Stop) { $problems.Add('supervisor: no stop entry of its own') }
    elseif ([int]$Supervisor.Stop.data.exitCode -ne 0) { $problems.Add("supervisor: stop exitCode $($Supervisor.Stop.data.exitCode), expected 0 (an intended end)") }
    foreach ($entry in $s) {
        # `superviseBreakawayRefused` is judged by the path of the switch.
        if (($entry.level -ceq 'warn' -or $entry.level -ceq 'error') -and $entry.msg -cne 'superviseBreakawayRefused') { $problems.Add("supervisor: $($entry.level) entry '$($entry.msg)'") }
    }

    if ($null -eq $NewSupervisor) { $problems.Add('the log has no supervisor run of N+1 after the handoff'); return $problems.ToArray() }
    $n = @($NewSupervisor.SEntries)
    $newArgs = @($NewSupervisor.Start.data.args | ForEach-Object { [string]$_ })
    if (($newArgs -join ' ') -cne "--supervise --rollback-to $Current") { $problems.Add("new supervisor: start args [$($newArgs -join ' ')], expected [--supervise --rollback-to $Current]") }
    if ([string]$NewSupervisor.Start.data.version -cne $Next) { $problems.Add("new supervisor: start version '$($NewSupervisor.Start.data.version)', expected '$Next'") }
    $newChildren = @($NewSupervisor.Children)
    if ($newChildren.Count -ne 1) { $problems.Add("new supervisor: $($newChildren.Count) children, expected 1") }
    else {
        $new = $newChildren[0]
        $entries = @($new.Entries)
        $newStartArgs = @($entries[0].data.args | ForEach-Object { [string]$_ })
        if ($newStartArgs.Count -ne 0) { $problems.Add("child of N+1: start args [$($newStartArgs -join ' ')], expected none") }
        # The version of the home screen after the switch comes from the `start` entry of the child (decision of AD-17 in the entry of the ticket).
        if ([string]$entries[0].data.version -cne $Next) { $problems.Add("child of N+1: start version '$($entries[0].data.version)', expected '$Next'") }
        $ready = @($entries | Where-Object { $_.msg -ceq 'readySignaled' })
        if ($ready.Count -ne 1) { $problems.Add("child of N+1: $($ready.Count) readySignaled entries, expected 1") }
        elseif ([int]$ready[0].data.supervisorPid -ne [int]$NewSupervisor.Pid) { $problems.Add("child of N+1: readySignaled supervisorPid $($ready[0].data.supervisorPid), expected $($NewSupervisor.Pid)") }
        $snapshots = @($entries | Where-Object { $_.msg -ceq 'snapshotPublished' })
        if ($snapshots.Count -lt 1) { $problems.Add('child of N+1: no snapshotPublished (the home screen of N+1 never showed)') }
        foreach ($snapshot in $snapshots) {
            if ($snapshot.data.update.available -ne $false) { $problems.Add("child of N+1: a snapshot with update.available '$($snapshot.data.update.available)' (rev $($snapshot.data.rev)), expected false") }
        }
        if (@($entries | Where-Object { $_.msg -ceq 'updateAvailable' }).Count -ne 0) { $problems.Add('child of N+1: an updateAvailable entry') }
        if ($null -eq $new.Stop) { $problems.Add('child of N+1: no stop entry') }
        elseif ([int]$new.Stop.data.exitCode -ne 0) { $problems.Add("child of N+1: stop exitCode $($new.Stop.data.exitCode), expected 0") }
        foreach ($entry in $entries) {
            if (($entry.level -ceq 'warn' -or $entry.level -ceq 'error') -and @('appIconMissing', 'mutexAbandoned') -cnotcontains [string]$entry.msg) { $problems.Add("child of N+1: $($entry.level) entry '$($entry.msg)' is not in the list") }
        }
        $readyOfS = @($n | Where-Object { $_.msg -ceq 'superviseChildReady' -and [int]$_.data.pid -eq [int]$new.Pid })
        if ($readyOfS.Count -ne 1) { $problems.Add("new supervisor: $($readyOfS.Count) superviseChildReady entries for the child of N+1, expected 1") }
    }
    if ($null -eq $NewSupervisor.Stop) { $problems.Add('new supervisor: no stop entry') }
    elseif ([int]$NewSupervisor.Stop.data.exitCode -ne 0) { $problems.Add("new supervisor: stop exitCode $($NewSupervisor.Stop.data.exitCode), expected 0") }
    foreach ($name in @('supervisorChildExited', 'superviseRollback', 'superviseRolledBack', 'superviseVersionRejected')) {
        if (@($n | Where-Object { $_.msg -ceq $name }).Count -ne 0) { $problems.Add("new supervisor: a $name entry (N+1 was treated as a failed start)") }
    }
    foreach ($entry in $n) {
        if ($entry.level -ceq 'warn' -or $entry.level -ceq 'error') { $problems.Add("new supervisor: $($entry.level) entry '$($entry.msg)'") }
    }
    return $problems.ToArray()
}

function Get-FailedUpdateStatus {
    # The line under the button in the phase `failed` (EXPERIENCE.md, Voice and Tone). Escapes, so Windows PowerShell 5.1 reads this file the same as pwsh.
    return [regex]::Unescape('Nie uda\u0142o si\u0119 pobra\u0107 aktualizacji. Wci\u015bnij OK, \u017ceby spr\u00f3bowa\u0107 jeszcze raz.')
}

function Get-ShellViewProblems {
    # The probe of the home screen (the DOM of the shell through CDP): { button, buttonFocused, icon, label, status, tilesFocused }.
    # -Expect hidden = no button and no status line on a page that shows tiles (a blank page proves nothing); offer = the button of the phase idle without focus and one focused tile; focused = the same with the focus on the button and no focused tile;
    # failed = the button with the error icon and the error line, focused (the focus stays on the button after an OK).
    param([object]$View, [ValidateSet('hidden', 'offer', 'focused', 'failed')][string]$Expect, [string]$Version = '')
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $View) { return @('the view of the shell could not be read') }
    if ($Expect -ceq 'hidden') {
        if ([int]$View.tiles -lt 1) { $problems.Add('no tile on the page: it is not the home screen yet') }
        if ($View.button -eq $true) { $problems.Add('the update button is on the home screen, expected none') }
        if ([string]$View.status -cne '') { $problems.Add("the update status line '$($View.status)' is on the home screen, expected none") }
        return $problems.ToArray()
    }
    if ($View.button -ne $true) { return @('no update button on the home screen') }
    $icon = if ($Expect -ceq 'failed') { 'error' } else { 'download' }
    $status = if ($Expect -ceq 'failed') { Get-FailedUpdateStatus } else { "Nowa wersja $Version" }
    if ([string]$View.icon -cne $icon) { $problems.Add("button icon '$($View.icon)', expected '$icon'") }
    if ([string]$View.label -cne 'Zaktualizuj') { $problems.Add("button label '$($View.label)', expected 'Zaktualizuj'") }
    if ([string]$View.status -cne $status) { $problems.Add("status line '$($View.status)', expected '$status'") }
    if ($Expect -ceq 'offer') {
        if ($View.buttonFocused -ne $false) { $problems.Add('the button has the focus before the user moved it there (the offer must not take the focus)') }
        if ([int]$View.tilesFocused -ne 1) { $problems.Add("$($View.tilesFocused) focused tiles, expected 1") }
    }
    else {
        if ($View.buttonFocused -ne $true) { $problems.Add('the button has no focus') }
        if ([int]$View.tilesFocused -ne 0) { $problems.Add("$($View.tilesFocused) focused tiles, expected 0 while the button has the focus") }
    }
    return $problems.ToArray()
}

function Get-UpdateRequestProblems {
    # The requests the stand-in server saw: GET only, only the two kinds of path, the exact User-Agent (of N, and of N+1 when -Next is given: run A ends in the new version), never an Authorization header.
    param([object[]]$Requests, [string]$Current, [string]$Repo, [string]$Next = '')
    $problems = New-Object System.Collections.Generic.List[string]
    $latest = "/repos/$Repo/releases/latest"
    foreach ($request in $Requests) {
        $text = '{0} {1}' -f $request.method, $request.path
        if ($request.hasAuthorization -eq $true) { $problems.Add("an Authorization header on $text") }
        if ([string]$request.method -cne 'GET') { $problems.Add("the method of $text is not GET") }
        $agents = @("MediaStation/$Current")
        if ($Next.Length -gt 0) { $agents += "MediaStation/$Next" }
        if ($agents -cnotcontains [string]$request.userAgent) { $problems.Add("User-Agent '$($request.userAgent)' on $text, expected '$($agents -join "' or '")'") }
        if ([string]$request.path -cne $latest -and [string]$request.path -cnotmatch '^/download/MediaStation-[0-9A-Za-z.-]+-win-x64\.zip(\.sha256)?$') { $problems.Add("an unexpected path $text") }
    }
    return $problems.ToArray()
}

function Get-InstallTreeProblems {
    # After a run: the version folder of N+1 is there with its exe (-Expect present) or not at all (absent); never a `.*` folder or a `.partial` file; staging holds no zip or `.sha256`.
    param([string]$InstallRoot, [string]$Staging, [string]$Next, [ValidateSet('present', 'absent')][string]$Expect)
    $problems = New-Object System.Collections.Generic.List[string]
    $nextDir = Join-Path $InstallRoot $Next
    $exists = Test-Path -LiteralPath $nextDir -PathType Container
    if ($Expect -ceq 'present') {
        if (-not $exists) { $problems.Add("no version folder $nextDir") }
        else {
            $exe = Join-Path $nextDir 'MediaStation.exe'
            if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { $problems.Add("no MediaStation.exe in $nextDir") }
            else {
                $productVersion = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
                if ($productVersion -cne $Next) { $problems.Add("the exe of $Next has ProductVersion '$productVersion'") }
            }
        }
    }
    elseif ($exists) { $problems.Add("the version folder $nextDir exists") }
    foreach ($dir in @(Get-ChildItem -LiteralPath $InstallRoot -Directory -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name.StartsWith('.') })) { $problems.Add("a leftover folder $($dir.FullName)") }
    if (Test-Path -LiteralPath $Staging -PathType Container) {
        foreach ($file in @(Get-ChildItem -LiteralPath $Staging -File -Force)) {
            if ($file.Name -like '*.zip*' -or $file.Name -like '*.sha256*' -or $file.Name -like '*.partial') { $problems.Add("a leftover file in staging: $($file.Name)") }
        }
    }
    return $problems.ToArray()
}

function Get-UpdateJson {
    # The body of the stand-in `releases/latest`: the tag of $Version, both assets under $Origin/download/.
    param([string]$Version, [string]$Origin)
    $zip = "MediaStation-$Version-win-x64.zip"
    $assets = @(
        [ordered]@{ name = $zip; browser_download_url = "$Origin/download/$zip" },
        [ordered]@{ name = "$zip.sha256"; browser_download_url = "$Origin/download/$zip.sha256" })
    return ([ordered]@{ tag_name = "v$Version"; draft = $false; prerelease = $false; assets = $assets } | ConvertTo-Json -Compress -Depth 5)
}

function Get-RunEntriesIfLogged {
    # For the waits of a live run. The data root of the check is new, so its log folder is empty or absent for the first
    # moments of a run, and Get-RunEntries throws then (no mediastation-*.jsonl). No log yet, or a log file that the app
    # still holds open for writing, means no entries yet: the wait goes on until its own deadline.
    param([string]$LogsDir, [int]$ProcessId, [string]$Msg = '')
    if (-not (Test-Path -LiteralPath $LogsDir -PathType Container)) { return @() }
    if (@(Get-ChildItem -LiteralPath $LogsDir -Filter 'mediastation-*.jsonl').Count -eq 0) { return @() }
    try { return @(Get-RunEntries -LogsDir $LogsDir -ProcessId $ProcessId -ThroughOtherStarts -Msg $Msg) }
    catch [System.IO.IOException] { return @() }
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

    $fixture = Join-Path $PSScriptRoot 'fixtures\check-update.fixture.jsonl'
    $current = '0.0.0-selftest'
    $next = '0.0.1-selftest'
    $api = 'http://localhost:5001/repos/check-owner/mediastation-check/releases/latest'
    $before = [DateTimeOffset]::Parse('2026-11-26T11:00:00Z')
    # A is the child of N under the supervisor of run A (the supervisors are 7000 and 7002, the child of N+1 is 7003).
    $pids = @{ A = 7001; B = 7100; C = 7200; R = 7300; D = 7400 }
    $lines = @{}
    foreach ($kind in $pids.Keys) { $lines[$kind] = [string[]](Get-RunEntries -Path $fixture -ProcessId $pids[$kind] -ThroughOtherStarts -Raw) }
    Assert-Case 'fixture slices' ($lines.A.Count -eq 18 -and $lines.B.Count -eq 22 -and $lines.C.Count -eq 6 -and $lines.R.Count -eq 6 -and $lines.D.Count -eq 6) "counts A$($lines.A.Count) B$($lines.B.Count) C$($lines.C.Count) R$($lines.R.Count) D$($lines.D.Count)"

    function Score {
        param([string[]]$Raw, [string]$Kind, [DateTimeOffset]$NotBefore = $before)
        return @(Get-UpdateRunProblems -Entries (ConvertTo-Entries $Raw) -Kind $Kind -Current $current -Next $next -Api $api -NotBefore $NotBefore)
    }
    function Without { param([string[]]$Raw, [string]$Pattern) return [string[]]@($Raw | Where-Object { $_ -cnotlike "*$Pattern*" }) }
    function Mutate { param([string[]]$Raw, [string]$From, [string]$To) return [string[]]@($Raw | ForEach-Object { $_.Replace($From, $To) }) }
    function MutateFirst {
        param([string[]]$Raw, [string]$From, [string]$To)
        $state = @{ Done = $false }
        return [string[]]@($Raw | ForEach-Object { if (-not $state.Done -and $_.Contains($From)) { $state.Done = $true; $_.Replace($From, $To) } else { $_ } })
    }

    foreach ($kind in @('A', 'B', 'C', 'R', 'D')) { Assert-Case "run $kind fixture has no problems" (@(Score $lines[$kind] $kind).Count -eq 0) ((Score $lines[$kind] $kind) -join ' | ') }

    Assert-One 'A without updateAvailable' (Score (Without $lines.A 'updateAvailable') 'A' | Where-Object { $_ -clike '*updateAvailable*' }) 'no updateAvailable'
    Assert-One 'A with a wrong offered version' (Score (Mutate $lines.A '"msg":"updateAvailable","data":{"version":"0.0.1-selftest"' '"msg":"updateAvailable","data":{"version":"0.0.2-selftest"') 'A') "updateAvailable version '0.0.2-selftest'"
    foreach ($kind in @('A', 'B')) {
        $noLead = Score (Without $lines[$kind] '"update":{"available":false') $kind
        Assert-Case "$kind without the snapshot before the offer" ($noLead.Count -eq 0) ($noLead -join ' | ')
    }
    Assert-One 'A without the downloading snapshot' (Score (Without $lines.A '"phase":"downloading"') 'A' | Where-Object { $_ -clike 'snapshot phases*' }) 'snapshot phases'
    Assert-One 'A without updateStaged' (Score (Without $lines.A 'updateStaged') 'A') 'updateStaged entries, expected 1'
    Assert-One 'A with the override missing' (Score (Without $lines.A 'updateApiOverride') 'A') 'updateApiOverride entries'
    Assert-One 'A with another api' (Score (Mutate $lines.A '"api":"http://localhost:5001/repos/check-owner/mediastation-check/releases/latest","current"' '"api":"https://api.github.com/repos/x/y/releases/latest","current"') 'A' | Where-Object { $_ -clike 'updateCheck api*' }) 'updateCheck api'
    Assert-One 'A with the Updater off' (Score (@($lines.A[0]) + @('{"ts":"2026-11-26T12:00:00.500Z","level":"info","src":"update","msg":"updateChecksDisabled","data":{"reason":"notInstalled"}}') + @($lines.A[1..($lines.A.Count - 1)])) 'A' | Where-Object { $_ -clike 'updateChecksDisabled*' }) 'the Updater was off'
    Assert-One 'A with a failure entry' (Score (@($lines.A[0..5]) + @('{"ts":"2026-11-26T12:00:05.000Z","level":"warn","src":"orchestrator","msg":"commandFailed","data":{"cmdId":4,"errorCode":"updateDownloadFailed"}}') + @($lines.A[6..($lines.A.Count - 1)])) 'A' | Where-Object { $_ -clike 'a failure entry*' }) 'a failure entry'
    Assert-One 'A with a stray warning' (Score (@($lines.A[0..5]) + @('{"ts":"2026-11-26T12:00:05.000Z","level":"warn","src":"update","msg":"updateStaleDirLeft","data":{}}') + @($lines.A[6..($lines.A.Count - 1)])) 'A') "'updateStaleDirLeft' is not in the list"
    Assert-One 'A older than the check' (Score $lines.A 'A' ([DateTimeOffset]::Parse('2026-11-26T13:00:00Z'))) 'older than this check'
    Assert-One 'A with an ignored intent' (Score (@($lines.A[0..5]) + @('{"ts":"2026-11-26T12:00:05.000Z","level":"info","src":"orchestrator","msg":"installUpdateIgnored","data":{"phase":"idle","available":false}}') + @($lines.A[6..($lines.A.Count - 1)])) 'A') 'installUpdateIgnored'
    Assert-One 'B without the mismatch entry' (Score (Without $lines.B '"msg":"updateChecksumMismatch"') 'B' | Where-Object { $_ -clike '*updateChecksumMismatch entries*' }) '0 updateChecksumMismatch entries'
    Assert-One 'B with equal sums' (Score (MutateFirst $lines.B '"actual":"ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff"' '"actual":"0000000000000000000000000000000000000000000000000000000000000000"') 'B') 'same expected and actual'
    Assert-One 'B with the staged event' (Score (@($lines.B[0..5]) + @('{"ts":"2026-11-26T12:00:05.000Z","level":"info","src":"update","msg":"updateStaged","data":{"version":"0.0.1-selftest","path":"C:\\i\\0.0.1-selftest"}}') + @($lines.B[6..($lines.B.Count - 1)])) 'B') 'updateStaged although the sum was wrong'
    Assert-One 'B with another error code' (Score (MutateFirst $lines.B '"errorCode":"updateChecksumMismatch"' '"errorCode":"updateDownloadFailed"') 'B') "commandFailed errorCode 'updateDownloadFailed'"
    Assert-One 'C with an offer' (Score (Mutate $lines.C '"reason":"notNewer"' '"reason":"rejected"') 'C') "reason 'rejected', expected 'notNewer'"
    Assert-One 'C with an updateAvailable' (Score (@($lines.C[0..4]) + @('{"ts":"2026-11-26T12:00:05.000Z","level":"info","src":"update","msg":"updateAvailable","data":{"version":"0.0.1-selftest","current":"0.0.0-selftest"}}') + @($lines.C[5..($lines.C.Count - 1)])) 'C' | Where-Object { $_ -clike '*updateAvailable entries*' }) 'updateAvailable entries'
    Assert-One 'R with the reason notNewer' (Score (Mutate $lines.R '"reason":"rejected"' '"reason":"notNewer"') 'R') "reason 'notNewer', expected 'rejected'"
    Assert-One 'D with a wrong reason' (Score (Mutate $lines.D '"reason":"network"' '"reason":"timeout"') 'D') "updateCheckFailed reason 'timeout'"
    Assert-One 'D without the failure entry' (Score (Without $lines.D 'updateCheckFailed') 'D') 'no updateCheckFailed entry'
    Assert-One 'C with updateCheckFailed' (Score (@($lines.C[0..4]) + @('{"ts":"2026-11-26T12:00:05.000Z","level":"warn","src":"update","msg":"updateCheckFailed","data":{"reason":"network"}}') + @($lines.C[5..($lines.C.Count - 1)])) 'C' | Where-Object { $_ -clike 'updateCheckFailed in*' }) 'updateCheckFailed in a run that was answered'

    # Run B with one cycle only: the retry from failed is missing.
    $secondCycle = 0
    $seen = 0
    for ($i = 0; $i -lt $lines.B.Count; $i++) { if ($lines.B[$i].Contains('"cause":"InstallUpdate"')) { $seen++; if ($seen -eq 2) { $secondCycle = $i; break } } }
    $oneCycle = [string[]]@($lines.B[0..($secondCycle - 1)] + @($lines.B[$lines.B.Count - 1]))
    Assert-One 'B with one cycle only' (Score $oneCycle 'B' | Where-Object { $_ -clike 'snapshot phases*' }) 'snapshot phases'

    # Run A as the one-OK flow: both supervisors, the child of N and the child of N+1 (the slice of the fixture up to the start of run B).
    $allLines = [string[]][System.IO.File]::ReadAllLines($fixture)
    $cut = 0
    for ($i = 0; $i -lt $allLines.Count; $i++) { if ($allLines[$i].Contains('"pid":7100,')) { $cut = $i; break } }
    $oneOk = [string[]]@($allLines[0..($cut - 1)])
    Assert-Case 'run A slice of the fixture' ($oneOk.Count -eq 35) "count $($oneOk.Count)"
    function ScoreOneOk {
        param([string[]]$Raw, [DateTimeOffset]$NotBefore = $before)
        $runs = @(Split-UpdateSupervisorRuns -Entries (ConvertTo-Entries $Raw))
        $old = @($runs | Where-Object { $_.Pid -eq 7000 }) | Select-Object -First 1
        $new = @($runs | Where-Object { $_.Pid -eq 7002 }) | Select-Object -First 1
        return @(Get-OneOkRunProblems -Supervisor $old -NewSupervisor $new -Current $current -Next $next -Api $api -NotBefore $NotBefore)
    }
    $runs = @(Split-UpdateSupervisorRuns -Entries (ConvertTo-Entries $oneOk))
    Assert-Case 'run A splits into two supervisors with one child each' ($runs.Count -eq 2 -and $runs[0].Pid -eq 7000 -and $runs[1].Pid -eq 7002 -and $runs[0].Children.Count -eq 1 -and $runs[1].Children.Count -eq 1 -and $runs[0].Children[0].Pid -eq 7001 -and $runs[1].Children[0].Pid -eq 7003) "runs $($runs.Count)"
    Assert-Case 'run A under the supervisor has no problems' (@(ScoreOneOk $oneOk).Count -eq 0) ((ScoreOneOk $oneOk) -join ' | ')
    Assert-One 'one OK without applyUpdate' (ScoreOneOk (Without $oneOk '"msg":"applyUpdate"')) 'applyUpdate entries, expected 1'
    Assert-One 'one OK with the child of N ending with 0 instead of 15' (ScoreOneOk (MutateFirst $oneOk '"msg":"stop","data":{"exitCode":15}' '"msg":"stop","data":{"exitCode":0}')) 'stop exitCode 0, expected 15'
    $at = 0
    for ($i = 0; $i -lt $oneOk.Count; $i++) { if ($oneOk[$i].Contains('"exitCode":15')) { $at = $i; break } }
    $rejected = ScoreOneOk ([string[]]@($oneOk[0..($at - 1)]) + @('{"ts":"2026-11-26T12:00:30.500Z","level":"warn","src":"app","msg":"applyUpdateRejected","data":{"cmdId":5,"reason":"notSupervised"}}') + @($oneOk[$at..($oneOk.Count - 1)]))
    Assert-Case 'one OK with applyUpdateRejected in the child of N' (@($rejected | Where-Object { $_ -clike '*an applyUpdateRejected entry*' }).Count -eq 1) ($rejected -join ' | ')
    Assert-One 'one OK with the new supervisor without --rollback-to' (ScoreOneOk (Mutate $oneOk '"args":["--supervise","--rollback-to","0.0.0-selftest"]' '"args":["--supervise"]')) 'new supervisor: start args'
    Assert-One 'one OK with the child of N+1 of the old version' (ScoreOneOk (Mutate $oneOk '"version":"0.0.1-selftest","pid":7003' '"version":"0.0.0-selftest","pid":7003')) 'child of N+1: start version'
    $newStart = 0
    for ($i = 0; $i -lt $oneOk.Count; $i++) { if ($oneOk[$i].Contains('"pid":7003,')) { $newStart = $i; break } }
    $availableAfter = [string[]]@($oneOk[0..$newStart]) + @($oneOk[($newStart + 1)..($oneOk.Count - 1)] | ForEach-Object { $_.Replace('"update":{"available":false', '"update":{"available":true') })
    Assert-One 'one OK with an offer on the home screen of N+1' (ScoreOneOk $availableAfter) 'update.available'
    Assert-One 'one OK without superviseHandoff' (ScoreOneOk (Without $oneOk '"msg":"superviseHandoff"')) 'superviseHandoff entries, expected 1'
    Assert-One 'one OK with the causes in a wrong order' (ScoreOneOk (Mutate $oneOk '"cause":"InstallUpdate"' '"cause":"UpdateStaged"')) 'updateState causes'
    Assert-One 'one OK with a handoff to another pid' (ScoreOneOk (MutateFirst $oneOk '"supervisorPid":7002' '"supervisorPid":7999')) 'superviseHandoff supervisorPid'
    Assert-One 'one OK with the task repointed to N' (ScoreOneOk (Mutate $oneOk '\\0.0.1-selftest\\MediaStation.exe' '\\0.0.0-selftest\\MediaStation.exe')) 'superviseTaskRepointed exe'
    Assert-Case 'one OK without the new supervisor' (@(Get-OneOkRunProblems -Supervisor $runs[0] -NewSupervisor $null -Current $current -Next $next -Api $api -NotBefore $before).Count -ge 1)

    # Ticket backlog-52 (DW-402): the envelope of an entry has the pid of its writer, so the split takes the entry by pid. Run A of the fixture has the order of ticket 14.2.
    function Test-At { param([object]$Entry, [string]$Ts) return ($null -ne $Entry -and (ConvertTo-UtcOffset $Entry.ts) -eq [DateTimeOffset]::Parse($Ts)) }
    Assert-Case 'split by pid: superviseHandoff and the stop of the order of 14.2 are in the run of the old supervisor' (@($runs[0].SEntries | Where-Object { $_.msg -ceq 'superviseHandoff' }).Count -eq 1 -and (Test-At $runs[0].Stop '2026-11-26T12:00:26.500Z') -and @($runs[1].SEntries | Where-Object { $_.msg -ceq 'superviseHandoff' }).Count -eq 0 -and @($runs[1].Children[0].Entries | Where-Object { $_.msg -ceq 'stop' }).Count -eq 1 -and (Test-At $runs[1].Children[0].Stop '2026-11-26T12:00:33.000Z'))
    $ofNewChild = @(Get-UpdateChildEntries -Entries (ConvertTo-Entries $oneOk) -ChildPid 7003 -Msg 'snapshotPublished')
    Assert-Case 'split by pid: the entries of the child of N+1 reach past the stop of the old supervisor' ($ofNewChild.Count -eq 1) "got $($ofNewChild.Count)"
    $noPid = @(Split-UpdateSupervisorRuns -Entries (ConvertTo-Entries @(
        '{"ts":"2026-11-26T12:00:00.000Z","level":"info","src":"app","msg":"start","data":{"version":"v","pid":100,"args":["--supervise"]}}',
        '{"ts":"2026-11-26T12:00:01.000Z","level":"info","src":"app","msg":"start","data":{"version":"v","pid":101,"args":[]}}',
        '{"ts":"2026-11-26T12:00:02.000Z","level":"info","src":"app","msg":"stop","data":{"exitCode":15}}',
        '{"ts":"2026-11-26T12:00:03.000Z","level":"info","src":"supervise","msg":"superviseHandoff","data":{"supervisorPid":102}}',
        '{"ts":"2026-11-26T12:00:04.000Z","level":"info","src":"app","msg":"stop","data":{"exitCode":0}}',
        '{"ts":"2026-11-26T12:00:05.000Z","level":"info","src":"app","msg":"start","data":{"version":"w","pid":102,"args":["--supervise"]}}',
        '{"ts":"2026-11-26T12:00:06.000Z","level":"info","src":"app","msg":"start","data":{"version":"w","pid":103,"args":[]}}',
        '{"ts":"2026-11-26T12:00:07.000Z","level":"info","src":"app","msg":"stop","data":{"exitCode":0}}')))
    Assert-Case 'split: a log without pid keeps the order rule' ($noPid.Count -eq 2 -and @($noPid[0].SEntries | Where-Object { $_.msg -ceq 'superviseHandoff' }).Count -eq 1 -and [int]$noPid[0].Stop.data.exitCode -eq 0 -and [int]$noPid[0].Children[0].Stop.data.exitCode -eq 15 -and [int]$noPid[1].Children[0].Stop.data.exitCode -eq 0 -and $null -eq $noPid[1].Stop)

    # The path of a refused breakaway (AD-17): the slice of run A with the refusal and the wait added and the stop of the old supervisor after the one of the new.
    $refused = New-Object System.Collections.Generic.List[string]
    $oldStop = ''
    foreach ($line in $oneOk) {
        if ($line.Contains('"ts":"2026-11-26T12:00:26.500Z"')) { $oldStop = $line; continue }
        if ($line.Contains('"pid":7002,"args"')) { $refused.Add('{"ts":"2026-11-26T12:00:21.500Z","level":"warn","src":"supervise","msg":"superviseBreakawayRefused","data":{"win32Error":5},"pid":7000}') }
        $refused.Add($line.Replace('"breakaway":true', '"breakaway":false'))
        if ($line.Contains('"msg":"superviseHandoff"')) { $refused.Add('{"ts":"2026-11-26T12:00:23.100Z","level":"info","src":"supervise","msg":"superviseHandoffWaiting","data":{"supervisorPid":7002},"pid":7000}') }
    }
    $refused.Add($oldStop.Replace('2026-11-26T12:00:26.500Z', '2026-11-26T12:00:35.500Z'))
    $refused = [string[]]$refused.ToArray()
    Assert-Case 'one OK refused: the path of a refused breakaway has no problems' (@(ScoreOneOk $refused).Count -eq 0) ((ScoreOneOk $refused) -join ' | ')
    Assert-One 'one OK refused: the old supervisor ends with another code than the new one' (ScoreOneOk (MutateFirst $refused '"ts":"2026-11-26T12:00:35.500Z","level":"info","src":"app","msg":"stop","data":{"exitCode":0}' '"ts":"2026-11-26T12:00:35.500Z","level":"info","src":"app","msg":"stop","data":{"exitCode":9}')) 'stop exitCode 9, expected the code 0 of the new supervisor'
    $newCode = ScoreOneOk (MutateFirst $refused '"ts":"2026-11-26T12:00:35.000Z","level":"info","src":"app","msg":"stop","data":{"exitCode":0}' '"ts":"2026-11-26T12:00:35.000Z","level":"info","src":"app","msg":"stop","data":{"exitCode":3}')
    Assert-Case 'one OK refused: only the code of the new supervisor changed' (@($newCode | Where-Object { $_ -clike '*expected the code 3 of the new supervisor*' }).Count -eq 1) ($newCode -join ' | ')
    Assert-One 'one OK refused: no superviseHandoff' (ScoreOneOk (Without $refused '"msg":"superviseHandoff"')) 'superviseHandoff entries, expected 1'
    Assert-One 'one OK refused: no superviseBreakawayRefused' (ScoreOneOk (Without $refused '"msg":"superviseBreakawayRefused"')) '0 superviseBreakawayRefused entries'
    Assert-One 'one OK refused: no superviseHandoffWaiting' (ScoreOneOk (Without $refused '"msg":"superviseHandoffWaiting"')) '0 superviseHandoffWaiting entries'
    Assert-One 'one OK refused: superviseHandoffWaiting names another supervisor' (ScoreOneOk (Mutate $refused '"data":{"supervisorPid":7002},"pid":7000' '"data":{"supervisorPid":7999},"pid":7000')) 'superviseHandoffWaiting supervisorPid 7999'
    Assert-One 'one OK refused: the old supervisor ends before the new one' (ScoreOneOk (Mutate $refused '12:00:35.500Z' '12:00:34.500Z')) 'before the new one'
    Assert-One 'one OK refused: superviseBreakawayRefused not on warn' (ScoreOneOk (Mutate $refused '"level":"warn","src":"supervise","msg":"superviseBreakawayRefused"' '"level":"info","src":"supervise","msg":"superviseBreakawayRefused"')) 'superviseBreakawayRefused is level'
    Assert-One 'one OK refused: superviseBreakawayRefused with another Win32 error' (ScoreOneOk (Mutate $refused '"win32Error":5' '"win32Error":87')) 'win32Error 87, expected 5'
    $refusal = [string]@($refused | Where-Object { $_.Contains('"msg":"superviseBreakawayRefused"') })[0]
    $waiting = [string]@($refused | Where-Object { $_.Contains('"msg":"superviseHandoffWaiting"') })[0]
    Assert-One 'one OK refused: superviseBreakawayRefused after the handoff' (ScoreOneOk (@(Without $refused '"msg":"superviseBreakawayRefused"') + @($refusal))) 'superviseBreakawayRefused is after superviseHandoff'
    Assert-One 'one OK refused: superviseHandoffWaiting before the handoff' (ScoreOneOk (@($refused[0..($refused.IndexOf($refusal))]) + @($waiting) + @(Without @($refused[($refused.IndexOf($refusal) + 1)..($refused.Count - 1)]) '"msg":"superviseHandoffWaiting"'))) 'superviseHandoffWaiting is before superviseHandoff'
    $waitFailed = ScoreOneOk (@($refused) + @('{"ts":"2026-11-26T12:00:35.600Z","level":"error","src":"supervise","msg":"superviseHandoffWaitFailed","data":{"supervisorPid":7002},"pid":7000}'))
    Assert-Case 'one OK refused: superviseHandoffWaitFailed' (@($waitFailed | Where-Object { $_ -ceq 'supervisor: a superviseHandoffWaitFailed entry' }).Count -eq 1) ($waitFailed -join ' | ')
    $oldOnly = ScoreOneOk (Without $refused '12:00:35.000Z')
    Assert-Case 'one OK refused: the old supervisor ended but the new one did not' (@($oldOnly | Where-Object { $_ -clike 'supervisor: a stop entry although the new supervisor has none*' }).Count -eq 1) ($oldOnly -join ' | ')
    $reused = @(Get-UpdateChildEntries -Entries (ConvertTo-Entries @(
        '{"ts":"2026-11-26T14:00:00.000Z","level":"info","src":"app","msg":"start","data":{"version":"v","pid":100,"args":["--supervise"]},"pid":100}',
        '{"ts":"2026-11-26T14:00:01.000Z","level":"info","src":"app","msg":"start","data":{"version":"v","pid":101,"args":[]},"pid":101}',
        '{"ts":"2026-11-26T14:00:02.000Z","level":"info","src":"app","msg":"snapshotPublished","data":{},"pid":101}',
        '{"ts":"2026-11-26T14:00:03.000Z","level":"info","src":"app","msg":"start","data":{"version":"w","pid":102,"args":["--supervise"]},"pid":102}',
        '{"ts":"2026-11-26T14:00:04.000Z","level":"info","src":"app","msg":"start","data":{"version":"w","pid":101,"args":[]},"pid":101}')) -ChildPid 101 -Msg 'snapshotPublished')
    Assert-Case 'split by pid: the entries of a reused child pid are those of the newest child' ($reused.Count -eq 0) "got $($reused.Count)"
    $stillRunning = ScoreOneOk (Without (Without $refused '12:00:35.500Z') '12:00:35.000Z')
    Assert-Case 'one OK refused: while the new supervisor runs there is no end of the old one to judge' (@($stillRunning | Where-Object { $_ -clike 'supervisor: *' }).Count -eq 0) ($stillRunning -join ' | ')
    Assert-One 'one OK refused: another warn of the old supervisor is still a problem' (ScoreOneOk (@($refused) + @('{"ts":"2026-11-26T12:00:35.600Z","level":"warn","src":"supervise","msg":"superviseCleanupFailed","data":{},"pid":7000}'))) "supervisor: warn entry 'superviseCleanupFailed'"
    Assert-One 'one OK with a refused-breakaway warn on the path with the breakaway' (ScoreOneOk (@($oneOk) + @('{"ts":"2026-11-26T12:00:35.600Z","level":"warn","src":"supervise","msg":"superviseBreakawayRefused","data":{"win32Error":5},"pid":7000}'))) 'superviseBreakawayRefused'
    Assert-One 'one OK without a breakaway field' (ScoreOneOk (Mutate $oneOk ',"breakaway":true' '')) 'no boolean breakaway field'
    $switchRefused = @(ConvertTo-Entries $refused | Where-Object { $_.msg -ceq 'superviseHandoff' })
    Assert-Case 'supervisor count: two after the refused switch of run A' (@(Get-SupervisorCountProblems -Actual 2 -Switches $switchRefused).Count -eq 0)
    Assert-One 'supervisor count: one process after the refused switch of run A' @(Get-SupervisorCountProblems -Actual 1 -Switches $switchRefused) 'expected 2'

    # The probe of the home screen.
    function View {
        param([hashtable]$Over = @{})
        $v = [ordered]@{ button = $true; buttonFocused = $false; icon = 'download'; label = 'Zaktualizuj'; status = "Nowa wersja $next"; tilesFocused = 1; tiles = 2 }
        foreach ($key in $Over.Keys) { $v[$key] = $Over[$key] }
        return [pscustomobject]$v
    }
    $hiddenView = View @{ button = $false; icon = ''; label = ''; status = '' }
    Assert-Case 'view: hidden' (@(Get-ShellViewProblems -View $hiddenView -Expect 'hidden').Count -eq 0)
    Assert-One 'view: a button that must be hidden' (Get-ShellViewProblems -View (View @{ status = '' }) -Expect 'hidden') 'update button is on the home screen'
    Assert-One 'view: hidden on a page with no tiles' (Get-ShellViewProblems -View (View @{ button = $false; status = ''; tiles = 0 }) -Expect 'hidden') 'no tile on the page'
    Assert-One 'view: a status line that must be hidden' (Get-ShellViewProblems -View (View @{ button = $false }) -Expect 'hidden') 'status line'
    Assert-Case 'view: the offer' (@(Get-ShellViewProblems -View (View) -Expect 'offer' -Version $next).Count -eq 0)
    Assert-One 'view: the offer that took the focus' (Get-ShellViewProblems -View (View @{ buttonFocused = $true }) -Expect 'offer' -Version $next) 'before the user moved it'
    Assert-One 'view: the offer with no focused tile' (Get-ShellViewProblems -View (View @{ tilesFocused = 0 }) -Expect 'offer' -Version $next) '0 focused tiles'
    Assert-One 'view: no button for an offer' (Get-ShellViewProblems -View (View @{ button = $false }) -Expect 'offer' -Version $next) 'no update button'
    Assert-One 'view: a wrong version in the status line' (Get-ShellViewProblems -View (View @{ status = 'Nowa wersja 9.9.9' }) -Expect 'offer' -Version $next) 'status line'
    Assert-Case 'view: the focus on the button' (@(Get-ShellViewProblems -View (View @{ buttonFocused = $true; tilesFocused = 0 }) -Expect 'focused' -Version $next).Count -eq 0)
    Assert-One 'view: focused but the button has no focus' (Get-ShellViewProblems -View (View @{ tilesFocused = 0 }) -Expect 'focused' -Version $next) 'has no focus'
    Assert-One 'view: focused and a tile too' (Get-ShellViewProblems -View (View @{ buttonFocused = $true }) -Expect 'focused' -Version $next) '1 focused tiles'
    $failedView = View @{ icon = 'error'; status = (Get-FailedUpdateStatus); buttonFocused = $true; tilesFocused = 0 }
    Assert-Case 'view: failed' (@(Get-ShellViewProblems -View $failedView -Expect 'failed' -Version $next).Count -eq 0)
    Assert-One 'view: a wrong text on failed' (Get-ShellViewProblems -View (View @{ icon = 'error'; status = 'Blad'; buttonFocused = $true; tilesFocused = 0 }) -Expect 'failed' -Version $next) 'status line'
    Assert-One 'view: the idle icon on failed' (Get-ShellViewProblems -View (View @{ status = (Get-FailedUpdateStatus); buttonFocused = $true; tilesFocused = 0 }) -Expect 'failed' -Version $next) "icon 'download'"
    Assert-One 'view: not read' (Get-ShellViewProblems -View $null -Expect 'offer' -Version $next) 'could not be read'

    $oneOutcome = ConvertTo-Entries @('{"ts":"2026-11-26T12:00:00.000Z","level":"info","src":"update","msg":"updateCheckNoRelease","data":{}}')
    Assert-Case 'run G: one outcome' (@(Get-GitHubRunProblems -Entries $oneOutcome).Count -eq 0)
    Assert-Case 'run G: no outcome' (@(Get-GitHubRunProblems -Entries @()).Count -ge 1)
    $twoOutcomes = ConvertTo-Entries @('{"ts":"2026-11-26T12:00:00.000Z","level":"info","src":"update","msg":"updateCheckNoRelease","data":{}}', '{"ts":"2026-11-26T12:00:01.000Z","level":"info","src":"update","msg":"updateCheckNoUpdate","data":{"reason":"notNewer"}}')
    Assert-One 'run G: two outcomes' @(Get-GitHubRunProblems -Entries $twoOutcomes) '2 outcome entries'
    $withOverride = ConvertTo-Entries @('{"ts":"2026-11-26T12:00:00.000Z","level":"info","src":"update","msg":"updateCheckNoRelease","data":{}}', '{"ts":"2026-11-26T12:00:01.000Z","level":"info","src":"update","msg":"updateApiOverride","data":{"api":"x"}}')
    Assert-One 'run G: the override was set' @(Get-GitHubRunProblems -Entries $withOverride) 'updateApiOverride in run G'

    # The requests of the server.
    $latestPath = "/repos/$CheckRepo/releases/latest"
    $good = @(
        [pscustomobject]@{ method = 'GET'; path = $latestPath; status = 200; userAgent = "MediaStation/$current"; hasAuthorization = $false },
        [pscustomobject]@{ method = 'GET'; path = "/download/MediaStation-$next-win-x64.zip.sha256"; status = 200; userAgent = "MediaStation/$current"; hasAuthorization = $false },
        [pscustomobject]@{ method = 'GET'; path = "/download/MediaStation-$next-win-x64.zip"; status = 200; userAgent = "MediaStation/$current"; hasAuthorization = $false })
    Assert-Case 'requests: the expected ones' (@(Get-UpdateRequestProblems -Requests $good -Current $current -Repo $CheckRepo).Count -eq 0)
    $bad = @($good[0].PSObject.Copy()); $bad[0].hasAuthorization = $true
    Assert-One 'requests: an Authorization header' @(Get-UpdateRequestProblems -Requests $bad -Current $current -Repo $CheckRepo) 'Authorization'
    $bad = @($good[0].PSObject.Copy()); $bad[0].userAgent = 'curl/8'
    Assert-One 'requests: another User-Agent' @(Get-UpdateRequestProblems -Requests $bad -Current $current -Repo $CheckRepo) 'User-Agent'
    $bad = @($good[0].PSObject.Copy()); $bad[0].userAgent = "MediaStation/$next"
    Assert-One 'requests: the User-Agent of N+1 without -Next' @(Get-UpdateRequestProblems -Requests $bad -Current $current -Repo $CheckRepo) 'User-Agent'
    Assert-Case 'requests: the User-Agent of N+1 with -Next' (@(Get-UpdateRequestProblems -Requests $bad -Current $current -Repo $CheckRepo -Next $next).Count -eq 0)
    $bad = @($good[0].PSObject.Copy()); $bad[0].method = 'POST'
    Assert-One 'requests: a POST' @(Get-UpdateRequestProblems -Requests $bad -Current $current -Repo $CheckRepo) 'not GET'
    $bad = @($good[0].PSObject.Copy()); $bad[0].path = '/repos/other/x/releases/latest'
    Assert-One 'requests: another repo' @(Get-UpdateRequestProblems -Requests $bad -Current $current -Repo $CheckRepo) 'unexpected path'

    # The install tree.
    $work = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-update-selftest-' + [guid]::NewGuid().ToString('N'))
    try {
        $root = Join-Path $work 'install'
        $staging = Join-Path $work 'staging'
        [void](New-Item -ItemType Directory -Path (Join-Path $root $current), $staging -Force)
        Assert-Case 'install tree: nothing there for an absent version' (@(Get-InstallTreeProblems -InstallRoot $root -Staging $staging -Next $next -Expect 'absent').Count -eq 0)
        Assert-One 'install tree: a version folder that must be absent' @(Get-InstallTreeProblems -InstallRoot $root -Staging $staging -Next $next -Expect 'present') 'no version folder'
        [void](New-Item -ItemType Directory -Path (Join-Path $root $next) -Force)
        Assert-One 'install tree: a folder that must be absent exists' @(Get-InstallTreeProblems -InstallRoot $root -Staging $staging -Next $next -Expect 'absent') 'exists'
        Assert-One 'install tree: a folder with no exe' @(Get-InstallTreeProblems -InstallRoot $root -Staging $staging -Next $next -Expect 'present') 'no MediaStation.exe'
        Remove-Item -LiteralPath (Join-Path $root $next) -Recurse -Force
        [void](New-Item -ItemType Directory -Path (Join-Path $root ".$next.partial-abc") -Force)
        Assert-One 'install tree: a leftover partial folder' @(Get-InstallTreeProblems -InstallRoot $root -Staging $staging -Next $next -Expect 'absent') 'leftover folder'
        Remove-Item -LiteralPath (Join-Path $root ".$next.partial-abc") -Recurse -Force
        [System.IO.File]::WriteAllText((Join-Path $staging "MediaStation-$next-win-x64.zip.partial"), 'x')
        Assert-One 'install tree: a file left in staging' @(Get-InstallTreeProblems -InstallRoot $root -Staging $staging -Next $next -Expect 'absent') 'leftover file in staging'
    }
    finally { if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue } }

    # The JSON of the stand-in.
    $json = Get-UpdateJson -Version $next -Origin 'http://localhost:5001' | ConvertFrom-Json
    Assert-Case 'stand-in json: tag, flags and two assets' ($json.tag_name -ceq "v$next" -and $json.draft -eq $false -and $json.prerelease -eq $false -and $json.assets.Count -eq 2 -and $json.assets[1].browser_download_url -ceq "http://localhost:5001/download/MediaStation-$next-win-x64.zip.sha256")

    # The waits of a live run: no log yet is no entries, not an abort (E2E 1: the log folder of the check is new and empty).
    $logWork = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-update-selftest-' + [guid]::NewGuid().ToString('N'))
    try {
        $noFolder = Join-Path $logWork 'logs'
        Assert-Case 'wait: a log folder that is absent' (@(Get-RunEntriesIfLogged -LogsDir $noFolder -ProcessId 7000).Count -eq 0)
        [void](New-Item -ItemType Directory -Path $noFolder -Force)
        Assert-Case 'wait: a log folder with no log file' (@(Get-RunEntriesIfLogged -LogsDir $noFolder -ProcessId 7000).Count -eq 0)
        Copy-Item -LiteralPath $fixture -Destination (Join-Path $noFolder 'mediastation-2026-11-26.jsonl')
        Assert-Case 'wait: a log file of another pid' (@(Get-RunEntriesIfLogged -LogsDir $noFolder -ProcessId 1).Count -eq 0)
        Assert-Case 'wait: a log file with the run' (@(Get-RunEntriesIfLogged -LogsDir $noFolder -ProcessId 7000 -Msg 'updateAvailable').Count -eq 1)
    }
    finally { if (Test-Path -LiteralPath $logWork) { Remove-Item -LiteralPath $logWork -Recurse -Force -ErrorAction SilentlyContinue } }

    # The user's log must hold no start entry of the check's processes.
    $userLines = @('{"ts":"2026-11-26T12:00:00.000Z","level":"info","src":"app","msg":"start","data":{"version":"1.0.0","pid":100,"args":[]}}')
    Assert-One 'user log: a start of a check pid' @(Get-UserLogStartProblems -Lines $userLines -Since $before -Pids @(100)) 'pid 100'
    Assert-Case 'user log: another pid' (@(Get-UserLogStartProblems -Lines $userLines -Since $before -Pids @(200)).Count -eq 0)

    # AD-22: the STEP lines of Write-RunSteps for the facts of a run, read back from its output (`6>&1`) and counted by Get-StepLineProblems against $Steps.
    function Get-RunStepLines {
        param([string[]]$Pass = @(), [string[]]$Fail = @(), [string[]]$Begun = @(), [string[]]$Skipped = @(), [string]$Reason = '')
        $results = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Pass) { $results[$id] = 'PASS' }
        foreach ($id in $Fail) { $results[$id] = 'FAIL' }
        # Not `$begun`: a variable name has no case, so it would be the parameter $Begun.
        $begunSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        foreach ($id in $Begun) { [void]$begunSet.Add($id) }
        $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
        return @(& { Write-RunSteps -Results $results -Begun $begunSet -NotApplicable $Skipped -Reason $Reason -Ledger $ledger } 6>&1 | ForEach-Object { [string]$_ })
    }
    function Assert-StepLines {
        # -Default is the end of the line of each step (for example 'PASS'), -Tail the end of the line of the steps that differ, by step.
        param([string]$Name, [string[]]$Lines, [string]$Default, [hashtable]$Tail = @{}, [bool]$InOrder = $true)
        $expected = @($Steps | ForEach-Object { if ($Tail.ContainsKey($_)) { "STEP $_ $($Tail[$_])" } else { "STEP $_ $Default" } })
        $problems = @(Get-StepLineProblems -Lines $Lines -Steps $Steps)
        Assert-Case $Name (($Lines -join "`n") -ceq ($expected -join "`n") -and $problems.Count -eq 0 -and $InOrder) "STEP lines [$($Lines -join ' | ')], expected [$($expected -join ' | ')], problems [$($problems -join ' | ')], before the VERDICT line $InOrder"
    }
    $all = @('0', '1', '2', '3', 'A', 'B', 'C', 'R', 'S', 'D', 'G', 'Z')
    $noG = @('0', '1', '2', '3', 'A', 'B', 'C', 'R', 'S', 'D', 'Z')
    Assert-StepLines 'steps: a full run with -GitHub' (Get-RunStepLines -Pass $all) 'PASS'
    Assert-StepLines 'steps: a full run without -GitHub' (Get-RunStepLines -Pass $noG -Skipped @('G')) 'PASS' @{ 'G' = 'NOT-APPLICABLE not-selected' }
    Assert-StepLines 'steps: a problem in run B' (Get-RunStepLines -Pass @('0', '1', '2', '3', 'A', 'C', 'R', 'S', 'D', 'Z') -Fail @('B') -Skipped @('G')) 'PASS' @{ 'B' = 'FAIL'; 'G' = 'NOT-APPLICABLE not-selected' }
    Assert-StepLines 'steps: the stand-in server does not work' (Get-RunStepLines -Pass @('0', '1', '2', 'Z') -Fail @('3') -Begun @('1', '2', '3', 'Z') -Skipped @('G')) 'FAIL' @{ '0' = 'PASS'; '1' = 'PASS'; '2' = 'PASS'; 'G' = 'NOT-APPLICABLE not-selected'; 'Z' = 'PASS' }
    Assert-StepLines 'steps: run aborted in run D' (Get-RunStepLines -Pass @('0', '1', '2', '3', 'A', 'B', 'C', 'R', 'S', 'Z') -Begun @('1', '2', '3', 'A', 'B', 'C', 'R', 'S', 'D', 'Z') -Skipped @('G')) 'PASS' @{ 'D' = 'FAIL'; 'G' = 'NOT-APPLICABLE not-selected' }
    Assert-StepLines 'steps: a cleanup problem' (Get-RunStepLines -Pass @('0', '1', '2', '3', 'A', 'B', 'C', 'R', 'S', 'D') -Fail @('Z') -Skipped @('G')) 'PASS' @{ 'Z' = 'FAIL'; 'G' = 'NOT-APPLICABLE not-selected' }
    Assert-StepLines 'steps: lock' (Get-RunStepLines -Skipped @('G') -Reason 'lock') 'COULD-NOT-RUN lock' @{ 'G' = 'NOT-APPLICABLE not-selected' }
    Assert-StepLines 'steps: busy' (Get-RunStepLines -Skipped @('G') -Reason 'busy') 'COULD-NOT-RUN busy' @{ 'G' = 'NOT-APPLICABLE not-selected' }
    Assert-StepLines 'steps: no step began and no reason fits' (Get-RunStepLines -Skipped @('G')) 'FAIL' @{ 'G' = 'NOT-APPLICABLE not-selected' }

    # AD-22: this script (without -GitHub) as a child of this edition on a foreground.lock that this process holds. The lock is the first step of the preflight and the run creates
    # nothing before it, so the child ends at once: exit 2, one VERDICT line, no logs and no evidence folder. The preflight with a held mutex stays in-process
    # (the child would reject a real start of MediaStation on this machine).
    $lockWork = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) ('Temp\ms-check-update-selftest-lock-' + [guid]::NewGuid().ToString('N'))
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
        $afterVerdict = $false
        foreach ($line in $childOut) {
            if ($line.StartsWith('VERDICT ', [StringComparison]::Ordinal)) { $seenVerdict = $true }
            elseif ($seenVerdict -and $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { $afterVerdict = $true }
        }
        $noFolders = -not (Test-Path -LiteralPath (Join-Path $lockWork 'evidence')) -and -not (Test-Path -LiteralPath (Join-Path $lockWork 'logs'))
        Assert-Case 'held foreground.lock' ($childCode -eq 2 -and $verdicts.Count -eq 1 -and $verdicts[0] -ceq 'VERDICT could not run: foreground.lock still held after 0 minutes' -and $noFolders) $(if ($childNote -like 'the lock file is not held*') { $childNote } else { "$childNote, evidence or logs folder left: $(-not $noFolders)" })
        if ($childNote -like 'the lock file is not held*') { Assert-Case 'steps: held foreground.lock' $false $childNote }
        else { Assert-StepLines 'steps: held foreground.lock' $stepLines 'COULD-NOT-RUN lock' @{ 'G' = 'NOT-APPLICABLE not-selected' } ($seenVerdict -and -not $afterVerdict) }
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
$tmp = Join-Path $localApp "Temp\ms-check-update-$unique"
$taskName = "MediaStation-Check-$unique"
$current = "0.0.0-check.$stamp"
$next = "0.0.1-check.$stamp"
$userDataRoot = Join-Path $localApp 'MediaStation'
$dataRoot = Join-Path $tmp 'data'
$checkLogsDir = Join-Path $dataRoot 'logs'
$stagingDir = Join-Path $dataRoot 'staging'
$installRoot = Join-Path $tmp 'install'
$versionDir = Join-Path $installRoot $current
$exePath = Join-Path $versionDir 'MediaStation.exe'
$serverDir = Join-Path $tmp 'server'
$filesDir = Join-Path $serverDir 'files'
$latestFile = Join-Path $serverDir 'latest.json'
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('update-evidence-' + $stamp) } else { $EvidenceDir }
$stepsJsonl = Join-Path $evidenceDir 'steps.jsonl'
$requestsPath = Join-Path $serverDir 'requests.jsonl'
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $stepsJsonl -LockPath $LockPath -LockWaitMinutes $LockWaitMinutes

function Read-Requests {
    # The server appends from its own runspace, so the file is opened with sharing.
    if (-not (Test-Path -LiteralPath $requestsPath)) { return @() }
    $stream = [System.IO.File]::Open($requestsPath, 'Open', 'Read', 'ReadWrite')
    try { $text = (New-Object System.IO.StreamReader($stream, $utf8)).ReadToEnd() } finally { $stream.Dispose() }
    return @($text -split "`n" | Where-Object { $_.Trim().Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json })
}

# --- The stand-in server (its own runspace, so nothing here waits on it) ---

$script:listener = $null
$script:server = $null

function Start-StandInServer {
    param([int]$Port)
    $script:listener = New-Object System.Net.HttpListener
    $script:listener.Prefixes.Add("http://localhost:$Port/")
    $script:listener.Start()
    $script:server = [powershell]::Create().AddScript({
        param($Listener, $FilesDir, $LatestFile, $Repo, $RequestsPath)
        $encoding = New-Object System.Text.UTF8Encoding $false
        while ($Listener.IsListening) {
            try { $context = $Listener.GetContext() } catch { return }
            $status = 404
            try {
                $path = $context.Request.Url.AbsolutePath
                if ($path -ceq "/repos/$Repo/releases/latest" -and [System.IO.File]::Exists($LatestFile)) {
                    $bytes = [System.IO.File]::ReadAllBytes($LatestFile)
                    $context.Response.ContentType = 'application/json'
                    $context.Response.OutputStream.Write($bytes, 0, $bytes.Length)
                    $status = 200
                }
                elseif ($path.StartsWith('/download/')) {
                    $file = Join-Path $FilesDir ([System.IO.Path]::GetFileName([Uri]::UnescapeDataString($path)))
                    if ([System.IO.File]::Exists($file)) {
                        $bytes = [System.IO.File]::ReadAllBytes($file)
                        $context.Response.ContentType = 'application/octet-stream'
                        $context.Response.OutputStream.Write($bytes, 0, $bytes.Length)
                        $status = 200
                    }
                }
            }
            catch { $status = 500 }
            try {
                $context.Response.StatusCode = $status
                $record = [ordered]@{ method = $context.Request.HttpMethod; path = $context.Request.Url.AbsolutePath; status = $status; userAgent = $context.Request.Headers['User-Agent']; hasAuthorization = ($null -ne $context.Request.Headers['Authorization']) }
                [System.IO.File]::AppendAllText($RequestsPath, ($record | ConvertTo-Json -Compress) + "`n", $encoding)
            }
            catch { }
            finally { try { $context.Response.Close() } catch { } }
        }
    }).AddArgument($script:listener).AddArgument($filesDir).AddArgument($latestFile).AddArgument($CheckRepo).AddArgument($requestsPath)
    [void]$script:server.BeginInvoke()
}

function Stop-StandInServer {
    if ($null -ne $script:listener) { try { $script:listener.Stop(); $script:listener.Close() } catch { } }
    if ($null -ne $script:server) { try { $script:server.Stop(); $script:server.Dispose() } catch { } }
    $script:listener = $null
    $script:server = $null
}

# --- CDP to the page of the shell (its WebView2 listens on the port of WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS) ---

function Get-ShellPage {
    # The CDP target of the shell page, or $null while the port or the page does not answer yet.
    param([int]$CdpPort)
    try {
        $client = New-Object System.Net.WebClient
        $client.Proxy = $null
        try { $list = $client.DownloadString("http://127.0.0.1:$CdpPort/json/list") } finally { $client.Dispose() }
        return (@(($list | ConvertFrom-Json) | ForEach-Object { $_ } | Where-Object { $_.type -eq 'page' -and ([string]$_.url) -match ('^https?://' + [regex]::Escape($ShellHost) + '(/|$)') }) | Select-Object -First 1)
    }
    catch { return $null }
}

function Invoke-ShellEvaluate {
    param([int]$CdpPort, [string]$Expression)
    $page = Get-ShellPage -CdpPort $CdpPort
    if ($null -eq $page) { throw 'the shell page is not a CDP target' }
    $cts = New-Object System.Threading.CancellationTokenSource 10000
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    try {
        $socket.Options.Proxy = $null
        [void]$socket.ConnectAsync([Uri][string]$page.webSocketDebuggerUrl, $cts.Token).GetAwaiter().GetResult()
        $request = @{ id = 1; method = 'Runtime.evaluate'; params = @{ expression = $Expression; returnByValue = $true } } | ConvertTo-Json -Compress -Depth 5
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        $buffer = New-Object byte[] 65536
        $text = New-Object System.Text.StringBuilder
        do {
            $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
            [void]$text.Append([System.Text.Encoding]::UTF8.GetString($buffer, 0, $received.Count))
        } while (-not $received.EndOfMessage)
        $reply = $text.ToString() | ConvertFrom-Json
        if ($null -ne $reply.error -or $null -ne $reply.result.exceptionDetails) { throw 'Runtime.evaluate failed in the shell page' }
        return $reply.result.result.value
    }
    finally { $socket.Abort(); $socket.Dispose(); $cts.Dispose() }
}

# The probe of the home screen: the update button, its focus, its icon and label, the status line and the focused tiles, read from the DOM of the shell.
$ShellViewScript = @'
(() => {
  const button = document.querySelector('.update-button');
  const status = document.querySelector('.update-status');
  return JSON.stringify({
    button: button !== null,
    buttonFocused: button !== null && button.classList.contains('update-button--focused'),
    icon: button === null ? '' : (button.querySelector('.material-symbols')?.textContent ?? ''),
    label: button === null ? '' : (button.querySelector('.update-button__label')?.textContent ?? ''),
    status: status === null ? '' : (status.textContent ?? ''),
    tilesFocused: document.querySelectorAll('.tile--focused').length,
    tiles: document.querySelectorAll('.tile').length,
  });
})()
'@

function Get-ShellView {
    param([int]$CdpPort)
    $json = Invoke-ShellEvaluate -CdpPort $CdpPort -Expression $ShellViewScript
    if ([string]::IsNullOrEmpty([string]$json)) { return $null }
    return ($json | ConvertFrom-Json)
}

function Test-ShellView {
    # Polls the probe until it matches -Expect (the shell paints a moment after the snapshot). The last view goes to steps.jsonl, a mismatch is one problem per line in -Found.
    param([int]$CdpPort, [string]$Expect, [string]$Version, [System.Collections.Generic.List[string]]$Found, [string]$Label, [double]$Seconds = 15)
    $state = @{ View = $null; Problems = @() }
    $ok = Wait-For -Seconds $Seconds -Condition {
        try { $state.View = Get-ShellView -CdpPort $CdpPort }
        catch { $state.View = $null; $state.Problems = @("the probe failed: $($_.Exception.Message)"); return $false }
        $state.Problems = @(Get-ShellViewProblems -View $state.View -Expect $Expect -Version $Version)
        return ($state.Problems.Count -eq 0)
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = "view $Label"; status = $(if ($ok) { 'pass' } else { 'fail' }); expect = $Expect; view = $state.View; problems = @($state.Problems) })
    if (-not $ok) { foreach ($problem in $state.Problems) { $Found.Add("${Label}: $problem") } }
    return $ok
}

function Save-ShellShot {
    # The shell in front, then a screenshot of the screen as <Name>.png in the evidence folder (the path is in steps.jsonl).
    param([System.Diagnostics.Process]$App, [string]$Name)
    $App.Refresh()
    Set-Front -Handle (Get-ManagedShellHandle -App $App)
    Start-Sleep -Milliseconds 800
    Save-Evidence -Stage $Name -Shot $Name
}

function Send-UpdateButtonKeys {
    # Up from the tile row to the tab row, Up again to the settings button and Left to the update button (the only way the focus gets there), as the keys of the remote reach the InputHub.
    param([System.Diagnostics.Process]$App)
    Send-ShellTileKey -App $App -Vk 0x26 -Name 'Up (to the tab row)'
    Send-ShellTileKey -App $App -Vk 0x26 -Name 'Up (to the settings button)'
    Send-ShellTileKey -App $App -Vk 0x25 -Name 'Left (to the update button)'
}

function Read-CheckLogLines {
    # Every line of the log of the check's own data root, in order (shared for reading: the app keeps its log open).
    $lines = New-Object System.Collections.Generic.List[string]
    if (-not (Test-Path -LiteralPath $checkLogsDir -PathType Container)) { return @() }
    foreach ($file in @(Get-ChildItem -LiteralPath $checkLogsDir -Filter 'mediastation-*.jsonl' | Sort-Object Name)) {
        $stream = [System.IO.File]::Open($file.FullName, 'Open', 'Read', 'ReadWrite')
        try { $text = (New-Object System.IO.StreamReader($stream, $utf8)).ReadToEnd() } finally { $stream.Dispose() }
        foreach ($line in ($text -split "`n")) { if ($line.Trim().Length -gt 0) { $lines.Add($line.TrimEnd("`r")) } }
    }
    return $lines.ToArray()
}

# --- Running the exe ---

function Start-CheckedApp {
    # The exe of N from its folder, no task start; the two variables are in this process only for the start. -Supervise passes `--supervise` (run A: the exe is the supervisor,
    # which starts the child and takes the handoff of the update); the other runs start the exe with no arguments.
    param([string]$Api, [int]$CdpPort, [switch]$Supervise)
    $savedApi = $env:MEDIASTATION_UPDATE_API
    $savedArgs = $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
    try {
        if ([string]::IsNullOrEmpty($Api)) { Remove-Item Env:\MEDIASTATION_UPDATE_API -ErrorAction SilentlyContinue } else { $env:MEDIASTATION_UPDATE_API = $Api }
        if ($CdpPort -gt 0) { $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "--remote-debugging-port=$CdpPort" } else { Remove-Item Env:\WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS -ErrorAction SilentlyContinue }
        $startParams = @{ FilePath = $exePath; WorkingDirectory = $versionDir; PassThru = $true }
        if ($Supervise) { $startParams.ArgumentList = @('--supervise') }
        return (Start-Process @startParams)
    }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                if ($null -eq $savedApi) { Remove-Item Env:\MEDIASTATION_UPDATE_API -ErrorAction SilentlyContinue } else { $env:MEDIASTATION_UPDATE_API = $savedApi }
            },
            {
                if ($null -eq $savedArgs) { Remove-Item Env:\WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS -ErrorAction SilentlyContinue } else { $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = $savedArgs }
            }
        ) -OnProblem { param($Message) $found.Add($Message) }
    }
}

function Close-CheckedApp {
    param([System.Diagnostics.Process]$Process)
    $Process.Refresh()
    if (-not $Process.HasExited) {
        [void](Wait-For -Seconds 15 -Condition { $Process.Refresh(); $Process.MainWindowHandle -ne [IntPtr]::Zero })
        [void]$Process.CloseMainWindow()
    }
    if (-not (Wait-For -Seconds 30 -Condition { $Process.Refresh(); $Process.HasExited })) { return $false }
    return $true
}

function Set-Settings {
    # settings.json of the check's data root: the sample with update.repo as given.
    param([string]$Repo)
    $settings = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'samples\config\settings.json')) | ConvertFrom-Json
    $settings.update.repo = $Repo
    [System.IO.File]::WriteAllText((Join-Path $dataRoot 'config\settings.json'), ($settings | ConvertTo-Json -Depth 5), $utf8)
}

function Invoke-Run {
    # One run of the exe. Returns the entries and the pid; the scoring stays with the caller. -Api empty means no override (run G).
    param([string]$Name, [string]$Api, [scriptblock]$Drive)
    $cdpPort = Get-FreePort
    $mark = [DateTimeOffset]::UtcNow.AddSeconds(-1)
    $process = Start-CheckedApp -Api $Api -CdpPort $cdpPort
    Note "run ${Name}: pid $($process.Id), CDP port $cdpPort"
    $result = [ordered]@{ Pid = $process.Id; Closed = $false; Mark = $mark; CdpPort = $cdpPort }
    try {
        if (-not (Wait-For -Seconds 60 -What "snapshotPublished of run $Name" -Condition { @(Get-RunEntriesIfLogged -LogsDir $checkLogsDir -ProcessId $process.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw "no snapshotPublished within 60 s (run $Name)" }
        & $Drive $process $cdpPort
    }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                $result.Closed = Close-CheckedApp -Process $process
            },
            {
                if (-not $result.Closed) { Stop-ProcessesUnder -Folder $tmp | Out-Null }
            },
            {
                Save-RunLog -EvidenceDir $evidenceDir -Name $Name -ProcessId $process.Id
            }
        ) -OnProblem { param($Message) $found.Add($Message) }
    }
    return [pscustomobject]$result
}

function Wait-Entry {
    param([int]$ProcessId, [string]$Msg, [double]$Seconds = 30, [scriptblock]$Where = { $true })
    return (Wait-For -Seconds $Seconds -What "$Msg of pid $ProcessId" -Condition { @(Get-RunEntriesIfLogged -LogsDir $checkLogsDir -ProcessId $ProcessId -Msg $Msg | Where-Object -FilterScript $Where).Count -ge 1 })
}

function Wait-ChildEntry {
    # Wait-Entry for a child that started while another supervisor still writes (the child of N+1 in run A): by the split, not by the order of the lines.
    param([int]$ProcessId, [string]$Msg, [double]$Seconds = 30)
    return (Wait-For -Seconds $Seconds -What "$Msg of pid $ProcessId" -Condition { @(Get-UpdateChildEntries -Entries (Read-CheckLog -Folder $checkLogsDir) -ChildPid $ProcessId -Msg $Msg).Count -ge 1 })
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

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$board = Get-CimInstance Win32_BaseBoard
$system = Get-CimInstance Win32_ComputerSystem
$configDir = Join-Path $userDataRoot 'config'
$configHashBefore = Get-FolderHash -Folder $configDir
$programsExisted = Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation')
$userCdpPorts = @(Get-UserCdpPorts -ConfigDir $configDir)
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '0 preflight'; status = 'pass'; computer = $env:COMPUTERNAME; board = $board.Product; model = $system.Model; current = $current; next = $next; task = $taskName; tmp = $tmp; configHash = $configHashBefore; programsFolderExisted = $programsExisted; userCdpPorts = $userCdpPorts; checkDataRoot = $dataRoot })
Save-StepResult -Id '0'
Note ("machine {0} / {1} / {2}; versions {3} -> {4}; task {5}" -f $env:COMPUTERNAME, $board.Product, $system.Model, $current, $next, $taskName)
$notBefore = [DateTimeOffset]::UtcNow.AddSeconds(-1)
$taskRegistered = $false

try {
    [void](New-Item -ItemType Directory -Path $tmp, $filesDir -Force)

    # --- 1. Packages ---
    Add-StepBegin -Id '1'
    $found = New-Found
    $pkgDir = Join-Path $tmp 'pkg'
    $zips = @{}
    foreach ($version in @($current, $next)) {
        $pkg = Invoke-ToolScript (Join-Path $PSScriptRoot 'package.ps1') @('-Version', $version, '-OutDir', $pkgDir)
        [System.IO.File]::WriteAllLines((Join-Path $evidenceDir "package-$version-output.txt"), [string[]]$pkg.Output, $utf8)
        $zip = Join-Path $pkgDir "MediaStation-$version-win-x64.zip"
        $zips[$version] = $zip
        if ($pkg.ExitCode -ne 0) { $found.Add("package.ps1 for $version exit $($pkg.ExitCode)") }
        elseif (-not (Test-Path -LiteralPath $zip) -or -not (Test-Path -LiteralPath "$zip.sha256")) { $found.Add("no zip or .sha256 for $version") }
    }
    Complete-Step -Failures $failures -Name '1 packages' -Found $found -Detail $pkgDir
    Save-StepResult -Id '1' -Found $found
    if ($found.Count -gt 0) { throw 'no packages, the runs cannot start' }

    # --- 2. Install N, the check's own config ---
    Add-StepBegin -Id '2'
    $found = New-Found
    $install = Invoke-ToolScript (Join-Path $PSScriptRoot 'install.ps1') @('-Package', $zips[$current], '-InstallRoot', $installRoot, '-DataRoot', $dataRoot, '-TaskName', $taskName)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'install-output.txt'), [string[]]$install.Output, $utf8)
    $taskRegistered = $null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)
    if ($install.ExitCode -ne 0) { $found.Add("install.ps1 exit $($install.ExitCode)") }
    if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) { $found.Add("no $exePath") }
    if (-not (Test-Path -LiteralPath (Join-Path $installRoot 'install.json'))) { $found.Add('no install.json beside the version folder: the Updater would stay off') }
    Write-CheckConfig -DataRoot $dataRoot -Apps @([ordered]@{ type = 'native'; id = 'update-check-native'; category = 'video'; title = 'Update check'; icon = 'update-check.png'; exe = (Join-Path $tmp 'none\none.exe'); args = @() })
    Set-Settings -Repo $CheckRepo
    Set-CheckContext -LogsDir $checkLogsDir
    Complete-Step -Failures $failures -Name '2 install' -Found $found -Detail $versionDir
    Save-StepResult -Id '2' -Found $found
    if ($found.Count -gt 0) { throw 'N is not installed, the runs cannot start' }

    # --- 3. The stand-in server ---
    Add-StepBegin -Id '3'
    $port = Get-FreePort
    $origin = "http://localhost:$port"
    $api = "$origin/repos/$CheckRepo/releases/latest"
    Copy-Item -LiteralPath $zips[$next] -Destination (Join-Path $filesDir (Split-Path -Leaf $zips[$next])) -Force
    $shaGood = [System.IO.File]::ReadAllText("$($zips[$next]).sha256")
    $shaName = (Split-Path -Leaf $zips[$next]) + '.sha256'
    $firstChar = if ($shaGood[0] -ceq '0') { '1' } else { '0' }
    $shaBad = $firstChar + $shaGood.Substring(1)
    [System.IO.File]::WriteAllText((Join-Path $filesDir $shaName), $shaGood, $utf8)
    [System.IO.File]::WriteAllText($latestFile, (Get-UpdateJson -Version $next -Origin $origin), $utf8)
    Start-StandInServer -Port $port
    Note "stand-in server on $origin"
    $found = New-Found
    try { $probe = Invoke-WebRequest -UseBasicParsing -Uri $api -TimeoutSec 10; if ($probe.StatusCode -ne 200) { $found.Add("the stand-in answered $($probe.StatusCode)") } }
    catch { $found.Add("the stand-in does not answer: $($_.Exception.Message)") }
    # The probe above is the check's own request: not scored.
    if (Test-Path -LiteralPath $requestsPath) { Remove-Item -LiteralPath $requestsPath -Force }
    Complete-Step -Failures $failures -Name '3 server' -Found $found -Detail $origin
    Save-StepResult -Id '3' -Found $found
    if ($found.Count -gt 0) { throw 'the stand-in server does not work' }

    # --- A. Good package, one OK, under a supervisor (ticket 11.14) ---
    # The exe of N is started with `--supervise` (ApplyUpdate is rejected without a supervisor): S starts the child of N, which shows the offer. The check presses Up, Up, Left and Enter on the
    # shell (the keys of the remote reach the InputHub), N downloads, unpacks and hands off to N+1: S starts S' (`--supervise --rollback-to N`) and ends, or waits for S' when the
    # job refused the breakaway (AD-17); S' starts the child of N+1.
    # The test task is registered by install.ps1 but never started: the handoff re-points only it. Both supervisors and both children inherit the two variables of this start.
    Add-StepBegin -Id 'A'
    $found = New-Found
    $cdpPortA = Get-FreePort
    $supervisor = Start-CheckedApp -Api $origin -CdpPort $cdpPortA -Supervise
    Note "run A: supervisor pid $($supervisor.Id), CDP port $cdpPortA"
    $pairA = $null
    $newPairA = $null
    $entriesA = @()
    $versionDirNext = Join-Path $installRoot $next
    try {
        if (-not (Wait-For -Seconds 60 -What 'the supervisor with its child (run A)' -Condition { $script:pairA = Find-SupervisorPair -Folder $versionDir; $null -ne $script:pairA.Supervisor -and [int]$script:pairA.Supervisor.ProcessId -eq $supervisor.Id -and $null -ne $script:pairA.Child })) { throw 'no supervisor with a child of N within 60 s' }
        $oldChild = [int]$script:pairA.Child.ProcessId
        $oldApp = Get-Process -Id $oldChild
        if (-not (Wait-Entry -ProcessId $oldChild -Msg 'snapshotPublished' -Seconds 60)) { throw 'no snapshotPublished of the child of N within 60 s' }
        if (-not (Wait-Entry -ProcessId $oldChild -Msg 'updateState' -Where { [string]$_.data.cause -ceq 'UpdateAvailable' })) { throw 'no updateState for the offer within 30 s' }
        if (-not (Wait-For -Seconds 20 -What 'the shell page as a CDP target' -Condition { $null -ne (Get-ShellPage -CdpPort $cdpPortA) })) { throw 'the shell page is not a CDP target within 20 s' }
        # The offer: the button is there, the focus stays on the tile (the offer never takes it).
        [void](Test-ShellView -CdpPort $cdpPortA -Expect 'offer' -Version $next -Found $found -Label 'A the offer')
        Save-ShellShot -App $oldApp -Name 'A-offer'
        Send-UpdateButtonKeys -App $oldApp
        [void](Test-ShellView -CdpPort $cdpPortA -Expect 'focused' -Version $next -Found $found -Label 'A the focus on the button')
        Save-ShellShot -App $oldApp -Name 'A-focused'
        Send-ShellTileKey -App $oldApp -Vk 0x0D -Name 'OK on the update button'
        if (-not (Wait-Entry -ProcessId $oldChild -Msg 'stop' -Seconds 120)) { throw 'the child of N did not end within 120 s of the OK' }
        # AD-17: the `breakaway` field of superviseHandoff says whether S ends by itself or waits for S'.
        $script:handoffA = $null
        if (-not (Wait-For -Seconds 60 -What 'superviseHandoff of the supervisor of N' -Condition { $script:handoffA = @(Split-UpdateSupervisorRuns -Entries (Read-CheckLog -Folder $checkLogsDir) | Where-Object { $_.Pid -eq $supervisor.Id } | ForEach-Object { $_.SEntries } | Where-Object { $_.msg -ceq 'superviseHandoff' }) | Select-Object -First 1; $null -ne $script:handoffA })) { $found.Add('no superviseHandoff of the supervisor of N within 60 s of the end of its child') }
        $refusedA = Test-SwitchRefused -SwitchEntry $script:handoffA
        if (-not $refusedA -and -not (Wait-For -Seconds 60 -What 'the end of the supervisor of N' -Condition { $supervisor.Refresh(); $supervisor.HasExited })) { $found.Add('the supervisor of N did not end within 60 s of the handoff') }
        if (-not (Wait-For -Seconds 90 -What 'the new supervisor with its child under N+1' -Condition { $script:newPairA = Find-SupervisorPair -Folder $versionDirNext; $null -ne $script:newPairA.Supervisor -and $null -ne $script:newPairA.Child })) { throw 'no supervisor with a child under the folder of N+1 within 90 s of the OK' }
        $newChild = [int]$script:newPairA.Child.ProcessId
        $newApp = Get-Process -Id $newChild
        Note "run A: S' pid $($script:newPairA.Supervisor.ProcessId), the child of N+1 pid $newChild"
        if ($refusedA) {
            $supervisor.Refresh()
            if ($supervisor.HasExited) { $found.Add('the supervisor of N is gone when the new one is found (after a refused breakaway it waits for the new one)') }
        }
        if (-not (Wait-ChildEntry -ProcessId $newChild -Msg 'snapshotPublished' -Seconds 60)) { $found.Add('no snapshotPublished of the child of N+1 within 60 s') }
        if (-not (Wait-ChildEntry -ProcessId $newChild -Msg 'readySignaled' -Seconds 30)) { $found.Add('no readySignaled of the child of N+1 within 30 s') }
        if ($null -ne $script:handoffA) {
            $supervisorCount = @(Get-MediaStationProcessesUnder -Folder $tmp | Where-Object { ([string]$_.CommandLine) -match '--supervise' }).Count
            Note "run A: $supervisorCount --supervise processes after the child of N+1 is ready"
            foreach ($problem in (Get-SupervisorCountProblems -Actual $supervisorCount -Switches @($script:handoffA))) { $found.Add($problem) }
        }
        if (-not (Wait-For -Seconds 20 -What 'the shell page of N+1 as a CDP target' -Condition { $null -ne (Get-ShellPage -CdpPort $cdpPortA) })) { $found.Add('the shell page of N+1 is not a CDP target within 20 s') }
        [void](Test-ShellView -CdpPort $cdpPortA -Expect 'hidden' -Version $next -Found $found -Label 'A the home screen of N+1')
        Save-ShellShot -App $newApp -Name 'A-after'
        foreach ($problem in (Get-TaskProblems -Facts (Get-TaskFacts -TaskName $taskName) -ExePath (Join-Path $versionDirNext 'MediaStation.exe') -VersionDir $versionDirNext -User ([System.Security.Principal.WindowsIdentity]::GetCurrent().Name))) { $found.Add("after the handoff: $problem") }
        # The end: the window of N+1 is closed the way a user would, then S' ends.
        $newApp.Refresh()
        [void]$newApp.CloseMainWindow()
        if (-not (Wait-For -Seconds 60 -What "the end of S'" -Condition { $null -eq (Get-Process -Id ([int]$script:newPairA.Supervisor.ProcessId) -ErrorAction SilentlyContinue) })) { $found.Add("the new supervisor did not end within 60 s of closing the window of N+1") }
        if ($refusedA -and -not (Wait-For -Seconds 60 -What 'the end of the supervisor of N' -Condition { $supervisor.Refresh(); $supervisor.HasExited })) { $found.Add('the supervisor of N did not end within 60 s of the end of the new supervisor') }
    }
    catch { $found.Add("run A aborted: $($_.Exception.Message)") }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                if (-not (Stop-ProcessesUnder -Folder $tmp)) { $found.Add('processes of the temporary folder are still running after run A') }
            },
            {
                $linesA = @(Read-CheckLogLines)
                [System.IO.File]::WriteAllLines((Join-Path $evidenceDir 'run-A.jsonl'), [string[]]$linesA, $utf8)
                $script:entriesA = @(ConvertTo-Entries $linesA)
            }
        ) -OnProblem { param($Message) $found.Add($Message) }
    }
    $runsA = @(Split-UpdateSupervisorRuns -Entries $entriesA)
    $oldRun = @($runsA | Where-Object { $_.Pid -eq $supervisor.Id }) | Select-Object -First 1
    $handoffEntry = if ($null -ne $oldRun) { @($oldRun.SEntries | Where-Object { $_.msg -ceq 'superviseHandoff' }) | Select-Object -First 1 } else { $null }
    $newRun = if ($null -ne $handoffEntry) { @($runsA | Where-Object { $_.Pid -eq [int]$handoffEntry.data.supervisorPid }) | Select-Object -First 1 } else { $null }
    foreach ($problem in (Get-OneOkRunProblems -Supervisor $oldRun -NewSupervisor $newRun -Current $current -Next $next -Api $api -NotBefore $notBefore)) { $found.Add($problem) }
    foreach ($problem in (Get-InstallTreeProblems -InstallRoot $installRoot -Staging $stagingDir -Next $next -Expect 'present')) { $found.Add($problem) }
    if ($null -ne $newRun -and @($newRun.Children).Count -eq 1) {
        $newStart = @($newRun.Children)[0].Entries[0]
        $remarks.Add("run A: the child of N+1 logged start version $($newStart.data.version); the task of the check points to $((Get-TaskFacts -TaskName $taskName).Execute) after the handoff.")
    }
    Complete-Step -Failures $failures -Name 'A run A (one OK under a supervisor)' -Found $found
    Save-StepResult -Id 'A' -Found $found
    # The next runs start from N alone.
    Remove-Item -LiteralPath $versionDirNext -Recurse -Force -ErrorAction SilentlyContinue

    # --- B. Wrong sum, the Intent by keys, then a retry from failed ---
    Add-StepBegin -Id 'B'
    $found = New-Found
    [System.IO.File]::WriteAllText((Join-Path $filesDir $shaName), $shaBad, $utf8)
    $run = Invoke-Run -Name 'B' -Api $origin -Drive {
        param($process, $cdpPort)
        if (-not (Wait-Entry -ProcessId $process.Id -Msg 'updateState' -Where { [string]$_.data.cause -ceq 'UpdateAvailable' })) { throw 'no updateState for the offer within 30 s' }
        if (-not (Wait-For -Seconds 20 -What 'the shell page as a CDP target' -Condition { $null -ne (Get-ShellPage -CdpPort $cdpPort) })) { throw 'the shell page is not a CDP target within 20 s' }
        Send-UpdateButtonKeys -App $process
        [void](Test-ShellView -CdpPort $cdpPort -Expect 'focused' -Version $next -Found $found -Label 'B the focus on the button')
        Send-ShellTileKey -App $process -Vk 0x0D -Name 'OK on the update button'
        if (-not (Wait-Entry -ProcessId $process.Id -Msg 'updateChecksumMismatch' -Seconds 120)) { throw 'no updateChecksumMismatch within 120 s' }
        [void](Wait-For -Seconds 15 -Condition { @(Get-UpdatePhaseSequence (Get-RunEntriesIfLogged -LogsDir $checkLogsDir -ProcessId $process.Id)) -contains "true|$next|failed" })
        [void](Test-ShellView -CdpPort $cdpPort -Expect 'failed' -Version $next -Found $found -Label 'B the error state')
        Save-ShellShot -App $process -Name 'B-failed'
        # The focus stays on the button in the state failed: the second OK retries the download.
        Send-ShellTileKey -App $process -Vk 0x0D -Name 'OK again on the update button (retry)'
        if (-not (Wait-For -Seconds 120 -What 'the second updateChecksumMismatch' -Condition { @(Get-RunEntriesIfLogged -LogsDir $checkLogsDir -ProcessId $process.Id -Msg 'updateChecksumMismatch').Count -ge 2 })) { throw 'no second updateChecksumMismatch within 120 s of the retry' }
        [void](Wait-For -Seconds 15 -Condition { @(Get-RunEntriesIfLogged -LogsDir $checkLogsDir -ProcessId $process.Id -Msg 'updateState' | Where-Object { [string]$_.data.cause -ceq 'CommandFailed' }).Count -ge 2 })
        # N keeps working: the process is alive 10 s after the second failure.
        Start-Sleep -Seconds 10
        $process.Refresh()
        if ($process.HasExited) { throw 'the app ended within 10 s of the second failure' }
    }
    [System.IO.File]::WriteAllText((Join-Path $filesDir $shaName), $shaGood, $utf8)
    $entries = @(Get-RunEntries -ProcessId $run.Pid -ThroughOtherStarts)
    foreach ($problem in (Get-UpdateRunProblems -Entries $entries -Kind 'B' -Current $current -Next $next -Api $api -NotBefore $notBefore)) { $found.Add($problem) }
    foreach ($problem in (Get-InstallTreeProblems -InstallRoot $installRoot -Staging $stagingDir -Next $next -Expect 'absent')) { $found.Add($problem) }
    if (-not $run.Closed) { $found.Add('the app did not close within 30 s') }
    Complete-Step -Failures $failures -Name 'B run B (wrong sum, retry)' -Found $found
    Save-StepResult -Id 'B' -Found $found

    # --- C. The same version ---
    Add-StepBegin -Id 'C'
    $found = New-Found
    [System.IO.File]::WriteAllText($latestFile, (Get-UpdateJson -Version $current -Origin $origin), $utf8)
    $run = Invoke-Run -Name 'C' -Api $origin -Drive {
        param($process, $cdpPort)
        if (-not (Wait-Entry -ProcessId $process.Id -Msg 'updateCheckNoUpdate')) { throw 'no updateCheckNoUpdate within 30 s' }
        if (-not (Wait-For -Seconds 20 -What 'the shell page as a CDP target' -Condition { $null -ne (Get-ShellPage -CdpPort $cdpPort) })) { throw 'the shell page is not a CDP target within 20 s' }
        [void](Test-ShellView -CdpPort $cdpPort -Expect 'hidden' -Version $next -Found $found -Label 'C no button')
        Save-ShellShot -App $process -Name 'C-no-button'
        Start-Sleep -Seconds 15
    }
    $entries = @(Get-RunEntries -ProcessId $run.Pid -ThroughOtherStarts)
    foreach ($problem in (Get-UpdateRunProblems -Entries $entries -Kind 'C' -Current $current -Next $next -Api $api -NotBefore $notBefore)) { $found.Add($problem) }
    if (-not $run.Closed) { $found.Add('the app did not close within 30 s') }
    Complete-Step -Failures $failures -Name 'C run C (same version)' -Found $found
    Save-StepResult -Id 'C' -Found $found

    # --- R. A rejected version ---
    Add-StepBegin -Id 'R'
    $found = New-Found
    [System.IO.File]::WriteAllText($latestFile, (Get-UpdateJson -Version $next -Origin $origin), $utf8)
    $rejectedPath = Join-Path $dataRoot 'rejected-versions.json'
    [System.IO.File]::WriteAllText($rejectedPath, ([ordered]@{ schemaVersion = 1; versions = @([ordered]@{ version = $next; rejectedAt = [DateTimeOffset]::UtcNow.ToString('o'); reason = 'notReady'; failedStarts = 3 }) } | ConvertTo-Json -Depth 5), $utf8)
    try {
        $run = Invoke-Run -Name 'R' -Api $origin -Drive {
            param($process, $cdpPort)
            if (-not (Wait-Entry -ProcessId $process.Id -Msg 'updateCheckNoUpdate')) { throw 'no updateCheckNoUpdate within 30 s' }
            Start-Sleep -Seconds 5
        }
    }
    finally { Invoke-RunCleanup -Actions @({ Remove-Item -LiteralPath $rejectedPath -Force -ErrorAction SilentlyContinue }) -OnProblem { param($Message) $found.Add($Message) } }
    $entries = @(Get-RunEntries -ProcessId $run.Pid -ThroughOtherStarts)
    foreach ($problem in (Get-UpdateRunProblems -Entries $entries -Kind 'R' -Current $current -Next $next -Api $api -NotBefore $notBefore)) { $found.Add($problem) }
    if (-not $run.Closed) { $found.Add('the app did not close within 30 s') }
    Complete-Step -Failures $failures -Name 'R run R (rejected version)' -Found $found
    Save-StepResult -Id 'R' -Found $found

    # --- Requests of runs A, B, C and R ---
    Add-StepBegin -Id 'S'
    $found = New-Found
    $requests = @(Read-Requests)
    Copy-Item -LiteralPath $requestsPath -Destination (Join-Path $evidenceDir 'requests.jsonl') -Force
    # Run A asks releases/latest twice in N (check, download) and once in N+1 (its own check), run B once and once more for each of its two downloads; runs C and R ask it once. A and B fetch the sum and the zip.
    $latestRequests = @($requests | Where-Object { [string]$_.path -ceq "/repos/$CheckRepo/releases/latest" })
    $shaRequests = @($requests | Where-Object { ([string]$_.path).EndsWith('.zip.sha256') -and [int]$_.status -eq 200 })
    $zipRequests = @($requests | Where-Object { ([string]$_.path).EndsWith('.zip') -and [int]$_.status -eq 200 })
    if ($latestRequests.Count -lt 8) { $found.Add("the server saw $($latestRequests.Count) requests of releases/latest, expected at least 8 (A 3, B 3, C 1, R 1)") }
    # The child of N+1 of run A checks for updates at its start with its own User-Agent: proof that the new version ran.
    if (@($requests | Where-Object { [string]$_.userAgent -ceq "MediaStation/$next" }).Count -lt 1) { $found.Add("the server saw no request with User-Agent MediaStation/$next (the child of N+1 did not check for updates)") }
    if ($shaRequests.Count -lt 2) { $found.Add("the server answered $($shaRequests.Count) requests of the .sha256, expected at least 2 (A and B)") }
    if ($zipRequests.Count -lt 2) { $found.Add("the server answered $($zipRequests.Count) requests of the zip, expected at least 2 (A and B)") }
    foreach ($problem in (Get-UpdateRequestProblems -Requests $requests -Current $current -Repo $CheckRepo -Next $next)) { $found.Add($problem) }
    Complete-Step -Failures $failures -Name 'S requests of the server' -Found $found -Detail "$($requests.Count) requests"
    Save-StepResult -Id 'S' -Found $found

    # --- D. No network: the server is stopped ---
    Add-StepBegin -Id 'D'
    $found = New-Found
    Stop-StandInServer
    $run = Invoke-Run -Name 'D' -Api $origin -Drive {
        param($process, $cdpPort)
        if (-not (Wait-Entry -ProcessId $process.Id -Msg 'updateCheckFailed')) { throw 'no updateCheckFailed within 30 s' }
        Start-Sleep -Seconds 10
        $process.Refresh()
        if ($process.HasExited) { throw 'the app ended within 10 s of the failed check' }
    }
    $entries = @(Get-RunEntries -ProcessId $run.Pid -ThroughOtherStarts)
    foreach ($problem in (Get-UpdateRunProblems -Entries $entries -Kind 'D' -Current $current -Next $next -Api $api -NotBefore $notBefore)) { $found.Add($problem) }
    if (-not $run.Closed) { $found.Add('the app did not close within 30 s') }
    Complete-Step -Failures $failures -Name 'D run D (no network)' -Found $found
    Save-StepResult -Id 'D' -Found $found

    # --- G. The public API (best effort) ---
    if ($GitHub) {
        Add-StepBegin -Id 'G'
        $found = New-Found
        Set-Settings -Repo 'fpiechowski/mediastation'
        $run = Invoke-Run -Name 'G' -Api '' -Drive {
            param($process, $cdpPort)
            [void](Wait-For -Seconds 60 -What 'an outcome of the check of the public API' -Condition {
                    @(Get-RunEntriesIfLogged -LogsDir $checkLogsDir -ProcessId $process.Id | Where-Object { @('updateCheckNoRelease', 'updateCheckNoUpdate', 'updateAvailable', 'updateCheckFailed') -ccontains [string]$_.msg }).Count -ge 1
                })
            Start-Sleep -Seconds 2
        }
        $entries = @(Get-RunEntries -ProcessId $run.Pid -ThroughOtherStarts)
        foreach ($problem in (Get-GitHubRunProblems -Entries $entries)) { $found.Add($problem) }
        $outcome = @($entries | Where-Object { @('updateCheckNoRelease', 'updateCheckNoUpdate', 'updateAvailable', 'updateCheckFailed') -ccontains [string]$_.msg }) | Select-Object -First 1
        if ($null -ne $outcome) { $remarks.Add("run G (the public API of fpiechowski/mediastation): $($outcome.msg) $($outcome.data | ConvertTo-Json -Compress)") }
        if (-not $run.Closed) { $found.Add('the app did not close within 30 s') }
        Complete-Step -Failures $failures -Name 'G run G (public API)' -Found $found
        Save-StepResult -Id 'G' -Found $found
    }
    else { Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'G run G'; status = 'notApplicable'; reason = 'not requested (-GitHub)' }) }

    $remarks.Add('An exe without install.json and a real release v<semver> are not exercised live: the first would run on the data of the user (AD-17), the second is the batch acceptance on UM760.')
}
catch {
    $failures.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    # --- Z. Clean up: only what this run created ---
    Add-StepBegin -Id 'Z'
    $stepFound = New-Found
    $cleanupState = @{ CheckPids = @() }
    Invoke-RunCleanup -Actions @(
        {
            Remove-Item Env:\MEDIASTATION_UPDATE_API -ErrorAction SilentlyContinue
        },
        {
            Remove-Item Env:\WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS -ErrorAction SilentlyContinue
        },
        {
            Stop-StandInServer
        },
        {
            if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) {
                try { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false } catch { $stepFound.Add("could not remove the test task: $($_.Exception.Message)") }
            }
        },
        {
            if (-not (Stop-ProcessesUnder -Folder $tmp)) { $stepFound.Add('processes of the temporary folder are still running') }
        },
        {
            $cleanupState.CheckPids = @(Get-StartPids -LogsDir $checkLogsDir)
        },
        {
            if (Test-Path -LiteralPath $checkLogsDir) {
                try { Copy-Item -LiteralPath $checkLogsDir -Destination (Join-Path $evidenceDir 'check-logs') -Recurse -Force } catch { Note "the log of the check's data root could not be copied: $($_.Exception.Message)" }
            }
        },
        {
            for ($try = 0; $try -lt 10 -and (Test-Path -LiteralPath $tmp); $try++) {
                try { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Seconds 1 }
            }
        },
        {
            if (Test-Path -LiteralPath $tmp) { Note "the temporary folder $tmp could not be removed" }
        },
        {
            if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) { $stepFound.Add('the test task is still registered') }
        },
        {
            try { foreach ($problem in (Get-UserLogStartProblems -LogsDir $LogsDir -Since $notBefore -Pids $cleanupState.CheckPids)) { $stepFound.Add($problem) } }
            catch { $stepFound.Add("the log of the user could not be read after the run: $($_.Exception.Message)") }
        },
        {
            try { if ((Get-FolderHash -Folder $configDir) -cne $configHashBefore) { $stepFound.Add('the files of the config folder of the user changed during the run') } }
            catch { $stepFound.Add("the config folder could not be hashed after the run: $($_.Exception.Message)") }
        },
        {
            if (-not $programsExisted -and (Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation'))) { $stepFound.Add('Programs\MediaStation was created') }
        }
    ) -OnProblem { param($Message) $stepFound.Add($Message) }
    Complete-Step -Failures $failures -Name 'Z cleanup' -Found $stepFound
    Save-StepResult -Id 'Z' -Found $stepFound
}

Write-RunSteps -Results $stepResults -Begun $stepsBegun -NotApplicable $stepsNotApplicable -Ledger $stepLedger
Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
foreach ($remark in $remarks) { Write-Host ('REMARK: ' + $remark) -ForegroundColor Yellow }
if ($failures.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $failures.Count) -ForegroundColor Red
    $failures | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}
Write-Host 'VERDICT PASS: the installed exe checks a stand-in releases/latest with its own User-Agent and no Authorization header; a newer good package is offered on the home screen as the update button that the focus does not take, and one OK (the keys Up, Up, Left, Enter) downloads, verifies and unpacks it and hands off to the new version, which ends on its own home screen without the button; a wrong sum gives updateChecksumMismatch, the error state, no folder and a retry on the next OK with the old version still working; the same, a rejected and a missing server give no offer and no button; nothing reaches the config, the log or the install of the user.' -ForegroundColor Green
exit 0
