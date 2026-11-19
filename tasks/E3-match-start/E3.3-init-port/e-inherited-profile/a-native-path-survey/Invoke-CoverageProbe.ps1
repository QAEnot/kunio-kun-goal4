param(
    [Parameter(Mandatory=$true)][string]$Mesen,
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-z0-9-]+$')][string]$Stem,
    [string]$Pattern = 'default',
    [string]$Script = '',          # Lua table body for the "script" pattern, e.g. '{100,"start"},{400,"down"}'
    [int]$Frames = 4000,
    [int]$Seed = 1,
    [switch]$NoStop,
    [string]$Rom = 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes'
)
# Runs probe_coverage.lua from power-on (no savestate) and writes research/traces/start-survey/<Stem>.{screens,pcs}.txt
# (private, git-ignored). Pinned Mesen build and ROM hash, as the other E3 probes.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../../../..')).Path
$mesenPath = (Resolve-Path -LiteralPath $Mesen).Path
$version = (Get-Item -LiteralPath $mesenPath).VersionInfo.ProductVersion
if ($version -ne '2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1') { throw "Unsupported Mesen build $version." }
$romPath = (Resolve-Path -LiteralPath $Rom).Path
$hash = (Get-FileHash -LiteralPath $romPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne '39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661') { throw 'Unsupported ROM hash.' }
$folder = Join-Path $root 'research/traces/start-survey'
New-Item -ItemType Directory -Force $folder | Out-Null
$out = Join-Path $folder $Stem
if (Test-Path -LiteralPath "$out.pcs.txt") { throw "$out.pcs.txt exists; choose a new stem." }
function LuaString([string]$Value) { return '[==[' + $Value.Replace('\','/') + ']==]' }
$wrapper = "$out.cov.lua"
$body = 'KUNIO_COV = {pattern=' + (LuaString $Pattern) + ', script={' + $Script + '}, seed=' + $Seed + ', stopAtKickoff=' + $(if ($NoStop) {'false'} else {'true'}) + ', frames=' + $Frames + ', output=' + (LuaString $out) + "}`n" +
    'dofile(' + (LuaString (Join-Path $PSScriptRoot 'probe_coverage.lua')) + ")`n"
[System.IO.File]::WriteAllText($wrapper, $body, [System.Text.UTF8Encoding]::new($false))
$arguments = @('--testRunner','--doNotSaveSettings','--timeout=900','--debug.scriptWindow.allowIoOsAccess=true', ('"' + $wrapper + '"'), ('"' + $romPath + '"'))
$p = Start-Process -FilePath $mesenPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait -RedirectStandardOutput "$out.cov.stdout" -RedirectStandardError "$out.cov.stderr"
if (!(Test-Path -LiteralPath "$out.pcs.txt")) { throw "No coverage written (exit $($p.ExitCode))." }
Write-Output "${Stem}: $((Get-Content "$out.pcs.txt").Count) PRG offsets; $(Get-Content "$out.screens.txt" | Select-Object -Last 1)"
