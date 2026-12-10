# E10.b: builds the release archive: the Windows game and team editor, the dedicated server (Windows x64 and Linux x64), the
# classic content pack and the Russian instructions, in one zip (docs/BUILD.md; developer's rule 2026-12-10, docs/DECISIONS.md).
#   ./scripts/Build-Release.ps1 [-Version 20261210-abc1234] [-Out artifacts/release] [-KeepPack] [-Mods <folder>]
# The content pack is rebuilt from the ROMs in research/roms (both ROMs needed; with -KeepPack, or without the ROMs, the current
# artifacts/packs/classic is used). A rebuilt pack that differs replaces artifacts/packs/classic (the old one is kept as
# classic.old-<date>). The archive holds ROM-derived data (packs/classic): the developer strips what may be a legal problem before
# sharing it (the archive's README lists it). Works from the main checkout or a worktree (git-ignored inputs come from the main one).
param(
    [string]$Version = '',
    [string]$Out = 'artifacts/release',
    [switch]$KeepPack,
    [string]$Mods = ''
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Use-Godot.ps1')                                 # $KunioGodot, the workspace dotnet on PATH
. (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
$repo = Split-Path $PSScriptRoot -Parent
$main = $KunioMainCheckout
$commit = (& git -C $repo rev-parse --short HEAD).Trim()
if ($Version -eq '') { $Version = (Get-Date -Format 'yyyyMMdd') + '-' + $commit }
$outDir = if ([System.IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path $main $Out }
$root = Join-Path $outDir "kunio-$Version"
if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
New-Item -ItemType Directory -Force -Path $root | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding $false

# 1. The content pack.
$pack = Join-Path $main 'artifacts/packs/classic'
$rom = Join-Path $main 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes'
$t358 = Join-Path $main 'research/roms/Goal 3 NST [T358].nes'
$palette = Join-Path $main 'artifacts/palette/mesen.pal'
if (-not $KeepPack -and (Test-Path -LiteralPath $rom) -and (Test-Path -LiteralPath $t358)) {
    $fresh = Join-Path $outDir 'pack-fresh'
    if (Test-Path -LiteralPath $fresh) { Remove-Item -LiteralPath $fresh -Recurse -Force }
    $builderArgs = @($rom, $fresh, '--t358', $t358)
    if (Test-Path -LiteralPath $palette) { $builderArgs += @('--palette', $palette) }
    & dotnet run --project (Join-Path $repo 'tools/Kunio.PackBuilder') -c Release -- @builderArgs | Select-Object -Last 1
    if ($LASTEXITCODE -ne 0) { throw 'Pack build failed.' }
    $same = (Test-Path -LiteralPath (Join-Path $pack 'manifest.json'))
    if ($same) {
        $a = Get-ChildItem -LiteralPath $fresh -Recurse -File | ForEach-Object { $_.FullName.Substring($fresh.Length) + ' ' + (Get-FileHash -LiteralPath $_.FullName).Hash }
        $b = Get-ChildItem -LiteralPath $pack -Recurse -File | ForEach-Object { $_.FullName.Substring($pack.Length) + ' ' + (Get-FileHash -LiteralPath $_.FullName).Hash }
        $same = $null -eq (Compare-Object @($a | Sort-Object) @($b | Sort-Object))
    }
    if ($same) { Write-Output 'Pack: rebuilt, same as artifacts/packs/classic'; Remove-Item -LiteralPath $fresh -Recurse -Force }
    else {
        if (Test-Path -LiteralPath $pack) { Move-Item -LiteralPath $pack -Destination "$pack.old-$(Get-Date -Format 'yyyyMMdd-HHmmss')" }
        Move-Item -LiteralPath $fresh -Destination $pack
        Write-Output 'Pack: rebuilt and replaced artifacts/packs/classic (the old one kept beside it)'
    }
}
elseif (-not (Test-Path -LiteralPath (Join-Path $pack 'manifest.json'))) { throw "No content pack in $pack and no ROMs to build it." }
else { Write-Output 'Pack: the current artifacts/packs/classic' }
$packInfo = & dotnet run --project (Join-Path $repo 'tools/Kunio.PackBuilder') -c Release -- --check $pack | Select-Object -First 1

# 2. The game and the team editor (Godot export; the editor is the same build under its own name).
& (Join-Path $PSScriptRoot 'Export-Client.ps1') -Out $root -Version 'game' -NoZip | Out-Null
$game = Join-Path $root 'game'
Move-Item -LiteralPath (Join-Path $root 'kunio-game') -Destination $game
Copy-Item -LiteralPath $pack -Destination (Join-Path $game 'packs/classic') -Recurse
Remove-Item -LiteralPath (Join-Path $root 'export.log') -ErrorAction SilentlyContinue
if ($Mods -ne '') { Get-ChildItem -LiteralPath $Mods -Directory | Copy-Item -Destination (Join-Path $game 'mods') -Recurse }

# 3. The dedicated server: one self-contained file per platform, the pack, the config and start scripts.
$server = Join-Path $root 'server'
$serverProject = Join-Path $repo 'src/Game.Server/Game.Server.csproj'
foreach ($rid in @('win-x64', 'linux-x64')) {
    $dir = Join-Path $outDir "server-$rid"
    & dotnet publish $serverProject -c Release -r $rid -o $dir --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "Server publish ($rid) failed." }
    $target = if ($rid -eq 'win-x64') { $server } else { Join-Path $server 'linux' }
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Get-ChildItem -LiteralPath $dir -File | Where-Object { $_.Extension -ne '.pdb' } | Copy-Item -Destination $target
    Remove-Item -LiteralPath $dir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path (Join-Path $server 'packs') | Out-Null
Copy-Item -LiteralPath $pack -Destination (Join-Path $server 'packs/classic') -Recurse
if ($Mods -ne '') { Get-ChildItem -LiteralPath $Mods -Directory | Copy-Item -Destination (Join-Path $server 'packs') -Recurse }
Copy-Item -LiteralPath (Join-Path $repo 'deploy/server.conf') -Destination $server
Copy-Item -LiteralPath (Join-Path $repo 'deploy/README.md') -Destination (Join-Path $server 'DEPLOY.md')
foreach ($f in @('run-server.cmd', 'run-server.sh')) {
    $text = [System.IO.File]::ReadAllText((Join-Path $repo "deploy/release/$f"))
    if ($f.EndsWith('.sh')) { $text = $text -replace "`r`n", "`n" } else { $text = $text -replace "(?<!`r)`n", "`r`n" }
    [System.IO.File]::WriteAllText((Join-Path $server $f), $text, $utf8)
}

# 4. Instructions and build info.
$readme = [System.IO.File]::ReadAllText((Join-Path $repo 'deploy/release/README.ru.txt'), [System.Text.Encoding]::UTF8)
$readme = $readme.Replace('{VERSION}', $Version).Replace('{COMMIT}', $commit).Replace('{PACK}', "$packInfo")
[System.IO.File]::WriteAllText((Join-Path $root 'README.txt'), ($readme -replace "(?<!`r)`n", "`r`n"), (New-Object System.Text.UTF8Encoding $true))
@(
    "version  $Version",
    "commit   $(& git -C $repo rev-parse HEAD)",
    "built    $(Get-Date -Format 'yyyy-MM-dd HH:mm')",
    "pack     $packInfo"
) | Set-Content -LiteralPath (Join-Path $root 'BUILD-INFO.txt') -Encoding ascii

# 5. One zip (forward slashes in entry names: it unpacks on Linux too).
$zip = Join-Path $outDir "kunio-$Version.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($root, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $true)
Write-Output "Release: $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB); folder $root"
