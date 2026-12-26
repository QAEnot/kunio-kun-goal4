# Exports the Godot client as a Windows release build and zips it (for showing a preview on another PC).
#   ./scripts/Export-Client.ps1 [-Out artifacts/export] [-Version preview-1] [-WithPack]
# Needs the Godot 4.7.2 .NET export templates unpacked in Godot4/templates (git-ignored; from
# Godot_v4.7.2-stable_mono_export_templates.tpz). The export is self-contained (the .NET runtime is bundled by
# dotnet publish), so the other PC needs nothing installed.
# The game zip holds no ROM data. The release build looks for the content pack in packs/classic next to the
# executable; -WithPack also writes a separate zip of artifacts/packs/classic (built from the developer's ROM:
# shared only as the developer decides, docs/CONTENT_PACKS.md).
param(
    [string]$Out = 'artifacts/export',
    [string]$Version = 'preview',
    [switch]$WithPack,
    [switch]$NoZip             # E10.b: only the folder (Build-Release.ps1 packs it with the server)
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Use-Godot.ps1')
$repo = Split-Path $PSScriptRoot -Parent
$templates = Join-Path $repo 'Godot4/templates'
if (-not (Test-Path -LiteralPath $templates)) {                             # E10.b: in a worktree, the main checkout's (git-ignored)
    . (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
    $templates = Join-Path $KunioMainCheckout 'Godot4/templates'
}
$release = Get-ChildItem -LiteralPath $templates -Recurse -Filter 'windows_release_x86_64.exe' -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $release) {
    $tpz = Join-Path $templates 'Godot_v4.7.2-stable_mono_export_templates.tpz'
    if (-not (Test-Path -LiteralPath $tpz)) { throw "Export templates not found: put Godot_v4.7.2-stable_mono_export_templates.tpz in $templates." }
    Add-Type -AssemblyName System.IO.Compression.FileSystem                  # a .tpz is a zip (templates/...);
    [System.IO.Compression.ZipFile]::ExtractToDirectory($tpz, $templates)    # Expand-Archive refuses the extension
    $release = Get-ChildItem -LiteralPath $templates -Recurse -Filter 'windows_release_x86_64.exe' | Select-Object -First 1
}
$templatePath = $release.FullName -replace '\\', '/'

# Godot's .NET export needs a solution file next to the project (git-ignored, written here when missing).
$sln = Join-Path $KunioGodotProject 'Kunio.Client.sln'
if (-not (Test-Path -LiteralPath $sln)) {
    & dotnet new sln -n Kunio.Client -o $KunioGodotProject | Out-Null
    & dotnet sln $sln add (Join-Path $KunioGodotProject 'Kunio.Client.csproj') | Out-Null
    if (-not (Test-Path -LiteralPath $sln)) { throw 'Could not create godot/Kunio.Client.sln.' }
}

$outDir = if ([System.IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path $repo $Out }
$gameDir = Join-Path $outDir "kunio-$Version"
if (Test-Path -LiteralPath $gameDir) { Remove-Item -LiteralPath $gameDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $gameDir | Out-Null
$exe = (Join-Path $gameDir 'Kunio.exe') -replace '\\', '/'

# The preset is written for this run (local template path) and is git-ignored.
$presets = @"
[preset.0]

name="Windows Desktop"
platform="Windows Desktop"
runnable=true
dedicated_server=false
custom_features=""
export_filter="all_resources"
include_filter=""
exclude_filter=""
export_path="$exe"
encryption_include_filters=""
encryption_exclude_filters=""
encrypt_pck=false
encrypt_directory=false
script_export_mode=2

[preset.0.options]

custom_template/debug=""
custom_template/release="$templatePath"
debug/export_console_wrapper=0
binary_format/embed_pck=false
texture_format/s3tc_bptc=true
texture_format/etc2_astc=false
binary_format/architecture="x86_64"
codesign/enable=false
application/modify_resources=true
application/icon="res://Icons/super-kick.png"
application/icon_interpolation=4
application/product_name="Kunio Soccer (preview)"
dotnet/include_scripts_content=false
dotnet/include_debug_symbols=false
dotnet/embed_build_outputs=false
"@
[System.IO.File]::WriteAllText((Join-Path $KunioGodotProject 'export_presets.cfg'), $presets, (New-Object System.Text.UTF8Encoding $false))   # no BOM: Godot's ConfigFile

$log = Join-Path $outDir 'export.log'
# E30.t: Godot's console wrapper waits for every process the export started, also the idle MSBuild nodes and the compiler server
# that stay up to 15 minutes for the next build: none of them is kept by this export (the caller's environment is restored).
$buildEnv = @{ MSBUILDDISABLENODEREUSE = '1'; UseSharedCompilation = 'false' }
$savedEnv = @{}
foreach ($name in $buildEnv.Keys) { $savedEnv[$name] = [Environment]::GetEnvironmentVariable($name) }
try {
    foreach ($name in $buildEnv.Keys) { [Environment]::SetEnvironmentVariable($name, $buildEnv[$name]) }
    $ErrorActionPreference = 'Continue'                                     # Godot writes progress to stderr
    & $KunioGodot --headless --path $KunioGodotProject --export-release 'Windows Desktop' $exe *> $log
    $exportExit = $LASTEXITCODE
}
finally {
    $ErrorActionPreference = 'Stop'
    foreach ($name in $buildEnv.Keys) { [Environment]::SetEnvironmentVariable($name, $savedEnv[$name]) }   # null: removed
}
try {
    & (Join-Path $PSScriptRoot 'Assert-ClientExport.ps1') -GameDir $gameDir -Log $log -ExitCode $exportExit
}
catch {
    if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 40 | Out-Host }
    throw
}
New-Item -ItemType Directory -Force -Path (Join-Path $gameDir 'packs') | Out-Null
# E39.a: the game and editor share a dynamically linked, replaceable NSF decoder.
. (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
$gme = Join-Path $KunioMainCheckout 'artifacts/gme-0.6.4'
if (!(Test-Path (Join-Path $gme 'kunio-gme.dll'))) { & (Join-Path $PSScriptRoot 'Build-Gme.ps1') }
foreach ($file in 'kunio-gme.dll','libgme-license.txt','libgme-gpl2.txt') { Copy-Item (Join-Path $gme $file) $gameDir }
& dotnet publish (Join-Path $repo 'src/Kunio.Nsf/Kunio.Nsf.csproj') -c Release -r win-x64 -o $gameDir -p:DebugType=None --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'NSF worker publish failed.' }
$source = Join-Path $gameDir 'libgme-source'
New-Item -ItemType Directory -Force -Path "$source/artifacts/gme-0.6.4","$source/scripts" | Out-Null
Copy-Item (Join-Path $gme 'gme.zip') "$source/artifacts/gme-0.6.4"
Copy-Item (Join-Path $PSScriptRoot 'Build-Gme.ps1') "$source/scripts"
Copy-Item (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1') "$source/scripts"
# E7.k: the team editor is the same build under its own name (it opens the editor by its file name) and reads mods/ like the game.
Copy-Item -LiteralPath $exe -Destination (Join-Path $gameDir 'KunioEditor.exe') -Force
Copy-Item -LiteralPath ([System.IO.Path]::ChangeExtension($exe, '.pck')) -Destination (Join-Path $gameDir 'KunioEditor.pck') -Force
Copy-Item -LiteralPath $exe -Destination (Join-Path $gameDir 'KunioTeamEditor.exe') -Force
Copy-Item -LiteralPath ([System.IO.Path]::ChangeExtension($exe, '.pck')) -Destination (Join-Path $gameDir 'KunioTeamEditor.pck') -Force
New-Item -ItemType Directory -Force -Path (Join-Path $gameDir 'mods') | Out-Null
@"
Kunio-kun no Nekketsu Soccer League - fan remake, preview build ($Version).

1. Put the classic content pack in packs/classic next to Kunio.exe
   (the folder that holds manifest.json). The pack is built from your own ROM and is not part of this archive.
2. Run Kunio.exe. Options: Video -> Screen 16:9 / 4:3.
3. Mods (teams): put each mod's folder (with its manifest.json) in mods/. KunioEditor.exe edits teams, music and stadiums.
   Save changes and use Home to launch a test match. KunioTeamEditor.exe opens Teams directly.
4. To import trusted NSF v1 files (up to 1 MiB), open Music in the editor, add a file, check tracks and save.
   Restart the game. Your library is in mods/MyMusic/music. Keep kunio-gme.dll and Kunio.Nsf.exe next to Kunio.exe.
   Online music runs in this separate helper. If unavailable, the built-in music plays.
"@ | Set-Content -LiteralPath (Join-Path $gameDir 'README.txt') -Encoding utf8

if ($NoZip) { Write-Output "Game: $gameDir"; return }
$zip = Join-Path $outDir "kunio-$Version-windows.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $gameDir '*') -DestinationPath $zip
Write-Output "Game: $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB)"

if ($WithPack) {
    $pack = Join-Path $repo 'artifacts/packs/classic'
    if (-not (Test-Path -LiteralPath (Join-Path $pack 'manifest.json'))) { throw "No content pack in $pack." }
    $packZip = Join-Path $outDir "kunio-$Version-pack-classic.zip"
    if (Test-Path -LiteralPath $packZip) { Remove-Item -LiteralPath $packZip -Force }
    $stage = Join-Path $outDir 'pack-stage'
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    New-Item -ItemType Directory -Force -Path (Join-Path $stage 'packs') | Out-Null
    Copy-Item -LiteralPath $pack -Destination (Join-Path $stage 'packs/classic') -Recurse
    Compress-Archive -Path (Join-Path $stage 'packs') -DestinationPath $packZip
    Remove-Item -LiteralPath $stage -Recurse -Force
    Write-Output "Pack: $packZip ($([math]::Round((Get-Item $packZip).Length / 1MB, 1)) MB) - unzip next to Kunio.exe"
}
