<#
.SYNOPSIS
    Ticket 11.10 check (AD-13): the release package MediaStation-<version>-win-x64.zip and its `.sha256` are what the Updater and the
    release workflow expect, and `MediaStation.exe --version` of the package reports <version>.

.DESCRIPTION
    Windows PowerShell 5.1 or PowerShell 7, no elevation. It is the check that `.github/workflows/release.yml` runs before it
    publishes, and the check that a person runs on a PC. It starts one process: `MediaStation.exe --version` from the unpacked
    package. That call takes no instance mutex and no foreground, so the check needs no foreground preflight, and it does not
    matter whether the user's MediaStation runs. Steps:
      1. The zip: `-Zip <path>`, or, without it, a package that this script builds with `tools/package.ps1 -Version <version>
         -OutDir <tmp>\pkg` (that step needs `dotnet`).
      2. `<zip>.sha256` exists, has the format of `sha256sum` (one line `<64 lower-case hex>  <zip name>`, LF, ASCII, no BOM)
         and its hash equals `Get-FileHash` of the zip.
      3. The entries of the zip use '/' (no '\'), hold MediaStation.exe, page/runtime.js, page/website.js,
         page/drivers/netflix/manifest.json and shell/index.html, and hold no debug symbol, source map or source file (AD-33).
      4. After unpacking to `<tmp>\unpacked`: `ProductVersion` of MediaStation.exe is <version>, and `FileVersion` (a number
         of four parts) has the major, minor and build of <version>.
      5. `MediaStation.exe --version` with stdout redirected: exit code 0 within 30 s (a process that is still running after
         that is killed), stdout is <version> after Trim().
      6. The user's own log (`-LogsDir`) has no `start` entry of the pid of that process since the check began: `--version` writes no log.
    `<tmp>` is `$env:TEMP\ms-check-release-<ts>-<pid>`; it is removed at the end.

    The steps are declared in `$Steps` (1-6; the sub-step `1b zip name` belongs to step 1). The run prints one line `STEP <id> <result>`
    for each of them, with Write-StepResult of the module (AD-22), before the VERDICT line. A step with a problem is FAIL, one without is PASS.
    When the run ends before a step, the step at work is FAIL and each later step is FAIL too (no reason is known). A run that could not start (a bad
    -Version, no dotnet, no zip at -Zip) gives FAIL to every step (exit 2). The lines `PASS <step>`, `FAIL <step>`, `  PROBLEM: ...`,
    `STOPPED: ...` and VERDICT stay for a person. `tools/coverage-map.json` has one item for each step (`check-release-package#<step>`).

    -SelfTest prints one line `CASE PASS|FAIL <case>` for each case (Write-CaseResult of the module, ticket 3.5; the detail of a FAIL is in the lines under it), then
    `SELFTEST PASS: <n> cases`. The twenty-two cases of the steps 2 and 3 of the map are named in `tools/coverage-map.json` by these lines.

    -SelfTest needs no package and no app: the `.sha256` format (good, upper-case hex, a wrong name, two lines, a BOM, CRLF, empty, a
    wrong hash) and the list of zip entries (complete, no page/runtime.js, no page/website.js, a '\' in a name, a symbol file, a
    source map, a source file, a C# source file) run on synthetic data. The nineteen cases
    `steps: ...` run the whole live run (Invoke-ReleaseCheck) on fake facts (the -Io seam, no file, no process): they check the exit
    code and exactly one STEP line for each step and no other, and that the counter (Get-StepLineProblems) finds a missing, a double,
    an undeclared and a bad STEP line.

    Exit code: 0 = PASS, 1 = FAIL, 2 = could not run (no dotnet, or no zip at -Zip).

.PARAMETER Version
    The version of the package, `<major>.<minor>.<patch>[-<prerelease>]`. Required for the live run.

.PARAMETER Zip
    A package that already exists. Without it, the script builds one.

.PARAMETER LogsDir
    The log folder of the user's data root, for step 6.

.PARAMETER SelfTest
    Runs the self-test and exits.

.PARAMETER Manual
    A person runs this live check by hand (AD-21). Without -Manual a live run (no -SelfTest) outside tools/live-run.ps1 (no MS_FOREGROUND_LOCK_OWNER) stops before its
    first action: each step prints STEP <id> COULD-NOT-RUN not-under-runner and the check exits 2. An agent does not pass -Manual.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -Version 0.0.0-test.1
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest
#>
param(
    [string]$Version = '',
    [string]$Zip = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [switch]$SelfTest,
    [switch]$Manual
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

# The steps of the live run, in order (AD-22): the run prints one STEP line for each, and tools/coverage-map.json has an item for each.
$Steps = @('1', '2', '3', '4', '5', '6')
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }

$RequiredEntries = @('MediaStation.exe', 'page/runtime.js', 'page/website.js', 'page/drivers/netflix/manifest.json', 'shell/index.html')

# --- Scoring: pure functions, shared by the live run and -SelfTest ---

function Get-Sha256FileProblems {
    # The bytes of `<zip>.sha256` against the format of `sha256sum`. -ExpectedHash '' skips the comparison with the real hash.
    param([byte[]]$Bytes, [string]$ZipName, [string]$ExpectedHash = '')
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $Bytes -or $Bytes.Length -eq 0) { return @('.sha256: the file is empty') }
    if ($Bytes.Length -ge 3 -and $Bytes[0] -eq 0xEF -and $Bytes[1] -eq 0xBB -and $Bytes[2] -eq 0xBF) { $problems.Add('.sha256: the file starts with a BOM') }
    if (@($Bytes | Where-Object { $_ -gt 0x7F }).Count -gt 0) { $problems.Add('.sha256: the file has a byte outside ASCII') }
    if ($Bytes -contains 13) { $problems.Add('.sha256: the file has a CR (the line end must be LF)') }
    $text = [System.Text.Encoding]::ASCII.GetString($Bytes).TrimStart([char]0xFEFF)
    if (-not $text.EndsWith("`n")) { $problems.Add('.sha256: the last line has no LF') }
    # A blank line is a line: the file is exactly one line and its LF, so splitting at LF gives the line and one empty rest.
    $parts = @($text.Split("`n"))
    $lines = @(if ($text.EndsWith("`n")) { $parts[0..($parts.Count - 2)] } else { $parts })
    if ($lines.Count -ne 1) { $problems.Add(".sha256: $($lines.Count) lines, expected 1"); return $problems.ToArray() }
    $line = $lines[0].TrimEnd("`r")
    if ($line -cnotmatch '^[0-9a-f]{64}  \S.*$') { $problems.Add(".sha256: the line is not '<64 lower-case hex>  <zip name>' (two spaces)"); return $problems.ToArray() }
    $hash = $line.Substring(0, 64)
    $name = $line.Substring(66)
    if ($name -cne $ZipName) { $problems.Add(".sha256: the name is '$name', expected '$ZipName'") }
    if ($ExpectedHash.Length -gt 0 -and $hash -cne $ExpectedHash.ToLowerInvariant()) { $problems.Add(".sha256: the hash is $hash, Get-FileHash says $($ExpectedHash.ToLowerInvariant())") }
    return $problems.ToArray()
}

function Get-ZipEntryProblems {
    # The entry names of the zip: '/' only, and the files the package must hold (names are compared case-sensitively).
    param([string[]]$Names, [string[]]$Required)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($name in $Names) { if ($name.Contains('\')) { $problems.Add("zip: the entry '$name' has a backslash") } }
    foreach ($need in $Required) { if ($Names -cnotcontains $need) { $problems.Add("zip: no entry '$need'") } }
    return $problems.ToArray()
}

function Get-ZipForbiddenEntryProblems {
    # The entries that the package must not hold (AD-33): debug symbols, source maps and source files, by extension in any case.
    param([string[]]$Names)
    $forbidden = '\.(pdb|map|cs|csproj|props|targets|resx|sln|slnx|xaml|ts|tsx|mts|cts|jsx|mjs|cjs|scss|tsbuildinfo|ps1|psm1|psd1)\z'
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($name in $Names) { if ($name -match $forbidden) { $problems.Add("zip: the entry '$name' is a debug symbol, a source map or a source file") } }
    return $problems.ToArray()
}

function Test-Semver { param([string]$Text) return ($Text -cmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') }

# --- The facts of the live run (the seam) ---

function New-ReleaseCheckIo {
    # The calls of the live run that touch the machine: what the check does today, and nothing else (DW-202 shape: a hashtable of script blocks).
    # The self-test passes a hashtable of fake blocks to Invoke-ReleaseCheck instead, so a whole run needs no package, no file and no process.
    return @{
        HasDotnet     = { $null -ne (Get-Command dotnet -ErrorAction SilentlyContinue) }
        BuildPackage  = { param($Version, $OutDir) Invoke-ToolScript (Join-Path $PSScriptRoot 'package.ps1') @('-Version', $Version, '-OutDir', $OutDir) }
        FileExists    = { param($Path) Test-Path -LiteralPath $Path -PathType Leaf }
        ResolvePath   = { param($Path) (Resolve-Path -LiteralPath $Path).ProviderPath }
        ReadBytes     = { param($Path) [System.IO.File]::ReadAllBytes($Path) }
        GetHash       = { param($Path) (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash }
        GetEntries    = {
            param($Zip)
            Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
            $archive = [System.IO.Compression.ZipFile]::OpenRead($Zip)
            try { return @($archive.Entries | ForEach-Object { $_.FullName }) } finally { $archive.Dispose() }
        }
        Expand        = {
            param($Zip, $Dest)
            Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
            [System.IO.Compression.ZipFile]::ExtractToDirectory($Zip, $Dest)
        }
        GetVersionInfo = {
            param($Exe)
            $info = (Get-Item -LiteralPath $Exe).VersionInfo
            [pscustomobject]@{ ProductVersion = $info.ProductVersion; FileVersion = $info.FileVersion }
        }
        RunVersion    = {
            # `MediaStation.exe --version` with stdout and stderr redirected, at most 30 s; a process that runs longer is killed.
            param($Exe, $WorkDir)
            $startInfo = New-Object System.Diagnostics.ProcessStartInfo
            $startInfo.FileName = $Exe
            $startInfo.Arguments = '--version'
            $startInfo.WorkingDirectory = $WorkDir
            $startInfo.UseShellExecute = $false
            $startInfo.CreateNoWindow = $true
            $startInfo.RedirectStandardOutput = $true
            $startInfo.RedirectStandardError = $true
            $process = [System.Diagnostics.Process]::Start($startInfo)
            try {
                $processId = $process.Id
                $stdoutTask = $process.StandardOutput.ReadToEndAsync()
                $stderrTask = $process.StandardError.ReadToEndAsync()
                if (-not $process.WaitForExit(30000)) {
                    try { $process.Kill() } catch { }
                    return [pscustomobject]@{ Pid = $processId; TimedOut = $true; ExitCode = $null; Stdout = ''; Stderr = '' }
                }
                $process.WaitForExit()
                return [pscustomobject]@{ Pid = $processId; TimedOut = $false; ExitCode = $process.ExitCode; Stdout = $stdoutTask.Result; Stderr = $stderrTask.Result }
            }
            finally { Invoke-RunCleanup -Actions @({ try { if (-not $process.HasExited) { $process.Kill() } } catch { } }) }
        }
        GetLogProblems = { param($LogsDir, $Since, $Pids) Get-UserLogStartProblems -LogsDir $LogsDir -Since $Since -Pids $Pids }
    }
}

# --- Live run ---

function Invoke-ReleaseCheck {
    # The live run, steps 1-6. Returns 0 (PASS), 1 (FAIL) or 2 (could not run). Prints one STEP line for each element of $Steps, before the VERDICT line.
    param([string]$Version, [string]$Zip, [string]$LogsDir, [hashtable]$Io)

    $ledger = New-Object 'System.Collections.Generic.HashSet[string]'
    $failures = New-Object System.Collections.Generic.List[string]
    $stepRecord = New-StepRecord -Problems $failures

    function Add-Step {
        param([string]$Name, [string[]]$Problems)
        if ($Problems.Count -eq 0) { Write-Host "PASS $Name"; return }
        Write-Host "FAIL $Name" -ForegroundColor Red
        foreach ($problem in $Problems) { Write-Host "  PROBLEM: $problem"; $failures.Add("${Name}: $problem") }
    }
    function Write-MissingSteps {
        # A run that ends early still gives every declared step its line, by the rule of Write-UnfinishedSteps in the module: -InProgress (the step at work, '' for none)
        # FAIL, each other one FAIL too (no reason from the list fits a missing file or program, so there is none; ticket 6.22).
        param([string]$InProgress)
        Write-UnfinishedSteps -Steps $Steps -Ledger $ledger -InProgress $InProgress
    }
    function Write-CouldNotRun {
        param([string]$Reason)
        Write-MissingSteps -InProgress ''
        Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow
        return 2
    }

    if (-not (Test-Semver $Version)) { return (Write-CouldNotRun "-Version '$Version' is not <major>.<minor>.<patch>[-<prerelease>]") }

    $stamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
    $tmp = Join-Path ([System.IO.Path]::GetTempPath()) "ms-check-release-$stamp-$PID"
    $began = [DateTimeOffset]::UtcNow.AddSeconds(-5)
    $versionPid = 0
    $versionRan = $false

    try {
        # --- 1. The zip ---
        Start-StepPart -Id '1'
        if ([string]::IsNullOrWhiteSpace($Zip)) {
            if (-not (& $Io.HasDotnet)) { return (Write-CouldNotRun 'dotnet is not on the PATH, so the package cannot be built (pass -Zip to check one that exists)') }
            $pkgDir = Join-Path $tmp 'pkg'
            $pkg = & $Io.BuildPackage -Version $Version -OutDir $pkgDir
            $pkg.Output | ForEach-Object { Write-Host "  package: $_" }
            $Zip = Join-Path $pkgDir "MediaStation-$Version-win-x64.zip"
            $problems = @()
            if ($pkg.ExitCode -ne 0) { $problems += "package.ps1 exit $($pkg.ExitCode)" }
            elseif (-not (& $Io.FileExists $Zip)) { $problems += "no zip at $Zip" }
            Add-Step '1 package' $problems
            if ($problems.Count -gt 0) { throw 'no package, the later steps cannot run' }
        }
        else {
            if (-not (& $Io.FileExists $Zip)) { return (Write-CouldNotRun "no zip at -Zip $Zip") }
            $Zip = & $Io.ResolvePath $Zip
            Add-Step '1 package' @()
        }
        $zipName = Split-Path -Leaf $Zip
        $expectedName = "MediaStation-$Version-win-x64.zip"
        if ($zipName -cne $expectedName) { Add-Step '1b zip name' @("the zip is named '$zipName', expected '$expectedName'") }
        Write-StepResult -Id '1' -Result (Get-StepPartResult -Id '1') -Ledger $ledger

        # --- 2. The .sha256 ---
        Start-StepPart -Id '2'
        $shaPath = "$Zip.sha256"
        if (-not (& $Io.FileExists $shaPath)) { Add-Step '2 sha256' @("no file at $shaPath") }
        else {
            $realHash = & $Io.GetHash $Zip
            $shaBytes = [byte[]]@(& $Io.ReadBytes $shaPath)
            Add-Step '2 sha256' @(Get-Sha256FileProblems -Bytes $shaBytes -ZipName $zipName -ExpectedHash $realHash)
        }
        Write-StepResult -Id '2' -Result (Get-StepPartResult -Id '2') -Ledger $ledger

        # --- 3. The entries of the zip ---
        Start-StepPart -Id '3'
        $names = @(& $Io.GetEntries $Zip)
        Add-Step '3 entries' @(@(Get-ZipEntryProblems -Names $names -Required $RequiredEntries) + @(Get-ZipForbiddenEntryProblems -Names $names))
        Write-StepResult -Id '3' -Result (Get-StepPartResult -Id '3') -Ledger $ledger

        # --- 4. The versions of the exe ---
        Start-StepPart -Id '4'
        $unpacked = Join-Path $tmp 'unpacked'
        $null = & $Io.Expand $Zip $unpacked
        $exe = Join-Path $unpacked 'MediaStation.exe'
        $problems = @()
        if (-not (& $Io.FileExists $exe)) { $problems += 'no MediaStation.exe after unpacking' }
        else {
            $info = & $Io.GetVersionInfo $exe
            if ($info.ProductVersion -cne $Version) { $problems += "ProductVersion '$($info.ProductVersion)', expected '$Version'" }
            $core = ($Version -split '-', 2)[0]
            $fileVersion = $null
            if (-not [version]::TryParse([string]$info.FileVersion, [ref]$fileVersion)) { $problems += "FileVersion '$($info.FileVersion)' is not a version number" }
            else {
                $expected = [version]$core
                if ($fileVersion.Major -ne $expected.Major -or $fileVersion.Minor -ne $expected.Minor -or $fileVersion.Build -ne $expected.Build) {
                    $problems += "FileVersion '$($info.FileVersion)' does not start with $core"
                }
            }
        }
        Add-Step '4 versions of the exe' $problems
        Write-StepResult -Id '4' -Result (Get-StepPartResult -Id '4') -Ledger $ledger

        # --- 5. --version ---
        Start-StepPart -Id '5'
        $problems = @()
        if (-not (& $Io.FileExists $exe)) { $problems += 'no MediaStation.exe to run' }
        else {
            $run = & $Io.RunVersion $exe $unpacked
            $versionRan = $true
            $versionPid = [int]$run.Pid
            if ($run.TimedOut) { $problems += '--version did not end within 30 s (the process was killed)' }
            else {
                if ($run.ExitCode -ne 0) { $problems += "--version exit code $($run.ExitCode), expected 0 (stderr: $(([string]$run.Stderr).Trim()))" }
                if (([string]$run.Stdout).Trim() -cne $Version) { $problems += "--version printed '$(([string]$run.Stdout).Trim())', expected '$Version'" }
            }
        }
        Add-Step '5 --version' $problems
        Write-StepResult -Id '5' -Result (Get-StepPartResult -Id '5') -Ledger $ledger

        # --- 6. No log entry of that process ---
        Start-StepPart -Id '6'
        $problems = @()
        if ($versionRan) { $problems += @(& $Io.GetLogProblems -LogsDir $LogsDir -Since $began -Pids @($versionPid)) }
        Add-Step '6 no start entry in the log of the user' $problems
        Write-StepResult -Id '6' -Result (Get-StepPartResult -Id '6') -Ledger $ledger
    }
    catch {
        $failures.Add("stopped: $($_.Exception.Message)")
        Write-Host "STOPPED: $($_.Exception.Message)" -ForegroundColor Red
    }
    finally {
        Invoke-RunCleanup -Actions @(
            {
                if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
            }
        )
    }

    Write-MissingSteps -InProgress $stepRecord.Open
    Write-Host ''
    if ($failures.Count -gt 0) { Write-Host "VERDICT FAIL: $($failures.Count) problems" -ForegroundColor Red; return 1 }
    Write-Host 'VERDICT PASS' -ForegroundColor Green
    return 0
}

function Invoke-SelfTest {
    $failed = New-Object System.Collections.Generic.List[string]
    $script:caseNo = 0
    # Ticket 3.5 (AD-20, AD-22): every case prints one `CASE PASS|FAIL <case>` line through Write-CaseResult; one ledger for the run, so a case name cannot be printed twice.
    # The gate reads these lines into its inventory, and tools/coverage-map.json names the cases of the steps 2 and 3 by them.
    $caseLedger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        $script:caseNo++
        if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $caseLedger } else { Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $caseLedger; $failed.Add($Name) }
    }
    function Assert-One {
        param([string]$Name, [object[]]$Problems, [string]$Needle)
        Assert-Case $Name ($Problems.Count -ge 1 -and (@($Problems | Where-Object { $_ -like "*$Needle*" }).Count -ge 1)) "got $($Problems.Count): $($Problems -join ' | ')"
    }
    $ascii = [System.Text.Encoding]::ASCII
    $zipName = 'MediaStation-1.2.3-win-x64.zip'
    $hash = ('ab12' * 16)

    $good = $ascii.GetBytes("$hash  $zipName`n")
    Assert-Case 'sha256: a good file has no problems' (@(Get-Sha256FileProblems -Bytes $good -ZipName $zipName).Count -eq 0)
    Assert-Case 'sha256: a good file with the right hash has no problems' (@(Get-Sha256FileProblems -Bytes $good -ZipName $zipName -ExpectedHash $hash.ToUpperInvariant()).Count -eq 0)
    Assert-One 'sha256: upper-case hex' @(Get-Sha256FileProblems -Bytes ($ascii.GetBytes("$($hash.ToUpperInvariant())  $zipName`n")) -ZipName $zipName) 'lower-case hex'
    Assert-One 'sha256: a wrong name' @(Get-Sha256FileProblems -Bytes ($ascii.GetBytes("$hash  other.zip`n")) -ZipName $zipName) "expected '$zipName'"
    Assert-One 'sha256: one space between hash and name' @(Get-Sha256FileProblems -Bytes ($ascii.GetBytes("$hash $zipName`n")) -ZipName $zipName) 'two spaces'
    Assert-One 'sha256: a blank line after the line' @(Get-Sha256FileProblems -Bytes ($ascii.GetBytes("$hash  $zipName`n`n")) -ZipName $zipName) '2 lines'
    Assert-One 'sha256: two lines'@(Get-Sha256FileProblems -Bytes ($ascii.GetBytes("$hash  $zipName`n$hash  $zipName`n")) -ZipName $zipName) '2 lines'
    $bom = [byte[]](@(0xEF, 0xBB, 0xBF) + [byte[]]$good)
    Assert-One 'sha256: a BOM' @(Get-Sha256FileProblems -Bytes $bom -ZipName $zipName) 'BOM'
    Assert-One 'sha256: CRLF' @(Get-Sha256FileProblems -Bytes ($ascii.GetBytes("$hash  $zipName`r`n")) -ZipName $zipName) 'CR'
    Assert-One 'sha256: no final LF' @(Get-Sha256FileProblems -Bytes ($ascii.GetBytes("$hash  $zipName")) -ZipName $zipName) 'no LF'
    Assert-One 'sha256: an empty file' @(Get-Sha256FileProblems -Bytes ([byte[]]@()) -ZipName $zipName) 'empty'
    Assert-One 'sha256: a hash that is not the real one' @(Get-Sha256FileProblems -Bytes $good -ZipName $zipName -ExpectedHash ('cd34' * 16)) 'Get-FileHash says'

    $names = @('MediaStation.exe', 'MediaStation.dll', 'page/runtime.js', 'page/website.js', 'page/drivers/netflix/manifest.json', 'shell/index.html', 'shell/assets/app.js')
    Assert-Case 'entries: a complete list has no problems' (@(Get-ZipEntryProblems -Names $names -Required $RequiredEntries).Count -eq 0)
    Assert-One 'entries: no page/runtime.js' @(Get-ZipEntryProblems -Names @($names | Where-Object { $_ -ne 'page/runtime.js' }) -Required $RequiredEntries) "no entry 'page/runtime.js'"
    Assert-One 'entries: no page/website.js' @(Get-ZipEntryProblems -Names @($names | Where-Object { $_ -ne 'page/website.js' }) -Required $RequiredEntries) "no entry 'page/website.js'"
    Assert-One 'entries: a backslash in a name' @(Get-ZipEntryProblems -Names (@($names | Where-Object { $_ -ne 'shell/index.html' }) + @('shell\index.html')) -Required $RequiredEntries) 'backslash'
    Assert-One 'entries: a name of another case is no match' @(Get-ZipEntryProblems -Names @('mediastation.exe', 'page/runtime.js', 'page/website.js', 'page/drivers/netflix/manifest.json', 'shell/index.html') -Required $RequiredEntries) "no entry 'MediaStation.exe'"
    Assert-Case 'entries: a clean list has no forbidden entry' (@(Get-ZipForbiddenEntryProblems -Names $names).Count -eq 0)
    Assert-One 'entries: a symbol file is forbidden' @(Get-ZipForbiddenEntryProblems -Names ($names + @('MediaStation.pdb'))) "'MediaStation.pdb'"
    Assert-One 'entries: a source map in upper case is forbidden' @(Get-ZipForbiddenEntryProblems -Names ($names + @('shell/assets/app.js.MAP'))) "'shell/assets/app.js.MAP'"
    Assert-One 'entries: a source file is forbidden' @(Get-ZipForbiddenEntryProblems -Names ($names + @('page/drivers/netflix/driver.ts'))) "'page/drivers/netflix/driver.ts'"
    Assert-One 'entries: a C# source file is forbidden' @(Get-ZipForbiddenEntryProblems -Names ($names + @('MediaStation.Core/Config/Settings.cs'))) "'MediaStation.Core/Config/Settings.cs'"

    Assert-Case 'semver: 1.2.3 and 0.0.0-test.1 pass' ((Test-Semver '1.2.3') -and (Test-Semver '0.0.0-test.1'))
    Assert-Case 'semver: v1.2.3, 1.2 and a plus suffix fail' (-not (Test-Semver 'v1.2.3') -and -not (Test-Semver '1.2') -and -not (Test-Semver '1.2.3+abc'))

    # --- The whole live run on fake facts (ticket 3.2, AD-22): one STEP line for each declared step, and no other STEP line ---
    function New-FakeIo {
        # The facts of a good package; -Override replaces single members. Each block is a closure: it holds its own copy of the values below.
        param([hashtable]$Override = @{})
        $fakeHash = 'ab12' * 16
        $fakeAscii = [System.Text.Encoding]::ASCII
        $fake = @{
            HasDotnet      = { $true }
            BuildPackage   = { param($Version, $OutDir) [pscustomobject]@{ ExitCode = 0; Output = @('built') } }
            FileExists     = { param($Path) $true }
            ResolvePath    = { param($Path) $Path }
            ReadBytes      = { param($Path) $leaf = Split-Path -Leaf $Path; $fakeAscii.GetBytes("$fakeHash  $($leaf.Substring(0, $leaf.Length - 7))`n") }
            GetHash        = { param($Path) $fakeHash.ToUpperInvariant() }
            GetEntries     = { param($Zip) @('MediaStation.exe', 'page/runtime.js', 'page/website.js', 'page/drivers/netflix/manifest.json', 'shell/index.html') }
            Expand         = { param($Zip, $Dest) }
            GetVersionInfo = { param($Exe) [pscustomobject]@{ ProductVersion = '1.2.3'; FileVersion = '1.2.3.0' } }
            RunVersion     = { param($Exe, $WorkDir) [pscustomobject]@{ Pid = 4242; TimedOut = $false; ExitCode = 0; Stdout = "1.2.3`r`n"; Stderr = '' } }
            GetLogProblems = { param($LogsDir, $Since, $Pids) @() }
        }
        # The members must be the ones of the real seam, so a member renamed in one place fails the self-test and not the live run.
        $realKeys = @((New-ReleaseCheckIo).Keys | Sort-Object) -join ','
        if ((@($fake.Keys | Sort-Object) -join ',') -cne $realKeys) { throw "New-FakeIo members [$(@($fake.Keys | Sort-Object) -join ',')] differ from New-ReleaseCheckIo [$realKeys]" }
        foreach ($key in $Override.Keys) { if (-not $fake.ContainsKey($key)) { throw "New-FakeIo: -Override has the unknown member '$key'" } }
        foreach ($key in $Override.Keys) { $fake[$key] = $Override[$key] }
        # A block of -Override is closed by its caller (it holds the caller's variables); closing it again here would drop them.
        foreach ($key in @($fake.Keys)) { if (-not $Override.ContainsKey($key)) { $fake[$key] = $fake[$key].GetNewClosure() } }
        return $fake
    }
    function Invoke-FakeRun {
        # The lines that Invoke-ReleaseCheck wrote with Write-Host (stream 6, so nothing reaches the console) and its exit code.
        param([string]$RunVersion, [string]$RunZip = '', [hashtable]$Override = @{})
        $out = @(Invoke-ReleaseCheck -Version $RunVersion -Zip $RunZip -LogsDir 'C:\fake\logs' -Io (New-FakeIo $Override) 6>&1)
        $codes = @($out | Where-Object { $_ -is [int] })
        return [pscustomobject]@{
            Lines = [string[]]@($out | Where-Object { $_ -is [System.Management.Automation.InformationRecord] } | ForEach-Object { [string]$_.MessageData })
            Code  = $(if ($codes.Count -gt 0) { $codes[$codes.Count - 1] } else { -1 })
        }
    }
    function Assert-Steps {
        # The result of each step, the exit code, the VERDICT line (its start), and the counter finds nothing wrong. The STEP lines come before VERDICT.
        param([string]$Name, [object]$Run, [int]$Code, [string[]]$Results, [string]$Verdict, [string]$Stopped = '', [string[]]$Problem = @(), [bool]$Extra = $true, [string]$ExtraDetail = '')
        $want = @(for ($i = 0; $i -lt $Steps.Count; $i++) { 'STEP {0} {1}' -f $Steps[$i], $Results[$i] })
        $got = @($Run.Lines | Where-Object { $_.StartsWith('STEP ') })
        $verdictAt = [array]::FindIndex([string[]]$Run.Lines, [Predicate[string]]{ param($l) $l.StartsWith('VERDICT') })
        $lastStepAt = [array]::FindLastIndex([string[]]$Run.Lines, [Predicate[string]]{ param($l) $l.StartsWith('STEP ') })
        $counter = @(Get-StepLineProblems -Lines $Run.Lines -Steps $Steps)
        $stoppedOk = ($Stopped.Length -eq 0) -or (@($Run.Lines | Where-Object { $_.StartsWith($Stopped) }).Count -eq 1)
        # -Problem: one fragment for each line `  PROBLEM:`, in order; no fragment means that the lines are not looked at. -Extra is one more fact that the case needs.
        $problemLines = @($Run.Lines | Where-Object { $_.StartsWith('  PROBLEM:') })
        $problemOk = ($Problem.Count -eq 0) -or ($problemLines.Count -eq $Problem.Count -and @(0..($Problem.Count - 1) | Where-Object { -not $problemLines[$_].Contains($Problem[$_]) }).Count -eq 0)
        Assert-Case $Name ($Run.Code -eq $Code -and ($got -join ' | ') -ceq ($want -join ' | ') -and $verdictAt -ge 0 -and $lastStepAt -lt $verdictAt -and $Run.Lines[$verdictAt].StartsWith($Verdict) -and $counter.Count -eq 0 -and $stoppedOk -and $problemOk -and $Extra) "code $($Run.Code), steps [$($got -join ' | ')], counter [$($counter -join ' | ')], problems [$($problemLines -join ' | ')], $ExtraDetail, lines [$($Run.Lines -join ' / ')]"
    }
    $allPass = @('PASS', 'PASS', 'PASS', 'PASS', 'PASS', 'PASS')
    $noRun = @('FAIL', 'FAIL', 'FAIL', 'FAIL', 'FAIL', 'FAIL')

    $runPass = Invoke-FakeRun -RunVersion '1.2.3'
    Assert-Steps 'steps: all pass' $runPass 0 $allPass 'VERDICT PASS'
    $upper = $hash.ToUpperInvariant()
    Assert-Steps 'steps: step 2 fails' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ ReadBytes = { param($Path) [System.Text.Encoding]::ASCII.GetBytes("$($upper)  MediaStation-1.2.3-win-x64.zip`n") }.GetNewClosure() }) 1 @('PASS', 'FAIL', 'PASS', 'PASS', 'PASS', 'PASS') 'VERDICT FAIL'
    Assert-Steps 'steps: step 3 fails on a symbol file' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ GetEntries = { param($Zip) @('MediaStation.exe', 'MediaStation.pdb', 'page/runtime.js', 'page/website.js', 'page/drivers/netflix/manifest.json', 'shell/index.html') } }) 1 @('PASS', 'PASS', 'FAIL', 'PASS', 'PASS', 'PASS') 'VERDICT FAIL' -Problem @("'MediaStation.pdb' is a debug symbol")
    Assert-Steps 'steps: zip name' (Invoke-FakeRun -RunVersion '1.2.3' -RunZip 'C:\fake\other.zip') 1 @('FAIL', 'PASS', 'PASS', 'PASS', 'PASS', 'PASS') 'VERDICT FAIL'
    Assert-Steps 'steps: no package' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ BuildPackage = { param($Version, $OutDir) [pscustomobject]@{ ExitCode = 1; Output = @('boom') } } }) 1 @('FAIL', 'FAIL', 'FAIL', 'FAIL', 'FAIL', 'FAIL') 'VERDICT FAIL' 'STOPPED:'
    Assert-Steps 'steps: a step throws' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ GetEntries = { param($Zip) throw 'the zip cannot be read' } }) 1 @('PASS', 'PASS', 'FAIL', 'FAIL', 'FAIL', 'FAIL') 'VERDICT FAIL' 'STOPPED:'
    Assert-Steps 'steps: no dotnet' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ HasDotnet = { $false } }) 2 $noRun 'VERDICT could not run: '
    Assert-Steps 'steps: no zip at -Zip' (Invoke-FakeRun -RunVersion '1.2.3' -RunZip 'C:\fake\none.zip' -Override @{ FileExists = { param($Path) $false } }) 2 $noRun 'VERDICT could not run: '
    Assert-Steps 'steps: bad version' (Invoke-FakeRun -RunVersion 'v1.2') 2 $noRun 'VERDICT could not run: '
    # Ticket 5.7 (DW-455, D1 of plan 3.2): steps 4-6 fail on the facts that break them, and step 6 gets the pid and the start of the run.
    # -Problem names a fragment for each `  PROBLEM:` line, so a case fails when the wrong problem is reported or an extra one appears.
    $step4Fails = @('PASS', 'PASS', 'PASS', 'FAIL', 'PASS', 'PASS')
    Assert-Steps 'steps: step 4 fails on a wrong ProductVersion' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ GetVersionInfo = { param($Exe) [pscustomobject]@{ ProductVersion = '1.2.4'; FileVersion = '1.2.3.0' } } }) 1 $step4Fails 'VERDICT FAIL' -Problem @("ProductVersion '1.2.4', expected '1.2.3'")
    Assert-Steps 'steps: step 4 fails on a FileVersion that is not a number' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ GetVersionInfo = { param($Exe) [pscustomobject]@{ ProductVersion = '1.2.3'; FileVersion = 'abc' } } }) 1 $step4Fails 'VERDICT FAIL' -Problem @("FileVersion 'abc' is not a version number")
    Assert-Steps 'steps: step 4 fails on a FileVersion of another version' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ GetVersionInfo = { param($Exe) [pscustomobject]@{ ProductVersion = '1.2.3'; FileVersion = '1.3.3.0' } } }) 1 $step4Fails 'VERDICT FAIL' -Problem @("FileVersion '1.3.3.0' does not start with 1.2.3")

    # No exe after unpacking: steps 4 and 5 fail with one problem each, and step 6 has no pid, so the log is not read.
    $logCalls = New-Object System.Collections.Generic.List[object]
    $noExeRun = Invoke-FakeRun -RunVersion '1.2.3' -Override @{
        FileExists     = { param($Path) -not ([string]$Path).EndsWith('MediaStation.exe') }
        GetLogProblems = { param($LogsDir, $Since, $Pids) $logCalls.Add($Pids); @() }.GetNewClosure()
    }
    Assert-Steps 'steps: no exe after unpacking fails steps 4 and 5' $noExeRun 1 @('PASS', 'PASS', 'PASS', 'FAIL', 'FAIL', 'PASS') 'VERDICT FAIL' -Problem @('no MediaStation.exe after unpacking', 'no MediaStation.exe to run') -Extra ($logCalls.Count -eq 0) -ExtraDetail "GetLogProblems was called $($logCalls.Count) times"

    $step5Fails = @('PASS', 'PASS', 'PASS', 'PASS', 'FAIL', 'PASS')
    Assert-Steps 'steps: step 5 fails on a --version timeout' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ RunVersion = { param($Exe, $WorkDir) [pscustomobject]@{ Pid = 4242; TimedOut = $true; ExitCode = $null; Stdout = ''; Stderr = '' } } }) 1 $step5Fails 'VERDICT FAIL' -Problem @('--version did not end within 30 s')
    Assert-Steps 'steps: step 5 fails on a --version exit code' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ RunVersion = { param($Exe, $WorkDir) [pscustomobject]@{ Pid = 4242; TimedOut = $false; ExitCode = 3; Stdout = "1.2.3`r`n"; Stderr = 'boom' } } }) 1 $step5Fails 'VERDICT FAIL' -Problem @('--version exit code 3, expected 0')
    Assert-Steps 'steps: step 5 fails on a wrong --version output' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ RunVersion = { param($Exe, $WorkDir) [pscustomobject]@{ Pid = 4242; TimedOut = $false; ExitCode = 0; Stdout = "1.2.4`r`n"; Stderr = '' } } }) 1 $step5Fails 'VERDICT FAIL' -Problem @("--version printed '1.2.4', expected '1.2.3'")

    Assert-Steps 'steps: step 6 fails on a log problem' (Invoke-FakeRun -RunVersion '1.2.3' -Override @{ GetLogProblems = { param($LogsDir, $Since, $Pids) @('a start entry of pid 4242') } }) 1 @('PASS', 'PASS', 'PASS', 'PASS', 'PASS', 'FAIL') 'VERDICT FAIL' -Problem @('a start entry of pid 4242')

    # Step 6 reads the log once, for the pid that --version had, from five seconds before the run began.
    $logArgs = New-Object System.Collections.Generic.List[object]
    $beforeRun = [DateTimeOffset]::UtcNow
    $pidRun = Invoke-FakeRun -RunVersion '1.2.3' -Override @{
        RunVersion     = { param($Exe, $WorkDir) [pscustomobject]@{ Pid = 5151; TimedOut = $false; ExitCode = 0; Stdout = "1.2.3`r`n"; Stderr = '' } }
        GetLogProblems = { param($LogsDir, $Since, $Pids) $logArgs.Add([pscustomobject]@{ LogsDir = $LogsDir; Since = $Since; Pids = @($Pids) }); @() }.GetNewClosure()
    }
    $sinceOk = $false
    if ($logArgs.Count -eq 1) { $sinceOk = ($logArgs[0].Since -is [DateTimeOffset]) -and $logArgs[0].Since -ge $beforeRun.AddSeconds(-6) -and $logArgs[0].Since -le $beforeRun }
    Assert-Steps 'steps: step 6 reads the log for the pid of --version since the run began' $pidRun 0 $allPass 'VERDICT PASS' -Extra ($logArgs.Count -eq 1 -and $logArgs[0].Pids.Count -eq 1 -and $logArgs[0].Pids[0] -eq 5151 -and $logArgs[0].LogsDir -ceq 'C:\fake\logs' -and $sinceOk) -ExtraDetail "calls $($logArgs.Count), pids [$(if ($logArgs.Count -gt 0) { $logArgs[0].Pids -join ',' })], since $(if ($logArgs.Count -gt 0) { $logArgs[0].Since })"

    # The counter must see each way a run can go wrong: a missing line, a double line, a line of a step that is not declared, a bad line.
    $badRuns = @{
        'a missing line'   = @($runPass.Lines | Where-Object { $_ -ne 'STEP 4 PASS' })
        'a double line'    = @($runPass.Lines | ForEach-Object { $_; if ($_ -ceq 'STEP 2 PASS') { 'STEP 2 PASS' } })
        'an undeclared step' = @($runPass.Lines | ForEach-Object { $_; if ($_ -ceq 'STEP 6 PASS') { 'STEP 7 PASS' } })
        'a bad line'       = @($runPass.Lines | ForEach-Object { if ($_ -ceq 'STEP 5 PASS') { 'STEP 5 NOT-APPLICABLE dark' } else { $_ } })
    }
    $missed = @($badRuns.Keys | Where-Object { @(Get-StepLineProblems -Lines $badRuns[$_] -Steps $Steps).Count -eq 0 })
    Assert-Case 'steps: counter catches a bad output' ($missed.Count -eq 0 -and @(Get-StepLineProblems -Lines $runPass.Lines -Steps $Steps).Count -eq 0) "not found: $($missed -join ', ')"

    Write-Host ''
    if ($failed.Count -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1} cases" -f $failed.Count, $script:caseNo) -ForegroundColor Red; return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $script:caseNo) -ForegroundColor Green
    return 0
}

if ($SelfTest) { exit (Invoke-SelfTest) }

$result = @(Invoke-ReleaseCheck -Version $Version -Zip $Zip -LogsDir $LogsDir -Io (New-ReleaseCheckIo))
exit ([int]$result[$result.Count - 1])
