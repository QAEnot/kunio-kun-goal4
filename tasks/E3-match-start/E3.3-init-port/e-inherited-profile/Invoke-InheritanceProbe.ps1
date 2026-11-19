param(
    [string]$Mesen = 'E:/kunio-kun/artifacts/a5/mesen/Mesen.exe',
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9-]+$')][string]$Stem,
    [ValidateSet('inheritance', 'counter')][string]$Kind = 'inheritance'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../../../')).Path
$rom = Join-Path $root 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes'
$hash = (Get-FileHash -LiteralPath $rom -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne '39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661') { throw 'Unsupported ROM.' }
$exe = (Resolve-Path -LiteralPath $Mesen).Path
$version = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
if ($version -ne '2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1') { throw 'Unsupported Mesen version.' }
$settingsPath = Join-Path (Split-Path $exe -Parent) 'settings.json'
$settings = Get-Content -Raw -LiteralPath $settingsPath | ConvertFrom-Json
if ($settings.Nes.RamPowerOnState -ne 'AllZeros') { throw 'Requires AllZeros power-on RAM.' }
$settingsHash = (Get-FileHash -LiteralPath $settingsPath -Algorithm SHA256).Hash
$folder = Join-Path $root 'research/traces/start-survey'
New-Item -ItemType Directory -Force $folder | Out-Null
$base = Join-Path $folder $Stem
if (Test-Path -LiteralPath ($base + '.lua')) { throw 'Use a fresh stem; evidence is never overwritten.' }
function LuaString([string]$s) {
    if ($s.Contains(']==]')) { throw 'Unsupported Lua delimiter.' }
    return '[==[' + $s.Replace('\', '/') + ']==]'
}
$probeName = if ($Kind -eq 'counter') { 'probe_counter.lua' } else { 'probe_inheritance.lua' }
$shared = Join-Path $root 'tasks/E3-match-start/E3.1-survey/a-init-chain/probe_start.lua'
$script = 'KUNIO_START_PROBE={folder=' + (LuaString ($folder + '/')) + ',stem=' + (LuaString $Stem) + "}`n" +
    'dofile(' + (LuaString (Join-Path $PSScriptRoot $probeName)) + ")`n" +
    'dofile(' + (LuaString $shared) + ")`n"
$wrapper = $base + '.lua'
[IO.File]::WriteAllText($wrapper, $script, [Text.UTF8Encoding]::new($false))
$arguments = @('--testRunner', '--doNotSaveSettings', '--timeout=600', '--debug.scriptWindow.allowIoOsAccess=true',
    ('"' + $wrapper + '"'), ('"' + $rom + '"'))
$p = Start-Process -FilePath $exe -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait `
    -RedirectStandardOutput ($base + '.stdout') -RedirectStandardError ($base + '.stderr')
if ($p.ExitCode -ne 0) { throw "Probe failed: $($p.ExitCode). Inspect $base.stderr" }
if (!(Select-String -LiteralPath ($base + '.boundaries.txt') -Pattern '^boundary=first-kickoff-entry$' -Quiet)) {
    throw 'No first-kickoff boundary.'
}
if ($settingsHash -ne (Get-FileHash -LiteralPath $settingsPath -Algorithm SHA256).Hash) { throw 'Settings changed during probe.' }
"rom_sha256=$hash`nmesen_product_version=$version`nsettings_sha256=$settingsHash`nkind=$Kind`nnes_ram_power_on=AllZeros`ninput_method=power_on_A_Start_8_of_120_frames`nram_interventions=none" |
    Set-Content -LiteralPath ($base + '.meta.txt') -Encoding UTF8
Write-Output "Verified $Kind probe: $base"
