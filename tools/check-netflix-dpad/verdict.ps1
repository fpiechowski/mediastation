if ($MyInvocation.InvocationName -ne '.') { throw 'verdict.ps1 is dot-sourced by tools/check-netflix-dpad.ps1 and tools/live-run.ps1; run one of them.' }

# The pure part of tools/check-netflix-dpad.ps1 (ticket 3.16): the rules that need no Netflix, so tools/check-dpad-verdict.ps1 runs them on artificial
# facts. Test-StepCovered, Find-StepExclusion, Get-DpadVerdict and Get-PassClaims decide the exit code (they moved here word for word, story 7.26);
# Get-MapExclusions reads the known red steps from tools/coverage-map.json (AD-22); Get-DpadStepResults gives the result of each step for its STEP line
# (a stop text gets its result and reason from Get-StopReason of the module, ticket 6.2). Get-MapItemExclusion is the one rule of the `excluded` field of a map item
# (ticket 6.7, AD-22): Get-MapExclusions reads it for this check, and tools/live-run.ps1 dot-sources this file to read it for the result of an item.

function Test-StepCovered {
    # Pure. Exclusion `e` covers step id `i` when they are equal, or `i` starts with `e` and either `e` ends with a letter or
    # the next character of `i` is one: `13` covers `13e`, `11g` covers `11g2`, `1` does not cover `13`. Names such as
    # setup, cleanup and end are no step and never covered.
    param([string]$Id, [string]$Exclusion)
    $pattern = '^\d+[a-z]?\d*$'
    if ($Id -cnotmatch $pattern -or $Exclusion -cnotmatch $pattern) { return $false }
    if ($Id -ceq $Exclusion) { return $true }
    if (-not $Id.StartsWith($Exclusion, [StringComparison]::Ordinal)) { return $false }
    return ($Exclusion -cmatch '[a-z]$') -or ([string]$Id[$Exclusion.Length] -cmatch '^[a-z]$')
}

function Find-StepExclusion {
    # Pure: the first entry of `$Excluded` that covers `$Id` and starts `$Message` with its `problem` (none: the whole step), or $null.
    # `watch-keys-r5:` and `watch-keys-next-late:` guard the account, so no entry covers them (DW-373).
    param([string]$Id, [object[]]$Excluded = @(), [string]$Message = '')
    if ($Message -cmatch '^watch-keys-(r5|next-late):') { return $null }
    foreach ($entry in $Excluded) { if ((Test-StepCovered -Id $Id -Exclusion ([string]$entry.step)) -and $Message.StartsWith([string]$entry.problem, [StringComparison]::Ordinal)) { return $entry } }
    return $null
}

function Get-DpadVerdict {
    # Pure: everything comes in as parameters, so tools/check-dpad-verdict.ps1 runs it without Netflix. `$Problems` are
    # records { step, message, abort }, `$Excluded` the entries of `Get-MapExclusions`, `$Entered` the ids of `Enter-Step`,
    # `$StoppedIn` the step where the run left through its catch ('' when it got to its end).
    param(
        [object[]]$Problems = @(),
        [object[]]$Excluded = @(),
        [string[]]$Entered = @(),
        [string]$StoppedIn = '',
        [string]$NotApplicable = '',
        [string]$NoGate = '',
        [string[]]$PromptGaps = @(),
        [string]$LoginGap = ''
    )
    $counted = New-Object System.Collections.Generic.List[string]
    $stepProblems = @{}
    $stepAborted = @{}
    foreach ($entry in $Excluded) { $stepProblems[[string]$entry.step] = New-Object System.Collections.Generic.List[string]; $stepAborted[[string]$entry.step] = $false }
    foreach ($problem in $Problems) {
        $exclusion = Find-StepExclusion -Id ([string]$problem.step) -Excluded $Excluded -Message ([string]$problem.message)
        if ($null -ne $exclusion) {
            $stepProblems[[string]$exclusion.step].Add([string]$problem.message)
            if ($problem.abort -eq $true) { $stepAborted[[string]$exclusion.step] = $true }
        }
        # A run aborted inside an excluded step still counts: the steps after it did not run.
        if ($null -eq $exclusion -or $problem.abort -eq $true) { $counted.Add(('[{0}] {1}' -f $problem.step, $problem.message)) }
    }

    $lines = New-Object System.Collections.Generic.List[string]
    $records = New-Object System.Collections.Generic.List[object]
    $labels = New-Object System.Collections.Generic.List[string]
    foreach ($entry in $Excluded) {
        $id = [string]$entry.step
        $label = '{0} {1} ({2})' -f $id, $entry.name, $entry.dw
        $labels.Add($label)
        $found = $stepProblems[$id]
        if ($StoppedIn.Length -gt 0 -and (Test-StepCovered -Id $StoppedIn -Exclusion $id) -and -not $stepAborted[$id]) { $found.Add('the run stopped in this step') }
        $ran = @($Entered | Where-Object { Test-StepCovered -Id $_ -Exclusion $id }).Count -gt 0
        if ($found.Count -gt 0) {
            $result = 'excluded'
            foreach ($message in $found) { $lines.Add(('excluded {0}: {1}' -f $label, $message)) }
        }
        elseif ($ran) { $result = 'excluded-passed'; $lines.Add(('excluded-passed {0}' -f $label)) }
        else { $result = 'not-run'; $lines.Add(('excluded {0}: did not run' -f $label)) }
        $records.Add([ordered]@{ step = $id; name = [string]$entry.name; dw = [string]$entry.dw; result = $result; problems = @($found) })
    }

    $gaps = @(@($NoGate) + @($PromptGaps) + @($LoginGap) | Where-Object { $_.Length -gt 0 })
    $others = if ($Excluded.Count -gt 0) { 'the other steps that are not excluded passed' } else { 'the other steps passed' }
    if ($counted.Count -gt 0) { $code = 1; $status = 'FAIL'; $headline = 'VERDICT FAIL ({0} problems)' -f $counted.Count; $reasons = @(@($NotApplicable) + $gaps | Where-Object { $_.Length -gt 0 }) }
    elseif ($NotApplicable.Length -gt 0) { $code = 2; $status = 'not applicable'; $headline = 'VERDICT not applicable: {0}' -f $NotApplicable; $reasons = @() }
    elseif ($gaps.Count -gt 0) { $code = 2; $status = 'not applicable'; $headline = 'VERDICT not applicable: {0}' -f $others; $reasons = $gaps }
    else { $code = 0; $status = 'PASS'; $headline = 'VERDICT PASS'; $reasons = @() }

    # Through New-Object: Windows PowerShell 5.1 throws "argument types do not match" on `[pscustomobject]@{ x = @($list) }`.
    return New-Object PSObject -Property ([ordered]@{
        code = $code
        status = $status
        headline = $headline
        counted = [string[]]$counted.ToArray()
        reasons = [string[]]@($reasons)
        excludedLines = [string[]]$lines.ToArray()
        excluded = [object[]]$records.ToArray()
        excludedNames = ($labels -join ', ')
    })
}

function Get-PassClaims {
    # Pure: the texts of the PASS claims { step, text } to keep. A claim goes when its step is excluded or holds an excluded
    # sub-step, so no verdict line claims an excluded step passed.
    param([object[]]$Claims = @(), [object[]]$Excluded = @())
    $kept = New-Object System.Collections.Generic.List[string]
    foreach ($claim in $Claims) {
        $touched = $false
        foreach ($entry in $Excluded) {
            if ((Test-StepCovered -Id ([string]$claim.step) -Exclusion ([string]$entry.step)) -or (Test-StepCovered -Id ([string]$entry.step) -Exclusion ([string]$claim.step))) { $touched = $true }
        }
        if (-not $touched) { $kept.Add([string]$claim.text) }
    }
    return [string[]]$kept.ToArray()
}

function Get-MapItemExclusion {
    # Pure (AD-22, ticket 6.7): the one rule of the `excluded` field of an item of the coverage map, for the check and for the live run script. `excluded` (`DW-<n>`)
    # names a known red step: the map owns the exclusion. It is allowed only on an item `<check>#<step>` with the status `live-only` or `gap`: on a `covered` item
    # it would hide the regression that the live run must show (AD-22: FAIL of a `covered` item is FAIL of the run), and `desktop:` items have no step. It excludes the whole step (DW-439).
    # Returns { Dw; Problem }: no `excluded` field is Dw '' and Problem ''; a field with a problem is Dw '' and the text of the problem (the caller stops on it or leaves the field out).
    param($Item)
    $none = { param([string]$Problem) return New-Object PSObject -Property ([ordered]@{ Dw = ''; Problem = $Problem }) }
    if ($null -eq $Item -or $null -eq $Item.PSObject.Properties['excluded']) { return (& $none '') }
    $dw = $Item.excluded
    if ($dw -isnot [string] -or $dw -cnotmatch '^DW-[0-9]+\z') { return (& $none 'excluded must be DW-<n>') }
    $status = $Item.PSObject.Properties['status']
    $id = $Item.PSObject.Properties['id']
    if ($null -eq $id -or $id.Value -isnot [string] -or $id.Value -cnotmatch '^check-[a-z0-9-]+#[0-9A-Za-z][0-9A-Za-z-]*\z' -or $null -eq $status -or ($status.Value -cne 'live-only' -and $status.Value -cne 'gap')) {
        return (& $none 'excluded is allowed only for a live-only or gap item of a check step')
    }
    return (New-Object PSObject -Property ([ordered]@{ Dw = $dw; Problem = '' }))
}

function Get-MapExclusions {
    # Pure (AD-22): the known red steps of a check, read from the text of tools/coverage-map.json. An item `<Check>#<step>` with an `excluded` field
    # (`DW-<n>`) excludes that whole numbered step of `$Steps`. Returns { entries, problems }: `entries` are { step, name, dw } in the order of the
    # items (`name` is the `id` of the item, so the verdict line points to the map) and `problems` are the texts of what is wrong, which the caller stops on.
    # An item of another check, and an item with no `excluded` field, is not read.
    param([string]$MapText, [string[]]$Steps = @(), [string]$Check = 'check-netflix-dpad')
    $entries = New-Object System.Collections.Generic.List[object]
    $problems = New-Object System.Collections.Generic.List[string]
    $map = $null
    try { $map = $MapText | ConvertFrom-Json } catch { $problems.Add('the map is not JSON: ' + $_.Exception.Message) }
    if ($null -ne $map) {
        foreach ($item in @($map.items)) {
            $id = [string]$item.id
            if (-not $id.StartsWith($Check + '#', [StringComparison]::Ordinal)) { continue }
            if ($null -eq $item.PSObject.Properties['excluded']) { continue }
            $step = $id.Substring($Check.Length + 1)
            if ($step -cnotmatch '^\d+\z' -or @($Steps) -cnotcontains $step) { $problems.Add("${id}: excluded needs a numbered step of `$Steps"); continue }
            $rule = Get-MapItemExclusion -Item $item
            if ($rule.Problem.Length -gt 0) { $problems.Add("${id}: $($rule.Problem)"); continue }
            $entries.Add([ordered]@{ step = $step; name = $id; dw = $rule.Dw })
        }
    }
    # Through New-Object: Windows PowerShell 5.1 throws "argument types do not match" on `[pscustomobject]@{ x = @($list) }`.
    return New-Object PSObject -Property ([ordered]@{ entries = [object[]]$entries.ToArray(); problems = [string[]]$problems.ToArray() })
}

function Get-PartialStepReason {
    # The reason of a part of a step that did not run (ticket 6.23, AD-22), '' when no reason fits and the step is FAIL. Pure.
    # Step 2 without a gate and step 15 with gaps of content (no progress-card, not a series, no intro button, no next-episode button) are content the account does
    # not give: no-content. Step 14 is no-content for the two texts of steps-14-watch-keys.ps1: no progress-card, and the R5 button. The player API that is missing,
    # an episode with no known duration, and a gap list that has one of these are facts of the run: FAIL. Step 15 that the call did not select is not-selected.
    # Step 17 with the gate shown twice is the behavior of the service (DW-113), not a lack of content: FAIL.
    param([string]$Step, [bool]$EpisodePrompts = $false, [string[]]$PromptGaps = @(), [string]$WatchKeysNotApplicable = '')
    switch ($Step) {
        '2' { return 'no-content' }
        '14' {
            if ($WatchKeysNotApplicable -ceq 'no progress-card' -or $WatchKeysNotApplicable -cmatch '^the player showed .+ \(t .+ s\), where OK goes to that button \(R5\)') { return 'no-content' }
            return ''
        }
        '15' {
            if (-not $EpisodePrompts) { return 'not-selected' }
            foreach ($gap in @($PromptGaps)) {
                if ($gap -cnotmatch '^(no progress-card, so no title starts|the title of the progress-card is not a series|no intro button in the first [0-9]+(\.[0-9]+)? s of the episode|no next-episode button near the end of the episode)\z') { return '' }
            }
            return 'no-content'
        }
        default { return '' }
    }
}

function Get-DpadStepResults {
    # Pure (AD-22): the result of each step of `$Steps` for its STEP line, from the facts of the run: step -> { result, reason }.
    # `$Problems` are records { step, message, abort }; the other facts are the ones the run keeps (`$enteredSteps`, `$script:stoppedIn`, ...).
    # For each step, the first rule that fits:
    #   -CouldNotRun: no result;
    #   a problem of the step (the same id; for a numbered step also a sub-step such as 13e): FAIL, whatever the map excludes (the STEP line does not know `excluded`);
    #   a problem that belongs to no step: FAIL for every step, so it does not vanish;
    #   the step the run stopped in with the text -NotApplicable: the result and reason of Get-StopReason for that text (ticket 6.2; the rule is in the module only);
    #   a numbered step that the run did not enter: no result;
    #   a part that did not run (ticket 6.23, AD-22; Get-PartialStepReason): 2 with -NoGate (reason no-content), 14 with -WatchKeysNotApplicable (no-content for no progress-card
    #   and for the R5 button, else FAIL), 15 with -PromptGaps (no-content when every gap is a content gap, FAIL when one is a fact of the run), 15 without -EpisodePrompts
    #   (reason not-selected: the call chose it), 17 with -LoginGap (FAIL: the service showed the gate twice, DW-113): NOT-APPLICABLE with that reason, or FAIL when it has none;
    #   else PASS (also setup, cleanup and end with no problem).
    # "No result" is a step with no key in the table: the caller prints it with Write-UnfinishedSteps (Write-DpadSteps), with the result that goes with the
    # reason of the stop text (or of -Reason with -CouldNotRun), and as FAIL when there is no reason (AD-22). -Reason is read by that caller, not here.
    param(
        [string[]]$Steps = @(),
        [object[]]$Problems = @(),
        [string[]]$Entered = @(),
        [string]$StoppedIn = '',
        [string]$NotApplicable = '',
        [string]$NoGate = '',
        [string]$WatchKeysNotApplicable = '',
        [bool]$EpisodePrompts = $false,
        [string[]]$PromptGaps = @(),
        [string]$LoginGap = '',
        [switch]$CouldNotRun,
        [string]$Reason = ''
    )
    $results = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    # A step id belongs to a numbered step when it is that step or one of its sub-steps; a name (setup, cleanup, end) only to itself.
    $belongs = { param([string]$Id, [string]$Step) if ($Step -cmatch '^\d+\z') { return (Test-StepCovered -Id $Id -Exclusion $Step) } return ($Id -ceq $Step) }
    $orphan = $false
    foreach ($problem in $Problems) {
        $own = $false
        foreach ($step in $Steps) { if (& $belongs ([string]$problem.step) $step) { $own = $true } }
        if (-not $own) { $orphan = $true }
    }
    foreach ($step in $Steps) {
        $numbered = $step -cmatch '^\d+\z'
        $failed = $orphan
        foreach ($problem in $Problems) { if (& $belongs ([string]$problem.step) $step) { $failed = $true } }
        $reached = @($Entered | Where-Object { & $belongs ([string]$_) $step }).Count -gt 0
        $stopped = $StoppedIn.Length -gt 0 -and $NotApplicable.Length -gt 0 -and (& $belongs $StoppedIn $step)
        $partial = ($step -ceq '2' -and $NoGate.Length -gt 0) -or ($step -ceq '14' -and $WatchKeysNotApplicable.Length -gt 0) -or ($step -ceq '15' -and (-not $EpisodePrompts -or @($PromptGaps).Count -gt 0)) -or ($step -ceq '17' -and $LoginGap.Length -gt 0)
        if ($CouldNotRun) { continue }
        elseif ($failed) { $result = 'FAIL'; $why = '' }
        elseif ($stopped) { $stop = Get-StopReason -Text $NotApplicable; $result = $stop.Result; $why = $stop.Reason }
        elseif ($numbered -and -not $reached) { continue }
        elseif ($partial) {
            # The reason of a part that did not run (ticket 6.23, AD-22): Get-PartialStepReason; a part with no reason that fits is FAIL.
            $why = Get-PartialStepReason -Step $step -EpisodePrompts $EpisodePrompts -PromptGaps $PromptGaps -WatchKeysNotApplicable $WatchKeysNotApplicable
            $result = if ($why.Length -gt 0) { Get-StepReasonResult -Reason $why } else { 'FAIL' }
        }
        else { $result = 'PASS'; $why = '' }
        $results[$step] = [pscustomobject]@{ result = $result; reason = $why }
    }
    return , $results
}
