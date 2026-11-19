# Dot-source from the repository root: . ./scripts/Use-LocalDotnet.ps1
# Uses .tools/dotnet of this checkout, or of the main checkout when run inside a worktree.
$kunioSdkRoot = Join-Path (Split-Path $PSScriptRoot -Parent) '.tools/dotnet'
if (-not (Test-Path -LiteralPath (Join-Path $kunioSdkRoot 'dotnet.exe'))) {
    . (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
    $kunioSdkRoot = Join-Path $KunioMainCheckout '.tools/dotnet'
}
if (-not (Test-Path -LiteralPath (Join-Path $kunioSdkRoot 'dotnet.exe'))) {
    throw 'Local SDK not found in .tools/dotnet.'
}
$env:DOTNET_ROOT = $kunioSdkRoot
if (($env:PATH -split ';') -notcontains $kunioSdkRoot) {
    $env:PATH = "$kunioSdkRoot;$env:PATH"
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
