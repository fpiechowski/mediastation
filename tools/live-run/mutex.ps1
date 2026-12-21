if ($MyInvocation.InvocationName -ne '.') { throw 'mutex.ps1 is dot-sourced by tools/live-run.ps1; run that script.' }

# The gate mutex part of tools/live-run.ps1 (ticket 6.16, AD-21 step 5, "Done when" 6 of epic-zywy-bieg-raz-na-epike): the L5 calls of the run use the same files as the gate of a Lead
# (tools/run-gates.ps1: the Desktop tests and the desktop cases of check-checks-module), so the run holds the named mutex of the gate while they run. This file keeps the functions
# that take and give back the mutex; the place and the order of the calls are in Invoke-LiveRunPipeline (tools/live-run/report.ps1).
#
# The rules:
#   - The wait rule is a copy of that of Get-GateMutex (tools/run-gates.ps1, which this ticket does not change; only the name is read from it, by Get-LiveRunGateMutexNameOfGate): `WaitOne(0)`; when the mutex is held, one line `waiting for <name>: ...`
#     and `WaitOne(<limit in ms>)`; an AbandonedMutexException means taken (a holder that ended without releasing it), with one `info:` line. Ticket 6.17 (DW-518, DW-519): the wait for the limit is a loop of slices of at most 1 s
#     (the script can be stopped while it waits, `Slices`), with the same result; Get-LiveRunMutexRuleProblems reads the syntax tree of both functions and says whether they follow the one rule (the self-test runs it on
#     Get-GateMutex and on Enter-LiveRunGateMutex), so a change of the gate that the copy does not follow is a red case. The text of the line of the gate ("another gate run holds it") is not changed here: it goes with entry 21.
#   - The mutex belongs to the thread that took it: the pipeline takes it and gives it back in one call, on one thread.
#   - A mutex that cannot be made (for example another kind of object has the name) is not held and has an `Error`: the pipeline treats it as a mutex that is busy (the safe direction).
#   - The name is a parameter of the pipeline. $script:LiveRunGateMutexName is the real name, which the real run of tools/live-run/start.ps1 passes; no test takes it (the gate that runs the self-test holds it).
#   - Test only (-SelfTest with -BreakRule): `gate-mutex` makes Enter report a held mutex without taking one; `gate-mutex-release` makes Exit leave the mutex taken.

$script:LiveRunGateMutexName = 'Local\MediaStation.Gate'
# -BreakRule gate-mutex-release keeps the mutex objects here, so that the garbage collector does not close a handle that the case expects to stay taken.
$script:LiveRunLeakedMutexes = New-Object System.Collections.Generic.List[object]

function Test-LiveRunRealGateMutexName {
    # $true when -Name is the real gate mutex: `Local\MediaStation.Gate` in any case, or the same name with no prefix (a name with no prefix is a name of the session, like `Local\`), with spaces cut off.
    # A test never takes or waits for it (the gate that runs the self-test holds it).
    param([string]$Name)
    $real = $script:LiveRunGateMutexName
    $short = $real -replace '^Local\\', ''
    $trimmed = ([string]$Name).Trim()
    return ($trimmed -ieq $real -or $trimmed -ieq $short)
}

function Get-LiveRunGateMutexNameOfGate {
    # The default value of the parameter -MutexName of tools/run-gates.ps1, read from its syntax tree (the file is not run and not changed). '' when the file or the parameter is not found.
    param([string]$Path)
    $tokens = $null
    $errors = $null
    $tree = [System.Management.Automation.Language.Parser]::ParseFile($Path, [ref]$tokens, [ref]$errors)
    if ($null -eq $tree -or $null -eq $tree.ParamBlock) { return '' }
    foreach ($parameter in $tree.ParamBlock.Parameters) {
        if ($parameter.Name.VariablePath.UserPath -ceq 'MutexName' -and $parameter.DefaultValue -is [System.Management.Automation.Language.StringConstantExpressionAst]) { return [string]$parameter.DefaultValue.Value }
    }
    return ''
}

function Get-LiveRunFunctionAst {
    # The syntax tree of the function -Name in the file -Path (the file is parsed, not run), or $null when the file or the function is not found.
    param([string]$Path, [string]$Name)
    $tokens = $null
    $errors = $null
    $tree = [System.Management.Automation.Language.Parser]::ParseFile($Path, [ref]$tokens, [ref]$errors)
    if ($null -eq $tree) { return $null }
    $found = @($tree.FindAll({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -ceq $Name }, $true))
    if ($found.Count -eq 0) { return $null }
    return $found[0]
}

function Get-LiveRunMutexRuleProblems {
    # Pure (ticket 6.17, DW-519). The problems of the wait rule of the gate mutex in a function (-Ast: the syntax tree of Get-GateMutex of tools/run-gates.ps1 or of Enter-LiveRunGateMutex), as a list of texts; empty
    # when the function follows the rule: a `WaitOne(0)` and a later `WaitOne` of a limit, each in a `try` whose `catch` has the type AbandonedMutexException (a holder that ended without releasing the mutex is
    # taken), and the line `waiting for {0}: `. The text after the colon is not read: the live run says "another gate run or live run holds it" and the gate says "another gate run holds it" (DW-519, the text of the gate is entry 21).
    param($Ast)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $Ast) { $problems.Add('the function is not found'); return $problems.ToArray() }
    $calls = @($Ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.InvokeMemberExpressionAst] -and $node.Member -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $node.Member.Value -ceq 'WaitOne' }, $true))
    $guarded = {
        param($call)
        # The nearest `try` whose body holds the call and whose catch types name AbandonedMutexException.
        for ($parent = $call.Parent; $null -ne $parent; $parent = $parent.Parent) {
            if ($parent -isnot [System.Management.Automation.Language.TryStatementAst]) { continue }
            if ($call.Extent.StartOffset -lt $parent.Body.Extent.StartOffset -or $call.Extent.EndOffset -gt $parent.Body.Extent.EndOffset) { continue }
            foreach ($clause in $parent.CatchClauses) { foreach ($type in $clause.CatchTypes) { if ($type.TypeName.FullName -clike '*AbandonedMutexException') { return $true } } }
        }
        return $false
    }
    $zero = @($calls | Where-Object { $_.Arguments.Count -eq 1 -and $_.Arguments[0] -is [System.Management.Automation.Language.ConstantExpressionAst] -and [string]$_.Arguments[0].Value -ceq '0' })
    $limited = @($calls | Where-Object { -not ($_.Arguments.Count -eq 1 -and $_.Arguments[0] -is [System.Management.Automation.Language.ConstantExpressionAst] -and [string]$_.Arguments[0].Value -ceq '0') })
    if ($zero.Count -eq 0) { $problems.Add('no WaitOne(0): the first try must not wait') }
    elseif (@($zero | Where-Object { -not (& $guarded $_) }).Count -gt 0) { $problems.Add('WaitOne(0) is not in a try with a catch of AbandonedMutexException') }
    if ($limited.Count -eq 0) { $problems.Add('no WaitOne of a limit after the first try') }
    elseif (@($limited | Where-Object { -not (& $guarded $_) }).Count -gt 0) { $problems.Add('the WaitOne of the limit is not in a try with a catch of AbandonedMutexException') }
    $texts = @($Ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.StringConstantExpressionAst] -and $node.Value.Contains('waiting for {0}: ') }, $true))
    if ($texts.Count -eq 0) { $problems.Add('no line "waiting for {0}: ..."') }
    return $problems.ToArray()
}

function Enter-LiveRunGateMutex {
    # Takes the mutex -Name with the wait rule of the gate (see above). Returns Mutex (the object, $null when none was made), Held, Waited (the first try did not take it), Abandoned (taken from a holder that
    # ended without releasing it), WaitedS (seconds from the start of the call) and Error ('' or the text of a failure to make the mutex or to wait for it). Writes the `waiting for` and `info:` lines.
    # Ticket 6.17 (DW-518): the wait is a loop of slices of at most 1000 ms up to the limit, so that the script can be stopped (Ctrl+C) while it waits; `Slices` counts them. The result is the one of a single wait:
    # an AbandonedMutexException in any slice is taken, and the line `waiting for` is written once.
    param([string]$Name, [double]$WaitMinutes)
    $handle = [pscustomobject]@{ Mutex = $null; Held = $false; Waited = $false; Abandoned = $false; WaitedS = 0.0; Slices = 0; Error = '' }
    # -BreakRule gate-mutex: the call says `held` and takes nothing, so no other process sees the mutex taken.
    if ($script:LiveRunBrokenRule -ceq 'gate-mutex') { $handle.Held = $true; return $handle }
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        $mutex = New-Object System.Threading.Mutex($false, $Name)
        $handle.Mutex = $mutex
        $held = $false
        try { $held = $mutex.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $held = $true; $handle.Abandoned = $true }
        if (-not $held) {
            $handle.Waited = $true
            Write-Host ('waiting for {0}: another gate run or live run holds it' -f $Name)
            $limitMs = [long][Math]::Min([double][int]::MaxValue, [Math]::Max(0.0, $WaitMinutes * 60 * 1000))
            $waitWatch = [System.Diagnostics.Stopwatch]::StartNew()
            do {
                $sliceMs = [int][Math]::Max(0, [Math]::Min(1000, $limitMs - $waitWatch.ElapsedMilliseconds))
                $handle.Slices++
                try { $held = $mutex.WaitOne($sliceMs) } catch [System.Threading.AbandonedMutexException] { $held = $true; $handle.Abandoned = $true }
            } while (-not $held -and $waitWatch.ElapsedMilliseconds -lt $limitMs)
        }
        $handle.Held = $held
        if ($handle.Abandoned) { Write-Host ('info: {0} was left by a run that ended without releasing it; taken' -f $Name) }
    }
    catch {
        $inner = $_.Exception.InnerException
        $handle.Error = $(if ($null -ne $inner) { $inner.Message } else { $_.Exception.Message })
        $handle.Held = $false
    }
    $handle.WaitedS = [Math]::Round($watch.Elapsed.TotalSeconds, 1)
    # A mutex that is not held has no use: the handle is closed here, so that it does not keep the name alive.
    if (-not $handle.Held -and $null -ne $handle.Mutex) { try { $handle.Mutex.Dispose() } catch { }; $handle.Mutex = $null }
    return $handle
}

function Exit-LiveRunGateMutex {
    # Gives back a mutex of Enter-LiveRunGateMutex and closes it; does nothing for a handle that is not held (so it is safe to call twice). Returns '' or the text of the failure of ReleaseMutex.
    param($Handle)
    if ($null -eq $Handle -or -not $Handle.Held -or $null -eq $Handle.Mutex) { return '' }
    # -BreakRule gate-mutex-release: the mutex stays taken by this thread.
    if ($script:LiveRunBrokenRule -ceq 'gate-mutex-release') { $script:LiveRunLeakedMutexes.Add($Handle.Mutex); return '' }
    $failure = ''
    try { $Handle.Mutex.ReleaseMutex() } catch { $failure = $_.Exception.Message }
    try { $Handle.Mutex.Dispose() } catch { }
    $Handle.Held = $false
    $Handle.Mutex = $null
    return $failure
}
