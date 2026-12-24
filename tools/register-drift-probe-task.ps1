<#
.SYNOPSIS
    Ticket 7.8 (AD-23, R4): builds, prints and, only on the explicit command of a person, registers the Task Scheduler task `MediaStation-DriftProbe`,
    the trigger of the nightly drift probe (`tools/live-run.ps1 -Trigger probe`, ticket 7.7).

.DESCRIPTION
    The task has one trigger and one action, nothing more:
      - Principal: the current user, LogonType Interactive ("only when the user is logged on"), RunLevel Limited.
      - Trigger: one daily trigger at the hour of `windowStart` of tools/drift-probe.config.json in the commit refs/heads/master of the main checkout, as local time with no zone (a UTC `Z` time would drift one hour at a change of the clock).
      - Action: `powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File "<main checkout>\tools\live-run.ps1" -Trigger probe`, working folder = the main checkout.
        `-WindowStyle Hidden` asks PowerShell to hide the console window of the run; a short flash of the window at the start stays. With Windows Terminal as the
        default terminal the window can stay visible (microsoft/terminal#12464); this is not yet observed on a run of the task.
        The main checkout is the parent of `git rev-parse --path-format=absolute --git-common-dir`, so a run from a linked worktree still names it (the live run refuses to start in a worktree).
      - Settings: WakeToRun false, StartWhenAvailable false, ExecutionTimeLimit = `taskTimeLimitMinutes` of the config (1 to 1440; default 120), RestartCount 0, MultipleInstances IgnoreNew.
      - Description: one fixed text with no account data and no profile name.
    The window (`windowStart`, `windowEnd`) comes from the measurement (ticket 7.9). With no window, or a wrong one, the script refuses: it never invents an hour.
    The format and the rules of the window are those of `parseWindow` in tools/drift-probe-summary.mjs (`HH:mm`, start not equal to end).

    Modes (one at a time):
      (none)       Builds the definition in memory (`New-ScheduledTask*`), checks every setting (Get-DriftProbeTaskProblems), prints it and ends. Nothing is registered or changed.
      -Register    The only mode that registers. It is a step of a person. An agent never runs it: the task waits for the decision of the user about the settings of the night.
                   It registers only a definition that passes the same checks as -SelfTest, with the name `MediaStation-DriftProbe` in the root folder `\` and -Force,
                   and only when `<main checkout>\tools\live-run.ps1` exists.
      -Unregister  Removes the task `MediaStation-DriftProbe` of the root folder `\` (the exact name, no wildcard, no other folder) and nothing else. No window is needed.
      -SelfTest    Builds the definition in memory, checks every setting and every refusal through a fake task scheduler, and ends. It calls no cmdlet that registers or removes a task.
                   Its two child processes run this script in the print mode (never with -Register or -Unregister); the self-test reads the state of the task before and after them, read only.

    The source of the window (ticket 7.12, R4): with no -ConfigPath the window and the other keys of the task come from `tools/drift-probe.config.json` in the commit `refs/heads/master` of the main checkout
    (`git show <sha>:tools/drift-probe.config.json`), the config that the live run reads (the live run is built from that commit; the working file is not the source). When the working file of the
    main checkout is not a JSON object (or cannot be read), the script refuses with `bad-config` before it compares anything. When the working file of the
    main checkout differs from that text in a key that the task or its run reads (windowStart, windowEnd, taskTimeLimitMinutes, allowLocked, nights; the values after parsing, so layout and key order
    do not count; a missing file counts as a file with no keys), the script refuses with `config-not-committed` and registers nothing: commit the change to master, or restore the file. Other keys
    (devicesPath, devicesMarkers) are not compared.

    -ConfigPath names another config file; it is allowed only with the print mode (a person or a test looks at another window). It reads that file alone: no commit, no comparison, no CONFIG line.

    Output lines: `REFUSED <reason>: <detail>` (reasons: no-window, bad-window, bad-config, no-repo, no-master, no-committed-config, config-not-committed, no-live-run, bad-switches, bad-definition),
    `CONFIG refs/heads/master <sha>: tools/drift-probe.config.json` (with no -ConfigPath: the commit that gave the window), `TASK`, `TRIGGER`, `ACTION`, `PRINCIPAL`, `SETTINGS`,
    then `NOT-REGISTERED (use -Register)` (print), `REGISTERED MediaStation-DriftProbe` (-Register), `UNREGISTERED MediaStation-DriftProbe` or `NOT-REGISTERED MediaStation-DriftProbe` (-Unregister),
    `ERROR build: ...` (New-ScheduledTask* failed), `ERROR register: ...` or `ERROR unregister: ...`. -SelfTest prints `CASE PASS|FAIL <case>` lines (Write-CaseResult) and `SELFTEST PASS|FAIL (<n> cases)`.
    Exit codes: 0 = printed, registered, removed, no task to remove, or SELFTEST PASS; 1 = an error of the task scheduler (also a failed read of the task list), a failed build, or SELFTEST FAIL; 2 = a refusal.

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
# The folder of the task in the Task Scheduler library: the root only, so a task of the same name in another folder is never read, replaced or removed.
$script:DriftProbeTaskPath = '\'
$script:DriftProbeDescription = 'MediaStation drift probe (AD-23): one live run with -Trigger probe per night.'
$script:DriftProbeDefaultLimitMinutes = 120
$script:DriftProbeTimePattern = '^([01][0-9]|2[0-3]):([0-5][0-9])\z'
$script:DriftProbeInvariant = [System.Globalization.CultureInfo]::InvariantCulture
# The commit that the live run reads (ticket 7.12): the same value as $script:LiveRunMasterRef in tools/live-run/start.ps1 (a copy; the case r12-ref-is-the-ref-of-the-live-run finds a drift).
$script:DriftProbeMasterRef = 'refs/heads/master'
$script:DriftProbeConfigRelative = 'tools/drift-probe.config.json'
# The keys of the config that the task or the run of the task reads (ticket 7.12, plan key list (b)); a working file that differs from the commit in one of them is refused (`config-not-committed`):
#   windowStart, windowEnd: the trigger of the task (this script) and `tonight` (tools/live-run/probe.ps1, tools/drift-probe-summary.mjs); taskTimeLimitMinutes: the time limit of the task (this script);
#   allowLocked: the start of `-Trigger probe` (tools/live-run/start.ps1); nights: `summary` (tools/drift-probe-summary.mjs), which the run of the task calls.
# Not on the list: devicesPath and devicesMarkers (only `-Trigger measure` reads them) and every other key.
$script:DriftProbeCommittedKeys = @('windowStart', 'windowEnd', 'taskTimeLimitMinutes', 'allowLocked', 'nights')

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
    # The name is compared with its exact case, as `window.windowStart` in parseWindow (tools/drift-probe-summary.mjs): `WindowStart` is not the key.
    param($Config, [string]$Name)
    if ($null -eq $Config -or $Config -isnot [System.Management.Automation.PSCustomObject]) { return $null }
    $property = @($Config.PSObject.Properties | Where-Object { $_.Name -ceq $Name }) | Select-Object -First 1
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

function ConvertFrom-DriftProbeConfigText {
    # Pure. The text of a config (a file or a commit) as a parsed object: { Ok; Reason; Detail; Config }. A text that is empty, is not JSON or is not a JSON object is `bad-config`;
    # the detail names -Label (what the text is) and -Source (where it comes from). A BOM before the text does not count.
    param([string]$Text, [string]$Label, [string]$Source)
    $refuse = { param([string]$Detail) return [pscustomobject]@{ Ok = $false; Reason = 'bad-config'; Detail = $Detail; Config = $null } }
    $body = ([string]$Text).TrimStart([char]0xFEFF)
    # An empty text: ConvertFrom-Json throws in 5.1 and gives $null in 7, so both editions refuse it here with the same reason.
    if ([string]::IsNullOrWhiteSpace($body)) { return (& $refuse "the $Label is empty: $Source") }
    $config = $null
    try { $config = ConvertFrom-Json -InputObject $body -ErrorAction Stop }
    catch { return (& $refuse "the $Label is not valid JSON: $Source") }
    if ($config -isnot [System.Management.Automation.PSCustomObject]) { return (& $refuse "the $Label is not a JSON object: $Source") }
    return [pscustomobject]@{ Ok = $true; Reason = ''; Detail = ''; Config = $config }
}

function Read-DriftProbeTaskConfig {
    # Reads the config file and gives Get-DriftProbeTaskSettings of it. A file that is missing or is not JSON is `bad-config`.
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return [pscustomobject]@{ Ok = $false; Reason = 'bad-config'; Detail = "the config file does not exist: $Path"; Start = ''; Hour = 0; Minute = 0; LimitMinutes = 0 } }
    $text = ''
    # A relative path is read from the location of PowerShell, which is not always the current folder of the process (.NET).
    try { $text = [System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $Path).ProviderPath) }
    catch { return [pscustomobject]@{ Ok = $false; Reason = 'bad-config'; Detail = "the config file cannot be read: $Path"; Start = ''; Hour = 0; Minute = 0; LimitMinutes = 0 } }
    $parsed = ConvertFrom-DriftProbeConfigText -Text $text -Label 'config file' -Source $Path
    if (-not $parsed.Ok) { return [pscustomobject]@{ Ok = $false; Reason = $parsed.Reason; Detail = $parsed.Detail; Start = ''; Hour = 0; Minute = 0; LimitMinutes = 0 } }
    return (Get-DriftProbeTaskSettings -Config $parsed.Config)
}

function Get-DriftProbeKeyJson {
    # Pure. The value of the key -Name of a parsed config as compact JSON (so only the parsed value counts, not the layout of the text), or the text `(missing)` (it is no JSON text) when the key is not there.
    # The name is compared with its exact case, as Get-DriftProbeConfigValue does.
    param($Config, [string]$Name)
    if ($null -eq $Config -or $Config -isnot [System.Management.Automation.PSCustomObject]) { return '(missing)' }
    $property = @($Config.PSObject.Properties | Where-Object { $_.Name -ceq $Name }) | Select-Object -First 1
    if ($null -eq $property) { return '(missing)' }
    return (ConvertTo-Json -InputObject $property.Value -Compress -Depth 5)
}

function Get-DriftProbeConfigDifferences {
    # Pure. The keys of $script:DriftProbeCommittedKeys (in the order of that list) in which -Working differs from -Committed (both parsed configs). -Working is $null for a file that is not there:
    # it has no key, so each key that the commit has is a difference.
    param($Committed, $Working)
    $keys = New-Object System.Collections.Generic.List[string]
    foreach ($key in $script:DriftProbeCommittedKeys) {
        $inCommit = Get-DriftProbeKeyJson -Config $Committed -Name $key
        $inWorking = Get-DriftProbeKeyJson -Config $Working -Name $key
        if (-not [string]::Equals($inCommit, $inWorking, [System.StringComparison]::Ordinal)) { $keys.Add($key) }
    }
    return $keys.ToArray()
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

function Get-DriftProbeCommittedConfig {
    # The config of the commit `refs/heads/master` of the main checkout -RepoRoot, as the live run reads it (tools/live-run/start.ps1: `rev-parse --verify <ref>^{commit}`, then `git show <sha>:<path>`):
    # { Ok; Reason; Detail; Sha; Text }. Reasons: no-master (no such ref or no 40 character SHA), no-committed-config (the commit has no such file). -Git is the seam of Get-DriftProbeRepoRoot.
    # The lines of git are joined with `\n` and a BOM is dropped. The working file is never read here.
    param([string]$RepoRoot, [scriptblock]$Git = $null)
    $ref = $script:DriftProbeMasterRef
    $relative = $script:DriftProbeConfigRelative
    $refuse = { param([string]$Reason, [string]$Detail, [string]$Sha) return [pscustomobject]@{ Ok = $false; Reason = $Reason; Detail = $Detail; Sha = $Sha; Text = '' } }
    $arguments = @('-C', $RepoRoot, 'rev-parse', '--verify', '--quiet', "${ref}^{commit}")
    if ($null -eq $Git) { $answer = Invoke-DriftProbeGit -Arguments $arguments } else { $answer = & $Git $arguments }
    $sha = ''
    if ([int]$answer.ExitCode -eq 0 -and @($answer.Lines).Count -gt 0) { $sha = ([string]@($answer.Lines)[0]).Trim() }
    if ($sha -cnotmatch '^[0-9a-f]{40}\z') { return (& $refuse 'no-master' "git finds no commit $ref in $RepoRoot (the window comes from that commit, as in the live run)" '') }
    $arguments = @('-C', $RepoRoot, 'show', "${sha}:${relative}")
    if ($null -eq $Git) { $answer = Invoke-DriftProbeGit -Arguments $arguments } else { $answer = & $Git $arguments }
    if ([int]$answer.ExitCode -ne 0) { return (& $refuse 'no-committed-config' "the commit $ref $sha has no $relative (commit the config to master first)" $sha) }
    $text = ((@($answer.Lines) -join "`n").TrimStart([char]0xFEFF))
    return [pscustomobject]@{ Ok = $true; Reason = ''; Detail = ''; Sha = $sha; Text = $text }
}

# --- The definition ---

function Get-DriftProbeActionArguments {
    param([string]$RepoRoot)
    return ('-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File "{0}" -Trigger probe' -f ($RepoRoot.TrimEnd('\', '/') + '\tools\live-run.ps1'))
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
        # The trigger fires once a night at the start of the window: enabled, no random delay, no repetition, no end.
        if ($null -ne $trigger.Enabled -and -not [bool]$trigger.Enabled) { $problems.Add('Trigger.Enabled: false, expected true') }
        if (-not [string]::IsNullOrEmpty([string]$trigger.RandomDelay)) { $problems.Add("Trigger.RandomDelay: '$($trigger.RandomDelay)', expected none") }
        if (-not [string]::IsNullOrEmpty([string]$trigger.EndBoundary)) { $problems.Add("Trigger.EndBoundary: '$($trigger.EndBoundary)', expected none") }
        if ($null -ne $trigger.Repetition -and (-not [string]::IsNullOrEmpty([string]$trigger.Repetition.Interval) -or -not [string]::IsNullOrEmpty([string]$trigger.Repetition.Duration))) { $problems.Add("Trigger.Repetition: interval '$($trigger.Repetition.Interval)', duration '$($trigger.Repetition.Duration)', expected none") }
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
        if (-not [bool]$settings.Enabled) { $problems.Add('Settings.Enabled: false, expected true') }
        if ([bool]$settings.RunOnlyIfIdle) { $problems.Add('Settings.RunOnlyIfIdle: true, expected false') }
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

function Get-DriftProbeRootTask {
    # Read only: the task -Name of the folder -Path, or $null when the task scheduler answers "not found". Any other error (access, a stopped service, CIM) throws:
    # it is not "no task", so -Unregister reports an error and the self-test does not see "the same state" when it cannot read the state.
    param([string]$Name, [string]$Path)
    try { return (Get-ScheduledTask -TaskPath $Path -TaskName $Name -ErrorAction Stop) }
    catch {
        if ($_.CategoryInfo.Category -eq [System.Management.Automation.ErrorCategory]::ObjectNotFound -and [string]$_.FullyQualifiedErrorId -like 'CmdletizationQuery_NotFound*') { return $null }
        throw
    }
}

function New-DriftProbeRealScheduler {
    # The only place that registers or removes a task. Only the exact name MediaStation-DriftProbe and the root folder `\` reach it (Invoke-DriftProbeTaskCommand passes the constants).
    return @{
        Get        = { param([string]$Name, [string]$Path) return (Get-DriftProbeRootTask -Name $Name -Path $Path) }
        Register   = { param([string]$Name, [string]$Path, $Definition) [void](Register-ScheduledTask -TaskName $Name -TaskPath $Path -InputObject $Definition -Force -ErrorAction Stop) }
        Unregister = { param([string]$Name, [string]$Path) Unregister-ScheduledTask -TaskName $Name -TaskPath $Path -Confirm:$false -ErrorAction Stop }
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
    # One run of the script without -SelfTest. -Mode is Print, Register or Unregister. Returns { Code; Lines }. With no -Path the window is the one of the commit refs/heads/master (see the help); -Path is the print mode only.
    # Test seams: -Scheduler (a hashtable of Get, Register, Unregister script blocks), -RepoRoot (the main checkout), -Git (see Get-DriftProbeRepoRoot), -DefinitionBuilder ({ param($Window, $RepoRoot) } returning a task).
    param([string]$Mode, [string]$Path = '', $Scheduler, [string]$RepoRoot = '', [scriptblock]$Git = $null, [scriptblock]$DefinitionBuilder = $null)
    $name = $script:DriftProbeTaskName
    $folder = $script:DriftProbeTaskPath
    $lines = New-Object System.Collections.Generic.List[string]

    if ($Mode -ceq 'Unregister') {
        try {
            $get = $Scheduler.Get
            $existing = & $get $name $folder
            if ($null -eq $existing) { $lines.Add("NOT-REGISTERED $name"); return (New-DriftProbeResult 0 $lines.ToArray()) }
            $remove = $Scheduler.Unregister
            & $remove $name $folder
            $lines.Add("UNREGISTERED $name")
            return (New-DriftProbeResult 0 $lines.ToArray())
        }
        catch { return (New-DriftProbeResult 1 @('ERROR unregister: ' + (Get-DriftProbeShortMessage $_))) }
    }

    # -Register reads the commit of master only: a file named by -Path would be a window that the live run never reads (also refused at the switches; ticket 7.12).
    if ($Mode -ceq 'Register' -and $Path -ne '') { return (New-DriftProbeResult 2 @('REFUSED bad-switches: -ConfigPath is only for the print mode (no other switch)')) }
    if ($RepoRoot -eq '') { $RepoRoot = Get-DriftProbeRepoRoot -Start $script:DriftProbeScriptRoot -Git $Git }
    if ($RepoRoot -eq '') { return (New-DriftProbeResult 2 @("REFUSED no-repo: git gave no main checkout for $($script:DriftProbeScriptRoot)")) }
    $configLine = ''
    if ($Path -ne '') {
        # -ConfigPath (print mode): another config file, read as it is. No commit, no comparison.
        $window = Read-DriftProbeTaskConfig -Path $Path
        if (-not $window.Ok) { return (New-DriftProbeResult 2 @("REFUSED $($window.Reason): $($window.Detail)")) }
    }
    else {
        # The window comes from the commit refs/heads/master of the main checkout, the config that the live run reads (also when this script runs from a linked worktree), never from the working file (ticket 7.12, R4).
        # The order: no-master, no-committed-config, bad-config (commit, then working file), config-not-committed, then the window and the limit of the commit.
        $committed = Get-DriftProbeCommittedConfig -RepoRoot $RepoRoot -Git $Git
        if (-not $committed.Ok) { return (New-DriftProbeResult 2 @("REFUSED $($committed.Reason): $($committed.Detail)")) }
        $source = "$($script:DriftProbeMasterRef) $($committed.Sha)"
        $parsed = ConvertFrom-DriftProbeConfigText -Text $committed.Text -Label 'committed config' -Source $source
        if (-not $parsed.Ok) { return (New-DriftProbeResult 2 @("REFUSED $($parsed.Reason): $($parsed.Detail)")) }
        $workingPath = Join-Path $RepoRoot.TrimEnd('\', '/') 'tools\drift-probe.config.json'
        $working = $null
        if (Test-Path -LiteralPath $workingPath -PathType Leaf) {
            $workingText = ''
            try { $workingText = [System.IO.File]::ReadAllText($workingPath) }
            catch { return (New-DriftProbeResult 2 @("REFUSED bad-config: the working file cannot be read: $workingPath")) }
            $workingParsed = ConvertFrom-DriftProbeConfigText -Text $workingText -Label 'working file' -Source $workingPath
            if (-not $workingParsed.Ok) { return (New-DriftProbeResult 2 @("REFUSED $($workingParsed.Reason): $($workingParsed.Detail)")) }
            $working = $workingParsed.Config
        }
        $differences = @(Get-DriftProbeConfigDifferences -Committed $parsed.Config -Working $working)
        if ($differences.Count -gt 0) {
            $where = $(if ($null -eq $working) { "the working file $workingPath does not exist" } else { "the working file $workingPath differs" })
            return (New-DriftProbeResult 2 @("REFUSED config-not-committed: $($differences -join ', ') ($where; the commit is $source; commit the change to master, or restore the file)"))
        }
        $window = Get-DriftProbeTaskSettings -Config $parsed.Config
        if (-not $window.Ok) { return (New-DriftProbeResult 2 @("REFUSED $($window.Reason): $($window.Detail)")) }
        $configLine = "CONFIG ${source}: $($script:DriftProbeConfigRelative)"
    }

    try {
        if ($null -eq $DefinitionBuilder) { $task = New-DriftProbeTaskDefinition -Window $window -RepoRoot $RepoRoot } else { $task = & $DefinitionBuilder $window $RepoRoot }
    }
    catch { return (New-DriftProbeResult 1 @('ERROR build: ' + (Get-DriftProbeShortMessage $_))) }
    $problems = @(Get-DriftProbeTaskProblems -Task $task -Window $window -RepoRoot $RepoRoot)
    if ($problems.Count -gt 0) { return (New-DriftProbeResult 2 @('REFUSED bad-definition: ' + ($problems -join '; '))) }

    if ($configLine -ne '') { $lines.Add($configLine) }
    foreach ($line in @(Format-DriftProbeTaskDefinition -Task $task)) { $lines.Add($line) }
    if ($Mode -ceq 'Register') {
        # The action names this file; a task without it fails each night and nothing reports it.
        $liveRun = Join-Path $RepoRoot.TrimEnd('\', '/') 'tools\live-run.ps1'
        if (-not (Test-Path -LiteralPath $liveRun -PathType Leaf)) { $lines.Add("REFUSED no-live-run: the main checkout has no $liveRun"); return (New-DriftProbeResult 2 $lines.ToArray()) }
        try {
            $add = $Scheduler.Register
            & $add $name $folder $task
        }
        catch { $lines.Add('ERROR register: ' + (Get-DriftProbeShortMessage $_)); return (New-DriftProbeResult 1 $lines.ToArray()) }
        $lines.Add("REGISTERED $name")
        return (New-DriftProbeResult 0 $lines.ToArray())
    }
    $lines.Add('NOT-REGISTERED (use -Register)')
    return (New-DriftProbeResult 0 $lines.ToArray())
}

function Invoke-DriftProbeMain {
    # The run of the script without -SelfTest, from its switches: { Code; Lines }. -SchedulerFactory makes the scheduler; it is called only for -Register and -Unregister (the print mode needs none).
    # The body of the script calls it with the real scheduler; the self-test calls it with a fake one (r4-t6-main-wires-the-switches). -RepoRoot is a seam of the self-test ('' = from git).
    param([bool]$IsRegister, [bool]$IsUnregister, [string]$Path, [scriptblock]$SchedulerFactory, [string]$RepoRoot = '')
    $mode = Resolve-DriftProbeMode -IsRegister $IsRegister -IsUnregister $IsUnregister
    $scheduler = $null
    if ($mode -cne 'Print') { $scheduler = & $SchedulerFactory }
    return (Invoke-DriftProbeTaskCommand -Mode $mode -Path $Path -Scheduler $scheduler -RepoRoot $RepoRoot)
}

# --- -SelfTest ---

function Invoke-DriftProbeShimSeamCases {
    # The blocks of New-DriftProbeRealScheduler run on functions of this scope with the names Get-ScheduledTask, Register-ScheduledTask and Unregister-ScheduledTask (shims), which keep their parameters
    # and reach no task scheduler. A function comes before a cmdlet of the same name, and the blocks see this scope (the scope of a call is a child of its caller). Before any call, each name must resolve
    # to a function of this file: when one does not, the case fails and calls nothing. The caller runs this only when the seam rule is clean (bare names, so no module name skips a shim).
    param($Window, [string]$RepoRoot)
    $record = New-Object System.Collections.Generic.List[object]
    $shim = [pscustomobject]@{ Get = 'found' }
    function Get-ScheduledTask {
        [CmdletBinding()]
        param([string]$TaskName, [string]$TaskPath)
        $record.Add([pscustomobject]@{ Verb = 'Get'; TaskName = $TaskName; TaskPath = $TaskPath })
        if ($shim.Get -ceq 'found') { return [pscustomobject]@{ TaskName = $TaskName; TaskPath = $TaskPath } }
        $category = [System.Management.Automation.ErrorCategory]::PermissionDenied
        $id = 'AccessDenied,Get-ScheduledTask'
        if ($shim.Get -ceq 'not-found') { $category = [System.Management.Automation.ErrorCategory]::ObjectNotFound; $id = 'CmdletizationQuery_NotFound,Get-ScheduledTask' }
        throw (New-Object System.Management.Automation.ErrorRecord ((New-Object System.Exception ('simulated ' + $shim.Get)), $id, $category, $TaskName))
    }
    function Register-ScheduledTask {
        [CmdletBinding()]
        param([string]$TaskName, [string]$TaskPath, $InputObject, [switch]$Force)
        $record.Add([pscustomobject]@{ Verb = 'Register'; TaskName = $TaskName; TaskPath = $TaskPath; InputObject = $InputObject; Force = [bool]$Force })
    }
    function Unregister-ScheduledTask {
        [CmdletBinding()]
        param([string]$TaskName, [string]$TaskPath, [switch]$Confirm)
        $record.Add([pscustomobject]@{ Verb = 'Unregister'; TaskName = $TaskName; TaskPath = $TaskPath; ConfirmGiven = $PSBoundParameters.ContainsKey('Confirm'); Confirm = [bool]$Confirm })
    }
    $self = [System.IO.Path]::GetFullPath($script:DriftProbeSelf)
    $unshimmed = @(@('Get-ScheduledTask', 'Register-ScheduledTask', 'Unregister-ScheduledTask') | Where-Object {
            $command = Get-Command -Name $_ -ErrorAction SilentlyContinue
            -not ($null -ne $command -and $command.CommandType -eq [System.Management.Automation.CommandTypes]::Function -and $null -ne $command.ScriptBlock.File -and [System.IO.Path]::GetFullPath($command.ScriptBlock.File) -ieq $self)
        })
    if ($unshimmed.Count -gt 0) { Add-DriftProbeCase -Name 'r4-t6-real-seam-runs-on-shims' -Ok $false -Detail ('not run: these names are not the shims: ' + ($unshimmed -join ', ')); return }
    $name = $script:DriftProbeTaskName

    # -Register: one Register-ScheduledTask with the exact name, the root folder, -Force and the checked definition.
    $record.Clear()
    $run = Invoke-DriftProbeTaskCommand -Mode Register -Path '' -Scheduler (New-DriftProbeRealScheduler) -RepoRoot $RepoRoot
    $registered = @($record | Where-Object { $_.Verb -ceq 'Register' })
    $ok = $run.Code -eq 0 -and $record.Count -eq 1 -and $registered.Count -eq 1 -and $registered[0].TaskName -ceq $name -and $registered[0].TaskPath -ceq '\' -and $registered[0].Force -and
        @(Get-DriftProbeTaskProblems -Task $registered[0].InputObject -Window $Window -RepoRoot $RepoRoot).Count -eq 0
    Add-DriftProbeCase -Name 'r4-t6-real-seam-runs-on-shims-register' -Ok $ok -Detail "exit $($run.Code), calls [$(@($record | ForEach-Object { $_.Verb + ' ' + $_.TaskName + ' ' + $_.TaskPath }) -join ',')], lines [$($run.Lines -join ' | ')]"

    # -Unregister with the task: Get, then Unregister with the exact name, the root folder and -Confirm:$false.
    $record.Clear(); $shim.Get = 'found'
    $run = Invoke-DriftProbeTaskCommand -Mode Unregister -Scheduler (New-DriftProbeRealScheduler)
    $verbs = @($record | ForEach-Object { $_.Verb }) -join ','
    $removed = @($record | Where-Object { $_.Verb -ceq 'Unregister' })
    $ok = $run.Code -eq 0 -and $verbs -ceq 'Get,Unregister' -and @($record | Where-Object { $_.TaskName -cne $name -or $_.TaskPath -cne '\' }).Count -eq 0 -and $removed[0].ConfirmGiven -and -not $removed[0].Confirm -and $run.Lines[-1] -ceq "UNREGISTERED $name"
    Add-DriftProbeCase -Name 'r4-t6-real-seam-runs-on-shims-unregister' -Ok $ok -Detail "exit $($run.Code), calls [$verbs], lines [$($run.Lines -join ' | ')]"

    # Its negatives: "not found" is no task and no removal (exit 0); another error of the query is an error and no removal (exit 1), not "no task".
    $record.Clear(); $shim.Get = 'not-found'
    $run = Invoke-DriftProbeTaskCommand -Mode Unregister -Scheduler (New-DriftProbeRealScheduler)
    $verbs = @($record | ForEach-Object { $_.Verb }) -join ','
    Add-DriftProbeCase -Name 'r4-t6-real-seam-runs-on-shims-not-found' -Ok ($run.Code -eq 0 -and $verbs -ceq 'Get' -and $run.Lines[-1] -ceq "NOT-REGISTERED $name") -Detail "exit $($run.Code), calls [$verbs], lines [$($run.Lines -join ' | ')]"
    $record.Clear(); $shim.Get = 'denied'
    $run = Invoke-DriftProbeTaskCommand -Mode Unregister -Scheduler (New-DriftProbeRealScheduler)
    $verbs = @($record | ForEach-Object { $_.Verb }) -join ','
    Add-DriftProbeCase -Name 'r4-t6-real-seam-runs-on-shims-query-error' -Ok ($run.Code -eq 1 -and $verbs -ceq 'Get' -and $run.Lines[-1] -like 'ERROR unregister: *simulated denied*') -Detail "exit $($run.Code), calls [$verbs], lines [$($run.Lines -join ' | ')]"
}

function Add-DriftProbeCase {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    $script:caseCount++
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $script:caseLedger }
    else { $script:caseFailed++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $script:caseLedger }
}

function New-DriftProbeFakeScheduler {
    # A scheduler that keeps its calls in .State.Calls and registers nothing. -Existing: Get finds a task. -RegisterThrows: Register throws.
    param([bool]$Existing = $false, [bool]$RegisterThrows = $false)
    # .State.Paths keeps the folder of each call, in the order of .State.Calls.
    $state = [pscustomobject]@{ Calls = (New-Object System.Collections.Generic.List[string]); Paths = (New-Object System.Collections.Generic.List[string]); Registered = (New-Object System.Collections.Generic.List[object]); Existing = $Existing; Throws = $RegisterThrows }
    return @{
        State      = $state
        Get        = { param([string]$Name, [string]$Path) $state.Calls.Add("Get $Name"); $state.Paths.Add($Path); if ($state.Existing) { return [pscustomobject]@{ TaskName = $Name } }; return $null }.GetNewClosure()
        Register   = { param([string]$Name, [string]$Path, $Definition) $state.Calls.Add("Register $Name"); $state.Paths.Add($Path); if ($state.Throws) { throw 'simulated register failure' }; $state.Registered.Add($Definition) }.GetNewClosure()
        Unregister = { param([string]$Name, [string]$Path) $state.Calls.Add("Unregister $Name"); $state.Paths.Add($Path) }.GetNewClosure()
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
    # A run of the command on the fake scheduler with the main checkout -RepoRoot (C:\r by default, which does not exist; no git).
    param([string]$Mode, [string]$Path, $Scheduler, [scriptblock]$DefinitionBuilder = $null, [string]$RepoRoot = 'C:\r')
    return (Invoke-DriftProbeTaskCommand -Mode $Mode -Path $Path -Scheduler $Scheduler -RepoRoot $RepoRoot -DefinitionBuilder $DefinitionBuilder)
}

function Get-DriftProbeBareCommandName {
    # The name of a command with no module or folder before it: `ScheduledTasks\Register-ScheduledTask` and `C:\Windows\System32\schtasks.exe` give `Register-ScheduledTask` and `schtasks.exe`.
    param([System.Management.Automation.Language.CommandAst]$Command)
    $commandName = [string]$Command.GetCommandName()
    return (($commandName -split '[\\/]')[-1])
}

function Get-DriftProbeRegistrationCommands {
    # "<function or (script)>:<command>" of every command of the AST that registers, changes or removes a task.
    param([System.Management.Automation.Language.Ast]$Ast)
    $names = @('Register-ScheduledTask', 'Unregister-ScheduledTask', 'Set-ScheduledTask', 'Start-ScheduledTask', 'Stop-ScheduledTask', 'Enable-ScheduledTask', 'Disable-ScheduledTask', 'Register-ScheduledJob',
        'Invoke-CimMethod', 'New-CimInstance', 'Set-CimInstance', 'Remove-CimInstance', 'schtasks', 'schtasks.exe')
    $found = New-Object System.Collections.Generic.List[string]
    foreach ($command in @($Ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.CommandAst] }, $true))) {
        $commandName = Get-DriftProbeBareCommandName $command
        if ($names -notcontains $commandName) { continue }
        $parent = $command.Parent
        while ($null -ne $parent -and $parent -isnot [System.Management.Automation.Language.FunctionDefinitionAst]) { $parent = $parent.Parent }
        $owner = '(script)'
        if ($null -ne $parent) { $owner = $parent.Name }
        $found.Add("${owner}:$commandName")
    }
    return $found.ToArray()
}

function Test-DriftProbeVariableAst {
    # True when -Value is the plain variable $<Name> (for example $Name, $Path, $false), not an expression, a text or another variable.
    param($Value, [string]$Name)
    return ($Value -is [System.Management.Automation.Language.VariableExpressionAst] -and $Value.VariablePath.UserPath -ceq $Name)
}

function Get-DriftProbeSeamProblems {
    # The calls of Register-ScheduledTask and Unregister-ScheduledTask (also with a module before the name) that are not the seam of AD-23:
    #   both: -TaskName is the variable $Name and -TaskPath the variable $Path (so no wildcard, no other name, no other folder);
    #   Register: -InputObject $Definition, -Force with no value or with $true, and none of -Xml, -User, -Password, -Principal, -Trigger, -Action, -Settings;
    #   Unregister: -Confirm:$false (no bare -Confirm, no -Confirm:$true).
    param([System.Management.Automation.Language.Ast]$Ast)
    $problems = New-Object System.Collections.Generic.List[string]
    $forbidden = @('xml', 'user', 'password', 'principal', 'trigger', 'action', 'settings')
    foreach ($command in @($Ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.CommandAst] }, $true))) {
        $commandName = Get-DriftProbeBareCommandName $command
        if ($commandName -ne 'Register-ScheduledTask' -and $commandName -ne 'Unregister-ScheduledTask') { continue }
        $isRegister = $commandName -eq 'Register-ScheduledTask'
        # The seam calls the bare name: a name with a module before it skips the functions of the same name that the self-test puts in its place (r4-t6-real-seam-runs-on-shims).
        if ([string]$command.GetCommandName() -cne $commandName) { $problems.Add("$commandName has a module or folder before its name") }
        $elements = @($command.CommandElements)
        # Parameter name (lower case) -> { Colon: the value of `-P:<v>` or $null; Next: the element after `-P` when it is not a parameter, or $null }. The first use of a name counts.
        $found = @{}
        for ($index = 1; $index -lt $elements.Count; $index++) {
            $element = $elements[$index]
            if ($element -isnot [System.Management.Automation.Language.CommandParameterAst]) { continue }
            $key = $element.ParameterName.ToLowerInvariant()
            if ($found.ContainsKey($key)) { continue }
            $next = $null
            if ($null -eq $element.Argument -and $index + 1 -lt $elements.Count -and $elements[$index + 1] -isnot [System.Management.Automation.Language.CommandParameterAst]) { $next = $elements[$index + 1] }
            $found[$key] = [pscustomobject]@{ Colon = $element.Argument; Next = $next }
        }
        foreach ($rule in @(@('taskname', 'TaskName', 'Name'), @('taskpath', 'TaskPath', 'Path'))) {
            if (-not $found.ContainsKey($rule[0])) { $problems.Add("$commandName has no -$($rule[1])"); continue }
            $value = $found[$rule[0]].Colon
            if ($null -eq $value) { $value = $found[$rule[0]].Next }
            if (-not (Test-DriftProbeVariableAst $value $rule[2])) { $problems.Add("$commandName has a -$($rule[1]) that is not `$$($rule[2])") }
        }
        if ($isRegister) {
            if (-not $found.ContainsKey('inputobject')) { $problems.Add("$commandName has no -InputObject") }
            else {
                $value = $found['inputobject'].Colon
                if ($null -eq $value) { $value = $found['inputobject'].Next }
                if (-not (Test-DriftProbeVariableAst $value 'Definition')) { $problems.Add("$commandName has an -InputObject that is not `$Definition") }
            }
            if (-not $found.ContainsKey('force')) { $problems.Add("$commandName has no -Force") }
            elseif ($null -ne $found['force'].Colon -and -not (Test-DriftProbeVariableAst $found['force'].Colon 'true')) { $problems.Add("$commandName has a -Force that is not on") }
            foreach ($name in $forbidden) { if ($found.ContainsKey($name)) { $problems.Add("$commandName has -$name (only -InputObject gives the definition)") } }
        }
        else {
            if (-not $found.ContainsKey('confirm') -or -not (Test-DriftProbeVariableAst $found['confirm'].Colon 'false')) { $problems.Add("$commandName has no -Confirm:`$false") }
        }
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
    # Read only: $null when the task is not registered in the root folder, else its XML. A query that fails throws (the case fails; it does not see "the same state").
    $task = Get-DriftProbeRootTask -Name $script:DriftProbeTaskName -Path $script:DriftProbeTaskPath
    if ($null -eq $task) { return $null }
    return [string](Export-ScheduledTask -TaskPath $script:DriftProbeTaskPath -TaskName $script:DriftProbeTaskName -ErrorAction Stop)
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

function New-DriftProbeTestRepo {
    # A git repository in -Temp\-Name for the cases that read the commit of master (ticket 7.12): the branch -Branch and one commit that holds tools\drift-probe.config.json with the text -CommittedText (no such file
    # when it is $null) and, with -LiveRun, tools\live-run.ps1. After the commit the working file gets -WorkingText ($null: the file is removed). No hook and no template of the user's git config runs. { Dir; Ok }.
    param([string]$Temp, [string]$Name, [string]$Branch = 'master', $CommittedText = $null, $WorkingText = $null, [switch]$LiveRun)
    $dir = Join-Path $Temp $Name
    $noHooks = Join-Path $Temp 'no-hooks'
    [void](New-Item -ItemType Directory -Path $noHooks -Force)
    $tools = Join-Path $dir 'tools'
    $file = Join-Path $tools 'drift-probe.config.json'
    $identity = @('-c', "core.hooksPath=$noHooks", '-c', 'user.name=drift-probe-test', '-c', 'user.email=drift-probe-test@example.invalid', '-c', 'commit.gpgsign=false')
    $ok = (Invoke-DriftProbeGit -Arguments @('-c', "init.templateDir=$noHooks", 'init', '-q', "--initial-branch=$Branch", $dir)).ExitCode -eq 0
    if ($ok) {
        [void](New-Item -ItemType Directory -Path $tools -Force)
        if ($null -ne $CommittedText) { [System.IO.File]::WriteAllText($file, [string]$CommittedText) }
        if ($LiveRun) { [System.IO.File]::WriteAllText((Join-Path $tools 'live-run.ps1'), "exit 0`r`n") }
        $ok = (Invoke-DriftProbeGit -Arguments (@('-C', $dir) + $identity + @('add', '--all'))).ExitCode -eq 0
    }
    if ($ok) { $ok = (Invoke-DriftProbeGit -Arguments (@('-C', $dir) + $identity + @('commit', '--allow-empty', '-q', '-m', 'init'))).ExitCode -eq 0 }
    if ($null -ne $WorkingText) { [System.IO.File]::WriteAllText($file, [string]$WorkingText) }
    elseif (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
    return [pscustomobject]@{ Dir = $dir; Ok = $ok }
}

function Get-DriftProbeFullConfigJson {
    # A config text with the five keys of the list (windowStart 01:00, windowEnd 04:00, taskTimeLimitMinutes 90, allowLocked false, nights 7); -Override replaces the JSON text of a key, -Extra is added after the last key.
    param([hashtable]$Override = @{}, [string]$Extra = '')
    $values = [ordered]@{ windowStart = '"01:00"'; windowEnd = '"04:00"'; taskTimeLimitMinutes = '90'; allowLocked = 'false'; nights = '7' }
    foreach ($key in @($Override.Keys)) { $values[$key] = $Override[$key] }
    return ('{ ' + ((@($values.Keys | ForEach-Object { '"{0}": {1}' -f $_, $values[$_] })) -join ', ') + $Extra + ' }')
}

function Test-DriftProbeRefused {
    # True when -Run is a refusal (exit 2) whose first line starts with -Prefix and that printed no TASK line.
    param($Run, [string]$Prefix)
    return ($Run.Code -eq 2 -and @($Run.Lines).Count -gt 0 -and ([string]$Run.Lines[0]).StartsWith($Prefix, [System.StringComparison]::Ordinal) -and @($Run.Lines | Where-Object { $_ -like 'TASK *' }).Count -eq 0)
}

function Invoke-DriftProbeCommitSourceCases {
    # The cases r12-*: with no -ConfigPath the window comes from the commit refs/heads/master of the main checkout (ticket 7.12, R4-C1 to R4-C11 of the plan). Each repository is a temporary git repository.
    param([string]$Temp, [string]$WindowConfig)
    $name = $script:DriftProbeTaskName
    $windowText = Get-DriftProbeWindowJson
    $fullText = Get-DriftProbeFullConfigJson

    # R4-C1: the commit has no window and the working file has one. The print and -Register both refuse; -Register calls no scheduler.
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-c1' -CommittedText (Get-DriftProbeWindowJson -StartJson '""' -EndJson '""') -WorkingText $windowText -LiveRun
    $print = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
    $fake = New-DriftProbeFakeScheduler
    $register = Invoke-DriftProbeTestRun -Mode Register -Path '' -Scheduler $fake -RepoRoot $repo.Dir
    $prefix = 'REFUSED config-not-committed: windowStart, windowEnd ('
    Add-DriftProbeCase -Name 'r12-commit-without-window-working-with-window-is-refused' -Ok ($repo.Ok -and (Test-DriftProbeRefused $print $prefix) -and (Test-DriftProbeRefused $register $prefix) -and $fake.State.Calls.Count -eq 0) -Detail "expected exit 2 and $prefix...; got print exit $($print.Code), lines [$($print.Lines -join ' | ')]; register exit $($register.Code), lines [$($register.Lines -join ' | ')], calls [$($fake.State.Calls -join ',')]"

    # R4-C2: the commit and the working file have the same values in another layout and order (and a BOM): the window of the commit is printed.
    $layout = [string][char]0xFEFF + "{`r`n  `"allowLocked`": false,`r`n  `"nights`": 7,`r`n  `"windowEnd`": `"05:00`",`r`n  `"windowStart`": `"02:00`"`r`n}`r`n"
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-c2' -CommittedText (Get-DriftProbeWindowJson -StartJson '"02:00"' -EndJson '"05:00"') -WorkingText $layout
    $sha = [string]@((Invoke-DriftProbeGit -Arguments @('-C', $repo.Dir, 'rev-parse', $script:DriftProbeMasterRef)).Lines)[0]
    $fake = New-DriftProbeFakeScheduler
    $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler $fake -RepoRoot $repo.Dir
    $text = $run.Lines -join "`n"
    Add-DriftProbeCase -Name 'r12-commit-equals-working-prints-the-commit-window' -Ok ($repo.Ok -and $sha.Length -eq 40 -and $run.Code -eq 0 -and $run.Lines -ccontains "CONFIG refs/heads/master ${sha}: tools/drift-probe.config.json" -and $text -match '(?m)^TRIGGER daily at=02:00 ' -and $run.Lines[-1] -ceq 'NOT-REGISTERED (use -Register)' -and $fake.State.Calls.Count -eq 0) -Detail "sha '$sha', exit $($run.Code), lines [$($run.Lines -join ' | ')]"

    # R4-C3: a difference outside the list is not refused. Its negative: R4-C4.
    $outside = [ordered]@{ 'devicesPath' = @(', "devicesPath": "a.json"', ', "devicesPath": "b.json"'); 'devicesMarkers' = @(', "devicesMarkers": ["a"]', ', "devicesMarkers": ["b", "c"]') }
    foreach ($key in $outside.Keys) {
        $repo = New-DriftProbeTestRepo -Temp $Temp -Name "r12-c3-$key" -CommittedText (Get-DriftProbeFullConfigJson -Extra $outside[$key][0]) -WorkingText (Get-DriftProbeFullConfigJson -Extra $outside[$key][1])
        $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
        Add-DriftProbeCase -Name "r12-difference-outside-the-list-is-not-refused-$key" -Ok ($repo.Ok -and $run.Code -eq 0 -and $run.Lines[-1] -ceq 'NOT-REGISTERED (use -Register)' -and (($run.Lines -join "`n") -match '(?m)^TRIGGER daily at=01:00 ')) -Detail (Get-DriftProbeRunDetail $run)
    }

    # R4-C4: a difference in one key of the list: the refusal names that key and no other.
    $inList = [ordered]@{ 'windowStart' = '"02:00"'; 'windowEnd' = '"05:00"'; 'taskTimeLimitMinutes' = '60'; 'allowLocked' = 'true'; 'nights' = '5' }
    foreach ($key in $inList.Keys) {
        $repo = New-DriftProbeTestRepo -Temp $Temp -Name "r12-c4-$key" -CommittedText $fullText -WorkingText (Get-DriftProbeFullConfigJson -Override @{ $key = $inList[$key] })
        $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
        Add-DriftProbeCase -Name "r12-difference-in-$key-is-refused" -Ok ($repo.Ok -and (Test-DriftProbeRefused $run "REFUSED config-not-committed: $key (")) -Detail "expected exit 2 and REFUSED config-not-committed: $key (...); got $(Get-DriftProbeRunDetail $run)"
    }

    # R4-C5: no master. The working file has a window and is not a source.
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-c5' -Branch 'other' -CommittedText $windowText -WorkingText $windowText -LiveRun
    $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
    Add-DriftProbeCase -Name 'r12-no-master-is-refused' -Ok ($repo.Ok -and (Test-DriftProbeRefused $run 'REFUSED no-master: ')) -Detail (Get-DriftProbeRunDetail $run)

    # R4-C6: master has no config file.
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-c6' -CommittedText $null -WorkingText $windowText -LiveRun
    $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
    Add-DriftProbeCase -Name 'r12-no-committed-config-is-refused' -Ok ($repo.Ok -and (Test-DriftProbeRefused $run 'REFUSED no-committed-config: ')) -Detail (Get-DriftProbeRunDetail $run)

    # R4-C7: the text of the commit is no JSON. R4-C8: the working file is no JSON. R4-C9: no working file.
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-c7' -CommittedText 'not json' -WorkingText $windowText
    $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
    Add-DriftProbeCase -Name 'r12-committed-config-not-json-is-refused' -Ok ($repo.Ok -and (Test-DriftProbeRefused $run 'REFUSED bad-config: ') -and $run.Lines[0].Contains('refs/heads/master')) -Detail (Get-DriftProbeRunDetail $run)
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-c8' -CommittedText $windowText -WorkingText 'not json'
    $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
    Add-DriftProbeCase -Name 'r12-working-config-not-json-is-refused' -Ok ($repo.Ok -and (Test-DriftProbeRefused $run 'REFUSED bad-config: ') -and $run.Lines[0].Contains('working file')) -Detail (Get-DriftProbeRunDetail $run)
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-c9' -CommittedText $fullText -WorkingText $null
    $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
    Add-DriftProbeCase -Name 'r12-missing-working-file-is-refused' -Ok ($repo.Ok -and (Test-DriftProbeRefused $run 'REFUSED config-not-committed: windowStart, windowEnd, taskTimeLimitMinutes, allowLocked, nights (')) -Detail (Get-DriftProbeRunDetail $run)

    # The review of this ticket: the parser branches and the checks of the window and the limit run on the text of the commit (git show), with a BOM too.
    $bomText = [string][char]0xFEFF + ((Get-DriftProbeFullConfigJson) -replace ', ', ",`r`n  ")
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-bom' -CommittedText $bomText -WorkingText $fullText
    $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
    Add-DriftProbeCase -Name 'r12-committed-config-with-a-bom-is-read' -Ok ($repo.Ok -and $run.Code -eq 0 -and $run.Lines[0].StartsWith('CONFIG refs/heads/master ') -and (($run.Lines -join "`n") -match '(?m)^TRIGGER daily at=01:00 ')) -Detail (Get-DriftProbeRunDetail $run)
    foreach ($form in @(@('not-an-object', '[1]', 'is not a JSON object'), @('empty', '   ', 'is empty'))) {
        $repo = New-DriftProbeTestRepo -Temp $Temp -Name "r12-bad-committed-$($form[0])" -CommittedText $form[1] -WorkingText $windowText
        $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
        Add-DriftProbeCase -Name "r12-committed-config-$($form[0])-is-refused" -Ok ($repo.Ok -and (Test-DriftProbeRefused $run 'REFUSED bad-config: ') -and $run.Lines[0].Contains($form[2])) -Detail (Get-DriftProbeRunDetail $run)
    }
    $badWindowText = Get-DriftProbeFullConfigJson -Override @{ windowStart = '"25:00"' }
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-bad-window' -CommittedText $badWindowText -WorkingText $badWindowText
    $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
    Add-DriftProbeCase -Name 'r12-window-of-the-commit-is-checked' -Ok ($repo.Ok -and (Test-DriftProbeRefused $run 'REFUSED bad-window: ')) -Detail (Get-DriftProbeRunDetail $run)
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-limit' -CommittedText $fullText -WorkingText $fullText
    $run = Invoke-DriftProbeTestRun -Mode Print -Path '' -Scheduler (New-DriftProbeFakeScheduler) -RepoRoot $repo.Dir
    Add-DriftProbeCase -Name 'r12-time-limit-comes-from-the-commit' -Ok ($repo.Ok -and $run.Code -eq 0 -and (($run.Lines -join "`n") -match '(?m)^SETTINGS .* executionTimeLimit=PT1H30M ')) -Detail (Get-DriftProbeRunDetail $run)

    # R4-C10: -Register reads the commit: one Register call with the window of the commit.
    $repo = New-DriftProbeTestRepo -Temp $Temp -Name 'r12-c10' -CommittedText $windowText -WorkingText $windowText -LiveRun
    $fake = New-DriftProbeFakeScheduler
    $run = Invoke-DriftProbeTestRun -Mode Register -Path '' -Scheduler $fake -RepoRoot $repo.Dir
    $window = Get-DriftProbeTaskSettings -Config (ConvertFrom-Json -InputObject $windowText)
    $recorded = $fake.State.Registered.ToArray()
    $clean = $recorded.Count -eq 1 -and @(Get-DriftProbeTaskProblems -Task $recorded[0] -Window $window -RepoRoot $repo.Dir).Count -eq 0
    Add-DriftProbeCase -Name 'r12-register-reads-the-commit' -Ok ($repo.Ok -and $run.Code -eq 0 -and (Get-DriftProbeCallCount $fake 'Register') -eq 1 -and $clean -and (($run.Lines -join "`n") -match '(?m)^TRIGGER daily at=01:00 ') -and $run.Lines[-1] -ceq "REGISTERED $name") -Detail "exit $($run.Code), calls [$($fake.State.Calls -join ',')], lines [$($run.Lines -join ' | ')]"

    # R4-C11: -Register with a path is refused in the command itself (the switches refuse it too, r4-t9). No scheduler call.
    $fake = New-DriftProbeFakeScheduler
    $run = Invoke-DriftProbeTaskCommand -Mode Register -Path $WindowConfig -Scheduler $fake -RepoRoot $repo.Dir
    Add-DriftProbeCase -Name 'r12-register-with-config-path-is-refused' -Ok ($run.Code -eq 2 -and $run.Lines[0].StartsWith('REFUSED bad-switches: ') -and $fake.State.Calls.Count -eq 0) -Detail (Get-DriftProbeRunDetail $run)

    # The ref is the ref of the live run (a copy, so a drift is found here), and the key list is the list of the plan. Each has its negative on a short sample.
    $startPath = Join-Path $script:DriftProbeScriptRoot 'live-run\start.ps1'
    $startText = ''
    if (Test-Path -LiteralPath $startPath -PathType Leaf) { $startText = [System.IO.File]::ReadAllText($startPath) }
    $refPattern = '(?m)^\s*\$script:LiveRunMasterRef\s*=\s*''refs/heads/master''\s*$'
    $sampleOther = '$script:LiveRunMasterRef = ''refs/heads/main'''
    Add-DriftProbeCase -Name 'r12-ref-is-the-ref-of-the-live-run' -Ok ($script:DriftProbeMasterRef -ceq 'refs/heads/master' -and [regex]::IsMatch($startText, $refPattern) -and -not [regex]::IsMatch($sampleOther, $refPattern)) -Detail "tools/live-run/start.ps1 has no line `$script:LiveRunMasterRef = 'refs/heads/master' (read $($startText.Length) characters), or the ref of this script is '$($script:DriftProbeMasterRef)'"
    $expectedKeys = 'windowStart,windowEnd,taskTimeLimitMinutes,allowLocked,nights'
    Add-DriftProbeCase -Name 'r12-key-list-is-the-list-of-the-plan' -Ok (@($script:DriftProbeCommittedKeys).Count -eq 5 -and ($script:DriftProbeCommittedKeys -join ',') -ceq $expectedKeys -and -not (('windowEnd,windowStart,taskTimeLimitMinutes,allowLocked,nights') -ceq $expectedKeys)) -Detail ('the list is: ' + ($script:DriftProbeCommittedKeys -join ','))

    # The rule of the differences on short inputs in memory.
    $base = '{ "windowStart": "01:00", "windowEnd": "04:00", "nights": 7 }'
    $short = [ordered]@{
        'equal'               = @($base, '{ "nights": 7, "windowEnd": "04:00",   "windowStart": "01:00" }', '')
        'key-case'            = @($base, '{ "WindowStart": "01:00", "windowEnd": "04:00", "nights": 7 }', 'windowStart')
        'key-only-in-working' = @($base, '{ "windowStart": "01:00", "windowEnd": "04:00", "nights": 7, "allowLocked": false }', 'allowLocked')
        'key-only-in-commit'  = @($base, '{ "windowStart": "01:00", "windowEnd": "04:00" }', 'nights')
        'type-of-value'       = @($base, '{ "windowStart": "01:00", "windowEnd": "04:00", "nights": "7" }', 'nights')
        'outside-the-list'    = @($base, '{ "windowStart": "01:00", "windowEnd": "04:00", "nights": 7, "devicesPath": "x" }', '')
        'no-working-file'     = @($base, $null, 'windowStart,windowEnd,nights')
    }
    $misjudged = New-Object System.Collections.Generic.List[string]
    foreach ($form in $short.Keys) {
        $working = $null
        if ($null -ne $short[$form][1]) { $working = ConvertFrom-Json -InputObject $short[$form][1] }
        $found = (@(Get-DriftProbeConfigDifferences -Committed (ConvertFrom-Json -InputObject $short[$form][0]) -Working $working) -join ',')
        if ($found -cne $short[$form][2]) { $misjudged.Add("$form gave '$found', expected '$($short[$form][2])'") }
    }
    Add-DriftProbeCase -Name 'r12-differences-rule-judges-short-inputs' -Ok ($misjudged.Count -eq 0) -Detail ('misjudged: ' + ($misjudged -join ' | '))
}

function Get-DriftProbeRunDetail {
    param($Run)
    return "exit $($Run.Code), lines [$($Run.Lines -join ' | ')]"
}

function Invoke-DriftProbeTaskSelfTestCases {
    param([string]$Temp)
    $windowJson = Get-DriftProbeWindowJson
    $windowConfig = Write-DriftProbeTestConfig -Dir $Temp -Name 'window.json' -Json $windowJson
    $noWindowConfig = Write-DriftProbeTestConfig -Dir $Temp -Name 'empty-window.json' -Json '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": false }'
    $name = $script:DriftProbeTaskName
    $window = Get-DriftProbeTaskSettings -Config (ConvertFrom-Json -InputObject $windowJson)
    $good = New-DriftProbeTaskDefinition -Window $window -RepoRoot 'C:\r'
    # A main checkout on disk, a git repository whose master commit holds the window and tools\live-run.ps1, for the -Register runs and the runs with no -ConfigPath (C:\r has no repository and no such file).
    $fakeRepo = (New-DriftProbeTestRepo -Temp $Temp -Name 'repo' -Branch 'master' -CommittedText $windowJson -WorkingText $windowJson -LiveRun).Dir
    $noLiveRunRepo = (New-DriftProbeTestRepo -Temp $Temp -Name 'repo-no-live-run' -Branch 'master' -CommittedText $windowJson -WorkingText $windowJson).Dir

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
        'key-case'      = '{ "WindowStart": "01:00", "WindowEnd": "04:00" }'
    }
    foreach ($form in $noWindowForms.Keys) {
        $path = Write-DriftProbeTestConfig -Dir $Temp -Name "nowindow-$form.json" -Json $noWindowForms[$form]
        $fake = New-DriftProbeFakeScheduler
        $run = Invoke-DriftProbeTestRun -Mode Print -Path $path -Scheduler $fake
        Add-DriftProbeCase -Name "r4-t2-no-window-$form" -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED no-window: *' -and @($run.Lines | Where-Object { $_ -like 'TASK *' }).Count -eq 0) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    }
    $fake = New-DriftProbeFakeScheduler
    $noWindowRepo = (New-DriftProbeTestRepo -Temp $Temp -Name 'repo-no-window' -Branch 'master' -CommittedText '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": false }' -WorkingText '{ "windowStart": "", "windowEnd": "", "nights": 7, "allowLocked": false }' -LiveRun).Dir
    $run = Invoke-DriftProbeTestRun -Mode Register -Path '' -Scheduler $fake -RepoRoot $noWindowRepo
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
    foreach ($form in @(@('empty', ''), @('blank', "  `r`n  "))) {
        $path = Write-DriftProbeTestConfig -Dir $Temp -Name "config-$($form[0]).json" -Json $form[1]
        $run = Invoke-DriftProbeTestRun -Mode Print -Path $path -Scheduler (New-DriftProbeFakeScheduler)
        Add-DriftProbeCase -Name "r4-t4-config-$($form[0])-file" -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED bad-config: the config file is empty*') -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    }
    # With no -ConfigPath the window comes from the commit refs/heads/master of the main checkout, not from the working file (ticket 7.12): the cases r12-* below replace the two r4-t4-default-config-* cases of ticket 7.8.
    Invoke-DriftProbeCommitSourceCases -Temp $Temp -WindowConfig $windowConfig

    # R4-T5: the checks of the definition. The right one has no problem; each change below gives a problem that names the setting.
    $baseProblems = @(Get-DriftProbeTaskProblems -Task $good -Window $window -RepoRoot 'C:\r')
    Add-DriftProbeCase -Name 'r4-t5-right-definition-has-no-problem' -Ok ($baseProblems.Count -eq 0) -Detail ("problems: " + ($baseProblems -join ' | '))
    # The whole text of the arguments, written out: the case does not take it from Get-DriftProbeActionArguments.
    $hidden = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File "C:\r\tools\live-run.ps1" -Trigger probe'
    Add-DriftProbeCase -Name 'r4-t5-action-hides-the-console-window' -Ok (([string]$good.Actions[0].Arguments) -ceq $hidden) -Detail "arguments [$($good.Actions[0].Arguments)]"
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
        'argument-no-window-style' = @('Action\.Arguments', { param($t) $t.Actions[0].Arguments = $t.Actions[0].Arguments.Replace(' -WindowStyle Hidden', '') })
        'argument-other-script' = @('Action\.Arguments', { param($t) $t.Actions[0].Arguments = $t.Actions[0].Arguments.Replace('live-run.ps1', 'other.ps1') })
        'other-working-folder' = @('Action\.WorkingDirectory', { param($t) $t.Actions[0].WorkingDirectory = 'C:\other' })
        'other-program'        = @('Action\.Execute', { param($t) $t.Actions[0].Execute = 'cmd.exe' })
        'restart-count'        = @('Settings\.RestartCount', { param($t) $t.Settings.RestartCount = 1 })
        'parallel-instances'   = @('Settings\.MultipleInstances', { param($t) $t.Settings.MultipleInstances = 'Parallel' })
        'description-at-sign'  = @('Description', { param($t) $t.Description = $t.Description + ' (x@y)' })
        'description-user'     = @('Description', { param($t) $t.Description = $t.Description + ' ' + $env:USERNAME })
        'trigger-disabled'     = @('Trigger\.Enabled', { param($t) $t.Triggers[0].Enabled = $false })
        'trigger-random-delay' = @('Trigger\.RandomDelay', { param($t) $t.Triggers[0].RandomDelay = 'PT30M' })
        'trigger-end'          = @('Trigger\.EndBoundary', { param($t) $t.Triggers[0].EndBoundary = '2027-01-01T00:00:00' })
        'trigger-repetition'   = @('Trigger\.Repetition', { param($t) $t.Triggers[0].Repetition = (New-ScheduledTaskTrigger -Once -At ([datetime]'01:00') -RepetitionInterval (New-TimeSpan -Hours 1) -RepetitionDuration (New-TimeSpan -Hours 4)).Repetition })
        'settings-disabled'    = @('Settings\.Enabled', { param($t) $t.Settings.Enabled = $false })
        'run-only-if-idle'     = @('Settings\.RunOnlyIfIdle', { param($t) $t.Settings.RunOnlyIfIdle = $true })
    }
    foreach ($key in $mutations.Keys) {
        $task = New-DriftProbeTaskDefinition -Window $window -RepoRoot 'C:\r'
        & $mutations[$key][1] $task
        $found = @(Get-DriftProbeTaskProblems -Task $task -Window $window -RepoRoot 'C:\r')
        Add-DriftProbeCase -Name "r4-t5-$key-is-a-problem" -Ok (@($found | Where-Object { $_ -match ('^' + $mutations[$key][0]) }).Count -gt 0) -Detail ("problems: [" + ($found -join ' | ') + "]")
    }

    # R4-T6: -Register. Its negatives: a definition with a problem, a main checkout with no live-run.ps1 and a scheduler that throws.
    $fake = New-DriftProbeFakeScheduler
    $run = Invoke-DriftProbeTestRun -Mode Register -Path '' -Scheduler $fake -RepoRoot $fakeRepo
    $recorded = $fake.State.Registered.ToArray()
    $recordedClean = $recorded.Count -eq 1 -and @(Get-DriftProbeTaskProblems -Task $recorded[0] -Window $window -RepoRoot $fakeRepo).Count -eq 0
    Add-DriftProbeCase -Name 'r4-t6-register-calls-the-scheduler-once' -Ok ($run.Code -eq 0 -and (Get-DriftProbeCallCount $fake 'Register') -eq 1 -and $fake.State.Calls -ccontains "Register $name" -and ($fake.State.Paths -join ',') -ceq '\' -and $recordedClean -and $run.Lines[-1] -ceq "REGISTERED $name") -Detail "exit $($run.Code), calls [$($fake.State.Calls -join ',')], paths [$($fake.State.Paths -join ',')], lines [$($run.Lines -join ' | ')]"
    $fake = New-DriftProbeFakeScheduler
    $builder = { param($w, $r) $t = New-DriftProbeTaskDefinition -Window $w -RepoRoot $r; $t.Settings.WakeToRun = $true; return $t }
    $run = Invoke-DriftProbeTestRun -Mode Register -Path '' -Scheduler $fake -DefinitionBuilder $builder -RepoRoot $fakeRepo
    Add-DriftProbeCase -Name 'r4-t6-register-refuses-a-bad-definition' -Ok ($run.Code -eq 2 -and $run.Lines[0] -like 'REFUSED bad-definition: *WakeToRun*' -and (Get-DriftProbeCallCount $fake 'Register') -eq 0) -Detail "exit $($run.Code), calls [$($fake.State.Calls -join ',')], lines [$($run.Lines -join ' | ')]"
    $fake = New-DriftProbeFakeScheduler
    $run = Invoke-DriftProbeTestRun -Mode Register -Path '' -Scheduler $fake -RepoRoot $noLiveRunRepo
    Add-DriftProbeCase -Name 'r4-t6-register-without-live-run-is-refused' -Ok ($run.Code -eq 2 -and $run.Lines[-1].StartsWith('REFUSED no-live-run: ') -and $run.Lines[-1].EndsWith($noLiveRunRepo.TrimEnd('\', '/') + '\tools\live-run.ps1') -and $fake.State.Calls.Count -eq 0) -Detail "exit $($run.Code), calls [$($fake.State.Calls -join ',')], lines [$($run.Lines -join ' | ')]"
    $run = Invoke-DriftProbeTestRun -Mode Print -Path $windowConfig -Scheduler (New-DriftProbeFakeScheduler)
    Add-DriftProbeCase -Name 'r4-t6-print-without-live-run-still-prints' -Ok ($run.Code -eq 0 -and $run.Lines[-1] -ceq 'NOT-REGISTERED (use -Register)') -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    $fake = New-DriftProbeFakeScheduler -RegisterThrows $true
    $run = Invoke-DriftProbeTestRun -Mode Register -Path '' -Scheduler $fake -RepoRoot $fakeRepo
    Add-DriftProbeCase -Name 'r4-t6-register-failure-is-an-error' -Ok ($run.Code -eq 1 -and $run.Lines[-1] -like 'ERROR register: *' -and @($run.Lines | Where-Object { $_ -like 'REGISTERED *' }).Count -eq 0) -Detail "exit $($run.Code), lines [$($run.Lines -join ' | ')]"
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($script:DriftProbeSelf, [ref]$null, [ref]$null)
    $seamProblems = @(Get-DriftProbeSeamProblems -Ast $ast)
    Add-DriftProbeCase -Name 'r4-t6-real-seam-names-the-task-and-forces' -Ok ($seamProblems.Count -eq 0) -Detail ("problems: " + ($seamProblems -join ' | '))
    # The rule on short sources: the right calls have no problem; each source below has the number of problems that it names.
    $seamSources = [ordered]@{
        'Register-ScheduledTask -TaskName $Name -TaskPath $Path -InputObject $Definition -Force' = 0
        'Register-ScheduledTask -TaskName:$Name -TaskPath:$Path -InputObject:$Definition -Force:$true' = 0
        'Unregister-ScheduledTask -TaskName $Name -TaskPath $Path -Confirm:$false' = 0
        'unregister-scheduledtask -taskname $Name -taskpath $Path -confirm:$false -erroraction Stop' = 0
        'Register-ScheduledTask -InputObject $Definition -Force' = 2
        'Register-ScheduledTask -TaskName $Name -TaskPath $Path -InputObject $Definition' = 1
        'Register-ScheduledTask -TaskName $Name -TaskPath $Path -InputObject $Definition -Force:$false' = 1
        'Register-ScheduledTask -TaskName $Name -TaskPath $Path -InputObject $other -Force' = 1
        'Register-ScheduledTask -TaskName $Name -TaskPath $Path -Xml $x -User u -Password p -Force' = 4
        'ScheduledTasks\Register-ScheduledTask -TaskName $Name -TaskPath $Path -InputObject $Definition -Force' = 1
        'Unregister-ScheduledTask -TaskName $Name -TaskPath $Path' = 1
        'Unregister-ScheduledTask -TaskName $Name -TaskPath $Path -Confirm' = 1
        'Unregister-ScheduledTask -TaskName $Name -TaskPath $Path -Confirm:$true' = 1
        'Unregister-ScheduledTask -TaskName $Name -Confirm:$false' = 1
        'Unregister-ScheduledTask -TaskName $Name -TaskPath "\Other\" -Confirm:$false' = 1
        'Unregister-ScheduledTask -TaskName ($Name + "*") -TaskPath $Path -Confirm:$false' = 1
        'Unregister-ScheduledTask -TaskName "*" -TaskPath $Path -Confirm:$false' = 1
        'Unregister-ScheduledTask -TaskName MediaStation-DriftProbe -TaskPath $Path -Confirm:$false' = 1
    }
    $wrongSeam = @($seamSources.Keys | Where-Object { @(Get-DriftProbeSeamProblems -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null))).Count -ne $seamSources[$_] })
    Add-DriftProbeCase -Name 'r4-t6-seam-rule-judges-short-sources' -Ok ($wrongSeam.Count -eq 0) -Detail ("misjudged: " + ($wrongSeam -join ' | '))
    Add-DriftProbeCase -Name 'r4-t6-mode-follows-the-switch' -Ok ((Resolve-DriftProbeMode -IsRegister $true -IsUnregister $false) -ceq 'Register' -and (Resolve-DriftProbeMode -IsRegister $false -IsUnregister $true) -ceq 'Unregister' -and (Resolve-DriftProbeMode -IsRegister $false -IsUnregister $false) -ceq 'Print') -Detail 'the mode of a run does not follow its switch (no switch must be Print)'
    # The switches of the script reach the scheduler as they say (Invoke-DriftProbeMain, the body of the script): -Unregister removes, -Register registers, no switch makes no scheduler.
    $factoryState = [pscustomobject]@{ Count = 0; Fake = $null }
    $factory = { $factoryState.Count++; $factoryState.Fake = New-DriftProbeFakeScheduler -Existing $true; return $factoryState.Fake }
    $mainUnregister = Invoke-DriftProbeMain -IsRegister $false -IsUnregister $true -Path '' -SchedulerFactory $factory -RepoRoot $fakeRepo
    $unregisterCalls = @($factoryState.Fake.State.Calls) -join ','
    $mainRegister = Invoke-DriftProbeMain -IsRegister $true -IsUnregister $false -Path '' -SchedulerFactory $factory -RepoRoot $fakeRepo
    $registerCalls = @($factoryState.Fake.State.Calls) -join ','
    $countBeforePrint = $factoryState.Count
    $mainPrint = Invoke-DriftProbeMain -IsRegister $false -IsUnregister $false -Path $windowConfig -SchedulerFactory $factory -RepoRoot $fakeRepo
    Add-DriftProbeCase -Name 'r4-t6-main-wires-the-switches' -Ok ($mainUnregister.Code -eq 0 -and $unregisterCalls -ceq "Get $name,Unregister $name" -and $mainRegister.Code -eq 0 -and $registerCalls -ceq "Register $name" -and $countBeforePrint -eq 2 -and $mainPrint.Code -eq 0 -and $factoryState.Count -eq 2 -and $mainPrint.Lines[-1] -ceq 'NOT-REGISTERED (use -Register)') -Detail "unregister [$unregisterCalls] exit $($mainUnregister.Code), register [$registerCalls] exit $($mainRegister.Code), factory calls $($factoryState.Count), print exit $($mainPrint.Code)"
    # The real scheduler blocks on functions of the same names as the ScheduledTasks cmdlets (shims): only when the seam rule above is clean, so the seam calls the bare names that the shims take.
    if ($seamProblems.Count -eq 0) { Invoke-DriftProbeShimSeamCases -Window $window -RepoRoot $fakeRepo }
    else { Add-DriftProbeCase -Name 'r4-t6-real-seam-runs-on-shims' -Ok $false -Detail 'not run: the seam rule has problems (a shim may not take the call)' }

    # R4-T7: -Unregister. Its negative: no other name and no other folder reach the scheduler, and no task means no removal.
    $fake = New-DriftProbeFakeScheduler -Existing $true
    $run = Invoke-DriftProbeTestRun -Mode Unregister -Path $noWindowConfig -Scheduler $fake
    Add-DriftProbeCase -Name 'r4-t7-unregister-removes-the-task' -Ok ($run.Code -eq 0 -and ($fake.State.Calls -join ',') -ceq "Get $name,Unregister $name" -and ($fake.State.Paths -join ',') -ceq '\,\' -and $run.Lines[-1] -ceq "UNREGISTERED $name") -Detail "exit $($run.Code), calls [$($fake.State.Calls -join ',')], paths [$($fake.State.Paths -join ',')], lines [$($run.Lines -join ' | ')]"
    $names = @($fake.State.Calls | ForEach-Object { ($_ -split ' ', 2)[1] })
    Add-DriftProbeCase -Name 'r4-t7-unregister-name-is-exact' -Ok ($names.Count -gt 0 -and @($names | Where-Object { $_ -cne $name -or $_ -match '[*?]' }).Count -eq 0) -Detail "names [$($names -join ',')]"
    $fake = New-DriftProbeFakeScheduler -Existing $false
    $run = Invoke-DriftProbeTestRun -Mode Unregister -Path $noWindowConfig -Scheduler $fake
    Add-DriftProbeCase -Name 'r4-t7-unregister-without-a-task-does-nothing' -Ok ($run.Code -eq 0 -and (Get-DriftProbeCallCount $fake 'Unregister') -eq 0 -and $run.Lines[-1] -ceq "NOT-REGISTERED $name") -Detail "exit $($run.Code), calls [$($fake.State.Calls -join ',')], lines [$($run.Lines -join ' | ')]"
    $registration = @(Get-DriftProbeRegistrationCommands -Ast $ast)
    Add-DriftProbeCase -Name 'r4-t7-only-the-real-seam-registers' -Ok ($registration.Count -gt 0 -and @($registration | Where-Object { $_ -notlike 'New-DriftProbeRealScheduler:*' }).Count -eq 0) -Detail ("commands: " + ($registration -join ' | '))
    $loose = [System.Management.Automation.Language.Parser]::ParseInput('function Other { Register-ScheduledTask -TaskName x -Force }; schtasks /Create; ScheduledTasks\Unregister-ScheduledTask -TaskName x; C:\Windows\System32\schtasks.exe /Delete; Stop-ScheduledTask -TaskName x', [ref]$null, [ref]$null)
    Add-DriftProbeCase -Name 'r4-t7-registration-rule-finds-a-call-outside-the-seam' -Ok (@(Get-DriftProbeRegistrationCommands -Ast $loose | Where-Object { $_ -notlike 'New-DriftProbeRealScheduler:*' }).Count -eq 5) -Detail ("commands: " + (@(Get-DriftProbeRegistrationCommands -Ast $loose) -join ' | '))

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
    # No hook and no template of the user's git config runs in this repository: an empty template folder and an empty hooks folder.
    $noHooks = Join-Path $Temp 'no-hooks'
    [void](New-Item -ItemType Directory -Path $noHooks -Force)
    $made = (Invoke-DriftProbeGit -Arguments @('-c', "init.templateDir=$noHooks", 'init', '-q', $repo)).ExitCode -eq 0
    if ($made) { $made = (Invoke-DriftProbeGit -Arguments @('-C', $repo, '-c', "core.hooksPath=$noHooks", '-c', 'user.name=drift-probe-test', '-c', 'user.email=drift-probe-test@example.invalid', '-c', 'commit.gpgsign=false', 'commit', '--allow-empty', '-q', '-m', 'init')).ExitCode -eq 0 }
    if ($made) { $made = (Invoke-DriftProbeGit -Arguments @('-C', $repo, '-c', "core.hooksPath=$noHooks", 'worktree', 'add', '-q', $worktree, '-b', 'drift-probe-test-branch')).ExitCode -eq 0 }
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
    $helpArguments = Get-DriftProbeActionArguments -RepoRoot '<main checkout>'
    Add-DriftProbeCase -Name 'r4-t5-help-names-the-action' -Ok ($selfText.Contains('powershell.exe ' + $helpArguments) -and $helpArguments.Contains(' -WindowStyle Hidden ')) -Detail "the help does not give the action with -WindowStyle Hidden, arguments [$helpArguments]"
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
    catch {
        $crash = (Get-DriftProbeShortMessage $_) + ' (line ' + $_.InvocationInfo.ScriptLineNumber + ')'
        # The crash can come from Write-CaseResult itself (for example a case name that is used twice): then the FAIL is printed here, not through it.
        try { Add-DriftProbeCase -Name 'selftest-did-not-crash' -Ok $false -Detail $crash }
        catch { $script:caseFailed++; Write-Host ('CASE FAIL selftest-did-not-crash: ' + $crash) }
    }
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
$result = Invoke-DriftProbeMain -IsRegister ([bool]$Register) -IsUnregister ([bool]$Unregister) -Path $ConfigPath -SchedulerFactory { New-DriftProbeRealScheduler }
foreach ($line in $result.Lines) { Write-Host $line }
exit $result.Code
