param(
    [Parameter(Mandatory=$true)][string]$Mesen,
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-z0-9-]+$')][string]$Scenario,
    [string]$Rom = 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes',
    [string]$Suffix = '',
    [int]$Screens = 0          # > 0: also dump the screen of every n-th frame into <scenario><suffix>.screens.txt
)
# E3.4: records research/traces/start/<scenario><suffix>.start.txt from power-on with the menu route of
# research/mesen/start_scenarios.lua. Outputs stay private (git-ignored).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$mesenPath = (Resolve-Path -LiteralPath $Mesen).Path
$romPath = (Resolve-Path -LiteralPath $(if ([System.IO.Path]::IsPathRooted($Rom)) { $Rom } else { Join-Path $root $Rom })).Path
$version = (Get-Item -LiteralPath $mesenPath).VersionInfo.ProductVersion
if ($version -ne '2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1') { throw "Unsupported Mesen build $version." }
$hash = (Get-FileHash -LiteralPath $romPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne '39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661') { throw 'Unsupported ROM hash.' }
$folder = Join-Path $root 'research/traces/start'
New-Item -ItemType Directory -Force $folder | Out-Null
$work = Join-Path $root 'artifacts/start'
New-Item -ItemType Directory -Force $work | Out-Null
function LuaString([string]$Value) { return '[==[' + $Value.Replace('\','/') + ']==]' }
$output = Join-Path $folder ($Scenario + $Suffix)
$wrapper = Join-Path $work ("start-$Scenario$Suffix.lua")
$script = 'KUNIO_START = {scenario=' + (LuaString $Scenario) + ', scenarios=' + (LuaString (Join-Path $root 'research/mesen/start_scenarios.lua')) +
    ', output=' + (LuaString $output) + ', screens=' + $Screens + "}`n" + 'dofile(' + (LuaString (Join-Path $root 'research/mesen/start_capture.lua')) + ")`n"
[System.IO.File]::WriteAllText($wrapper, $script, [System.Text.UTF8Encoding]::new($false))
$log = Join-Path $work ("start-$Scenario$Suffix.log")
Remove-Item -LiteralPath ($output + '.start.txt') -ErrorAction SilentlyContinue
$arguments = @('--testRunner','--doNotSaveSettings','--timeout=600',
    '--debug.scriptWindow.allowIoOsAccess=true', ('"' + $wrapper + '"'), ('"' + $romPath + '"'))
$process = Start-Process -FilePath $mesenPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait `
    -RedirectStandardOutput $log -RedirectStandardError ($log + '.stderr')
$meta = $output + '.meta.txt'
if (!(Test-Path -LiteralPath ($output + '.start.txt')) -or !(Select-String -LiteralPath $meta -Pattern '^stop_reason=first_match_step$' -Quiet)) {
    throw "Capture $Scenario failed (exit $($process.ExitCode)). Inspect $log"
}
Add-Content -LiteralPath $meta -Encoding UTF8 -Value "verified_rom_sha256=$hash`nmesen_product_version=$version"
$snapHash = (Get-FileHash -LiteralPath ($output + '.start.txt') -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Output "$Scenario$Suffix captured: $output.start.txt sha256=$snapHash"
