param(
    [string]$Rom = 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes',
    [string]$Pack = '',
    [string]$Capture = '',
    [int]$Skip = 450,
    [switch]$Play,             # E4.8: the game from power-on (title) instead of a capture; -Skip steps first, with -Autoplay random pads
    [switch]$Autoplay,
    [switch]$SameTeam,         # E20.d: with -Play, a match of the new menus of team 0 against itself (computer sides): two kits
    [ValidateSet('', 'classic', 'wide', 'fill')][string]$Screen = '',  # E11.e, E19.g: the screen format instead of the saved setting
    [string]$Window = '',      # E19.i: with -Screen fill, one window size (e.g. 5120x1440) instead of the three-size resize check
    [switch]$Perf,             # E11.f: 60 s from power-on with autoplay; fails when a host frame's work exceeds 8 ms
    [switch]$Flow,             # E14.g: a whole game through the new menus (1 against CPU, random pads), sped up (--fixed-fps 15)
    [string]$Shots = '',       # E18.b: with the flow, a PNG of every screen visited (and the locker room's sub-screens) into this folder
    [switch]$Netplay           # E30.o: the netplay smoke (--smoke-netplay) with an empty temp --mods folder (the room's mod); -Shots: its PNGs
)
# Builds the Godot client and runs its headless smoke test (RomPicker): the game data loads (the content pack with
# -Pack, else the ROM), the software PPU renders a frame, the clock and the settings store self-check. With -Capture
# <file.start.txt> the match scene then runs 3 s from that capture (and the input check), after -Skip logic steps run
# without display with the test input generator (default 450: past the first kickoff setup, which draws the field
# and fades the palette in; a capture state has no VRAM or palette).
# With a pack palette the last frame must show a picture (> 10000 non-black pixels, >= 8 colours). Exit 0 = pass.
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
if ($Capture -ne '') { $source += @('--smoke-capture', (Resolve-Path -LiteralPath $Capture).Path, '--smoke-input', '--smoke-skip', "$Skip") }
elseif ($Play) { $source += @('--smoke-play', '--smoke-skip', "$Skip"); if ($Autoplay) { $source += '--smoke-autoplay' }; if ($SameTeam) { $source += '--smoke-same-team' } }
if ($Perf) { $Play = $true; $Autoplay = $true; $source = @($source | Where-Object { $_ -ne '--smoke-play' }); $source += @('--smoke-play', '--smoke-skip', '1', '--smoke-autoplay', '--smoke-seconds', '60', '--smoke-perf') }
if ($Screen -ne '') { $source += @('--smoke-screen', $Screen) }
# E19.g: headless has no window to resize: the fill match takes these window sizes, one a second (canvases 480x270, 854x240, 427x342).
if ($Screen -eq 'fill') { $source += @('--smoke-window', $(if ($Window -ne '') { $Window } else { '1920x1080,5120x1440,1280x1024' })) }
$engine = @()
$netMods = $null
if ($Netplay) {
    # E30.o: NetSmoke writes its mod into the empty folder, so the host offers it and the bot "modless" downloads it.
    $netMods = Join-Path ([System.IO.Path]::GetTempPath()) ('kunio-smoke-netplay-mods-' + [guid]::NewGuid().ToString('N'))
    $null = New-Item -ItemType Directory -Path $netMods
    $source += @('--smoke-netplay', '--mods', $netMods)
    if ($Shots -ne '') { $null = New-Item -ItemType Directory -Force -Path $Shots; $env:KUNIO_SCREENSHOTS = (Resolve-Path -LiteralPath $Shots).Path }
}
elseif ($Shots -ne '') {
    $Flow = $true
    $null = New-Item -ItemType Directory -Force -Path $Shots
    $env:KUNIO_SCREENSHOTS = (Resolve-Path -LiteralPath $Shots).Path
    $source += '--smoke-shots'
}
if ($Flow) { $source += '--smoke-flow'; $engine = @('--fixed-fps', '15') }   # 4 console frames a Godot frame, as fast as it runs
& dotnet build (Join-Path $KunioGodotProject 'Kunio.Client.csproj') --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Client build failed.' }
# The first headless run imports the project (creates godot/.godot); it is harmless to repeat. A fresh worktree's
# first import has been seen to hang once, hence the timeout.
$importLog = Join-Path ([System.IO.Path]::GetTempPath()) 'kunio-godot-import.log'
# E25.v: the smoke runs in the developer's user folder; its log goes to a temp file so that Godot's last 5 logs stay the games'.
$smokeLog = Join-Path ([System.IO.Path]::GetTempPath()) 'kunio-godot-smoke.log'
$import = Start-Process -FilePath $KunioGodot -ArgumentList @('--headless', '--log-file', $smokeLog, '--path', $KunioGodotProject, '--import') -NoNewWindow -PassThru -RedirectStandardOutput $importLog -RedirectStandardError "$importLog.err"
if (-not $import.WaitForExit(180000)) { $import.Kill(); Write-Warning 'Godot import timed out after 3 minutes.' }
$output = & $KunioGodot --headless --log-file $smokeLog --path $KunioGodotProject @engine -- @source 2>&1
$exit = $LASTEXITCODE
if ($netMods) { Remove-Item -LiteralPath $netMods -Recurse -Force -ErrorAction SilentlyContinue }
$output | Where-Object { $_ -match 'KUNIO SMOKE|KUNIO PERF|KUNIO FLOW|^Match kits' } | Write-Output
if ($exit -ne 0) { throw "Godot smoke test failed (exit $exit)." }
if ($Netplay -and -not ($output | Where-Object { $_ -match 'KUNIO SMOKE NETPLAY hashes-equal' })) { throw 'The netplay smoke did not pass.' }
$ppu = $output | Where-Object { $_ -match 'KUNIO SMOKE PPU nonblack=(\d+) colours=(\d+)' } | Select-Object -Last 1
if (($Capture -ne '' -or $Play) -and $ppu -and $Skip -gt 0) {
    $null = "$ppu" -match 'nonblack=(\d+) colours=(\d+)'
    $minColours = if ($Play) { 4 } else { 8 }                 # title and menus use fewer colours than a match frame
    if ([int]$Matches[1] -le 10000 -or [int]$Matches[2] -lt $minColours) { throw "The match frame shows no picture: $ppu" }
    if ($Screen -eq 'wide' -and "$ppu" -notmatch 'size=416x234') { throw "The 16:9 frame is not 416x234: $ppu" }
    if ($Screen -eq 'fill' -and $Window -eq '') {
        # E19.g: the canvas follows the --smoke-window sizes: three canvases, the last one in the final frame.
        $canvases = @($output | Where-Object { $_ -match 'KUNIO SMOKE CANVAS (\d+x\d+)' } | ForEach-Object { "$_" -replace '.*CANVAS ', '' })
        if (($canvases -join ',') -ne '480x270,854x240,427x342' -or "$ppu" -notmatch 'size=427x342') { throw "The fill canvas did not follow the window: $($canvases -join ',') / $ppu" }
        Write-Output "Fill canvases: $($canvases -join ', ')"
    }
}
if ($Flow -and -not ($output | Where-Object { $_ -match 'KUNIO SMOKE FLOW ok' })) { throw 'The whole-game flow did not reach the results.' }
if ($Perf) {
    $perfLine = $output | Where-Object { $_ -match 'KUNIO SMOKE PERF' } | Select-Object -Last 1
    if (-not $perfLine -or "$perfLine" -notmatch 'over8ms=0 ') { throw "Host frames over 8 ms: $perfLine" }
    if (-not ($output | Where-Object { $_ -match 'KUNIO SMOKE WORKER OK' })) { throw 'The step worker self-check did not pass.' }
    if ($Screen -eq 'classic' -and "$ppu" -notmatch 'size=256x240') { throw "The 4:3 frame is not 256x240: $ppu" }
}
