param([string]$Rom = 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes')
# Builds the Godot client and runs its headless smoke test (RomPicker --smoke-rom):
# the ROM validates and the software PPU renders a frame inside Godot. Exit code 0 = pass.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Use-Godot.ps1')
$romPath = (Resolve-Path -LiteralPath $Rom).Path
& dotnet build (Join-Path $KunioGodotProject 'Kunio.Client.csproj') --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Client build failed.' }
# The first headless run imports the project (creates godot/.godot); it is harmless to repeat.
& $KunioGodot --headless --path $KunioGodotProject --import 2>&1 | Out-Null
$output = & $KunioGodot --headless --path $KunioGodotProject -- --smoke-rom $romPath 2>&1
$output | Where-Object { $_ -match 'KUNIO SMOKE' } | Write-Output
if ($LASTEXITCODE -ne 0) { throw "Godot smoke test failed (exit $LASTEXITCODE)." }
