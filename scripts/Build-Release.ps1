# E10.b: builds the release archive: the Windows game and content editor, the dedicated server (Windows x64 and Linux x64), the
# classic content pack and the Russian instructions, in one zip (docs/BUILD.md; developer's rule 2026-12-10, docs/DECISIONS.md).
#   ./scripts/Build-Release.ps1 [-Version 20261210-abc1234] [-Out artifacts/release] [-KeepPack] [-Mods <folder>]
#   ./scripts/Build-Release.ps1 -ManifestsOnly <unpacked release folder>    (E30.f: only (re)write the components' manifests)
# The content pack is rebuilt from the ROMs in research/roms (both ROMs needed; with -KeepPack, or without the ROMs, the current
# artifacts/packs/classic is used). A rebuilt pack that differs replaces artifacts/packs/classic (the old one is kept as
# classic.old-<date>). The archive holds ROM-derived data (packs/classic): the developer strips what may be a legal problem before
# sharing it (the archive's README lists it). Works from the main checkout or a worktree (git-ignored inputs come from the main one).
param(
    [string]$Version = '',
    [string]$Out = 'artifacts/release',
    [switch]$KeepPack,
    [string]$Mods = '',
    [string]$SigningKey = '',
    [string]$ManifestsOnly = ''
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Use-Godot.ps1')                                 # $KunioGodot, the workspace dotnet on PATH
. (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
$repo = Split-Path $PSScriptRoot -Parent

# E30.f: every component gets its manifest (docs/UPDATES.md section 3), written by tools/Kunio.ReleaseManifest with this build's game,
# protocol and simulation versions: game/manifest.json (client: game/ without packs, mods and the editor's two files; with
# Kunio.Updater.exe, E30.i),
# game/manifest.editor.json (KunioEditor.exe and .pck; the exe is the client's bytes), server/manifest.server-windows-x64.json
# and server/manifest.server-linux-x64.json (the executable, its start script, server.default.conf, DEPLOY.md; never packs, key.txt
# or server.conf). E30.v: server.conf is the operator's (edited, also by 'update ..'), so the manifests hold the untouched
# server.default.conf; run-server.cmd/.sh create server.conf from it when there is none (a server downloaded into versions/<v>/).
function Write-Manifests([string]$release) {
    if ($SigningKey) {
        $keyPath = (Resolve-Path -LiteralPath $SigningKey).Path
        if ($keyPath.StartsWith([IO.Path]::GetFullPath($release).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw 'The signing key must be outside the release.'
        }
    }
    $tool = @('run', '--project', (Join-Path $repo 'tools/Kunio.ReleaseManifest'), '-c', 'Release', '--')
    & dotnet @tool versions | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'tools/Kunio.ReleaseManifest failed to build.' }
    $tool = @('run', '--no-build', '--project', (Join-Path $repo 'tools/Kunio.ReleaseManifest'), '-c', 'Release', '--')
    $game = Join-Path $release 'game'
    if (Test-Path -LiteralPath (Join-Path $game 'KunioTeamEditor.exe')) {
        throw 'Legacy two-editor layout detected. Use the original release script for older archives.'
    }
    $server = Join-Path $release 'server'
    $shared = @('server.default.conf', 'DEPLOY.md')
    $default = Join-Path $server 'server.default.conf'                     # -ManifestsOnly on a release built before E30.v
    if (-not (Test-Path -LiteralPath $default)) {
        Copy-Item -LiteralPath (Join-Path $repo 'deploy/server.conf') -Destination $default
        Write-Warning "$default was missing: written from this checkout's deploy/server.conf."
    }
    $win = @(Get-ChildItem -LiteralPath $server -File -Filter 'Kunio.Game.Server*' | Where-Object { $_.Name -notlike 'manifest*' } | ForEach-Object Name)
    $linux = @(Get-ChildItem -LiteralPath (Join-Path $server 'linux') -File | ForEach-Object { 'linux/' + $_.Name })
    $runs = @(
        @($game, 'client', 'windows-x64', 'Kunio.exe', @(), @('packs', 'mods', 'KunioEditor.exe', 'KunioEditor.pck')),
        @($game, 'editor', 'windows-x64', 'KunioEditor.exe', @('KunioEditor.exe', 'KunioEditor.pck'), @()),
        @($server, 'server-windows-x64', 'windows-x64', 'Kunio.Game.Server.exe', ($win + 'run-server.cmd' + $shared), @()),
        @($server, 'server-linux-x64', 'linux-x64', 'linux/Kunio.Game.Server', ($linux + 'run-server.sh' + $shared), @())
    )
    foreach ($r in $runs) {
        $a = @('write', $r[0], '--component', $r[1], '--platform', $r[2], '--entry', $r[3])
        foreach ($f in $r[4]) { $a += @('--file', $f) }
        foreach ($x in $r[5]) { $a += @('--exclude', $x) }
        if ($SigningKey) { $a += @('--sign-key', $keyPath) }
        & dotnet @tool @a
        if ($LASTEXITCODE -ne 0) { throw "Manifest of $($r[1]) failed." }
    }
}
if ($ManifestsOnly -ne '') {                                                # the versions are this checkout's: warn on another commit
    $release = (Resolve-Path -LiteralPath $ManifestsOnly).Path
    $info = Join-Path $release 'BUILD-INFO.txt'
    $built = if (Test-Path -LiteralPath $info) { (Get-Content -LiteralPath $info | Where-Object { $_ -like 'commit *' }) -replace '^commit\s+', '' } else { '' }
    $head = (& git -C $repo rev-parse HEAD).Trim()
    if ($built -ne $head) { Write-Warning "The release was built from '$built', this checkout is ${head}: the manifests get this checkout's versions." }
    Write-Manifests $release
    return
}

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
$checkedPack = & dotnet run --project (Join-Path $repo 'tools/Kunio.PackBuilder') -c Release -- --check $pack
if ($LASTEXITCODE -ne 0 -or !$checkedPack) { throw 'Content pack verification failed.' }
$packInfo = $checkedPack | Select-Object -First 1

# 2. The game and the content editor (Godot export; the editor is the same build under its own name).
& (Join-Path $PSScriptRoot 'Export-Client.ps1') -Out $root -Version 'game' -NoZip | Out-Null
$game = Join-Path $root 'game'
Move-Item -LiteralPath (Join-Path $root 'kunio-game') -Destination $game
# The standalone export's preview instructions say the pack is missing. This zip has its own README and both packs.
Remove-Item -LiteralPath (Join-Path $game 'README.txt')
Copy-Item -LiteralPath $pack -Destination (Join-Path $game 'packs/classic') -Recurse
Remove-Item -LiteralPath (Join-Path $root 'export.log') -ErrorAction SilentlyContinue
# Release audio comes from the classic pack. Never import a local music library.
$music = 'T358 only'
if (!(Test-Path -LiteralPath (Join-Path $pack 'audio/t358-music.bin') -PathType Leaf)) { throw 'T358 music missing.' }
New-Item -ItemType Directory -Force -Path (Join-Path $game 'mods') | Out-Null
if ($Mods -ne '') { Get-ChildItem -LiteralPath $Mods -Directory | Copy-Item -Destination (Join-Path $game 'mods') -Recurse }

# 2b. E30.i: Kunio.Updater.exe next to Kunio.exe (one self-contained, trimmed file; part of the client's manifest): it installs a
# downloaded version side by side and restarts the game in it (docs/UPDATES.md section 7).
$updaterDir = Join-Path $outDir 'updater-win-x64'
& dotnet publish (Join-Path $repo 'src/Kunio.Updater/Kunio.Updater.csproj') -c Release -r win-x64 -o $updaterDir --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Updater publish failed.' }
Copy-Item -LiteralPath (Join-Path $updaterDir 'Kunio.Updater.exe') -Destination $game
Remove-Item -LiteralPath $updaterDir -Recurse -Force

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
Copy-Item -LiteralPath (Join-Path $repo 'deploy/server.conf') -Destination $server                    # the operator's, no manifest
Copy-Item -LiteralPath (Join-Path $repo 'deploy/server.conf') -Destination (Join-Path $server 'server.default.conf')   # E30.v
Copy-Item -LiteralPath (Join-Path $repo 'deploy/README.md') -Destination (Join-Path $server 'DEPLOY.md')
foreach ($f in @('run-server.cmd', 'run-server.sh')) {
    $text = [System.IO.File]::ReadAllText((Join-Path $repo "deploy/release/$f"))
    if ($f.EndsWith('.sh')) { $text = $text -replace "`r`n", "`n" } else { $text = $text -replace "(?<!`r)`n", "`r`n" }
    [System.IO.File]::WriteAllText((Join-Path $server $f), $text, $utf8)
}

# 3b. The components' manifests (E30.f, see Write-Manifests).
Write-Manifests $root
$versions = (& dotnet run --no-build --project (Join-Path $repo 'tools/Kunio.ReleaseManifest') -c Release -- versions) -join ', '

if ($LASTEXITCODE -ne 0 -or !$versions) { throw 'Reading release versions failed.' }

# 4. Instructions and build info.
$readme = [System.IO.File]::ReadAllText((Join-Path $repo 'deploy/release/README.ru.txt'), [System.Text.Encoding]::UTF8)
$gameManifest = Get-Content -LiteralPath (Join-Path $game 'manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$gameVersion = $gameManifest.version
$readme = $readme.Replace('{GAME_VERSION}', $gameVersion).Replace('{PROTOCOL}', [string]$gameManifest.protocol).Replace('{SIMULATION}', [string]$gameManifest.simulation)
$readme = $readme.Replace('{VERSION}', $Version).Replace('{COMMIT}', $commit).Replace('{PACK}', "$packInfo")
[System.IO.File]::WriteAllText((Join-Path $root 'README.txt'), ($readme -replace "(?<!`r)`n", "`r`n"), (New-Object System.Text.UTF8Encoding $true))
foreach ($guide in @('SKILLS.ru.md', 'CUSTOM_SKILLS.ru.md', 'ART_EDITOR.ru.md', 'REFEREE.ru.md', 'MEDNAFEN.ru.md')) {
    Copy-Item -LiteralPath (Join-Path $repo "docs/$guide") -Destination $root
}
# Keep the paths used in REFEREE.ru.md. Only ship the runtime files, outside the four component manifests.
$obs = Join-Path $root 'scripts/obs'
New-Item -ItemType Directory -Force -Path $obs | Out-Null
foreach ($file in @('referee.py', 'overlay.html', 'export.py')) {
    Copy-Item -LiteralPath (Join-Path $repo "scripts/obs/$file") -Destination $obs
}
@(
    "version  $Version",
    "commit   $(& git -C $repo rev-parse HEAD)",
    "built    $(Get-Date -Format 'yyyy-MM-dd HH:mm')",
    "pack     $packInfo",
    "music    $music",
    "versions $versions"
) | Set-Content -LiteralPath (Join-Path $root 'BUILD-INFO.txt') -Encoding ascii

$external = Get-ChildItem -LiteralPath $root -File -Recurse | Where-Object {
    $_.Extension -in '.nsf','.nsfe','.m3u','.m3u8','.ogg','.mp3','.flac','.wav' -or $_.Name -eq 'tracks.json'
} | Select-Object -First 1
if ($external) { throw "External audio in release: $($external.FullName)" }

# 5. One zip (forward slashes in entry names: it unpacks on Linux too).
$zip = Join-Path $outDir "kunio-$Version.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($root, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $true)
Write-Output "Release: $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB); folder $root"
