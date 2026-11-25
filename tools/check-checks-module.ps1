<#
.SYNOPSIS
    Self-test of tools/MediaStation.Checks.psm1 (story 7.30), the one module with the helpers the tools/check-* scripts share.

.DESCRIPTION
    Prints PASS/FAIL per case. It starts only these processes: one `cmd.exe /c exit` that has exited before it is used
    (the dead pid of the lock and Stop-Profile cases), one `ping.exe -n 600` as the live lock owner, and one
    `ping.exe -n 600` as the live root that Stop-Profile kills; each ping still running is killed in `finally`. It also
    shows one minimized WinForms window of its own for the Save-Evidence window case. No app, no browser, no real log and
    no real foreground.lock.

    Here tools/*.ps1 also means every *.ps1 in tools/check-netflix-dpad/, the files that tools/check-netflix-dpad.ps1
    dot-sources (story 7.31; tools/check-dpad-verdict.ps1 checks that it dot-sources each one); they are named
    check-netflix-dpad/<name> in the output.
      - `dpad-files-found`: that folder holds at least one *.ps1, so the cases below do not pass on an empty folder.
      - Every tools/*.ps1 and the module parse without errors in the running edition.
      - No tools/*.ps1 other than the module defines one of the moved names (AST), and the module has no `exit`. The one
        exception is tools/check-self-test-stubs.psd1 (story 7.37): a self-test listed there may define the names listed
        for it as stubs, and no other; each listed name has to be a moved name that its file defines. Both rules are also
        run on four short sources and four short lists.
      - Every call of Wait-ForegroundLock in tools/*.ps1 (outside this self-test) stops the run on the returned reason:
        `$r = Wait-ForegroundLock` followed at once by `if ($r) { ... }`, or the call as an if condition, with a body
        that has return, throw, exit or a call of one of the stop functions, Stop-CouldNotRun and Stop-NotStarted (AST).
        Every tools/*.ps1 definition of a stop function has exit or throw among its own statements (not only inside an
        if, a try or a script block), and each one is defined somewhere. The lock rule is also run on nine short
        sources: the converted shapes pass; a bare call, an unchecked reason and a reason that does not stop fail. The
        stop-function rule is run on seven.
      - Every foreground check of an explicit list (the six of DW-143 and every other script that called it in ticket
        12.10) calls Wait-ForegroundLock, ahead of its first top-level `Get-Process -Name 'MediaStation'` where it has
        one (AST). The rule is also run on four short sources: a missing call and a late call fail.
      - The five checks of DW-143 stop with `VERDICT could not run` and exit 2, not a throw, when MediaStation already runs,
        a browser holds the profile or the CDP port listens (DW-185; rule `preconditions-could-not-run`, run on six short
        sources).
      - The module imports and exports exactly Set-CheckContext and the moved helpers.
      - Get-ForegroundLockState: free, own, dead pid, pid reused after the lock was written, live foreign owner, an empty
        new file (a writer at work) and an empty file older than 5 s. pid 4, whose StartTime this user cannot read
        (DW-138): held with startedAt now, dead (reused) with startedAt before the boot.
      - Test-LockOwnerAlive with -StartSource, the seam of this self-test (DW-202): a source that gives no start time for a
        live pid is held ($true, AGENTS.md: an unknown start time is not a proof of reuse), a source with a start before
        the lock is held, one with a start after it is reused ($false), a dead pid is $false whatever the source says.
      - Set-ChecksPSModulePath: PSModulePath becomes the Machine and User values (DW-182). The five scripts that lacked
        it call it after the import (rule `psmodulepath-callers`, also run on two short sources).
      - Wait-ForegroundLock: free, dead pid, pid reuse, an old empty file and `own` return ''; a held lock with
        LockWaitMinutes 0 returns the reason; the context keeps LockPath when a later Set-CheckContext sets one key.
      - Wait-For: the last check after the deadline, and `timeout: <What>` only with -What.
      - Add-Jsonl: UTF-8 without BOM, under a path with non-ASCII characters.
      - Note: the timestamped line, and the same line in -NoteFile when it is set, UTF-8 without BOM (DW-141).
      - Save-Evidence without a window: a record with `screenshot` (or the failure through OnProblem), the PNG on disk,
        `iconic` and `visible` false, no other window fields, and the record returned only with -PassThru. With a
        minimized window of its own: alive, iconic, visible and the Geometry callback's value for that handle; after the
        window is destroyed: not alive, not iconic, not visible.
      - Get-MoonlightClientPath (ticket 10.3): `moonlightExe` of settings.json when it is a non-empty string; the default
        installation under -ProgramFiles for no settings.json, an unreadable one, no field, `null` and a blank value.
      - Get-RunEntriesSince, Get-WindowTitleText and Get-NotepadProcessCount (ticket 10.9, moved from check-native-tracer.ps1): the entries after a mark and of one message, ''
        for the title of no window, and a Notepad count that is a number.
      - Test-FailedStateEntry (ticket 11.4, DW-175): true only for appStateChanged on warn with data.to 'failed' (case-sensitive);
        false for info, for to 'background', for another message name, for an entry without data and for $null.
      - Get-DropEntryProblems and Get-AdoptionWindowProblems (ticket 11.5): the rule of the five `page*Dropped` entries (`result`, `reason: adoptionPending` only for a
        result of "page not reached" and only on info, any other reason is the result) and what an adoption window leaves in a log (no warn from `backTimeout`, `pauseResolved`,
        `closeResolved`, `*Dropped` or `adoptionWindowExpired`, `backTimeout` on info with the reason); the branch of OK (`starting`, `resumed`, `none`) and the counts.
      - Start-SlowPageServer, Stop-SlowPageServer and Write-SlowPageDriver (ticket 11.5): a page that answers after the delay on a free loopback port, a stop that removes that
        process, and a manifest that matches the loopback origin whatever the port and starts on the server.
      - Wait-WindowTitle (ticket 10.9, E2E attempt 2): the title once it holds the wanted text (here after a few polls of a reader that
        first returns the bare 'Notepad'), the last title when it never does, and '' for no window.
      - Test-PopupHostClass (ticket 11.7, E2E attempt 1, F6): true for the popup host class of a packaged Notepad (`Microsoft.UI.Content.PopupWindowSiteBridge`, with or
        without a suffix), false for the "Save as" dialog class #32770, the Notepad window class, an empty name and a name that only contains the text.
      - Stop-Profile: a dead root pid does not throw, a live root is gone when it returns, no callback throws.

    Exit code 0 only when every case passes, else 1.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-checks-module.ps1

.EXAMPLE
    pwsh -NoProfile -File tools/check-checks-module.ps1
#>
param()

$ErrorActionPreference = 'Stop'
$modulePath = Join-Path $PSScriptRoot 'MediaStation.Checks.psm1'
$moved = @('Note', 'Wait-For', 'Get-RunEntries', 'Add-Jsonl', 'Send-Key', 'Set-Front', 'Stop-Profile', 'Save-Evidence', 'Wait-ForegroundLock', 'Get-ForegroundLockState', 'Test-LockOwnerAlive', 'Set-ChecksPSModulePath', 'Get-OskReplayText', 'Get-OskShowLeaks', 'Get-ShellAfterOskClose', 'Resolve-CursorLanding', 'Get-MaxClipInset', 'Test-ClipInsetOfWindow', 'Get-MoonlightClientPath', 'Get-NotepadProcessCount', 'Get-WindowTitleText', 'Test-PopupHostClass', 'Wait-WindowTitle', 'Get-ManagedShellHandle', 'Send-ShellTileKey', 'Send-AppMenuKey', 'Get-RunEntriesSince', 'Test-FailedStateEntry', 'Start-SlowPageServer', 'Stop-SlowPageServer', 'Write-SlowPageDriver', 'Get-DropEntryProblems', 'Get-AdoptionWindowProblems', 'ConvertTo-UtcOffset', 'ConvertTo-Entries', 'Test-PathUnderFolder', 'Get-PreflightReason', 'Get-FolderHash', 'Invoke-ToolScript', 'Get-ProcessesUnder', 'Stop-ProcessesUnder', 'Get-MediaStationProcessesUnder', 'Find-SupervisorPair', 'Get-ParentageProblems', 'Get-TaskFacts', 'Get-TaskProblems', 'Get-SupervisorPidSince', 'Write-CheckConfig', 'Get-InstallJsonProblems', 'Get-UserLogStartProblems', 'Copy-NetflixProfile', 'Get-StartPids')
$failures = 0

function Report {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    if ($Ok) { Write-Host ('PASS {0}' -f $Name) }
    else { $script:failures++; Write-Host ('FAIL {0}: {1}' -f $Name, $Detail) }
}

function Get-HostText {
    # What a call wrote with Write-Host (stream 6), as lines; always an array, also for one line.
    param([object[]]$Output)
    return , [string[]]@($Output | Where-Object { $_ -is [System.Management.Automation.InformationRecord] } | ForEach-Object { [string]$_.MessageData })
}

Write-Host ("edition: PowerShell {0} ({1})" -f $PSVersionTable.PSVersion, $PSVersionTable.PSEdition)

# --- Parse and single source. ---

$parseErrors = New-Object System.Collections.Generic.List[string]
$parseSkipped = New-Object System.Collections.Generic.List[string]
$definers = New-Object System.Collections.Generic.List[string]
# The self-tests that stub module names, file name -> the names it may define (story 7.37).
$selfTestStubs = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot 'check-self-test-stubs.psd1')
$definedIn = @{}

function Get-ModuleCopies {
    # file:line name of every function in $Ast with a moved name, other than the stubs in $Allowed.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label, [string[]]$Allowed = @())
    $copies = New-Object System.Collections.Generic.List[string]
    foreach ($fn in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true)) {
        if ($moved -contains $fn.Name -and -not ($Allowed -contains $fn.Name)) { $copies.Add(('{0}:{1} {2}' -f $Label, $fn.Extent.StartLineNumber, $fn.Name)) }
    }
    return $copies.ToArray()
}
# tools/*.ps1, then every *.ps1 of tools/check-netflix-dpad/ (story 7.31), labelled check-netflix-dpad/<name>.
$dpadDir = Join-Path $PSScriptRoot 'check-netflix-dpad'
function Get-ToolScripts {
    $scripts = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.ps1' | ForEach-Object { [pscustomobject]@{ FullName = $_.FullName; Name = $_.Name; Extension = $_.Extension } })
    if (Test-Path -LiteralPath $dpadDir) { $scripts += @(Get-ChildItem -LiteralPath $dpadDir -Filter '*.ps1' | ForEach-Object { [pscustomobject]@{ FullName = $_.FullName; Name = 'check-netflix-dpad/' + $_.Name; Extension = $_.Extension } }) }
    return $scripts
}
$toolScripts = @(Get-ToolScripts)
$dpadCount = @($toolScripts | Where-Object { $_.Name -like 'check-netflix-dpad/*' }).Count
Report -Name "dpad-files-found ($dpadCount check-netflix-dpad/*.ps1)" -Ok ($dpadCount -gt 0) -Detail "no *.ps1 in $dpadDir"
foreach ($file in $toolScripts + @(Get-Item -LiteralPath $modulePath)) {
    $tokens = $null
    $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$tokens, [ref]$errors)
    # A script that requires a newer edition (pause-measure.ps1: 7.0, with 7-only literals) is parsed only where it can run.
    $required = Select-String -LiteralPath $file.FullName -Pattern '^#Requires -Version (\d+)' | Select-Object -First 1
    if ($null -ne $required -and [int]$required.Matches[0].Groups[1].Value -gt $PSVersionTable.PSVersion.Major) { $parseSkipped.Add($file.Name) }
    elseif ($errors.Count -gt 0) { $parseErrors.Add(('{0}:{1} {2}' -f $file.Name, $errors[0].Extent.StartLineNumber, $errors[0].Message)) }
    if ($file.Extension -eq '.ps1') {
        $definedIn[$file.Name] = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $true) | ForEach-Object { $_.Name })
        foreach ($entry in @(Get-ModuleCopies -Ast $ast -Label $file.Name -Allowed $selfTestStubs[$file.Name])) { $definers.Add($entry) }
    }
    else {
        $exits = @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.ExitStatementAst] }, $true))
        Report -Name 'module-has-no-exit' -Ok ($exits.Count -eq 0) -Detail "$($exits.Count) exit statement(s)"
    }
}
if ($parseSkipped.Count -gt 0) { Write-Host ('info: not parsed in this edition (#Requires a newer one): {0}' -f ($parseSkipped -join ', ')) }
Report -Name 'parse' -Ok ($parseErrors.Count -eq 0) -Detail ($parseErrors -join '; ')
Report -Name 'single-source' -Ok ($definers.Count -eq 0) -Detail ("defined outside the module: " + ($definers -join ', '))
# A listed stub that is not a moved name or that its file no longer defines would leave an exception nobody uses.
function Get-StaleStubs {
    # "file: name" of every stub in $Stubs (file -> names) that is not a moved name or that $DefinedIn[file] lacks.
    param([hashtable]$Stubs, [hashtable]$DefinedIn)
    return @(foreach ($name in $Stubs.Keys) { foreach ($stub in @($Stubs[$name])) { if (-not ($moved -contains $stub) -or -not (@($DefinedIn[$name]) -contains $stub)) { "${name}: $stub" } } })
}
$staleStubs = @(Get-StaleStubs -Stubs $selfTestStubs -DefinedIn $definedIn)
Report -Name 'self-test-stubs' -Ok ($staleStubs.Count -eq 0) -Detail ('listed but not a moved name defined in that file: ' + ($staleStubs -join ', '))
$stubProbes = @(
    @{ stubs = @{ 'a.ps1' = @('Note') }; defined = @{ 'a.ps1' = @('Note', 'Problem') }; expect = 0 },
    @{ stubs = @{ 'a.ps1' = @('Problem') }; defined = @{ 'a.ps1' = @('Problem') }; expect = 1 },
    @{ stubs = @{ 'a.ps1' = @('Note', 'Send-Key') }; defined = @{ 'a.ps1' = @('Note') }; expect = 1 },
    @{ stubs = @{ 'gone.ps1' = @('Note') }; defined = @{ 'a.ps1' = @('Note') }; expect = 1 }
)
$wrong = @($stubProbes | Where-Object { @(Get-StaleStubs -Stubs $_.stubs -DefinedIn $_.defined).Count -ne $_.expect } | ForEach-Object { 'stubs [{0} = {1}]' -f (@($_.stubs.Keys) -join ','), (@($_.stubs.Values | ForEach-Object { $_ }) -join ',') })
Report -Name 'self-test-stubs-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))
# The rule itself on short sources: a copy counts, the listed stubs do not, a name beyond them does.
$copyProbes = @(
    @{ source = "function Note { }"; allowed = @(); expect = 1 },
    @{ source = "function Note { }`nfunction Add-Jsonl { }"; allowed = @('Note', 'Add-Jsonl'); expect = 0 },
    @{ source = "function Note { }`nfunction Send-Key { }"; allowed = @('Note'); expect = 1 },
    @{ source = "function Problem { }"; allowed = @(); expect = 0 }
)
$wrong = @($copyProbes | Where-Object { @(Get-ModuleCopies -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_.source, [ref]$null, [ref]$null)) -Label 'probe' -Allowed $_.allowed).Count -ne $_.expect } | ForEach-Object { ($_.source -replace "`n", ' / ') + " allowed [$($_.allowed -join ',')]" })
Report -Name 'single-source-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# A Wait-ForegroundLock whose reason does not stop the run would carry on while the lock is held. A caller either
# assigns the reason and tests it in the very next statement, `$r = Wait-ForegroundLock` then `if ($r) { <stop> }`, or
# calls it as the condition of an if whose body stops; a stop is return, throw, exit or a call of a stop function.
# Stop-NotStarted is bug23-monitor.ps1's stop: it records the trial as not started, then exits (story 7.37).
$stopCommands = @('Stop-CouldNotRun', 'Stop-NotStarted')
function Test-StopsRun {
    param([System.Management.Automation.Language.Ast]$Body)
    return @($Body.FindAll({ param($n) ($n -is [System.Management.Automation.Language.CommandAst] -and $script:stopCommands -contains $n.GetCommandName()) -or $n -is [System.Management.Automation.Language.ReturnStatementAst] -or $n -is [System.Management.Automation.Language.ThrowStatementAst] -or $n -is [System.Management.Automation.Language.ExitStatementAst] }, $true)).Count -gt 0
}

function Test-ReasonStopsRun {
    # The statement right after the assignment is an if on the assigned variable whose first body stops the run.
    param([System.Management.Automation.Language.AssignmentStatementAst]$Assignment)
    $left = $Assignment.Left
    if ($left -is [System.Management.Automation.Language.ConvertExpressionAst]) { $left = $left.Child }
    if ($left -isnot [System.Management.Automation.Language.VariableExpressionAst]) { return $false }
    $name = $left.VariablePath.UserPath
    $statements = @($Assignment.Parent.Statements)
    for ($i = 0; $i -lt $statements.Count - 1; $i++) {
        if (-not [object]::ReferenceEquals($statements[$i], $Assignment)) { continue }
        $next = $statements[$i + 1]
        if ($next -isnot [System.Management.Automation.Language.IfStatementAst]) { return $false }
        $clause = $next.Clauses[0]
        $tested = @($clause.Item1.FindAll({ param($n) $n -is [System.Management.Automation.Language.VariableExpressionAst] -and $n.VariablePath.UserPath -eq $name }, $true)).Count -gt 0
        return ($tested -and (Test-StopsRun -Body $clause.Item2))
    }
    return $false
}

function Get-LooseLockCalls {
    # file:line of every Wait-ForegroundLock call in $Ast whose reason does not stop the run.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $loose = New-Object System.Collections.Generic.List[string]
    foreach ($call in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Wait-ForegroundLock' }, $true)) {
        $used = $false
        $node = $call
        while ($null -ne $node.Parent) {
            $parent = $node.Parent
            if ($parent -is [System.Management.Automation.Language.AssignmentStatementAst]) { $used = [object]::ReferenceEquals($parent.Right, $node) -and (Test-ReasonStopsRun -Assignment $parent); break }
            if ($parent -is [System.Management.Automation.Language.IfStatementAst]) {
                $clause = @($parent.Clauses | Where-Object { [object]::ReferenceEquals($_.Item1, $node) })
                $used = $clause.Count -gt 0 -and (Test-StopsRun -Body $clause[0].Item2)
                break
            }
            # @(...) and $(...) hold a statement block that is still an expression; any other block makes it a statement.
            if ($parent -is [System.Management.Automation.Language.StatementBlockAst] -and -not ($parent.Parent -is [System.Management.Automation.Language.ArrayExpressionAst] -or $parent.Parent -is [System.Management.Automation.Language.SubExpressionAst])) { break }
            if ($parent -is [System.Management.Automation.Language.NamedBlockAst] -or $parent -is [System.Management.Automation.Language.ScriptBlockAst]) { break }
            $node = $parent
        }
        if (-not $used) { $loose.Add(('{0}:{1}' -f $Label, $call.Extent.StartLineNumber)) }
    }
    return $loose.ToArray()
}

$looseLocks = New-Object System.Collections.Generic.List[string]
$lockCalls = 0
foreach ($file in $toolScripts) {
    # This self-test calls Wait-ForegroundLock to read what it returns, not to guard a run.
    if ($file.Name -eq 'check-checks-module.ps1') { continue }
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$null)
    $lockCalls += @($ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Wait-ForegroundLock' }, $true)).Count
    foreach ($entry in @(Get-LooseLockCalls -Ast $ast -Label $file.Name)) { $looseLocks.Add($entry) }
}
Report -Name 'lock-callers' -Ok ($looseLocks.Count -eq 0 -and $lockCalls -gt 0) -Detail ("$lockCalls call(s); not stopping on the reason: " + ($looseLocks -join ', '))
# A stop function counts as a stop only while every definition of it leaves the run: an exit or throw among the
# statements of its body itself, not one inside an if, a try or a script block, which may not run.
function Get-LooseStopDefinitions {
    # file:line name of every definition of a stop function in $Ast whose own statements have no exit or throw.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $loose = New-Object System.Collections.Generic.List[string]
    foreach ($fn in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $script:stopCommands -contains $n.Name }, $true)) {
        $leaves = @($fn.Body.EndBlock.Statements | Where-Object { $_ -is [System.Management.Automation.Language.ExitStatementAst] -or $_ -is [System.Management.Automation.Language.ThrowStatementAst] }).Count -gt 0
        if (-not $leaves) { $loose.Add(('{0}:{1} {2}' -f $Label, $fn.Extent.StartLineNumber, $fn.Name)) }
    }
    return $loose.ToArray()
}
$stopDefinitions = @{}
$looseStops = New-Object System.Collections.Generic.List[string]
foreach ($file in $toolScripts) {
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$null)
    foreach ($fn in $ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $script:stopCommands -contains $n.Name }, $true)) { $stopDefinitions[$fn.Name] = 1 + [int]$stopDefinitions[$fn.Name] }
    foreach ($entry in @(Get-LooseStopDefinitions -Ast $ast -Label $file.Name)) { $looseStops.Add($entry) }
}
$undefinedStops = @($stopCommands | Where-Object { -not $stopDefinitions.ContainsKey($_) })
Report -Name 'stop-functions' -Ok ($looseStops.Count -eq 0 -and $undefinedStops.Count -eq 0) -Detail ("without exit or throw: " + ($looseStops -join ', ') + "; defined nowhere: " + ($undefinedStops -join ', '))
$stopProbes = [ordered]@{
    "function Stop-NotStarted { param([string]`$Reason) try { Write-Host x } catch { }; Write-Host `$Reason; exit 2 }" = 0
    "function Stop-CouldNotRun { throw 'stop' }" = 0
    "function Stop-NotStarted { return }" = 1
    "function Stop-CouldNotRun { Write-Host x }" = 1
    "function Stop-NotStarted { if (`$x) { exit 2 } }" = 1
    "function Stop-CouldNotRun { try { exit 2 } catch { } }" = 1
    "function Stop-Other { Write-Host x }" = 0
}
$wrong = @($stopProbes.Keys | Where-Object { @(Get-LooseStopDefinitions -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null)) -Label 'probe').Count -ne $stopProbes[$_] })
Report -Name 'stop-functions-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))
# The rule itself on short sources: the converted shapes pass; a bare call, an unchecked or a non-stopping reason fail.
$probe = { param([string]$Source) @(Get-LooseLockCalls -Ast ([System.Management.Automation.Language.Parser]::ParseInput($Source, [ref]$null, [ref]$null)) -Label 'probe').Count }
$probes = [ordered]@{
    "`$r = Wait-ForegroundLock`nif (`$r) { Stop-CouldNotRun `$r }" = 0
    "function F { `$r = Wait-ForegroundLock`n if (`$r) { return `$r } }" = 0
    "if (Wait-ForegroundLock) { throw 'held' }" = 0
    "`$r = Wait-ForegroundLock`nif (`$r) { Stop-NotStarted -Reason `$r }" = 0
    "`$r = Wait-ForegroundLock`nif (`$r) { Stop-Other `$r }" = 1
    "Wait-ForegroundLock`nWrite-Host go" = 1
    "`$r = Wait-ForegroundLock`nWrite-Host go" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { Write-Host `$r }" = 1
    "`$r = Wait-ForegroundLock`nif (`$other) { Stop-CouldNotRun `$r }" = 1
}
$wrong = @($probes.Keys | Where-Object { (& $probe $_) -ne $probes[$_] } | ForEach-Object { $_ -replace "`n", ' / ' })
Report -Name 'lock-callers-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# The rule above only judges the calls that exist, so a foreground check that drops its call would still pass (DW-143).
# Every check below takes the foreground and has to call Wait-ForegroundLock, ahead of its first top-level
# `Get-Process -Name 'MediaStation'` (the "already running" test; one inside a function definition does not count) where
# it has one. The six of DW-143 first, then every other script that called it when the list was made (ticket 12.10).
$foregroundChecks = @(
    'check-browserhost-errors.ps1', 'check-browserhost-reconnect.ps1', 'check-browserhost-restart.ps1', 'check-browserhost-tracer.ps1',
    'check-home-s10.ps1', 'check-moonlight-host.ps1', 'check-moonlight-return.ps1', 'check-native-tracer.ps1',
    'check-browserhost-action.ps1', 'check-browserhost-adopt.ps1', 'check-browserhost-reload.ps1', 'check-foreground-report.ps1',
    'check-netflix-dpad.ps1', 'check-netflix-pause.ps1', 'check-netflix-playback.ps1', 'check-netflix-screens.ps1', 'check-smoke.ps1',
    'bug23-monitor.ps1', 'check-audio-tiles.ps1'
)
function Get-LockGaps {
    # Why $Ast is no guarded foreground check: no Wait-ForegroundLock call, or its first call after the first top-level
    # `Get-Process -Name 'MediaStation'`; empty when it is one.
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $calls = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Wait-ForegroundLock' }, $true) | Sort-Object { $_.Extent.StartOffset })
    if ($calls.Count -eq 0) { return @("${Label}: no Wait-ForegroundLock call") }
    $running = @($Ast.FindAll({ param($n)
                if ($n -isnot [System.Management.Automation.Language.CommandAst] -or $n.GetCommandName() -ne 'Get-Process' -or $n.Extent.Text -notmatch "(?<![\w`$.-])['`"]?MediaStation['`"]?(?![\w.-])") { return $false }
                for ($p = $n.Parent; $null -ne $p; $p = $p.Parent) { if ($p -is [System.Management.Automation.Language.FunctionDefinitionAst]) { return $false } }
                return $true
            }, $true) | Sort-Object { $_.Extent.StartOffset })
    # The order is judged on the first top-level call: a call inside a function (check-smoke's Get-LiveBlocker) runs when the
    # function is called, which this rule does not follow, so it does not stand before the top-level test (DW-184).
    $topCalls = @($calls | Where-Object {
            $nested = $false
            for ($q = $_.Parent; $null -ne $q; $q = $q.Parent) { if ($q -is [System.Management.Automation.Language.FunctionDefinitionAst]) { $nested = $true; break } }
            -not $nested })
    if ($running.Count -gt 0 -and ($topCalls.Count -eq 0 -or $topCalls[0].Extent.StartOffset -gt $running[0].Extent.StartOffset)) {
        $at = if ($topCalls.Count -eq 0) { 'no top-level Wait-ForegroundLock' } else { "Wait-ForegroundLock at line $($topCalls[0].Extent.StartLineNumber)" }
        return @("${Label}: $at after Get-Process -Name 'MediaStation' at line $($running[0].Extent.StartLineNumber)")
    }
    # A held lock is could-not-run, exit 2, never a FAIL: a top-level call's stop is `exit 2` or a stop function whose own
    # statements end in `exit 2`. A call inside a function returns its reason to a caller this rule does not follow.
    foreach ($call in $calls) {
        $nested = $false
        for ($p = $call.Parent; $null -ne $p; $p = $p.Parent) { if ($p -is [System.Management.Automation.Language.FunctionDefinitionAst]) { $nested = $true; break } }
        if ($nested) { continue }
        $body = Get-LockStopBody -Call $call
        if ($null -eq $body -or -not (Test-StopsWithTwo -Body $body -Ast $Ast)) { return @("${Label}:$($call.Extent.StartLineNumber) a held lock does not stop with exit 2") }
    }
    return @()
}

function Get-LockStopBody {
    # The body that runs on a held lock: the if right after `$r = Wait-ForegroundLock`, or the if whose condition is the call.
    param([System.Management.Automation.Language.CommandAst]$Call)
    $node = $Call
    while ($null -ne $node.Parent) {
        $parent = $node.Parent
        if ($parent -is [System.Management.Automation.Language.AssignmentStatementAst]) {
            $statements = @($parent.Parent.Statements)
            for ($i = 0; $i -lt $statements.Count - 1; $i++) {
                if ([object]::ReferenceEquals($statements[$i], $parent) -and $statements[$i + 1] -is [System.Management.Automation.Language.IfStatementAst]) { return $statements[$i + 1].Clauses[0].Item2 }
            }
            return $null
        }
        if ($parent -is [System.Management.Automation.Language.IfStatementAst]) {
            $clause = @($parent.Clauses | Where-Object { [object]::ReferenceEquals($_.Item1, $node) })
            if ($clause.Count -gt 0) { return $clause[0].Item2 }
            return $null
        }
        $node = $parent
    }
    return $null
}

function Test-StopsWithTwo {
    # $Body exits 2 among its own statements, or calls a stop function every definition of which in $Ast does.
    param([System.Management.Automation.Language.Ast]$Body, [System.Management.Automation.Language.Ast]$Ast)
    $exitsTwo = { param($Statements) @($Statements | Where-Object { $_ -is [System.Management.Automation.Language.ExitStatementAst] -and $null -ne $_.Pipeline -and $_.Pipeline.Extent.Text.Trim() -eq '2' }).Count -gt 0 }
    if (& $exitsTwo $Body.Statements) { return $true }
    foreach ($stop in @($Body.Statements | ForEach-Object { $_.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $script:stopCommands -contains $n.GetCommandName() }, $true) })) {
        $definitions = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $stop.GetCommandName() }, $true))
        if ($definitions.Count -gt 0 -and @($definitions | Where-Object { -not (& $exitsTwo $_.Body.EndBlock.Statements) }).Count -eq 0) { return $true }
    }
    return $false
}
$lockGaps = New-Object System.Collections.Generic.List[string]
foreach ($name in $foregroundChecks) {
    $path = Join-Path $PSScriptRoot $name
    if (-not (Test-Path -LiteralPath $path)) { $lockGaps.Add("${name}: listed but missing"); continue }
    foreach ($gap in @(Get-LockGaps -Ast ([System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$null, [ref]$null)) -Label $name)) { $lockGaps.Add($gap) }
}
Report -Name 'lock-required' -Ok ($lockGaps.Count -eq 0) -Detail ($lockGaps -join '; ')
# The rule itself: a missing call and a call after the "already running" test are caught; a test inside a function is not one.
$requiredProbes = [ordered]@{
    "if (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }" = 0
    "if (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 1
    "function F { Get-Process -Name 'MediaStation' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 0
    # A held lock stops with exit 2 (could not run), not a throw or exit 1 (FAIL).
    "`$r = Wait-ForegroundLock`nif (`$r) { throw `$r }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { Write-Host x; exit 1 }" = 1
    "if (Wait-ForegroundLock) { Write-Host x; exit 2 }" = 0
    "function Stop-CouldNotRun { param(`$R) Write-Host `$R; exit 2 }`n`$r = Wait-ForegroundLock`nif (`$r) { Stop-CouldNotRun `$r }" = 0
    "function Stop-CouldNotRun { param(`$R) throw `$R }`n`$r = Wait-ForegroundLock`nif (`$r) { Stop-CouldNotRun `$r }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { Stop-CouldNotRun `$r }" = 1
    "function G { `$r = Wait-ForegroundLock`n if (`$r) { return `$r } }`nG" = 0
    # A call inside a function does not stand before the top-level test (DW-184): the first top-level call decides.
    "function G { `$r = Wait-ForegroundLock`n if (`$r) { return `$r } }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }" = 1
    "function G { `$r = Wait-ForegroundLock`n if (`$r) { return `$r } }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }" = 0
    # The "already running" test in the other shapes a check can write it (DW-184): positional, quoted either way.
    "if (@(Get-Process MediaStation).Count -gt 0) { throw 'running' }" = 1
    "if (@(Get-Process 'MediaStation').Count -gt 0) { throw 'running' }" = 1
    "if (@(Get-Process -Name `"MediaStation`").Count -gt 0) { throw 'running' }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process MediaStation).Count -gt 0) { throw 'running' }" = 0
    # Another process name is not the test, on either side of the name, and neither is a variable that holds the exe path.
    "if (@(Get-Process -Name 'MediaStation.Other').Count -gt 0) { throw 'running' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 0
    "if (@(Get-Process -Name 'OldMediaStation').Count -gt 0) { throw 'running' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 0
    "if (@(Get-Process -Id `$MediaStation).Count -gt 0) { throw 'running' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 0
}
$wrong = @($requiredProbes.Keys | Where-Object { @(Get-LockGaps -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null)) -Label 'probe').Count -ne $requiredProbes[$_] } | ForEach-Object { $_ -replace "`n", ' / ' })
Report -Name 'lock-required-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# DW-182: a check that calls Get-NetTCPConnection or Get-FileHash from a PowerShell 7 parent needs the PSModulePath of Windows
# PowerShell. The scripts that lacked the line call the module's helper (check-audio-tiles.ps1 since ticket 10.11 too); the list is explicit, like the foreground checks.
$psModulePathScripts = @('check-browserhost-errors.ps1', 'check-browserhost-reconnect.ps1', 'check-browserhost-tracer.ps1', 'check-smoke.ps1', 'bug23-monitor.ps1', 'check-audio-tiles.ps1')
function Test-CallsPSModulePathHelper {
    param([System.Management.Automation.Language.Ast]$Ast)
    return @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Set-ChecksPSModulePath' }, $true)).Count -gt 0
}
$noPath = @(foreach ($name in $psModulePathScripts) {
        $path = Join-Path $PSScriptRoot $name
        if (-not (Test-Path -LiteralPath $path)) { "${name}: listed but missing" }
        elseif (-not (Test-CallsPSModulePathHelper -Ast ([System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$null, [ref]$null)))) { "${name}: no Set-ChecksPSModulePath call" }
    })
Report -Name 'psmodulepath-callers' -Ok ($noPath.Count -eq 0) -Detail ($noPath -join '; ')
$pathProbes = [ordered]@{ "Import-Module x`nSet-ChecksPSModulePath`nGet-NetTCPConnection" = $true; "Import-Module x`nGet-NetTCPConnection" = $false }
$wrong = @($pathProbes.Keys | Where-Object { (Test-CallsPSModulePathHelper -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null))) -ne $pathProbes[$_] } | ForEach-Object { $_ -replace "`n", ' / ' })
Report -Name 'psmodulepath-callers-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# DW-185: the preconditions after the lock wait (MediaStation already running, a browser on the profile, a listening CDP port)
# are could-not-run (exit 2), as in the other checks of the first plan, not a throw (exit 1, which reads as FAIL). In the
# scripts of this list (the five of DW-143, check-moonlight-return.ps1 and check-audio-tiles.ps1) no top-level `if` after the first Wait-ForegroundLock may throw on one of those tests.
$preconditionScripts = @('check-browserhost-errors.ps1', 'check-browserhost-reconnect.ps1', 'check-browserhost-restart.ps1', 'check-browserhost-tracer.ps1', 'check-moonlight-return.ps1', 'check-audio-tiles.ps1')
function Get-PreconditionThrows {
    # file:line of every top-level if after the first Wait-ForegroundLock call with a clause (if or elseif) whose condition asks
    # for a process, a profile browser or a listening port and whose body stops another way than exit 2: a throw, an exit with
    # another code, or a return (which ends a -File script with 0, a check that never ran read as PASS).
    param([System.Management.Automation.Language.Ast]$Ast, [string]$Label)
    $call = @($Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Wait-ForegroundLock' }, $true) | Sort-Object { $_.Extent.StartOffset }) | Select-Object -First 1
    if ($null -eq $call) { return @() }
    $found = New-Object System.Collections.Generic.List[string]
    foreach ($if in $Ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.IfStatementAst] -and $n.Extent.StartOffset -gt $call.Extent.StartOffset }, $true)) {
        $inside = $false
        for ($p = $if.Parent; $null -ne $p; $p = $p.Parent) { if ($p -is [System.Management.Automation.Language.FunctionDefinitionAst] -or $p -is [System.Management.Automation.Language.TryStatementAst] -or $p -is [System.Management.Automation.Language.IfStatementAst]) { $inside = $true; break } }
        if ($inside) { continue }
        foreach ($clause in $if.Clauses) {
            if ($clause.Item1.Extent.Text -notmatch 'Get-Process|Get-ProfileProcesses|Get-NetTCPConnection') { continue }
            $body = $clause.Item2
            $throws = @($body.FindAll({ param($n) $n -is [System.Management.Automation.Language.ThrowStatementAst] }, $true)).Count -gt 0
            $otherExit = @($body.FindAll({ param($n) $n -is [System.Management.Automation.Language.ExitStatementAst] -and ($null -eq $n.Pipeline -or $n.Pipeline.Extent.Text.Trim() -ne '2') }, $true)).Count -gt 0
            $returns = @($body.Statements | Where-Object { $_ -is [System.Management.Automation.Language.ReturnStatementAst] }).Count -gt 0
            if ($throws -or $otherExit -or $returns) { $found.Add(('{0}:{1}' -f $Label, $clause.Item1.Extent.StartLineNumber)) }
        }
    }
    return $found.ToArray()
}
$precondThrows = @(foreach ($name in $preconditionScripts) {
        $path = Join-Path $PSScriptRoot $name
        if (-not (Test-Path -LiteralPath $path)) { "${name}: listed but missing" }
        else { Get-PreconditionThrows -Ast ([System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$null, [ref]$null)) -Label $name }
    })
Report -Name 'preconditions-could-not-run' -Ok ($precondThrows.Count -eq 0) -Detail ('throw instead of could not run: ' + ($precondThrows -join ', '))
$precondProbes = [ordered]@{
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-NetTCPConnection -LocalPort 1).Count -gt 0) { throw 'port' }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif ((Get-ProfileProcesses).Count -gt 0) { throw 'profile' }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { Write-Host 'VERDICT could not run: running'; exit 2 }" = 0
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (-not (Test-Path x)) { throw 'missing' }" = 0
    "if (@(Get-Process -Name 'MediaStation').Count -gt 0) { throw 'running' }`n`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }" = 0
    # The other ways a precondition stop can go wrong: exit 1 (FAIL), a bare return (exit 0, PASS), a throw in an elseif.
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { Write-Host 'VERDICT could not run: running'; exit 1 }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (@(Get-Process -Name 'MediaStation').Count -gt 0) { Write-Host 'VERDICT could not run: running'; return }" = 1
    "`$r = Wait-ForegroundLock`nif (`$r) { exit 2 }`nif (`$x) { Write-Host x }`nelseif ((Get-ProfileProcesses).Count -gt 0) { throw 'profile' }" = 1
}
$wrong = @($precondProbes.Keys | Where-Object { @(Get-PreconditionThrows -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null)) -Label 'probe').Count -ne $precondProbes[$_] } | ForEach-Object { $_ -replace "`n", ' / ' })
Report -Name 'preconditions-could-not-run-rule' -Ok ($wrong.Count -eq 0) -Detail ('misjudged: ' + ($wrong -join ' | '))

# The entry point of check-home-s10.ps1 (DW-75): -InjectHome over a foreign window is refused before the lock and the foreground,
# with exit 2 and the reason on the console and in the run log. A child of this edition, with LOCALAPPDATA in a temp folder, so
# nothing real is read or touched; the refusal comes before any app, window or lock.
$s10Temp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-s10-' + [Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $s10Temp -Force)
$s10Log = Join-Path $s10Temp 's10.log'
$savedLocalAppData = $env:LOCALAPPDATA
try {
    $env:LOCALAPPDATA = $s10Temp
    $s10Out = @(& (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'check-home-s10.ps1') -InjectHome -Targets edge -LogsDir $s10Temp -Out $s10Log -MediaStation (Join-Path $s10Temp 'missing.exe') 2>&1 | ForEach-Object { [string]$_ })
    $s10Code = $LASTEXITCODE
}
finally { $env:LOCALAPPDATA = $savedLocalAppData }
$s10Verdict = @($s10Out | Where-Object { $_ -like 'VERDICT could not run: -InjectHome over edge:*(DW-75)*' })
$s10Logged = (Test-Path -LiteralPath $s10Log) -and @(Get-Content -LiteralPath $s10Log -Encoding UTF8 | Where-Object { $_ -like 'VERDICT could not run: -InjectHome over edge:*' }).Count -eq 1
Report -Name 'home-s10-inject-refusal' -Ok ($s10Code -eq 2 -and $s10Verdict.Count -eq 1 -and $s10Logged -and -not (Test-Path -LiteralPath (Join-Path $s10Temp 'MediaStation\pause-measure'))) -Detail "exit $s10Code, logged $s10Logged, output [$($s10Out -join ' | ')]"
Remove-Item -LiteralPath $s10Temp -Recurse -Force -ErrorAction SilentlyContinue

# --- Import. ---

try {
    Import-Module $modulePath -Force -DisableNameChecking
    $exported = @((Get-Module MediaStation.Checks).ExportedFunctions.Keys | Sort-Object)
    $expected = @(@('Set-CheckContext') + $moved | Sort-Object)
    Report -Name 'import' -Ok (($exported -join ',') -ceq ($expected -join ',')) -Detail ("exports " + ($exported -join ','))
}
catch {
    Report -Name 'import' -Ok $false -Detail $_.Exception.Message
    Write-Host "FAILED: $failures problem(s)"
    exit 1
}

$temp = Join-Path ([System.IO.Path]::GetTempPath()) ('check-checks-module-' + [char]0x0105 + [char]0x017C + '-' + [Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $temp)
$sleeper = $null
$liveRoot = $null
try {
    # --- The foreground lock. ---

    $lock = Join-Path $temp 'foreground.lock'
    $finished = New-Object System.Diagnostics.ProcessStartInfo 'cmd.exe', '/c exit'
    $finished.CreateNoWindow = $true
    $finished.UseShellExecute = $false
    $done = [System.Diagnostics.Process]::Start($finished)
    $done.WaitForExit()
    $deadPid = $done.Id
    # ping itself, with its own output pipe: a child of cmd.exe would outlive Kill and hold this script's stdout open.
    $info = New-Object System.Diagnostics.ProcessStartInfo 'ping.exe', '-n 600 127.0.0.1'
    $info.CreateNoWindow = $true
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $sleeper = [System.Diagnostics.Process]::Start($info)
    Start-Sleep -Milliseconds 300
    $lockOf = { param([int]$OwnerPid, [DateTimeOffset]$StartedAt) [System.IO.File]::WriteAllText($lock, (@{ pid = $OwnerPid; variant = 's8a'; phase = 'open'; startedAt = $StartedAt.ToString('o') } | ConvertTo-Json -Compress)) }
    $state = { Get-ForegroundLockState -Path $lock -OwnerPid $PID }

    Report -Name 'state-free' -Ok ((& $state) -eq 'free') -Detail (& $state)
    & $lockOf $PID ([DateTimeOffset]::UtcNow)
    Report -Name 'state-own' -Ok ((& $state) -eq 'own') -Detail (& $state)
    & $lockOf $deadPid ([DateTimeOffset]::UtcNow)
    Report -Name 'state-dead-pid' -Ok ((& $state) -eq 'dead') -Detail (& $state)
    & $lockOf $sleeper.Id ([DateTimeOffset]::UtcNow)
    Report -Name 'state-held' -Ok ((& $state) -eq 'held') -Detail (& $state)
    & $lockOf $sleeper.Id ([DateTimeOffset]::UtcNow.AddHours(-1))
    Report -Name 'state-pid-reuse' -Ok ((& $state) -eq 'dead') -Detail (& $state)
    Report -Name 'owner-alive' -Ok ((Test-LockOwnerAlive -OwnerPid $sleeper.Id -StartedAt ([DateTimeOffset]::UtcNow)) -and -not (Test-LockOwnerAlive -OwnerPid $sleeper.Id -StartedAt ([DateTimeOffset]::UtcNow.AddHours(-1))) -and -not (Test-LockOwnerAlive -OwnerPid $deadPid -StartedAt ([DateTimeOffset]::UtcNow))) -Detail 'alive/reused/dead'
    # DW-202: no start time from any source is not a proof of reuse, so a live pid holds the lock (AGENTS.md). -StartSource
    # stands in for StartTime and CIM; the process itself (the sleeper, the dead pid) is still looked up.
    $noStart = { param([int]$ProcessId) $null }
    $startEarlier = { param([int]$ProcessId) [DateTimeOffset]::UtcNow.AddHours(-2) }
    $startNow = { param([int]$ProcessId) [DateTimeOffset]::UtcNow }
    $unknownHeld = Test-LockOwnerAlive -OwnerPid $sleeper.Id -StartedAt ([DateTimeOffset]::UtcNow) -StartSource $noStart
    $earlierHeld = Test-LockOwnerAlive -OwnerPid $sleeper.Id -StartedAt ([DateTimeOffset]::UtcNow) -StartSource $startEarlier
    $laterReused = Test-LockOwnerAlive -OwnerPid $sleeper.Id -StartedAt ([DateTimeOffset]::UtcNow.AddHours(-1)) -StartSource $startNow
    $deadWithSource = Test-LockOwnerAlive -OwnerPid $deadPid -StartedAt ([DateTimeOffset]::UtcNow) -StartSource $noStart
    Report -Name 'owner-alive-no-start-source' -Ok ($unknownHeld -eq $true -and $earlierHeld -eq $true -and $laterReused -eq $false -and $deadWithSource -eq $false) -Detail "unknown $unknownHeld, earlier $earlierHeld, later $laterReused, dead $deadWithSource"
    # Set-ChecksPSModulePath (DW-182): the process value becomes the Machine and User values, in that order, and an empty
    # one is left out; the value this run started with comes back after the case.
    $pathBefore = $env:PSModulePath
    try {
        $env:PSModulePath = 'C:\only-pwsh-modules'
        Set-ChecksPSModulePath
        $wantPath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
        Report -Name 'set-checks-psmodulepath' -Ok ($env:PSModulePath -ceq $wantPath -and $wantPath.Length -gt 0 -and $env:PSModulePath -notlike '*only-pwsh-modules*') -Detail "PSModulePath [$env:PSModulePath], expected [$wantPath]"
    }
    finally { $env:PSModulePath = $pathBefore }
    # pid 4 (System) has no readable StartTime for this user (DW-138): Win32_Process.CreationDate decides, the boot time.
    # An elevated session reads its StartTime, so the case would not reach that fallback there.
    $startUnreadable = try { $null -eq (Get-Process -Id 4).StartTime } catch { $true }
    if ($startUnreadable) {
        $boot = [DateTimeOffset](Get-CimInstance -ClassName Win32_OperatingSystem).LastBootUpTime
        & $lockOf 4 ([DateTimeOffset]::UtcNow)
        $systemHeld = & $state
        & $lockOf 4 ($boot.AddHours(-1))
        $systemReused = & $state
        Report -Name 'state-protected-pid' -Ok ($systemHeld -eq 'held' -and $systemReused -eq 'dead') -Detail "startedAt now: $systemHeld, before boot: $systemReused"
    }
    else {
        # Report prints a detail only on FAIL, so the reason also goes out as an info line.
        Report -Name 'state-protected-pid' -Ok $true -Detail 'not applicable: StartTime of pid 4 is readable (elevated)'
        Write-Host 'info: state-protected-pid not applicable: StartTime of pid 4 is readable (elevated)'
    }
    [System.IO.File]::WriteAllText($lock, '')
    Report -Name 'state-empty-new' -Ok ((& $state) -eq 'held') -Detail (& $state)
    (Get-Item -LiteralPath $lock).LastWriteTimeUtc = [DateTime]::UtcNow.AddMinutes(-1)
    Report -Name 'state-empty-old' -Ok ((& $state) -eq 'dead') -Detail (& $state)

    Set-CheckContext -LockPath $lock -LockWaitMinutes 240
    Remove-Item -LiteralPath $lock -Force
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    Report -Name 'wait-free' -Ok ($result.Count -eq 1 -and $result[0] -eq '') -Detail ($result -join '|')
    & $lockOf $deadPid ([DateTimeOffset]::UtcNow)
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    $text = (Get-HostText $out) -join '|'
    Report -Name 'wait-dead-pid' -Ok ($result[0] -eq '' -and $text -like "*foreground.lock names the dead pid $deadPid*") -Detail "$($result -join '|') / $text"
    & $lockOf $sleeper.Id ([DateTimeOffset]::UtcNow.AddHours(-1))
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    $text = (Get-HostText $out) -join '|'
    Report -Name 'wait-pid-reuse' -Ok ($result[0] -eq '' -and $text -like "*$($sleeper.Id)*started after the lock*") -Detail "$($result -join '|') / $text"
    [System.IO.File]::WriteAllText($lock, '')
    (Get-Item -LiteralPath $lock).LastWriteTimeUtc = [DateTime]::UtcNow.AddSeconds(-10)
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    Report -Name 'wait-empty-old' -Ok ($result[0] -eq '') -Detail ($result -join '|')
    & $lockOf $PID ([DateTimeOffset]::UtcNow)
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    Report -Name 'wait-own' -Ok ($result[0] -eq '' -and (Test-Path -LiteralPath $lock)) -Detail ($result -join '|')
    & $lockOf $sleeper.Id ([DateTimeOffset]::UtcNow)
    # Only the one key: LockPath stays from the call before.
    Set-CheckContext -LockWaitMinutes 0
    $started = [DateTimeOffset]::UtcNow
    $out = @(Wait-ForegroundLock 6>&1)
    $result = @($out | Where-Object { $_ -is [string] })
    $text = (Get-HostText $out) -join '|'
    Report -Name 'wait-held' -Ok ($result[0] -eq 'foreground.lock still held after 0 minutes' -and $text -like '*held by the pause measurement; waiting*' -and ([DateTimeOffset]::UtcNow - $started).TotalSeconds -lt 10) -Detail "$($result -join '|') / $text"
    $result = Wait-ForegroundLock -LockPath (Join-Path $temp 'absent.lock') -LockWaitMinutes 0 6>$null
    Report -Name 'wait-parameters' -Ok ($result -eq '') -Detail $result

    # --- Wait-For. ---

    $calls = 0
    $got = Wait-For -Seconds 0 -Condition { $script:calls++; $true }
    Report -Name 'wait-for-last-check' -Ok ($got -eq $true -and $calls -eq 1) -Detail "got $got after $calls call(s)"
    $out = @(Wait-For -Seconds 0.2 -Condition { $false } -What 'the thing' 6>&1)
    $value = @($out | Where-Object { $_ -is [bool] })
    Report -Name 'wait-for-timeout-what' -Ok ($value.Count -eq 1 -and $value[0] -eq $false -and ((Get-HostText $out) -join '|') -ceq 'timeout: the thing') -Detail ((Get-HostText $out) -join '|')
    $out = @(Wait-For -Seconds 0.2 -Condition { $false } 6>&1)
    Report -Name 'wait-for-timeout-silent' -Ok ((Get-HostText $out).Count -eq 0) -Detail ((Get-HostText $out) -join '|')
    # A condition sees the local variables of the function that called Wait-For, as with the copies before.
    function Test-CallerScope { $local = 'caller'; return (Wait-For -Seconds 1 -Condition { $local -eq 'caller' }) }
    Report -Name 'wait-for-caller-scope' -Ok (Test-CallerScope) -Detail 'the condition does not see the local variable of its caller'

    # --- Add-Jsonl. ---

    $jsonl = Join-Path $temp 'measurements.jsonl'
    $value = 'z' + [char]0x00F3 + [char]0x0142 + 'w'
    Add-Jsonl -Record ([ordered]@{ stage = 'one'; text = $value }) -Path $jsonl
    Set-CheckContext -EvidenceJsonl $jsonl
    Add-Jsonl -Record ([ordered]@{ stage = 'two'; nested = @{ list = @(1, 2) } })
    $bytes = [System.IO.File]::ReadAllBytes($jsonl)
    $noBom = -not ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
    $rows = @([System.Text.Encoding]::UTF8.GetString($bytes) -split "`n" | Where-Object { $_.Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json })
    Report -Name 'add-jsonl' -Ok ($noBom -and $rows.Count -eq 2 -and $rows[0].text -ceq $value -and $rows[1].stage -ceq 'two' -and @($rows[1].nested.list).Count -eq 2) -Detail "noBom=$noBom rows=$($rows.Count)"

    # --- Note. ---

    $out = @(Note 'plain' 6>&1)
    Report -Name 'note' -Ok ((Get-HostText $out).Count -eq 1 -and (Get-HostText $out)[0] -cmatch '^\d{2}:\d{2}:\d{2}\.\d{3} plain$') -Detail ((Get-HostText $out) -join '|')
    $noteFile = Join-Path $temp 'note.log'
    Set-CheckContext -NoteFile $noteFile
    $out = @(Note ('with file ' + $value) 6>&1)
    $line = (Get-HostText $out)[0]
    $written = @(Get-Content -LiteralPath $noteFile -Encoding UTF8)
    # UTF-8 without BOM in both editions (DW-141).
    $bytes = [System.IO.File]::ReadAllBytes($noteFile)
    $noBom = -not ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
    Report -Name 'note-file' -Ok ($noBom -and $written.Count -eq 1 -and $written[0] -ceq $line -and $line -cmatch ('^\d{2}:\d{2}:\d{2}\.\d{3} with file ' + $value + '$')) -Detail "noBom=$noBom $line / $($written -join '|')"
    Set-CheckContext -NoteFile ''
    [void](Note 'no file again' 6>$null)
    Report -Name 'note-file-off' -Ok (@(Get-Content -LiteralPath $noteFile -Encoding UTF8).Count -eq 1) -Detail 'the line went to the file after NoteFile was cleared'
    # A relative NoteFile is resolved against the PowerShell location, not the process directory (DW-141, as Add-Content did).
    $relativeName = 'note-relative-' + [Guid]::NewGuid().ToString('N') + '.log'
    Push-Location -LiteralPath $temp
    try { Set-CheckContext -NoteFile $relativeName; [void](Note 'relative' 6>$null) }
    finally { Set-CheckContext -NoteFile ''; Pop-Location }
    $inProcessDir = Join-Path ([Environment]::CurrentDirectory) $relativeName
    $relativeOk = (Test-Path -LiteralPath (Join-Path $temp $relativeName)) -and ($inProcessDir -eq (Join-Path $temp $relativeName) -or -not (Test-Path -LiteralPath $inProcessDir))
    if (Test-Path -LiteralPath $inProcessDir) { Remove-Item -LiteralPath $inProcessDir -Force -ErrorAction SilentlyContinue }
    Report -Name 'note-file-relative' -Ok $relativeOk -Detail "the line did not go to $relativeName under the PowerShell location"

    # --- Save-Evidence. ---

    $evidenceDir = Join-Path $temp 'evidence'
    [void](New-Item -ItemType Directory -Path $evidenceDir)
    $evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
    $found = New-Object System.Collections.Generic.List[string]
    Set-CheckContext -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -OnProblem { param($Message) $found.Add($Message) } -Foreground { [ordered]@{ hwnd = 0; pid = $PID } }
    $returned = @(Save-Evidence -Stage 'no-window' -Extra @{ extra = 'x' })
    $record = Save-Evidence -Stage 'passthru' -Shot 'passthru-shot' -PassThru
    $rows = @([System.IO.File]::ReadAllLines($evidenceJsonl) | ForEach-Object { $_ | ConvertFrom-Json })
    $first = $rows[0]
    $shotOk = if ($null -ne $first.screenshot) { (Test-Path -LiteralPath $first.screenshot) -and $found.Count -eq 0 } else { $found.Count -eq 2 -and $found[0] -like 'no-window: screenshot failed: *' }
    Report -Name 'save-evidence-record' -Ok ($rows.Count -eq 2 -and $first.stage -ceq 'no-window' -and $first.extra -ceq 'x' -and $first.foreground.pid -eq $PID -and $shotOk -and $first.iconic -eq $false -and $first.visible -eq $false -and $null -eq $first.PSObject.Properties['browserWindowAlive'] -and $null -eq $first.PSObject.Properties['browserWindow'] -and $null -eq $first.PSObject.Properties['geometry']) -Detail ("rows=$($rows.Count) screenshot=$($first.screenshot) problems=" + ($found -join '|'))
    Report -Name 'save-evidence-passthru' -Ok ($returned.Count -eq 0 -and $null -ne $record -and $record.stage -ceq 'passthru' -and ($null -eq $record.screenshot -or ([string]$record.screenshot).EndsWith('passthru-shot.png'))) -Detail "without: $($returned.Count) value(s); with: $($record.stage) $($record.screenshot)"
    if ($null -ne $first.screenshot) {
        Add-Type -AssemblyName System.Drawing
        $image = [System.Drawing.Image]::FromFile($first.screenshot)
        try { $shotWidth = $image.Width; $shotHeight = $image.Height } finally { $image.Dispose() }
        Write-Host ("info: screenshot {0}x{1} ({2})" -f $shotWidth, $shotHeight, $first.screenshot)
        # Physical pixels (DW-76, DW-120): the display mode from WMI does not depend on this process's DPI awareness, and
        # the virtual screen covers every monitor, so a DPI-unaware capture at 200% (a quarter) is smaller than it.
        $modes = @(Get-CimInstance Win32_VideoController | Where-Object { $_.CurrentHorizontalResolution -gt 0 })
        if ($modes.Count -eq 0) { Write-Host 'info: no display mode from Win32_VideoController; physical size not checked' }
        else {
            $modeWidth = ($modes | Measure-Object -Property CurrentHorizontalResolution -Maximum).Maximum
            $modeHeight = ($modes | Measure-Object -Property CurrentVerticalResolution -Maximum).Maximum
            Report -Name 'save-evidence-physical-pixels' -Ok ($shotWidth -ge $modeWidth -and $shotHeight -ge $modeHeight) -Detail "screenshot ${shotWidth}x${shotHeight}, display mode ${modeWidth}x${modeHeight}"
        }
    }
    Set-CheckContext -EvidenceDir (Join-Path $temp 'missing-dir') -EvidenceJsonl $evidenceJsonl
    $found.Clear()
    Save-Evidence -Stage 'bad-dir'
    Report -Name 'save-evidence-on-problem' -Ok ($found.Count -eq 1 -and $found[0] -like 'bad-dir: screenshot failed: *') -Detail ($found -join '|')

    # A real window: a minimized form of this process, then the same handle after the form is gone.
    Add-Type -AssemblyName System.Windows.Forms
    $geometrySeen = New-Object System.Collections.Generic.List[object]
    Set-CheckContext -EvidenceDir $evidenceDir -Geometry { param($Window) $geometrySeen.Add($Window); [ordered]@{ left = 7; coversMonitor = $true } }
    $form = New-Object System.Windows.Forms.Form
    $form.ShowInTaskbar = $false
    $form.WindowState = [System.Windows.Forms.FormWindowState]::Minimized
    $form.Show()
    [System.Windows.Forms.Application]::DoEvents()
    $handle = $form.Handle
    try { $shown = Save-Evidence -Stage 'window' -Window $handle -PassThru }
    finally { $form.Dispose() }
    [System.Windows.Forms.Application]::DoEvents()
    Report -Name 'save-evidence-window' -Ok ($shown.browserWindowAlive -eq $true -and $shown.iconic -eq $true -and $shown.visible -eq $true -and $shown.browserWindow -eq $handle.ToInt64() -and $shown.geometry.left -eq 7 -and $geometrySeen.Count -eq 1 -and [IntPtr]$geometrySeen[0] -eq $handle) -Detail ("alive=$($shown.browserWindowAlive) iconic=$($shown.iconic) visible=$($shown.visible) geometry=$($shown.geometry.left) callback=" + ($geometrySeen -join ','))
    $gone = Save-Evidence -Stage 'window-gone' -Window $handle -PassThru
    Report -Name 'save-evidence-window-gone' -Ok ($gone.browserWindowAlive -eq $false -and $gone.iconic -eq $false -and $gone.visible -eq $false) -Detail "alive=$($gone.browserWindowAlive) iconic=$($gone.iconic) visible=$($gone.visible)"

    # --- Get-MoonlightClientPath (ticket 10.3). ---

    $moonDefault = Join-Path 'C:\Program Files' 'Moonlight Game Streaming\Moonlight.exe'
    $moonCases = [ordered]@{
        'no settings.json'   = @{ json = $null; expected = $moonDefault }
        'unreadable'         = @{ json = '{ not json'; expected = $moonDefault }
        'no field'           = @{ json = '{}'; expected = $moonDefault }
        'null'               = @{ json = '{ "moonlightExe": null }'; expected = $moonDefault }
        'blank'              = @{ json = '{ "moonlightExe": "  " }'; expected = $moonDefault }
        'configured'         = @{ json = '{ "moonlightExe": "D:\\Games\\Moonlight.exe" }'; expected = 'D:\Games\Moonlight.exe' }
    }
    foreach ($name in $moonCases.Keys) {
        $moonDir = Join-Path $temp ('moon-' + ($name -replace '\W', '-'))
        [void](New-Item -ItemType Directory -Path $moonDir)
        if ($null -ne $moonCases[$name].json) { [System.IO.File]::WriteAllText((Join-Path $moonDir 'settings.json'), $moonCases[$name].json, (New-Object System.Text.UTF8Encoding $false)) }
        $moonGot = Get-MoonlightClientPath -ConfigDir $moonDir -ProgramFiles 'C:\Program Files'
        Report -Name "moonlight-client-path ($name)" -Ok ($moonGot -ceq $moonCases[$name].expected) -Detail "got '$moonGot', expected '$($moonCases[$name].expected)'"
    }

    # --- Helpers moved from check-native-tracer.ps1 (ticket 10.9). ---

    $sinceLog = Join-Path $temp 'since-log'
    [void](New-Item -ItemType Directory -Path $sinceLog)
    $sinceLines = @('{"msg":"start","pid":4242}', '{"msg":"a","n":1}', '{"msg":"b","n":2}', '{"msg":"a","n":3}')
    [System.IO.File]::WriteAllText((Join-Path $sinceLog 'mediastation-20260101.jsonl'), ($sinceLines -join "`n") + "`n", (New-Object System.Text.UTF8Encoding $false))
    Set-CheckContext -LogsDir $sinceLog
    $sinceAll = @(Get-RunEntriesSince -ProcessId 4242 -Mark 2)
    $sinceOne = @(Get-RunEntriesSince -ProcessId 4242 -Mark 1 -Msg 'a')
    Report -Name 'run-entries-since' -Ok ($sinceAll.Count -eq 2 -and $sinceAll[0].n -eq 2 -and $sinceOne.Count -eq 2 -and $sinceOne[1].n -eq 3 -and @(Get-RunEntriesSince -ProcessId 4242 -Mark 9).Count -eq 0) -Detail "all $($sinceAll.Count), one $($sinceOne.Count)"
    $failedWarn = '{"msg":"appStateChanged","level":"warn","data":{"from":"foreground","to":"failed"}}' | ConvertFrom-Json
    $failedInfo = '{"msg":"appStateChanged","level":"info","data":{"to":"failed"}}' | ConvertFrom-Json
    $toBackground = '{"msg":"appStateChanged","level":"warn","data":{"to":"background"}}' | ConvertFrom-Json
    $otherName = '{"msg":"commandFailed","level":"warn","data":{"to":"failed"}}' | ConvertFrom-Json
    $noData = '{"msg":"appStateChanged","level":"warn"}' | ConvertFrom-Json
    $upperTo = '{"msg":"appStateChanged","level":"warn","data":{"to":"Failed"}}' | ConvertFrom-Json
    Report -Name 'failed-state-entry' -Ok ((Test-FailedStateEntry -Entry $failedWarn) -and -not (Test-FailedStateEntry -Entry $failedInfo) -and -not (Test-FailedStateEntry -Entry $toBackground) -and -not (Test-FailedStateEntry -Entry $otherName) -and -not (Test-FailedStateEntry -Entry $noData) -and -not (Test-FailedStateEntry -Entry $upperTo) -and -not (Test-FailedStateEntry -Entry $null)) -Detail 'the rule let a wrong entry through or refused the right one'
    # Ticket 11.5: the rule of the five *Dropped entries and what an adoption window leaves in a log.
    function New-Entry { param([string]$Msg, [string]$Level, [hashtable]$Data) return ([ordered]@{ msg = $Msg; level = $Level; data = $Data } | ConvertTo-Json -Depth 4 | ConvertFrom-Json) }
    $dropOk = @(
        (New-Entry 'pageActionDropped' 'info' @{ appId = 'a'; result = 'noRuntime'; reason = 'adoptionPending' }),
        (New-Entry 'pageBackDropped' 'warn' @{ appId = 'a'; result = 'version'; reason = 'version' }),
        (New-Entry 'pagePrepareCloseDropped' 'info' @{ appId = 'a'; result = 'noChannel'; reason = 'noChannel' }),
        (New-Entry 'pagePauseDropped' 'warn' @{ appId = 'a'; result = 'sendFailed'; reason = 'sendFailed' }),
        (New-Entry 'appStateChanged' 'info' @{ appId = 'a'; to = 'foreground' })
    )
    Report -Name 'drop-entry-rule-accepts' -Ok (@(Get-DropEntryProblems -Entries $dropOk).Count -eq 0) -Detail ((Get-DropEntryProblems -Entries $dropOk) -join '; ')
    $dropBad = @{
        'no-result' = (New-Entry 'pageOskDropped' 'info' @{ appId = 'a'; reason = 'adoptionPending' })
        'warn-with-adoption' = (New-Entry 'pageActionDropped' 'warn' @{ appId = 'a'; result = 'noSession'; reason = 'adoptionPending' })
        'adoption-for-a-live-page' = (New-Entry 'pageBackDropped' 'info' @{ appId = 'a'; result = 'version'; reason = 'adoptionPending' })
        'reason-is-not-the-result' = (New-Entry 'pagePauseDropped' 'warn' @{ appId = 'a'; result = 'noChannel'; reason = 'sendFailed' })
        'empty-result' = (New-Entry 'pagePrepareCloseDropped' 'warn' @{ appId = 'a'; result = ''; reason = 'noSession' })
    }
    foreach ($name in $dropBad.Keys) {
        Report -Name "drop-entry-rule-refuses-$name" -Ok (@(Get-DropEntryProblems -Entries @($dropBad[$name])).Count -eq 1) -Detail "problems: $(@(Get-DropEntryProblems -Entries @($dropBad[$name])) -join '; ')"
    }
    $windowClean = @(
        (New-Entry 'appStateChanged' 'info' @{ appId = 'a'; from = 'starting'; to = 'foreground' }),
        (New-Entry 'backTimeout' 'info' @{ appId = 'a'; cmdId = 4; reason = 'adoptionPending' }),
        (New-Entry 'pageActionDropped' 'info' @{ appId = 'a'; result = 'noRuntime'; reason = 'adoptionPending' }),
        (New-Entry 'pauseResolved' 'info' @{ appId = 'a'; outcome = 'dropped'; reason = 'adoptionPending' }),
        (New-Entry 'backTimeout' 'warn' @{ appId = 'other'; cmdId = 5 })
    )
    $clean = Get-AdoptionWindowProblems -Entries $windowClean -AppId 'a'
    Report -Name 'adoption-window-clean' -Ok (@($clean.Problems).Count -eq 0 -and $clean.Branch -ceq 'starting' -and $clean.BackTimeouts -eq 1 -and $clean.Dropped -eq 1) -Detail ("problems [{0}] branch {1} back {2} dropped {3}" -f (@($clean.Problems) -join '; '), $clean.Branch, $clean.BackTimeouts, $clean.Dropped)
    $resumed = Get-AdoptionWindowProblems -Entries @((New-Entry 'appStateChanged' 'info' @{ appId = 'a'; from = 'background'; to = 'foreground' })) -AppId 'a'
    $none = Get-AdoptionWindowProblems -Entries @((New-Entry 'appStateChanged' 'info' @{ appId = 'a'; from = 'notRunning'; to = 'background' })) -AppId 'a'
    Report -Name 'adoption-window-branches' -Ok ($resumed.Branch -ceq 'resumed' -and $none.Branch -ceq 'none') -Detail "resumed $($resumed.Branch), none $($none.Branch)"
    $windowBad = @{
        'warn-back-timeout' = @((New-Entry 'backTimeout' 'warn' @{ appId = 'a'; cmdId = 4 }))
        'info-back-timeout-without-reason' = @((New-Entry 'backTimeout' 'info' @{ appId = 'a'; cmdId = 4 }))
        'warn-pause-resolved' = @((New-Entry 'pauseResolved' 'warn' @{ appId = 'a'; outcome = 'timeout' }))
        'warn-close-resolved' = @((New-Entry 'closeResolved' 'warn' @{ appId = 'a'; outcome = 'timeout' }))
        'warn-dropped' = @((New-Entry 'pageBackDropped' 'warn' @{ appId = 'a'; result = 'noRuntime'; reason = 'noRuntime' }))
        'window-expired' = @((New-Entry 'adoptionWindowExpired' 'warn' @{ appId = 'a' }))
    }
    foreach ($name in $windowBad.Keys) {
        $found = Get-AdoptionWindowProblems -Entries $windowBad[$name] -AppId 'a'
        Report -Name "adoption-window-refuses-$name" -Ok (@($found.Problems).Count -ge 1) -Detail 'the rule let the entry through'
    }
    $slowDir = Join-Path $temp 'slow'
    $slow = $null
    try {
        $slow = Start-SlowPageServer -DelayMs 700 -ScriptDir $slowDir
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $client = New-Object System.Net.WebClient
        $client.Proxy = $null
        try { $page = $client.DownloadString("http://127.0.0.1:$($slow.port)/") } finally { $client.Dispose() }
        Report -Name 'slow-page-server' -Ok ($slow.port -gt 0 -and $page -like '*slow page*' -and $clock.ElapsedMilliseconds -ge 600) -Detail "port $($slow.port), $($clock.ElapsedMilliseconds) ms, page '$page'"
    }
    finally {
        if ($null -ne $slow) { Stop-SlowPageServer -ServerPid $slow.pid }
    }
    $slowStopped = $null -ne $slow -and (Wait-For -Seconds 5 -Condition { $null -eq (Get-Process -Id $slow.pid -ErrorAction SilentlyContinue) })
    Report -Name 'slow-page-server-stopped' -Ok $slowStopped -Detail 'the server process is still alive'
    $driverApp = Join-Path $temp 'slow-app'
    $manifestPath = Write-SlowPageDriver -AppDir $driverApp -Service 'slow-check' -Port 4321
    $manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    Report -Name 'slow-page-driver' -Ok ($manifestPath -like '*page\drivers\slow-check\manifest.json' -and $manifest.service -ceq 'slow-check' -and @($manifest.matches) -ceq 'http://127.0.0.1/*' -and $manifest.startUrl -ceq 'http://127.0.0.1:4321/') -Detail ($manifest | ConvertTo-Json -Compress)
    Report -Name 'window-title-text-no-window' -Ok ((Get-WindowTitleText -Handle ([IntPtr]::Zero)) -ceq '') -Detail 'a zero handle has a title'
    $shellLines = @('{"msg":"start","pid":4243}', '{"msg":"managedShell","data":{"hwnd":1234}}')
    [System.IO.File]::WriteAllText((Join-Path $sinceLog 'mediastation-20260102.jsonl'), ($shellLines -join "`n") + "`n", (New-Object System.Text.UTF8Encoding $false))
    $shellApp = [pscustomobject]@{ Id = 4243; MainWindowHandle = [IntPtr]77 }
    $noShellApp = [pscustomobject]@{ Id = 9999; MainWindowHandle = [IntPtr]88 }
    Report -Name 'managed-shell-handle' -Ok ((Get-ManagedShellHandle -App $shellApp) -eq [IntPtr]1234) -Detail 'the managedShell entry did not win'
    Report -Name 'managed-shell-handle-fallback' -Ok ((Get-ManagedShellHandle -App $noShellApp) -eq [IntPtr]88) -Detail 'no managedShell entry did not fall back to the main window'
    $script:titleReads = 0
    $lateTitle = Wait-WindowTitle -Handle ([IntPtr]1) -Contains 'check-file' -Seconds 5 -TitleReader { $script:titleReads++; if ($script:titleReads -lt 4) { 'Notepad' } else { 'check-file.txt - Notepad' } }
    Report -Name 'wait-window-title-late' -Ok ($lateTitle -ceq 'check-file.txt - Notepad' -and $script:titleReads -eq 4) -Detail "title '$lateTitle' after $($script:titleReads) reads"
    $neverTitle = Wait-WindowTitle -Handle ([IntPtr]1) -Contains 'check-file' -Seconds 0.3 -TitleReader { 'Notepad' }
    Report -Name 'wait-window-title-never' -Ok ($neverTitle -ceq 'Notepad') -Detail "title '$neverTitle'"
    Report -Name 'wait-window-title-no-window' -Ok ((Wait-WindowTitle -Handle ([IntPtr]::Zero) -Contains 'x' -Seconds 0.3) -ceq '') -Detail 'a zero handle has a title'
    Report -Name 'popup-host-class' -Ok ((Test-PopupHostClass -ClassName 'Microsoft.UI.Content.PopupWindowSiteBridge') -and (Test-PopupHostClass -ClassName 'Microsoft.UI.Content.PopupWindowSiteBridge2') -and -not (Test-PopupHostClass -ClassName '#32770') -and -not (Test-PopupHostClass -ClassName 'Notepad') -and -not (Test-PopupHostClass -ClassName '') -and -not (Test-PopupHostClass -ClassName 'My.Microsoft.UI.Content.PopupWindowSiteBridge')) -Detail 'the popup host of a packaged Notepad was taken for a dialog, or a dialog for a popup host'
    Report -Name 'notepad-process-count' -Ok ((Get-NotepadProcessCount) -is [int]) -Detail 'not an int'
    # --- Stop-Profile. ---

    $script:profileCalls = 0
    $roots = @([pscustomobject]@{ ProcessId = $deadPid; CommandLine = 'msedge.exe --user-data-dir=C:\x' })
    # The first call lists the roots; later ones only those still alive, as a real process list would.
    $listing = { $script:profileCalls++; if ($script:profileCalls -eq 1) { return $roots }; @($roots | Where-Object { $null -ne (Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue) }) }
    $thrown = $null
    try { Stop-Profile -ProfileProcesses $listing } catch { $thrown = $_.Exception.Message }
    Report -Name 'stop-profile-dead-root' -Ok ($null -eq $thrown -and $script:profileCalls -ge 2) -Detail "thrown: $thrown; calls $($script:profileCalls)"
    $rootInfo = New-Object System.Diagnostics.ProcessStartInfo 'ping.exe', '-n 600 127.0.0.1'
    $rootInfo.CreateNoWindow = $true
    $rootInfo.UseShellExecute = $false
    $rootInfo.RedirectStandardOutput = $true
    $liveRoot = [System.Diagnostics.Process]::Start($rootInfo)
    $script:profileCalls = 0
    $roots = @([pscustomobject]@{ ProcessId = $liveRoot.Id; CommandLine = 'msedge.exe --user-data-dir=C:\x' })
    Set-CheckContext -ProfileProcesses $listing
    $thrown = $null
    try { Stop-Profile } catch { $thrown = $_.Exception.Message }
    Report -Name 'stop-profile-live-root' -Ok ($null -eq $thrown -and $liveRoot.WaitForExit(0) -and $null -eq (Get-Process -Id $liveRoot.Id -ErrorAction SilentlyContinue)) -Detail "thrown: $thrown; exited $($liveRoot.HasExited)"
    Set-CheckContext -ProfileProcesses $null
    $thrown = $null
    try { Stop-Profile } catch { $thrown = $_.Exception.Message }
    Report -Name 'stop-profile-no-callback' -Ok ($thrown -like 'Stop-Profile: no ProfileProcesses callback*') -Detail "thrown: $thrown"
}
finally {
    if ($null -ne $sleeper -and -not $sleeper.HasExited) { try { $sleeper.Kill() } catch { } }
    if ($null -ne $liveRoot -and -not $liveRoot.HasExited) { try { $liveRoot.Kill() } catch { } }
    Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
}

if ($failures -gt 0) { Write-Host "FAILED: $failures problem(s)"; exit 1 }
Write-Host 'All module cases passed.'
exit 0
