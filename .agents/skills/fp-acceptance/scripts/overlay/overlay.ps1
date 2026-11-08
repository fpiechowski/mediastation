# Hosts the fp-acceptance tutorial overlay (TutorialOverlay.cs) in Windows PowerShell, which ships WPF and
# System.Speech on every Windows, so nothing is built ahead. acceptance.py starts it hidden; see `overlay start`.
# The compiled assembly is cached in %TEMP% by the source's hash, so only the first start after a change compiles.
param(
    [Parameter(Mandatory = $true)][string]$State,
    [Parameter(Mandatory = $true)][string]$Ack,
    [Parameter(Mandatory = $true)][string]$Log
)
$ErrorActionPreference = 'Stop'
try {
    $source = Join-Path $PSScriptRoot 'TutorialOverlay.cs'
    $hash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.Substring(0, 16)
    $dll = Join-Path $env:TEMP "fp-acceptance-overlay-$hash.dll"
    $names = 'PresentationFramework', 'PresentationCore', 'WindowsBase', 'System.Xaml', 'System.Speech', 'System.Web.Extensions'
    $references = foreach ($name in $names) { [System.Reflection.Assembly]::LoadWithPartialName($name).Location }
    if (-not (Test-Path -LiteralPath $dll)) {
        $partial = "$dll.$PID.tmp"
        Add-Type -TypeDefinition ([IO.File]::ReadAllText($source)) -ReferencedAssemblies $references -OutputAssembly $partial -OutputType Library
        Move-Item -LiteralPath $partial -Destination $dll -Force
    }
    Add-Type -LiteralPath $dll
    [FpAcceptance.TutorialOverlay]::Run($State, $Ack, $Log)
}
catch {
    ($_ | Out-String) | Add-Content -LiteralPath $Log -Encoding UTF8
    exit 1
}
