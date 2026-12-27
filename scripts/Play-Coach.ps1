param(
    [string]$Replay = '',
    [string]$Record = '',
    [switch]$Build
)
# Start the offline challenge, optionally record it, or replay an archived twelve-pad game.
$ErrorActionPreference = 'Stop'
if ($Record -and $Replay) { throw 'Choose either -Record or -Replay.' }
if ($Record) {
    $Record = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Record)
    if ([System.IO.Path]::GetExtension($Record) -ne '.json' -or
        (Test-Path -LiteralPath $Record) -or
        -not (Test-Path -LiteralPath (Split-Path -Parent $Record) -PathType Container)) {
        throw 'Choose a new JSON file in an existing folder.'
    }
}
. (Join-Path $PSScriptRoot 'Use-Godot.ps1')
. (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
$pack = Join-Path $KunioMainCheckout 'artifacts/packs/classic'
if (-not (Test-Path -LiteralPath (Join-Path $pack 'manifest.json'))) { throw 'Local classic pack missing.' }
if ($Build) {
    & dotnet build (Join-Path $KunioGodotProject 'Kunio.Client.csproj') --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'Client build failed.' }
}
$mode = @('--coach')
if ($Replay) { $mode = @('--coach-replay', (Resolve-Path -LiteralPath $Replay).Path) }
if ($Record) { $mode += @('--coach-record', $Record) }
& $KunioGodot --path $KunioGodotProject -- --pack $pack @mode
exit $LASTEXITCODE
