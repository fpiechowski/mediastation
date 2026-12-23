# The `-Target foreground` scenario of tools/check-osk-netflix.ps1 (ticket 10.9, AD-9, DW-247, DW-250, DW-251, DW-221): the on-screen keyboard over a `native` tile
# (Notepad as the stand-in for Plex), whose characters and "Usun" go to the window in the foreground through SendInput, one queue and one thread (`input-injection`).
# Dot-sourced by check-osk-netflix.ps1 before its web preflight, so no Edge, no profile and no Netflix account are touched. It uses the variables and the
# functions that script defines before the dot-source (`$MediaStation`, `$LogsDir`, `$evidenceDir`, `$problems`, `$native`, `$repoRoot`, `Stop-CouldNotRun`,
# `Stop-NotApplicable`, `Problem`, `Enter-Step`, `Write-OskSteps`, `$OskScenario`, `$stepLedger`, `$stepsPartNotApplicable`) and the helpers of tools/MediaStation.Checks.psm1. Windows PowerShell 5.1 and PowerShell 7.
#
# The document of the check is its own empty temporary file; the typed marker is never printed or written to the evidence (only lengths and booleans), and the
# end of the run looks for it in the app log and in the evidence. Notepad is never closed with `taskkill`: the product's own Zamknij closes it, a leftover window
# gets `WM_CLOSE`. The foreign window is a process of the check itself (a WinForms window with a text box), never a window of a person.

$FgMarker = 'zqzq'
# The Polish letter is built from its code point so this file holds no non-ASCII text.
$FgPolish = [string][char]0x0105
# Ticket 10.10: the phrase of F3p ("pamietniki wampirow" with its Polish letters) is read from tools/fixtures/osk-replay-walks.json; its pieces that must never
# reach the log or the evidence are built here from code points, so this file holds no non-ASCII text.
$FgPhraseWord = 'pami' + [string][char]0x0119 + 'tniki'
$FgPhraseLeaks = @($FgPhraseWord, 'wampir', [string][char]0x0119, [string][char]0x00F3)
$FgPhraseEscapes = @('\\u0119', '\\u00f3')
$FgAppId = ''
$FgTypeSeconds = 3

if (-not ('OskForeground.Win' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace OskForeground
{
    public static class Win
    {
        private delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hWnd, StringBuilder name, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, StringBuilder lParam);
        [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        public static string ClassOf(IntPtr window)
        {
            StringBuilder name = new StringBuilder(256);
            return GetClassNameW(window, name, 256) > 0 ? name.ToString() : string.Empty;
        }

        public static uint PidOf(IntPtr window)
        {
            uint pid;
            GetWindowThreadProcessId(window, out pid);
            return pid;
        }

        public static long RootOf(IntPtr window)
        {
            IntPtr root = GetAncestor(window, 2);
            return root == IntPtr.Zero ? window.ToInt64() : root.ToInt64();
        }

        // The text control of a Notepad window: the first descendant of one of the classes the control has had.
        public static IntPtr FindEdit(IntPtr window)
        {
            IntPtr found = IntPtr.Zero;
            EnumChildWindows(window, delegate (IntPtr child, IntPtr l)
            {
                string cls = ClassOf(child);
                if (cls == "RichEditD2DPT" || cls == "RICHEDIT50W" || cls == "Edit") { found = child; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        public static string ReadText(IntPtr control)
        {
            if (control == IntPtr.Zero) { return string.Empty; }
            int length = (int)SendMessageW(control, 0x000E, IntPtr.Zero, IntPtr.Zero);
            if (length <= 0) { return string.Empty; }
            StringBuilder text = new StringBuilder(length + 1);
            SendMessageW(control, 0x000D, (IntPtr)(length + 1), text);
            return text.ToString();
        }

        // The texts of every `Edit` descendant, joined: the file name field of a Save As dialog is one of them. Compared before and after, never printed.
        public static string ReadAllEdits(IntPtr window)
        {
            List<string> texts = new List<string>();
            EnumChildWindows(window, delegate (IntPtr child, IntPtr l)
            {
                if (ClassOf(child) == "Edit") { texts.Add(ReadText(child)); }
                return true;
            }, IntPtr.Zero);
            return string.Join("|", texts.ToArray());
        }

        // Visible top-level windows of a process.
        public static long[] TopLevelOf(uint pid)
        {
            List<long> windows = new List<long>();
            EnumWindows(delegate (IntPtr window, IntPtr l)
            {
                if (IsWindowVisible(window) && PidOf(window) == pid) { windows.Add(window.ToInt64()); }
                return true;
            }, IntPtr.Zero);
            return windows.ToArray();
        }
    }
}
'@
}

$fgWin = [OskForeground.Win]

function Get-Foreground {
    $window = $native::GetForegroundWindow()
    [uint32]$owner = 0
    [void]$native::GetWindowThreadProcessId($window, [ref]$owner)
    return [ordered]@{ hwnd = $window.ToInt64(); pid = [int]$owner }
}

function Get-FgKeyCode {
    # The code of $Kind in input.json: the keyboard entry ("*") first, because keybd_event has no remote device.
    param([string]$Kind)
    foreach ($device in @($inputConfig.devices | Sort-Object { if ($_.signature -eq '*') { 0 } else { 1 } })) {
        foreach ($property in $device.keys.PSObject.Properties) {
            if ($property.Value -eq $Kind) { return [byte][Convert]::ToInt32($property.Name, 16) }
        }
    }
    return $null
}

function Get-FgCount {
    param([string]$Msg)
    return @(Get-RunEntries -ProcessId $fgApp.Id -Msg $Msg).Count
}

function Get-FgFixtureWalk {
    # A walk of tools/fixtures/osk-replay-walks.json by name: its keys (`long-ok` stays one item) and the text it must give. The fixture is the one that
    # `The_walks_of_the_powershell_replay_port_give_the_same_text_in_the_panel_model` runs through the panel model of the app and check-run-entries.ps1 through
    # Get-OskReplayText, so a walk of this check is proved on both sides before it is ever typed. Returns an object with `walk` and `expect`.
    param([string]$Name)
    $path = Join-Path (Split-Path -Parent $PSScriptRoot) 'fixtures\osk-replay-walks.json'
    $case = @((Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json) | Where-Object { $_.name -ceq $Name })
    if ($case.Count -ne 1) { throw "the walk '$Name' is not in $path exactly once" }
    return [pscustomobject]@{ walk = @(([string]$case[0].walk) -split '\s+' | Where-Object { $_.Length -gt 0 }); expect = [string]$case[0].expect }
}

function Get-FgOskOpen { return (Get-FgCount -Msg 'oskOpened') -gt (Get-FgCount -Msg 'oskClosed') }

function Get-FgDropCount {
    # `oskTextDropped` entries of the run with one reason (ticket 11.7, DW-250: the port refuses a character over a foreign window as `targetNotForeground`).
    param([string]$Reason)
    return @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'oskTextDropped' | Where-Object { $_.data.reason -ceq $Reason }).Count
}

function Get-FgTargetLostClosed {
    # `oskClosed` entries with `reason=targetLost`: the keyboard the port closed because the window of its target is no longer in front (ticket 11.7).
    return @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'oskClosed' | Where-Object { $_.data.reason -ceq 'targetLost' })
}

function Get-FgActionCount {
    # How many of the given `oskClosed` entries carry an `action` field: a close that no Action caused has none.
    param($Entries)
    return @(@($Entries) | Where-Object { $null -ne $_.data.PSObject.Properties['action'] }).Count
}

function Get-FgDocument {
    # The document of the check, read with WM_GETTEXT; '' when another tab is active, so a document of a person is never read.
    if (-not $native::IsWindow($fgWindow)) { return '' }
    if ((Get-WindowTitleText -Handle $fgWindow).IndexOf($fgStem, [StringComparison]::OrdinalIgnoreCase) -lt 0) { return '' }
    return $fgWin::ReadText($fgWin::FindEdit($fgWindow))
}

function Assert-FgOwnDocument {
    # The guard before every key: the active tab is the document of the check, so no key can reach a tab of a person.
    if (-not $native::IsWindow($fgWindow)) { throw 'the Notepad window is gone, so no key is sent' }
    if ((Get-WindowTitleText -Handle $fgWindow).IndexOf($fgStem, [StringComparison]::OrdinalIgnoreCase) -lt 0) { throw 'the active tab of Notepad is not the document of the check, so no key is sent' }
}

function Assert-FgDocument {
    # What the document holds within a few seconds; the expected text is never printed or written, only its length and whether it matched.
    param([string]$Expected, [string]$Step)
    $seen = Wait-For -Seconds $FgTypeSeconds -Condition { (Get-FgDocument) -ceq $Expected }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-document"; length = $Expected.Length; matched = $seen })
    Note ("{0}: the document holds the expected {1} characters: {2}" -f $Step, $Expected.Length, $seen)
    if (-not $seen) { Problem "${Step}: the document of Notepad does not hold the expected text within $FgTypeSeconds s" }
    return $seen
}

function Press-FgKey {
    # One key while the panel is open: one new `oskActionApplied`. -Long holds OK past the long-press threshold of input.json.
    param([string]$Key, [string]$Step, [switch]$Long)
    $before = Get-FgCount -Msg 'oskActionApplied'
    Note "injected $Key$(if ($Long) { ' (long)' }), $Step"
    if ($Long) { Send-Key -Vk $fgVks[$Key] -HoldMs ($LongPressMs + 300) } else { Send-Key -Vk $fgVks[$Key] }
    if (-not (Wait-For -Seconds 3 -Condition { (Get-FgCount -Msg 'oskActionApplied') -gt $before })) { Problem "${Step}: no oskActionApplied within 3 s of $Key"; return $null }
    Start-Sleep -Milliseconds 120
    return @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'oskActionApplied' | Select-Object -Skip $before)[0]
}

function Invoke-FgWalk {
    # The keys of a walk, one `oskActionApplied` each. An item is a key name, or `long-ok`; the entry of the last key is returned.
    param([string[]]$Keys, [string]$Step)
    $last = $null
    foreach ($item in $Keys) {
        $last = if ($item -ceq 'long-ok') { Press-FgKey -Key 'ok' -Step $Step -Long } else { Press-FgKey -Key $item -Step $Step }
    }
    return $last
}

function Invoke-FgPerMonitor {
    # Physical pixels: window rectangles and the cursor in the space of the monitor, the space of the `pt` of the mouse hook.
    param([scriptblock]$Script)
    $previous = $native::SetThreadDpiAwarenessContext([IntPtr](-4))
    try { & $Script }
    finally { if ($previous -ne [IntPtr]::Zero) { [void]$native::SetThreadDpiAwarenessContext($previous) } }
}

function Move-FgCursorTo {
    # An injected absolute move, which the mouse hook sees as it sees a gyroscope; X and Y are physical pixels of the primary screen.
    param([int]$X, [int]$Y)
    Invoke-FgPerMonitor {
        $width = $native::GetSystemMetrics(0)
        $height = $native::GetSystemMetrics(1)
        $nx = [int][math]::Round($X * 65535.0 / ($width - 1))
        $ny = [int][math]::Round($Y * 65535.0 / ($height - 1))
        $native::mouse_event(0x8001, $nx, $ny, 0, [UIntPtr]::Zero)
    }
    Start-Sleep -Milliseconds 120
}

function Get-FgOskRect {
    return (Invoke-FgPerMonitor { $r = New-Object OskCheck.Native+RECT; [void]$native::GetWindowRect($fgOskWindow, [ref]$r); $r })
}

function Send-FgChord {
    # Ctrl+Shift+<key> or Ctrl+<key>, as keybd_event of the check (the product's hook passes keys that map to no Action).
    param([byte[]]$Modifiers, [byte]$Vk)
    foreach ($modifier in $Modifiers) { $native::keybd_event($modifier, 0, 0, [UIntPtr]::Zero) }
    Start-Sleep -Milliseconds 40
    $native::keybd_event($Vk, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    $native::keybd_event($Vk, 0, 2, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 40
    foreach ($modifier in @($Modifiers | Sort-Object -Descending)) { $native::keybd_event($modifier, 0, 2, [UIntPtr]::Zero) }
}

function Open-FgOsk {
    # F2 (the `Keyboard` key of input.json) in the `app` mode: `oskOpened` with a foreground target and `oskPanelShown`. Returns whether it opened.
    param([string]$Step)
    $openedBefore = Get-FgCount -Msg 'oskOpened'
    $shownBefore = Get-FgCount -Msg 'oskPanelShown'
    Note "injected keyboard (F2), $Step"
    Send-Key -Vk $fgVks['keyboard']
    $opened = Wait-For -Seconds 5 -Condition { (Get-FgCount -Msg 'oskOpened') -gt $openedBefore -and (Get-FgCount -Msg 'oskPanelShown') -gt $shownBefore }
    if (-not $opened) { return $false }
    $openedEntry = @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'oskOpened' | Select-Object -Skip $openedBefore)[0]
    $shownEntry = @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'oskPanelShown' | Select-Object -Skip $shownBefore)[0]
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$Step-osk-opened"; field = $openedEntry.data.field; reason = [string]$openedEntry.data.reason; targetKind = [string]$shownEntry.data.targetKind })
    if ($openedEntry.data.field -ne $true) { Problem "${Step}: oskOpened field is '$($openedEntry.data.field)', expected true (a foreground target)" }
    if ([string]$shownEntry.data.targetKind -ine 'foreground') { Problem "${Step}: oskPanelShown targetKind is '$($shownEntry.data.targetKind)', expected foreground" }
    Start-Sleep -Milliseconds 600
    return $true
}

function Close-FgOsk {
    param([string]$Step)
    $closedBefore = Get-FgCount -Msg 'oskClosed'
    Note "injected keyboard (F2), close, $Step"
    Send-Key -Vk $fgVks['keyboard']
    if (-not (Wait-For -Seconds 5 -Condition { (Get-FgCount -Msg 'oskClosed') -gt $closedBefore })) { Problem "${Step}: no oskClosed within 5 s of the keyboard key"; return $false }
    return $true
}

function Get-FgExtraWindows {
    # The top-level windows of Notepad besides the document window and the popup hosts of the packaged app: a dialog (Save as) that is still open.
    return @(@($fgWin::TopLevelOf([uint32]$notepadPid)) | Where-Object { $_ -ne $fgWindow.ToInt64() -and -not (Test-PopupHostClass -ClassName $fgWin::ClassOf([IntPtr]$_)) })
}

function Get-FgForeignLength {
    # The length the foreign window wrote to its file; -1 when it cannot be read as a number (the writer rewrites the file every 200 ms, so a read may collide
    # with it, and an empty read must never count as "0 characters").
    param([string]$Path)
    for ($try = 0; $try -lt 6; $try++) {
        $text = ''
        try { $text = [System.IO.File]::ReadAllText($Path).Trim() } catch { $text = '' }
        if ($text -match '^\d+$') { return [int]$text }
        Start-Sleep -Milliseconds 250
    }
    return -1
}

function Wait-FgForeground {
    param([IntPtr]$Handle, [double]$Seconds = 6)
    return Wait-For -Seconds $Seconds -Condition { (Get-Foreground).hwnd -eq $Handle.ToInt64() }
}

$FgForeignScript = @'
param([string]$Out, [string]$Title)
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$form = New-Object System.Windows.Forms.Form
$form.Text = $Title
$form.TopMost = $true
$form.StartPosition = 'Manual'
$form.Location = New-Object System.Drawing.Point(40, 40)
$form.Size = New-Object System.Drawing.Size(420, 160)
$box = New-Object System.Windows.Forms.TextBox
$box.Multiline = $true
$box.Dock = 'Fill'
$form.Controls.Add($box)
$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 200
# Only the length of the text goes to the file: the evidence never holds what was typed.
$timer.Add_Tick({ try { [System.IO.File]::WriteAllText($Out, [string]$box.Text.Length) } catch { } })
$timer.Start()
[void]$form.ShowDialog()
'@

function Invoke-ForegroundScenario {
    $script:currentStep = 'setup'
    $script:fgApp = $null
    $script:fgWindow = [IntPtr]::Zero
    $script:fgOskWindow = [IntPtr]::Zero
    $script:fgStem = 'mediastation-osk-foreground-' + [Guid]::NewGuid().ToString('N').Substring(0, 12)
    $stepsNotApplicable = New-Object System.Collections.Generic.List[string]
    $script:notApplicable = ''
    $abortedNotApplicable = ''
    $notepadExe = Join-Path $env:WINDIR 'System32\notepad.exe'
    $tempDir = Join-Path ([System.IO.Path]::GetTempPath()) 'MediaStation.OskForeground'
    $tempFile = Join-Path $tempDir ($script:fgStem + '.txt')
    $foreignDir = Join-Path ([System.IO.Path]::GetTempPath()) ('MediaStation.OskForeign-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
    $foreignScript = Join-Path $foreignDir 'foreign-window.ps1'
    $foreignOut = Join-Path $foreignDir 'length.txt'
    $foreignTitle = 'mediastation-osk-foreign-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
    $foreign = $null
    $configDir = Join-Path $env:LOCALAPPDATA 'MediaStation\config'
    $appsPath = Join-Path $configDir 'apps.json'
    $backupPath = $appsPath + '.restore-bak'
    $hadApps = Test-Path -LiteralPath $appsPath

    # --- Preflight: nothing is started before these hold. ---
    if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - publish Release first." -StepReason 'no-build' }
    if (-not (Test-Path -LiteralPath $notepadExe)) { Stop-CouldNotRun "$notepadExe not found." }
    $lockReason = Wait-ForegroundLock
    if ($lockReason) { Stop-CouldNotRun $lockReason -StepReason 'lock' }
    if (Test-Path -LiteralPath $backupPath) { Stop-CouldNotRun "an orphaned $backupPath exists; put it back as apps.json (or delete it) and retry" }
    if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' -StepReason 'busy' }
    # Notepad of Windows 11 restores the tabs of the last session: a Notepad that runs is a person's, so the check never types into it and never starts beside it.
    if ((Get-NotepadProcessCount) -gt 0) { Stop-CouldNotRun 'Notepad is already running (its tabs are a person''s work); close it and retry' -StepReason 'busy' }
    $sample = @((Get-Content -LiteralPath (Join-Path (Split-Path -Parent $PSScriptRoot) 'samples\config\apps.json') -Raw -Encoding UTF8 | ConvertFrom-Json).apps | Where-Object { $_.type -eq 'native' })
    if ($sample.Count -lt 1) { throw 'tools/samples/config/apps.json has no native entry.' }
    $script:FgAppId = [string]$sample[0].id
    $inputPath = Join-Path $configDir 'input.json'
    if (-not (Test-Path -LiteralPath $inputPath)) { $inputPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'samples\config\input.json' }
    $script:inputConfig = Get-Content -LiteralPath $inputPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $script:LongPressMs = if ($null -ne $inputConfig.timing -and $null -ne $inputConfig.timing.longPressMs) { [int]$inputConfig.timing.longPressMs } else { 600 }
    $script:fgVks = @{}
    foreach ($kind in 'left', 'right', 'up', 'down', 'ok', 'home', 'back', 'keyboard') {
        $script:fgVks[$kind] = Get-FgKeyCode -Kind $kind
        if ($null -eq $script:fgVks[$kind]) { Stop-CouldNotRun "input.json has no key for $kind" }
    }

    [void](New-Item -ItemType Directory -Path $evidenceDir -Force)
    [void](New-Item -ItemType Directory -Path $tempDir -Force)
    [void](New-Item -ItemType Directory -Path $foreignDir -Force)
    $machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; mediaStation = $MediaStation; target = 'foreground' }
    Note ('machine ' + ($machine | ConvertTo-Json -Compress))
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

    $tile = [ordered]@{ type = 'native'; id = $script:FgAppId; category = [string]$sample[0].category; title = [string]$sample[0].title; icon = [string]$sample[0].icon; exe = $notepadExe; args = @($tempFile) }
    try {
        if ($hadApps) { Copy-Item -LiteralPath $appsPath -Destination $backupPath -Force }
        [System.IO.File]::WriteAllText($tempFile, '', (New-Object System.Text.UTF8Encoding $false))
        [void](New-Item -ItemType Directory -Path $configDir -Force)
        Set-Content -LiteralPath $appsPath -Value (@{ apps = @($tile) } | ConvertTo-Json -Depth 5) -Encoding UTF8
        Remove-Item Env:\MEDIASTATION_DEV_HARNESS -ErrorAction SilentlyContinue

        # --- F1. The tile starts Notepad on the check's own file and it is the foreground window. ---
        Enter-Step -Id 'F1' -Title 'OK on the native tile: Notepad on its own file is in the foreground'
        $script:fgApp = Start-Process -FilePath $MediaStation -PassThru
        Note ('MediaStation pid {0}, tile {1} -> {2} {3}' -f $fgApp.Id, $FgAppId, $notepadExe, $tempFile)
        if (-not (Wait-For -Seconds 30 -Condition { $fgApp.Refresh(); $fgApp.MainWindowHandle -ne 0 })) { throw 'MediaStation window did not appear within 30 s.' }
        if (-not (Wait-For -Seconds 30 -Condition { (Get-FgCount -Msg 'snapshotPublished') -ge 1 })) { throw 'No snapshotPublished within 30 s.' }
        if ((Get-FgCount -Msg 'devHarnessEnabled') -ne 0) { throw 'The dev harness is enabled.' }
        $created = @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'oskWindowCreated')
        if ($created.Count -ne 1) { throw "oskWindowCreated x$($created.Count): the keyboard window is not created at the start" }
        $script:fgOskWindow = [IntPtr]([int64]$created[0].data.hwnd)
        $mark = (@(Get-RunEntries -ProcessId $fgApp.Id)).Count
        Send-ShellTileKey -App $fgApp -Vk $fgVks['ok'] -Name 'OK (start)'
        if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntriesSince -ProcessId $fgApp.Id -Mark $mark -Msg 'appWindowAttached').Count -ge 1 })) { throw 'F1: no appWindowAttached within 30 s (the Notepad window never appeared).' }
        $attached = @(Get-RunEntriesSince -ProcessId $fgApp.Id -Mark $mark -Msg 'appWindowAttached')[0]
        $script:fgWindow = [IntPtr]([int64]$attached.data.hwnd)
        # The process of the window itself: the packaged Notepad may run its window in another process than the root the host started.
        $notepadPid = [int]$fgWin::PidOf($fgWindow)
        # The title carries the file name a moment after the window exists (the packaged Notepad shows a bare 'Notepad' first): wait for it, then fail with the last title read.
        $title = Wait-WindowTitle -Handle $fgWindow -Contains $fgStem -Seconds 8
        Note ('F1: window 0x{0:X} "{1}", root pid {2}' -f $fgWindow.ToInt64(), $title, $notepadPid)
        if ($title.IndexOf($fgStem, [StringComparison]::OrdinalIgnoreCase) -lt 0) { throw "F1: the attached window title '$title' does not name the file of the check ($fgStem) within 8 s, so no key is sent" }
        if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 15)) { Stop-NotApplicable 'F1: the system did not put the Notepad window in the foreground (foreground lock)' }
        Start-Sleep -Milliseconds 800
        if ((Get-FgDocument).Length -ne 0) { throw 'F1: the document of the check is not empty' }
        Save-Evidence -Stage 'f1-foreground' -Window $fgWindow -Extra @{ rootPid = $notepadPid }

        # --- F2. The keyboard opens over the window with a foreground target and does not take the foreground. ---
        Enter-Step -Id 'F2' -Title 'Keyboard: oskOpened with a field, oskPanelShown foreground, no activation'
        if (-not (Open-FgOsk -Step 'F2')) { throw 'F2: no oskOpened and oskPanelShown within 5 s of the keyboard key' }
        if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 3)) { Problem 'F2: the keyboard took the foreground from Notepad' }
        Save-Evidence -Stage 'f2-osk-open' -Window $fgWindow

        # --- F3. The marker by D-pad: letters, a Polish variant with long OK, "Usun"; the document holds exactly the marker. ---
        Enter-Step -Id 'F3' -Title 'D-pad typing into Notepad: letters, long OK variant, Usun'
        $sentBefore = Get-FgCount -Msg 'foregroundTextSent'
        $droppedBefore = Get-FgCount -Msg 'textInsertDropped'
        # z (down 2, OK), q (up 2, OK), z, q: four letters of a made-up word, as the web scenario types them.
        $markerWalk = @(@('down', 'down', 'ok'), @('up', 'up', 'ok'), @('down', 'down', 'ok'), @('up', 'up', 'ok'))
        $typedSoFar = ''
        for ($i = 0; $i -lt $markerWalk.Count; $i++) {
            Assert-FgOwnDocument
            $entry = Invoke-FgWalk -Keys $markerWalk[$i] -Step "F3-letter-$i"
            if ($null -ne $entry -and $entry.data.typed -ne $true) { Problem "F3-letter-${i}: OK on the letter typed nothing" }
            $typedSoFar += $FgMarker[$i]
            [void](Assert-FgDocument -Expected $typedSoFar -Step "F3-letter-$i")
        }
        # The focus is on q: down is a; long OK opens the variants row and types nothing; OK types the first variant.
        Assert-FgOwnDocument
        [void](Invoke-FgWalk -Keys @('down') -Step 'F3-a')
        $entry = Invoke-FgWalk -Keys @('long-ok') -Step 'F3-long'
        if ($null -ne $entry -and ($entry.data.typed -ne $false -or $entry.data.focusChanged -ne $true)) { Problem 'F3-long: long OK on the letter a typed something, or did not move the focus to the first variant' }
        Start-Sleep -Milliseconds 400
        if ((Get-FgDocument) -cne $FgMarker) { Problem 'F3-long: the document changed after the long OK, so the base letter or the variant was typed too early' }
        Assert-FgOwnDocument
        $entry = Invoke-FgWalk -Keys @('ok') -Step 'F3-variant'
        if ($null -ne $entry -and $entry.data.typed -ne $true) { Problem 'F3-variant: OK on the variant typed nothing' }
        [void](Assert-FgDocument -Expected ($FgMarker + $FgPolish) -Step 'F3-variant')
        # "Usun": the focus came back to a; down is z, seven keys to the right is "Usun" (as in the web scenario).
        Assert-FgOwnDocument
        $entry = Invoke-FgWalk -Keys (@('down') + @('right') * 7 + @('ok')) -Step 'F3-delete'
        if ($null -ne $entry -and ($entry.data.deleted -ne $true -or $entry.data.typed -ne $false)) { Problem 'F3-delete: OK on "Usun" did not delete, or typed' }
        [void](Assert-FgDocument -Expected $FgMarker -Step 'F3-delete')
        # One entry per call of the sink: five characters (four letters and the variant) and one deletion.
        $expectedCalls = 6
        Start-Sleep -Milliseconds 500
        $sentCalls = (Get-FgCount -Msg 'foregroundTextSent') - $sentBefore
        $droppedCalls = (Get-FgCount -Msg 'textInsertDropped') - $droppedBefore
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f3-sink'; foregroundTextSent = $sentCalls; textInsertDropped = $droppedCalls; expected = $expectedCalls })
        Note "F3: foregroundTextSent x$sentCalls (expected $expectedCalls), textInsertDropped x$droppedCalls (expected 0)"
        if ($sentCalls -ne $expectedCalls) { Problem "F3: foregroundTextSent x$sentCalls, expected $expectedCalls (one per call of the sink)" }
        if ($droppedCalls -ne 0) { Problem "F3: textInsertDropped x$droppedCalls over the window itself, expected 0" }
        if (-not (Get-FgOskOpen)) { Problem 'F3: the keyboard closed while the word was typed' }
        Save-Evidence -Stage 'f3-typed' -Window $fgWindow

        # --- F3v. Ticket 10.10 (E2E 2026-11-25): OK on a variant closes the row and the focus goes back to the BASE key (as Back does, EXPERIENCE -> OSK), for every letter with
        # variants, with the mouse left over `q`. WPF raises a move when the window changes its height, and the panel used to take it for a move of the mouse (the focus
        # went to `q`). Per letter: no `oskPointerApplied` after OK on the variant, and the next OK types the base letter. ---
        Enter-Step -Id 'F3v' -Title 'OK on a variant: the focus returns to the base key for a c e l n o s z, with the mouse standing over q'
        $variantCases = @(
            [pscustomobject]@{ letter = 'a'; variant = [string][char]0x0105; walk = @('down') },
            [pscustomobject]@{ letter = 'c'; variant = [string][char]0x0107; walk = @('down', 'down', 'right', 'right') },
            [pscustomobject]@{ letter = 'e'; variant = [string][char]0x0119; walk = @('right', 'right') },
            [pscustomobject]@{ letter = 'l'; variant = [string][char]0x0142; walk = @('down') + @('right') * 8 },
            [pscustomobject]@{ letter = 'n'; variant = [string][char]0x0144; walk = @('down', 'down') + @('right') * 5 },
            [pscustomobject]@{ letter = 'o'; variant = [string][char]0x00F3; walk = @('right') * 8 },
            [pscustomobject]@{ letter = 's'; variant = [string][char]0x015B; walk = @('down', 'right') },
            [pscustomobject]@{ letter = 'z'; variant = [string][char]0x017A; walk = @('down', 'down') }
        )
        $variantBase = $FgMarker
        $script:FgDocBase = $FgMarker
        $sentBefore = Get-FgCount -Msg 'foregroundTextSent'
        $droppedBefore = Get-FgCount -Msg 'textInsertDropped'
        # The mouse over `q` of the keyboard (the layout is fixed in stage units, as in F4); the rectangle is measured with the row closed.
        $rect = Get-FgOskRect
        $width = $rect.Right - $rect.Left
        $height = $rect.Bottom - $rect.Top
        Move-FgCursorTo -X ($rect.Left + [int]($width * (0.5 - 630 / 1696))) -Y ($rect.Top + [int]($height * (64 / 332)))
        foreach ($case in $variantCases) {
            $step = "F3v-$($case.letter)"
            if (Get-FgOskOpen) { if (-not (Close-FgOsk -Step "$step-close")) { throw "${step}: the keyboard did not close" }; Start-Sleep -Milliseconds 500 }
            if (-not (Open-FgOsk -Step $step)) { throw "${step}: no oskOpened and oskPanelShown within 5 s of the keyboard key" }
            Assert-FgOwnDocument
            [void](Invoke-FgWalk -Keys ($case.walk + @('long-ok')) -Step "$step-long")
            Start-Sleep -Milliseconds 300
            $pointerBefore = Get-FgCount -Msg 'oskPointerApplied'
            $entry = Invoke-FgWalk -Keys @('ok') -Step "$step-variant"
            if ($null -ne $entry -and $entry.data.typed -ne $true) { Problem "${step}: OK on the variant typed nothing" }
            $variantBase += $case.variant
            [void](Assert-FgDocument -Expected $variantBase -Step "$step-variant")
            Start-Sleep -Milliseconds 700
            $moved = (Get-FgCount -Msg 'oskPointerApplied') - $pointerBefore
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = "$step-pointer"; oskPointerApplied = $moved })
            Note "${step}: oskPointerApplied x$moved after OK on the variant (expected 0)"
            if ($moved -ne 0) { Problem "${step}: oskPointerApplied x$moved after OK on the variant, the mouse moved the focus away from the base key" }
            # The focus is on the base key when OK types the base letter.
            Assert-FgOwnDocument
            $entry = Invoke-FgWalk -Keys @('ok') -Step "$step-base"
            if ($null -ne $entry -and $entry.data.typed -ne $true) { Problem "${step}: OK on the base key typed nothing" }
            $variantBase += $case.letter
            [void](Assert-FgDocument -Expected $variantBase -Step "$step-base")
        }
        $script:FgDocBase = $variantBase
        Start-Sleep -Milliseconds 500
        $sentCalls = (Get-FgCount -Msg 'foregroundTextSent') - $sentBefore
        $droppedCalls = (Get-FgCount -Msg 'textInsertDropped') - $droppedBefore
        $expectedCalls = 2 * $variantCases.Count
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f3v-sink'; foregroundTextSent = $sentCalls; textInsertDropped = $droppedCalls; expected = $expectedCalls })
        Note "F3v: foregroundTextSent x$sentCalls (expected $expectedCalls), textInsertDropped x$droppedCalls (expected 0)"
        if ($sentCalls -ne $expectedCalls) { Problem "F3v: foregroundTextSent x$sentCalls, expected $expectedCalls (a variant and a base letter per case)" }
        if ($droppedCalls -ne 0) { Problem "F3v: textInsertDropped x$droppedCalls over the window itself, expected 0" }
        if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 3)) { Problem 'F3v: Notepad lost the foreground while the variants were typed' }

        # --- F3p. Ticket 10.10 (DW-248): a Polish phrase by D-pad on a fresh keyboard, small letters only (the panel has no Shift). ---
        Enter-Step -Id 'F3p' -Title 'D-pad typing of a phrase with Polish letters (fixture walk fg-phrase-walk): the document holds it, one sink call per character'
        if (-not (Close-FgOsk -Step 'F3p-close')) { throw 'F3p: the keyboard did not close' }
        Start-Sleep -Milliseconds 400
        if ((Get-FgDocument) -cne $script:FgDocBase) { Problem 'F3p: the document changed while the keyboard closed' }
        if (-not (Open-FgOsk -Step 'F3p')) { throw 'F3p: no oskOpened and oskPanelShown within 5 s of the keyboard key' }
        $phrase = Get-FgFixtureWalk -Name 'fg-phrase-walk'
        $sentBefore = Get-FgCount -Msg 'foregroundTextSent'
        $droppedBefore = Get-FgCount -Msg 'textInsertDropped'
        Assert-FgOwnDocument
        [void](Invoke-FgWalk -Keys $phrase.walk -Step 'F3p-phrase')
        $script:FgDocAfterF3p = $script:FgDocBase + $phrase.expect
        [void](Assert-FgDocument -Expected $script:FgDocAfterF3p -Step 'F3p')
        Start-Sleep -Milliseconds 500
        $sentCalls = (Get-FgCount -Msg 'foregroundTextSent') - $sentBefore
        $droppedCalls = (Get-FgCount -Msg 'textInsertDropped') - $droppedBefore
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f3p-sink'; foregroundTextSent = $sentCalls; textInsertDropped = $droppedCalls; expected = $phrase.expect.Length })
        Note "F3p: foregroundTextSent x$sentCalls (expected $($phrase.expect.Length)), textInsertDropped x$droppedCalls (expected 0)"
        if ($sentCalls -ne $phrase.expect.Length) { Problem "F3p: foregroundTextSent x$sentCalls, expected $($phrase.expect.Length) (one per character)" }
        if ($droppedCalls -ne 0) { Problem "F3p: textInsertDropped x$droppedCalls over the window itself, expected 0" }
        if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 3)) { Problem 'F3p: Notepad lost the foreground while the phrase was typed' }
        if (-not (Get-FgOskOpen)) { Problem 'F3p: the keyboard closed while the phrase was typed' }
        Save-Evidence -Stage 'f3p-typed' -Window $fgWindow

        # --- F4. A foreign window on top, a click on a key of the panel: nothing is typed anywhere, the keyboard closes with targetLost (ticket 11.7). ---
        Enter-Step -Id 'F4' -Title 'A foreign window on top, a mouse click on a key: oskTextDropped targetNotForeground, oskClosed targetLost, zero characters'
        $script:FgMeasuredDrops = 0
        [System.IO.File]::WriteAllText($foreignScript, $FgForeignScript, (New-Object System.Text.UTF8Encoding $true))
        $shellExe = (Get-Process -Id $PID).Path
        # The console of the helper process is hidden; its window is found by its own title among the windows of that process (MainWindowHandle may be the console).
        $foreign = Start-Process -FilePath $shellExe -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', $foreignScript, '-Out', $foreignOut, '-Title', $foreignTitle) -PassThru
        $foreignHandle = [IntPtr]::Zero
        $foundForeign = Wait-For -Seconds 20 -Condition {
            foreach ($candidate in @($fgWin::TopLevelOf([uint32]$foreign.Id))) {
                if ((Get-WindowTitleText -Handle ([IntPtr]$candidate)) -ceq $foreignTitle) { $script:fgForeignHandle = [IntPtr]$candidate; return $true }
            }
            return $false
        }
        if ($foundForeign) { $foreignHandle = $script:fgForeignHandle }
        if ($foreignHandle -eq [IntPtr]::Zero) { throw 'F4: the foreign window did not appear within 20 s' }
        Set-Front -Handle $foreignHandle
        if (-not (Wait-FgForeground -Handle $foreignHandle -Seconds 6)) {
            $reason = 'F4: the system refused to put the foreign window on top (foreground lock), so a click over a foreign window was not measured'
            Note $reason
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f4-not-applicable'; reason = $reason })
            $stepsNotApplicable.Add($reason)
            [void]$stepsPartNotApplicable.Add($script:currentStep)
            [void]$stepsPartNotApplicable.Add($script:currentStep + ':foreground-refused')
        }
        else {
            Start-Sleep -Milliseconds 500
            $droppedBefore = Get-FgDropCount -Reason 'targetNotForeground'
            $lostBefore = @(Get-FgTargetLostClosed).Count
            $sentBefore = Get-FgCount -Msg 'foregroundTextSent'
            # The cursor goes into the window of the keyboard first, then over `q` (row 1, 630 stage units left of the center; the layout is fixed in stage units).
            $rect = Get-FgOskRect
            $width = $rect.Right - $rect.Left
            $height = $rect.Bottom - $rect.Top
            $qAt = @{ x = $rect.Left + [int]($width * (0.5 - 630 / 1696)); y = $rect.Top + [int]($height * (64 / 332)) }
            Move-FgCursorTo -X ($rect.Left + [int]($width * 0.5)) -Y ($rect.Top + [int]($height * 0.5))
            Start-Sleep -Milliseconds 250
            $pointerBefore = Get-FgCount -Msg 'oskPointerApplied'
            Move-FgCursorTo -X $qAt.x -Y $qAt.y
            [void](Wait-For -Seconds 3 -Condition { (Get-FgCount -Msg 'oskPointerApplied') -gt $pointerBefore })
            Start-Sleep -Milliseconds 250
            $native::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
            Start-Sleep -Milliseconds 150
            $native::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
            $dropped = Wait-For -Seconds 4 -Condition { (Get-FgDropCount -Reason 'targetNotForeground') -gt $droppedBefore }
            $closedLost = Wait-For -Seconds 4 -Condition { @(Get-FgTargetLostClosed).Count -gt $lostBefore }
            Start-Sleep -Milliseconds 800
            $foreignLength = Get-FgForeignLength -Path $foreignOut
            $dropCount = (Get-FgDropCount -Reason 'targetNotForeground') - $droppedBefore
            $script:FgMeasuredDrops += $dropCount
            $lostEntries = @(Get-FgTargetLostClosed | Select-Object -Skip $lostBefore)
            $lostWithAction = Get-FgActionCount -Entries $lostEntries
            $sentCount = (Get-FgCount -Msg 'foregroundTextSent') - $sentBefore
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f4-foreign'; foreignTextLength = $foreignLength; oskTextDroppedTargetNotForeground = $dropCount; oskClosedTargetLost = $lostEntries.Count; oskClosedTargetLostWithAction = $lostWithAction; foregroundTextSent = $sentCount; documentUnchanged = ((Get-FgDocument) -ceq $script:FgDocAfterF3p); oskOpen = (Get-FgOskOpen) })
            Note "F4: foreign text length $foreignLength, oskTextDropped targetNotForeground x$dropCount, oskClosed targetLost x$($lostEntries.Count) (with action: $lostWithAction), foregroundTextSent x$sentCount"
            if (-not $dropped) { Problem 'F4: no oskTextDropped targetNotForeground within 4 s of the click on a key over the foreign window' }
            if ($dropCount -ne 1) { Problem "F4: oskTextDropped targetNotForeground x$dropCount for one click, expected 1" }
            if (-not $closedLost) { Problem 'F4: no oskClosed reason=targetLost within 4 s of the first refused character' }
            if ($lostEntries.Count -ne 1) { Problem "F4: oskClosed reason=targetLost x$($lostEntries.Count), expected exactly 1" }
            if ($lostWithAction -ne 0) { Problem "F4: oskClosed reason=targetLost carries an action field (x$lostWithAction), expected none" }
            if ($foreignLength -ne 0) { Problem "F4: the foreign window holds $foreignLength characters (or its length was not read: -1), expected 0" }
            if ($sentCount -ne 0) { Problem "F4: foregroundTextSent x$sentCount while the foreign window was on top, expected 0" }
            if ((Get-FgDocument) -cne $script:FgDocAfterF3p) { Problem 'F4: the document of Notepad changed while the foreign window was on top' }
            if (Get-FgOskOpen) { Problem 'F4: the keyboard is still open after the first refused character, expected it closed with targetLost' }
            Save-Evidence -Stage 'f4-foreign' -Window $foreignHandle -Extra @{ foreignTextLength = $foreignLength; oskTextDropped = $dropCount; oskClosedTargetLost = $lostEntries.Count }
        }
        if ($null -ne $foreign -and -not $foreign.HasExited) { Stop-Process -Id $foreign.Id -Force -ErrorAction SilentlyContinue }
        $foreign = $null
        Set-Front -Handle $fgWindow
        if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 8)) { Stop-NotApplicable 'F4: Notepad did not come back to the foreground after the foreign window closed (foreground lock)' }

        # --- F5. Another window of the same app on top (Save As), the same handle of the target: nothing typed, the keyboard closes with targetLost (ticket 11.7). ---
        Enter-Step -Id 'F5' -Title 'Another window of Notepad on top (Save As): oskTextDropped targetNotForeground, oskClosed targetLost, nothing typed'
        if (Get-FgOskOpen) { [void](Close-FgOsk -Step 'F5-close') ; Start-Sleep -Milliseconds 500 }
        $documentBefore = Get-FgDocument
        $before = @($fgWin::TopLevelOf([uint32]$notepadPid))
        Assert-FgOwnDocument
        Send-FgChord -Modifiers @([byte]0x11, [byte]0x10) -Vk ([byte]0x53)
        $dialog = [IntPtr]::Zero
        # The popup hosts of the packaged Notepad (Microsoft.UI.Content.PopupWindowSiteBridge) are no second window: one of them can be the foreground window for a
        # moment before the "Save as" dialog opens, and taking it for the dialog left the real dialog open for F6 (11.7, E2E attempt 1).
        $found = Wait-For -Seconds 8 -Condition {
            $fg = (Get-Foreground)
            if ($fg.hwnd -ne $fgWindow.ToInt64() -and $fg.pid -eq $notepadPid -and -not (Test-PopupHostClass -ClassName $fgWin::ClassOf([IntPtr]$fg.hwnd))) { $script:fgDialogHandle = [IntPtr]$fg.hwnd; return $true }
            foreach ($candidate in @($fgWin::TopLevelOf([uint32]$notepadPid))) { if ($before -notcontains $candidate -and $candidate -ne $fgWindow.ToInt64() -and -not (Test-PopupHostClass -ClassName $fgWin::ClassOf([IntPtr]$candidate))) { $script:fgDialogHandle = [IntPtr]$candidate; return $true } }
            return $false
        }
        if (-not $found) {
            $reason = 'F5: Ctrl+Shift+S opened no second window of Notepad within 8 s, so a window of the same app on top was not measured'
            Note $reason
            Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f5-not-applicable'; reason = $reason })
            $stepsNotApplicable.Add($reason)
            [void]$stepsPartNotApplicable.Add($script:currentStep)
        }
        else {
            $dialog = $script:fgDialogHandle
            Start-Sleep -Milliseconds 800
            if ((Get-Foreground).hwnd -ne $dialog.ToInt64()) {
                [void]$native::SetForegroundWindow($dialog)
                Start-Sleep -Milliseconds 500
            }
            if ((Get-Foreground).hwnd -ne $dialog.ToInt64()) {
                $reason = 'F5: the second window of Notepad did not become the foreground window (foreground lock), so it was not measured'
                Note $reason
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f5-not-applicable'; reason = $reason })
                $stepsNotApplicable.Add($reason)
                [void]$stepsPartNotApplicable.Add($script:currentStep)
                [void]$stepsPartNotApplicable.Add($script:currentStep + ':foreground-refused')
            }
            elseif (-not (Open-FgOsk -Step 'F5')) {
                # The cause (ticket 10.10, E2E 2026-11-25 on UM760): the second window of the app is not the window the host attached, so the foreground gate holds it
                # as foreign (`foregroundChanged owner=foreign`, `foregroundGate managed=false`) and the Keyboard key passes through to the dialog; AD-8, by design.
                $gateEntry = @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'foregroundGate' | Select-Object -Last 1)
                $gateManaged = if ($gateEntry.Count -gt 0) { [string]$gateEntry[0].data.managed } else { 'unknown' }
                $reason = if ($gateManaged -ieq 'false') {
                    'F5: the keyboard did not open over the second window of Notepad (no oskOpened within 5 s): the foreground gate holds that window as managed=false (a window of the app other than the attached one is foreign, so the Keyboard key passes through to it, AD-8), so it was not measured'
                } else {
                    "F5: the keyboard did not open over the second window of Notepad (no oskOpened within 5 s) and the foreground gate does not say managed=false (last foregroundGate: managed=$gateManaged), so the cause is not established and it was not measured"
                }
                Note $reason
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f5-not-applicable'; reason = $reason })
                $stepsNotApplicable.Add($reason)
                [void]$stepsPartNotApplicable.Add($script:currentStep)
            }
            else {
                $dialogEditsBefore = $fgWin::ReadAllEdits($dialog)
                $droppedBefore = Get-FgDropCount -Reason 'targetNotForeground'
                $lostBefore = @(Get-FgTargetLostClosed).Count
                $sentBefore = Get-FgCount -Msg 'foregroundTextSent'
                # OK on `q`, where the focus of a fresh show stands, from the D-pad.
                [void](Press-FgKey -Key 'ok' -Step 'F5-ok')
                $dropped = Wait-For -Seconds 4 -Condition { (Get-FgDropCount -Reason 'targetNotForeground') -gt $droppedBefore }
                $closedLost = Wait-For -Seconds 4 -Condition { @(Get-FgTargetLostClosed).Count -gt $lostBefore }
                Start-Sleep -Milliseconds 800
                $dialogEditsAfter = $fgWin::ReadAllEdits($dialog)
                $dropCount = (Get-FgDropCount -Reason 'targetNotForeground') - $droppedBefore
                $script:FgMeasuredDrops += $dropCount
                $lostEntries = @(Get-FgTargetLostClosed | Select-Object -Skip $lostBefore)
                $lostWithAction = Get-FgActionCount -Entries $lostEntries
                $sentCount = (Get-FgCount -Msg 'foregroundTextSent') - $sentBefore
                $dialogUnchanged = ($dialogEditsAfter -ceq $dialogEditsBefore)
                $documentUnchanged = ((Get-FgDocument) -ceq $documentBefore)
                Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f5-dialog'; oskTextDroppedTargetNotForeground = $dropCount; oskClosedTargetLost = $lostEntries.Count; oskClosedTargetLostWithAction = $lostWithAction; foregroundTextSent = $sentCount; dialogFieldsUnchanged = $dialogUnchanged; documentUnchanged = $documentUnchanged; oskOpen = (Get-FgOskOpen); dialogClass = $fgWin::ClassOf($dialog) })
                Note "F5: oskTextDropped targetNotForeground x$dropCount, oskClosed targetLost x$($lostEntries.Count) (with action: $lostWithAction), foregroundTextSent x$sentCount, dialog fields unchanged $dialogUnchanged, document unchanged $documentUnchanged"
                if (-not $dropped) { Problem 'F5: no oskTextDropped targetNotForeground within 4 s of OK over the second window of Notepad' }
                if ($dropCount -ne 1) { Problem "F5: oskTextDropped targetNotForeground x$dropCount for one OK, expected 1" }
                if (-not $closedLost) { Problem 'F5: no oskClosed reason=targetLost within 4 s of the first refused character' }
                if ($lostEntries.Count -ne 1) { Problem "F5: oskClosed reason=targetLost x$($lostEntries.Count), expected exactly 1" }
                if ($lostWithAction -ne 0) { Problem "F5: oskClosed reason=targetLost carries an action field (x$lostWithAction), expected none" }
                if ($sentCount -ne 0) { Problem "F5: foregroundTextSent x$sentCount while the second window was on top, expected 0" }
                if (-not $dialogUnchanged) { Problem 'F5: the text fields of the second window changed' }
                if (-not $documentUnchanged) { Problem 'F5: the document of Notepad changed' }
                if (Get-FgOskOpen) { Problem 'F5: the keyboard is still open after the refused character, expected it closed with targetLost' }
                Save-Evidence -Stage 'f5-dialog' -Window $dialog -Extra @{ oskTextDropped = $dropCount; oskClosedTargetLost = $lostEntries.Count }
                # Closed by the port already; the key of the keyboard closes it only when it is still open (that run has a problem already).
                if (Get-FgOskOpen) { [void](Close-FgOsk -Step 'F5-close') }
                Start-Sleep -Milliseconds 400
            }
            if ($native::IsWindow($dialog)) {
                [void]$fgWin::PostMessageW($dialog, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)
                [void](Wait-For -Seconds 5 -Condition { -not $native::IsWindow($dialog) })
            }
            # No window of Notepad but the document may stay: a dialog left open takes the Ctrl+S of F6 (the file is then not saved).
            $extraLeft = Wait-For -Seconds 5 -Condition { @(Get-FgExtraWindows).Count -eq 0 }
            if (-not $extraLeft) {
                foreach ($extra in @(Get-FgExtraWindows)) { [void]$fgWin::PostMessageW([IntPtr]$extra, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) }
                if (-not (Wait-For -Seconds 5 -Condition { @(Get-FgExtraWindows).Count -eq 0 })) { Problem 'F5: a window of Notepad other than the document is still open after the second window was closed, so Ctrl+S of F6 would reach it' }
            }
            Set-Front -Handle $fgWindow
            if (-not (Wait-FgForeground -Handle $fgWindow -Seconds 8)) { Stop-NotApplicable 'F5: Notepad did not come back to the foreground after the second window closed (foreground lock)' }
        }

        # --- F6. Save with Ctrl+S in the app mode, then Zamknij closes Notepad through the product (no taskkill). ---
        Enter-Step -Id 'F6' -Title 'Ctrl+S saves the check''s file, Zamknij closes Notepad'
        if (Get-FgOskOpen) { [void](Close-FgOsk -Step 'F6-close'); Start-Sleep -Milliseconds 400 }
        Assert-FgOwnDocument
        Send-FgChord -Modifiers @([byte]0x11) -Vk ([byte]0x53)
        # Notepad may still hold the file while it writes: a read that fails is not yet saved, not an abort.
        $saved = Wait-For -Seconds 6 -Condition { try { (Test-Path -LiteralPath $tempFile) -and ([System.IO.File]::ReadAllText($tempFile).Contains($FgMarker)) } catch { $false } }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f6-saved'; fileHoldsDocument = $saved })
        Note "F6: the file holds the document: $saved"
        if (-not $saved) { Problem 'F6: Ctrl+S did not save the document to the file of the check' }
        $mark = (@(Get-RunEntries -ProcessId $fgApp.Id)).Count
        Note 'injected Home'
        Send-Key -Vk $fgVks['home']
        $backgrounded = Wait-For -Seconds 10 -Condition { @(Get-RunEntriesSince -ProcessId $fgApp.Id -Mark $mark -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $FgAppId -and $_.data.to -eq 'background' }).Count -ge 1 }
        if (-not $backgrounded) { Problem 'F6: the tile did not reach background on Home' }
        Send-ShellTileKey -App $fgApp -Vk $fgVks['ok'] -Name ('long OK ({0} ms, AppMenu)' -f ($LongPressMs + 300)) -HoldMs ($LongPressMs + 300)
        Start-Sleep -Milliseconds 1200
        $mark = (@(Get-RunEntries -ProcessId $fgApp.Id)).Count
        Send-AppMenuKey -Vk $fgVks['down'] -Name 'Down'
        Send-AppMenuKey -Vk $fgVks['ok'] -Name 'OK (Zamknij)'
        $stopped = Wait-For -Seconds 30 -Condition { @(Get-RunEntriesSince -ProcessId $fgApp.Id -Mark $mark -Msg 'appStateChanged' | Where-Object { $_.data.appId -eq $FgAppId -and $_.data.to -eq 'notRunning' }).Count -ge 1 }
        if (-not $stopped) { Problem 'F6: the tile did not reach notRunning after Zamknij' }
        $windowGone = Wait-For -Seconds 10 -Condition { -not $native::IsWindow($fgWindow) }
        $notepadGone = Wait-For -Seconds 10 -Condition { (Get-NotepadProcessCount) -eq 0 }
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'f6-closed'; stopped = $stopped; windowGone = $windowGone; notepadGone = $notepadGone })
        Note "F6: notRunning $stopped, window gone $windowGone, Notepad gone $notepadGone"
        if (-not $windowGone) { Problem 'F6: the Notepad window still exists after Zamknij' }
        if (-not $notepadGone) { Problem 'F6: a Notepad process is left after Zamknij' }

        # --- The whole run: no leaks, no activation, no timeout of the queue, no target change on a live window. ---
        Enter-Step -Id 'end' -Title 'the log and the evidence hold no text; no activation, no queue timeout, no targetChanged, oskTextDropped only as measured in F4 and F5'
        $logText = (@(Get-RunEntries -ProcessId $fgApp.Id -Raw) -join "`n")
        $evidenceText = ''
        foreach ($file in @(Get-ChildItem -LiteralPath $evidenceDir -File -Filter '*.jsonl' -ErrorAction SilentlyContinue)) { $evidenceText += [System.IO.File]::ReadAllText($file.FullName) }
        if ($logText.Contains($FgMarker)) { Problem 'the typed marker is in the app log' }
        if ($logText.Contains($FgPolish) -or $logText -match '\\u0105' -or $logText -match '\\u0104') { Problem 'the Polish letter of the word is in the app log' }
        if ($evidenceText.Contains($FgMarker)) { Problem 'the typed marker is in the evidence' }
        foreach ($leak in $FgPhraseLeaks) {
            if ($logText.Contains($leak)) { Problem 'a piece of the typed phrase is in the app log' }
            if ($evidenceText.Contains($leak)) { Problem 'a piece of the typed phrase is in the evidence' }
        }
        foreach ($escape in $FgPhraseEscapes) {
            if ($logText -match $escape) { Problem 'an escaped Polish letter of the typed phrase is in the app log' }
            if ($evidenceText -match $escape) { Problem 'an escaped Polish letter of the typed phrase is in the evidence' }
        }
        if ($evidenceText.Contains($FgPolish) -or $evidenceText -match '\\u0105' -or $evidenceText -match '\\u0104') { Problem 'the Polish letter of the word is in the evidence' }
        $activated = Get-FgCount -Msg 'oskWindowActivated'
        $queueTimeouts = Get-FgCount -Msg 'inputInjectionShutdownTimedOut'
        $textDropped = @(Get-RunEntries -ProcessId $fgApp.Id -Msg 'oskTextDropped')
        $changed = @($textDropped | Where-Object { $_.data.reason -ceq 'targetChanged' }).Count
        $notForeground = @($textDropped | Where-Object { $_.data.reason -ceq 'targetNotForeground' }).Count
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'end-counts'; oskWindowActivated = $activated; inputInjectionShutdownTimedOut = $queueTimeouts; oskTextDropped = $textDropped.Count; targetNotForeground = $notForeground; measuredInF4F5 = $script:FgMeasuredDrops; targetChanged = $changed })
        Note "end: oskWindowActivated x$activated, inputInjectionShutdownTimedOut x$queueTimeouts, oskTextDropped x$($textDropped.Count) (targetNotForeground x$notForeground, measured in F4 and F5: $script:FgMeasuredDrops; targetChanged x$changed)"
        if ($activated -ne 0) { Problem "oskWindowActivated x$activated over the run, expected 0" }
        if ($queueTimeouts -ne 0) { Problem "inputInjectionShutdownTimedOut x$queueTimeouts over the run, expected 0" }
        if ($textDropped.Count -ne $notForeground) { Problem "oskTextDropped x$($textDropped.Count) over the run, of which only targetNotForeground (x$notForeground) is expected (targetChanged x${changed}: a live window keeps its owner, that branch is covered by unit tests)" }
        if ($notForeground -ne $script:FgMeasuredDrops) { Problem "oskTextDropped targetNotForeground x$notForeground over the run, expected x$($script:FgMeasuredDrops) (the refusals measured in F4 and F5; F3, F3v and F3p type over the window itself)" }
        foreach ($entry in @(Get-RunEntries -ProcessId $fgApp.Id | Where-Object { $_.level -in @('warn', 'error') -and $_.msg -ne 'appIconMissing' -and -not ($_.msg -ceq 'textInsertDropped' -and $_.data.reason -ceq 'foregroundMismatch') -and -not ($_.msg -ceq 'oskTextDropped' -and $_.data.reason -ceq 'targetNotForeground') })) {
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
                if ($null -ne $foreign -and -not $foreign.HasExited) { Stop-Process -Id $foreign.Id -Force -ErrorAction SilentlyContinue }
            },
            {
                if ($null -ne $script:fgApp -and -not $script:fgApp.HasExited) {
                    [void]$script:fgApp.CloseMainWindow()
                    if (-not $script:fgApp.WaitForExit(8000)) { Stop-Process -Id $script:fgApp.Id -Force -ErrorAction SilentlyContinue }
                }
            },
            {
                # Notepad is the product's to close; a window the run left behind is closed by its own window message, never by taskkill.
                foreach ($left in @(Get-Process -Name 'Notepad' -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 -and $_.MainWindowTitle.IndexOf($script:fgStem, [StringComparison]::OrdinalIgnoreCase) -ge 0 })) {
                    [void]$left.CloseMainWindow()
                }
            },
            {
                if (Test-Path -LiteralPath $backupPath) { Move-Item -LiteralPath $backupPath -Destination $appsPath -Force }
                elseif (-not $hadApps -and (Test-Path -LiteralPath $appsPath)) { Remove-Item -LiteralPath $appsPath -Force -ErrorAction SilentlyContinue }
            },
            {
                Remove-Item -LiteralPath $tempFile -Force -ErrorAction SilentlyContinue
            },
            {
                Remove-Item -LiteralPath $foreignDir -Recurse -Force -ErrorAction SilentlyContinue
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
        Write-Host 'Steps not applicable (a system reason, recorded in the evidence):'
        $stepsNotApplicable | ForEach-Object { Write-Host ('  - ' + $_) }
    }

    if ($abortedNotApplicable) {
        # The run ended before F6: the later steps were not measured, so it is neither a pass nor a failure.
        Write-Host ('VERDICT not applicable: ' + $abortedNotApplicable)
        return 2
    }

    if ($stepsNotApplicable.Count -gt 0) {
        Write-Host 'VERDICT PASS: the keyboard typed a marker, a Polish variant and a deletion into the own document of Notepad through one SendInput queue, and Zamknij closed Notepad; the steps listed above as not applicable were not measured.' -ForegroundColor Green
    }
    else {
        Write-Host 'VERDICT PASS: the keyboard typed a marker, a Polish variant and a deletion into the own document of Notepad through one SendInput queue, a click over a foreign window and OK over another window of Notepad typed nothing and closed the keyboard with targetLost, and Zamknij closed Notepad.' -ForegroundColor Green
    }

    return 0
}
