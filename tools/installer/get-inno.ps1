<#
.SYNOPSIS
    Gets the pinned Inno Setup compiler (AD-32), checks its SHA-256 and unpacks it in portable mode. Writes only the path of ISCC.exe to stdout.

.DESCRIPTION
    The pin file holds version, url and sha256 of the Inno Setup installer. Steps, in order:
      1. Checks the three fields of the pin file. The url must stay below https://github.com/jrsoftware/issrc/releases/download/ and name an .exe file.
      2. Refuses a -Destination that is a file or a folder that is not empty.
      3. Downloads the file into a new folder %TEMP%\mediastation-inno-<guid>. With -PackageFile it copies that local file there instead.
      4. Checks the SHA-256 of the file. A file with another sum never runs.
      5. Runs the file in portable mode into -Destination: silent, for the current user, without administrator rights, no system entry.
      6. Checks that -Destination holds ISCC.exe.
    The download folder is removed in every case. When the script fails, it removes a -Destination that it made and empties one that was there before.
    A folder that cannot be removed gives a warning with its path on stderr.
    Exit code 0 = done, 1 = error with the reason on stderr. Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER Destination
    The folder for the compiler: new or empty, outside the repository.

.PARAMETER PinFile
    The pin file. Default: inno.json beside this script.

.PARAMETER PackageFile
    A local copy of the Inno Setup installer, used instead of the download. Its SHA-256 must match the pin file too.

.EXAMPLE
    pwsh -NoProfile -File tools/installer/get-inno.ps1 -Destination $env:TEMP\inno
#>
param(
    [Parameter(Mandatory = $true)][string]$Destination,
    [string]$PinFile = '',
    [string]$PackageFile = ''
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$UrlPrefix = 'https://github.com/jrsoftware/issrc/releases/download/'
$UnpackLimitMs = 120000

# A terminating error of any step ends in the catch at the bottom, so the finally blocks run before the exit.
function Stop-GetInno {
    param([string]$Reason)
    throw $Reason
}

function Get-Sha256 {
    param([string]$Path)
    # .NET, not Get-FileHash: Windows PowerShell 5.1 started below PowerShell 7 can fail to load the function.
    $algorithm = [System.Security.Cryptography.SHA256]::Create()
    try {
        $stream = [System.IO.File]::OpenRead($Path)
        try { $bytes = $algorithm.ComputeHash($stream) } finally { $stream.Dispose() }
    }
    finally { $algorithm.Dispose() }
    return ([System.BitConverter]::ToString($bytes) -replace '-', '').ToLowerInvariant()
}

# A process that just ended, or a virus scanner, can hold a file for a moment.
function Remove-Leftover {
    param([string]$Path)
    for ($try = 0; $try -lt 40 -and (Test-Path -LiteralPath $Path); $try++) {
        try { Remove-Item -LiteralPath $Path -Recurse -Force } catch { Start-Sleep -Milliseconds 250 }
    }
    if (Test-Path -LiteralPath $Path) { [Console]::Error.WriteLine("get-inno: warning: cannot remove $Path") }
}

function Invoke-GetInno {
    if ($PinFile -eq '') { $PinFile = Join-Path $PSScriptRoot 'inno.json' }
    if (-not (Test-Path -LiteralPath $PinFile -PathType Leaf)) { Stop-GetInno "the pin file does not exist: $PinFile" }
    $pin = Get-Content -LiteralPath $PinFile -Raw | ConvertFrom-Json
    foreach ($field in 'version', 'url', 'sha256') {
        if ([string]::IsNullOrWhiteSpace([string]$pin.$field)) { Stop-GetInno "the pin file has no ${field}: $PinFile" }
    }
    $expected = ([string]$pin.sha256).ToLowerInvariant()
    if ($expected -notmatch '^[0-9a-f]{64}$') { Stop-GetInno "the sha256 of the pin file is not 64 hex digits: $($pin.sha256)" }

    # The normalized address is checked too: '..' segments must not leave the release downloads of jrsoftware/issrc.
    $url = [string]$pin.url
    $uri = $null
    if (-not $url.StartsWith($UrlPrefix, [System.StringComparison]::Ordinal) -or
        -not [System.Uri]::TryCreate($url, [System.UriKind]::Absolute, [ref]$uri) -or
        -not $uri.AbsoluteUri.StartsWith($UrlPrefix, [System.StringComparison]::Ordinal)) {
        Stop-GetInno "the url of the pin file is not below ${UrlPrefix}: $url"
    }
    $fileName = [System.IO.Path]::GetFileName($uri.AbsolutePath)
    if ($fileName -notlike '?*.exe') { Stop-GetInno "the url of the pin file does not name an .exe file: $url" }

    $destinationPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
    $destinationExisted = Test-Path -LiteralPath $destinationPath
    if ($destinationExisted) {
        if (-not (Test-Path -LiteralPath $destinationPath -PathType Container)) { Stop-GetInno "the destination is a file: $destinationPath" }
        if (@(Get-ChildItem -LiteralPath $destinationPath -Force).Count -ne 0) { Stop-GetInno "the destination is not empty: $destinationPath" }
    }

    $downloadDir = Join-Path ([System.IO.Path]::GetTempPath()) ('mediastation-inno-' + [guid]::NewGuid().ToString('N'))
    $done = $false
    $unpackStarted = $false
    try {
        New-Item -ItemType Directory -Path $downloadDir | Out-Null
        $setup = Join-Path $downloadDir $fileName
        if ($PackageFile -ne '') {
            $source = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PackageFile)
            if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { Stop-GetInno "the package file does not exist: $source" }
            # The copy is checked and run, so the file cannot change between the check and the start.
            Copy-Item -LiteralPath $source -Destination $setup
        }
        else {
            [System.Net.ServicePointManager]::SecurityProtocol = [System.Net.ServicePointManager]::SecurityProtocol -bor [System.Net.SecurityProtocolType]::Tls12
            $request = @{ Uri = $uri.AbsoluteUri; OutFile = $setup; UseBasicParsing = $true; TimeoutSec = 100 }
            # From PowerShell 7.4 on, -TimeoutSec limits only the connection. This one stops a download that stalls.
            if ((Get-Command Invoke-WebRequest).Parameters.ContainsKey('OperationTimeoutSeconds')) { $request.OperationTimeoutSeconds = 100 }
            Invoke-WebRequest @request
        }

        $actual = Get-Sha256 $setup
        if ($actual -ne $expected) { Stop-GetInno "the SHA-256 does not match: expected $expected, found $actual" }

        $start = New-Object System.Diagnostics.ProcessStartInfo
        $start.FileName = $setup
        $start.Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /PORTABLE=1 /DIR=`"$destinationPath`""
        $start.UseShellExecute = $false
        $start.CreateNoWindow = $true
        $unpackStarted = $true
        $process = [System.Diagnostics.Process]::Start($start)
        try {
            if (-not $process.WaitForExit($UnpackLimitMs)) { Stop-GetInno "the unpack did not end in $($UnpackLimitMs / 1000) s" }
            if ($process.ExitCode -ne 0) { Stop-GetInno "the unpack ended with exit code $($process.ExitCode)" }
        }
        finally {
            # After the time limit, and after Ctrl+C. The tree, not only the process: the Inno Setup file does its work in a child process.
            if (-not $process.HasExited) {
                & (Join-Path $env:SystemRoot 'System32\taskkill.exe') /T /F /PID $process.Id | Out-Null
                [void]$process.WaitForExit(10000)
            }
            $process.Dispose()
        }

        $iscc = Join-Path $destinationPath 'ISCC.exe'
        if (-not (Test-Path -LiteralPath $iscc -PathType Leaf)) { Stop-GetInno "ISCC.exe is not in the destination after the unpack: $destinationPath" }
        $done = $true
        return $iscc
    }
    finally {
        Remove-Leftover $downloadDir
        if (-not $done -and $unpackStarted) {
            if (-not $destinationExisted) { Remove-Leftover $destinationPath }
            else { foreach ($entry in @(Get-ChildItem -LiteralPath $destinationPath -Force -ErrorAction SilentlyContinue)) { Remove-Leftover $entry.FullName } }
        }
    }
}

try {
    Write-Output (Invoke-GetInno)
}
catch {
    [Console]::Error.WriteLine("get-inno: $($_.Exception.Message)")
    exit 1
}
exit 0
