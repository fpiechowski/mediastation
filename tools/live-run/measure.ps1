if ($MyInvocation.InvocationName -ne '.') { throw 'measure.ps1 is dot-sourced by tools/live-run.ps1; run that script.' }

# The measurement of the screens part of tools/live-run.ps1 (ticket 7.9, AD-21, AD-22, AD-23 "Pomiar ekranow", R11, R4, "Done when" 1 of epic-nocna-sonda-dryfu): the one item `measure` of a run started with
# `-Trigger measure`. The plan of such a run is one invocation of the kind `measure`, with no map (New-LiveRunProbePlan -Id measure -Kind measure). The invocation goes through the same idle decision, lock, build of
# the tree and watch of the input as the item of the probe, and inside it ONE Node tool runs: `tools/drift-probe-capture.mjs --measure` (ticket 7.5 and this ticket). The tool browses like the probe and reads the
# devices page of the account; it says only numbers and words of a closed list. This file keeps what the probe has not: the marker of the one run, the check of the block `measure` of the tool and the evidence. The
# script that dot-sources this file has already dot-sourced probe.ps1 (the parsing of the output of a tool, the outcome of a capture, the path and the text of the evidence).
#
# The rules, from AD-23 and the decisions of the epic of 2026-12-12 and 2026-12-22:
#   - The result of the item is read from the field `result` of the JSON of the tool, never from its exit code (DW-547). `captured` with a valid block `measure` is `pass`; `error` with the reason
#     `devices-page-unknown` and a valid block is `fail error`; every other answer goes through Get-LiveRunProbeCaptureOutcome (the same reasons `could-not-run`, the page after the end of the session is
#     `could-not-run no-session`, the rest is `fail error`). A `captured` with no valid block is `fail error`, never `pass`.
#   - The evidence is `<word>: [<text>; ]devices <n>; activeDevices <k>; occupiesScreen <v>; billboardVideo yes|no; capturedWhileLocked true|false; screenshotOrDomOk true|false; allowLockedAdvice <a>; dump <path>`,
#     at most 500 characters. It has numbers and words of a closed list, and never a name of a device, a profile or the account: the text of the JSON of the tool is not copied into it.
#   - The marker `<ReportRoot>\measure.done` (R4, the decision of the user of 2026-11-28): the measurement runs once. It is written after the report, when the item is not `could-not-run`, and no code removes or
#     overwrites it. A run that finds it ends `could-not-run busy` before the idle check: no decision, no lock, no build, no child. A repeat is the decision of the user (delete the file).
#   - `-BreakRule measure-done` (test only): the check of the marker removes the file and says there is none, so a second run is not stopped and the case of the rule must be red.

$script:LiveRunMeasureItemId = 'measure'
$script:LiveRunMeasureMarkerName = 'measure.done'
$script:LiveRunMeasureOccupies = @('yes', 'no', 'unknown')

function Get-LiveRunMeasureMarkerPath {
    # Pure. The path of the marker of the one measurement: a file of the folder of the runs.
    param([string]$ReportRoot)
    return (Join-Path $ReportRoot $script:LiveRunMeasureMarkerName)
}

function Get-LiveRunMeasureMarker {
    # Reads the marker. Returns { Exists; Readable; RunId; Date; Path }: `Exists` false when there is no file; `Readable` true only for one JSON object with a `runId` and a `date` of the plain forms that this script
    # writes (so the text of an odd file never reaches the evidence). -BreakRule measure-done: the file is removed and `Exists` is false (a wrong rule, to prove that its case is red).
    param([string]$ReportRoot)
    $path = Get-LiveRunMeasureMarkerPath -ReportRoot $ReportRoot
    $none = [pscustomobject]@{ Exists = $false; Readable = $false; RunId = ''; Date = ''; Path = $path }
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return $none }
    if ($script:LiveRunBrokenRule -ceq 'measure-done') {
        Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
        return $none
    }
    $runId = ''
    $date = ''
    $readable = $false
    try {
        $raw = [System.IO.File]::ReadAllText($path).TrimStart([char]0xFEFF)
        $json = $raw | ConvertFrom-Json -ErrorAction Stop
        if ($json -is [System.Management.Automation.PSCustomObject]) {
            $id = $json.PSObject.Properties['runId']
            $when = $json.PSObject.Properties['date']
            if ($null -ne $id -and $null -ne $when -and $id.Value -is [string] -and $id.Value -cmatch '^[0-9A-Za-z-]{1,40}\z') {
                # PowerShell 7 turns a date string into a DateTime, so the text of the date is taken from the raw file.
                $hit = [regex]::Match($raw, '"date"\s*:\s*"([0-9TZ:.-]{1,30})"')
                if ($hit.Success) {
                    $runId = [string]$id.Value
                    $date = $hit.Groups[1].Value
                    $readable = $true
                }
            }
        }
    }
    catch { $readable = $false }
    return [pscustomobject]@{ Exists = $true; Readable = $readable; RunId = $runId; Date = $date; Path = $path }
}

function Write-LiveRunMeasureMarker {
    # Writes the marker, only when there is none (CreateNew): a file that is there stays as it is. UTF-8 with no BOM, one line. Returns { Written; Error; Path }; it never throws.
    param([string]$ReportRoot, [string]$RunId, [string]$Date, [string]$Result)
    $path = Get-LiveRunMeasureMarkerPath -ReportRoot $ReportRoot
    $stream = $null
    try {
        $text = ([ordered]@{ runId = $RunId; date = $Date; result = $Result } | ConvertTo-Json -Compress) + "`n"
        $bytes = (New-Object System.Text.UTF8Encoding $false).GetBytes($text)
        $stream = [System.IO.File]::Open($path, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
        $stream.Write($bytes, 0, $bytes.Length)
        return [pscustomobject]@{ Written = $true; Error = ''; Path = $path }
    }
    catch { return [pscustomobject]@{ Written = $false; Error = $_.Exception.Message; Path = $path } }
    finally { if ($null -ne $stream) { $stream.Dispose() } }
}

function Get-LiveRunMeasureDoneOutcome {
    # Pure. The outcome of a run that found the marker: `could-not-run busy`, with the run and the date of the earlier measurement and the words that a repeat is the decision of the user. A marker that cannot be read
    # says `run unreadable`. -Marker is the result of Get-LiveRunMeasureMarker.
    param($Marker)
    $when = $(if ($Marker.Readable) { "run $($Marker.RunId), $($Marker.Date)" } else { 'run unreadable' })
    $shown = Format-LiveRunProbePath -Path $Marker.Path
    return (New-LiveRunProbeOutcome -Result 'could-not-run' -Reason 'busy' -Word 'could-not-run' -Text "the measurement ran already ($when); a repeat is the user's decision: delete $shown")
}

function Test-LiveRunMeasureBlock {
    # Pure. Whether the block `measure` of the JSON of the tool is valid: `devicesKnown`, `domOk` and `billboardVideo` are JSON booleans, `devices`, `activeDevices` and `currentRows` are whole numbers of 0 or more, and
    # `occupiesScreen` is `yes`, `no` or `unknown`. A number in a string, or a text in a field, is not valid. -Json is the object of the tool.
    param($Json)
    if ($null -eq $Json) { return $false }
    $property = $Json.PSObject.Properties['measure']
    if ($null -eq $property -or $property.Value -isnot [System.Management.Automation.PSCustomObject]) { return $false }
    $block = $property.Value
    foreach ($name in @('devicesKnown', 'domOk', 'billboardVideo')) {
        $field = $block.PSObject.Properties[$name]
        if ($null -eq $field -or $field.Value -isnot [bool]) { return $false }
    }
    foreach ($name in @('devices', 'activeDevices', 'currentRows')) {
        $field = $block.PSObject.Properties[$name]
        if ($null -eq $field -or ($field.Value -isnot [int] -and $field.Value -isnot [long]) -or $field.Value -lt 0) { return $false }
    }
    $occupies = $block.PSObject.Properties['occupiesScreen']
    if ($null -eq $occupies -or $occupies.Value -isnot [string] -or $script:LiveRunMeasureOccupies -cnotcontains $occupies.Value) { return $false }
    return $true
}

function Get-LiveRunMeasureAdvice {
    # Pure. `allowLockedAdvice`: `set-true` when the capture ran on a locked screen and the DOM of every step was read (the user may set `allowLocked` for the probe), `keep-false` when it ran locked and the DOM
    # was not read, `not-measured` when the screen was not locked.
    param([bool]$CapturedWhileLocked, [bool]$DomOk)
    if (-not $CapturedWhileLocked) { return 'not-measured' }
    if ($DomOk) { return 'set-true' }
    return 'keep-false'
}

function Get-LiveRunMeasureFacts {
    # Pure. The words of the evidence for a valid block: numbers and words of a closed list. Never the text of the JSON.
    param($Json, [bool]$CapturedWhileLocked)
    $block = $Json.measure
    $dom = [bool]$block.domOk
    $lockedText = $(if ($CapturedWhileLocked) { 'true' } else { 'false' })
    $domText = $(if ($dom) { 'true' } else { 'false' })
    $video = $(if ([bool]$block.billboardVideo) { 'yes' } else { 'no' })
    return "devices $([long]$block.devices); activeDevices $([long]$block.activeDevices); occupiesScreen $([string]$block.occupiesScreen); billboardVideo $video; capturedWhileLocked $lockedText; screenshotOrDomOk $domText; allowLockedAdvice $(Get-LiveRunMeasureAdvice -CapturedWhileLocked $CapturedWhileLocked -DomOk $dom)"
}

function Add-LiveRunMeasureLocked {
    # Pure. An outcome of the tools of the probe (Get-LiveRunProbeCaptureOutcome) with `; capturedWhileLocked <true|false>` added to its text, before the dump. The word, the result and the reason stay.
    param($Outcome, [bool]$CapturedWhileLocked)
    $evidence = [string]$Outcome.Evidence
    $dump = [string]$Outcome.DumpDir
    if ($dump.Length -gt 0) {
        $suffix = '; dump ' + (Format-LiveRunProbePath -Path $dump)
        if ($evidence.EndsWith($suffix, [StringComparison]::Ordinal)) { $evidence = $evidence.Substring(0, $evidence.Length - $suffix.Length) }
    }
    $split = $evidence.IndexOf(': ', [StringComparison]::Ordinal)
    $word = $(if ($split -ge 0) { $evidence.Substring(0, $split) } else { 'error' })
    $text = $(if ($split -ge 0) { $evidence.Substring($split + 2) } else { $evidence })
    $lockedText = $(if ($CapturedWhileLocked) { 'true' } else { 'false' })
    return (New-LiveRunProbeOutcome -Result ([string]$Outcome.Result) -Reason ([string]$Outcome.Reason) -Word $word -Text "$text; capturedWhileLocked $lockedText" -DumpDir $dump)
}

function Get-LiveRunMeasureOutcome {
    # Pure. The outcome of the item from the process of `capture --measure`: { Result; Reason; Evidence; DumpDir }. -Process is { Lines; ExitCode; TimedOut; Stopped; Error }. A call that was stopped for real input is
    # `could-not-run user-returned`, and one that passed its limit is `fail error`, whatever the tool printed.
    param($Process, [bool]$CapturedWhileLocked = $false)
    if ($null -ne $Process -and $true -eq [bool]$Process.Stopped) { return (New-LiveRunProbeOutcome -Result 'could-not-run' -Reason 'user-returned' -Word 'could-not-run' -Text 'the capture call was stopped for real input') }
    if ($null -ne $Process -and $true -eq [bool]$Process.TimedOut) { return (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text 'the capture call passed its time limit') }
    $json = ConvertFrom-LiveRunProbeOutput -Lines @($Process.Lines)
    $result = Get-LiveRunProbeField -Object $json -Name 'result'
    $reason = Get-LiveRunProbeField -Object $json -Name 'reason'
    $dump = Get-LiveRunProbeField -Object $json -Name 'dumpDir'
    $valid = Test-LiveRunMeasureBlock -Json $json
    if ($result -ceq 'error' -and $reason -ceq 'devices-page-unknown' -and $valid) {
        $pageText = ('devices page unknown (strona urz' + [char]0x0105 + 'dze' + [char]0x0144 + ' nieznana)')
        return (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text "$pageText; $(Get-LiveRunMeasureFacts -Json $json -CapturedWhileLocked $CapturedWhileLocked)" -DumpDir $dump)
    }
    $capture = Get-LiveRunProbeCaptureOutcome -Process $Process
    if ($capture.Continue) {
        if (-not $valid) { return (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text "the measure block is not valid; capturedWhileLocked $(if ($CapturedWhileLocked) { 'true' } else { 'false' })" -DumpDir $capture.DumpDir) }
        return (New-LiveRunProbeOutcome -Result 'pass' -Word 'pass' -Text (Get-LiveRunMeasureFacts -Json $json -CapturedWhileLocked $CapturedWhileLocked) -DumpDir $capture.DumpDir)
    }
    return (Add-LiveRunMeasureLocked -Outcome $capture.Outcome -CapturedWhileLocked $CapturedWhileLocked)
}

function Invoke-LiveRunMeasure {
    # The item `measure`: the one tool through -Run (a script block, param([string]$Tool, [string[]]$Arguments), returns { Lines; ExitCode; TimedOut; Stopped; Error }; $Tool is `capture`, the argument is `--measure`).
    # -CapturedWhileLocked is whether the decision before the call said that the screen was locked (only possible with -AllowLocked). An exception of the seam is `fail error`, never a throw.
    # Returns { Result; Reason; Evidence; DumpDir; Lines; Calls } in the shape of Invoke-LiveRunProbe: the lines of the call (each starts with `capture: `) and for the call { tool; exitCode; timedOut; stopped }.
    param([scriptblock]$Run, [bool]$CapturedWhileLocked = $false)
    $lines = New-Object System.Collections.Generic.List[string]
    $calls = New-Object System.Collections.Generic.List[object]
    $outcome = $null
    try {
        $process = & $Run 'capture' @('--measure')
        $calls.Add([ordered]@{ tool = 'capture'; exitCode = $(if ($null -ne $process) { $process.ExitCode } else { $null }); timedOut = ($null -ne $process -and $true -eq [bool]$process.TimedOut); stopped = ($null -ne $process -and $true -eq [bool]$process.Stopped) })
        if ($null -ne $process) { foreach ($line in @($process.Lines)) { $lines.Add("capture: $line") } }
        $outcome = $(if ($null -eq $process) { New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text 'the capture gave no result' } else { Get-LiveRunMeasureOutcome -Process $process -CapturedWhileLocked $CapturedWhileLocked })
    }
    catch { $outcome = New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text "the measurement stopped with an exception: $($_.Exception.Message)" }
    return [pscustomobject]@{ Result = $outcome.Result; Reason = $outcome.Reason; Evidence = $outcome.Evidence; DumpDir = [string]$outcome.DumpDir; Lines = $lines.ToArray(); Calls = $calls.ToArray() }
}
