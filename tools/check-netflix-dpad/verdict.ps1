if ($MyInvocation.InvocationName -ne '.') { throw 'verdict.ps1 is dot-sourced by tools/check-netflix-dpad.ps1; run that script.' }

# The pure part of tools/check-netflix-dpad.ps1 (ticket 3.16): the rules that need no Netflix, so tools/check-dpad-verdict.ps1 runs them on artificial
# facts. Test-StepCovered, Find-StepExclusion, Get-DpadVerdict and Get-PassClaims decide the exit code (they moved here word for word, story 7.26);
# Get-MapExclusions reads the known red steps from tools/coverage-map.json (AD-22); Get-DpadStepResults gives the result of each step for its STEP line
# (a stop text gets its result and reason from Get-StopReason of the module, ticket 6.2).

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
            $dw = [string]$item.excluded
            if ($step -cnotmatch '^\d+\z' -or @($Steps) -cnotcontains $step) { $problems.Add("${id}: excluded needs a numbered step of `$Steps"); continue }
            if ($dw -cnotmatch '^DW-\d+\z') { $problems.Add("${id}: excluded must be DW-<n>"); continue }
            $entries.Add([ordered]@{ step = $step; name = $id; dw = $dw })
        }
    }
    # Through New-Object: Windows PowerShell 5.1 throws "argument types do not match" on `[pscustomobject]@{ x = @($list) }`.
    return New-Object PSObject -Property ([ordered]@{ entries = [object[]]$entries.ToArray(); problems = [string[]]$problems.ToArray() })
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
    #   2 with -NoGate (reason no-profile), 14 with -WatchKeysNotApplicable, 15 with -PromptGaps and 17 with -LoginGap (reason busy), 15 without -EpisodePrompts
    #   (reason not-selected): NOT-APPLICABLE;
    #   else PASS (also setup, cleanup and end with no problem).
    # "No result" is a step with no key in the table: the caller prints it with Write-UnfinishedSteps (Write-DpadSteps), as COULD-NOT-RUN with the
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
            # The reason of a part that did not run (ticket 6.22): step 15 that the call did not select with -EpisodePrompts is not-selected (the call chose it);
            # step 2 without a profile gate is no-profile; the other parts (a content or time state the check does not choose) are busy.
            $result = 'NOT-APPLICABLE'
            $why = if ($step -ceq '2') { 'no-profile' } elseif ($step -ceq '15' -and -not $EpisodePrompts) { 'not-selected' } else { 'busy' }
        }
        else { $result = 'PASS'; $why = '' }
        $results[$step] = [pscustomobject]@{ result = $result; reason = $why }
    }
    return , $results
}
