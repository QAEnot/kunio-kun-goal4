param(
    [string]$Rom = 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes',
    [string]$Pack = '',
    [string]$Capture = ''
)
# Builds the Godot client and runs its headless smoke test (RomPicker): the game data loads (the content pack with
# -Pack, else the ROM), the software PPU renders a frame, the clock and the settings store self-check. With -Capture
# <file.start.txt> the match scene then runs 3 s from that capture (and the input check). Exit code 0 = pass.
# Works in the main checkout and in a worktree (tools are taken from the main checkout).
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Use-Godot.ps1')
if ($Pack -eq '') {
    . (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
    $defaultPack = Join-Path $KunioMainCheckout 'artifacts/packs/classic'
    if (Test-Path -LiteralPath (Join-Path $defaultPack 'manifest.json')) { $Pack = $defaultPack }
}
if ($Pack -ne '') { $source = @('--smoke-pack', (Resolve-Path -LiteralPath $Pack).Path) }
else {
    $romFile = $Rom
    if (-not (Test-Path -LiteralPath $romFile)) { . (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1'); $romFile = Join-Path $KunioMainCheckout $Rom }
    $source = @('--smoke-rom', (Resolve-Path -LiteralPath $romFile).Path)
}
if ($Capture -ne '') { $source += @('--smoke-capture', (Resolve-Path -LiteralPath $Capture).Path, '--smoke-input') }
& dotnet build (Join-Path $KunioGodotProject 'Kunio.Client.csproj') --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Client build failed.' }
# The first headless run imports the project (creates godot/.godot); it is harmless to repeat. A fresh worktree's
# first import has been seen to hang once, hence the timeout.
$importLog = Join-Path ([System.IO.Path]::GetTempPath()) 'kunio-godot-import.log'
$import = Start-Process -FilePath $KunioGodot -ArgumentList @('--headless', '--path', $KunioGodotProject, '--import') -NoNewWindow -PassThru -RedirectStandardOutput $importLog -RedirectStandardError "$importLog.err"
if (-not $import.WaitForExit(180000)) { $import.Kill(); Write-Warning 'Godot import timed out after 3 minutes.' }
$output = & $KunioGodot --headless --path $KunioGodotProject -- @source 2>&1
$output | Where-Object { $_ -match 'KUNIO SMOKE' } | Write-Output
if ($LASTEXITCODE -ne 0) { throw "Godot smoke test failed (exit $LASTEXITCODE)." }
