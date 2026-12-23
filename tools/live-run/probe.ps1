if ($MyInvocation.InvocationName -ne '.') { throw 'probe.ps1 is dot-sourced by tools/live-run.ps1; run that script.' }

# The drift probe part of tools/live-run.ps1 (ticket 7.7, AD-21, AD-22, AD-23, "Done when" of epic-nocna-sonda-dryfu): the one item `drift-probe` of a run started with `-Trigger probe`. The plan of such a run is
# one invocation of the kind `probe`, with no map (New-LiveRunProbePlan). The invocation goes through the same idle decision, lock, build of the tree and watch of the input as a check; inside it, three Node tools
# of the tree of the run run in turn (Invoke-LiveRunProbe): `tonight` (tools/drift-probe-summary.mjs tonight, ticket 7.6), the capture (tools/drift-probe-capture.mjs, ticket 7.5) and the assessment
# (tools/drift-probe-assess.mjs, ticket 7.1). The JSON of each tool becomes the result of the item. The script that dot-sources this file has already dot-sourced plan.ps1, report.ps1, idle.ps1 and start.ps1
# (Invoke-LiveRunProcess, New-LiveRunPeekStop); this file keeps no copy of their rules.
#
# The rules, from AD-23 and the decision of the epic of 2026-12-12:
#   - The result of the item is read from the field `result` of the JSON of a tool, never from its exit code (DW-547). A tool with no JSON object, or with a `result` that this file does not know, gives
#     `fail error`, never `pass`.
#   - `pass` is `pass`; `drift` is `fail` with the reason `drift`; `error` is `fail` with the reason `error`; `could-not-run` keeps its reason. The `evidence` starts with the word of AD-23 (`pass`, `drift`,
#     `could-not-run` or `error`), then `: ` and a description of at most 500 characters in all. With a dump, the description ends with `; dump <path of the folder raw>` (the path, never its content), and the
#     path starts with `%LOCALAPPDATA%` so that the name of the Windows account is not in the report.
#   - A second run in one night is `could-not-run busy` (`tonight` says `ranTonight`); a refusal of `tonight` (`no-window`) is `fail error`.
#   - A page after the end of the session (capture `error` with the reason `left-allowed-paths` and a path of a home page or of the login page) is `could-not-run no-session` (DW-553).
#   - The item is always there: after a stop of the run it is `could-not-run` with the reason of the stop, and after an exception of a seam it is `fail error`.
#   - `allowLocked` (the file tools/drift-probe.config.json of the SHA of the run, read by Read-LiveRunProbeConfig) is true only for a bare JSON `true`; the rule of the decision is in idle.ps1.
#   - The summary after the run (ticket 7.11, DW-554): after the report of a run with -Trigger probe, the pipeline (report.ps1) calls `tools/drift-probe-summary.mjs summary` once through its own seam -ProbeSummary
#     (not through -ProbeRunner: that seam is the three tools of the item, with a limit of 30 min and a stop at real input). The call is after the release of foreground.lock and after the event `end`; it reads the
#     folder of the runs and writes only the folder `--out` (Get-LiveRunSummaryOut: `drift-probe` beside the folder of the runs). Its result, or its error, is the event `summary` and one line `SUMMARY ...`; it
#     never changes the verdict or the exit code (Get-LiveRunProbeSummaryOutcome, Invoke-LiveRunProbeSummary). The real seam has a limit of 1 minute and no stop at input (New-LiveRunProbeSummaryRunner).

$script:LiveRunProbeStates = @{}
$script:LiveRunProbeItemId = 'drift-probe'
$script:LiveRunProbeEvidenceMax = 500
$script:LiveRunProbeCaptureReasons = @('limit', 'no-session', 'no-profile', 'busy', 'lock', 'locked', 'user-returned', 'not-under-runner')
# A home page or the login page, with an optional language prefix (`pl`, `pl-en`, `es-419`); independent review of 7.7: the usual target of an ended session is `/login` (DW-553 stays: the pattern is not seen live).
$script:LiveRunProbeHomePath = '^/(([a-z]{2}(-[a-z0-9]{2,3})?)(/|\z))?(login/?)?\z'
$script:LiveRunProbeTools = @{ tonight = 'drift-probe-summary.mjs'; capture = 'drift-probe-capture.mjs'; assess = 'drift-probe-assess.mjs' }
# Ticket 7.11: the real call of `summary` reads at most 90 days of run folders and the toast has a limit of 30 s of its own, so one minute is room enough.
$script:LiveRunProbeSummaryTimeoutMinutes = 1
$script:LiveRunProbeSummaryTool = 'drift-probe-summary.mjs'
$script:LiveRunProbeSummaryText = 300

function Read-LiveRunProbeConfig {
    # Pure. The part of tools/drift-probe.config.json that the run reads: { AllowLocked }. -Text is the text of the file (from `git show <sha>:<path>`). A missing text, text that is not JSON, no key or a value
    # that is not the JSON `true` (a string, 1, null) gives $false: only a person who writes `true` lets the probe run on a locked screen (AD-21).
    param([string]$Text = $null)
    $allow = $false
    if (-not [string]::IsNullOrWhiteSpace($Text)) {
        try {
            $config = $Text.TrimStart([char]0xFEFF) | ConvertFrom-Json -ErrorAction Stop
            if ($config -is [System.Management.Automation.PSCustomObject]) {
                # The name is compared with case (independent review of 7.7): PSObject.Properties[...] ignores case, and `AllowLocked` is not the key.
                $property = @($config.PSObject.Properties | Where-Object { $_.Name -ceq 'allowLocked' }) | Select-Object -First 1
                if ($null -ne $property -and $property.Value -is [bool] -and $property.Value -eq $true) { $allow = $true }
            }
        }
        catch { $allow = $false }
    }
    return @{ AllowLocked = $allow }
}

function New-LiveRunProbePlan {
    # Pure. The plan of a run with -Trigger probe: one invocation, the item `drift-probe` (Kind `probe`), in the shape of the invocations of Get-LiveRunPlan. The map is not planned. Ticket 7.9: the run with
    # -Trigger measure has the same plan with -Id `measure` and -Kind `measure` (the item of the measurement of the screens, tools/live-run/measure.ps1).
    param([string]$Id = $script:LiveRunProbeItemId, [string]$Kind = 'probe')
    $ids = New-Object System.Collections.Generic.List[string]
    $ids.Add($Id)
    $entry = [pscustomobject]@{
        Key = $Id; Kind = $Kind; Slot = $Id; L5Kind = ''; Script = ''; Tokens = @(); Arguments = @(); Problem = ''
        ItemIds = $ids; Persons = 0; Others = 1; Runs = $true; SkipReason = ''
    }
    return [pscustomobject]@{ Invocations = @($entry); Count = 1; Run = 1; Skip = 0; Bad = 0; L5 = 0 }
}

function ConvertFrom-LiveRunProbeOutput {
    # Pure. The JSON object of the output of a Node tool: the last line that is a JSON object (a line `{...}`) with a field `result`; with none, the last JSON object; $null when no line is one. A tool prints one such
    # line; a line of stderr or the line `live-run: ...` of a stopped call is never one, and a stderr object with no `result` does not hide the answer of the tool (review of 7.7).
    param([string[]]$Lines = @())
    $all = @($Lines | Where-Object { $null -ne $_ })
    $fallback = $null
    for ($index = $all.Count - 1; $index -ge 0; $index--) {
        $text = ([string]$all[$index]).Trim()
        if (-not $text.StartsWith('{', [StringComparison]::Ordinal) -or -not $text.EndsWith('}', [StringComparison]::Ordinal)) { continue }
        try {
            $parsed = $text | ConvertFrom-Json -ErrorAction Stop
            if ($parsed -isnot [System.Management.Automation.PSCustomObject]) { continue }
            if ($null -ne $parsed.PSObject.Properties['result']) { return $parsed }
            if ($null -eq $fallback) { $fallback = $parsed }
        }
        catch { continue }
    }
    return $fallback
}

function Format-LiveRunProbePath {
    # Pure. A path for the evidence: a path under %LOCALAPPDATA% starts with the text `%LOCALAPPDATA%` and one under the profile with `%USERPROFILE%` (no name of the Windows account); another path is `...\` and its last two parts.
    param([string]$Path, [string]$LocalAppData = $env:LOCALAPPDATA, [string]$UserProfile = $env:USERPROFILE)
    if ([string]::IsNullOrWhiteSpace($Path)) { return '' }
    $full = $Path
    try { $full = [System.IO.Path]::GetFullPath($Path) } catch { $full = $Path }
    $full = $full.TrimEnd('\', '/')
    if (-not [string]::IsNullOrWhiteSpace($LocalAppData)) {
        $base = $LocalAppData.TrimEnd('\', '/')
        if ($full.Length -gt $base.Length -and $full.StartsWith($base + '\', [StringComparison]::OrdinalIgnoreCase)) { return '%LOCALAPPDATA%' + $full.Substring($base.Length) }
        if ($full -ieq $base) { return '%LOCALAPPDATA%' }
    }
    if (-not [string]::IsNullOrWhiteSpace($UserProfile)) {
        $profileBase = $UserProfile.TrimEnd('\', '/')
        if ($full.Length -gt $profileBase.Length -and $full.StartsWith($profileBase + '\', [StringComparison]::OrdinalIgnoreCase)) { return '%USERPROFILE%' + $full.Substring($profileBase.Length) }
        if ($full -ieq $profileBase) { return '%USERPROFILE%' }
    }
    $parts = @($full -split '[\\/]' | Where-Object { $_.Length -gt 0 })
    $last = @($parts | Select-Object -Last 2)
    return '...\' + ($last -join '\')
}

function Protect-LiveRunProbeText {
    # Pure. The text of the evidence without the name of the Windows account: the folder of %LOCALAPPDATA% and then the folder of the profile are named by their variable (DW-547). Review of 7.7: a text of an exception
    # or of a stop can hold a path of the profile.
    param([string]$Text, [string]$LocalAppData = $env:LOCALAPPDATA, [string]$UserProfile = $env:USERPROFILE)
    $clean = [string]$Text
    foreach ($pair in @(@($LocalAppData, '%LOCALAPPDATA%'), @($UserProfile, '%USERPROFILE%'))) {
        if ([string]::IsNullOrWhiteSpace($pair[0])) { continue }
        # The form with `\` and the form with `/` (a Node path or a URL `file:///C:/Users/...`; independent review of 7.7).
        $base = $pair[0].TrimEnd('\', '/')
        foreach ($form in @($base, $base.Replace('\', '/'))) {
            $clean = [regex]::Replace($clean, [regex]::Escape($form), $pair[1].Replace('$', '$$'), [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
        }
    }
    return $clean
}

function New-LiveRunProbeOutcome {
    # Pure. { Result; Reason; Evidence; DumpDir } for the item: the evidence is `<word>: <text>` with `; dump <path>` when -DumpDir is given, at most 500 characters (the text is cut, never the path).
    # -Word is the word of AD-23. White space in the text is one space, so one report line never has a line break.
    param([string]$Result, [string]$Reason = '', [string]$Word, [string]$Text = '', [string]$DumpDir = '')
    $clean = ([regex]::Replace((Protect-LiveRunProbeText -Text $Text), '\s+', ' ')).Trim()
    $suffix = ''
    if (-not [string]::IsNullOrWhiteSpace($DumpDir)) { $suffix = '; dump ' + (Format-LiveRunProbePath -Path $DumpDir) }
    $head = "${Word}: "
    $room = $script:LiveRunProbeEvidenceMax - $head.Length - $suffix.Length
    if ($room -lt 0) { $room = 0 }
    if ($clean.Length -gt $room) { $clean = $clean.Substring(0, $room).TrimEnd() }
    $evidence = $head + $clean + $suffix
    if ($evidence.Length -gt $script:LiveRunProbeEvidenceMax) { $evidence = $evidence.Substring(0, $script:LiveRunProbeEvidenceMax) }
    return [pscustomobject]@{ Result = $Result; Reason = $Reason; Evidence = $evidence; DumpDir = $DumpDir }
}

function Get-LiveRunProbeField {
    # Pure. The text of a field of a JSON object of a tool, '' when it is missing or null.
    param($Object, [string]$Name)
    if ($null -eq $Object) { return '' }
    $property = $Object.PSObject.Properties[$Name]
    if ($null -eq $property -or $null -eq $property.Value) { return '' }
    return [string]$property.Value
}

function Get-LiveRunProbeProcessText {
    # Pure. A short text of what a process of a tool did, for an error: its exit code and the note of a stop or a limit.
    param($Process)
    if ($null -eq $Process) { return 'no result of the process' }
    $text = "exit code $($Process.ExitCode)"
    if ($true -eq [bool]$Process.TimedOut) { $text += ', the call passed its time limit' }
    if ($true -eq [bool]$Process.Stopped) { $text += ', the call was stopped for real input' }
    if (-not [string]::IsNullOrEmpty([string]$Process.Error)) { $text += ", $($Process.Error)" }
    return $text
}

function Get-LiveRunProbeNightOutcome {
    # Pure. The answer of `tonight` for the item: { Continue = $true } when the probe has not run tonight, else the outcome that ends the item. -Process is { Lines; ExitCode; TimedOut; Stopped; Error }.
    param($Process)
    $json = ConvertFrom-LiveRunProbeOutput -Lines @($Process.Lines)
    if ($null -eq $json) { return [pscustomobject]@{ Continue = $false; Outcome = (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text "tonight gave no JSON result ($(Get-LiveRunProbeProcessText -Process $Process))") } }
    $result = Get-LiveRunProbeField -Object $json -Name 'result'
    if ($result -ceq 'done') {
        $ran = $json.PSObject.Properties['ranTonight']
        if ($null -ne $ran -and $ran.Value -is [bool]) {
            if ($ran.Value -eq $false) { return [pscustomobject]@{ Continue = $true; Outcome = $null } }
            return [pscustomobject]@{ Continue = $false; Outcome = (New-LiveRunProbeOutcome -Result 'could-not-run' -Reason 'busy' -Word 'could-not-run' -Text "a probe report of this night exists already (run $(Get-LiveRunProbeField -Object $json -Name 'runId'))") }
        }
        return [pscustomobject]@{ Continue = $false; Outcome = (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text 'tonight said done with no ranTonight') }
    }
    if ($result -ceq 'refused') {
        return [pscustomobject]@{ Continue = $false; Outcome = (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text "the night check refused ($(Get-LiveRunProbeField -Object $json -Name 'reason'))") }
    }
    $why = "tonight said '$result' $(Get-LiveRunProbeField -Object $json -Name 'reason') $(Get-LiveRunProbeField -Object $json -Name 'detail')"
    return [pscustomobject]@{ Continue = $false; Outcome = (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text $why.Trim()) }
}

function Get-LiveRunProbeCaptureOutcome {
    # Pure. The answer of the capture for the item: { Continue = $true; DumpDir; BrowseCaptured } for a capture that gave a dump, else the outcome that ends the item. -Process is the result of the process.
    # The result is read from the field `result` (DW-547); the exit code is only a note in the text of an error.
    param($Process)
    $fail = { param([string]$Text, [string]$DumpDir = '') return [pscustomobject]@{ Continue = $false; DumpDir = ''; BrowseCaptured = $false; Outcome = (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text $Text -DumpDir $DumpDir) } }
    $json = ConvertFrom-LiveRunProbeOutput -Lines @($Process.Lines)
    if ($null -eq $json) { return (& $fail "capture gave no JSON result ($(Get-LiveRunProbeProcessText -Process $Process))") }
    $result = Get-LiveRunProbeField -Object $json -Name 'result'
    $reason = Get-LiveRunProbeField -Object $json -Name 'reason'
    $detail = Get-LiveRunProbeField -Object $json -Name 'detail'
    $dump = Get-LiveRunProbeField -Object $json -Name 'dumpDir'
    switch -CaseSensitive ($result) {
        'captured' {
            if ([string]::IsNullOrWhiteSpace($dump)) { return (& $fail 'capture said captured with no dump folder') }
            $browse = $json.PSObject.Properties['browseCaptured']
            return [pscustomobject]@{ Continue = $true; DumpDir = $dump; BrowseCaptured = ($null -ne $browse -and $browse.Value -is [bool] -and $browse.Value -eq $true); Outcome = $null }
        }
        'could-not-run' {
            if ($script:LiveRunProbeCaptureReasons -ccontains $reason) {
                return [pscustomobject]@{ Continue = $false; DumpDir = ''; BrowseCaptured = $false; Outcome = (New-LiveRunProbeOutcome -Result 'could-not-run' -Reason $reason -Word 'could-not-run' -Text "capture $($reason): $detail" -DumpDir $dump) }
            }
            return (& $fail "capture could-not-run with the reason '$reason': $detail" $dump)
        }
        'error' {
            # The page after the end of the session (AD-23, "Zakres"): the capture says only the path of the page it left to, so a home page is a missing session (DW-553).
            if ($reason -ceq 'left-allowed-paths') {
                $index = $detail.LastIndexOf(': ', [StringComparison]::Ordinal)
                $path = $(if ($index -ge 0) { $detail.Substring($index + 2).Trim() } else { '' })
                if ($path -imatch $script:LiveRunProbeHomePath) {
                    return [pscustomobject]@{ Continue = $false; DumpDir = ''; BrowseCaptured = $false; Outcome = (New-LiveRunProbeOutcome -Result 'could-not-run' -Reason 'no-session' -Word 'could-not-run' -Text "the profile has no session: the page went to $path" -DumpDir $dump) }
                }
            }
            return (& $fail "capture $($reason): $detail" $dump)
        }
        default { $said = "capture said '$result' $reason $detail"; return (& $fail $said.Trim() $dump) }
    }
}

function Get-LiveRunProbeAssessOutcome {
    # Pure. The outcome of the item from the answer of the assessment: `pass`, `fail drift` (with up to 5 findings as `<kind> <file>`) or `fail error`. A process with no JSON object, or a `result` that is not one of
    # the three, is `fail error`, never `pass` (DW-547). -DumpDir is the folder of the capture (it goes to the evidence).
    param($Process, [string]$DumpDir = '')
    $json = ConvertFrom-LiveRunProbeOutput -Lines @($Process.Lines)
    if ($null -eq $json) { return (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text "assess gave no JSON result ($(Get-LiveRunProbeProcessText -Process $Process))" -DumpDir $DumpDir) }
    $result = Get-LiveRunProbeField -Object $json -Name 'result'
    $reason = Get-LiveRunProbeField -Object $json -Name 'reason'
    $detail = Get-LiveRunProbeField -Object $json -Name 'detail'
    switch -CaseSensitive ($result) {
        'pass' { return (New-LiveRunProbeOutcome -Result 'pass' -Word 'pass' -Text 'the screens of the capture have no drift from the fixtures' -DumpDir $DumpDir) }
        'drift' {
            $names = New-Object System.Collections.Generic.List[string]
            $findings = $json.PSObject.Properties['findings']
            if ($null -ne $findings -and $null -ne $findings.Value) {
                foreach ($finding in @($findings.Value | Select-Object -First 5)) {
                    $kind = Get-LiveRunProbeField -Object $finding -Name 'kind'
                    $file = Get-LiveRunProbeField -Object $finding -Name 'file'
                    if ($file.Length -eq 0) { $file = Get-LiveRunProbeField -Object $finding -Name 'screen' }
                    # A finding with no kind and no file (a string, an empty object) adds no empty name (independent review of 7.7).
                    $name = ("$kind $file").Trim()
                    if ($name.Length -gt 0) { $names.Add($name) }
                }
            }
            $text = $(if ($names.Count -gt 0) { $names -join '; ' } else { 'the capture differs from the fixtures' })
            return (New-LiveRunProbeOutcome -Result 'fail' -Reason 'drift' -Word 'drift' -Text $text -DumpDir $DumpDir)
        }
        'error' { return (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text "assess $($reason): $detail" -DumpDir $DumpDir) }
        default { $said = "assess said '$result' $reason $detail"; return (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text $said.Trim() -DumpDir $DumpDir) }
    }
}

function Invoke-LiveRunProbe {
    # The item `drift-probe`: the three tools in turn through -Run (a script block, param([string]$Tool, [string[]]$Arguments), returns { Lines; ExitCode; TimedOut; Stopped; Error }; $Tool is `tonight`, `capture`
    # or `assess`). (a) `tonight`: a report of this night ends the item as `could-not-run busy`; (b) `capture`; (c) `assess` on its dump. -Tree is the tree of the run (the config of `tonight` and the repository of
    # `assess`), -ReportRoot the folder of the runs, -RunDir the folder of this run (the work folder of the assessment, `probe-work`, is in it and must not exist). An exception of a seam is `fail error`, never a throw.
    # Returns { Result; Reason; Evidence; Lines; Calls }: the lines of every call (each starts with `<tool>: `) and for every call { tool; exitCode; timedOut; stopped }.
    param([scriptblock]$Run, [string]$Tree, [string]$ReportRoot, [string]$RunDir)
    $lines = New-Object System.Collections.Generic.List[string]
    $calls = New-Object System.Collections.Generic.List[object]
    $call = {
        param([string]$Tool, [string[]]$Arguments)
        $process = & $Run $Tool $Arguments
        $calls.Add([ordered]@{ tool = $Tool; exitCode = $(if ($null -ne $process) { $process.ExitCode } else { $null }); timedOut = ($null -ne $process -and $true -eq [bool]$process.TimedOut); stopped = ($null -ne $process -and $true -eq [bool]$process.Stopped) })
        if ($null -ne $process) { foreach ($line in @($process.Lines)) { $lines.Add("${Tool}: $line") } }
        return $process
    }
    # Independent review of 7.7: a call of `tonight` or of the capture that was stopped for real input or passed its limit ends the item, even with a JSON line in its output, so that the next tool (Edge, L3) does not start.
    $cut = {
        param([string]$Tool, $Process)
        if ($null -eq $Process) { return $null }
        if ($true -eq [bool]$Process.Stopped) { return (New-LiveRunProbeOutcome -Result 'could-not-run' -Reason 'user-returned' -Word 'could-not-run' -Text "the $Tool call was stopped for real input") }
        if ($true -eq [bool]$Process.TimedOut) { return (New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text "the $Tool call passed its time limit") }
        return $null
    }
    $outcome = $null
    try {
        $nightProcess = & $call 'tonight' @('tonight', '--config', (Join-Path $Tree 'tools\drift-probe.config.json'), '--runs', $ReportRoot)
        $night = $(if ($null -ne ($ended = & $cut 'tonight' $nightProcess)) { [pscustomobject]@{ Continue = $false; Outcome = $ended } } else { Get-LiveRunProbeNightOutcome -Process $nightProcess })
        if (-not $night.Continue) { $outcome = $night.Outcome }
        else {
            $captureProcess = & $call 'capture' @()
            $capture = $(if ($null -ne ($ended = & $cut 'capture' $captureProcess)) { [pscustomobject]@{ Continue = $false; Outcome = $ended } } else { Get-LiveRunProbeCaptureOutcome -Process $captureProcess })
            if (-not $capture.Continue) { $outcome = $capture.Outcome }
            else {
                $browse = $(if ($capture.BrowseCaptured) { 'yes' } else { 'no' })
                $assessed = & $call 'assess' @('--dump', $capture.DumpDir, '--work', (Join-Path $RunDir 'probe-work'), '--repo', $Tree, '--browse-captured', $browse)
                $outcome = Get-LiveRunProbeAssessOutcome -Process $assessed -DumpDir $capture.DumpDir
            }
        }
    }
    catch { $outcome = New-LiveRunProbeOutcome -Result 'fail' -Reason 'error' -Word 'error' -Text "the probe stopped with an exception: $($_.Exception.Message)" }
    return [pscustomobject]@{ Result = $outcome.Result; Reason = $outcome.Reason; Evidence = $outcome.Evidence; DumpDir = [string]$outcome.DumpDir; Lines = $lines.ToArray(); Calls = $calls.ToArray() }
}

function Get-LiveRunProbeItemResult {
    # Pure. The one result row of a run with -Trigger probe, in the shape of Get-LiveRunItemResults: Id `drift-probe`, MapStatus `probe`. -Stopped is the stop record of the pipeline ({ Reason; Ran; Cause; Gate },
    # or $null): the item is then `could-not-run` with the reason of the stop (`busy`, `locked`, `prepare-failed`, `user-returned`), whatever the tools said. Else -Outcome is the result of Invoke-LiveRunProbe; with
    # none the item is `fail error`, never silent. Ticket 7.9: -Id and -MapStatus (default `drift-probe` and `probe`) give the row of the item `measure` (`mapStatus` measure) of a run with -Trigger measure.
    param($Outcome = $null, $Stopped = $null, [string]$Id = $script:LiveRunProbeItemId, [string]$MapStatus = 'probe')
    $row = { param([string]$Result, [string]$Reason, [string]$Evidence) return [pscustomobject]@{ Id = $Id; MapStatus = $MapStatus; Result = $Result; Reason = $Reason; Evidence = $Evidence } }
    if ($null -ne $Stopped) {
        $verdict = New-LiveRunStoppedVerdict -Key $Id -Stop $Stopped
        # Independent review of 7.7: when the tools ran before the stop, what they said and the path of their dump stay in the evidence (a drift masked by a person is not lost, and the dump has an owner).
        $text = [string]$verdict.Evidence
        $dumpDir = ''
        if ($null -ne $Outcome -and -not [string]::IsNullOrEmpty([string]$Outcome.Result)) {
            $said = [string]$Outcome.Evidence
            $dumpDir = [string]$Outcome.DumpDir
            if ($dumpDir.Length -gt 0) {
                $suffix = '; dump ' + (Format-LiveRunProbePath -Path $dumpDir)
                if ($said.EndsWith($suffix, [StringComparison]::Ordinal)) { $said = $said.Substring(0, $said.Length - $suffix.Length) }
            }
            $text += "; the tools said $said"
        }
        $shown = New-LiveRunProbeOutcome -Result 'could-not-run' -Reason ([string]$verdict.Reason) -Word 'could-not-run' -Text $text -DumpDir $dumpDir
        return (& $row 'could-not-run' $verdict.Reason $shown.Evidence)
    }
    if ($null -eq $Outcome) { return (& $row 'fail' 'error' 'error: the probe gave no result') }
    return (& $row ([string]$Outcome.Result) ([string]$Outcome.Reason) ([string]$Outcome.Evidence))
}

function Get-LiveRunSummaryOut {
    # Pure. The default folder `--out` of the summary after a probe run (ticket 7.11): `drift-probe` beside the folder of the runs. With the real -ReportRoot (`%LOCALAPPDATA%\MediaStation\live-runs`) it is
    # `%LOCALAPPDATA%\MediaStation\drift-probe`, the folder of the CLI default; it never lies in the folder of the runs (the CLI refuses that).
    param([string]$ReportRoot)
    $trimmed = $ReportRoot.TrimEnd('\', '/')
    $parent = Split-Path -Parent $trimmed
    # A folder of the runs with no parent (a drive) gives a folder inside it; the CLI refuses that with an error, which the run shows in the line SUMMARY, and Join-Path does not throw.
    if ([string]::IsNullOrEmpty($parent)) { $parent = $trimmed }
    return (Join-Path $parent 'drift-probe')
}

function New-LiveRunProbeSummaryError {
    # Pure. The outcome of a `summary` call that failed: { Result = 'error'; Alert; Toast; Nights; SummaryPath; ExitCode; Error; Line }. The text has no name of the Windows account (Protect-LiveRunProbeText),
    # white space is one space, and it has at most 300 characters; `Line` is `SUMMARY error <text>`.
    param([string]$Text, $ExitCode = $null)
    $clean = ([regex]::Replace((Protect-LiveRunProbeText -Text $Text), '\s+', ' ')).Trim()
    if ($clean.Length -gt $script:LiveRunProbeSummaryText) { $clean = $clean.Substring(0, $script:LiveRunProbeSummaryText).TrimEnd() }
    if ($clean.Length -eq 0) { $clean = 'the summary call failed' }
    return [pscustomobject]@{ Result = 'error'; Alert = $null; Toast = $null; Nights = $null; SummaryPath = $null; ExitCode = $ExitCode; Error = $clean; Line = "SUMMARY error $clean" }
}

function Get-LiveRunProbeSummaryOutcome {
    # Pure. The answer of `summary` for the event and the line of the run (see New-LiveRunProbeSummaryError for the shape): { Result; Alert; Toast; Nights; SummaryPath; ExitCode; Error; Line }. -Process is { Lines; ExitCode; TimedOut; Stopped; Error }.
    # `Result` is `done` or `error`; `Line` is `SUMMARY done alert=<..> toast=<..> nights=<n>` or `SUMMARY error <text>` (text without the name of the Windows account, white space as one space, at most
    # 300 characters). The rules in order: a limit gives `error`; no JSON gives `error`; `result` done with exit code 0 is `done`; `refused` and any other answer, and any exit code that is not 0, give `error`.
    param($Process)
    if ($null -eq $Process) { return (New-LiveRunProbeSummaryError 'the summary call gave no result of the process' $null) }
    $exitCode = $Process.ExitCode
    if ($true -eq [bool]$Process.TimedOut) { return (New-LiveRunProbeSummaryError "the summary call passed its time limit of $($script:LiveRunProbeSummaryTimeoutMinutes) min" $exitCode) }
    $json = ConvertFrom-LiveRunProbeOutput -Lines @($Process.Lines)
    if ($null -eq $json) { return (New-LiveRunProbeSummaryError "summary gave no JSON result ($(Get-LiveRunProbeProcessText -Process $Process))" $exitCode) }
    $result = Get-LiveRunProbeField -Object $json -Name 'result'
    $reason = Get-LiveRunProbeField -Object $json -Name 'reason'
    $detail = Get-LiveRunProbeField -Object $json -Name 'detail'
    if ($result -ceq 'done' -and $exitCode -eq 0) {
        # The two words are shown in the line and kept in the event: anything that is not a word of the closed lists of the tool (a letter, a digit, a dash) is a question mark, so a line never breaks.
        $alert = (Get-LiveRunProbeField -Object $json -Name 'alert') -replace '[^A-Za-z0-9_-]', '?'
        $toast = (Get-LiveRunProbeField -Object $json -Name 'toast') -replace '[^A-Za-z0-9_-]', '?'
        if ($alert.Length -gt 20) { $alert = $alert.Substring(0, 20) }
        if ($toast.Length -gt 20) { $toast = $toast.Substring(0, 20) }
        $nightsText = Get-LiveRunProbeField -Object $json -Name 'nights'
        $nights = $null
        $parsedNights = 0
        if ([int]::TryParse($nightsText, [System.Globalization.NumberStyles]::Integer, [System.Globalization.CultureInfo]::InvariantCulture, [ref]$parsedNights)) { $nights = $parsedNights }
        $path = Format-LiveRunProbePath -Path (Get-LiveRunProbeField -Object $json -Name 'summaryPath')
        $shownAlert = $(if ($alert.Length -gt 0) { $alert } else { 'none' })
        $shownToast = $(if ($toast.Length -gt 0) { $toast } else { 'none' })
        $shownNights = $(if ($null -ne $nights) { [string]$nights } else { '?' })
        return [pscustomobject]@{ Result = 'done'; Alert = $(if ($alert.Length -gt 0) { $alert } else { $null }); Toast = $(if ($toast.Length -gt 0) { $toast } else { $null }); Nights = $nights; SummaryPath = $(if ($path.Length -gt 0) { $path } else { $null }); ExitCode = $exitCode; Error = $null; Line = "SUMMARY done alert=$shownAlert toast=$shownToast nights=$shownNights" }
    }
    if ($result -ceq 'refused') { return (New-LiveRunProbeSummaryError "summary refused ($reason)" $exitCode) }
    return (New-LiveRunProbeSummaryError "summary said '$result' $reason $detail (exit code $exitCode)" $exitCode)
}

function Invoke-LiveRunProbeSummary {
    # The call of `summary` after a probe run (ticket 7.11): -Run is the seam (param([string[]]$Arguments) -> { Lines; ExitCode; TimedOut; Stopped; Error }). The arguments are `summary --config <Tree>\tools\drift-probe.config.json
    # --runs <ReportRoot> --out <OutDir>` (the same config as `tonight`). It never throws: a seam that throws, or a seam that is missing, is an outcome with Result `error`. Returns the outcome of
    # Get-LiveRunProbeSummaryOutcome.
    param([scriptblock]$Run, [string]$Tree, [string]$ReportRoot, [string]$OutDir)
    try {
        if ($null -eq $Run) { throw 'there is no summary seam' }
        $process = & $Run @('summary', '--config', (Join-Path $Tree 'tools\drift-probe.config.json'), '--runs', $ReportRoot, '--out', $OutDir)
        return (Get-LiveRunProbeSummaryOutcome -Process $process)
    }
    catch { return (New-LiveRunProbeSummaryError "the summary seam threw: $($_.Exception.Message)" $null) }
}

function Invoke-LiveRunProbeCall {
    param([string]$Id, [string]$Tool, [string[]]$Arguments)
    $state = $script:LiveRunProbeStates[$Id]
    if (-not $script:LiveRunProbeTools.ContainsKey($Tool)) { throw "live-run: the probe has no tool '$Tool'" }
    $node = Get-Command node -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -eq $node) {
        return [pscustomobject]@{ Lines = @('live-run: node is not installed or is not on the path'); ExitCode = -1; TimedOut = $false; Stopped = $false; Error = 'node was not found' }
    }
    $script = Join-Path (Join-Path $state.Tree 'tools') $script:LiveRunProbeTools[$Tool]
    return (Invoke-LiveRunProcess -Path ([string]$node.Source) -Arguments (@($script) + @($Arguments | Where-Object { $null -ne $_ })) -WorkingDirectory $state.Tree -TimeoutMinutes $state.TimeoutMinutes -StopWhen (New-LiveRunPeekStop -InputWatch $state.InputWatch))
}

function New-LiveRunProbeRunner {
    # The seam -ProbeRunner of Invoke-LiveRunPipeline for the real run: a tool is `node <Tree>\tools\<tool>.mjs <arguments>` in a child process with -Tree as its folder, a time limit (-TimeoutMinutes) for each tool and the
    # stop at real input (-InputWatch), through Invoke-LiveRunProcess like a check. The children see MS_FOREGROUND_LOCK_OWNER of the pipeline (they inherit it). It returns the whole result of the process: the field
    # `result` of the JSON judges the item, never the exit code.
    param([string]$Tree, [double]$TimeoutMinutes = 30, $InputWatch = $null)
    $id = [Guid]::NewGuid().ToString('N')
    $script:LiveRunProbeStates[$id] = @{ Tree = $Tree; TimeoutMinutes = $TimeoutMinutes; InputWatch = $InputWatch }
    return [scriptblock]::Create("param([string]`$Tool, [string[]]`$Arguments) Invoke-LiveRunProbeCall -Id '$id' -Tool `$Tool -Arguments `$Arguments")
}

function Invoke-LiveRunProbeSummaryCall {
    param([string]$Id, [string[]]$Arguments)
    $state = $script:LiveRunProbeStates[$Id]
    $node = Get-Command node -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -eq $node) {
        return [pscustomobject]@{ Lines = @('live-run: node is not installed or is not on the path'); ExitCode = -1; TimedOut = $false; Stopped = $false; Error = 'node was not found' }
    }
    $script = Join-Path (Join-Path $state.Tree 'tools') $script:LiveRunProbeSummaryTool
    # The tree of a run that stopped before the build has no tool: no process starts and the answer says why.
    if (-not (Test-Path -LiteralPath $script -PathType Leaf)) {
        $text = "live-run: the summary tool is not in the tree of the run: $script"
        return [pscustomobject]@{ Lines = @($text); ExitCode = -1; TimedOut = $false; Stopped = $false; Error = $text }
    }
    # No -StopWhen: the run has ended, so a person's input does not matter, and `summary` takes no plan of the screen.
    return (Invoke-LiveRunProcess -Path ([string]$node.Source) -Arguments (@($script) + @($Arguments | Where-Object { $null -ne $_ })) -WorkingDirectory $state.Tree -TimeoutMinutes $state.TimeoutMinutes)
}

function New-LiveRunProbeSummaryRunner {
    # The seam -ProbeSummary of Invoke-LiveRunPipeline for the real run (ticket 7.11): `node <Tree>\tools\drift-probe-summary.mjs <arguments>` in a child process with -Tree as its folder and the limit -TimeoutMinutes
    # (one minute), through Invoke-LiveRunProcess, with no stop at real input. The environment variable MS_DRIFT_PROBE_TOAST_FILE is not set here: the real run shows the real toast, and only a test sets the variable.
    param([string]$Tree, [double]$TimeoutMinutes = $script:LiveRunProbeSummaryTimeoutMinutes)
    $id = [Guid]::NewGuid().ToString('N')
    $script:LiveRunProbeStates[$id] = @{ Tree = $Tree; TimeoutMinutes = $TimeoutMinutes }
    return [scriptblock]::Create("param([string[]]`$Arguments) Invoke-LiveRunProbeSummaryCall -Id '$id' -Arguments `$Arguments")
}
