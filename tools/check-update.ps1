<#
.SYNOPSIS
    Ticket 11.13 check (AD-4, AD-14, AD-16, AD-17): the Updater of the running MediaStation.exe asks a stand-in `releases/latest`, offers a newer version, downloads it, checks the sha256 and unpacks it
    into a version folder; the home screen is told through the `update` field of the snapshot.

.DESCRIPTION
    Windows PowerShell 5.1 or PowerShell 7, no elevation. The live run installs a package of its own into a temporary folder with a test task and a data root of its own
    (`<tmp>\data`, from `install.json`, AD-17), and a `config\` of its own, so it never touches the install, the config, the profiles or the log of the user. `<tmp>` is
    `<LocalApplicationData>\Temp\ms-check-update-<ts>-<pid>`, the task `MediaStation-Check-<same suffix>`, the versions `0.0.0-check.<ts>` (N, installed) and `0.0.1-check.<ts>` (N+1, served).
    The user's `config\` is never read or written. `update.repo` is `check-owner/mediastation-check` in `settings.json` of the check's data root (the Updater needs an installed exe,
    AD-17). The real exe is started with `Start-Process` from the folder of N (no supervisor, no task start) with `MEDIASTATION_UPDATE_API=http://localhost:<port>` (a loopback origin, the only
    override the Updater accepts) and `WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=<port>` for its shell, both removed from this process at once after the start.
    Every step writes a record to steps.jsonl in the evidence folder.
      0. Preflight as check-install: foreground.lock free, the instance mutex `Local\MediaStation.SingleInstance` free, no MediaStation.exe outside `<tmp>`; otherwise `VERDICT could not run: <reason>`
         (exit 2) before anything is built. The hash of the user's `config\` and whether `Programs\MediaStation` exists are recorded.
      1. `tools/package.ps1` twice: N and N+1 (zip and `.sha256`).
      2. `tools/install.ps1 -Package <N> -InstallRoot <tmp>\install -DataRoot <tmp>\data -TaskName MediaStation-Check-<suffix>` (the task is never started); the check's own `config\` (one `native` tile
         whose exe does not exist, `update.repo` as above).
      3. The stand-in server: an `HttpListener` on `http://localhost:<free port>/` in a runspace of its own. `GET /repos/check-owner/mediastation-check/releases/latest` answers the JSON of the current state
         file (tag, `draft` false, `prerelease` false, both assets at `http://localhost:<port>/download/<name>`) or 404; `GET /download/<name>` answers a file. Every request (method, path, status,
         `User-Agent`, whether an `Authorization` header came) goes to `requests.jsonl`.
      A. Run A (a good package): N+1 is served. The log has `updateApiOverride`, `updateCheck`, `updateAvailable {version: N+1}`; the shell sends `installUpdate` (CDP `Runtime.evaluate` of
         `chrome.webview.postMessage` on the shell page); `snapshotPublished` entries carry `update` in the phases `idle` (available), `downloading`, `applying`; `updateDownload`, `updateStaged`;
         `<tmp>\install\N+1\MediaStation.exe` has the ProductVersion N+1; no `.partial-*` folder, no zip or `.sha256` left in `staging\`; the server saw `User-Agent: MediaStation/N` and no `Authorization`.
      B. Run B (a wrong sum): the `.sha256` of N+1 has its first character changed. `updateChecksumMismatch` (warn, with `expected` and `actual`), `commandFailed` with `updateChecksumMismatch`, the
         phases `idle`, `downloading`, `failed`, no `updateStaged`, no `<tmp>\install\N+1\`, no `.partial-*`, nothing in `staging\`.
      C. Run C (the same version): the server answers the tag of N. `updateCheckNoUpdate {reason: notNewer}`, no `updateAvailable` for 15 s, the snapshot never has `available`.
      R. Run R (a rejected version): `<tmp>\data\rejected-versions.json` names N+1, the server offers it. `updateCheckNoUpdate {reason: rejected}`, no `updateAvailable`.
      D. Run D (no network): the server is stopped. `updateCheckFailed` on `warn` with `reason` `network`, no `updateAvailable`, the process is alive 10 s after the entry.
      G. Run G (only with -GitHub, best effort): no `MEDIASTATION_UPDATE_API`, the default `update.repo` (`fpiechowski/mediastation`): the exe makes one read-only `GET` of the public `releases/latest`.
         Within 60 s exactly one of `updateCheckNoRelease`, `updateCheckNoUpdate`, `updateAvailable` and `updateCheckFailed` is logged; which one goes to a REMARK. Nothing is downloaded.
      Warnings: in every run `warn`/`error` entries only from the list of the run (`appIconMissing` always; B adds `updateChecksumMismatch` and `commandFailed`; D and G add `updateCheckFailed`).
      The server never sees an `Authorization` header, a method other than GET, or a path other than `releases/latest` and `/download/<N+1 package>`.
      Z. `finally`: both variables are removed, the test task is unregistered, the server is stopped, the processes of `<tmp>` are killed and nothing else, the pids of the check's data root are taken from its log,
         `<tmp>` is removed; the user's log has no `start` entry of those pids, `config\` of the user has the hash of step 0 and `Programs\MediaStation` was not created.
    Not live (the gate and the wiring have unit tests): an exe without `install.json` (it would run on the data of the user, which AD-17 forbids), the other branches of the matrix of the Updater.
    A real GitHub release `v<semver>` is the user's decision (AGENTS.md) and goes to the batch acceptance on UM760.

    Evidence goes to `%LOCALAPPDATA%\MediaStation\logs\update-evidence-<ts>` (`steps.jsonl`, `requests.jsonl`, the log of `<tmp>\data\logs`, the slices of each run).

    -SelfTest needs no app, no server and no log of the user: the scoring runs on `tools/fixtures/check-update.fixture.jsonl` and short mutations of it (one problem each), the requests and the install tree on
    artificial data. Every case prints PASS or FAIL.

    Exit code: 0 = PASS, 1 = FAIL, 2 = could not run (reason in the verdict).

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
    [string]$EvidenceDir = ''
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$repoRoot = Split-Path -Parent $PSScriptRoot
$MutexName = 'Local\MediaStation.SingleInstance'
$CheckRepo = 'check-owner/mediastation-check'
$ShellHost = 'shell.mediastation.example'
$utf8 = New-Object System.Text.UTF8Encoding $false

function Stop-CouldNotRun { param([string]$Reason) Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow; exit 2 }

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
    # The entries of one run of the exe (start .. stop). Kind A = a good package, B = a wrong sum, C = the same version, R = a rejected version, D = no network.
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
        # The snapshot before the offer is optional: a fast stand-in answers before the first snapshot is published (E2E 2), and the Updater is correct then.
        $expected = @($offer, $downloading, $last)
        $seen = if ($phases.Count -gt 0 -and $phases[0] -ceq $none) { @($phases | Select-Object -Skip 1) } else { $phases }
        if (($seen -join ' > ') -cne ($expected -join ' > ')) { $problems.Add("snapshot phases [$($phases -join ' > ')], expected [$none >] $($expected -join ' > ')") }
        $causes = @($states | ForEach-Object { [string]$_.data.cause })
        $expectedCauses = if ($Kind -ceq 'A') { @('UpdateAvailable', 'InstallUpdate', 'UpdateStaged') } else { @('UpdateAvailable', 'InstallUpdate', 'CommandFailed') }
        if (($causes -join ',') -cne ($expectedCauses -join ',')) { $problems.Add("updateState causes [$($causes -join ',')], expected [$($expectedCauses -join ',')]") }
        if ((Select-Msg 'installUpdateIgnored').Count -ne 0) { $problems.Add('installUpdateIgnored: the Intent found nothing to do') }
        $downloads = Select-Msg 'updateDownload'
        if ($downloads.Count -ne 1) { $problems.Add("$($downloads.Count) updateDownload entries, expected 1") }
        elseif ([string]$downloads[0].data.version -cne $Next) { $problems.Add("updateDownload version '$($downloads[0].data.version)', expected '$Next'") }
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
            if ($mismatch.Count -ne 1) { $problems.Add("$($mismatch.Count) updateChecksumMismatch entries, expected 1") }
            else {
                $data = $mismatch[0].data
                if ($mismatch[0].level -cne 'warn') { $problems.Add("updateChecksumMismatch on '$($mismatch[0].level)', expected warn") }
                if ([string]$data.version -cne $Next) { $problems.Add("updateChecksumMismatch version '$($data.version)', expected '$Next'") }
                if ([string]$data.expected -cnotmatch '^[0-9a-f]{64}$' -or [string]$data.actual -cnotmatch '^[0-9a-f]{64}$') { $problems.Add('updateChecksumMismatch expected or actual is not a sha256') }
                elseif ([string]$data.expected -ceq [string]$data.actual) { $problems.Add('updateChecksumMismatch has the same expected and actual sum') }
            }
            if ($failedCommands.Count -ne 1) { $problems.Add("$($failedCommands.Count) commandFailed entries, expected 1") }
            elseif ([string]$failedCommands[0].data.errorCode -cne 'updateChecksumMismatch') { $problems.Add("commandFailed errorCode '$($failedCommands[0].data.errorCode)', expected 'updateChecksumMismatch'") }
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

function Get-UpdateRequestProblems {
    # The requests the stand-in server saw: GET only, only the two kinds of path, the exact User-Agent, never an Authorization header.
    param([object[]]$Requests, [string]$Current, [string]$Repo)
    $problems = New-Object System.Collections.Generic.List[string]
    $latest = "/repos/$Repo/releases/latest"
    foreach ($request in $Requests) {
        $text = '{0} {1}' -f $request.method, $request.path
        if ($request.hasAuthorization -eq $true) { $problems.Add("an Authorization header on $text") }
        if ([string]$request.method -cne 'GET') { $problems.Add("the method of $text is not GET") }
        if ([string]$request.userAgent -cne "MediaStation/$Current") { $problems.Add("User-Agent '$($request.userAgent)' on $text, expected 'MediaStation/$Current'") }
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
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        $script:caseNo++
        if ($Ok) { Write-Host ("PASS {0}" -f $Name) } else { Write-Host ("FAIL {0} {1}" -f $Name, $Detail) -ForegroundColor Red; $failed.Add($Name) }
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
    $pids = @{ A = 7000; B = 7100; C = 7200; R = 7300; D = 7400 }
    $lines = @{}
    foreach ($kind in $pids.Keys) { $lines[$kind] = [string[]](Get-RunEntries -Path $fixture -ProcessId $pids[$kind] -ThroughOtherStarts -Raw) }
    Assert-Case 'fixture slices' ($lines.A.Count -eq 14 -and $lines.B.Count -eq 15 -and $lines.C.Count -eq 6 -and $lines.R.Count -eq 6 -and $lines.D.Count -eq 6) "counts A$($lines.A.Count) B$($lines.B.Count) C$($lines.C.Count) R$($lines.R.Count) D$($lines.D.Count)"

    function Score {
        param([string[]]$Raw, [string]$Kind, [DateTimeOffset]$NotBefore = $before)
        return @(Get-UpdateRunProblems -Entries (ConvertTo-Entries $Raw) -Kind $Kind -Current $current -Next $next -Api $api -NotBefore $NotBefore)
    }
    function Without { param([string[]]$Raw, [string]$Pattern) return [string[]]@($Raw | Where-Object { $_ -cnotlike "*$Pattern*" }) }
    function Mutate { param([string[]]$Raw, [string]$From, [string]$To) return [string[]]@($Raw | ForEach-Object { $_.Replace($From, $To) }) }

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
    Assert-One 'B with equal sums' (Score (Mutate $lines.B '"actual":"ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff"' '"actual":"0000000000000000000000000000000000000000000000000000000000000000"') 'B') 'same expected and actual'
    Assert-One 'B with the staged event' (Score (@($lines.B[0..5]) + @('{"ts":"2026-11-26T12:00:05.000Z","level":"info","src":"update","msg":"updateStaged","data":{"version":"0.0.1-selftest","path":"C:\\i\\0.0.1-selftest"}}') + @($lines.B[6..($lines.B.Count - 1)])) 'B') 'updateStaged although the sum was wrong'
    Assert-One 'B with another error code' (Score (Mutate $lines.B '"errorCode":"updateChecksumMismatch"' '"errorCode":"updateDownloadFailed"') 'B') "commandFailed errorCode 'updateDownloadFailed'"
    Assert-One 'C with an offer' (Score (Mutate $lines.C '"reason":"notNewer"' '"reason":"rejected"') 'C') "reason 'rejected', expected 'notNewer'"
    Assert-One 'C with an updateAvailable' (Score (@($lines.C[0..4]) + @('{"ts":"2026-11-26T12:00:05.000Z","level":"info","src":"update","msg":"updateAvailable","data":{"version":"0.0.1-selftest","current":"0.0.0-selftest"}}') + @($lines.C[5..($lines.C.Count - 1)])) 'C' | Where-Object { $_ -clike '*updateAvailable entries*' }) 'updateAvailable entries'
    Assert-One 'R with the reason notNewer' (Score (Mutate $lines.R '"reason":"rejected"' '"reason":"notNewer"') 'R') "reason 'notNewer', expected 'rejected'"
    Assert-One 'D with a wrong reason' (Score (Mutate $lines.D '"reason":"network"' '"reason":"timeout"') 'D') "updateCheckFailed reason 'timeout'"
    Assert-One 'D without the failure entry' (Score (Without $lines.D 'updateCheckFailed') 'D') 'no updateCheckFailed entry'
    Assert-One 'C with updateCheckFailed' (Score (@($lines.C[0..4]) + @('{"ts":"2026-11-26T12:00:05.000Z","level":"warn","src":"update","msg":"updateCheckFailed","data":{"reason":"network"}}') + @($lines.C[5..($lines.C.Count - 1)])) 'C' | Where-Object { $_ -clike 'updateCheckFailed in*' }) 'updateCheckFailed in a run that was answered'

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

    Write-Host ''
    if ($failed.Count -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1} cases" -f $failed.Count, $script:caseNo) -ForegroundColor Red; return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $script:caseNo) -ForegroundColor Green
    return 0
}

if ($SelfTest) { exit (Invoke-SelfTest) }

# --- Live run ---

$failures = New-Object System.Collections.Generic.List[string]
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

function Complete-Step {
    param([string]$Name, [System.Collections.Generic.List[string]]$Found, [string]$Detail = '')
    $status = if ($Found.Count -gt 0) { 'fail' } else { 'pass' }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = $Name; status = $status; problems = @($Found); detail = $Detail })
    Note ("{0}: {1}" -f $Name, $status)
    foreach ($problem in $Found) { $failures.Add("${Name}: $problem"); Note "  PROBLEM: $problem" }
}

function New-Found { return , (New-Object System.Collections.Generic.List[string]) }

function Get-FreePort {
    $probe = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0)
    $probe.Start()
    try { return ([System.Net.IPEndPoint]$probe.LocalEndpoint).Port } finally { $probe.Stop() }
}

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

function Send-InstallUpdate {
    param([int]$CdpPort)
    [void](Invoke-ShellEvaluate -CdpPort $CdpPort -Expression "(() => { window.chrome.webview.postMessage({ v: 1, type: 'installUpdate', payload: {} }); return true; })()")
}

# --- Running the exe ---

function Start-CheckedApp {
    # The exe of N, no arguments, no supervisor; the two variables are in this process only for the start.
    param([string]$Api, [int]$CdpPort)
    $savedApi = $env:MEDIASTATION_UPDATE_API
    $savedArgs = $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
    try {
        if ([string]::IsNullOrEmpty($Api)) { Remove-Item Env:\MEDIASTATION_UPDATE_API -ErrorAction SilentlyContinue } else { $env:MEDIASTATION_UPDATE_API = $Api }
        if ($CdpPort -gt 0) { $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "--remote-debugging-port=$CdpPort" } else { Remove-Item Env:\WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS -ErrorAction SilentlyContinue }
        return (Start-Process -FilePath $exePath -WorkingDirectory $versionDir -PassThru)
    }
    finally {
        if ($null -eq $savedApi) { Remove-Item Env:\MEDIASTATION_UPDATE_API -ErrorAction SilentlyContinue } else { $env:MEDIASTATION_UPDATE_API = $savedApi }
        if ($null -eq $savedArgs) { Remove-Item Env:\WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS -ErrorAction SilentlyContinue } else { $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = $savedArgs }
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

function Save-Slice {
    param([string]$Name, [int]$ProcessId)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir "run-$Name.jsonl"), [string[]]@(Get-RunEntries -ProcessId $ProcessId -ThroughOtherStarts -Raw), $utf8)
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
        $result.Closed = Close-CheckedApp -Process $process
        if (-not $result.Closed) { Stop-ProcessesUnder -Folder $tmp | Out-Null }
        Save-Slice -Name $Name -ProcessId $process.Id
    }
    return [pscustomobject]$result
}

function Wait-Entry {
    param([int]$ProcessId, [string]$Msg, [double]$Seconds = 30, [scriptblock]$Where = { $true })
    return (Wait-For -Seconds $Seconds -What "$Msg of pid $ProcessId" -Condition { @(Get-RunEntriesIfLogged -LogsDir $checkLogsDir -ProcessId $ProcessId -Msg $Msg | Where-Object -FilterScript $Where).Count -ge 1 })
}

# --- Preflight (before anything is built) ---

$lockReason = Wait-ForegroundLock
if ($lockReason) { Stop-CouldNotRun $lockReason }
$mutexProbe = $null
$mutexExists = [System.Threading.Mutex]::TryOpenExisting($MutexName, [ref]$mutexProbe)
if ($mutexExists) { $mutexProbe.Dispose() }
$running = @(Get-CimInstance Win32_Process -Filter "Name='MediaStation.exe'")
$preflight = Get-PreflightReason -MutexExists $mutexExists -Processes $running -TempRoot $tmp
if ($preflight) { Stop-CouldNotRun $preflight }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$board = Get-CimInstance Win32_BaseBoard
$system = Get-CimInstance Win32_ComputerSystem
$configDir = Join-Path $userDataRoot 'config'
$configHashBefore = Get-FolderHash -Folder $configDir
$programsExisted = Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation')
$userCdpPorts = @(Get-UserCdpPorts -ConfigDir $configDir)
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = '0 preflight'; status = 'pass'; computer = $env:COMPUTERNAME; board = $board.Product; model = $system.Model; current = $current; next = $next; task = $taskName; tmp = $tmp; configHash = $configHashBefore; programsFolderExisted = $programsExisted; userCdpPorts = $userCdpPorts; checkDataRoot = $dataRoot })
Note ("machine {0} / {1} / {2}; versions {3} -> {4}; task {5}" -f $env:COMPUTERNAME, $board.Product, $system.Model, $current, $next, $taskName)
$notBefore = [DateTimeOffset]::UtcNow.AddSeconds(-1)
$taskRegistered = $false

try {
    [void](New-Item -ItemType Directory -Path $tmp, $filesDir -Force)

    # --- 1. Packages ---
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
    Complete-Step -Name '1 packages' -Found $found -Detail $pkgDir
    if ($found.Count -gt 0) { throw 'no packages, the runs cannot start' }

    # --- 2. Install N, the check's own config ---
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
    Complete-Step -Name '2 install' -Found $found -Detail $versionDir
    if ($found.Count -gt 0) { throw 'N is not installed, the runs cannot start' }

    # --- 3. The stand-in server ---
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
    Complete-Step -Name '3 server' -Found $found -Detail $origin
    if ($found.Count -gt 0) { throw 'the stand-in server does not work' }

    # --- A. Good package ---
    $found = New-Found
    $run = Invoke-Run -Name 'A' -Api $origin -Drive {
        param($process, $cdpPort)
        if (-not (Wait-Entry -ProcessId $process.Id -Msg 'updateState' -Where { [string]$_.data.cause -ceq 'UpdateAvailable' })) { throw 'no updateState for the offer within 30 s' }
        if (-not (Wait-For -Seconds 20 -What 'the shell page as a CDP target' -Condition { $null -ne (Get-ShellPage -CdpPort $cdpPort) })) { throw 'the shell page is not a CDP target within 20 s' }
        Send-InstallUpdate -CdpPort $cdpPort
        if (-not (Wait-Entry -ProcessId $process.Id -Msg 'updateStaged' -Seconds 120)) { throw 'no updateStaged within 120 s' }
        [void](Wait-For -Seconds 15 -Condition { @(Get-UpdatePhaseSequence (Get-RunEntriesIfLogged -LogsDir $checkLogsDir -ProcessId $process.Id)) -contains "true|$next|applying" })
    }
    $entries = @(Get-RunEntries -ProcessId $run.Pid -ThroughOtherStarts)
    foreach ($problem in (Get-UpdateRunProblems -Entries $entries -Kind 'A' -Current $current -Next $next -Api $api -NotBefore $notBefore)) { $found.Add($problem) }
    foreach ($problem in (Get-InstallTreeProblems -InstallRoot $installRoot -Staging $stagingDir -Next $next -Expect 'present')) { $found.Add($problem) }
    if (-not $run.Closed) { $found.Add('the app did not close within 30 s') }
    Complete-Step -Name 'A run A (good package)' -Found $found
    # The next runs start from N alone.
    Remove-Item -LiteralPath (Join-Path $installRoot $next) -Recurse -Force -ErrorAction SilentlyContinue

    # --- B. Wrong sum ---
    $found = New-Found
    [System.IO.File]::WriteAllText((Join-Path $filesDir $shaName), $shaBad, $utf8)
    $run = Invoke-Run -Name 'B' -Api $origin -Drive {
        param($process, $cdpPort)
        if (-not (Wait-Entry -ProcessId $process.Id -Msg 'updateState' -Where { [string]$_.data.cause -ceq 'UpdateAvailable' })) { throw 'no updateState for the offer within 30 s' }
        if (-not (Wait-For -Seconds 20 -What 'the shell page as a CDP target' -Condition { $null -ne (Get-ShellPage -CdpPort $cdpPort) })) { throw 'the shell page is not a CDP target within 20 s' }
        Send-InstallUpdate -CdpPort $cdpPort
        if (-not (Wait-Entry -ProcessId $process.Id -Msg 'updateChecksumMismatch' -Seconds 120)) { throw 'no updateChecksumMismatch within 120 s' }
        [void](Wait-For -Seconds 15 -Condition { @(Get-UpdatePhaseSequence (Get-RunEntriesIfLogged -LogsDir $checkLogsDir -ProcessId $process.Id)) -contains "true|$next|failed" })
    }
    [System.IO.File]::WriteAllText((Join-Path $filesDir $shaName), $shaGood, $utf8)
    $entries = @(Get-RunEntries -ProcessId $run.Pid -ThroughOtherStarts)
    foreach ($problem in (Get-UpdateRunProblems -Entries $entries -Kind 'B' -Current $current -Next $next -Api $api -NotBefore $notBefore)) { $found.Add($problem) }
    foreach ($problem in (Get-InstallTreeProblems -InstallRoot $installRoot -Staging $stagingDir -Next $next -Expect 'absent')) { $found.Add($problem) }
    if (-not $run.Closed) { $found.Add('the app did not close within 30 s') }
    Complete-Step -Name 'B run B (wrong sum)' -Found $found

    # --- C. The same version ---
    $found = New-Found
    [System.IO.File]::WriteAllText($latestFile, (Get-UpdateJson -Version $current -Origin $origin), $utf8)
    $run = Invoke-Run -Name 'C' -Api $origin -Drive {
        param($process, $cdpPort)
        if (-not (Wait-Entry -ProcessId $process.Id -Msg 'updateCheckNoUpdate')) { throw 'no updateCheckNoUpdate within 30 s' }
        Start-Sleep -Seconds 15
    }
    $entries = @(Get-RunEntries -ProcessId $run.Pid -ThroughOtherStarts)
    foreach ($problem in (Get-UpdateRunProblems -Entries $entries -Kind 'C' -Current $current -Next $next -Api $api -NotBefore $notBefore)) { $found.Add($problem) }
    if (-not $run.Closed) { $found.Add('the app did not close within 30 s') }
    Complete-Step -Name 'C run C (same version)' -Found $found

    # --- R. A rejected version ---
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
    finally { Remove-Item -LiteralPath $rejectedPath -Force -ErrorAction SilentlyContinue }
    $entries = @(Get-RunEntries -ProcessId $run.Pid -ThroughOtherStarts)
    foreach ($problem in (Get-UpdateRunProblems -Entries $entries -Kind 'R' -Current $current -Next $next -Api $api -NotBefore $notBefore)) { $found.Add($problem) }
    if (-not $run.Closed) { $found.Add('the app did not close within 30 s') }
    Complete-Step -Name 'R run R (rejected version)' -Found $found

    # --- Requests of runs A, B, C and R ---
    $found = New-Found
    $requests = @(Read-Requests)
    Copy-Item -LiteralPath $requestsPath -Destination (Join-Path $evidenceDir 'requests.jsonl') -Force
    # Runs A and B ask releases/latest twice (check, download) and fetch the sum and the zip; runs C and R ask it once.
    $latestRequests = @($requests | Where-Object { [string]$_.path -ceq "/repos/$CheckRepo/releases/latest" })
    $shaRequests = @($requests | Where-Object { ([string]$_.path).EndsWith('.zip.sha256') -and [int]$_.status -eq 200 })
    $zipRequests = @($requests | Where-Object { ([string]$_.path).EndsWith('.zip') -and [int]$_.status -eq 200 })
    if ($latestRequests.Count -lt 6) { $found.Add("the server saw $($latestRequests.Count) requests of releases/latest, expected at least 6 (A 2, B 2, C 1, R 1)") }
    if ($shaRequests.Count -lt 2) { $found.Add("the server answered $($shaRequests.Count) requests of the .sha256, expected at least 2 (A and B)") }
    if ($zipRequests.Count -lt 2) { $found.Add("the server answered $($zipRequests.Count) requests of the zip, expected at least 2 (A and B)") }
    foreach ($problem in (Get-UpdateRequestProblems -Requests $requests -Current $current -Repo $CheckRepo)) { $found.Add($problem) }
    Complete-Step -Name 'S requests of the server' -Found $found -Detail "$($requests.Count) requests"

    # --- D. No network: the server is stopped ---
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
    Complete-Step -Name 'D run D (no network)' -Found $found

    # --- G. The public API (best effort) ---
    if ($GitHub) {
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
        Complete-Step -Name 'G run G (public API)' -Found $found
    }
    else { Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'G run G'; status = 'notApplicable'; reason = 'not requested (-GitHub)' }) }

    $remarks.Add('An exe without install.json and a real release v<semver> are not exercised live: the first would run on the data of the user (AD-17), the second is the batch acceptance on UM760.')
}
catch {
    $failures.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    # --- Z. Clean up: only what this run created ---
    $stepFound = New-Found
    Remove-Item Env:\MEDIASTATION_UPDATE_API -ErrorAction SilentlyContinue
    Remove-Item Env:\WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS -ErrorAction SilentlyContinue
    Stop-StandInServer
    if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) {
        try { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false } catch { $stepFound.Add("could not remove the test task: $($_.Exception.Message)") }
    }
    if (-not (Stop-ProcessesUnder -Folder $tmp)) { $stepFound.Add('processes of the temporary folder are still running') }
    $checkPids = @(Get-StartPids -LogsDir $checkLogsDir)
    if (Test-Path -LiteralPath $checkLogsDir) {
        try { Copy-Item -LiteralPath $checkLogsDir -Destination (Join-Path $evidenceDir 'check-logs') -Recurse -Force } catch { Note "the log of the check's data root could not be copied: $($_.Exception.Message)" }
    }
    for ($try = 0; $try -lt 10 -and (Test-Path -LiteralPath $tmp); $try++) {
        try { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Seconds 1 }
    }
    if (Test-Path -LiteralPath $tmp) { Note "the temporary folder $tmp could not be removed" }
    if ($null -ne (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) { $stepFound.Add('the test task is still registered') }
    try { foreach ($problem in (Get-UserLogStartProblems -LogsDir $LogsDir -Since $notBefore -Pids $checkPids)) { $stepFound.Add($problem) } }
    catch { $stepFound.Add("the log of the user could not be read after the run: $($_.Exception.Message)") }
    try { if ((Get-FolderHash -Folder $configDir) -cne $configHashBefore) { $stepFound.Add('the files of the config folder of the user changed during the run') } }
    catch { $stepFound.Add("the config folder could not be hashed after the run: $($_.Exception.Message)") }
    if (-not $programsExisted -and (Test-Path -LiteralPath (Join-Path $localApp 'Programs\MediaStation'))) { $stepFound.Add('Programs\MediaStation was created') }
    Complete-Step -Name 'Z cleanup' -Found $stepFound
}

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
foreach ($remark in $remarks) { Write-Host ('REMARK: ' + $remark) -ForegroundColor Yellow }
if ($failures.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $failures.Count) -ForegroundColor Red
    $failures | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}
Write-Host 'VERDICT PASS: the installed exe checks a stand-in releases/latest with its own User-Agent and no Authorization header; a newer good package is offered, downloaded, verified and unpacked to its version folder with the update phases idle, downloading, applying in the snapshot; a wrong sum gives updateChecksumMismatch, phase failed and no folder; the same, a rejected and a missing server give no offer; nothing reaches the config, the log or the install of the user.' -ForegroundColor Green
exit 0
