# The `-Target foreground -ForegroundApp moonlight` scenario of tools/check-osk-netflix.ps1 (ticket 10.10, AD-9, DW-248, DW-250): the on-screen keyboard over the UI of the
# real Moonlight client, started by the product from a `native` tile (no stream, no pairing, no host added), whose characters and "Usun" go to the window in the
# foreground through SendInput. The field is the one of the "Add computer" dialog of the client (Ctrl+N), read through UI Automation.
# Dot-sourced by check-osk-netflix.ps1 after foreground.ps1, whose helpers it uses (`Get-FgCount`, `Press-FgKey`, `Invoke-FgWalk`, `Open-FgOsk`, `Close-FgOsk`,
# `Send-FgChord`, `Invoke-FgPerMonitor`, `Get-FgOskRect`, `Wait-FgForeground`, `Get-FgFixtureWalk`, `Get-Foreground`), the variables and functions that
# check-osk-netflix.ps1 defines before the dot-source (`Write-OskSteps`, `$OskScenario`, `$stepLedger`, `$stepsPartNotApplicable` among them) and the helpers of tools/MediaStation.Checks.psm1. Windows PowerShell 5.1 and PowerShell 7.
#
# Nothing typed is printed or written: the address of an unreachable host (RFC 5737, TEST-NET-1) and the Polish letter are compared in memory, the evidence holds
# lengths and booleans, and the end of the run looks for both in the app log and in the evidence. The dialog is cancelled, never confirmed, so no host is added;
# the host list of the client (HKCU, the `hosts` key) is copied before the run and compared after it, and a changed list is put back from the copy.
# The client is never closed with `taskkill`: the product's own Zamknij closes it, a leftover window gets `WM_CLOSE`, then `Stop-Process` after 8 s.

$MlAddress = '192.0.2.10'
# The Polish letter is built from its code point so this file holds no non-ASCII text.
$MlPolish = [string][char]0x0142
$MlPolishEscape = '\\u0142'
$MlTileId = 'moonlight-ui'
$MlRegKey = 'Software\Moonlight Game Streaming Project\Moonlight'
$MlTypeSeconds = 3

if (-not ('OskMoonlight.Win' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

namespace OskMoonlight
{
    public static class Win
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public int dwFlags; }

        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hwnd, int index);

        // The rectangle of the window, the rectangle of its monitor and its style, in the physical pixels of the calling thread's DPI context:
        // left, top, right, bottom, monitor left, top, right, bottom, style. Empty when a call fails.
        public static int[] Measure(IntPtr hwnd)
        {
            RECT window;
            if (!GetWindowRect(hwnd, out window)) { return new int[0]; }
            IntPtr monitor = MonitorFromWindow(hwnd, 2);
            MONITORINFO info = new MONITORINFO();
            info.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (monitor == IntPtr.Zero || !GetMonitorInfoW(monitor, ref info)) { return new int[0]; }
            return new int[] { window.Left, window.Top, window.Right, window.Bottom, info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right, info.rcMonitor.Bottom, GetWindowLong(hwnd, -16) };
        }
    }
}
'@
}

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

function Get-MlHostsSnapshot {
    # The host list of the client in the registry: the `size` value and the sets of `uuid` and `manualaddress` of the numbered subkeys (never written out).
    $path = "HKCU:\$MlRegKey\hosts"
    if (-not (Test-Path -LiteralPath $path)) { return [pscustomobject]@{ present = $false; count = 0; text = 'none' } }
    $size = [string](Get-ItemProperty -LiteralPath $path -ErrorAction SilentlyContinue).size
    $uuids = New-Object System.Collections.Generic.List[string]
    $addresses = New-Object System.Collections.Generic.List[string]
    foreach ($sub in @(Get-ChildItem -LiteralPath $path -ErrorAction SilentlyContinue)) {
        $props = Get-ItemProperty -LiteralPath $sub.PSPath -ErrorAction SilentlyContinue
        $uuids.Add([string]$props.uuid)
        $addresses.Add([string]$props.manualaddress)
    }
    $text = 'size=' + $size + ';uuid=' + ((@($uuids) | Sort-Object) -join ',') + ';manual=' + ((@($addresses) | Sort-Object) -join ',')
    return [pscustomobject]@{ present = $true; count = $uuids.Count; text = $text }
}

function Invoke-MlReg {
    # reg.exe without the terminating error that Windows PowerShell raises for native stderr under 'Stop'; returns the exit code.
    param([string[]]$Arguments)
    & {
        $ErrorActionPreference = 'Continue'
        try { & reg.exe @Arguments 2>&1 | Out-Null } catch { }
    }
    return $LASTEXITCODE
}

function Restore-MlHosts {
    # Puts the host list back exactly as it was: the `hosts` key is deleted first, because `reg import` only merges and would leave a host that the run added.
    # Called only after the client has exited (it rewrites the key on exit). Without a copy (the key did not exist before) the key is removed.
    param([string]$CopyPath, [bool]$HadCopy)
    $path = "HKCU:\$MlRegKey\hosts"
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force -ErrorAction SilentlyContinue }
    if ($HadCopy) {
        $code = Invoke-MlReg -Arguments @('import', $CopyPath)
        Note "host list restored from the copy (reg import exit $code)"
    }
    else { Note 'host list removed (it did not exist before the run)' }
}

function Get-MlEdit {
    # The Edit of the client's window that holds the keyboard focus (the field of the "Add computer" dialog), or $null. UI Automation of Qt: the dialog is in the
    # same top-level window as the host list.
    # A window that closes while the tree is read throws from UI Automation; that is "no field", not a run aborted in the middle of a poll.
    try {
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($script:fgWindow)
        $condition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)
        foreach ($edit in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $condition)) {
            if ($edit.Current.HasKeyboardFocus) { return $edit }
        }
    }
    catch { Write-Verbose "UI Automation read failed: $($_.Exception.Message)" }
    return $null
}

function Get-MlEditValue {
    # The text of the focused field; $null when there is no such field or it has no value pattern.
    $edit = Get-MlEdit
    if ($null -eq $edit) { return $null }
    try { return [string]$edit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } catch { return $null }
}

function Assert-MlValue {
    # The field holds the expected text within a few seconds; only its length and whether it matched are written, never the text.
    param([string]$Expected, [string]$Step)
    $seen = Wait-For -Seconds $MlTypeSeconds -Condition { (Get-MlEditValue) -ceq $Expected }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-field"; length = $Expected.Length; matched = $seen })
    Note ("{0}: the field holds the expected {1} characters: {2}" -f $Step, $Expected.Length, $seen)
    return $seen
}

function Get-MlGeometry {
    # The window of the client against its monitor, in physical pixels: full screen when it is the monitor and has no caption.
    $m = @(Invoke-FgPerMonitor { [OskMoonlight.Win]::Measure($script:fgWindow) })
    if ($m.Count -ne 9) { return [pscustomobject]@{ known = $false; fullScreen = $false; caption = $false; window = ''; monitor = '' } }
    $caption = (($m[8] -band 0x00C00000) -eq 0x00C00000)
    $same = ($m[0] -eq $m[4] -and $m[1] -eq $m[5] -and $m[2] -eq $m[6] -and $m[3] -eq $m[7])
    return [pscustomobject]@{ known = $true; fullScreen = ($same -and -not $caption); caption = $caption; window = ('{0},{1}-{2},{3}' -f $m[0], $m[1], $m[2], $m[3]); monitor = ('{0},{1}-{2},{3}' -f $m[4], $m[5], $m[6], $m[7]) }
}

function Test-MlOverlay {
    # The hit test of M1 of the web scenario (Get-PanelPoints, Assert-M1) in the per-monitor space: five points of the keyboard window (the same fractions) have it as
    # their root window, the point 20 px above it is the client's window, and the keyboard window is visible. Returns the counts.
    $result = Invoke-FgPerMonitor {
        $rect = New-Object OskCheck.Native+RECT
        [void]$native::GetWindowRect($script:fgOskWindow, [ref]$rect)
        $width = $rect.Right - $rect.Left
        $height = $rect.Bottom - $rect.Top
        $fractions = @(@(0.5, 0.5), @(0.1, 0.15), @(0.9, 0.15), @(0.1, 0.85), @(0.9, 0.85))
        $hits = 0
        foreach ($f in $fractions) {
            $pt = New-Object OskCheck.Native+POINT
            $pt.X = $rect.Left + [int]($width * $f[0]); $pt.Y = $rect.Top + [int]($height * $f[1])
            if ($native::GetAncestor($native::WindowFromPoint($pt), $GA_ROOT) -eq $script:fgOskWindow) { $hits++ }
        }
        $above = New-Object OskCheck.Native+POINT
        $above.X = $rect.Left + [int]($width * 0.5); $above.Y = $rect.Top - 20
        $aboveRoot = $native::GetAncestor($native::WindowFromPoint($above), $GA_ROOT)
        [pscustomobject]@{ width = $width; height = $height; hits = $hits; aboveIsClient = ($aboveRoot -eq $script:fgWindow); aboveIsOsk = ($aboveRoot -eq $script:fgOskWindow); visible = $native::IsWindowVisible($script:fgOskWindow) }
    }
    return $result
}

function Invoke-MoonlightUiScenario {
    $script:currentStep = 'setup'
    $script:fgApp = $null
    $script:fgWindow = [IntPtr]::Zero
    $script:fgOskWindow = [IntPtr]::Zero
    $stepsNotApplicable = New-Object System.Collections.Generic.List[string]
    $script:notApplicable = ''
    $abortedNotApplicable = ''
    $configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
    $appsPath = Join-Path $configDir 'apps.json'
    $backupPath = $appsPath + '.restore-bak'
    $hadApps = Test-Path -LiteralPath $appsPath
    $clientExe = Get-MoonlightClientPath -ConfigDir $configDir
    $hostsCopy = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-osk-moonlight-hosts-' + [Guid]::NewGuid().ToString('N').Substring(0, 8) + '.reg')
    $hostsBefore = $null
    $hostsExported = $false
    $hostsProblemReported = $false
    $clientPid = 0
    $displayMode = ''

    # --- Preflight: nothing is started before these hold. ---
    if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }
    if (-not (Test-Path -LiteralPath $clientExe)) { Stop-CouldNotRun "the Moonlight client was not found: $clientExe" -StepReason 'no-hardware:moonlight-client' }
    $lockReason = Wait-ForegroundLock
    if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }
    if (Test-Path -LiteralPath $backupPath) { Stop-CouldNotRun "an orphaned $backupPath exists; put it back as apps.json (or delete it) and retry" }
    if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' -StepReason 'busy' }
    # A client that runs is a person's: the check never starts beside it and never closes it.
    if (@(Get-Process -Name 'Moonlight' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'Moonlight is already running (its window is a person''s); close it and retry' -StepReason 'busy' }
    $sample = @((Get-Content -LiteralPath (Join-Path (Split-Path -Parent $PSScriptRoot) 'samples\config\apps.json') -Raw -Encoding UTF8 | ConvertFrom-Json).apps | Where-Object { $_.type -eq 'native' })
    if ($sample.Count -lt 1) { throw 'tools/samples/config/apps.json has no native entry.' }
    $script:FgAppId = $MlTileId
    $inputPath = Join-Path $configDir 'input.json'
    if (-not (Test-Path -LiteralPath $inputPath)) { $inputPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'samples\config\input.json' }
    $script:inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $script:LongPressMs = if ($null -ne $inputConfig.timing -and $null -ne $inputConfig.timing.longPressMs) { [int]$inputConfig.timing.longPressMs } else { 600 }
    $script:fgVks = @{}
    foreach ($kind in 'left', 'right', 'up', 'down', 'ok', 'home', 'back', 'keyboard') {
        $script:fgVks[$kind] = Get-FgKeyCode -Kind $kind
        if ($null -eq $script:fgVks[$kind]) { Stop-CouldNotRun "input.json has no key for $kind" }
    }
    $addressWalk = Get-FgFixtureWalk -Name 'ml-address-walk'
    $polishWalk = Get-FgFixtureWalk -Name 'ml-address-polish-walk'
    $deleteWalk = Get-FgFixtureWalk -Name 'ml-address-polish-delete-walk'
    if ($addressWalk.expect -cne $MlAddress -or $polishWalk.expect -cne ($MlAddress + $MlPolish) -or $deleteWalk.expect -cne $MlAddress) { throw 'the fixture walks of the Moonlight address do not give the texts of this check' }
    $polishRest = @($polishWalk.walk | Select-Object -Skip $addressWalk.walk.Count)
    $deleteRest = @($deleteWalk.walk | Select-Object -Skip $polishWalk.walk.Count)
    if (($polishWalk.walk[0..($addressWalk.walk.Count - 1)] -join ' ') -cne ($addressWalk.walk -join ' ') -or ($deleteWalk.walk[0..($polishWalk.walk.Count - 1)] -join ' ') -cne ($polishWalk.walk -join ' ')) { throw 'the fixture walks of the Moonlight address are not extensions of each other' }

    [void](New-Item -ItemType Directory -Path $evidenceDir -Force)
    $machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; mediaStation = $MediaStation; target = 'foreground'; app = 'moonlight' }
    Note ('machine ' + ($machine | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

    $displayMode = [string](Get-ItemProperty -LiteralPath "HKCU:\$MlRegKey" -ErrorAction SilentlyContinue).uidisplaymode
    $hostsBefore = Get-MlHostsSnapshot
    if ($hostsBefore.present) {
        $hostsExported = ((Invoke-MlReg -Arguments @('export', ('HKCU\' + $MlRegKey + '\hosts'), $hostsCopy, '/y')) -eq 0) -and (Test-Path -LiteralPath $hostsCopy)
        if (-not $hostsExported) { Stop-CouldNotRun 'the host list of the client could not be copied (reg export), so the run would not be able to put it back' }
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'hosts-before'; present = $hostsBefore.present; count = $hostsBefore.count; uidisplaymode = $displayMode; client = $clientExe })
    Note ("client {0}, uidisplaymode '{1}', host list present {2} ({3} hosts)" -f $clientExe, $displayMode, $hostsBefore.present, $hostsBefore.count)

    $tile = [ordered]@{ type = 'native'; id = $MlTileId; category = 'game'; title = 'Moonlight'; icon = [string]$sample[0].icon; exe = $clientExe }
    try {
        if ($hadApps) { Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force }
        [void](New-Item -ItemType Directory -Path $configDir -Force)
        Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tile) } | ConvertTo-Json -Depth 5) -Encoding UTF8
        Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue

        # --- M1. The tile starts the client; its window is the foreground window; full screen or not. ---
        Enter-Step -Id 'M1' -Title 'OK on the native tile: the Moonlight client UI is in the foreground'
        $script:fgApp = Start-Process -FilePath $MediaStation -PassThru
        Note ('MediaStation pid {0}, tile {1} -> {2}' -f $fgApp.Id, $MlTileId, $clientExe)
        if (-not (Wait-For -Seconds 30 -Condition { $fgApp.Refresh(); $fgApp.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30 s.' }
        if (-not (Wait-For -Seconds 30 -Condition { (Get-FgCount -Msg 'snapshotPublished') -ge 1 })) { throw 'No snapshotPublished within 30 s.' }
        if ((Get-FgCount -Msg 'devHarnessEnabled') -ne 0) { throw 'The dev harness is enabled.' }
        $created = @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'oskWindowCreated')
        if ($created.Count -ne 1) { throw "oskWindowCreated x$($created.Count): the keyboard window is not created at the start" }
        $script:fgOskWindow = [IntPtr]([int64]$created[0].data.hwnd)
        $mark = (@(Get-RunEntries -ProcessId $fgApp.Id)).Count
        Send-ShellTileKey -App $fgApp -Vk $fgVks['ok'] -Name 'OK (start)'
        if (-not (Wait-For -Seconds 45 -Condition { @(Get-RunEntriesSince -ProcessId $fgApp.Id -Mark $mark -Msg 'appWindowAttached').Count -ge 1 })) { throw 'M1: no appWindowAttached within 45 s (the client window never appeared).' }
        $attached = @(Get-RunEntriesSince -ProcessId $fgApp.Id -Mark $mark -Msg 'appWindowAttached')[0]
        $script:fgWindow = [IntPtr]([int64]$attached.data.hwnd)
        $clientPid = [int]$attached.data.rootPid
        $windowClass = [string]$attached.data.class
        Note ('M1: window 0x{0:X}, class {1}, root pid {2}' -f $fgWindow.ToInt64(), $windowClass, $clientPid)
        if ($windowClass -notmatch '^Qt\d*QWindowIcon$') { Problem "M1: the attached window class '$windowClass' is not a Qt window of the client" }
        if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 10)) { Stop-NotApplicable 'M1: the system did not put the Moonlight window in the foreground (foreground lock)' }
        Start-Sleep -Milliseconds 800
        $geometry = Get-MlGeometry
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm1-geometry'; windowClass = $windowClass; fullScreen = $geometry.fullScreen; caption = $geometry.caption; window = $geometry.window; monitor = $geometry.monitor; uidisplaymode = $displayMode })
        Note ("M1: fullScreen {0} (window {1}, monitor {2}, caption {3}, uidisplaymode '{4}')" -f $geometry.fullScreen, $geometry.window, $geometry.monitor, $geometry.caption, $displayMode)
        if (-not $geometry.known) { Problem 'M1: the rectangle of the client window or of its monitor could not be read' }
        Save-Evidence -Stage 'm1-moonlight' -Window $fgWindow -Extra @{ rootPid = $clientPid; fullScreen = $geometry.fullScreen }

        # --- M2a. Information for the acceptance: does one Up arrow put the UI Automation focus on a toolbar button? Never a verdict. ---
        Enter-Step -Id 'M2a' -Title 'one arrow up from the host list: is the focus on a toolbar button (information only)'
        Send-Key -Vk $fgVks['up']
        Start-Sleep -Milliseconds 700
        $focusedClass = ''
        $focusedType = ''
        try {
            $focused = [System.Windows.Automation.AutomationElement]::FocusedElement
            if ($null -ne $focused) { $focusedClass = [string]$focused.Current.ClassName; $focusedType = [string]$focused.Current.ControlType.ProgrammaticName }
        }
        catch { Note "M2a: the focused element could not be read: $($_.Exception.Message)" }
        $toolButton = ($focusedClass -match 'NavigableToolButton')
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm2a-arrow-up'; focusOnToolButton = $toolButton; focusedClass = $focusedClass; focusedControlType = $focusedType })
        Note "M2a: after one arrow up the focus is on a toolbar button: $toolButton (class '$focusedClass'); information only"

        # --- M2. Ctrl+N opens the "Add computer" dialog with the keyboard focus in an empty field. ---
        Enter-Step -Id 'M2' -Title 'Ctrl+N: the Add computer dialog, an empty field with the keyboard focus'
        Send-FgChord -Modifiers @([byte]0x11) -Vk ([byte]0x4E)
        $fieldReady = Wait-For -Seconds 5 -Condition { $v = Get-MlEditValue; ($null -ne $v) -and ($v.Length -eq 0) }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm2-dialog'; emptyFieldWithFocus = $fieldReady })
        if (-not $fieldReady) { Stop-NotApplicable 'M2: Ctrl+N opened no empty field with the keyboard focus within 5 s, so the keyboard was not measured over the dialog' }
        if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 3)) { Problem 'M2: the client lost the foreground after Ctrl+N' }

        # --- M3. The keyboard over the full-screen client window: the topmost window under 5 of 5 points, no activation. ---
        Enter-Step -Id 'M3' -Title 'Keyboard over the client UI: the overlay is the window under the pointer, the foreground stays'
        if (-not (Open-FgOsk -Step 'M3')) { throw 'M3: no oskOpened and oskPanelShown within 5 s of the keyboard key' }
        if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 3)) { Problem 'M3: the keyboard took the foreground from the client' }
        $overlay = Test-MlOverlay
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm3-overlay'; fullScreen = $geometry.fullScreen; width = $overlay.width; height = $overlay.height; hits = $overlay.hits; total = 5; aboveIsClient = $overlay.aboveIsClient; aboveIsOsk = $overlay.aboveIsOsk; visible = $overlay.visible })
        Note ("M3: {0} of 5 points are the keyboard window, the point 20 px above it is the client {1}, visible {2}" -f $overlay.hits, $overlay.aboveIsClient, $overlay.visible)
        if ($overlay.width -le 0 -or $overlay.height -le 0) { Problem 'M3: the keyboard window has no size' }
        if ($overlay.hits -ne 5) { Problem "M3: only $($overlay.hits) of 5 points of the keyboard window have it as their root window over the client" }
        if (-not $overlay.aboveIsClient) { Problem 'M3: the point 20 px above the keyboard window is not the window of the client (the keyboard covers more than its panel, or the client is gone)' }
        if (-not $overlay.visible) { Problem 'M3: the keyboard window is not visible' }
        if (-not $geometry.fullScreen) {
            $reason = "M3: the client window is not full screen (uidisplaymode '$displayMode'), so the overlay over a full-screen window was not measured"
            Note $reason
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm3-not-applicable'; reason = $reason })
            $stepsNotApplicable.Add($reason)
            [void]$stepsPartNotApplicable.Add($script:currentStep)
        }
        Save-Evidence -Stage 'm3-osk-over-moonlight' -Window $fgWindow -Extra @{ hits = $overlay.hits; fullScreen = $geometry.fullScreen }

        # --- M4. The address by D-pad (the walk of the fixture, through the "123" layer). ---
        Enter-Step -Id 'M4' -Title 'D-pad typing of the host address into the field of the dialog'
        $sentBefore = Get-FgCount -Msg 'foregroundTextSent'
        $droppedBefore = Get-FgCount -Msg 'textInsertDropped'
        [void](Invoke-FgWalk -Keys $addressWalk.walk -Step 'M4')
        $matched = Assert-MlValue -Expected $MlAddress -Step 'M4'
        if (-not $matched) { Problem 'M4: the field of the dialog does not hold the typed address within 3 s (letters and digits by SendInput Unicode; DW-248)' }
        Start-Sleep -Milliseconds 500
        $sentCalls = (Get-FgCount -Msg 'foregroundTextSent') - $sentBefore
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm4-sink'; foregroundTextSent = $sentCalls; expected = $MlAddress.Length })
        Note "M4: foregroundTextSent x$sentCalls (expected $($MlAddress.Length))"
        if ($sentCalls -ne $MlAddress.Length) { Problem "M4: foregroundTextSent x$sentCalls, expected $($MlAddress.Length) (one per character)" }

        # --- M5. A Polish letter by long OK, then "Usun": the field holds the letter, then the address again. ---
        Enter-Step -Id 'M5' -Title 'a Polish letter (long OK variant) and "Usun" in the field of the dialog'
        $sentBefore = Get-FgCount -Msg 'foregroundTextSent'
        [void](Invoke-FgWalk -Keys $polishRest -Step 'M5-letter')
        $matched = Assert-MlValue -Expected ($MlAddress + $MlPolish) -Step 'M5-letter'
        if (-not $matched) { Problem 'M5: the Polish letter did not reach the field of the client (VK_PACKET with a Polish letter; DW-248)' }
        Start-Sleep -Milliseconds 300
        $letterCalls = (Get-FgCount -Msg 'foregroundTextSent') - $sentBefore
        $sentBefore = Get-FgCount -Msg 'foregroundTextSent'
        [void](Invoke-FgWalk -Keys $deleteRest -Step 'M5-delete')
        $matched = Assert-MlValue -Expected $MlAddress -Step 'M5-delete'
        if (-not $matched) { Problem 'M5: "Usun" did not delete the Polish letter in the field of the client (VK_BACK with a scan code 0; DW-248, wScan)' }
        Start-Sleep -Milliseconds 300
        $eraseCalls = (Get-FgCount -Msg 'foregroundTextSent') - $sentBefore
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm5-sink'; letterCalls = $letterCalls; eraseCalls = $eraseCalls })
        Note "M5: foregroundTextSent x$letterCalls for the letter (expected 1) and x$eraseCalls for the deletion (expected 1)"
        if ($letterCalls -ne 1) { Problem "M5: foregroundTextSent x$letterCalls for the letter, expected 1" }
        if ($eraseCalls -ne 1) { Problem "M5: foregroundTextSent x$eraseCalls for the deletion, expected 1" }

        # After M3-M5: the client keeps the foreground and the field its focus; nothing was dropped.
        $droppedCalls = (Get-FgCount -Msg 'textInsertDropped') - $droppedBefore
        if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 3)) { Problem 'M5: the client lost the foreground while the keyboard typed' }
        if ($null -eq (Get-MlEdit)) { Problem 'M5: the field of the dialog lost the keyboard focus while the keyboard typed' }
        if ($droppedCalls -ne 0) { Problem "M5: textInsertDropped x$droppedCalls over the window itself, expected 0" }
        if (-not (Get-FgOskOpen)) { Problem 'M5: the keyboard closed while the address was typed' }
        Save-Evidence -Stage 'm5-typed' -Window $fgWindow

        # --- M6. F2 closes the keyboard; the field keeps its focus and its text. ---
        Enter-Step -Id 'M6' -Title 'Keyboard key: the keyboard closes, the field keeps the focus and the text'
        if (-not (Close-FgOsk -Step 'M6')) { throw 'M6: the keyboard did not close' }
        Start-Sleep -Milliseconds 500
        if ((Get-MlEditValue) -cne $MlAddress) { Problem 'M6: the field is gone, lost its focus or changed after the keyboard closed' }
        if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 3)) { Problem 'M6: the client lost the foreground when the keyboard closed' }

        # --- M7. Cancel the dialog (no host is added), Home, Zamknij: the client is closed by the product; the host list is as before. ---
        Enter-Step -Id 'M7' -Title 'Cancel the dialog, Zamknij closes the client, the host list is unchanged'
        $cancelled = $false
        try {
            $root = [System.Windows.Automation.AutomationElement]::FromHandle($fgWindow)
            $buttons = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)))
            foreach ($button in $buttons) {
                $name = [string]$button.Current.Name
                if ($name -ieq 'Cancel' -or $name -ieq 'Anuluj') {
                    ([System.Windows.Automation.InvokePattern]$button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)).Invoke()
                    $cancelled = Wait-For -Seconds 3 -Condition { $null -eq (Get-MlEdit) }
                    break
                }
            }
        }
        catch { Note "M7: the dialog could not be cancelled through UI Automation: $($_.Exception.Message)" }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm7-dialog'; dialogCancelled = $cancelled })
        Note "M7: dialogCancelled $cancelled (not a verdict; the client is closed next)"
        $mark = (@(Get-RunEntries -ProcessId $fgApp.Id)).Count
        Note 'injected Home'
        Send-Key -Vk $fgVks['home']
        $backgrounded = Wait-For -Seconds 10 -Condition { @(Get-RunEntriesSince -ProcessId $fgApp.Id -Mark $mark -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $MlTileId -and $_.data.to -eq 'background' }).Count -ge 1 }
        if (-not $backgrounded) { Problem 'M7: the tile did not reach background on Home' }
        Send-ShellTileKey -App $fgApp -Vk $fgVks['ok'] -Name ('long OK ({0} ms, AppMenu)' -f ($LongPressMs + 300)) -HoldMs ($LongPressMs + 300)
        Start-Sleep -Milliseconds 1200
        $mark = (@(Get-RunEntries -ProcessId $fgApp.Id)).Count
        Send-AppMenuKey -Vk $fgVks['down'] -Name 'Down'
        Send-AppMenuKey -Vk $fgVks['ok'] -Name 'OK (Zamknij)'
        $stopped = Wait-For -Seconds 30 -Condition { @(Get-RunEntriesSince -ProcessId $fgApp.Id -Mark $mark -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $MlTileId -and $_.data.to -eq 'notRunning' }).Count -ge 1 }
        if (-not $stopped) { Problem 'M7: the tile did not reach notRunning after Zamknij' }
        $windowGone = Wait-For -Seconds 10 -Condition { -not $native::IsWindow($fgWindow) }
        $clientGone = Wait-For -Seconds 10 -Condition { @(Get-Process -Name 'Moonlight' -ErrorAction SilentlyContinue).Count -eq 0 }
        $stoppedEntry = @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'appStopped' | Where-Object { $_.data.appId -eq $MlTileId }) | Select-Object -Last 1
        $graceful = if ($null -ne $stoppedEntry) { [string]$stoppedEntry.data.graceful } else { 'no appStopped entry' }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm7-closed'; stopped = $stopped; windowGone = $windowGone; clientGone = $clientGone; graceful = $graceful })
        Note "M7: notRunning $stopped, window gone $windowGone, client gone $clientGone, graceful $graceful"
        if (-not $windowGone) { Problem 'M7: the client window still exists after Zamknij' }
        if (-not $clientGone) { Problem 'M7: a Moonlight process is left after Zamknij' }
        $hostsAfter = Get-MlHostsSnapshot
        $hostsSame = ($hostsAfter.text -ceq $hostsBefore.text)
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'm7-hosts'; before = $hostsBefore.count; after = $hostsAfter.count; unchanged = $hostsSame })
        Note "M7: host list before $($hostsBefore.count), after $($hostsAfter.count), unchanged $hostsSame"
        if (-not $hostsSame) {
            # The list is put back in `finally`, once the client is certainly gone: it rewrites the key on exit.
            $hostsProblemReported = $true
            Problem 'M7: the host list of the client changed (host list changed); it is put back from the copy'
        }

        # --- The whole run: no leaks, no activation, no timeout of the queue, no target change on a live window. ---
        Enter-Step -Id 'end' -Title 'the log and the evidence hold no address and no Polish letter; no activation, no queue timeout, no targetChanged'
        $logText = (@(Get-RunEntries -ProcessId $fgApp.Id -Raw) -join "`n")
        $evidenceText = ''
        foreach ($file in @(Get-ChildItem -LiteralPath $evidenceDir -File -Filter '*.jsonl' -ErrorAction SilentlyContinue)) { $evidenceText += [System.IO.File]::ReadAllText($file.FullName) }
        if ($logText.Contains($MlAddress)) { Problem 'the typed address is in the app log' }
        if ($logText.Contains($MlPolish) -or $logText -match $MlPolishEscape) { Problem 'the typed Polish letter is in the app log' }
        if ($evidenceText.Contains($MlAddress)) { Problem 'the typed address is in the evidence' }
        if ($evidenceText.Contains($MlPolish) -or $evidenceText -match $MlPolishEscape) { Problem 'the typed Polish letter is in the evidence' }
        $activated = Get-FgCount -Msg 'oskWindowActivated'
        $queueTimeouts = Get-FgCount -Msg 'inputInjectionShutdownTimedOut'
        $textDropped = @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'oskTextDropped')
        $changed = @($textDropped | Where-Object { $_.data.reason -ceq 'targetChanged' }).Count
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'end-counts'; oskWindowActivated = $activated; inputInjectionShutdownTimedOut = $queueTimeouts; oskTextDropped = $textDropped.Count; targetChanged = $changed })
        Note "end: oskWindowActivated x$activated, inputInjectionShutdownTimedOut x$queueTimeouts, oskTextDropped x$($textDropped.Count) (targetChanged x$changed)"
        if ($activated -ne 0) { Problem "oskWindowActivated x$activated over the run, expected 0" }
        if ($queueTimeouts -ne 0) { Problem "inputInjectionShutdownTimedOut x$queueTimeouts over the run, expected 0" }
        if ($textDropped.Count -ne 0) { Problem "oskTextDropped x$($textDropped.Count) over the run, expected 0 (targetChanged x${changed})" }
        foreach ($entry in @(Get-RunEntries -ProcessId $fgApp.Id | Where-Object { $_.level -in @('warn', 'error') -and $_.msg -ne 'appIconMissing' })) {
            Problem ("unexpected log {0}: {1} {2}" -f $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4))
        }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; notApplicable = @($stepsNotApplicable); problems = @($problems) })
    }
    catch {
        $script:stoppedIn = $script:currentStep
        # A step the system did not let the check take ends the run early (Stop-NotApplicable): that is exit 2, not a pass.
        if ($script:notApplicable) { $abortedNotApplicable = $script:notApplicable }
        else { $problems.Add(('[{0}] run aborted: {1}' -f $script:currentStep, $_.Exception.Message)) }
    }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                if ($null -ne $script:fgApp -and -not $script:fgApp.HasExited) {
                    [void]$script:fgApp.CloseMainWindow()
                    if (-not $script:fgApp.WaitForExit(8000)) { Stop-Process -Id $script:fgApp.Id -Force -ErrorAction SilentlyContinue }
                }
            },
            {
                # The client of this run only (the root pid of appWindowAttached): its own window message first, then Stop-Process after 8 s. Never a client of a person.
                if ($clientPid -gt 0) {
                    $left = Get-Process -Id $clientPid -ErrorAction SilentlyContinue
                    if ($null -ne $left -and $left.ProcessName -ieq 'Moonlight') {
                        [void]$left.CloseMainWindow()
                        if (-not $left.WaitForExit(8000)) { Stop-Process -Id $clientPid -Force -ErrorAction SilentlyContinue }
                    }
                }
            },
            {
                if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
                elseif (-not $hadApps -and (Test-Path -LiteralPath $appsPath)) { Remove-Item -LiteralPath $appsPath -Force -ErrorAction SilentlyContinue }
            },
            {
                # The host list is compared again once the client has exited (it no longer rewrites the key) and put back when it differs, whether M7 saw it or the run
                # ended before M7 (a run that stopped early reports it too).
                if ($null -ne $hostsBefore) {
                    $afterRun = Get-MlHostsSnapshot
                    if ($afterRun.text -cne $hostsBefore.text) {
                        if (-not $hostsProblemReported) { $problems.Add('[cleanup] the host list of the client changed (host list changed); it is put back from the copy') }
                        Restore-MlHosts -CopyPath $hostsCopy -HadCopy $hostsExported
                    }
                }
            },
            {
                Remove-Item -LiteralPath $hostsCopy -Force -ErrorAction SilentlyContinue
            }
        ) -OnProblem { param($Message) $problems.Add('[cleanup] ' + $Message) }
    }

    Write-OskSteps -Facts @{ Scenario = $OskScenario; Problems = $problems.ToArray(); Entered = @($stepRecord.Begun); StoppedIn = $script:stoppedIn; NotApplicable = $script:notApplicable; PartNotApplicable = @($stepsPartNotApplicable) } -Ledger $stepLedger
    Write-Host ''
    Write-Host ('Evidence: ' + $evidenceDir)
    if ($problems.Count -gt 0) {
        Write-Host ('VERDICT FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
        $problems | ForEach-Object { Write-Host ('  - ' + $_) }
        return 1
    }

    if ($stepsNotApplicable.Count -gt 0) {
        Write-Host 'Steps not applicable (recorded in the evidence):'
        $stepsNotApplicable | ForEach-Object { Write-Host ('  - ' + $_) }
    }

    if ($abortedNotApplicable) {
        # The run ended before M7: the later steps were not measured, so it is neither a pass nor a failure.
        Write-Host ('VERDICT not applicable: ' + $abortedNotApplicable)
        return 2
    }

    if ($stepsNotApplicable.Count -gt 0) {
        Write-Host 'VERDICT PASS: the keyboard typed an address, a Polish letter and a deletion into the Add computer dialog of the Moonlight client through one SendInput queue, the host list is unchanged; the steps listed above as not applicable were not measured.' -ForegroundColor Green
    }
    else {
        Write-Host 'VERDICT PASS: the keyboard over the full-screen Moonlight client UI took 5 of 5 points, typed an address, a Polish letter and a deletion into the Add computer dialog through one SendInput queue without leaving the foreground, and the host list is unchanged.' -ForegroundColor Green
    }

    return 0
}
