<#
.SYNOPSIS
    The repeatable silent trial of the Inno Setup assumptions of AD-32 (ticket 6.1): the exit code that Exec reads, and a check box of our own at uninstall.

.DESCRIPTION
    Gets the pinned compiler with get-inno.ps1, compiles the stub (trial-stub.cs) and the trial installer (trial-inno.iss), then runs five cycles of install
    and uninstall, one for each exit code of the stub: 0, 20, 21, 22 and 23. The cycle of code 23 ticks the check box, the others leave it empty.
    A sixth cycle stops the uninstall: the stub gives 21 and the script calls Abort, so the install and the entry stay and the exit code is not 0;
    a second uninstall with code 0 removes all.
    Each cycle has its own AppId MediaStationInnoTrial-<guid> and its own folder %TEMP%\mediastation-inno-trial-<guid>; the child processes get TEMP and
    TMP inside it. Setup and uninstaller run only with /VERYSILENT: no window, no administrator rights, no task, no shortcut. It never touches MediaStation.

    The script removes only what it made: its HKCU key, its folders and the processes that run from them, also after an error.
    One line per check: PASS <case> or FAIL <case>: <detail>. INFO lines show what changed on the machine during the run; only a leftover with the name or
    the folder of this trial fails it (other sessions change the machine at the same time).
    The last line is TRIAL PASS (<n> checks) with exit code 0, or TRIAL FAIL with exit code 1. Every child process has a time limit of 120 s;
    get-inno.ps1 has 300 s, more than its own limits for the download and the unpack.
    Windows PowerShell 5.1 and PowerShell 7, Windows 11 x64. Needs the network (get-inno.ps1). Not a step of the gate.

.EXAMPLE
    pwsh -NoProfile -File tools/installer/trial-inno.ps1
#>
param()

$ErrorActionPreference = 'Stop'

$Codes = 0, 20, 21, 22, 23
$TickedCode = 23
$LimitSeconds = 120
$GetInnoLimitSeconds = 300
$UninstallKeys = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'

$script:passed = 0
$script:failed = 0

function Write-Check {
    param([string]$Case, [bool]$Ok, [string]$Detail = '')
    if ($Ok) { $script:passed++; Write-Host "PASS $Case" }
    else { $script:failed++; Write-Host "FAIL ${Case}: $Detail" }
}

# The processes whose program is in a folder of the trial. The match is on the folder name (it holds a guid, and no WQL wildcard), so a short 8.3 TEMP
# path does not hide one. One WMI query: it reads each path once, and a process that ends meanwhile cannot make it fail.
function Get-TrialProcess {
    param([string]$Leaf)
    @(Get-CimInstance -ClassName Win32_Process -Filter "ExecutablePath LIKE '%$Leaf%'")
}

# Runs one child with TEMP and TMP in $TempDir and a time limit. With -Capture it gives back the output too.
function Invoke-Child {
    param([string]$Phase, [string]$Program, [string[]]$Arguments, [string]$TempDir, [switch]$Capture, [int]$Limit = $LimitSeconds)
    $start = New-Object System.Diagnostics.ProcessStartInfo
    $start.FileName = $Program
    $start.Arguments = ($Arguments | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }) -join ' '
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = [bool]$Capture
    $start.RedirectStandardError = [bool]$Capture
    $start.EnvironmentVariables['TEMP'] = $TempDir
    $start.EnvironmentVariables['TMP'] = $TempDir
    $process = [System.Diagnostics.Process]::Start($start)
    try {
        $output = $null
        $errors = $null
        if ($Capture) {
            $output = $process.StandardOutput.ReadToEndAsync()
            $errors = $process.StandardError.ReadToEndAsync()
        }
        if (-not $process.WaitForExit($Limit * 1000)) {
            # The tree: setup, the uninstaller and get-inno.ps1 do their work in child processes.
            & (Join-Path $env:SystemRoot 'System32\taskkill.exe') /T /F /PID $process.Id | Out-Null
            throw "$Phase did not end in $Limit s"
        }
        $text = ''
        $out = ''
        if ($Capture) {
            if (-not [System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]@($output, $errors), $LimitSeconds * 1000)) {
                throw "$Phase ended, but its output did not end in $LimitSeconds s"
            }
            $out = $output.Result.Trim()
            $text = ($output.Result + ' ' + $errors.Result).Trim() -replace '\s*[\r\n]+\s*', ' | '
        }
        return [pscustomobject]@{ Code = $process.ExitCode; Out = $out; Text = $text }
    }
    finally { $process.Dispose() }
}

# The last line of result.txt (written by trial-inno.iss) that starts with $Name, or '' when there is none.
function Get-ResultLine {
    param([string]$Folder, [string]$Name)
    $file = Join-Path $Folder 'result.txt'
    if (-not (Test-Path -LiteralPath $file)) { return '' }
    $line = @(Get-Content -LiteralPath $file | Where-Object { $_ -eq $Name -or $_.StartsWith("$Name ") -or $_.StartsWith("$Name=") }) | Select-Object -Last 1
    # "$line", not [string]$line: a cast of an empty pipeline result gives $null.
    return "$line"
}

# Registry entries, Start menu, desktop, %LOCALAPPDATA%\Programs and scheduled tasks. Read only.
function Get-MachineState {
    $state = New-Object 'System.Collections.Generic.HashSet[string]'
    $keys = $UninstallKeys, 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall', 'HKCU:\Software'
    foreach ($key in $keys) {
        foreach ($child in @(Get-ChildItem -LiteralPath $key -ErrorAction SilentlyContinue)) { [void]$state.Add("registry $($child.Name)") }
    }
    foreach ($entry in @(Get-ChildItem -LiteralPath ([Environment]::GetFolderPath('StartMenu')) -Recurse -Force -ErrorAction SilentlyContinue)) {
        [void]$state.Add("startmenu $($entry.FullName)")
    }
    foreach ($folder in [Environment]::GetFolderPath('DesktopDirectory'), (Join-Path $env:LOCALAPPDATA 'Programs')) {
        foreach ($entry in @(Get-ChildItem -LiteralPath $folder -Force -ErrorAction SilentlyContinue)) { [void]$state.Add("folder $($entry.FullName)") }
    }
    $tasks = Invoke-Child 'schtasks' (Join-Path $env:SystemRoot 'System32\schtasks.exe') @('/query', '/fo', 'csv', '/nh') ([System.IO.Path]::GetTempPath()) -Capture
    if ($tasks.Code -ne 0) { throw "schtasks ended with exit code $($tasks.Code): $($tasks.Text)" }
    foreach ($row in $tasks.Out -split '\r?\n') { [void]$state.Add("task $(($row -split '","')[0].Trim('"'))") }
    return , $state
}

# Each step runs also when the one before it fails; the check 'clean' reports what stays.
function Remove-TrialLeftover {
    param([string]$AppId, [string]$Folder)
    # Again until there is none: a process of the trial can start another one before it is stopped.
    for ($try = 0; $try -lt 20; $try++) {
        try { $running = @(Get-TrialProcess (Split-Path -Leaf $Folder)) }
        catch { Write-Host "INFO cannot list the processes of ${Folder}: $($_.Exception.Message)"; break }
        if ($running.Count -eq 0) { break }
        foreach ($process in $running) {
            Stop-Process -Id $process.ProcessId -Force -ErrorAction SilentlyContinue
            Wait-Process -Id $process.ProcessId -Timeout 10 -ErrorAction SilentlyContinue
        }
    }
    if ($AppId) {
        $key = "$UninstallKeys\${AppId}_is1"
        if (Test-Path -LiteralPath $key) { Remove-Item -LiteralPath $key -Recurse -Force -ErrorAction SilentlyContinue }
    }
    # A process that just ended can hold a file for a moment.
    for ($try = 0; $try -lt 40 -and (Test-Path -LiteralPath $Folder); $try++) {
        try { Remove-Item -LiteralPath $Folder -Recurse -Force } catch { Start-Sleep -Milliseconds 250 }
    }
}

function New-TrialFolder {
    $id = [guid]::NewGuid().ToString('N')
    $folder = Join-Path ([System.IO.Path]::GetTempPath()) "mediastation-inno-trial-$id"
    New-Item -ItemType Directory -Path (Join-Path $folder 'tmp') | Out-Null
    return [pscustomobject]@{ Id = $id; AppId = "MediaStationInnoTrial-$id"; Folder = $folder }
}

function Get-SilentArgument {
    param([string]$Folder, [int]$Code)
    '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/trialroot=$Folder", "/stubcode=$Code"
}

# Compiles the trial installer with the AppId of the trial and runs it with the stub code $Code.
function Install-Trial {
    param($Trial, [int]$Code, [string]$Iscc, [string]$Stub)
    $folder = $Trial.Folder
    $temp = Join-Path $folder 'tmp'
    $compile = Invoke-Child 'ISCC' $Iscc @('/Q', "/DTrialAppId=$($Trial.AppId)", "/DTrialStub=$Stub", "/O$folder\out", (Join-Path $PSScriptRoot 'trial-inno.iss')) $temp -Capture
    if ($compile.Code -ne 0) { throw "ISCC ended with exit code $($compile.Code): $($compile.Text)" }
    Invoke-Child 'install' (Join-Path $folder 'out\trial-setup.exe') (Get-SilentArgument $folder $Code) $temp
}

# Runs unins000.exe and waits for its end. It starts a copy of itself (_unins.tmp) that does the work, so this waits for every process of the trial
# to go too, and with -Removes for the app folder to go. Gives back the result of unins000.exe.
function Invoke-Uninstall {
    param($Trial, [string[]]$Arguments, [switch]$Removes)
    $folder = $Trial.Folder
    $app = Join-Path $folder 'app'
    $uninstaller = Join-Path $app 'unins000.exe'
    if (-not (Test-Path -LiteralPath $uninstaller)) { throw "there is no uninstaller: $uninstaller" }
    $result = Invoke-Child 'uninstall' $uninstaller $Arguments (Join-Path $folder 'tmp')
    $leaf = Split-Path -Leaf $folder
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    while (($Removes -and (Test-Path -LiteralPath $app)) -or @(Get-TrialProcess $leaf).Count -gt 0) {
        if ($clock.Elapsed.TotalSeconds -gt $LimitSeconds) { throw "the uninstall did not end in $LimitSeconds s" }
        Start-Sleep -Milliseconds 100
    }
    return $result
}

# AD-32: the mode fails with code 21 and the script calls Abort: the folder, the uninstaller and the entry stay and the uninstall gives a code other
# than 0. A second uninstall with code 0 removes all.
function Invoke-AbortCycle {
    param($Trial, [string]$Iscc, [string]$Stub)
    $folder = $Trial.Folder
    $key = "$UninstallKeys\$($Trial.AppId)_is1"
    $setup = Install-Trial $Trial 0 $Iscc $Stub
    if ($setup.Code -ne 0) { throw "the install ended with exit code $($setup.Code)" }

    $arguments = @(Get-SilentArgument $folder 21) + '/abortonfail=1'
    $first = Invoke-Uninstall $Trial $arguments
    Write-Host "INFO abort: unins000.exe ended with exit code $($first.Code)"
    $line = Get-ResultLine $folder 'uninstall'
    $aborted = Get-ResultLine $folder 'uninstall-abort'
    Write-Check 'abort-exit-code' ($first.Code -ne 0 -and $line -eq 'uninstall ok=1 code=21' -and $aborted -eq 'uninstall-abort') "expected a code other than 0 after the stub code 21 and Abort, got exit code $($first.Code), '$line', '$aborted'"

    $missing = @('app\stub.exe', 'app\unins000.exe', 'app\unins000.dat' | Where-Object { -not (Test-Path -LiteralPath (Join-Path $folder $_)) })
    if (-not (Test-Path -LiteralPath $key)) { $missing += $key }
    $done = Get-ResultLine $folder 'uninstall-done'
    Write-Check 'abort-keeps-install' ($missing.Count -eq 0 -and $done -eq '') "gone after Abort: '$($missing -join ', ')', done line: '$done'"

    $arguments = @(Get-SilentArgument $folder 0) + '/abortonfail=1'
    $second = Invoke-Uninstall $Trial $arguments -Removes
    $done = Get-ResultLine $folder 'uninstall-done'
    $line = Get-ResultLine $folder 'uninstall'
    $keyLeft = Test-Path -LiteralPath $key
    Write-Check 'abort-second-uninstall' ($second.Code -eq 0 -and $line -eq 'uninstall ok=1 code=0' -and $done -eq 'uninstall-done' -and -not $keyLeft) "expected exit code 0 and nothing left, got exit code $($second.Code), '$line', '$done', key present: $keyLeft"
}

# One install and one uninstall with the stub code $Code.
function Invoke-TrialCycle {
    param($Trial, [int]$Code, [string]$Iscc, [string]$Stub)
    $folder = $Trial.Folder
    $key = "$UninstallKeys\$($Trial.AppId)_is1"
    $tick = [int]($Code -eq $TickedCode)

    $setup = Install-Trial $Trial $Code $Iscc $Stub
    $line = Get-ResultLine $folder 'install'
    Write-Check "install-exit-$Code" ($setup.Code -eq 0 -and $line -eq "install ok=1 code=$Code") "install: expected code $Code, got '$line' (setup exit code $($setup.Code))"

    $value = ''
    if (Test-Path -LiteralPath $key) { $value = [string](Get-ItemProperty -LiteralPath $key).UninstallString }
    $atPostInstall = Get-ResultLine $folder 'key-at-postinstall'
    Write-Check "uninstall-string-silent-$Code" ($atPostInstall -eq 'key-at-postinstall=1' -and $value.EndsWith(' /SILENT')) "UninstallString '$value', $atPostInstall"

    $arguments = @(Get-SilentArgument $folder $Code)
    if ($tick) { $arguments += '/tick=1' }
    # AD-32: the codes 0 and 23 do not stop an uninstall that would stop on a failed mode.
    if ($Code -eq 0 -or $Code -eq 23) { $arguments += '/abortonfail=1' }
    $uninstall = Invoke-Uninstall $Trial $arguments -Removes
    if ($uninstall.Code -ne 0) { throw "unins000.exe ended with exit code $($uninstall.Code)" }

    $line = Get-ResultLine $folder 'uninstall'
    Write-Check "uninstall-exit-$Code" ($line -eq "uninstall ok=1 code=$Code") "uninstall: expected code $Code, got '$line'"

    # The stub writes its arguments: they must arrive through Exec as the script gave them, once per phase.
    $log = Join-Path $folder 'stub.log'
    $lines = @(if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Encoding UTF8 })
    $expected = "--exit=$Code --log=$log"
    Write-Check "arguments-$Code" ($lines.Count -eq 2 -and $lines[0] -eq $expected -and $lines[1] -eq $expected) "expected '$expected' twice, got '$($lines -join "', '")'"

    $case = if ($tick) { "form-ticked-$Code" } else { "form-empty-$Code" }
    $line = Get-ResultLine $folder 'uninstall-form'
    $expected = "uninstall-form default=0 read=$tick visible=0 silent=1"
    Write-Check $case ($line -eq $expected) "expected '$expected', got '$line'"

    $done = Get-ResultLine $folder 'uninstall-done'
    Write-Check "key-removed-$Code" ($done -eq 'uninstall-done' -and -not (Test-Path -LiteralPath $key)) "done line '$done', key present: $(Test-Path -LiteralPath $key)"
}

Write-Host "INFO host: PowerShell $($PSVersionTable.PSVersion), machine $env:COMPUTERNAME"
$trials = New-Object System.Collections.Generic.List[object]
$before = $null
try {
    $before = Get-MachineState
    $work = New-TrialFolder
    $work.AppId = ''
    $trials.Add($work)
    $temp = Join-Path $work.Folder 'tmp'

    $hostProgram = (Get-Process -Id $PID).Path
    $getInno = Invoke-Child 'get-inno' $hostProgram @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $PSScriptRoot 'get-inno.ps1'), '-Destination', (Join-Path $work.Folder 'inno')) $temp -Capture -Limit $GetInnoLimitSeconds
    # The known path, not the one from stdout: the console encoding can change a letter of the TEMP path.
    $iscc = Join-Path $work.Folder 'inno\ISCC.exe'
    Write-Check 'compiler' ($getInno.Code -eq 0 -and (Test-Path -LiteralPath $iscc -PathType Leaf)) "get-inno.ps1 exit code $($getInno.Code): $($getInno.Text)"

    if ($script:failed -eq 0) {
        $stub = Join-Path $work.Folder 'stub.exe'
        $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
        $compile = Invoke-Child 'csc' $csc @('/nologo', '/target:winexe', "/out:$stub", (Join-Path $PSScriptRoot 'trial-stub.cs')) $temp -Capture
        Write-Check 'stub' ($compile.Code -eq 0) "csc exit code $($compile.Code): $($compile.Text)"
    }

    if ($script:failed -eq 0) {
        foreach ($code in $Codes) {
            $trial = New-TrialFolder
            $trials.Add($trial)
            try { Invoke-TrialCycle $trial $code $iscc $stub }
            catch { Write-Check "cycle-$code" $false "$($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))" }
            finally { Remove-TrialLeftover $trial.AppId $trial.Folder }
        }

        $trial = New-TrialFolder
        $trials.Add($trial)
        try { Invoke-AbortCycle $trial $iscc $stub }
        catch { Write-Check 'cycle-abort' $false "$($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))" }
        finally { Remove-TrialLeftover $trial.AppId $trial.Folder }
    }
}
catch {
    Write-Check 'trial' $false "$($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))"
}
finally {
    foreach ($trial in $trials) {
        try { Remove-TrialLeftover $trial.AppId $trial.Folder }
        catch { Write-Check 'cleanup' $false "$($trial.Folder): $($_.Exception.Message)" }
    }
}

# An error of a check is a FAIL too, so the last line always gives the verdict.
try {
    $left = @()
    foreach ($trial in $trials) {
        if (Test-Path -LiteralPath $trial.Folder) { $left += $trial.Folder }
        if ($trial.AppId -and (Test-Path -LiteralPath "$UninstallKeys\$($trial.AppId)_is1")) { $left += "$UninstallKeys\$($trial.AppId)_is1" }
        $left += @(Get-TrialProcess (Split-Path -Leaf $trial.Folder) | ForEach-Object { "process $($_.ProcessId) $($_.ExecutablePath)" })
    }
    Write-Check 'clean' ($left.Count -eq 0) "left: $($left -join ', ')"
}
catch { Write-Check 'clean' $false "cannot look for leftovers: $($_.Exception.Message)" }

if ($null -ne $before) {
    try {
        $after = Get-MachineState
        $added = @($after | Where-Object { -not $before.Contains($_) } | Sort-Object)
        $removed = @($before | Where-Object { -not $after.Contains($_) } | Sort-Object)
        Write-Host "INFO machine: $($before.Count) entries before, $($added.Count) added, $($removed.Count) removed"
        foreach ($entry in $added) { Write-Host "INFO machine added: $entry" }
        foreach ($entry in $removed) { Write-Host "INFO machine removed: $entry" }
        $ours = @($added | Where-Object { $entry = $_; @($trials | Where-Object { $entry.Contains($_.Id) }).Count -gt 0 })
        Write-Check 'machine' ($ours.Count -eq 0) "left: $($ours -join ', ')"
    }
    catch { Write-Check 'machine' $false "cannot read the state of the machine: $($_.Exception.Message)" }
}

if ($script:failed -eq 0) {
    Write-Host "TRIAL PASS ($($script:passed) checks)"
    exit 0
}
Write-Host 'TRIAL FAIL'
exit 1
