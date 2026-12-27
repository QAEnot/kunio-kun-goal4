[CmdletBinding(DefaultParameterSetName='Recorded')]
param(
    [Parameter(ParameterSetName='Recorded')][string]$Tape = '',
    [Parameter(ParameterSetName='Play', Mandatory)][switch]$Play,
    [switch]$Open
)
# Review a completed local challenge. No upload or changes to the saved pads.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Use-LocalDotnet.ps1')
. (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
$pack = Join-Path $KunioMainCheckout 'artifacts/packs/classic'
$folder = Join-Path $KunioMainCheckout 'artifacts/Coach3'
if ($Play) {
    [void](New-Item -ItemType Directory -Force -Path $folder)
    $Tape = Join-Path $folder ("player-{0}.json" -f (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
    & (Join-Path $PSScriptRoot 'Play-Coach.ps1') -Record $Tape
    if ($LASTEXITCODE -ne 0) { throw 'Challenge failed.' }
    if (-not (Test-Path -LiteralPath $Tape -PathType Leaf)) {
        Write-Output 'No complete game was recorded.'
        return
    }
} elseif (-not $Tape) {
    $dirs = @($folder, (Join-Path $KunioMainCheckout 'artifacts/Coach2'))
    $latest = $dirs | Where-Object { Test-Path -LiteralPath $_ -PathType Container } |
        ForEach-Object { Get-ChildItem -LiteralPath $_ -Filter 'player-*.json' -File } |
        Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
    if (-not $latest) { throw 'No recording found. Run Review-Coach.ps1 -Play first or supply -Tape.' }
    $Tape = $latest.FullName
}
$Tape = (Resolve-Path -LiteralPath $Tape).Path
$out = Join-Path $folder ("review-{0}" -f (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$project = Join-Path $PSScriptRoot '../tools/Kunio.SelfPlay'
& dotnet run --project $project -c Release -- --review $pack $Tape $out
if ($LASTEXITCODE -ne 0) { throw 'Review failed. See the diagnostic above.' }
$page = Join-Path $out 'index.html'
Write-Output $page
if ($Open) { Invoke-Item -LiteralPath $page }
