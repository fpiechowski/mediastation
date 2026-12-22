if ($MyInvocation.InvocationName -ne '.') { throw 'plan.ps1 is dot-sourced by tools/live-run.ps1; run that script.' }

# The pure part of tools/live-run.ps1 (ticket 6.6, AD-21 and AD-22): how a live run picks its invocations from tools/coverage-map.json and how it
# judges each item from the STEP lines of the invocations in the `run` of that item. The functions run no process and read no file, so
# `tools/live-run.ps1 -SelfTest` runs every rule on artificial lines. The script that dot-sources this file has already imported
# tools/MediaStation.Checks.psm1: the STEP line format and its reasons have their one home there (Get-StepLineProblems).
#
# The rules, from AD-22:
#   - One run per call: an invocation is the text of a `run` (trimmed, ordinal). Items that name the same text share one run of the check.
#   - A run of a check never starts again for a result: a retry by reason is the Lead's decision (AD-21), not this script's.
#   - Only the STEP lines of the invocations of the `run` of an item judge it. The exit code of a check is not read.
#   - A reason is required (AD-22, "Powod obowiazkowy"): NOT-APPLICABLE and COULD-NOT-RUN with no reason is `fail no-reason`.
#   - A line that the module rejects is `fail bad-step-line`; a `run` that the parser cannot split is `fail bad-run` (ticket 6.6; AD-22 knows only
#     no-step-line and no-reason, so the Epic Lead passes these two to the architect).
#   - A step that the invocation of the item did not select (`not-selected`) is `fail not-selected`: the map names a call that cannot give the step.
#   - The result of an item with a list of `run` is the worst of its invocations: fail > could-not-run > excluded > not-applicable > pass.
#   - The field `excluded` (`DW-<n>`) of an item is the known red step (ticket 6.7, AD-22: the map is the one owner of the exclusion). Its rule is Get-MapItemExclusion of
#     tools/check-netflix-dpad/verdict.ps1, which the script dot-sources before this file is used. Only a clean line `FAIL` of the step (result fail, no reason) of an
#     invocation in the `run` of the item becomes `excluded`, with the reason `DW-<n>`. A fail with a reason (no-reason, bad-step-line, not-selected, bad-run) is an error of the check or
#     of the map and stays `fail`; PASS stays `pass`; the other results stay as they are. A field with a problem (bad format, a `covered` item, a `desktop:` item) is not applied.

# Test only: one rule of this file turned wrong, to prove that its case turns red (`-BreakRule` of tools/live-run.ps1): no-reason, worst-of-list, not-selected, excluded, call-limit-evidence (the evidence of a step with no STEP line does not name the limit of the call).
$script:LiveRunBrokenRule = ''
$script:LiveRunRank = @{ 'fail' = 4; 'could-not-run' = 3; 'excluded' = 2; 'not-applicable' = 1; 'pass' = 0 }

function ConvertTo-LiveRunInvocation {
    # Pure. Splits the text of a `run` into a script path and constant arguments with the PowerShell parser; it never runs the text.
    # Ok only for one command: a path `tools/<name>.ps1` and then parameters, or constants with no white space and no quote. A variable, a
    # sub-expression, a list, a pipe, a second statement, a redirection and an operator are a problem. Returns Ok, Key (the trimmed text), Script,
    # Tokens (the arguments, in order) and Problem ('' when Ok).
    param([string]$Run = '')
    $text = $Run.Trim()
    $bad = { param([string]$Why) return [pscustomobject]@{ Ok = $false; Key = $text; Script = ''; Tokens = @(); Problem = $Why } }
    if ($text.Length -eq 0) { return (& $bad 'the run text is empty') }
    $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseInput($text, [ref]$null, [ref]$errors)
    if ($errors.Count -gt 0) { return (& $bad "the run text does not parse: $($errors[0].Message)") }
    if ($null -ne $ast.ParamBlock -or $null -ne $ast.BeginBlock -or $null -ne $ast.ProcessBlock -or $null -ne $ast.DynamicParamBlock -or $null -eq $ast.EndBlock) { return (& $bad 'the run text is not one plain command') }
    if ($ast.EndBlock.Statements.Count -ne 1) { return (& $bad "the run text has $($ast.EndBlock.Statements.Count) statements, expected 1") }
    $statement = $ast.EndBlock.Statements[0]
    if ($statement -isnot [System.Management.Automation.Language.PipelineAst]) { return (& $bad 'the run text is not a command') }
    if ($statement.PipelineElements.Count -ne 1) { return (& $bad 'the run text has a pipe') }
    $command = $statement.PipelineElements[0]
    if ($command -isnot [System.Management.Automation.Language.CommandAst]) { return (& $bad 'the run text is not a command') }
    if ($command.Redirections.Count -gt 0) { return (& $bad 'the run text has a redirection') }
    if ($command.InvocationOperator -ne [System.Management.Automation.Language.TokenKind]::Unknown) { return (& $bad 'the run text has a call operator') }
    $elements = @($command.CommandElements)
    $first = $elements[0]
    if ($first -isnot [System.Management.Automation.Language.StringConstantExpressionAst] -or $first.Extent.Text -cne $first.Value -or $first.Value -cnotmatch '^tools/[A-Za-z0-9][A-Za-z0-9._-]*\.ps1\z') {
        return (& $bad 'the run text does not start with a script path tools/<name>.ps1')
    }
    $tokens = New-Object System.Collections.Generic.List[string]
    for ($i = 1; $i -lt $elements.Count; $i++) {
        $element = $elements[$i]
        $token = $null
        if ($element -is [System.Management.Automation.Language.CommandParameterAst]) {
            if ($null -ne $element.Argument -and $element.Argument -isnot [System.Management.Automation.Language.ConstantExpressionAst]) { return (& $bad "the argument of -$($element.ParameterName) is not a constant") }
            $token = $element.Extent.Text
        }
        elseif ($element -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $token = [string]$element.Value }
        elseif ($element -is [System.Management.Automation.Language.ConstantExpressionAst]) { $token = $element.Extent.Text }
        else { return (& $bad "the argument '$($element.Extent.Text)' is not a constant") }
        if ($token.Length -eq 0 -or $token -match '[\s''"`]') { return (& $bad "the argument '$token' is empty or has white space or a quote") }
        $tokens.Add($token)
    }
    return [pscustomobject]@{ Ok = $true; Key = $text; Script = [string]$first.Value; Tokens = $tokens.ToArray(); Problem = '' }
}

function Get-LiveRunTexts {
    # Pure. The `run` texts of an item of the map, as a list (the map allows a text or a list), trimmed, empty ones left out.
    param($Item)
    return @(@($Item.run) | ForEach-Object { if ($null -ne $_) { ([string]$_).Trim() } } | Where-Object { $_.Length -gt 0 })
}

function Get-LiveRunPlan {
    # Pure. The invocations of a live run, in the order of the map: the first appearance of a `run` text over the items and over the elements of a list
    # decides its place. Only an item with status `live-only` or `gap` puts an invocation in the plan; a `covered` item never does. `desktop:*` items are not
    # checks (ticket 6.15 reads their L5 sources). An invocation whose items all have `needsPerson` does not run (SkipReason needs-person); one whose
    # text the parser cannot split does not run either (SkipReason bad-run). The L5 calls come first (Kind `l5-dotnet`, `l5-cases`; l5.ps1); the invocations of checks have Kind `check`. -ExtraArguments: the rows { script, add[] } of tools/live-run.config.json;
    # an argument of `add` that the invocation has already (by parameter name) is not added a second time. The key of the invocation stays the map text.
    param([object[]]$Items = @(), [object[]]$ExtraArguments = @())
    $byKey = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    $order = New-Object System.Collections.Generic.List[object]
    foreach ($item in $Items) {
        $id = [string]$item.id
        # An item `desktop:` is not a check: its source is one of the two L5 calls, added below (ticket 6.15).
        if ($id.StartsWith('desktop:', [StringComparison]::Ordinal)) { continue }
        if ([string]$item.status -cne 'live-only' -and [string]$item.status -cne 'gap') { continue }
        foreach ($text in @(Get-LiveRunTexts -Item $item)) {
            $entry = $null
            if (-not $byKey.TryGetValue($text, [ref]$entry)) {
                $parsed = ConvertTo-LiveRunInvocation -Run $text
                $entry = [pscustomobject]@{
                    Key = $text; Kind = 'check'; Slot = $text; L5Kind = ''; Script = $parsed.Script; Tokens = $parsed.Tokens; Arguments = $parsed.Tokens; Problem = $parsed.Problem
                    ItemIds = (New-Object System.Collections.Generic.List[string]); Persons = 0; Others = 0; Runs = $false; SkipReason = ''
                }
                $byKey.Add($text, $entry)
                $order.Add($entry)
            }
            $entry.ItemIds.Add($id)
            if ($true -eq $item.needsPerson) { $entry.Persons++ } else { $entry.Others++ }
        }
    }
    foreach ($entry in $order) {
        if ($entry.Problem.Length -gt 0) { $entry.SkipReason = 'bad-run'; continue }
        if ($entry.Others -eq 0) { $entry.SkipReason = 'needs-person'; continue }
        $entry.Runs = $true
        $arguments = New-Object System.Collections.Generic.List[string]
        foreach ($token in $entry.Tokens) { $arguments.Add($token) }
        foreach ($row in $ExtraArguments) {
            if ([string]$row.script -cne $entry.Script) { continue }
            foreach ($add in @($row.add)) {
                if ([string]::IsNullOrWhiteSpace([string]$add)) { continue }
                $name = (([string]$add) -split ':', 2)[0]
                $present = @($arguments | Where-Object { (($_ -split ':', 2)[0]) -ieq $name }).Count -gt 0
                if (-not $present) { $arguments.Add([string]$add) }
            }
        }
        $entry.Arguments = $arguments.ToArray()
    }
    # The L5 calls (ticket 6.15, AD-22): one for the items `desktop:<class>` (`dotnet`) and one for the items `desktop:check-checks-module#<case>` (`cases`), each only when the map has an item of its source.
    # They go first (Design Notes 4): the desktop is clean before the checks leave their windows behind, and the Notepad tests lose the foreground to no check. The key is the `run` text that the items of the
    # source must have; the call itself is fixed (Get-LiveRunL5Command), never parsed from the map. The Slot (`l5:<key>`) keeps its stop and its lines apart from a check with the same text.
    $l5Calls = New-Object System.Collections.Generic.List[object]
    foreach ($l5Kind in @('dotnet', 'cases')) {
        $ids = @($Items | Where-Object { (Get-LiveRunL5Kind -Item $_) -ceq $l5Kind } | ForEach-Object { [string]$_.id })
        if ($ids.Count -eq 0) { continue }
        $expected = Get-LiveRunL5ExpectedRun -Kind $l5Kind
        $l5Calls.Add([pscustomobject]@{
                Key = $expected; Kind = "l5-$l5Kind"; Slot = "l5:$expected"; L5Kind = $l5Kind; Script = ''; Tokens = @(); Arguments = @(); Problem = ''
                ItemIds = (New-Object System.Collections.Generic.List[string]); Persons = 0; Others = $ids.Count; Runs = $true; SkipReason = ''
            })
        foreach ($id in $ids) { $l5Calls[$l5Calls.Count - 1].ItemIds.Add($id) }
    }
    $all = New-Object System.Collections.Generic.List[object]
    foreach ($call in $l5Calls) { $all.Add($call) }
    foreach ($entry in $order) { $all.Add($entry) }
    $runCount = @($all | Where-Object { $_.Runs }).Count
    $badCount = @($all | Where-Object { $_.SkipReason -ceq 'bad-run' }).Count
    return [pscustomobject]@{ Invocations = $all.ToArray(); Count = $all.Count; Run = $runCount; Skip = $all.Count - $runCount - $badCount; Bad = $badCount; L5 = $l5Calls.Count }
}

function New-LiveRunVerdict {
    param([string]$Result, [string]$Reason = '', [string]$Evidence = '', [string]$State = 'line')
    return [pscustomobject]@{ Result = $Result; Reason = $Reason; Evidence = $Evidence; State = $State }
}

function Format-LiveRunCallLimitNote {
    # Pure (ticket backlog-39, AD-22 "Limit wywolania"). The line `live-run: ...` that Invoke-LiveRunProcess (start.ps1) adds to the lines of a call that the time limit stopped; -Minutes is the limit. It never starts with `STEP`.
    # This is the one home of its text: the runner writes it with this function and Get-LiveRunCallLimitText reads it with the pattern of the same text.
    param([double]$Minutes)
    return ('live-run: the call passed its time limit of {0} min; its process tree was stopped' -f $Minutes.ToString('0.####', [System.Globalization.CultureInfo]::InvariantCulture))
}

function Get-LiveRunCallLimitText {
    # Pure (ticket backlog-39, REQ-03). From the lines of an invocation: ` (the call passed its time limit of <m> min)` when a line is the note of Format-LiveRunCallLimitNote (the last one decides), else ''. The evidence of a step
    # that has no STEP line gets this text, so a person sees that the limit, not the check, ended the call. -BreakRule call-limit-evidence: the text is always empty.
    param([string[]]$Lines = @())
    if ($script:LiveRunBrokenRule -ceq 'call-limit-evidence') { return '' }
    $minutes = ''
    foreach ($line in $Lines) {
        if ($null -eq $line) { continue }
        $match = [regex]::Match($line, '^live-run: the call passed its time limit of ([0-9]+(?:\.[0-9]+)?) min; its process tree was stopped$')
        if ($match.Success) { $minutes = $match.Groups[1].Value }
    }
    if ($minutes.Length -eq 0) { return '' }
    return " (the call passed its time limit of $minutes min)"
}

function Get-LiveRunStepVerdict {
    # Pure. The verdict of ONE invocation for ONE step, from the lines that invocation printed. State: `line` (a verdict), `absent` (no STEP line of the
    # step: could-not-run no-step-line) or `ignored` (a not-selected line of an invocation that is not in the `run` of the item: no verdict, -InItemRun $false).
    # Only the lines `STEP <step> ...` count; the other lines and the lines of other steps are not read. -Key names the invocation in the evidence.
    param([string[]]$Lines = @(), [string]$Step, [bool]$InItemRun = $true, [string]$Key = '')
    $mine = New-Object System.Collections.Generic.List[string]
    foreach ($line in $Lines) {
        if ($null -eq $line -or -not $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { continue }
        $head = [regex]::Match($line, '^STEP ([^ ]+)')
        if ($head.Success -and $head.Groups[1].Value -ceq $Step) { $mine.Add($line) }
    }
    if ($mine.Count -eq 0) { return (New-LiveRunVerdict -Result 'could-not-run' -Reason 'no-step-line' -Evidence ("${Key}: no STEP $Step line" + (Get-LiveRunCallLimitText -Lines $Lines)) -State 'absent') }
    $evidence = "${Key}: $($mine[0])"
    if ($mine.Count -gt 1) { return (New-LiveRunVerdict -Result 'fail' -Reason 'bad-step-line' -Evidence "${Key}: $($mine.Count) STEP lines of step $Step, expected 1") }
    $line = $mine[0]
    $match = [regex]::Match($line, '^STEP ([^ ]*) ([^ ]*)(?: ([^ ]+))?$')
    if (-not $match.Success) { return (New-LiveRunVerdict -Result 'fail' -Reason 'bad-step-line' -Evidence $evidence) }
    $result = $match.Groups[2].Value
    $reason = $match.Groups[3].Value
    # An empty reason with NOT-APPLICABLE or COULD-NOT-RUN is the rule "reason required" (AD-22): not a bad line, a line that says nothing about why.
    if ($reason.Length -eq 0 -and ($result -ceq 'NOT-APPLICABLE' -or $result -ceq 'COULD-NOT-RUN')) {
        if ($script:LiveRunBrokenRule -ceq 'no-reason') { return (New-LiveRunVerdict -Result $result.ToLowerInvariant() -Evidence $evidence) }
        return (New-LiveRunVerdict -Result 'fail' -Reason 'no-reason' -Evidence $evidence)
    }
    # The module owns the result of each reason and the list of reasons (Get-StepLineProblems); this file keeps no copy of them.
    $problems = @(Get-StepLineProblems -Lines @($line) -Steps @($Step))
    if ($problems.Count -gt 0) { return (New-LiveRunVerdict -Result 'fail' -Reason 'bad-step-line' -Evidence "${evidence} ($($problems[0]))") }
    if ($reason -ceq 'not-selected') {
        if (-not $InItemRun) { return (New-LiveRunVerdict -Result '' -Evidence $evidence -State 'ignored') }
        if ($script:LiveRunBrokenRule -ceq 'not-selected') { return (New-LiveRunVerdict -Result 'not-applicable' -Reason $reason -Evidence $evidence) }
        return (New-LiveRunVerdict -Result 'fail' -Reason 'not-selected' -Evidence $evidence)
    }
    return (New-LiveRunVerdict -Result $result.ToLowerInvariant() -Reason $reason -Evidence $evidence)
}

function Get-LiveRunWorst {
    # Pure. The worst verdict of a list: fail > could-not-run > excluded > not-applicable > pass. On a tie the first one wins, so the reason and the evidence
    # are those of the first invocation of the list.
    param([object[]]$Verdicts = @())
    if ($Verdicts.Count -eq 0) { return $null }
    if ($script:LiveRunBrokenRule -ceq 'worst-of-list') { return $Verdicts[0] }
    $best = $Verdicts[0]
    foreach ($verdict in $Verdicts) { if ($script:LiveRunRank[[string]$verdict.Result] -gt $script:LiveRunRank[[string]$best.Result]) { $best = $verdict } }
    return $best
}

function ConvertTo-LiveRunExcluded {
    # Pure (ticket 6.7). The verdict of one invocation for an item with a good `excluded` field (-Dw is `DW-<n>`): a clean line FAIL of the step (state `line`, result fail,
    # no reason) is `excluded` with the reason -Dw; the evidence keeps the line and names the entry. Every other verdict is returned as it is: an error of the check or of the map
    # (a fail with a reason) is never a known red step (the safe direction of AD-22).
    param($Verdict, [string]$Dw)
    if ($script:LiveRunBrokenRule -ceq 'excluded' -or $Dw.Length -eq 0) { return $Verdict }
    if ($Verdict.State -cne 'line' -or $Verdict.Result -cne 'fail' -or $Verdict.Reason.Length -gt 0) { return $Verdict }
    return (New-LiveRunVerdict -Result 'excluded' -Reason $Dw -Evidence "$($Verdict.Evidence) (excluded $Dw)")
}

function New-LiveRunStoppedVerdict {
    # Pure (ticket 6.11, AD-21). The verdict of ONE invocation that the run stopped: `could-not-run` with the reason of the stop (`busy`, `locked` or `user-returned`), State `stopped`. -Stop is
    # { Reason; Ran; Cause; Gate }. An invocation that did not run has the evidence `<key>: not run, the run stopped (<reason>)`, with ` at <cause>` when Cause (the key of the invocation that
    # saw the input or whose watch could not be read) is set; one that ran and saw real input during its run (Ran, `user-returned`) has
    # `<key>: real input during the invocation (<reason>)`; one that ran with a hook that could not be read (Ran, another reason) has `<key>: the input of the invocation could not be watched
    # (<reason>)`. No line is read for a stopped invocation, so a `FAIL` line of it never shows. Ticket 6.16: a stop object with a `Gate` (the text of a cause that is not a stop of the run,
    # such as `the gate mutex <name> was held past <m> min`) that did not run has the evidence `<key>: not run, <Gate> (<reason>)`.
    param([string]$Key, $Stop)
    $reason = [string]$Stop.Reason
    $where = if ([string]$Stop.Cause -ne '') { " at $($Stop.Cause)" } else { '' }
    $gate = [string]$Stop.Gate
    $evidence = if ($true -ne $Stop.Ran -and $gate -ne '') { "${Key}: not run, $gate ($reason)" } elseif ($true -ne $Stop.Ran) { "${Key}: not run, the run stopped ($reason)$where" } elseif ($reason -ceq 'user-returned') { "${Key}: real input during the invocation ($reason)" } else { "${Key}: the input of the invocation could not be watched ($reason)" }
    return (New-LiveRunVerdict -Result 'could-not-run' -Reason $reason -Evidence $evidence -State 'stopped')
}

function New-LiveRunItemResult {
    param($Item, $Verdict)
    return [pscustomobject]@{ Id = [string]$Item.id; MapStatus = [string]$Item.status; Result = $Verdict.Result; Reason = $Verdict.Reason; Evidence = $Verdict.Evidence }
}

function Get-LiveRunItemResults {
    # Pure. The result of each item of the map that belongs to the run, in the order of the map. -Output: a dictionary, invocation key -> the lines that
    # invocation printed (an invocation that did not run has no key). The `status` of an item is never changed: it goes out as MapStatus.
    # -Stopped (ticket 6.11): a dictionary, invocation key -> { Reason; Ran }, for the invocations that the run stopped (the result of the idle check or the real input of a person). Each item
    # that belongs to such an invocation (with a `run` and without) gets `could-not-run` with that reason from New-LiveRunStoppedVerdict; no line of the invocation is read. Without it nothing changes.
    #   - `desktop:*` items have no result here: their source is L5 (Get-LiveRunDesktopResults of l5.ps1, ticket 6.15). Only the invocations of Kind `check` are read.
    #   - `needsPerson`: not-applicable needs-person, whatever the lines say.
    #   - an item with `run`: the worst verdict of the invocations of its `run` list (InItemRun); an invocation that is not in the plan (a `covered` item whose
    #     call no live-only item names) or did not run adds no verdict; a bad run is `fail bad-run`. No verdict at all: no result.
    #   - an item with no `run` (a `covered` item): the worst of the lines of the invocations of its check (`tools/<check>.ps1`, the check of the id); a
    #     not-selected line is left out; with no line at all: could-not-run no-step-line. A check with no invocation in the plan: no result.
    param([object[]]$Items = @(), $Plan, [System.Collections.IDictionary]$Output, [System.Collections.IDictionary]$Stopped = $null)
    # Ordinal, like the plan: two texts that differ only in case are two invocations (a PowerShell hashtable would join them).
    $byKey = New-Object 'System.Collections.Generic.Dictionary[string,object]' ([System.StringComparer]::Ordinal)
    foreach ($invocation in $Plan.Invocations) { if ($invocation.Kind -ceq 'check') { $byKey[$invocation.Key] = $invocation } }
    $results = New-Object System.Collections.Generic.List[object]
    foreach ($item in $Items) {
        $id = [string]$item.id
        if ($id.StartsWith('desktop:', [StringComparison]::Ordinal)) { continue }
        $hash = $id.IndexOf('#')
        $check = if ($hash -ge 0) { $id.Substring(0, $hash) } else { $id }
        $step = if ($hash -ge 0) { $id.Substring($hash + 1) } else { '' }
        if ($true -eq $item.needsPerson) {
            $results.Add((New-LiveRunItemResult -Item $item -Verdict (New-LiveRunVerdict -Result 'not-applicable' -Reason 'needs-person' -Evidence 'map: needsPerson')))
            continue
        }
        $texts = @(Get-LiveRunTexts -Item $item)
        # The known red step of the map (ticket 6.7): a field with a problem gives no Dw, so it is not applied.
        $exclusion = Get-MapItemExclusion -Item $item
        $verdicts = New-Object System.Collections.Generic.List[object]
        if ($texts.Count -gt 0) {
            foreach ($text in $texts) {
                if (-not $byKey.ContainsKey($text)) { continue }
                $invocation = $byKey[$text]
                if ($invocation.SkipReason -ceq 'bad-run') { $verdicts.Add((New-LiveRunVerdict -Result 'fail' -Reason 'bad-run' -Evidence "${text}: $($invocation.Problem)")); continue }
                if (-not $invocation.Runs) { continue }
                if ($null -ne $Stopped -and $Stopped.Contains($text)) { $verdicts.Add((New-LiveRunStoppedVerdict -Key $text -Stop $Stopped[$text])); continue }
                $lines = if ($Output.Contains($text)) { @($Output[$text]) } else { @() }
                $verdicts.Add((ConvertTo-LiveRunExcluded -Verdict (Get-LiveRunStepVerdict -Lines $lines -Step $step -InItemRun $true -Key $text) -Dw $exclusion.Dw))
            }
        }
        else {
            $seen = $false
            $seenLines = New-Object System.Collections.Generic.List[string]
            foreach ($invocation in $Plan.Invocations) {
                if ($invocation.Kind -cne 'check' -or -not $invocation.Runs -or $invocation.Script -cne "tools/$check.ps1") { continue }
                if ($null -ne $Stopped -and $Stopped.Contains($invocation.Key)) { $verdicts.Add((New-LiveRunStoppedVerdict -Key $invocation.Key -Stop $Stopped[$invocation.Key])); $seen = $true; continue }
                $lines = if ($Output.Contains($invocation.Key)) { @($Output[$invocation.Key]) } else { @() }
                foreach ($seenLine in $lines) { $seenLines.Add([string]$seenLine) }
                $verdict = Get-LiveRunStepVerdict -Lines $lines -Step $step -InItemRun $false -Key $invocation.Key
                if ($verdict.State -ceq 'line') { $verdicts.Add($verdict) }
                $seen = $true
            }
            if ($seen -and $verdicts.Count -eq 0) { $verdicts.Add((New-LiveRunVerdict -Result 'could-not-run' -Reason 'no-step-line' -Evidence ("tools/${check}.ps1: no STEP $step line" + (Get-LiveRunCallLimitText -Lines $seenLines.ToArray())) -State 'absent')) }
        }
        $worst = Get-LiveRunWorst -Verdicts $verdicts.ToArray()
        if ($null -ne $worst) { $results.Add((New-LiveRunItemResult -Item $item -Verdict $worst)) }
    }
    return $results.ToArray()
}
