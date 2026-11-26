<#
.SYNOPSIS
    Diagnostic tool (ticket 8.19, DW-267): injects input "from a hand" while a check runs, from a second process, so that a check can be seen
    to name input it did not send. Run beside tools/check-osk-netflix.ps1 or tools/check-netflix-dpad.ps1, never instead of them.
    Mode `lost-keyup` (ticket 11.15, DW-6) is the exception: it needs no check, only the MediaStation app on its Home screen with the window on top.

.DESCRIPTION
    Waits until the newest evidence folder of a check (named by -EvidencePrefix, created after this tool started) has a `measurements.jsonl`
    record with the given -Stage, waits -DelayMs more, then injects one kind of input, as a device in the user's hand would, and writes what it
    did and when (UTC) to -Out. It calls into no window and types nothing, but its input goes where any device's input goes: the
    keys to the foreground window (the check's browser) and the cursor within the clip the product holds.

      -Mode cursor-drift   `mouse_event` +2 px to the right every 10 ms for 1 s (pointer acceleration may make it more): a slow drift such as a
                           gyroscope remote or a mouse at rest. The cursor is left where the drift took it (a check moves it again).
                           Step 4 of tools/check-osk-netflix.ps1 must then report "another input source moved the cursor", not "the injected
                           coordinates and GetCursorPos disagree" nor "DPI spaces ... differ?" (stage `cursor-dpi-awareness`, just before the
                           first cursor measurement).
      -Mode volume-keys    VK_VOLUME_UP then VK_VOLUME_DOWN, each down and up: a key of a remote outside the key map of input.json. The system
                           volume ends where it was unless it was at an end of its range (100 % or muted): the tool does not read the level,
                           so read it before and after a run. It changes the volume nowhere else. Step 11 of tools/check-netflix-dpad.ps1 must then name `AudioVolumeUp` and
                           `AudioVolumeDown`, `in step 9` and `device` (stage `raw-keys-browse`, with -DelayMs 1500 so the keys land in step 9).

      -Mode lost-keyup     A key-down of -VirtualKey (default 0x28, Down), then -SilentMs of nothing (default 4500: no autorepeat and no key-up, as a held
                           key whose key-up the system lost, for example at a session lock), a second key-down, 100 ms, and the key-up. The key-up is
                           sent in a `finally`, so the key never stays down. With the hook watchdog (InputHub, `HookSilenceMs` 3000) the app logs one
                           `inputHookReregistered {reason: silentHold}` 3.0-4.0 s after the first key-down, gives no `repeat` after it, and the second
                           key-down gives a `press` (a hook without the watchdog swallows it as autorepeat). Needs no -EvidencePrefix and no -Stage:
                           without -Stage it injects after -DelayMs. Run `tools/hook-probe` beside it to see the three events the system got.

    Start it in its own process before the check (the check clears and creates its evidence folder later) and give it a -TimeoutSeconds
    that covers the check's start. Exit code 0 when it injected, 1 when the stage never appeared.

.PARAMETER EvidencePrefix
    Folder name prefix under %LOCALAPPDATA%\MediaStation\logs, e.g. `osk-netflix-evidence-` or `netflix-dpad-evidence-`. Required with -Stage.

.PARAMETER Stage
    The `stage` of the `measurements.jsonl` record to wait for. Required for `cursor-drift` and `volume-keys`; optional for `lost-keyup`, where an empty
    value means "inject after -DelayMs, with no check running".

.PARAMETER Mode
    `cursor-drift`, `volume-keys` or `lost-keyup`.

.PARAMETER VirtualKey
    `lost-keyup` only: the virtual-key code of the key that is held and let go (default 0x28, Down).

.PARAMETER SilentMs
    `lost-keyup` only: how long the key stays down with no event between the two key-downs (default 4500, longer than the 3000 ms silence limit of the watchdog).

.PARAMETER Out
    Where the JSON of what was done is written. Default: a file in the temp directory named by the mode and the start time.

.PARAMETER DelayMs
    Wait after the stage appeared, before injecting.

.PARAMETER TimeoutSeconds
    How long to wait for the stage.

.EXAMPLE
    Start-Process powershell -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-File','tools/inject-foreign-input.ps1','-EvidencePrefix','osk-netflix-evidence-','-Stage','cursor-dpi-awareness','-Mode','cursor-drift'
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-osk-netflix.ps1

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/inject-foreign-input.ps1 -EvidencePrefix netflix-dpad-evidence- -Stage raw-keys-browse -Mode volume-keys -DelayMs 1500
#>
param(
    [string]$EvidencePrefix = '',
    [string]$Stage = '',
    [Parameter(Mandatory)][ValidateSet('cursor-drift', 'volume-keys', 'lost-keyup')][string]$Mode,
    [string]$Out = '',
    [int]$DelayMs = 0,
    [int]$TimeoutSeconds = 900,
    [int]$VirtualKey = 0x28,
    [int]$SilentMs = 4500
)

$ErrorActionPreference = 'Stop'
if ($Mode -ne 'lost-keyup' -and ($Stage.Length -eq 0 -or $EvidencePrefix.Length -eq 0)) { throw "Mode $Mode needs -EvidencePrefix and -Stage." }
if ($Stage.Length -gt 0 -and $EvidencePrefix.Length -eq 0) { throw '-Stage needs -EvidencePrefix.' }
if ($VirtualKey -lt 1 -or $VirtualKey -gt 254) { throw "-VirtualKey $VirtualKey is not a virtual-key code (1-254)." }
if ($SilentMs -lt 0) { throw '-SilentMs must not be negative.' }
if ($Out.Length -eq 0) { $Out = Join-Path ([System.IO.Path]::GetTempPath()) ('inject-foreign-input-' + $Mode + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.json') }

Add-Type -Namespace ForeignInput -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, System.UIntPtr extra);
'@

$logs = Join-Path $env:LOCALAPPDATA 'MediaStation\logs'
$since = Get-Date
$deadline = $since.AddSeconds($TimeoutSeconds)
$needle = '"stage":"' + $Stage + '"'
# No stage: nothing to wait for, the injection follows -DelayMs.
$seen = ($Stage.Length -eq 0)
$evidence = $null
while ((Get-Date) -lt $deadline -and -not $seen) {
    $evidence = Get-ChildItem -LiteralPath $logs -Directory -Filter "$EvidencePrefix*" -ErrorAction SilentlyContinue |
        Where-Object { $_.CreationTime -ge $since } | Sort-Object CreationTime | Select-Object -Last 1
    if ($null -ne $evidence) {
        $measurements = Join-Path $evidence.FullName 'measurements.jsonl'
        if (Test-Path -LiteralPath $measurements) {
            # The check holds the file open for appends: a read that loses the race is read again.
            try { $seen = [bool](Select-String -LiteralPath $measurements -SimpleMatch $needle -Quiet) } catch { $seen = $false }
        }
    }
    if (-not $seen) { Start-Sleep -Milliseconds 15 }
}
if (-not $seen) {
    Set-Content -LiteralPath $Out -Value (@{ mode = $Mode; stage = $Stage; error = 'stage not seen' } | ConvertTo-Json -Compress)
    Write-Host "stage $Stage not seen within ${TimeoutSeconds}s"
    exit 1
}

if ($DelayMs -gt 0) { Start-Sleep -Milliseconds $DelayMs }
$start = [DateTimeOffset]::UtcNow.ToString('o')
$events = $null
if ($Mode -eq 'cursor-drift') {
    for ($i = 0; $i -lt 100; $i++) { [ForeignInput.Native]::mouse_event(1, 2, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 10 }
}
elseif ($Mode -eq 'lost-keyup') {
    # KEYEVENTF_EXTENDEDKEY 1 (the arrows are extended keys), KEYUP 2. The key-up is sent in the `finally`, so an error or a stop never leaves the key down.
    $events = [ordered]@{ firstDown = $null; secondDown = $null; up = $null }
    $isDown = $false
    try {
        [ForeignInput.Native]::keybd_event([byte]$VirtualKey, 0, 1, [UIntPtr]::Zero)
        $isDown = $true
        $events.firstDown = [DateTimeOffset]::UtcNow.ToString('o')
        Start-Sleep -Milliseconds $SilentMs
        [ForeignInput.Native]::keybd_event([byte]$VirtualKey, 0, 1, [UIntPtr]::Zero)
        $events.secondDown = [DateTimeOffset]::UtcNow.ToString('o')
        Start-Sleep -Milliseconds 100
    }
    finally {
        if ($isDown) {
            [ForeignInput.Native]::keybd_event([byte]$VirtualKey, 0, 3, [UIntPtr]::Zero)
            $events.up = [DateTimeOffset]::UtcNow.ToString('o')
        }
    }
}
else {
    # KEYEVENTF_EXTENDEDKEY 1, KEYUP 2: VK_VOLUME_UP (0xAF) then VK_VOLUME_DOWN (0xAE), so the level ends where it was.
    foreach ($vk in @(0xAF, 0xAE)) {
        [ForeignInput.Native]::keybd_event([byte]$vk, 0, 1, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 60
        [ForeignInput.Native]::keybd_event([byte]$vk, 0, 3, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 300
    }
}
$end = [DateTimeOffset]::UtcNow.ToString('o')
$evidenceName = if ($null -ne $evidence) { $evidence.Name } else { '' }
$summary = [ordered]@{ mode = $Mode; stage = $Stage; start = $start; end = $end; evidence = $evidenceName }
if ($null -ne $events) { $summary.virtualKey = $VirtualKey; $summary.silentMs = $SilentMs; $summary.events = $events }
Set-Content -LiteralPath $Out -Value ($summary | ConvertTo-Json -Compress -Depth 4)
Write-Host "injected $Mode from $start to $end into the run of $evidenceName; summary in $Out"
exit 0
