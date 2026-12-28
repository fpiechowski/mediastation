<#
.SYNOPSIS
    Installs a MediaStation package (AD-13) into <InstallRoot>\<version>\ and lets the new version register itself (AD-32).

.DESCRIPTION
    Kept for the first install and for repair (AD-13); later versions arrive through the supervisor. Steps, each of them
    safe to repeat:
      1. Validates the package before anything is written: the file must exist and be named
         MediaStation-<version>-win-x64.zip (the name carries the version), and the zip must hold MediaStation.exe at its root.
         A bad package exits 1 and leaves no trace, not even <InstallRoot>.
      2. Extracts to <InstallRoot>\.<version>.partial-<guid>, then renames it to <InstallRoot>\<version>. A version that is
         already installed is not extracted again ("already installed"): a running version is never overwritten. A failure
         removes the partial folder.
      3. Runs <InstallRoot>\<version>\MediaStation.exe --register --task-name <TaskName> [--data-root <DataRoot>] and waits
         for it. The program makes the data folders, writes install.json beside the version folders, writes the "Apps" entry
         and the Start menu shortcut (only for the default install folder and task) and registers the "at logon" task that
         runs `--supervise`. The task is its last step. A start with Windows that the user turned off stays off.
         An exit code other than 0 fails the install; 2 means that the package is older than --register.
    The script does not close a running MediaStation and does not stop an older version.

    It never touches a task of another name.
    Exit code 0 = installed (or already installed), 1 = error with the reason on stderr. Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER Package
    The zip built by tools/package.ps1 (MediaStation-<version>-win-x64.zip).

.PARAMETER InstallRoot
    Where the version folders go. Default: %LOCALAPPDATA%\Programs\MediaStation.

.PARAMETER DataRoot
    The data root: config\, data\, profiles\, logs\ and webview2\ live here, and the app reads it from install.json.
    Resolved against the PowerShell location like -InstallRoot. Default: none, which means %LOCALAPPDATA%\MediaStation.
    Meant for checks that must not touch the user's data; AD-17 allows no other source of a data root.

.PARAMETER TaskName
    Name of the scheduled task. Default: MediaStation.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/install.ps1 -Package artifacts\MediaStation-1.0.0-win-x64.zip
#>
param(
    [Parameter(Mandatory = $true)][string]$Package,
    [string]$InstallRoot = (Join-Path $env:LOCALAPPDATA 'Programs\MediaStation'),
    [string]$DataRoot = '',
    [string]$TaskName = 'MediaStation'
)

$ErrorActionPreference = 'Stop'

function Stop-Install {
    param([string]$Reason)
    [Console]::Error.WriteLine("install: $Reason")
    exit 1
}

function Write-Step { param([string]$Message) Write-Host "install: $Message" }

# --- 1. Validate the package before anything is written ---

# A relative path would end up in the task action, and the task starts from another working directory.
$InstallRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($InstallRoot)
# The same for the data root, which ends up in install.json as an absolute path (the app accepts nothing else).
$dataRootGiven = -not [string]::IsNullOrWhiteSpace($DataRoot)
if ($dataRootGiven) { $DataRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DataRoot) }

# The source of this rule is VersionFolder.IsValidName (src/MediaStation.Core/Supervise/VersionFolder.cs). This script runs alone from a checkout, so it keeps
# its own copy; the differences stay on purpose: \d, $, and -notmatch ignoring case (ticket 11.19).
$packageName = [System.IO.Path]::GetFileName($Package)
if ($packageName -notmatch '^MediaStation-(\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?)-win-x64\.zip$') {
    Stop-Install "package name '$packageName' is not MediaStation-<version>-win-x64.zip"
}
$version = $Matches[1]
if (-not (Test-Path -LiteralPath $Package -PathType Leaf)) { Stop-Install "package not found: $Package" }
$Package = (Resolve-Path -LiteralPath $Package).ProviderPath

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$hasExe = $false
$archive = $null
try {
    $archive = [System.IO.Compression.ZipFile]::OpenRead($Package)
    foreach ($entry in $archive.Entries) { if ($entry.FullName -ceq 'MediaStation.exe') { $hasExe = $true; break } }
}
catch { Stop-Install "package is not a readable zip: $($_.Exception.Message)" }
finally { if ($null -ne $archive) { $archive.Dispose() } }
if (-not $hasExe) { Stop-Install "package has no MediaStation.exe at its root: $Package" }

$versionDir = Join-Path $InstallRoot $version
$exePath = Join-Path $versionDir 'MediaStation.exe'
if ((Test-Path -LiteralPath $versionDir) -and -not (Test-Path -LiteralPath $exePath -PathType Leaf)) {
    Stop-Install "$versionDir exists but has no MediaStation.exe; remove it and run again"
}

# --- 2. Extract ---

if (Test-Path -LiteralPath $exePath -PathType Leaf) {
    Write-Step "version $version already installed in $versionDir; not extracted again"
}
else {
    [void](New-Item -ItemType Directory -Path $InstallRoot -Force)
    $partial = Join-Path $InstallRoot ".$version.partial-$([guid]::NewGuid().ToString('N'))"
    try {
        [System.IO.Compression.ZipFile]::ExtractToDirectory($Package, $partial)
        if (-not (Test-Path -LiteralPath (Join-Path $partial 'MediaStation.exe') -PathType Leaf)) { throw 'the extracted package has no MediaStation.exe' }
        # Directory.Move fails when the destination appeared meanwhile; Move-Item would nest the folder inside it.
        [System.IO.Directory]::Move($partial, $versionDir)
        Write-Step "installed version $version to $versionDir"
    }
    catch {
        if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Recurse -Force -ErrorAction SilentlyContinue }
        Stop-Install "extracting $Package failed: $($_.Exception.Message)"
    }
}

# --- 3. Register (AD-32): the program makes the data folders, install.json, the entry, the shortcut and the task ---

# The rules of CommandLineToArgvW: a value with white space or a quote goes in quotes; a backslash is special only before a quote.
function ConvertTo-Argument {
    param([string]$Value)
    if ($Value -ne '' -and $Value -notmatch '[\s"]') { return $Value }
    $escaped = $Value -replace '(\\*)"', '$1$1\"'
    $escaped = $escaped -replace '(\\+)$', '$1$1'
    return '"' + $escaped + '"'
}

$arguments = @('--register', '--task-name', $TaskName)
if ($dataRootGiven) { $arguments += @('--data-root', $DataRoot) }
# One string: Start-Process joins an array without quotes in both editions.
$argumentList = ($arguments | ForEach-Object { ConvertTo-Argument $_ }) -join ' '
try {
    $process = Start-Process -FilePath $exePath -ArgumentList $argumentList -Wait -PassThru -NoNewWindow
}
catch { Stop-Install "starting $exePath --register failed: $($_.Exception.Message)" }
if ($process.ExitCode -eq 2) { Stop-Install "$exePath refused --register with exit code 2: the package is older than this script, or an argument is wrong" }
if ($process.ExitCode -ne 0) {
    # The program has no console: its log names the step that failed (registerFailed).
    $logsOwner = if ($dataRootGiven) { $DataRoot.TrimEnd('\') } else { "$env:LOCALAPPDATA\MediaStation" }
    Stop-Install "$exePath --register failed with exit code $($process.ExitCode); see registerFailed in the log files in $logsOwner\logs"
}
Write-Step "registered task '$TaskName': runs $exePath --supervise"

exit 0
