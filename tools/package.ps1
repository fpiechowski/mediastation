<#
.SYNOPSIS
    Builds the install package MediaStation-<version>-win-x64.zip (AD-13): the one command that ticket 11.1 and the release workflow share.

.DESCRIPTION
    Runs `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained -p:Version=<version>
    -p:IncludeSourceRevisionInInformationalVersion=false -o <OutDir>\publish-<version>`, then zips the content of that folder
    (no parent folder in the zip) to <OutDir>\MediaStation-<version>-win-x64.zip, overwriting a zip of the same name. The
    revision suffix is switched off so that the `version` of the `start` log entry is exactly <version>, which is also the
    name of the version folder `tools/install.ps1` creates.

    The last line printed is the full path of the zip. Exit code 0 = zip built, 1 = bad argument or `dotnet publish` failed.
    Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER Version
    Semantic version, `<major>.<minor>.<patch>` with an optional `-<prerelease>` (e.g. 1.2.3 or 0.0.0-check.1).

.PARAMETER OutDir
    Where the publish folder and the zip go. Default: <repo>\artifacts (git-ignored).

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/package.ps1 -Version 0.0.0-check.1 -OutDir $env:TEMP\pkg
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$OutDir = ''
)

$ErrorActionPreference = 'Stop'

function Stop-Package {
    param([string]$Reason)
    [Console]::Error.WriteLine("package.ps1: $Reason")
    exit 1
}

if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { Stop-Package "version '$Version' is not <major>.<minor>.<patch>[-<prerelease>]" }

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Join-Path $repoRoot 'artifacts' }
[void](New-Item -ItemType Directory -Path $OutDir -Force)
$OutDir = (Resolve-Path -LiteralPath $OutDir).ProviderPath

$publishDir = Join-Path $OutDir "publish-$Version"
$zipPath = Join-Path $OutDir "MediaStation-$Version-win-x64.zip"
if (Test-Path -LiteralPath $publishDir) { Remove-Item -LiteralPath $publishDir -Recurse -Force }

& dotnet publish (Join-Path $repoRoot 'src\MediaStation.App') -c Release -r win-x64 --self-contained `
    "-p:Version=$Version" '-p:IncludeSourceRevisionInInformationalVersion=false' -o $publishDir
if ($LASTEXITCODE -ne 0) { Stop-Package "dotnet publish failed (exit $LASTEXITCODE)" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'MediaStation.exe'))) { Stop-Package "the publish has no MediaStation.exe in $publishDir" }

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
# Written under a temporary name and renamed at the end: a failure midway leaves no truncated zip under the final name.
$partialZip = "$zipPath.partial"
if (Test-Path -LiteralPath $partialZip) { Remove-Item -LiteralPath $partialZip -Force }
# Entry by entry, so the names start at the content of the folder (no parent folder) and always use '/', whichever
# edition of PowerShell runs this (Windows PowerShell 5.1 writes '\' with CreateFromDirectory).
$archive = [System.IO.Compression.ZipFile]::Open($partialZip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $prefix = $publishDir.TrimEnd('\') + '\'
    foreach ($file in Get-ChildItem -LiteralPath $publishDir -Recurse -File) {
        $entryName = $file.FullName.Substring($prefix.Length).Replace('\', '/')
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entryName, [System.IO.Compression.CompressionLevel]::Optimal)
    }
}
catch {
    $archive.Dispose()
    Remove-Item -LiteralPath $partialZip -Force -ErrorAction SilentlyContinue
    throw
}
$archive.Dispose()
Move-Item -LiteralPath $partialZip -Destination $zipPath

Write-Output $zipPath
