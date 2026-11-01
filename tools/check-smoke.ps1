<#
.SYNOPSIS
    Story 7.22 check: `MediaStation.exe --smoke <appId>` as a real process, on the Release publish and the real config.

.DESCRIPTION
    Windows PowerShell, no elevation. The script only reads `apps.json`, and it needs no key input. Steps:
      1. `--smoke " "` and `--smoke "a b"`: code 2, `invalidArguments` with the kebab-case reason, no `instanceRejected`.
      2. An app outside `apps.json` and `moonlight-pc`: code 8, one `smokeReport` with `unknownApp` / `notWebApp`, no
         `browserHostEnabled`, no `appLaunch`, no new browser on a MediaStation profile. With no `apps.json` or no such
         entry the step is skipped with the reason.
      3. While the main instance runs: `--smoke netflix` gives code 3 with `instanceRejected {mode: smoke}` and no browser,
         `--smoke "a b"` still gives code 2 (the mutex is not read for bad arguments), and the instance stays alive.
      4. After it closes: `--smoke netflix` gives code 0 with `appLaunch`, `appWindowAttached`,
         `pageHello {service: netflix, webdriver: false}`, `smokeReport {passed: true}` and `stop {exitCode: 0}`, in this
         order, no process left on `profiles\netflix`, no page action and no `warn` or `error`.
    The run stops at `hello` and sends no `action`, so it picks no profile and plays nothing on the real account.

    Steps 3 and 4 need the screen: they wait for `foreground.lock` of the pause measurement to go away or to name a dead
    pid. A lock still held after -LockWaitMinutes, a browser already on `profiles\netflix`, a busy CDP port or a Netflix
    `limit` screen behind a failed run make them not applicable, with the reason. Steps 1 and 2 still run then.

    Evidence goes to `logs\smoke-evidence-<ts>`: `steps.jsonl` and one log slice per process.
    Exit code: 0 = PASS, 1 = FAIL, 2 = not applicable, skipped or could not run, with the reason named in the verdict.

.PARAMETER Publish
    Runs `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained` first.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-smoke.ps1 -Publish
#>
param(
    [switch]$Publish,
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$LockPath = (Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'),
    [ValidateRange(0, 1440)][int]$LockWaitMinutes = 30,
    [ValidateRange(30, 600)][int]$RunSeconds = 150,
    [string]$EvidenceDir = ''
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

$LiveAppId = 'netflix'
$MissingAppId = 'smoke-check-absent'
$MoonlightAppId = 'moonlight-pc'
$profilesRoot = Join-Path $env:LOCALAPPDATA 'MediaStation\profiles'
$profileDir = Join-Path $profilesRoot $LiveAppId
$appsPath = Join-Path $env:LOCALAPPDATA 'MediaStation\config\apps.json'
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('smoke-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$stepsJsonl = Join-Path $evidenceDir 'steps.jsonl'
$utf8 = New-Object System.Text.UTF8Encoding $false

$failures = New-Object System.Collections.Generic.List[string]
$notApplicable = New-Object System.Collections.Generic.List[string]
$main = $null
$liveStarted = $false

function Stop-CouldNotRun { param([string]$Reason) Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow; exit 2 }

function Note { param([string]$Message) Write-Host ('{0} {1}' -f [DateTimeOffset]::UtcNow.ToString('HH:mm:ss.fff'), $Message) }

function New-Found { return , (New-Object System.Collections.Generic.List[string]) }

function Add-Jsonl {
    param([object]$Record)
    [System.IO.File]::AppendAllText($stepsJsonl, ($Record | ConvertTo-Json -Compress -Depth 8) + "`n", $utf8)
}

function Complete-Step {
    # One record per step: pass, fail, notApplicable or skipped, always with what was seen.
    param([string]$Name, [System.Collections.Generic.List[string]]$Found, [string]$Status = '', [string]$Reason = '', [object]$Detail = $null)
    if ($Status.Length -eq 0) { $Status = if ($Found.Count -gt 0) { 'fail' } else { 'pass' } }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = $Name; status = $Status; reason = $Reason; problems = @($Found); detail = $Detail })
    $suffix = if ($Reason.Length -gt 0) { ": $Reason" } else { '' }
    Note ("{0}: {1}{2}" -f $Name, $Status, $suffix)
    if ($null -ne $Found) { foreach ($problem in $Found) { $failures.Add("${Name}: $problem"); Note "  PROBLEM: $problem" } }
    if ($Status -eq 'notApplicable') { $notApplicable.Add("${Name}: $Reason") }
    if ($Status -eq 'skipped') { $notApplicable.Add("${Name} (skipped): $Reason") }
}

function Wait-For {
    param([scriptblock]$Condition, [double]$Seconds)
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($Seconds)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 200
    }
    return [bool](& $Condition)
}

function Get-RunLines {
    # The lines from the `start` of this pid to its `stop`; the two newest files, because a run can cross midnight.
    # The log has no pid and other processes write to the same file: a later `start` is another process, and the next
    # `stop` is that process's, so a rejected `--smoke` does not end the slice of the main instance. Lines of those
    # processes stay in the slice, and a process that died without `stop` makes the slice longer, never shorter.
    param([int]$ProcessId)
    $files = @(Get-ChildItem -LiteralPath $LogsDir -Filter 'mediastation-*.jsonl' | Sort-Object Name | Select-Object -Last 2)
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($file in $files) {
        $stream = [System.IO.File]::Open($file.FullName, 'Open', 'Read', 'ReadWrite')
        try { $text = (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
        foreach ($line in ($text -split "`n")) { if ($line.Trim().Length -gt 0) { $lines.Add($line) } }
    }

    $startAt = -1
    for ($i = $lines.Count - 1; $i -ge 0; $i--) {
        if ($lines[$i] -match '"msg":"start".*"pid":(\d+)' -and [int]$Matches[1] -eq $ProcessId) { $startAt = $i; break }
    }
    if ($startAt -lt 0) { return @() }
    $run = New-Object System.Collections.Generic.List[string]
    $others = 0
    for ($i = $startAt; $i -lt $lines.Count; $i++) {
        $run.Add($lines[$i])
        if ($i -gt $startAt -and $lines[$i].Contains('"msg":"start"')) { $others++ }
        elseif ($lines[$i].Contains('"msg":"stop"')) {
            if ($others -eq 0) { break }
            $others--
        }
    }
    return $run.ToArray()
}

function Get-RunEntries {
    param([int]$ProcessId, [string]$Msg = '')
    $entries = @()
    foreach ($line in @(Get-RunLines -ProcessId $ProcessId)) {
        if ($Msg.Length -eq 0 -or $line.Contains('"msg":"' + $Msg + '"')) {
            try { $entries += ($line | ConvertFrom-Json) } catch { }
        }
    }
    return $entries
}

function Save-RunLog {
    param([string]$Name, [int]$ProcessId)
    [System.IO.File]::WriteAllLines((Join-Path $evidenceDir ("run-$Name.jsonl")), [string[]]@(Get-RunLines -ProcessId $ProcessId), $utf8)
}

function Get-MediaStationBrowsers {
    # Browsers on a MediaStation profile; the user's own Edge and foreign browsers do not count.
    param([string]$Under = $profilesRoot)
    return @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'" |
        Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '').IndexOf("--user-data-dir=$Under", [StringComparison]::OrdinalIgnoreCase) -ge 0 } |
        ForEach-Object { [int]$_.ProcessId })
}

function Start-App {
    # Process.Start and not Start-Process: an argument with a space stays one argument, and ExitCode is always readable.
    param([string]$Arguments)
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = $MediaStation
    $info.Arguments = $Arguments
    $info.UseShellExecute = $false
    $info.WorkingDirectory = Split-Path -Parent $MediaStation
    return [System.Diagnostics.Process]::Start($info)
}

function Invoke-App {
    param([string]$Arguments, [string]$Name)
    $process = Start-App -Arguments $Arguments
    $finished = $process.WaitForExit($RunSeconds * 1000)
    if (-not $finished) { try { $process.Kill() } catch { } }
    $code = if ($finished) { $process.ExitCode } else { $null }
    Note ("{0} [{1}] -> code {2}" -f $Arguments, $process.Id, $code)
    Save-RunLog -Name $Name -ProcessId $process.Id
    return [pscustomobject]@{ Id = $process.Id; Code = $code; Arguments = $Arguments }
}

function Test-Exit {
    # The code of the process and the `stop` entry with the same code.
    param([object]$Run, [int]$Code, [System.Collections.Generic.List[string]]$Found)
    if ($Run.Code -ne $Code) { $Found.Add("$($Run.Arguments): code '$($Run.Code)', expected $Code") }
    $stops = @(Get-RunEntries -ProcessId $Run.Id -Msg 'stop')
    if ($stops.Count -ne 1) { $Found.Add("$($Run.Arguments): $($stops.Count) stop entries, expected 1") }
    elseif ($stops[0].data.exitCode -ne $Code) { $Found.Add("$($Run.Arguments): stop exitCode $($stops[0].data.exitCode), expected $Code") }
}

function Test-NoBrowser {
    param([object]$Run, [object[]]$Before, [System.Collections.Generic.List[string]]$Found)
    foreach ($msg in @('appLaunch', 'browserHostEnabled')) {
        $count = @(Get-RunEntries -ProcessId $Run.Id -Msg $msg).Count
        if ($count -ne 0) { $Found.Add("$($Run.Arguments): $msg x$count, expected none") }
    }
    $new = @(Get-MediaStationBrowsers | Where-Object { $Before -notcontains $_ })
    if ($new.Count -ne 0) { $Found.Add("$($Run.Arguments): new browser processes $($new -join ',')") }
}

function Test-BadArgument {
    param([string]$Arguments, [string]$Name, [System.Collections.Generic.List[string]]$Found)
    $run = Invoke-App -Arguments $Arguments -Name $Name
    Test-Exit -Run $run -Code 2 -Found $Found
    $entries = @(Get-RunEntries -ProcessId $run.Id -Msg 'invalidArguments')
    if ($entries.Count -ne 1) { $Found.Add("${Arguments}: $($entries.Count) invalidArguments entries, expected 1") }
    elseif ([string]$entries[0].data.reason -notmatch 'kebab-case') { $Found.Add("${Arguments}: reason '$($entries[0].data.reason)' does not name kebab-case") }
    foreach ($msg in @('instanceRejected', 'smokeReport')) {
        $count = @(Get-RunEntries -ProcessId $run.Id -Msg $msg).Count
        if ($count -ne 0) { $Found.Add("${Arguments}: $msg x$count, expected none") }
    }
}

function Test-Rejected {
    param([string]$AppId, [string]$Failure, [string]$Name, [string]$RunLog)
    $found = New-Found
    $before = @(Get-MediaStationBrowsers)
    $run = Invoke-App -Arguments "--smoke $AppId" -Name $RunLog
    Test-Exit -Run $run -Code 8 -Found $found
    Test-NoBrowser -Run $run -Before $before -Found $found
    $reports = @(Get-RunEntries -ProcessId $run.Id -Msg 'smokeReport')
    if ($reports.Count -ne 1) { $found.Add("$($reports.Count) smokeReport entries, expected 1") }
    else {
        if ($reports[0].data.failure -cne $Failure) { $found.Add("smokeReport failure '$($reports[0].data.failure)', expected $Failure") }
        if ($reports[0].data.passed -ne $false) { $found.Add('smokeReport passed is not false') }
        if ($reports[0].data.exitCode -ne 8) { $found.Add("smokeReport exitCode $($reports[0].data.exitCode), expected 8") }
    }
    Complete-Step -Name $Name -Found $found -Detail ([ordered]@{ pid = $run.Id; code = $run.Code; report = @($reports | ForEach-Object { $_.data }) })
}

function Get-LiveBlocker {
    # Free when the lock file is gone or names a dead pid (AGENTS.md); an unreadable file is a writer in progress.
    param([int]$CdpPort)
    $deadline = [DateTimeOffset]::UtcNow.AddMinutes($LockWaitMinutes)
    $announced = $false
    while (Test-Path -LiteralPath $LockPath) {
        $record = $null
        try { $record = Get-Content -LiteralPath $LockPath -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop } catch { $record = $null }
        if ($null -ne $record -and $null -ne $record.pid -and $null -eq (Get-Process -Id ([int]$record.pid) -ErrorAction SilentlyContinue)) {
            Note ("foreground.lock names the dead pid {0}" -f $record.pid)
            break
        }
        if ([DateTimeOffset]::UtcNow -ge $deadline) { return "foreground.lock still held after $LockWaitMinutes minutes" }
        if (-not $announced) { Note 'foreground.lock is held by the pause measurement; waiting'; $announced = $true }
        Start-Sleep -Seconds 15
    }

    $held = @(Get-MediaStationBrowsers -Under $profileDir)
    if ($held.Count -gt 0) { return "a browser already holds $profileDir (pids $($held -join ','))" }
    if (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0) { return "CDP port $CdpPort is already listening" }
    return $null
}

function Stop-Main {
    if ($null -eq $script:main -or $script:main.HasExited) { return }
    $script:main.Refresh()
    [void]$script:main.CloseMainWindow()
    if (-not $script:main.WaitForExit(8000)) {
        Note 'the main instance did not close within 8s; killing it'
        Stop-Process -Id $script:main.Id -Force -ErrorAction SilentlyContinue
        [void]$script:main.WaitForExit(5000)
    }
}

# --- Preflight ---

if ($Publish) {
    Note 'dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained'
    & dotnet publish (Join-Path $repoRoot 'src\MediaStation.App') -c Release -r win-x64 --self-contained
    if ($LASTEXITCODE -ne 0) { Stop-CouldNotRun "dotnet publish failed (exit $LASTEXITCODE)" }
}

if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first (or pass -Publish)" }
if (-not (Test-Path -LiteralPath (Join-Path (Split-Path -Parent $MediaStation) 'page\runtime.js'))) { Stop-CouldNotRun "the publish has no page\runtime.js next to $MediaStation" }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' }
Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$board = Get-CimInstance Win32_BaseBoard
$system = Get-CimInstance Win32_ComputerSystem
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = 'machine'; computer = $env:COMPUTERNAME; board = $board.Product; model = $system.Model; exe = $MediaStation; sha256 = (Get-FileHash -LiteralPath $MediaStation -Algorithm SHA256).Hash })
Note ("machine {0} / {1} / {2}" -f $env:COMPUTERNAME, $board.Product, $system.Model)

$apps = @()
$configReason = ''
if (Test-Path -LiteralPath $appsPath) {
    try { $apps = @((Get-Content -LiteralPath $appsPath -Raw -Encoding UTF8 | ConvertFrom-Json).apps) }
    catch { $configReason = "apps.json does not parse: $($_.Exception.Message)" }
} else { $configReason = "$appsPath does not exist" }

try {
    # --- 1. Bad arguments ---
    $found = New-Found
    Test-BadArgument -Arguments '--smoke " "' -Name 'bad-space' -Found $found
    Test-BadArgument -Arguments '--smoke "a b"' -Name 'bad-inner-space' -Found $found
    Complete-Step -Name 'bad arguments' -Found $found

    # --- 2. Apps the mode cannot run ---
    if ($configReason.Length -gt 0) {
        Complete-Step -Name 'unknown app' -Found (New-Found) -Status 'skipped' -Reason $configReason
    } elseif (@($apps | Where-Object { $_.id -ceq $MissingAppId }).Count -gt 0) {
        Complete-Step -Name 'unknown app' -Found (New-Found) -Status 'skipped' -Reason "apps.json has an entry $MissingAppId"
    } else {
        Test-Rejected -AppId $MissingAppId -Failure 'unknownApp' -Name 'unknown app' -RunLog 'unknown-app'
    }

    if ($configReason.Length -gt 0) {
        Complete-Step -Name 'not web' -Found (New-Found) -Status 'skipped' -Reason $configReason
    } elseif (@($apps | Where-Object { $_.id -ceq $MoonlightAppId -and $_.type -cne 'web' }).Count -eq 0) {
        Complete-Step -Name 'not web' -Found (New-Found) -Status 'skipped' -Reason "apps.json has no non-web entry $MoonlightAppId"
    } else {
        Test-Rejected -AppId $MoonlightAppId -Failure 'notWebApp' -Name 'not web' -RunLog 'not-web'
    }

    # --- 3 and 4. The live steps ---
    $liveApp = @($apps | Where-Object { $_.id -ceq $LiveAppId -and $_.type -ceq 'web' }) | Select-Object -First 1
    $blocker = if ($configReason.Length -gt 0) { $configReason }
        elseif ($null -eq $liveApp) { "apps.json has no web entry $LiveAppId" }
        else { Get-LiveBlocker -CdpPort ([int]$liveApp.cdpPort) }

    if ($null -ne $blocker) {
        Complete-Step -Name 'live instance' -Found (New-Found) -Status 'notApplicable' -Reason $blocker
        Complete-Step -Name 'live run' -Found (New-Found) -Status 'notApplicable' -Reason $blocker
    } else {
        # A live main instance owns the mutex.
        $found = New-Found
        $main = Start-App -Arguments ''
        Note ("main instance pid {0}" -f $main.Id)
        if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $main.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'the main instance gave no snapshotPublished within 30s' }

        $before = @(Get-MediaStationBrowsers)
        $rejected = Invoke-App -Arguments "--smoke $LiveAppId" -Name 'instance-held'
        Test-Exit -Run $rejected -Code 3 -Found $found
        Test-NoBrowser -Run $rejected -Before $before -Found $found
        $entries = @(Get-RunEntries -ProcessId $rejected.Id -Msg 'instanceRejected')
        if ($entries.Count -ne 1) { $found.Add("$($entries.Count) instanceRejected entries, expected 1") }
        elseif ($entries[0].data.mode -cne 'smoke') { $found.Add("instanceRejected mode '$($entries[0].data.mode)', expected smoke") }
        if (@(Get-RunEntries -ProcessId $rejected.Id -Msg 'smokeReport').Count -ne 0) { $found.Add('smokeReport after instanceRejected') }

        # Bad arguments end before the mutex, so a held mutex does not turn code 2 into code 3.
        Test-BadArgument -Arguments '--smoke "a b"' -Name 'bad-with-instance' -Found $found

        Start-Sleep -Seconds 2
        if ($main.HasExited) { $found.Add("the main instance exited with $($main.ExitCode)") }
        elseif (-not $main.Responding) { $found.Add('the main instance does not respond') }
        if (@(Get-RunEntries -ProcessId $main.Id -Msg 'appLaunch').Count -ne 0) { $found.Add('the main instance launched an app') }
        Complete-Step -Name 'live instance' -Found $found -Detail ([ordered]@{ mainPid = $main.Id; code = $rejected.Code })

        Stop-Main
        Save-RunLog -Name 'main-instance' -ProcessId $main.Id
        $main = $null

        # The full pass on the real profile. The pause measurement can take the lock while the main instance runs.
        $blocker = Get-LiveBlocker -CdpPort ([int]$liveApp.cdpPort)
        if ($null -ne $blocker) {
            Complete-Step -Name 'live run' -Found (New-Found) -Status 'notApplicable' -Reason $blocker
        } else {
            $found = New-Found
            $liveStarted = $true
            $live = Invoke-App -Arguments "--smoke $LiveAppId" -Name 'live'
            $entries = @(Get-RunEntries -ProcessId $live.Id)
            $limits = @($entries | Where-Object { $_.msg -ceq 'pageScreen' -and $_.data.name -ceq 'limit' })
            if ($live.Code -ne 0 -and $limits.Count -gt 0) {
                Complete-Step -Name 'live run' -Found (New-Found) -Status 'notApplicable' -Reason "the Netflix limit screen is showing: code $($live.Code)"
            } else {
                Test-Exit -Run $live -Code 0 -Found $found

                $order = @('appLaunch', 'appWindowAttached', 'pageHello', 'smokeReport', 'stop')
                $previous = -1
                foreach ($msg in $order) {
                    $index = -1
                    for ($i = $previous + 1; $i -lt $entries.Count; $i++) { if ($entries[$i].msg -ceq $msg) { $index = $i; break } }
                    if ($index -lt 0) { $found.Add("no $msg after the previous step of: $($order -join ', ')") } else { $previous = $index }
                }

                $hellos = @($entries | Where-Object { $_.msg -ceq 'pageHello' })
                foreach ($hello in $hellos) {
                    if ($hello.data.service -cne $LiveAppId) { $found.Add("pageHello service '$($hello.data.service)'") }
                    if ($hello.data.webdriver -ne $false) { $found.Add("pageHello webdriver=$($hello.data.webdriver), expected false") }
                }

                $reports = @($entries | Where-Object { $_.msg -ceq 'smokeReport' })
                if ($reports.Count -ne 1) { $found.Add("$($reports.Count) smokeReport entries, expected 1") }
                else {
                    if ($reports[0].data.passed -ne $true) { $found.Add('smokeReport passed is not true: ' + ($reports[0].data | ConvertTo-Json -Compress)) }
                    if (@($reports[0].data.steps) -join ',' -cne 'window,hello,stop') { $found.Add("smokeReport steps '$(@($reports[0].data.steps) -join ',')'") }
                }

                if (@($entries | Where-Object { $_.msg -clike 'pageAction*' }).Count -ne 0) { $found.Add('the run sent a page action') }
                foreach ($entry in @($entries | Where-Object { $_.level -in @('warn', 'error') })) {
                    $found.Add("log $($entry.level): $($entry.msg) $($entry.data | ConvertTo-Json -Compress -Depth 4)")
                }

                if (-not (Wait-For -Seconds 10 -Condition { @(Get-MediaStationBrowsers -Under $profileDir).Count -eq 0 })) {
                    $found.Add("processes left on $profileDir`: $(@(Get-MediaStationBrowsers -Under $profileDir) -join ',')")
                }

                Complete-Step -Name 'live run' -Found $found -Detail ([ordered]@{ pid = $live.Id; code = $live.Code; report = @($reports | ForEach-Object { $_.data }); hello = @($hellos | ForEach-Object { $_.data }) })
            }
        }
    }
}
catch {
    $failures.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    Stop-Main
    if ($liveStarted) {
        foreach ($browserPid in @(Get-MediaStationBrowsers -Under $profileDir)) { & { $ErrorActionPreference = 'Continue'; & taskkill.exe /PID $browserPid /T /F 2>&1 | Out-Null } }
    }
}

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
if ($failures.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $failures.Count) -ForegroundColor Red
    $failures | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

if ($notApplicable.Count -gt 0) {
    Write-Host ('VERDICT not applicable or skipped: ' + ($notApplicable -join '; ')) -ForegroundColor Yellow
    exit 2
}

Write-Host 'VERDICT PASS: --smoke rejects bad arguments before the mutex, respects a live instance, and a run reaches hello, closes the browser and exits 0.' -ForegroundColor Green
