param(
    [Parameter(Mandatory=$true)][string]$Mesen,
    [string]$Rom = 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes',
    [ValidateRange(16,120)][int]$Frames = 32,
    [string[]]$Scenarios = @()
)
# Private, explicitly RAM-configured mode experiments. Never modifies the ROM.
# See E3.1.b MATCH_OPTIONS.md and this task's NOTES.md for evidence and limits.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$mesenPath = (Resolve-Path -LiteralPath $Mesen).Path
$romPath = (Resolve-Path -LiteralPath $Rom).Path
$version = (Get-Item -LiteralPath $mesenPath).VersionInfo.ProductVersion
if ($version -ne '2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1') { throw "Unsupported Mesen build $version." }
$hash = (Get-FileHash -LiteralPath $romPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne '39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661') { throw 'Unsupported ROM hash.' }
$folder = Join-Path $root 'research/traces/modes'
$work = Join-Path $root 'artifacts/b6'
New-Item -ItemType Directory -Force $folder, $work | Out-Null
function LuaString([string]$Value) {
    if ($Value.Contains(']==]')) { throw 'Unsupported Lua delimiter in path.' }
    return '[==[' + $Value.Replace('\','/') + ']==]'
}
function RunMesen([string]$ScriptPath, [string]$LogPath) {
    $arguments = @('--testRunner','--doNotSaveSettings','--timeout=120',
        '--debug.scriptWindow.allowIoOsAccess=true', ('"' + $ScriptPath + '"'), ('"' + $romPath + '"'))
    $process = Start-Process -FilePath $mesenPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait `
        -RedirectStandardOutput $LogPath -RedirectStandardError ($LogPath + '.stderr')
    if ($process.ExitCode -ne 0) { throw "Mesen exited $($process.ExitCode). Inspect $LogPath" }
}
# Decimal values, including team CPU flags; IDs masked by the game to low nibble.
# Weather = $0494 (rain low, wind high); flags = $0495 (packed weather options).
$matrix = @(
    @{name='cpu-dry';       mode=129;players=1;team0=0; team1=139;weather=0; flags=0;ground=0},
    @{name='coop-rain';     mode=129;players=2;team0=9; team1=142;weather=17;flags=1;ground=16},
    @{name='versus-wet';    mode=65; players=2;team0=13;team1=7;  weather=34;flags=2;ground=65},
    @{name='series-rain';   mode=33; players=1;team0=1; team1=130;weather=51;flags=0;ground=80},
    @{name='family10-wind'; mode=17; players=1;team0=3; team1=132;weather=68;flags=1;ground=1},
    @{name='family00-ground2';mode=1;players=2;team0=5; team1=134;weather=16;flags=2;ground=2}
)
if ($Scenarios.Count -gt 0) {
    foreach ($name in $Scenarios) {
        if ($name -notin $matrix.name) { throw "Unknown B6 scenario: $name" }
    }
    $matrix = @($matrix | Where-Object { $_.name -in $Scenarios })
}
$run = [Guid]::NewGuid().ToString('N').Substring(0,8)
$state = Join-Path $folder "b6-pre-init-$run.mss"
$prepareLog = Join-Path $work "prepare-$run.txt"
$prepare = Join-Path $work "prepare-$run.lua"
$lua = 'KUNIO_B6_PREPARE={savestate=' + (LuaString $state) + ',log=' + (LuaString $prepareLog) + "}`n" +
    'dofile(' + (LuaString (Join-Path $root 'research/mesen/b6_prepare.lua')) + ")`n"
[IO.File]::WriteAllText($prepare, $lua, [Text.UTF8Encoding]::new($false))
RunMesen $prepare (Join-Path $work "prepare-$run.log")
if (!(Test-Path -LiteralPath $state) -or !(Select-String -LiteralPath $prepareLog -Pattern '^pc=05:BB47$' -Quiet)) {
    throw "Pre-initialization state was not verified. Inspect $prepareLog"
}
$stateHash = (Get-FileHash -LiteralPath $state -Algorithm SHA256).Hash.ToLowerInvariant()
foreach ($c in $matrix) {
    $stem = "b6-$($c.name)-$run"
    $wrapper = Join-Path $work ($stem + '.lua')
    $lua = 'KUNIO_B6={savestate=' + (LuaString $state) + ',outputFolder=' + (LuaString ($folder + '/')) +
        ',stem=' + (LuaString $stem) + ',scenario=' + (LuaString $c.name) + ',recorder=' +
        (LuaString (Join-Path $root 'research/mesen/capture.lua')) + ",frames=$Frames,seed=12345," +
        "mode=$($c.mode),players=$($c.players),team0=$($c.team0),team1=$($c.team1)," +
        "weather=$($c.weather),wind=$($c.flags),ground=$($c.ground)}`n" +
        'dofile(' + (LuaString (Join-Path $root 'research/mesen/b6_capture.lua')) + ")`n"
    [IO.File]::WriteAllText($wrapper, $lua, [Text.UTF8Encoding]::new($false))
    RunMesen $wrapper (Join-Path $work ($stem + '.log'))
    $csv = Join-Path $folder ($stem + '.csv')
    $meta = $csv + '.meta.txt'
    if (!(Test-Path -LiteralPath $meta) -or !(Select-String -LiteralPath $meta -Pattern '^stop_reason=frame_window_limit$' -Quiet)) {
        throw "Incomplete capture $($c.name); inspect $work/$stem.log"
    }
    $observed = @{}
    foreach ($line in Get-Content -LiteralPath (Join-Path $folder ($stem + '.configuration.txt'))) {
        $k, $v = $line -split '=', 2; $observed[$k] = $v
    }
    foreach ($pair in @(@('0057',$c.mode),@('005D',$c.players),@('0494',$c.weather),@('0495',$c.flags),@('05FB',$c.ground))) {
        if ([string]$observed["observed_$($pair[0])"] -ne [string]$pair[1]) { throw "Option $($pair[0]) changed in $stem" }
    }
    if ((([int]$observed.observed_052C -band 15) -ne ($c.team0 -band 15)) -or
        (([int]$observed.observed_052D -band 15) -ne ($c.team1 -band 15))) { throw "Team pair changed in $stem" }
    Add-Content -LiteralPath $meta -Encoding UTF8 -Value ("verified_rom_sha256=$hash`nmesen_product_version=$version`nsavestate_sha256=$stateHash`n" +
        "input_method=pre_init_savestate_option_intervention`nconfiguration=$stem.configuration.txt")
    Write-Output "$($c.name) captured: $csv"
}
