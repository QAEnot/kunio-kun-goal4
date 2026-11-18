param(
    [Parameter(Mandatory=$true)][string]$Mesen,
    [Parameter(Mandatory=$true)][int]$StartFrame,   # frame of a scout savestate (scout-<frame>.mss)
    [Parameter(Mandatory=$true)][ValidateRange(8,400)][int]$Frames,
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-z0-9-]+$')][string]$Scenario,
    [string]$Rom = 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes',
    [int]$Hold = 6,
    [int]$StartAt = 0,              # optional: first frame to record (play continues from the savestate until then)
    [int]$MenuTarget = -1           # optional: half-time menu cursor to select with real presses (b5_capture.lua)
)
# Records one event window from a b5_scout.lua savestate into research/traces/events/.
# See research/notes/MATCH_EVENTS.md. Outputs stay private (git-ignored).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$mesenPath = (Resolve-Path -LiteralPath $Mesen).Path
$romPath = (Resolve-Path -LiteralPath $Rom).Path
$version = (Get-Item -LiteralPath $mesenPath).VersionInfo.ProductVersion
if ($version -ne '2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1') { throw "Unsupported Mesen build $version." }
$hash = (Get-FileHash -LiteralPath $romPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne '39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661') { throw 'Unsupported ROM hash.' }
$folder = Join-Path $root 'research/traces/events'
$state = Join-Path $folder "scout-$StartFrame.mss"
$side = @{}
foreach ($line in Get-Content -LiteralPath (Join-Path $folder "scout-$StartFrame.txt")) {
    $k, $v = $line -split '=', 2; $side[$k] = $v
}
$work = Join-Path $root 'artifacts/b5'
New-Item -ItemType Directory -Force $work | Out-Null
function LuaString([string]$Value) { return '[==[' + $Value.Replace('\','/') + ']==]' }
$stem = "b5-$Scenario-" + [Guid]::NewGuid().ToString('N').Substring(0,8)
$wrapper = Join-Path $work ($stem + '.lua')
$script = 'KUNIO_B5C = {savestate=' + (LuaString $state) + ', step=' + $side.step + ', seed=' + $side.seed +
    ', mask0=' + $side.mask0 + ', mask1=' + $side.mask1 + ', hold=' + $Hold + ', frames=' + $Frames + ', startAt=' + $StartAt +
    $(if ($MenuTarget -ge 0) { ', menuTarget=' + $MenuTarget } else { '' }) +
    ', stem=' + (LuaString $stem) + ', scenario=' + (LuaString $Scenario) +
    ', outputFolder=' + (LuaString ($folder + '/')) +
    ', recorder=' + (LuaString (Join-Path $root 'research/mesen/capture.lua')) + "}`n" +
    'dofile(' + (LuaString (Join-Path $root 'research/mesen/b5_capture.lua')) + ")`n"
[System.IO.File]::WriteAllText($wrapper, $script, [System.Text.UTF8Encoding]::new($false))
$log = Join-Path $work ($stem + '.log')
$arguments = @('--testRunner','--doNotSaveSettings','--timeout=1200',
    '--debug.scriptWindow.allowIoOsAccess=true', ('"' + $wrapper + '"'), ('"' + $romPath + '"'))
$process = Start-Process -FilePath $mesenPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait `
    -RedirectStandardOutput $log -RedirectStandardError ($log + '.stderr')
$csv = Join-Path $folder ($stem + '.csv')
$meta = $csv + '.meta.txt'
if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $meta) -or
    !(Select-String -LiteralPath $meta -Pattern '^stop_reason=frame_window_limit$' -Quiet)) {
    throw "Capture $Scenario failed (exit $($process.ExitCode)). Inspect $log"
}
$stateHash = (Get-FileHash -LiteralPath $state -Algorithm SHA256).Hash.ToLowerInvariant()
Add-Content -LiteralPath $meta -Encoding UTF8 -Value ("verified_rom_sha256=$hash`nmesen_product_version=$version`nsavestate_sha256=$stateHash`n" +
    "input_method=b5_scout_lcg seed=$($side.seed) step=$($side.step) hold=$Hold menu_target=$MenuTarget")
Write-Output "$Scenario captured: $csv"
