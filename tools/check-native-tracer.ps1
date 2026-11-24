<#
.SYNOPSIS
    Ticket 10.1 and 10.2 check: a `native` tile starts its exe through NativeAppHost, takes the foreground, Back leaves it for the home screen (the `home` policy), and Zamknij closes it, live on this machine.

.DESCRIPTION
    Plex is not on the development machine, so the check uses Notepad as its stand-in: a generated `apps.json` has one
    `native` tile (id, title and icon of the `native` entry of tools/samples/config/apps.json) whose `exe` is
    `%WINDIR%\System32\notepad.exe` and whose `args` hold one empty temporary file of the check. The real `apps.json` is
    copied and put back in `finally`; the temporary file is deleted. The published MediaStation runs with the dev harness
    off, so the tile is hosted by NativeAppHost alone (HostSelection.For(Native) is not Missing).

    Notepad of Windows 11 is a packaged app that restores the tabs of the person's last session, so the check never types
    into a Notepad window and never uses `taskkill`: it stops with "VERDICT could not run", exit 2, when any Notepad
    process already runs, and the only close it makes is the product's own (`WM_CLOSE` to the window the host attached).

      N1  Before OK there is no `appWindowAttached` and no Notepad process.
      N2  OK on the tile: one `appLaunch` (its `pid`), one `appWindowAttached` with `rootPid` equal to that pid and
          `adopted: false`, `appStateChanged` notRunning>starting>foreground, and the attached window (a Notepad window
          that names the temporary file in its title) is the foreground window. Screenshot.
      N2b Back (Escape, the keyboard's `back`), with the attached window still on top: the `back` policy of a `native` tile
          is `home` (AD-11), so the log has `action {kind: back}`, `backPolicyApplied {appId, policy: home}` (no `vk`,
          no `cmdId`) and `appStateChanged` foreground>background, no `keyInjection`; the shell is the foreground window
          and the Notepad window exists and is minimized (`IsIconic`). The hook swallows Back over a managed window, so
          Notepad never gets the key. Screenshot.
      N2c OK on the tile: background>foreground with the same window on top, still one `appLaunch` and one `appWindowAttached`.
          Screenshot.
      N3  Home: foreground>background, the shell is the foreground window. Screenshot.
      N4  Long-press OK on the tile (`timing.longPressMs` of input.json + 300 ms) opens the AppMenu, Down, OK ("Zamknij"):
          the log has `appStopped {graceful: true}`, one `processExited {cause: stop}`, `appStateChanged` through
          `stopping` to `notRunning`, no `processKillTimedOut`; the attached window no longer exists (`IsWindow` false),
          the root pid is gone and no Notepad process is left. Screenshot.
    The whole run has one `appWindowAttached`, one `processExited`, one `appLaunch` and no warn/error but `appIconMissing`.
    Branches that this run does not reach live: the `key:<VK>` policy and the `moonlight` Back (no MoonlightHost before
    10.3; unit tests of the Orchestrator and the loop cover them), Home from a gamepad (no pad), the adoption of `ProbeExisting` (`adopted: true`; the packaged Notepad's
    image path is in WindowsApps, not the `exe` of the entry, so only the unit tests cover it) and the kill after the
    grace period. Evidence (`measurements.jsonl`, screenshots) goes to `logs\native-tracer-evidence-<ts>`.
    Exit code 0 = PASS, 1 = FAIL, 2 = could not run (foreground.lock still held, MediaStation or Notepad already running).

    Before it starts anything it waits up to -LockWaitMinutes (default 240) for foreground.lock of the pause measurement.

.PARAMETER MediaStation
    The published MediaStation.exe (default: the Release publish folder of this checkout).

.PARAMETER EvidenceDir
    The evidence folder (default `logs\native-tracer-evidence-<ts>`).

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock before the run (default 240); a lock still held then stops the run with
    "VERDICT could not run", exit 2 (AGENTS.md, DW-143).

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-native-tracer.ps1
#>
param(
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$EvidenceDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
}

if (-not ('NativeTracer.Native' -as [type])) {
    Add-Type -Namespace NativeTracer -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
'@
}

$native = [NativeTracer.Native]
$problems = New-Object System.Collections.Generic.List[string]
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('native-tracer-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl (Join-Path $evidenceDir 'measurements.jsonl') -LockPath $lockPath -LockWaitMinutes $LockWaitMinutes `
    -OnProblem { param($Message) $problems.Add($Message) } -Foreground { Get-Foreground }
$configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
$appsPath = Join-Path $configDir 'apps.json'
$backupPath = $appsPath + '.restore-bak'
# Whether a real apps.json exists is decided before anything is written: `finally` deletes a generated file only when there was none.
$hadApps = Test-Path -LiteralPath $appsPath
$notepadExe = Join-Path $env:WINDIR 'System32\notepad.exe'
$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) 'MediaStation.NativeTracer'
$stem = 'mediastation-native-tracer-' + [Guid]::NewGuid().ToString('N').Substring(0, 12)
$tempFile = Join-Path $tempDir ($stem + '.txt')

function Problem { param([string]$Message) $problems.Add($Message); Note "  PROBLEM: $Message" }

function Get-Foreground {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

function Get-WindowTitle {
    param([IntPtr]$Handle)
    $text = New-Object System.Text.StringBuilder 512
    [void]$native::GetWindowTextW($Handle, $text, 512)
    return $text.ToString()
}

function Get-NotepadCount { return @(Get-Process -Name 'Notepad' -ErrorAction SilentlyContinue).Count }

# Phase marker: the number of the run's entries so far; Get-Since returns only what the phase added.
function Get-Mark { param($App) return @(Get-RunEntries -ProcessId $App.Id).Count }

function Get-Since {
    param($App, [int]$Mark, [string]$Msg = '')
    $all = @(Get-RunEntries -ProcessId $App.Id)
    $out = @()
    for ($i = $Mark; $i -lt $all.Count; $i++) {
        if ($Msg.Length -eq 0 -or $all[$i].msg -eq $Msg) { $out += $all[$i] }
    }
    return $out
}

# The tile's `appStateChanged` entries of the phase as `from>to`.
function Get-Transitions {
    param($App, [int]$Mark)
    return @(Get-Since -App $App -Mark $Mark -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $script:AppId } | ForEach-Object { '{0}>{1}' -f $_.data.from, $_.data.to })
}

function Wait-State {
    param($App, [int]$Mark, [string]$To, [double]$Seconds)
    return Wait-For -Seconds $Seconds -Condition { @(Get-Since -App $App -Mark $Mark -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $script:AppId -and $_.data.to -eq $To }).Count -ge 1 }
}

function Get-ShellHandle {
    param($App)
    $shell = [IntPtr]$App.MainWindowHandle
    $managed = @(Get-RunEntries -ProcessId $App.Id -Msg 'managedShell') | Select-Object -Last 1
    if ($null -ne $managed) { $shell = [IntPtr]([int64]$managed.data.hwnd) }
    return $shell
}

# A key on the shell: brings the shell window to the front first, then presses it (-HoldMs > 60 for a long press).
function Send-ShellKey {
    param($App, [byte]$Vk, [string]$Name, [int]$HoldMs = 60)
    Start-Sleep -Seconds 2
    Set-Front -Handle (Get-ShellHandle -App $App)
    Start-Sleep -Milliseconds 800
    Note "injected $Name"
    Send-Key -Vk $Vk -HoldMs $HoldMs
}

# A key inside the open AppMenu: the shell is foreground, so no Set-Front (its Alt tap) between menu keys.
function Send-MenuKey {
    param([byte]$Vk, [string]$Name)
    Start-Sleep -Milliseconds 700
    Note "injected $Name"
    Send-Key -Vk $Vk
}

function Test-InTree {
    # The process or one of its ancestors (up to 16 levels) is the root.
    param([int]$ProcessId, [int]$Root)
    $current = $ProcessId
    for ($depth = 0; $depth -lt 16 -and $current -gt 0; $depth++) {
        if ($current -eq $Root) { return $true }
        $process = Get-CimInstance Win32_Process -Filter "ProcessId=$current"
        if ($null -eq $process) { return $false }
        $current = [int]$process.ParentProcessId
    }
    return $false
}

if (-not (Test-Path -LiteralPath $MediaStation)) { throw "MediaStation.exe not found: $MediaStation - publish Release first." }
if (-not (Test-Path -LiteralPath $notepadExe)) { Write-Host "VERDICT could not run: $notepadExe not found."; exit 2 }
# The pause measurement holds the foreground while foreground.lock is held (AGENTS.md, DW-143); the wait can be long,
# so the checks of what it may find running come after it.
$lockReason = Wait-ForegroundLock
if ($lockReason) { Write-Host "VERDICT could not run: $lockReason"; exit 2 }
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Write-Host 'VERDICT could not run: MediaStation is already running; close it and retry.'; exit 2 }
if ((Get-NotepadCount) -gt 0) { Write-Host 'VERDICT could not run: Notepad is already running (its tabs are a person''s work); close it and retry.'; exit 2 }

$sample = @((Get-Content -LiteralPath (Join-Path $PSScriptRoot 'samples\config\apps.json') -Raw -Encoding UTF8 | ConvertFrom-Json).apps | Where-Object { $_.type -eq 'native' })
if ($sample.Count -lt 1) { throw 'tools/samples/config/apps.json has no native entry.' }
$AppId = [string]$sample[0].id
$inputPath = Join-Path $configDir 'input.json'
if (-not (Test-Path -LiteralPath $inputPath)) { $inputPath = Join-Path $PSScriptRoot 'samples\config\input.json' }
$inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
$LongPressMs = if ($null -ne $inputConfig.timing -and $null -ne $inputConfig.timing.longPressMs) { [int]$inputConfig.timing.longPressMs } else { 600 }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
[void](New-Item -ItemType Directory -Path $tempDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; mediaStation = $MediaStation; notepad = $notepadExe }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
$tile = [ordered]@{ type = 'native'; id = $AppId; category = [string]$sample[0].category; title = [string]$sample[0].title; icon = [string]$sample[0].icon; exe = $notepadExe; args = @($tempFile) }
$app = $null
try {
    if ($hadApps) { Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force }
    [System.IO.File]::WriteAllText($tempFile, '', (New-Object System.Text.UTF8Encoding $false))
    [void](New-Item -ItemType Directory -Path $configDir -Force)
    Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tile) } | ConvertTo-Json -Depth 5) -Encoding UTF8
    Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue

    $app = Start-Process -FilePath $MediaStation -PassThru
    Note ('MediaStation pid {0}, tile {1} -> {2} {3}' -f $app.Id, $AppId, $notepadExe, $tempFile)
    if (-not (Wait-For -Seconds 30 -Condition { $app.Refresh(); $app.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30s.' }
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    if (@(Get-RunEntries -ProcessId $app.Id -Msg 'devHarnessEnabled').Count -ne 0) { throw 'The dev harness is enabled.' }

    # N1: nothing attached and no Notepad before OK.
    Note '=== N1. before OK ==='
    $beforeAttached = @(Get-RunEntries -ProcessId $app.Id -Msg 'appWindowAttached').Count
    $beforeNotepad = Get-NotepadCount
    Note ('N1: appWindowAttached {0}, Notepad processes {1}' -f $beforeAttached, $beforeNotepad)
    if ($beforeAttached -ne 0) { Problem "N1: appWindowAttached x$beforeAttached before OK" }
    if ($beforeNotepad -ne 0) { Problem "N1: $beforeNotepad Notepad process(es) before OK" }

    # N2: OK starts the tile.
    Note '=== N2. OK on the tile ==='
    $mark = Get-Mark -App $app
    Send-ShellKey -App $app -Vk 0x0D -Name 'OK (start)'
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-Since -App $app -Mark $mark -Msg 'appWindowAttached').Count -ge 1 })) { throw 'N2: no appWindowAttached within 30s (the Notepad window never appeared).' }
    if (-not (Wait-State -App $app -Mark $mark -To 'foreground' -Seconds 15)) { Problem 'N2: the tile did not reach foreground' }
    $attachedList = @(Get-Since -App $app -Mark $mark -Msg 'appWindowAttached')
    $launchList = @(Get-Since -App $app -Mark $mark -Msg 'appLaunch')
    $attached = $attachedList[0]
    $window = [IntPtr]([int64]$attached.data.hwnd)
    $rootPid = [int]$attached.data.rootPid
    $edgeFront = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() }
    $title = Get-WindowTitle -Handle $window
    $transitions = @(Get-Transitions -App $app -Mark $mark)
    Note ('N2: root {0}, window 0x{1:X} "{2}", class {3}, adopted {4}, appStateChanged [{5}], window foreground {6}' -f $rootPid, $window.ToInt64(), $title, $attached.data.class, $attached.data.adopted, ($transitions -join ', '), $edgeFront)
    if ($attachedList.Count -ne 1) { Problem "N2: appWindowAttached x$($attachedList.Count), expected 1" }
    if ($launchList.Count -ne 1) { Problem "N2: appLaunch x$($launchList.Count), expected 1" }
    elseif ([int]$launchList[0].data.pid -ne $rootPid) { Problem "N2: rootPid $rootPid differs from the appLaunch pid $($launchList[0].data.pid)" }
    if ($attached.data.adopted -ne $false) { Problem "N2: appWindowAttached adopted is '$($attached.data.adopted)', expected false" }
    if (($transitions -join ' ') -ne 'notRunning>starting starting>foreground') { Problem ("N2: appStateChanged [{0}], expected [notRunning>starting, starting>foreground]" -f ($transitions -join ', ')) }
    if ($title.IndexOf($stem, [StringComparison]::OrdinalIgnoreCase) -lt 0) { Problem "N2: the attached window title '$title' does not name the file of the check ($stem)" }
    if (-not $edgeFront) { Problem ("N2: the attached window is not the foreground window ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
    [void](Save-Evidence -Stage 'n2-foreground' -Window $window -Extra @{ rootPid = $rootPid; title = $title; transitions = $transitions; windowForeground = $edgeFront })

    # N2b: Back (Escape) over the attached window runs the `home` policy of a native tile. Notepad stays on top, so no Set-Front.
    Note '=== N2b. Back ==='
    $mark = Get-Mark -App $app
    Start-Sleep -Seconds 2
    Note 'injected Back (Escape)'
    Send-Key -Vk 0x1B
    if (-not (Wait-State -App $app -Mark $mark -To 'background' -Seconds 10)) { Problem 'N2b: the tile did not reach background on Back' }
    $shellTop = Wait-For -Seconds 5 -Condition { (Get-Foreground).pid -eq $app.Id }
    $minimized = Wait-For -Seconds 5 -Condition { $native::IsWindow($window) -and $native::IsIconic($window) }
    $transitions = @(Get-Transitions -App $app -Mark $mark)
    $backActions = @(Get-Since -App $app -Mark $mark -Msg 'action' | Where-Object { [string]$_.data.kind -eq 'back' })
    $applied = @(Get-Since -App $app -Mark $mark -Msg 'backPolicyApplied')
    $injected = @(Get-Since -App $app -Mark $mark -Msg 'keyInjection')
    Note ('N2b: action back x{0}, backPolicyApplied {1}, keyInjection x{2}, appStateChanged [{3}], shell foreground {4}, window minimized {5}' -f $backActions.Count, (@($applied | ForEach-Object { $_.data | ConvertTo-Json -Compress }) -join ' '), $injected.Count, ($transitions -join ', '), $shellTop, $minimized)
    if ($backActions.Count -ne 1) { Problem "N2b: action {kind: back} x$($backActions.Count), expected 1" }
    if ($applied.Count -ne 1) { Problem "N2b: backPolicyApplied x$($applied.Count), expected 1" }
    elseif ($applied[0].data.appId -ne $AppId -or $applied[0].data.policy -ne 'home' -or $null -ne $applied[0].data.vk -or $null -ne $applied[0].data.cmdId) { Problem ("N2b: backPolicyApplied is {0}, expected {{appId: {1}, policy: home}} only" -f ($applied[0].data | ConvertTo-Json -Compress), $AppId) }
    if ($injected.Count -ne 0) { Problem "N2b: keyInjection x$($injected.Count) on a home policy" }
    if (($transitions -join ' ') -ne 'foreground>background') { Problem ("N2b: appStateChanged [{0}], expected [foreground>background]" -f ($transitions -join ', ')) }
    if (-not $shellTop) { Problem 'N2b: the shell is not the foreground window after Back' }
    if (-not $minimized) { Problem 'N2b: the Notepad window is not minimized after Back' }
    [void](Save-Evidence -Stage 'n2b-back' -Window $window -Extra @{ transitions = $transitions; backActions = $backActions.Count; policy = @($applied | ForEach-Object { $_.data }); shellForeground = $shellTop; minimized = $minimized })

    # N2c: OK on the tile brings the same window back.
    Note '=== N2c. OK on the tile (back to the app) ==='
    $mark = Get-Mark -App $app
    Send-ShellKey -App $app -Vk 0x0D -Name 'OK (resume)'
    if (-not (Wait-State -App $app -Mark $mark -To 'foreground' -Seconds 15)) { Problem 'N2c: the tile did not return to foreground' }
    $edgeFront = Wait-For -Seconds 10 -Condition { (Get-Foreground).hwnd -eq $window.ToInt64() }
    $transitions = @(Get-Transitions -App $app -Mark $mark)
    $again = @(Get-Since -App $app -Mark $mark | Where-Object { $_.msg -in @('appLaunch', 'appWindowAttached') })
    Note ('N2c: appStateChanged [{0}], window foreground {1}, appLaunch/appWindowAttached since Back {2}' -f ($transitions -join ', '), $edgeFront, $again.Count)
    if (($transitions -join ' ') -ne 'background>foreground') { Problem ("N2c: appStateChanged [{0}], expected [background>foreground]" -f ($transitions -join ', ')) }
    if (-not $edgeFront) { Problem ("N2c: the same window is not the foreground window ({0})" -f ((Get-Foreground) | ConvertTo-Json -Compress)) }
    if ($again.Count -ne 0) { Problem "N2c: a second appLaunch or appWindowAttached ($($again.Count)) on the return" }
    [void](Save-Evidence -Stage 'n2c-resumed' -Window $window -Extra @{ transitions = $transitions; windowForeground = $edgeFront })

    # N3: Home sends it to the background and puts the shell on top.
    Note '=== N3. Home ==='
    $mark = Get-Mark -App $app
    Note 'injected Home'
    Send-Key -Vk 0x24
    if (-not (Wait-State -App $app -Mark $mark -To 'background' -Seconds 10)) { Problem 'N3: the tile did not reach background' }
    $shellTop = Wait-For -Seconds 5 -Condition { (Get-Foreground).pid -eq $app.Id }
    $transitions = @(Get-Transitions -App $app -Mark $mark)
    Note ('N3: appStateChanged [{0}], shell foreground {1}' -f ($transitions -join ', '), $shellTop)
    if (($transitions -join ' ') -ne 'foreground>background') { Problem ("N3: appStateChanged [{0}], expected [foreground>background]" -f ($transitions -join ', ')) }
    if (-not $shellTop) { Problem 'N3: the shell is not the foreground window after Home' }
    if (-not $native::IsWindow($window)) { Problem 'N3: the Notepad window vanished on Home' }
    [void](Save-Evidence -Stage 'n3-home' -Window $window -Extra @{ transitions = $transitions; shellForeground = $shellTop })

    # N4: long-press OK opens the AppMenu, Down, OK = Zamknij.
    Note '=== N4. Zamknij ==='
    Send-ShellKey -App $app -Vk 0x0D -Name ('long OK ({0} ms, AppMenu)' -f ($LongPressMs + 300)) -HoldMs ($LongPressMs + 300)
    Start-Sleep -Milliseconds 1200
    [void](Save-Evidence -Stage 'n4-appmenu' -Window ([IntPtr]::Zero))
    $mark = Get-Mark -App $app
    Send-MenuKey -Vk 0x28 -Name 'Down'
    Send-MenuKey -Vk 0x0D -Name 'OK (Zamknij)'
    if (-not (Wait-State -App $app -Mark $mark -To 'notRunning' -Seconds 30)) { Problem 'N4: the tile did not reach notRunning' }
    $windowGone = Wait-For -Seconds 10 -Condition { -not $native::IsWindow($window) }
    $rootGone = Wait-For -Seconds 10 -Condition { $null -eq (Get-Process -Id $rootPid -ErrorAction SilentlyContinue) }
    $notepadGone = Wait-For -Seconds 10 -Condition { (Get-NotepadCount) -eq 0 }
    $transitions = @(Get-Transitions -App $app -Mark $mark)
    $stopped = @(Get-Since -App $app -Mark $mark -Msg 'appStopped' | Where-Object { $_.data.appId -eq $AppId })
    $exited = @(Get-Since -App $app -Mark $mark -Msg 'processExited' | Where-Object { $_.data.appId -eq $AppId })
    $killTimeouts = @(Get-Since -App $app -Mark $mark -Msg 'processKillTimedOut')
    Note ('N4: appStateChanged [{0}], appStopped {1} graceful [{2}], processExited {3} cause [{4}], window gone {5}, root {6} gone {7}, Notepad gone {8}' -f ($transitions -join ', '), $stopped.Count, (@($stopped | ForEach-Object { $_.data.graceful }) -join ','), $exited.Count, (@($exited | ForEach-Object { $_.data.cause }) -join ','), $windowGone, $rootPid, $rootGone, $notepadGone)
    $stoppingAt = [Array]::IndexOf($transitions, @($transitions | Where-Object { $_ -like '*>stopping' } | Select-Object -First 1)[0])
    $notRunningAt = [Array]::IndexOf($transitions, @($transitions | Where-Object { $_ -like '*>notRunning' } | Select-Object -First 1)[0])
    if ($stoppingAt -lt 0 -or $notRunningAt -le $stoppingAt) { Problem ("N4: appStateChanged [{0}], expected stopping and then notRunning" -f ($transitions -join ', ')) }
    if ($stopped.Count -ne 1 -or $stopped[0].data.graceful -ne $true) { Problem "N4: expected one appStopped {graceful: true}, got $($stopped.Count)" }
    if ($exited.Count -ne 1 -or $exited[0].data.cause -ne 'stop') { Problem "N4: expected one processExited {cause: stop}, got $($exited.Count)" }
    if ($killTimeouts.Count -ne 0) { Problem "N4: processKillTimedOut x$($killTimeouts.Count)" }
    if (-not $windowGone) { Problem 'N4: the attached window still exists' }
    if (-not $rootGone) { Problem "N4: the root process $rootPid is still alive" }
    if (-not $notepadGone) { Problem 'N4: a Notepad process is left' }
    [void](Save-Evidence -Stage 'n4-closed' -Window ([IntPtr]::Zero) -Extra @{ transitions = $transitions; windowGone = $windowGone; rootGone = $rootGone; notepadGone = $notepadGone })

    # The whole run: counts and no unexpected warning.
    $entries = @(Get-RunEntries -ProcessId $app.Id)
    $attachedAll = @($entries | Where-Object { $_.msg -eq 'appWindowAttached' }).Count
    $exitedAll = @($entries | Where-Object { $_.msg -eq 'processExited' }).Count
    $launchAll = @($entries | Where-Object { $_.msg -eq 'appLaunch' }).Count
    Note ('log: appLaunch={0} appWindowAttached={1} processExited={2}' -f $launchAll, $attachedAll, $exitedAll)
    if ($attachedAll -ne 1) { Problem "appWindowAttached x$attachedAll over the run, expected 1" }
    if ($exitedAll -ne 1) { Problem "processExited x$exitedAll over the run, expected 1" }
    if ($launchAll -ne 1) { Problem "appLaunch x$launchAll over the run, expected 1" }
    foreach ($entry in @($entries | Where-Object { $_.level -in @('warn', 'error') -and $_.msg -ne 'appIconMissing' })) {
        Problem ("unexpected log {0}: {1} {2}" -f $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4))
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; appLaunch = $launchAll; appWindowAttached = $attachedAll; processExited = $exitedAll; problems = @($problems) })
}
catch {
    $problems.Add('run aborted: ' + $_.Exception.Message)
}
finally {
    if ($null -ne $app -and -not $app.HasExited) {
        [void]$app.CloseMainWindow()
        if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
    }
    # Notepad is the product's to close; a window that the run left behind is closed by its own window message, never by taskkill.
    foreach ($left in @(Get-Process -Name 'Notepad' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 -and $_.MainWindowTitle.IndexOf($stem, [StringComparison]::OrdinalIgnoreCase) -ge 0 })) {
        [void]$left.CloseMainWindow()
    }
    if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
    elseif (-not $hadApps -and (Test-Path -LiteralPath $appsPath)) { Remove-Item -LiteralPath $appsPath -Force -ErrorAction SilentlyContinue }
    Remove-Item -LiteralPath $tempFile -Force -ErrorAction SilentlyContinue
}

Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
if ($problems.Count -gt 0) {
    Write-Host ('FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

Write-Host 'PASS: OK on a native tile started its exe through NativeAppHost (one appWindowAttached with the root pid, adopted false, foreground), Back ran the home policy (backPolicyApplied, shell on top, window minimized), OK brought the same window back, Home sent it to the background, and Zamknij closed the window gracefully with one processExited.' -ForegroundColor Green
exit 0
