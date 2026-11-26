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
      3. The entries of the zip use '/' (no '\'), and hold MediaStation.exe, page/runtime.js, page/drivers/netflix/manifest.json
         and shell/index.html.
      4. After unpacking to `<tmp>\unpacked`: `ProductVersion` of MediaStation.exe is <version>, and `FileVersion` (a number
         of four parts) has the major, minor and build of <version>.
      5. `MediaStation.exe --version` with stdout redirected: exit code 0 within 30 s (a process that is still running after
         that is killed), stdout is <version> after Trim().
      6. The user's own log (`-LogsDir`) has no `start` entry of the pid of that process since the check began: `--version` writes no log.
    `<tmp>` is `$env:TEMP\ms-check-release-<ts>-<pid>`; it is removed at the end.

    -SelfTest needs no package and no app: the `.sha256` format (good, upper-case hex, a wrong name, two lines, a BOM, CRLF, empty, a
    wrong hash) and the list of zip entries (complete, no page/runtime.js, a '\' in a name) run on synthetic data.

    Exit code: 0 = PASS, 1 = FAIL, 2 = could not run (no dotnet, or no zip at -Zip).

.PARAMETER Version
    The version of the package, `<major>.<minor>.<patch>[-<prerelease>]`. Required for the live run.

.PARAMETER Zip
    A package that already exists. Without it, the script builds one.

.PARAMETER LogsDir
    The log folder of the user's data root, for step 6.

.PARAMETER SelfTest
    Runs the self-test and exits.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -Version 0.0.0-test.1
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-release-package.ps1 -SelfTest
#>
param(
    [string]$Version = '',
    [string]$Zip = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

$RequiredEntries = @('MediaStation.exe', 'page/runtime.js', 'page/drivers/netflix/manifest.json', 'shell/index.html')

function Stop-CouldNotRun { param([string]$Reason) Write-Host "VERDICT could not run: $Reason" -ForegroundColor Yellow; exit 2 }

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

function Test-Semver { param([string]$Text) return ($Text -cmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') }

function Invoke-SelfTest {
    $failed = New-Object System.Collections.Generic.List[string]
    $script:caseNo = 0
    function Assert-Case {
        param([string]$Name, [bool]$Ok, [string]$Detail = '')
        $script:caseNo++
        if ($Ok) { Write-Host ("PASS {0}" -f $Name) } else { Write-Host ("FAIL {0} {1}" -f $Name, $Detail) -ForegroundColor Red; $failed.Add($Name) }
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

    $names = @('MediaStation.exe', 'MediaStation.dll', 'page/runtime.js', 'page/drivers/netflix/manifest.json', 'shell/index.html', 'shell/assets/app.js')
    Assert-Case 'entries: a complete list has no problems' (@(Get-ZipEntryProblems -Names $names -Required $RequiredEntries).Count -eq 0)
    Assert-One 'entries: no page/runtime.js' @(Get-ZipEntryProblems -Names @($names | Where-Object { $_ -ne 'page/runtime.js' }) -Required $RequiredEntries) "no entry 'page/runtime.js'"
    Assert-One 'entries: a backslash in a name' @(Get-ZipEntryProblems -Names (@($names | Where-Object { $_ -ne 'shell/index.html' }) + @('shell\index.html')) -Required $RequiredEntries) 'backslash'
    Assert-One 'entries: a name of another case is no match' @(Get-ZipEntryProblems -Names @('mediastation.exe', 'page/runtime.js', 'page/drivers/netflix/manifest.json', 'shell/index.html') -Required $RequiredEntries) "no entry 'MediaStation.exe'"

    Assert-Case 'semver: 1.2.3 and 0.0.0-test.1 pass' ((Test-Semver '1.2.3') -and (Test-Semver '0.0.0-test.1'))
    Assert-Case 'semver: v1.2.3, 1.2 and a plus suffix fail' (-not (Test-Semver 'v1.2.3') -and -not (Test-Semver '1.2') -and -not (Test-Semver '1.2.3+abc'))

    Write-Host ''
    if ($failed.Count -gt 0) { Write-Host ("SELFTEST FAIL: {0} of {1} cases" -f $failed.Count, $script:caseNo) -ForegroundColor Red; return 1 }
    Write-Host ("SELFTEST PASS: {0} cases" -f $script:caseNo) -ForegroundColor Green
    return 0
}

if ($SelfTest) { exit (Invoke-SelfTest) }

# --- Live run ---

if (-not (Test-Semver $Version)) { Stop-CouldNotRun "-Version '$Version' is not <major>.<minor>.<patch>[-<prerelease>]" }

$failures = New-Object System.Collections.Generic.List[string]
function Add-Step {
    param([string]$Name, [string[]]$Problems)
    if ($Problems.Count -eq 0) { Write-Host "PASS $Name"; return }
    Write-Host "FAIL $Name" -ForegroundColor Red
    foreach ($problem in $Problems) { Write-Host "  PROBLEM: $problem"; $failures.Add("${Name}: $problem") }
}

$stamp = [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$tmp = Join-Path ([System.IO.Path]::GetTempPath()) "ms-check-release-$stamp-$PID"
$began = [DateTimeOffset]::UtcNow.AddSeconds(-5)
$versionProcess = $null

try {
    # --- 1. The zip ---
    if ([string]::IsNullOrWhiteSpace($Zip)) {
        if ($null -eq (Get-Command dotnet -ErrorAction SilentlyContinue)) { Stop-CouldNotRun 'dotnet is not on the PATH, so the package cannot be built (pass -Zip to check one that exists)' }
        $pkgDir = Join-Path $tmp 'pkg'
        $pkg = Invoke-ToolScript (Join-Path $PSScriptRoot 'package.ps1') @('-Version', $Version, '-OutDir', $pkgDir)
        $pkg.Output | ForEach-Object { Write-Host "  package: $_" }
        $Zip = Join-Path $pkgDir "MediaStation-$Version-win-x64.zip"
        $problems = @()
        if ($pkg.ExitCode -ne 0) { $problems += "package.ps1 exit $($pkg.ExitCode)" }
        elseif (-not (Test-Path -LiteralPath $Zip -PathType Leaf)) { $problems += "no zip at $Zip" }
        Add-Step '1 package' $problems
        if ($problems.Count -gt 0) { throw 'no package, the later steps cannot run' }
    }
    else {
        if (-not (Test-Path -LiteralPath $Zip -PathType Leaf)) { Stop-CouldNotRun "no zip at -Zip $Zip" }
        $Zip = (Resolve-Path -LiteralPath $Zip).ProviderPath
        Add-Step '1 package' @()
    }
    $zipName = Split-Path -Leaf $Zip
    $expectedName = "MediaStation-$Version-win-x64.zip"
    if ($zipName -cne $expectedName) { Add-Step '1b zip name' @("the zip is named '$zipName', expected '$expectedName'") }

    # --- 2. The .sha256 ---
    $shaPath = "$Zip.sha256"
    if (-not (Test-Path -LiteralPath $shaPath -PathType Leaf)) { Add-Step '2 sha256' @("no file at $shaPath") }
    else {
        $realHash = (Get-FileHash -LiteralPath $Zip -Algorithm SHA256).Hash
        Add-Step '2 sha256' @(Get-Sha256FileProblems -Bytes ([System.IO.File]::ReadAllBytes($shaPath)) -ZipName $zipName -ExpectedHash $realHash)
    }

    # --- 3. The entries of the zip ---
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($Zip)
    try { $names = @($archive.Entries | ForEach-Object { $_.FullName }) } finally { $archive.Dispose() }
    Add-Step '3 entries' @(Get-ZipEntryProblems -Names $names -Required $RequiredEntries)

    # --- 4. The versions of the exe ---
    $unpacked = Join-Path $tmp 'unpacked'
    [System.IO.Compression.ZipFile]::ExtractToDirectory($Zip, $unpacked)
    $exe = Join-Path $unpacked 'MediaStation.exe'
    $problems = @()
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { $problems += 'no MediaStation.exe after unpacking' }
    else {
        $info = (Get-Item -LiteralPath $exe).VersionInfo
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

    # --- 5. --version ---
    $problems = @()
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { $problems += 'no MediaStation.exe to run' }
    else {
        $startInfo = New-Object System.Diagnostics.ProcessStartInfo
        $startInfo.FileName = $exe
        $startInfo.Arguments = '--version'
        $startInfo.WorkingDirectory = $unpacked
        $startInfo.UseShellExecute = $false
        $startInfo.CreateNoWindow = $true
        $startInfo.RedirectStandardOutput = $true
        $startInfo.RedirectStandardError = $true
        $versionProcess = [System.Diagnostics.Process]::Start($startInfo)
        $versionPid = $versionProcess.Id
        $stdoutTask = $versionProcess.StandardOutput.ReadToEndAsync()
        $stderrTask = $versionProcess.StandardError.ReadToEndAsync()
        if (-not $versionProcess.WaitForExit(30000)) {
            $problems += "--version did not end within 30 s (the process was killed)"
            try { $versionProcess.Kill() } catch { }
        }
        else {
            $versionProcess.WaitForExit()
            $stdout = $stdoutTask.Result
            if ($versionProcess.ExitCode -ne 0) { $problems += "--version exit code $($versionProcess.ExitCode), expected 0 (stderr: $($stderrTask.Result.Trim()))" }
            if ($stdout.Trim() -cne $Version) { $problems += "--version printed '$($stdout.Trim())', expected '$Version'" }
        }
    }
    Add-Step '5 --version' $problems

    # --- 6. No log entry of that process ---
    $problems = @()
    if ($null -ne $versionProcess) { $problems += @(Get-UserLogStartProblems -LogsDir $LogsDir -Since $began -Pids @($versionPid)) }
    Add-Step '6 no start entry in the log of the user' $problems
}
catch {
    $failures.Add("stopped: $($_.Exception.Message)")
    Write-Host "STOPPED: $($_.Exception.Message)" -ForegroundColor Red
}
finally {
    if ($null -ne $versionProcess) { try { if (-not $versionProcess.HasExited) { $versionProcess.Kill() } } catch { } }
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
}

Write-Host ''
if ($failures.Count -gt 0) { Write-Host "VERDICT FAIL: $($failures.Count) problems" -ForegroundColor Red; exit 1 }
Write-Host 'VERDICT PASS' -ForegroundColor Green
exit 0
