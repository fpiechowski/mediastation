<#
.SYNOPSIS
    Ticket 7.8 (AD-23, R4): builds, prints and, only on the explicit command of a person, registers the Task Scheduler task `MediaStation-DriftProbe`,
    the trigger of the nightly drift probe (`tools/live-run.ps1 -Trigger probe`, ticket 7.7).

.DESCRIPTION
    The task has one trigger and one action, nothing more:
      - Principal: the current user, LogonType Interactive ("only when the user is logged on"), RunLevel Limited.
      - Trigger: one daily trigger at the hour of `windowStart` of tools/drift-probe.config.json, as local time with no zone (a UTC `Z` time would drift one hour at a change of the clock).
      - Action: `powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "<main checkout>\tools\live-run.ps1" -Trigger probe`, working folder = the main checkout.
        The main checkout is the parent of `git rev-parse --path-format=absolute --git-common-dir`, so a run from a linked worktree still names it (the live run refuses to start in a worktree).
      - Settings: WakeToRun false, StartWhenAvailable false, ExecutionTimeLimit = `taskTimeLimitMinutes` of the config (1 to 1440; default 120), RestartCount 0, MultipleInstances IgnoreNew.
      - Description: one fixed text with no account data and no profile name.
    The window (`windowStart`, `windowEnd`) comes from the measurement (ticket 7.9). With no window, or a wrong one, the script refuses: it never invents an hour.
    The format and the rules of the window are those of `parseWindow` in tools/drift-probe-summary.mjs (`HH:mm`, start not equal to end).

    Modes (one at a time):
      (none)       Builds the definition in memory (`New-ScheduledTask*`), checks every setting (Get-DriftProbeTaskProblems), prints it and ends. Nothing is registered or changed.
      -Register    The only mode that registers. It is a step of a person. An agent never runs it: the task waits for the decision of the user about the settings of the night.
                   It registers only a definition that passes the same checks as -SelfTest, with the name `MediaStation-DriftProbe` and -Force.
      -Unregister  Removes the task `MediaStation-DriftProbe` (the exact name, no wildcard) and nothing else. No window is needed.
      -SelfTest    Builds the definition in memory, checks every setting and every refusal through a fake task scheduler, and ends. It calls no cmdlet that registers or removes a task.
                   Its two child processes run this script in the print mode (never with -Register or -Unregister); the self-test reads the state of the task before and after them, read only.

    -ConfigPath names another config file; it is allowed only with the print mode (a person or a test looks at another window).

    Output lines: `REFUSED <reason>: <detail>` (reasons: no-window, bad-window, bad-config, no-repo, bad-switches, bad-definition), `TASK`, `TRIGGER`, `ACTION`, `PRINCIPAL`, `SETTINGS`,
    then `NOT-REGISTERED (use -Register)` (print), `REGISTERED MediaStation-DriftProbe` (-Register), `UNREGISTERED MediaStation-DriftProbe` or `NOT-REGISTERED MediaStation-DriftProbe` (-Unregister),
    `ERROR register: ...` or `ERROR unregister: ...`. -SelfTest prints `CASE PASS|FAIL <case>` lines (Write-CaseResult) and `SELFTEST PASS|FAIL (<n> cases)`.
    Exit codes: 0 = printed, registered, removed, no task to remove, or SELFTEST PASS; 1 = an error of the task scheduler or SELFTEST FAIL; 2 = a refusal.

    Windows PowerShell 5.1 and PowerShell 7 both run the script. The gate runs -SelfTest in both (tools/run-all-check-selftests.ps1 takes this file by its name).

.PARAMETER Register
    Registers the task. A step of a person; no agent runs it.

.PARAMETER Unregister
    Removes the task `MediaStation-DriftProbe`.

.PARAMETER SelfTest
    Checks the script itself; registers and removes nothing.

.PARAMETER ConfigPath
    Another config file for the print mode.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/register-drift-probe-task.ps1 -SelfTest
#>
param(
    [switch]$Register,
    [switch]$Unregister,
    [switch]$SelfTest,
    [string]$ConfigPath = ''
)

$ErrorActionPreference = 'Stop'
$script:DriftProbeSelf = $PSCommandPath
$script:DriftProbeScriptRoot = $PSScriptRoot
$script:DriftProbeTaskName = 'MediaStation-DriftProbe'
$script:DriftProbeDescription = 'MediaStation drift probe (AD-23): one live run with -Trigger probe per night.'
$script:DriftProbeDefaultLimitMinutes = 120
$script:DriftProbeTimePattern = '^([01][0-9]|2[0-3]):([0-5][0-9])\z'
$script:DriftProbeInvariant = [System.Globalization.CultureInfo]::InvariantCulture

# --- The switches ---

function Get-DriftProbeSwitchProblem {
    # '' when the switches are allowed together, else the reason of the refusal `bad-switches`.
    param([bool]$IsRegister, [bool]$IsUnregister, [bool]$IsSelfTest, [string]$Path = '')
    $modes = @(@($IsRegister, $IsUnregister, $IsSelfTest) | Where-Object { $_ }).Count
    if ($modes -gt 1) { return '-Register, -Unregister and -SelfTest exclude each other' }
    if ($Path -ne '' -and $modes -gt 0) { return '-ConfigPath is only for the print mode (no other switch)' }
    return ''
}

function Resolve-DriftProbeMode {
    # The mode of a run from the switches: Register, Unregister or Print (no switch). The switches that exclude each other are refused before (Get-DriftProbeSwitchProblem).
    param([bool]$IsRegister, [bool]$IsUnregister)
    if ($IsRegister) { return 'Register' }
    if ($IsUnregister) { return 'Unregister' }
    return 'Print'
}

# --- The config: the window and the time limit (the rules of parseWindow in tools/drift-probe-summary.mjs) ---

function Test-DriftProbeEmpty {
    param($Value)
    return ($null -eq $Value) -or (($Value -is [string]) -and $Value.Trim() -eq '')
}

function Get-DriftProbeConfigValue {
    # The value of a property of the parsed config; $null for a missing property or a config that is not an object.
    param($Config, [string]$Name)
    if ($null -eq $Config -or $Config -isnot [System.Management.Automation.PSCustomObject]) { return $null }
    $property = $Config.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return $property.Value
}

function ConvertTo-DriftProbeTime {
    param($Value, [string]$Key)
    if ($Value -isnot [string]) { return [pscustomobject]@{ Ok = $false; Detail = "$Key must be a string HH:mm"; Hour = 0; Minute = 0 } }
    $match = [regex]::Match($Value.Trim(), $script:DriftProbeTimePattern)
    if (-not $match.Success) {
        $shown = $Value
        if ($shown.Length -gt 40) { $shown = $shown.Substring(0, 40) }
        return [pscustomobject]@{ Ok = $false; Detail = ("$Key is not HH:mm: '{0}'" -f ($shown -replace '[\r\n]', ' ')); Hour = 0; Minute = 0 }
    }
    return [pscustomobject]@{ Ok = $true; Detail = ''; Hour = [int]$match.Groups[1].Value; Minute = [int]$match.Groups[2].Value }
}

function Get-DriftProbeTaskSettings {
    # The window and the time limit of a parsed config: { Ok; Reason; Detail; Start; Hour; Minute; LimitMinutes }. Reasons: no-window, bad-window, bad-config.
    param($Config)
    $refuse = { param([string]$Reason, [string]$Detail) return [pscustomobject]@{ Ok = $false; Reason = $Reason; Detail = $Detail; Start = ''; Hour = 0; Minute = 0; LimitMinutes = 0 } }
    $windowStart = Get-DriftProbeConfigValue -Config $Config -Name 'windowStart'
    $windowEnd = Get-DriftProbeConfigValue -Config $Config -Name 'windowEnd'
    if ((Test-DriftProbeEmpty $windowStart) -or (Test-DriftProbeEmpty $windowEnd)) { return (& $refuse 'no-window' 'windowStart or windowEnd is not set (the window comes from the measurement)') }
    $start = ConvertTo-DriftProbeTime -Value $windowStart -Key 'windowStart'
    if (-not $start.Ok) { return (& $refuse 'bad-window' $start.Detail) }
    $end = ConvertTo-DriftProbeTime -Value $windowEnd -Key 'windowEnd'
    if (-not $end.Ok) { return (& $refuse 'bad-window' $end.Detail) }
    if ($start.Hour * 60 + $start.Minute -eq $end.Hour * 60 + $end.Minute) { return (& $refuse 'bad-window' 'windowStart equals windowEnd') }
    $limit = $script:DriftProbeDefaultLimitMinutes
    $raw = Get-DriftProbeConfigValue -Config $Config -Name 'taskTimeLimitMinutes'
    if ($null -ne $raw) {
        if (($raw -isnot [int] -and $raw -isnot [long]) -or $raw -lt 1 -or $raw -gt 1440) { return (& $refuse 'bad-config' 'taskTimeLimitMinutes must be a whole number from 1 to 1440') }
        $limit = [int]$raw
    }
    return [pscustomobject]@{ Ok = $true; Reason = ''; Detail = ''; Start = ('{0:00}:{1:00}' -f $start.Hour, $start.Minute); Hour = $start.Hour; Minute = $start.Minute; LimitMinutes = $limit }
}

function Read-DriftProbeTaskConfig {
    # Reads the config file and gives Get-DriftProbeTaskSettings of it. A file that is missing or is not JSON is `bad-config`.
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return [pscustomobject]@{ Ok = $false; Reason = 'bad-config'; Detail = "the config file does not exist: $Path"; Start = ''; Hour = 0; Minute = 0; LimitMinutes = 0 } }
    $config = $null
    # A relative path is read from the location of PowerShell, which is not always the current folder of the process (.NET).
    try { $config = ConvertFrom-Json -InputObject ([System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $Path).ProviderPath)) -ErrorAction Stop }
    catch { return [pscustomobject]@{ Ok = $false; Reason = 'bad-config'; Detail = "the config file is not valid JSON: $Path"; Start = ''; Hour = 0; Minute = 0; LimitMinutes = 0 } }
    return (Get-DriftProbeTaskSettings -Config $config)
}

# --- The main checkout ---

function Invoke-DriftProbeGit {
    # `git` with -Arguments and with no GIT_* variable of this process (a parent such as a hook of git sets GIT_DIR and would send the call to another repository). { ExitCode; Lines }, never a throw.
    param([string[]]$Arguments)
    $saved = [ordered]@{}
    foreach ($entry in @([Environment]::GetEnvironmentVariables().GetEnumerator())) {
        if ([string]$entry.Key -like 'GIT_*') { $saved[[string]$entry.Key] = [string]$entry.Value }
    }
    $savedPreference = $ErrorActionPreference
    $savedEncoding = $null
    $lines = New-Object System.Collections.Generic.List[string]
    $code = -1
    try {
        foreach ($name in @($saved.Keys)) { Remove-Item -LiteralPath "Env:\$name" -ErrorAction SilentlyContinue }
        # The path of a folder is UTF-8 in the output of git; the console of Windows PowerShell 5.1 may read another code page.
        try { $savedEncoding = [Console]::OutputEncoding; [Console]::OutputEncoding = (New-Object System.Text.UTF8Encoding $false) } catch { $savedEncoding = $null }
        $ErrorActionPreference = 'Continue'
        try {
            foreach ($item in @(& git @Arguments 2>$null)) { $lines.Add(([string]$item).TrimEnd("`r")) }
            $code = $LASTEXITCODE
        }
        catch { $code = -1 }
    }
    finally {
        $ErrorActionPreference = $savedPreference
        if ($null -ne $savedEncoding) { try { [Console]::OutputEncoding = $savedEncoding } catch { } }
        foreach ($name in @($saved.Keys)) { [Environment]::SetEnvironmentVariable([string]$name, [string]$saved[$name]) }
    }
    return [pscustomobject]@{ ExitCode = $code; Lines = $lines.ToArray() }
}

function Get-DriftProbeRepoRootFromGit {
    # Pure. The main checkout from the answer of `git rev-parse --path-format=absolute --git-common-dir`: the parent of the one line `<drive>:/<folder>/.git`. '' for any other answer.
    param([int]$ExitCode, [string[]]$Lines)
    if ($ExitCode -ne 0 -or @($Lines).Count -ne 1) { return '' }
    $line = [string]$Lines[0]
    if ($line -notmatch '^[A-Za-z]:[\\/]') { return '' }
    $full = [System.IO.Path]::GetFullPath($line).TrimEnd('\', '/')
    if ((Split-Path -Leaf $full) -ine '.git') { return '' }
    return (Split-Path -Parent $full)
}

function Get-DriftProbeRepoRoot {
    # The main checkout of the repository that holds the folder -Start (also from a linked worktree); '' when git gives no answer. -Git is a seam: a script block that takes the git arguments and returns { ExitCode; Lines }.
    param([string]$Start, [scriptblock]$Git = $null)
    $arguments = @('-C', $Start, 'rev-parse', '--path-format=absolute', '--git-common-dir')
    if ($null -eq $Git) { $answer = Invoke-DriftProbeGit -Arguments $arguments } else { $answer = & $Git $arguments }
    return (Get-DriftProbeRepoRootFromGit -ExitCode ([int]$answer.ExitCode) -Lines @($answer.Lines))
}

# --- The definition ---

function Get-DriftProbeActionArguments {
    param([string]$RepoRoot)
    return ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "{0}" -Trigger probe' -f ($RepoRoot.TrimEnd('\', '/') + '\tools\live-run.ps1'))
}

function Get-DriftProbeLimitText {
    param([int]$Minutes)
    return [System.Xml.XmlConvert]::ToString([TimeSpan]::FromMinutes($Minutes))
}

function New-DriftProbeTaskDefinition {
    # The task in memory (New-ScheduledTask*; nothing is registered). -Window is the result of Get-DriftProbeTaskSettings.
    param($Window, [string]$RepoRoot)
    $root = $RepoRoot.TrimEnd('\', '/')
    $today = Get-Date
    $at = [datetime]::new($today.Year, $today.Month, $today.Day, [int]$Window.Hour, [int]$Window.Minute, 0)
    $trigger = New-ScheduledTaskTrigger -Daily -At $at
    # The local time with no zone: a trigger with a `Z` time keeps its UTC hour, so it leaves the window when the clock changes.
    $trigger.StartBoundary = $at.ToString('yyyy-MM-ddTHH:mm:ss', $script:DriftProbeInvariant)
    $action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument (Get-DriftProbeActionArguments -RepoRoot $root) -WorkingDirectory $root
    $principal = New-ScheduledTaskPrincipal -UserId ([System.Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive -RunLevel Limited
    $settings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::FromMinutes([int]$Window.LimitMinutes)) -MultipleInstances IgnoreNew
    return (New-ScheduledTask -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description $script:DriftProbeDescription)
}

function Get-DriftProbeTaskProblems {
    # Every way in which -Task is not the task of AD-23 for -Window and -RepoRoot; an empty list when it is right. Each problem names the setting.
    param($Task, $Window, [string]$RepoRoot)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $Task) { return @('Task: there is no definition') }
    $root = $RepoRoot.TrimEnd('\', '/')

    # The fixed text has no account data (a case of the self-test checks that), so an exact comparison also keeps an at sign and a user name out.
    if ([string]$Task.Description -cne $script:DriftProbeDescription) { $problems.Add('Description: it is not the fixed text') }

    $triggers = @($Task.Triggers)
    if ($triggers.Count -ne 1) { $problems.Add("Triggers: $($triggers.Count) triggers, expected 1") }
    else {
        $trigger = $triggers[0]
        $class = [string]$trigger.CimClass.CimClassName
        if ($class -cne 'MSFT_TaskDailyTrigger') { $problems.Add("Trigger.Type: $class, expected a daily trigger (MSFT_TaskDailyTrigger)") }
        elseif ([int]$trigger.DaysInterval -ne 1) { $problems.Add("Trigger.DaysInterval: $($trigger.DaysInterval), expected 1") }
        $pattern = '^[0-9]{4}-[0-9]{2}-[0-9]{2}T' + ('{0:00}:{1:00}' -f [int]$Window.Hour, [int]$Window.Minute) + ':00\z'
        if ([string]$trigger.StartBoundary -cnotmatch $pattern) { $problems.Add("Trigger.StartBoundary: '$($trigger.StartBoundary)', expected the local time $($Window.Start):00 with no zone") }
    }

    $actions = @($Task.Actions)
    if ($actions.Count -ne 1) { $problems.Add("Actions: $($actions.Count) actions, expected 1") }
    else {
        $action = $actions[0]
        if ([string]$action.Execute -cne 'powershell.exe') { $problems.Add("Action.Execute: '$($action.Execute)', expected powershell.exe") }
        $expected = Get-DriftProbeActionArguments -RepoRoot $root
        if ([string]$action.Arguments -cne $expected) { $problems.Add("Action.Arguments: '$($action.Arguments)', expected '$expected'") }
        if ([string]$action.WorkingDirectory -ine $root) { $problems.Add("Action.WorkingDirectory: '$($action.WorkingDirectory)', expected '$root'") }
    }

    $principal = $Task.Principal
    if ($null -eq $principal) { $problems.Add('Principal: there is none') }
    else {
        if ([string]$principal.LogonType -cne 'Interactive') { $problems.Add("Principal.LogonType: $($principal.LogonType), expected Interactive") }
        if ([string]$principal.RunLevel -cne 'Limited') { $problems.Add("Principal.RunLevel: $($principal.RunLevel), expected Limited") }
        if ([string]::IsNullOrWhiteSpace([string]$principal.UserId)) { $problems.Add('Principal.UserId: it is empty') }
    }

    $settings = $Task.Settings
    if ($null -eq $settings) { $problems.Add('Settings: there are none') }
    else {
        if ([bool]$settings.WakeToRun) { $problems.Add('Settings.WakeToRun: true, expected false') }
        if ([bool]$settings.StartWhenAvailable) { $problems.Add('Settings.StartWhenAvailable: true, expected false') }
        $limit = [string]$settings.ExecutionTimeLimit
        $expectedLimit = Get-DriftProbeLimitText -Minutes ([int]$Window.LimitMinutes)
        if ($limit -eq '' -or $limit -ceq 'PT0S') { $problems.Add('Settings.ExecutionTimeLimit: empty or zero, expected a limit') }
        elseif ($limit -cne $expectedLimit) { $problems.Add("Settings.ExecutionTimeLimit: $limit, expected $expectedLimit") }
        if ([int]$settings.RestartCount -ne 0) { $problems.Add("Settings.RestartCount: $($settings.RestartCount), expected 0") }
        if ([string]$settings.MultipleInstances -cne 'IgnoreNew') { $problems.Add("Settings.MultipleInstances: $($settings.MultipleInstances), expected IgnoreNew") }
    }
    return $problems.ToArray()
}

function Format-DriftProbeTaskDefinition {
    # The lines TASK, TRIGGER, ACTION, PRINCIPAL and SETTINGS of a definition that passed Get-DriftProbeTaskProblems.
    param($Task)
    $trigger = @($Task.Triggers)[0]
    $action = @($Task.Actions)[0]
    $at = ''
    $boundary = [regex]::Match([string]$trigger.StartBoundary, 'T([0-9]{2}:[0-9]{2})')
    if ($boundary.Success) { $at = $boundary.Groups[1].Value }
    return @(
        ('TASK {0}: {1}' -f $script:DriftProbeTaskName, $Task.Description),
        ('TRIGGER daily at={0} daysInterval={1} startBoundary={2}' -f $at, $trigger.DaysInterval, $trigger.StartBoundary),
        ('ACTION {0} {1} (working folder {2})' -f $action.Execute, $action.Arguments, $action.WorkingDirectory),
        ('PRINCIPAL {0} logon={1} runLevel={2}' -f $Task.Principal.UserId, $Task.Principal.LogonType, $Task.Principal.RunLevel),
        ('SETTINGS wakeToRun={0} startWhenAvailable={1} executionTimeLimit={2} restartCount={3} multipleInstances={4}' -f $Task.Settings.WakeToRun, $Task.Settings.StartWhenAvailable, $Task.Settings.ExecutionTimeLimit, $Task.Settings.RestartCount, $Task.Settings.MultipleInstances)
    )
}

# --- The task scheduler seam ---

function New-DriftProbeRealScheduler {
    # The only place that registers or removes a task. Only the exact name MediaStation-DriftProbe reaches it (Invoke-DriftProbeTaskCommand passes the constant).
    return @{
        Get        = { param([string]$Name) return (Get-ScheduledTask -TaskName $Name -ErrorAction SilentlyContinue) }
        Register   = { param([string]$Name, $Definition) [void](Register-ScheduledTask -TaskName $Name -InputObject $Definition -Force -ErrorAction Stop) }
        Unregister = { param([string]$Name) Unregister-ScheduledTask -TaskName $Name -Confirm:$false -ErrorAction Stop }
    }
}

function New-DriftProbeResult {
    param([int]$Code, $Lines)
    return [pscustomobject]@{ Code = $Code; Lines = @($Lines) }
}

function Get-DriftProbeShortMessage {
    param($ErrorRecord)
    return (([string]$ErrorRecord.Exception.Message) -replace '\s+', ' ').Trim()
}

function Invoke-DriftProbeTaskCommand {
    # One run of the script without -SelfTest. -Mode is Print, Register or Unregister. Returns { Code; Lines }.
    # Test seams: -Scheduler (a hashtable of Get, Register, Unregister script blocks), -RepoRoot (the main checkout), -Git (see Get-DriftProbeRepoRoot), -DefinitionBuilder ({ param($Window, $RepoRoot) } returning a task).
    param([string]$Mode, [string]$Path = '', $Scheduler, [string]$RepoRoot = '', [scriptblock]$Git = $null, [scriptblock]$DefinitionBuilder = $null)
    $name = $script:DriftProbeTaskName
    $lines = New-Object System.Collections.Generic.List[string]

    if ($Mode -ceq 'Unregister') {
        try {
            $get = $Scheduler.Get
            $existing = & $get $name
            if ($null -eq $existing) { $lines.Add("NOT-REGISTERED $name"); return (New-DriftProbeResult 0 $lines.ToArray()) }
            $remove = $Scheduler.Unregister
            & $remove $name
            $lines.Add("UNREGISTERED $name")
            return (New-DriftProbeResult 0 $lines.ToArray())
        }
        catch { return (New-DriftProbeResult 1 @('ERROR unregister: ' + (Get-DriftProbeShortMessage $_))) }
    }

    if ($Path -eq '') { $Path = Join-Path $script:DriftProbeScriptRoot 'drift-probe.config.json' }
    $window = Read-DriftProbeTaskConfig -Path $Path
    if (-not $window.Ok) { return (New-DriftProbeResult 2 @("REFUSED $($window.Reason): $($window.Detail)")) }
    if ($RepoRoot -eq '') { $RepoRoot = Get-DriftProbeRepoRoot -Start $script:DriftProbeScriptRoot -Git $Git }
    if ($RepoRoot -eq '') { return (New-DriftProbeResult 2 @("REFUSED no-repo: git gave no main checkout for $($script:DriftProbeScriptRoot)")) }

    try {
        if ($null -eq $DefinitionBuilder) { $task = New-DriftProbeTaskDefinition -Window $window -RepoRoot $RepoRoot } else { $task = & $DefinitionBuilder $window $RepoRoot }
    }
    catch { return (New-DriftProbeResult 1 @('ERROR build: ' + (Get-DriftProbeShortMessage $_))) }
    $problems = @(Get-DriftProbeTaskProblems -Task $task -Window $window -RepoRoot $RepoRoot)
    if ($problems.Count -gt 0) { return (New-DriftProbeResult 2 @('REFUSED bad-definition: ' + ($problems -join '; '))) }

    foreach ($line in @(Format-DriftProbeTaskDefinition -Task $task)) { $lines.Add($line) }
    if ($Mode -ceq 'Register') {
        try {
            $add = $Scheduler.Register
            & $add $name $task
        }
        catch { $lines.Add('ERROR register: ' + (Get-DriftProbeShortMessage $_)); return (New-DriftProbeResult 1 $lines.ToArray()) }
        $lines.Add("REGISTERED $name")
        return (New-DriftProbeResult 0 $lines.ToArray())
    }
    $lines.Add('NOT-REGISTERED (use -Register)')
    return (New-DriftProbeResult 0 $lines.ToArray())
}

# --- -SelfTest ---

function Add-DriftProbeCase {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    $script:caseCount++
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $script:caseLedger }
    else { $script:caseFailed++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $script:caseLedger }
}

function New-DriftProbeFakeScheduler {
    # A scheduler that keeps its calls in .State.Calls and registers nothing. -Existing: Get finds a task. -RegisterThrows: Register throws.
    param([bool]$Existing = $false, [bool]$RegisterThrows = $false)
    $state = [pscustomobject]@{ Calls = (New-Object System.Collections.Generic.List[string]); Registered = (New-Object System.Collections.Generic.List[object]); Existing = $Existing; Throws = $RegisterThrows }
    return @{
        State      = $state
        Get        = { param([string]$Name) $state.Calls.Add("Get $Name"); if ($state.Existing) { return [pscustomobject]@{ TaskName = $Name } }; return $null }.GetNewClosure()
        Register   = { param([string]$Name, $Definition) $state.Calls.Add("Register $Name"); if ($state.Throws) { throw 'simulated register failure' }; $state.Registered.Add($Definition) }.GetNewClosure()
        Unregister = { param([string]$Name) $state.Calls.Add("Unregister $Name") }.GetNewClosure()
    }
}

function Get-DriftProbeCallCount {
    param($Scheduler, [string]$Verb)
    return @(@($Scheduler.State.Calls) | Where-Object { $_ -like "$Verb *" }).Count
}

function Write-DriftProbeTestConfig {
    param([string]$Dir, [string]$Name, [string]$Json)
    $path = Join-Path $Dir $Name
    [System.IO.File]::WriteAllText($path, $Json)
    return $path
}

function Get-DriftProbeWindowJson {
    param([string]$StartJson = '"01:00"', [string]$EndJson = '"04:00"', [string]$Extra = '')
    return ('{{ "windowStart": {0}, "windowEnd": {1}, "nights": 7, "allowLocked": false{2} }}' -f $StartJson, $EndJson, $Extra)
}

function Invoke-DriftProbeTestRun {
    # A run of the command on the fake scheduler with the main checkout C:\r (no git).
    param([string]$Mode, [string]$Path, $Scheduler, [scriptblock]$DefinitionBuilder = $null)
    return (Invoke-DriftProbeTaskCommand -Mode $Mode -Path $Path -Scheduler $Scheduler -RepoRoot 'C:\r' -DefinitionBuilder $DefinitionBuilder)
}

function Get-DriftProbeRegistrationCommands {
    # "<function or (script)>:<command>" of every command of the AST that registers, changes or removes a task.
    param([System.Management.Automation.Language.Ast]$Ast)
    $names = @('Register-ScheduledTask', 'Unregister-ScheduledTask', 'Set-ScheduledTask', 'Start-ScheduledTask', 'Register-ScheduledJob', 'schtasks', 'schtasks.exe')
    $found = New-Object System.Collections.Generic.List[string]
    foreach ($command in @($Ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.CommandAst] }, $true))) {
        $commandName = [string]$command.GetCommandName()
        if ($names -notcontains $commandName) { continue }
        $parent = $command.Parent
        while ($null -ne $parent -and $parent -isnot [System.Management.Automation.Language.FunctionDefinitionAst]) { $parent = $parent.Parent }
        $owner = '(script)'
        if ($null -ne $parent) { $owner = $parent.Name }
        $found.Add("${owner}:$commandName")
    }
    return $found.ToArray()
}

function Get-DriftProbeSeamProblems {
    # The calls of Register-ScheduledTask without -Force and of Unregister-ScheduledTask without -Confirm, and any call whose -TaskName is not the variable $Name (so no wildcard and no other name).
    param([System.Management.Automation.Language.Ast]$Ast)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($command in @($Ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.CommandAst] }, $true))) {
        $commandName = [string]$command.GetCommandName()
        if ($commandName -cne 'Register-ScheduledTask' -and $commandName -cne 'Unregister-ScheduledTask') { continue }
        $elements = @($command.CommandElements)
        $parameters = @($elements | Where-Object { $_ -is [System.Management.Automation.Language.CommandParameterAst] } | ForEach-Object { $_.ParameterName })
        if ($parameters -notcontains 'TaskName') { $problems.Add("$commandName has no -TaskName") }
        else {
            $index = 0
            while ($index -lt $elements.Count -and -not ($elements[$index] -is [System.Management.Automation.Language.CommandParameterAst] -and $elements[$index].ParameterName -ceq 'TaskName')) { $index++ }
            $value = $elements[$index].Argument
            if ($null -eq $value -and $index + 1 -lt $elements.Count) { $value = $elements[$index + 1] }
            if ($value -isnot [System.Management.Automation.Language.VariableExpressionAst] -or $value.VariablePath.UserPath -cne 'Name') { $problems.Add("$commandName has a -TaskName that is not `$Name") }
        }
        if ($commandName -ceq 'Register-ScheduledTask' -and $parameters -notcontains 'Force') { $problems.Add("$commandName has no -Force") }
        if ($commandName -ceq 'Unregister-ScheduledTask' -and $parameters -notcontains 'Confirm') { $problems.Add("$commandName has no -Confirm:`$false") }
    }
    return $problems.ToArray()
}

function Get-DriftProbeForbiddenTexts {
    # The forbidden texts of verify 3 that -Text holds. The patterns are built from parts, so this file does not hold them itself.
    param([string]$Text)
    $patterns = @(('install' + '\.ps1'), ('Pause' + 'Measure'))
    return @($patterns | Where-Object { [regex]::IsMatch($Text, $_, [System.Text.RegularExpressions.RegexOptions]::IgnoreCase) })
}

function Get-DriftProbeTaskState {
    # Read only: $null when the task is not registered, else its XML.
    $task = Get-ScheduledTask -TaskName $script:DriftProbeTaskName -ErrorAction SilentlyContinue
    if ($null -eq $task) { return $null }
    return [string](Export-ScheduledTask -TaskName $script:DriftProbeTaskName)
}

function Test-DriftProbeSameState {
    param($Before, $After)
    if ($null -eq $Before -and $null -eq $After) { return $true }
    if ($null -eq $Before -or $null -eq $After) { return $false }
    return [string]::Equals([string]$Before, [string]$After, [System.StringComparison]::Ordinal)
}

function Invoke-DriftProbeChild {
    # This script, in the edition that runs it, with -ArgumentList (the print mode only), as a child process. { Code; Lines }.
    param([string[]]$ArgumentList)
    $exe = (Get-Process -Id $PID).Path
    $savedPreference = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $output = @(& $exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $script:DriftProbeSelf @ArgumentList 2>&1 | ForEach-Object { [string]$_ })
        $code = $LASTEXITCODE
    }
    finally { $ErrorActionPreference = $savedPreference }
    return [pscustomobject]@{ Code = $code; Lines = $output }
}

function Test-DriftProbeSamePath {
    param([string]$A, [string]$B)
    if ($A -eq '' -or $B -eq '') { return $false }
    return ([System.IO.Path]::GetFullPath($A).TrimEnd('\', '/') -ieq [System.IO.Path]::GetFullPath($B).TrimEnd('\', '/'))
}

function Invoke-DriftProbeTaskSelfTestCases {
    param([string]$Temp)
    $windowJson = Get-DriftProbeWindowJson
    $windowConfig = Write-DriftProbeTestConfig -Dir $Temp -Name 'window.json' -Json $windowJson
    $noWindowConfig = Write-DriftProbeTestConfig -Dir $Temp -Name 'empty-window.json' -Json '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": false }'
    $name = $script:DriftProbeTaskName
    $window = Get-DriftProbeTaskSettings -Config (ConvertFrom-Json -InputObject $windowJson)
    $good = New-DriftProbeTaskDefinition -Window $window -RepoRoot 'C:\r'

    # R4-T1: the print of the definition. Its negative is R4-T2 (no window).
    $fake = New-DriftProbeFakeScheduler
    $run = Invoke-DriftProbeTestRun -Mode Print -Path $windowConfig -Scheduler $fake
    $text = $run.Lines -join "`n"
    $shape = ($text -match '(?m)^TASK MediaStation-DriftProbe: ') -and ($text -match '(?m)^TRIGGER daily at=01:00 ') -and ($text -match '(?m)^ACTION powershell\.exe .* -Trigger probe \(working folder C:\\r\)$') -and
        ($text -match '(?m)^PRINCIPAL .* logon=Interactive ') -and ($text -match '(?m)^SETTINGS wakeToRun=False startWhenAvailable=False executionTimeLimit=PT2H restartCount=0 multipleInstances=IgnoreNew$') -and ($text -match '-File "C:\\r\\tools\\live-run\.ps1" -Trigger probe')
    Add-DriftProbeCase -Name 'r4-t1-print-definition' -Ok ($run.Code -eq 0 -and $shape -and $run.Lines[-1] -ceq 'NOT-REGISTERED (use -Register)' -and (Get-DriftProbeCallCount $fake 'Register') -eq 0) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')], calls [$($fake.State.Calls -join ',')]"

    # R4-T2: no window, in every way that the config can leave it empty. Nothing is built, nothing is registered, also with -Register.
    $noWindowForms = [ordered]@{
        'empty-strings' = '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": false }'
        'null-values'   = '{ "windowStart": null, "windowEnd": null }'
        'missing-keys'  = '{ "nights": 7 }'
        'end-empty'     = '{ "windowStart": "01:00", "windowEnd": "" }'
        'start-blank'   = '{ "windowStart": "   ", "windowEnd": "04:00" }'
        'end-missing'   = '{ "windowStart": "01:00" }'
    }
    foreach ($form in $noWindowForms.Keys) {
        $path = Write-DriftProbeTestConfig -Dir $Temp -Name "nowindow-$form.json" -Json $noWindowForms[$form]
        $fake = New-DriftProbeFakeScheduler
        $run = Invoke-DriftProbeTestRun -Mode Print -Path $path -Scheduler $fake
        Add-DriftProbeCase -Name "r4-t2-no-window-$form" -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED no-window: *' -and @($run.Lines | Where-Object { $_ -like 'TASK *' }).Count -eq 0) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    }
    $fake = New-DriftProbeFakeScheduler
    $run = Invoke-DriftProbeTestRun -Mode Register -Path $noWindowConfig -Scheduler $fake
    Add-DriftProbeCase -Name 'r4-t2-no-window-register-registers-nothing' -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED no-window: *' -and $fake.State.Calls.Count -eq 0) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')], calls [$($fake.State.Calls -join ',')]"

    # R4-T3: a wrong window. Its negative: an overnight window is right.
    $badWindows = [ordered]@{
        'one-digit-hour' = @('"1:00"', '"04:00"')
        'hour-25'        = @('"25:00"', '"04:00"')
        'minute-60'      = @('"01:60"', '"04:00"')
        'number'         = @('100', '"04:00"')
        'end-wrong'      = @('"01:00"', '"4am"')
        'start-equals-end' = @('"01:00"', '"01:00"')
    }
    foreach ($form in $badWindows.Keys) {
        $path = Write-DriftProbeTestConfig -Dir $Temp -Name "badwindow-$form.json" -Json (Get-DriftProbeWindowJson -StartJson $badWindows[$form][0] -EndJson $badWindows[$form][1])
        $fake = New-DriftProbeFakeScheduler
        $run = Invoke-DriftProbeTestRun -Mode Print -Path $path -Scheduler $fake
        Add-DriftProbeCase -Name "r4-t3-bad-window-$form" -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED bad-window: *' -and @($run.Lines | Where-Object { $_ -like 'TASK *' }).Count -eq 0) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    }
    $path = Write-DriftProbeTestConfig -Dir $Temp -Name 'overnight.json' -Json (Get-DriftProbeWindowJson -StartJson '"23:00"' -EndJson '"02:00"')
    $run = Invoke-DriftProbeTestRun -Mode Print -Path $path -Scheduler (New-DriftProbeFakeScheduler)
    Add-DriftProbeCase -Name 'r4-t3-overnight-window-is-right' -Ok ($run.Code -eq 0 -and (($run.Lines -join "`n") -match '(?m)^TRIGGER daily at=23:00 ')) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"

    # R4-T4: the time limit.
    foreach ($case in @(@('missing', '', 'PT2H'), @('90', ', "taskTimeLimitMinutes": 90', 'PT1H30M'), @('1', ', "taskTimeLimitMinutes": 1', 'PT1M'), @('1440', ', "taskTimeLimitMinutes": 1440', 'P1D'))) {
        $path = Write-DriftProbeTestConfig -Dir $Temp -Name "limit-$($case[0]).json" -Json (Get-DriftProbeWindowJson -Extra $case[1])
        $run = Invoke-DriftProbeTestRun -Mode Print -Path $path -Scheduler (New-DriftProbeFakeScheduler)
        Add-DriftProbeCase -Name "r4-t4-limit-$($case[0])" -Ok ($run.Code -eq 0 -and (($run.Lines -join "`n") -match ('(?m)^SETTINGS .* executionTimeLimit=' + $case[2] + ' '))) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    }
    $badLimits = [ordered]@{ 'zero' = '0'; 'negative' = '-5'; 'over-a-day' = '1441'; 'text' = '"2h"'; 'fraction' = '1.5'; 'boolean' = 'true' }
    foreach ($form in $badLimits.Keys) {
        $path = Write-DriftProbeTestConfig -Dir $Temp -Name "badlimit-$form.json" -Json (Get-DriftProbeWindowJson -Extra (', "taskTimeLimitMinutes": ' + $badLimits[$form]))
        $run = Invoke-DriftProbeTestRun -Mode Print -Path $path -Scheduler (New-DriftProbeFakeScheduler)
        Add-DriftProbeCase -Name "r4-t4-bad-limit-$form" -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED bad-config: *' -and @($run.Lines | Where-Object { $_ -like 'TASK *' }).Count -eq 0) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    }
    $path = Write-DriftProbeTestConfig -Dir $Temp -Name 'notjson.json' -Json 'this is not json'
    $run = Invoke-DriftProbeTestRun -Mode Print -Path $path -Scheduler (New-DriftProbeFakeScheduler)
    Add-DriftProbeCase -Name 'r4-t4-config-not-json' -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED bad-config: *') -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    $run = Invoke-DriftProbeTestRun -Mode Print -Path (Join-Path $Temp 'there-is-no-such-file.json') -Scheduler (New-DriftProbeFakeScheduler)
    Add-DriftProbeCase -Name 'r4-t4-config-missing-file' -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED bad-config: *') -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"

    # R4-T5: the checks of the definition. The right one has no problem; each change below gives a problem that names the setting.
    $baseProblems = @(Get-DriftProbeTaskProblems -Task $good -Window $window -RepoRoot 'C:\r')
    Add-DriftProbeCase -Name 'r4-t5-right-definition-has-no-problem' -Ok ($baseProblems.Count -eq 0) -Detail ("problems: " + ($baseProblems -join ' | '))
    $mutations = [ordered]@{
        'wake-to-run'          = @('Settings\.WakeToRun', { param($t) $t.Settings.WakeToRun = $true })
        'start-when-available' = @('Settings\.StartWhenAvailable', { param($t) $t.Settings.StartWhenAvailable = $true })
        'logon-password'       = @('Principal\.LogonType', { param($t) $t.Principal.LogonType = 'Password' })
        'logon-s4u'            = @('Principal\.LogonType', { param($t) $t.Principal.LogonType = 'S4U' })
        'run-level-highest'    = @('Principal\.RunLevel', { param($t) $t.Principal.RunLevel = 'Highest' })
        'time-limit-zero'      = @('Settings\.ExecutionTimeLimit', { param($t) $t.Settings.ExecutionTimeLimit = 'PT0S' })
        'time-limit-empty'     = @('Settings\.ExecutionTimeLimit', { param($t) $t.Settings.ExecutionTimeLimit = '' })
        'time-limit-other'     = @('Settings\.ExecutionTimeLimit', { param($t) $t.Settings.ExecutionTimeLimit = 'PT3H' })
        'two-triggers'         = @('Triggers', { param($t) $t.Triggers = @($t.Triggers[0], $t.Triggers[0]) })
        'weekly-trigger'       = @('Trigger\.Type', { param($t) $t.Triggers = @(New-ScheduledTaskTrigger -Weekly -DaysOfWeek Monday -At ([datetime]'01:00')) })
        'days-interval-2'      = @('Trigger\.DaysInterval', { param($t) $t.Triggers[0].DaysInterval = 2 })
        'other-hour'           = @('Trigger\.StartBoundary', { param($t) $t.Triggers[0].StartBoundary = '2026-12-23T02:00:00' })
        'other-minute'         = @('Trigger\.StartBoundary', { param($t) $t.Triggers[0].StartBoundary = '2026-12-23T01:30:00' })
        'boundary-utc'         = @('Trigger\.StartBoundary', { param($t) $t.Triggers[0].StartBoundary = '2026-12-23T00:00:00Z' })
        'boundary-offset'      = @('Trigger\.StartBoundary', { param($t) $t.Triggers[0].StartBoundary = '2026-12-23T01:00:00+01:00' })
        'two-actions'          = @('Actions', { param($t) $t.Actions = @($t.Actions[0], $t.Actions[0]) })
        'argument-scope'       = @('Action\.Arguments', { param($t) $t.Actions[0].Arguments = $t.Actions[0].Arguments + ' -Scope epic-x' })
        'argument-manual'      = @('Action\.Arguments', { param($t) $t.Actions[0].Arguments = $t.Actions[0].Arguments + ' -Manual' })
        'argument-other-script' = @('Action\.Arguments', { param($t) $t.Actions[0].Arguments = $t.Actions[0].Arguments.Replace('live-run.ps1', 'other.ps1') })
        'other-working-folder' = @('Action\.WorkingDirectory', { param($t) $t.Actions[0].WorkingDirectory = 'C:\other' })
        'other-program'        = @('Action\.Execute', { param($t) $t.Actions[0].Execute = 'cmd.exe' })
        'restart-count'        = @('Settings\.RestartCount', { param($t) $t.Settings.RestartCount = 1 })
        'parallel-instances'   = @('Settings\.MultipleInstances', { param($t) $t.Settings.MultipleInstances = 'Parallel' })
        'description-at-sign'  = @('Description', { param($t) $t.Description = $t.Description + ' (x@y)' })
        'description-user'     = @('Description', { param($t) $t.Description = $t.Description + ' ' + $env:USERNAME })
    }
    foreach ($key in $mutations.Keys) {
        $task = New-DriftProbeTaskDefinition -Window $window -RepoRoot 'C:\r'
        & $mutations[$key][1] $task
        $found = @(Get-DriftProbeTaskProblems -Task $task -Window $window -RepoRoot 'C:\r')
        Add-DriftProbeCase -Name "r4-t5-$key-is-a-problem" -Ok (@($found | Where-Object { $_ -match ('^' + $mutations[$key][0]) }).Count -gt 0) -Detail ("problems: [" + ($found -join ' | ') + "]")
    }

    # R4-T6: -Register. Its negatives: a definition with a problem and a scheduler that throws.
    $fake = New-DriftProbeFakeScheduler
    $run = Invoke-DriftProbeTestRun -Mode Register -Path $windowConfig -Scheduler $fake
    $recorded = $fake.State.Registered.ToArray()
    $recordedClean = $recorded.Count -eq 1 -and @(Get-DriftProbeTaskProblems -Task $recorded[0] -Window $window -RepoRoot 'C:\r').Count -eq 0
    Add-DriftProbeCase -Name 'r4-t6-register-calls-the-scheduler-once' -Ok ($run.Code -eq 0 -and (Get-DriftProbeCallCount $fake 'Register') -eq 1 -and $fake.State.Calls -ccontains "Register $name" -and $recordedClean -and $run.Lines[-1] -ceq "REGISTERED $name") -Detail "exit $($run.Code), calls [$($fake.State.Calls -join ',')], lines [$($run.Lines -join ' | ')]"
    $fake = New-DriftProbeFakeScheduler
    $builder = { param($w, $r) $t = New-DriftProbeTaskDefinition -Window $w -RepoRoot $r; $t.Settings.WakeToRun = $true; return $t }
    $run = Invoke-DriftProbeTestRun -Mode Register -Path $windowConfig -Scheduler $fake -DefinitionBuilder $builder
    Add-DriftProbeCase -Name 'r4-t6-register-refuses-a-bad-definition' -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED bad-definition: *WakeToRun*' -and (Get-DriftProbeCallCount $fake 'Register') -eq 0) -Detail "exit $($run.Code), calls [$($fake.State.Calls -join ',')], lines [$($run.Lines -join ' | ')]"
    $fake = New-DriftProbeFakeScheduler -RegisterThrows $true
    $run = Invoke-DriftProbeTestRun -Mode Register -Path $windowConfig -Scheduler $fake
    Add-DriftProbeCase -Name 'r4-t6-register-failure-is-an-error' -Ok ($run.Code -eq 1 -and $run.Lines[-1] -like 'ERROR register: *' -and @($run.Lines | Where-Object { $_ -like 'REGISTERED *' }).Count -eq 0) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:DriftProbeSelf, [ref]$null, [ref]$null)
    $seamProblems = @(Get-DriftProbeSeamProblems -Ast $ast)
    Add-DriftProbeCase -Name 'r4-t6-real-seam-names-the-task-and-forces' -Ok ($seamProblems.Count -eq 0) -Detail ("problems: " + ($seamProblems -join ' | '))
    # The rule on short sources: the two right calls have no problem; a missing -Force, -Confirm or -TaskName, a name with a wildcard and any name that is not $Name each have one (the call with no parameters of the kind has two).
    $seamSources = [ordered]@{
        'Register-ScheduledTask -TaskName $Name -InputObject $d -Force' = 0
        'Unregister-ScheduledTask -TaskName $Name -Confirm:$false' = 0
        'Register-ScheduledTask -InputObject $x' = 2
        'Register-ScheduledTask -TaskName $Name -InputObject $d' = 1
        'Unregister-ScheduledTask -TaskName $Name' = 1
        'Unregister-ScheduledTask -TaskName ($Name + "*") -Confirm:$false' = 1
        'Unregister-ScheduledTask -TaskName "*" -Confirm:$false' = 1
        'Unregister-ScheduledTask -TaskName MediaStation-DriftProbe -Confirm:$false' = 1
    }
    $wrongSeam = @($seamSources.Keys | Where-Object { @(Get-DriftProbeSeamProblems -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null))).Count -ne $seamSources[$_] })
    Add-DriftProbeCase -Name 'r4-t6-seam-rule-judges-short-sources' -Ok ($wrongSeam.Count -eq 0) -Detail ("misjudged: " + ($wrongSeam -join ' | '))
    Add-DriftProbeCase -Name 'r4-t6-mode-follows-the-switch' -Ok ((Resolve-DriftProbeMode -IsRegister $true -IsUnregister $false) -ceq 'Register' -and (Resolve-DriftProbeMode -IsRegister $false -IsUnregister $true) -ceq 'Unregister' -and (Resolve-DriftProbeMode -IsRegister $false -IsUnregister $false) -ceq 'Print') -Detail 'the mode of a run does not follow its switch (no switch must be Print)'

    # R4-T7: -Unregister. Its negative: no other name reaches the scheduler, and no task means no removal.
    $fake = New-DriftProbeFakeScheduler -Existing $true
    $run = Invoke-DriftProbeTestRun -Mode Unregister -Path $noWindowConfig -Scheduler $fake
    Add-DriftProbeCase -Name 'r4-t7-unregister-removes-the-task' -Ok ($run.Code -eq 0 -and ($fake.State.Calls -join ',') -ceq "Get $name,Unregister $name" -and $run.Lines[-1] -ceq "UNREGISTERED $name") -Detail "exit $($run.Code), calls [$($fake.State.Calls -join ',')], lines [$($run.Lines -join ' | ')]"
    $names = @($fake.State.Calls | ForEach-Object { ($_ -split ' ', 2)[1] })
    Add-DriftProbeCase -Name 'r4-t7-unregister-name-is-exact' -Ok ($names.Count -gt 0 -and @($names | Where-Object { $_ -cne $name -or $_ -match '[*?]' }).Count -eq 0) -Detail "names [$($names -join ',')]"
    $fake = New-DriftProbeFakeScheduler -Existing $false
    $run = Invoke-DriftProbeTestRun -Mode Unregister -Path $noWindowConfig -Scheduler $fake
    Add-DriftProbeCase -Name 'r4-t7-unregister-without-a-task-does-nothing' -Ok ($run.Code -eq 0 -and (Get-DriftProbeCallCount $fake 'Unregister') -eq 0 -and $run.Lines[-1] -ceq "NOT-REGISTERED $name") -Detail "exit $($run.Code), calls [$($fake.State.Calls -join ',')], lines [$($run.Lines -join ' | ')]"
    $registration = @(Get-DriftProbeRegistrationCommands -Ast $ast)
    Add-DriftProbeCase -Name 'r4-t7-only-the-real-seam-registers' -Ok ($registration.Count -gt 0 -and @($registration | Where-Object { $_ -notlike 'New-DriftProbeRealScheduler:*' }).Count -eq 0) -Detail ("commands: " + ($registration -join ' | '))
    $loose = [System.Management.Automation.Language.Parser]::ParseInput('function Other { Register-ScheduledTask -TaskName x -Force }; schtasks /Create', [ref]$null, [ref]$null)
    Add-DriftProbeCase -Name 'r4-t7-registration-rule-finds-a-call-outside-the-seam' -Ok (@(Get-DriftProbeRegistrationCommands -Ast $loose | Where-Object { $_ -notlike 'New-DriftProbeRealScheduler:*' }).Count -eq 2) -Detail ("commands: " + (@(Get-DriftProbeRegistrationCommands -Ast $loose) -join ' | '))

    # R4-T8: the real script as a child process of this edition, in the print mode. The task is the same before and after. Its negative: a change of state is seen.
    $before = Get-DriftProbeTaskState
    $runA = Invoke-DriftProbeChild -ArgumentList @('-ConfigPath', $noWindowConfig)
    $afterA = Get-DriftProbeTaskState
    Add-DriftProbeCase -Name 'r4-t8-process-without-window-is-refused' -Ok ($runA.Code -eq 2 -and ($runA.Lines -join "`n") -match '(?m)^REFUSED no-window: ' -and (Test-DriftProbeSameState $before $afterA)) -Detail "exit $($runA.Code), lines [$($runA.Lines -join ' | ')]"
    $runB = Invoke-DriftProbeChild -ArgumentList @('-ConfigPath', $windowConfig)
    $afterB = Get-DriftProbeTaskState
    $textB = $runB.Lines -join "`n"
    Add-DriftProbeCase -Name 'r4-t8-process-prints-and-registers-nothing' -Ok ($runB.Code -eq 0 -and $textB -match '(?m)^TRIGGER daily at=01:00 ' -and $textB -match '(?m)^NOT-REGISTERED \(use -Register\)$' -and (Test-DriftProbeSameState $before $afterB)) -Detail "exit $($runB.Code), lines [$($runB.Lines -join ' | ')]"
    Add-DriftProbeCase -Name 'r4-t8-state-compare-sees-a-change' -Ok ((Test-DriftProbeSameState $null $null) -and (Test-DriftProbeSameState '<a/>' '<a/>') -and -not (Test-DriftProbeSameState $null '<a/>') -and -not (Test-DriftProbeSameState '<a/>' $null) -and -not (Test-DriftProbeSameState '<a/>' '<b/>')) -Detail 'the comparison of two states is wrong'

    # R4-T9: switches that do not go together. Its negative: the allowed ones.
    $badSwitches = [ordered]@{ 'register-and-unregister' = @($true, $true, $false, ''); 'register-and-config' = @($true, $false, $false, 'x.json'); 'selftest-and-register' = @($true, $false, $true, ''); 'selftest-and-unregister' = @($false, $true, $true, ''); 'unregister-and-config' = @($false, $true, $false, 'x.json'); 'selftest-and-config' = @($false, $false, $true, 'x.json') }
    foreach ($form in $badSwitches.Keys) {
        $arguments = $badSwitches[$form]
        Add-DriftProbeCase -Name "r4-t9-bad-switches-$form" -Ok ((Get-DriftProbeSwitchProblem -IsRegister $arguments[0] -IsUnregister $arguments[1] -IsSelfTest $arguments[2] -Path $arguments[3]) -ne '') -Detail 'the switches were allowed'
    }
    $allowed = @(@($false, $false, $false, ''), @($true, $false, $false, ''), @($false, $true, $false, ''), @($false, $false, $true, ''), @($false, $false, $false, 'x.json'))
    $wrongAllowed = @($allowed | Where-Object { (Get-DriftProbeSwitchProblem -IsRegister $_[0] -IsUnregister $_[1] -IsSelfTest $_[2] -Path $_[3]) -ne '' })
    Add-DriftProbeCase -Name 'r4-t9-allowed-switches-are-not-refused' -Ok ($wrongAllowed.Count -eq 0) -Detail "$($wrongAllowed.Count) allowed combinations were refused"

    # R4-T10: the main checkout. Its negative: a bad answer of git is a refusal.
    $answer = { param($arguments) return [pscustomobject]@{ ExitCode = 0; Lines = @('C:/r/.git') } }
    $root = Get-DriftProbeRepoRoot -Start 'C:\anywhere' -Git $answer
    Add-DriftProbeCase -Name 'r4-t10-root-is-the-parent-of-the-common-git-dir' -Ok ($root -ceq 'C:\r') -Detail "root '$root'"
    $badAnswers = [ordered]@{
        'git-failed'    = { param($arguments) return [pscustomobject]@{ ExitCode = 128; Lines = @('C:/r/.git') } }
        'no-line'       = { param($arguments) return [pscustomobject]@{ ExitCode = 0; Lines = @() } }
        'two-lines'     = { param($arguments) return [pscustomobject]@{ ExitCode = 0; Lines = @('C:/r/.git', 'C:/r/.git') } }
        'relative'      = { param($arguments) return [pscustomobject]@{ ExitCode = 0; Lines = @('r/.git') } }
        'not-a-git-dir' = { param($arguments) return [pscustomobject]@{ ExitCode = 0; Lines = @('C:/r/other') } }
        'blank'         = { param($arguments) return [pscustomobject]@{ ExitCode = 0; Lines = @('  ') } }
    }
    foreach ($form in $badAnswers.Keys) {
        $root = Get-DriftProbeRepoRoot -Start 'C:\anywhere' -Git $badAnswers[$form]
        Add-DriftProbeCase -Name "r4-t10-bad-answer-$form-gives-no-root" -Ok ($root -eq '') -Detail "root '$root'"
    }
    $run = Invoke-DriftProbeTaskCommand -Mode Print -Path $windowConfig -Scheduler (New-DriftProbeFakeScheduler) -Git $badAnswers['git-failed']
    Add-DriftProbeCase -Name 'r4-t10-no-repo-is-refused' -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED no-repo: *' -and @($run.Lines | Where-Object { $_ -like 'TASK *' }).Count -eq 0) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    # The folders have letters that are not ASCII (given as codes, so this file stays ASCII): the path from git must come back whole in both editions.
    $repo = Join-Path $Temp ('main-' + [char]0x0105 + [char]0x017C)
    $worktree = Join-Path $Temp ('linked-' + [char]0x0119)
    $made = (Invoke-DriftProbeGit -Arguments @('init', '-q', $repo)).ExitCode -eq 0
    if ($made) { $made = (Invoke-DriftProbeGit -Arguments @('-C', $repo, '-c', 'user.name=drift-probe-test', '-c', 'user.email=drift-probe-test@example.invalid', '-c', 'commit.gpgsign=false', 'commit', '--allow-empty', '-q', '-m', 'init')).ExitCode -eq 0 }
    if ($made) { $made = (Invoke-DriftProbeGit -Arguments @('-C', $repo, 'worktree', 'add', '-q', $worktree, '-b', 'drift-probe-test-branch')).ExitCode -eq 0 }
    $fromMain = ''
    $fromWorktree = ''
    if ($made) { $fromMain = Get-DriftProbeRepoRoot -Start $repo; $fromWorktree = Get-DriftProbeRepoRoot -Start $worktree }
    Add-DriftProbeCase -Name 'r4-t10-root-from-a-linked-worktree-is-the-main-checkout' -Ok ($made -and (Test-DriftProbeSamePath $fromMain $repo) -and (Test-DriftProbeSamePath $fromWorktree $repo) -and -not (Test-DriftProbeSamePath $fromWorktree $worktree)) -Detail "repo made $made, from main '$fromMain', from worktree '$fromWorktree'"
    $rootForAction = $fromWorktree
    if ($rootForAction -eq '') { $rootForAction = $worktree }
    $actionTask = New-DriftProbeTaskDefinition -Window $window -RepoRoot $rootForAction
    $actionArguments = [string]$actionTask.Actions[0].Arguments
    Add-DriftProbeCase -Name 'r4-t10-action-names-the-main-checkout-not-the-worktree' -Ok ($made -and $actionArguments.Contains($repo.TrimEnd('\') + '\tools\live-run.ps1') -and -not $actionArguments.Contains($worktree) -and (Test-DriftProbeSamePath ([string]$actionTask.Actions[0].WorkingDirectory) $repo)) -Detail "arguments [$actionArguments], working folder [$($actionTask.Actions[0].WorkingDirectory)]"
    $runRoot = $script:DriftProbeScriptRoot
    $realRoot = Get-DriftProbeRepoRoot -Start $runRoot
    Add-DriftProbeCase -Name 'r4-t10-real-git-finds-the-main-checkout-of-this-script' -Ok ($realRoot -ne '' -and (Test-Path -LiteralPath (Join-Path $realRoot '.git'))) -Detail "root '$realRoot'"

    # The text of this file (verify 3) and the description. Their negatives: a sample with the forbidden text, a description with account data (r4-t5).
    $selfText = [System.IO.File]::ReadAllText($script:DriftProbeSelf)
    Add-DriftProbeCase -Name 'r4-verify3-script-has-no-forbidden-text' -Ok (@(Get-DriftProbeForbiddenTexts -Text $selfText).Count -eq 0) -Detail ('found: ' + (@(Get-DriftProbeForbiddenTexts -Text $selfText) -join ', '))
    $sample = 'run tools/' + 'install' + '.ps1 and ' + 'Pause' + 'Measure'
    Add-DriftProbeCase -Name 'r4-verify3-rule-finds-the-forbidden-text' -Ok (@(Get-DriftProbeForbiddenTexts -Text $sample).Count -eq 2 -and @(Get-DriftProbeForbiddenTexts -Text 'nothing here').Count -eq 0) -Detail 'the rule did not find both texts in the sample'
    Add-DriftProbeCase -Name 'r4-description-is-fixed-text-with-no-account-data' -Ok (-not $script:DriftProbeDescription.Contains('@') -and ([string]$good.Description) -ceq $script:DriftProbeDescription) -Detail "description [$($good.Description)]"
}

function Invoke-DriftProbeTaskSelfTest {
    $script:caseLedger = New-Object 'System.Collections.Generic.HashSet[string]'
    $script:caseCount = 0
    $script:caseFailed = 0
    $temp = Join-Path ([System.IO.Path]::GetTempPath()) ('register-drift-probe-task-' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $temp -Force)
    try { $null = Invoke-DriftProbeTaskSelfTestCases -Temp $temp }
    catch { Add-DriftProbeCase -Name 'selftest-did-not-crash' -Ok $false -Detail ((Get-DriftProbeShortMessage $_) + ' (line ' + $_.InvocationInfo.ScriptLineNumber + ')') }
    finally { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
    if ($script:caseFailed -gt 0) { Write-Host ('SELFTEST FAIL ({0} of {1} cases)' -f $script:caseFailed, $script:caseCount); return 1 }
    Write-Host ('SELFTEST PASS ({0} cases)' -f $script:caseCount)
    return 0
}

# --- Main ---

$switchProblem = Get-DriftProbeSwitchProblem -IsRegister ([bool]$Register) -IsUnregister ([bool]$Unregister) -IsSelfTest ([bool]$SelfTest) -Path $ConfigPath
if ($switchProblem -ne '') { Write-Host "REFUSED bad-switches: $switchProblem"; exit 2 }
if ($SelfTest) {
    Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
    exit (Invoke-DriftProbeTaskSelfTest)
}
$mode = Resolve-DriftProbeMode -IsRegister ([bool]$Register) -IsUnregister ([bool]$Unregister)
$scheduler = $null
if ($mode -cne 'Print') { $scheduler = New-DriftProbeRealScheduler }
$result = Invoke-DriftProbeTaskCommand -Mode $mode -Path $ConfigPath -Scheduler $scheduler
foreach ($line in $result.Lines) { Write-Host $line }
exit $result.Code
