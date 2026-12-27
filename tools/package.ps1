<#
.SYNOPSIS
    Builds the install package MediaStation-<version>-win-x64.zip (AD-13): the one command that ticket 11.1, the checks and the release workflow (`.github/workflows/release.yml`) share.

.DESCRIPTION
    First runs `dotnet restore tests/MediaStation.Core.Tests`: the publish builds that project (BuildWeb target) but restores only the
    App and Core. Then runs `dotnet publish src/MediaStation.App -c Release -r win-x64 --self-contained -p:Version=<version>
    -p:IncludeSourceRevisionInInformationalVersion=false -o <OutDir>\publish-<version>`, then zips the content of that folder
    (no parent folder in the zip) to <OutDir>\MediaStation-<version>-win-x64.zip, overwriting a zip of the same name. The
    revision suffix is switched off so that the `version` of the `start` log entry is exactly <version>, which is also the
    name of the version folder `tools/install.ps1` creates.

    After the publish it asserts that MediaStation.exe reports <version> as its ProductVersion and that the page bundle
    (`page\runtime.js`) and the script of a website tile (`page\website.js`) are in the publish folder. Then it removes the debug
    symbols (`.pdb`) and the source maps (`.map`) from that folder, so neither is in the zip (AD-33). After the zip it writes `<zip>.sha256`: one line `<64 lower-case hex>  <zip name>`
    and LF, ASCII without BOM (the `sha256sum` format that the Updater of ticket 11.13 reads). Zip and `.sha256` are written
    under a `.partial` name and renamed at the end; an old zip and `.sha256` of the same version are removed first.

    The last line printed is the full path of the zip. Exit code 0 = zip and `.sha256` built, 1 = bad argument, `dotnet restore`
    or `dotnet publish` failed or an assertion on the publish failed.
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
$shaPath = "$zipPath.sha256"
if (Test-Path -LiteralPath $publishDir) { Remove-Item -LiteralPath $publishDir -Recurse -Force }

# `dotnet publish` of the App builds tests\MediaStation.Core.Tests through the MSBuild task of the BuildWeb target, but it restores only
# the App and Core. A checkout where the tests were never restored (or not since a package was added) would fail here with NETSDK1004 or CS0246.
# No -r: the MSBuild task of BuildWeb drops the RuntimeIdentifier, so the tests build without one. A restore that is already current is a no-op.
$coreTestsProject = Join-Path $repoRoot 'tests\MediaStation.Core.Tests\MediaStation.Core.Tests.csproj'
& dotnet restore $coreTestsProject
if ($LASTEXITCODE -ne 0) { Stop-Package "dotnet restore of tests\MediaStation.Core.Tests failed (exit $LASTEXITCODE)" }

& dotnet publish (Join-Path $repoRoot 'src\MediaStation.App') -c Release -r win-x64 --self-contained `
    "-p:Version=$Version" '-p:IncludeSourceRevisionInInformationalVersion=false' -o $publishDir
if ($LASTEXITCODE -ne 0) { Stop-Package "dotnet publish failed (exit $LASTEXITCODE)" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'MediaStation.exe'))) { Stop-Package "the publish has no MediaStation.exe in $publishDir" }
$productVersion = (Get-Item -LiteralPath (Join-Path $publishDir 'MediaStation.exe')).VersionInfo.ProductVersion
if ($productVersion -cne $Version) { Stop-Package "MediaStation.exe has ProductVersion '$productVersion', expected '$Version'" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\runtime.js') -PathType Leaf)) { Stop-Package "the publish has no page\runtime.js (the page bundle) in $publishDir" }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'page\website.js') -PathType Leaf)) { Stop-Package "the publish has no page\website.js (the script of a website tile) in $publishDir" }

# The package holds no debug symbols and no source maps: it goes to a public repository and the code does not (AD-33). Source files
# are not removed here: the publish has none, and tools/check-release-package.ps1 fails on one.
foreach ($path in @([System.IO.Directory]::EnumerateFiles($publishDir, '*', [System.IO.SearchOption]::AllDirectories))) {
    if ($path -match '\.(pdb|map)\z') { [System.IO.File]::Delete($path) }
}

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
foreach ($old in @($zipPath, $shaPath, "$shaPath.partial")) {
    if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Force }
}
# Written under a temporary name and renamed at the end: a failure midway leaves no truncated zip under the final name.
$partialZip = "$zipPath.partial"
if (Test-Path -LiteralPath $partialZip) { Remove-Item -LiteralPath $partialZip -Force }
# Entry by entry, so the names start at the content of the folder (no parent folder) and always use '/', whichever
# edition of PowerShell runs this (Windows PowerShell 5.1 writes '\' with CreateFromDirectory).
$archive = [System.IO.Compression.ZipFile]::Open($partialZip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    $prefix = $publishDir.TrimEnd('\') + '\'
    # The paths come from the same string as $prefix. Get-ChildItem would return FullName with long names even when $publishDir holds an
    # 8.3 short name (a TEMP of a user with a non-ASCII name), and Substring would then cut the entry names at the wrong place.
    foreach ($path in [System.IO.Directory]::EnumerateFiles($publishDir, '*', [System.IO.SearchOption]::AllDirectories)) {
        $entryName = $path.Substring($prefix.Length).Replace('\', '/')
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $path, $entryName, [System.IO.Compression.CompressionLevel]::Optimal)
    }
}
catch {
    $archive.Dispose()
    Remove-Item -LiteralPath $partialZip -Force -ErrorAction SilentlyContinue
    throw
}
$archive.Dispose()

# The sum is of the partial zip, which Move-Item does not change, so it is also the sum of the final zip.
$hash = (Get-FileHash -LiteralPath $partialZip -Algorithm SHA256).Hash.ToLowerInvariant()
$partialSha = "$shaPath.partial"
[System.IO.File]::WriteAllText($partialSha, "$hash  $(Split-Path -Leaf $zipPath)`n", (New-Object System.Text.UTF8Encoding($false)))
Move-Item -LiteralPath $partialZip -Destination $zipPath
Move-Item -LiteralPath $partialSha -Destination $shaPath

Write-Output $zipPath
