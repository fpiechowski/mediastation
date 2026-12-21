if ($MyInvocation.InvocationName -ne '.') { throw 'mutex.ps1 is dot-sourced by tools/live-run.ps1; run that script.' }

# The gate mutex part of tools/live-run.ps1 (ticket 6.16, AD-21 step 5, "Done when" 6 of epic-zywy-bieg-raz-na-epike): the L5 calls of the run use the same files as the gate of a Lead
# (tools/run-gates.ps1: the Desktop tests and the desktop cases of check-checks-module), so the run holds the named mutex of the gate while they run. This file keeps the functions
# that take and give back the mutex; the place and the order of the calls are in Invoke-LiveRunPipeline (tools/live-run/report.ps1).
#
# The rules:
#   - The wait rule is a copy of that of Get-GateMutex (tools/run-gates.ps1, which this ticket does not change; only the name is read from it, by Get-LiveRunGateMutexNameOfGate): `WaitOne(0)`; when the mutex is held, one line `waiting for <name>: ...`
#     and `WaitOne(<limit in ms>)`; an AbandonedMutexException means taken (a holder that ended without releasing it), with one `info:` line.
#   - The mutex belongs to the thread that took it: the pipeline takes it and gives it back in one call, on one thread.
#   - A mutex that cannot be made (for example another kind of object has the name) is not held and has an `Error`: the pipeline treats it as a mutex that is busy (the safe direction).
#   - The name is a parameter of the pipeline. $script:LiveRunGateMutexName is the real name, for the real path of entry 17; no test takes it (the gate that runs the self-test holds it).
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

function Enter-LiveRunGateMutex {
    # Takes the mutex -Name with the wait rule of the gate (see above). Returns Mutex (the object, $null when none was made), Held, Waited (the first try did not take it), Abandoned (taken from a holder that
    # ended without releasing it), WaitedS (seconds from the start of the call) and Error ('' or the text of a failure to make the mutex or to wait for it). Writes the `waiting for` and `info:` lines.
    param([string]$Name, [double]$WaitMinutes)
    $handle = [pscustomobject]@{ Mutex = $null; Held = $false; Waited = $false; Abandoned = $false; WaitedS = 0.0; Error = '' }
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
            try { $held = $mutex.WaitOne([int]($WaitMinutes * 60 * 1000)) } catch [System.Threading.AbandonedMutexException] { $held = $true; $handle.Abandoned = $true }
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
