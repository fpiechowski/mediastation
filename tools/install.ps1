<#
.SYNOPSIS
    Installs a MediaStation package (AD-13) into <InstallRoot>\<version>\ and registers the "at logon" task that runs `--supervise`.

.DESCRIPTION
    Kept for the first install and for repair (AD-13); later versions arrive through the supervisor. Steps, each of them
    safe to repeat:
      1. Validates the package before anything is written: the file must exist and be named
         MediaStation-<version>-win-x64.zip (the name carries the version), and the zip must hold MediaStation.exe at its root.
         A bad package exits 1 and leaves no trace, not even <InstallRoot>.
      2. Extracts to <InstallRoot>\.<version>.partial-<guid>, then renames it to <InstallRoot>\<version>. A version that is
         already installed is not extracted again ("already installed"): a running version is never overwritten. A failure
         removes the partial folder.
      3. Makes sure the data root folders config\, data\, profiles\ and logs\ exist under %LOCALAPPDATA%\MediaStation
         (AD-17: outside the version folder, so a new version keeps them). Only missing folders are created, and nothing
         is written inside them.
      4. Registers the task <TaskName> (replacing a task of the same name, which repairs it): trigger at logon of the
         current user, the user's own interactive session without elevation, action <InstallRoot>\<version>\MediaStation.exe
         with the argument `--supervise` and nothing else, working directory = the version folder. No time limit (the
         default 72 h would kill the kiosk), normal priority 4 (the default 7 is below normal and the child inherits it),
         no battery condition, a second start while it runs is ignored.

    It builds no install.json, takes no data root parameter and never touches a task of another name.
    Exit code 0 = installed (or already installed), 1 = error with the reason on stderr. Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER Package
    The zip built by tools/package.ps1 (MediaStation-<version>-win-x64.zip).

.PARAMETER InstallRoot
    Where the version folders go. Default: %LOCALAPPDATA%\Programs\MediaStation.

.PARAMETER TaskName
    Name of the scheduled task. Default: MediaStation.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/install.ps1 -Package artifacts\MediaStation-1.0.0-win-x64.zip
#>
param(
    [Parameter(Mandatory = $true)][string]$Package,
    [string]$InstallRoot = (Join-Path $env:LOCALAPPDATA 'Programs\MediaStation'),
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

# --- 3. Data root folders (AD-17) ---

$dataRoot = Join-Path $env:LOCALAPPDATA 'MediaStation'
foreach ($name in @('config', 'data', 'profiles', 'logs')) {
    $folder = Join-Path $dataRoot $name
    if (-not (Test-Path -LiteralPath $folder -PathType Container)) {
        [void](New-Item -ItemType Directory -Path $folder -Force)
        Write-Step "created $folder"
    }
}

# --- 4. The "at logon" task ---

try {
    $user = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
    $action = New-ScheduledTaskAction -Execute $exePath -Argument '--supervise' -WorkingDirectory $versionDir
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
    $principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
    $settings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -Priority 4 `
        -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew
    [void](Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force)
    Write-Step "registered task '$TaskName': at logon of $user runs $exePath --supervise"
}
catch { Stop-Install "registering task '$TaskName' failed: $($_.Exception.Message)" }

exit 0
