<#
.SYNOPSIS
    Diagnostic tool (ticket 8.19, DW-267): injects input "from a hand" while a check runs, from a second process, so that a check can be seen
    to name input it did not send. Run beside tools/check-osk-netflix.ps1 or tools/check-netflix-dpad.ps1, never instead of them.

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

    Start it in its own process before the check (the check clears and creates its evidence folder later) and give it a -TimeoutSeconds
    that covers the check's start. Exit code 0 when it injected, 1 when the stage never appeared.

.PARAMETER EvidencePrefix
    Folder name prefix under %LOCALAPPDATA%\MediaStation\logs, e.g. `osk-netflix-evidence-` or `netflix-dpad-evidence-`.

.PARAMETER Stage
    The `stage` of the `measurements.jsonl` record to wait for.

.PARAMETER Mode
    `cursor-drift` or `volume-keys`.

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
    [Parameter(Mandatory)][string]$EvidencePrefix,
    [Parameter(Mandatory)][string]$Stage,
    [Parameter(Mandatory)][ValidateSet('cursor-drift', 'volume-keys')][string]$Mode,
    [string]$Out = '',
    [int]$DelayMs = 0,
    [int]$TimeoutSeconds = 900
)

$ErrorActionPreference = 'Stop'
if ($Out.Length -eq 0) { $Out = Join-Path ([System.IO.Path]::GetTempPath()) ('inject-foreign-input-' + $Mode + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.json') }

Add-Type -Namespace ForeignInput -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, System.UIntPtr extra);
'@

$logs = Join-Path $env:LOCALAPPDATA 'MediaStation\logs'
$since = Get-Date
$deadline = $since.AddSeconds($TimeoutSeconds)
$needle = '"stage":"' + $Stage + '"'
$seen = $false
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
if ($Mode -eq 'cursor-drift') {
    for ($i = 0; $i -lt 100; $i++) { [ForeignInput.Native]::mouse_event(1, 2, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 10 }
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
Set-Content -LiteralPath $Out -Value (@{ mode = $Mode; stage = $Stage; start = $start; end = $end; evidence = $evidence.Name } | ConvertTo-Json -Compress)
Write-Host "injected $Mode from $start to $end into the run of $($evidence.Name); summary in $Out"
exit 0
