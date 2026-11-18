param(
    [Parameter(Mandatory=$true)][string]$Mesen,
    [Parameter(Mandatory=$true)][string]$Savestate,          # e.g. research/traces/events/scout-10108.mss
    [Parameter(Mandatory=$true)][int[]]$Frames,              # frames after loading (>= 2) to dump
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-z0-9-]+$')][string]$Name,
    [string]$Rom = 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes'
)
# Dumps PPU state, register accesses and the screen of chosen frames (research/mesen/ppu_dump.lua)
# into research/traces/ppu/. Outputs stay private (git-ignored): they contain ROM-derived graphics.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$mesenPath = (Resolve-Path -LiteralPath $Mesen).Path
$romPath = (Resolve-Path -LiteralPath $Rom).Path
$statePath = (Resolve-Path -LiteralPath $Savestate).Path
$version = (Get-Item -LiteralPath $mesenPath).VersionInfo.ProductVersion
if ($version -ne '2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1') { throw "Unsupported Mesen build $version." }
$hash = (Get-FileHash -LiteralPath $romPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne '39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661') { throw 'Unsupported ROM hash.' }
if ($Frames | Where-Object { $_ -lt 2 }) { throw 'Frames must be >= 2 (the state is taken at the end of the previous frame).' }
$folder = Join-Path $root 'research/traces/ppu'
New-Item -ItemType Directory -Force $folder | Out-Null
$work = Join-Path $root 'artifacts/ppu'
New-Item -ItemType Directory -Force $work | Out-Null
function LuaString([string]$Value) { return '[==[' + $Value.Replace('\','/') + ']==]' }
$wrapper = Join-Path $work ($Name + '.lua')
$script = 'KUNIO_PPU = {savestate=' + (LuaString $statePath) + ', frames={' + ($Frames -join ',') + '}, output=' +
    (LuaString (Join-Path $folder $Name)) + "}`n" + 'dofile(' + (LuaString (Join-Path $root 'research/mesen/ppu_dump.lua')) + ")`n"
[System.IO.File]::WriteAllText($wrapper, $script, [System.Text.UTF8Encoding]::new($false))
$log = Join-Path $work ($Name + '.log')
$arguments = @('--testRunner','--doNotSaveSettings','--timeout=600',
    '--debug.scriptWindow.allowIoOsAccess=true', ('"' + $wrapper + '"'), ('"' + $romPath + '"'))
$process = Start-Process -FilePath $mesenPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait `
    -RedirectStandardOutput $log -RedirectStandardError ($log + '.stderr')
foreach ($n in $Frames) {
    $file = Join-Path $folder "$Name-f$n.txt"
    if (!(Test-Path -LiteralPath $file) -or !(Select-String -LiteralPath $file -Pattern '^end$' -Quiet)) {
        throw "Frame $n missing or incomplete (exit $($process.ExitCode)). Inspect $log"
    }
}
$stateHash = (Get-FileHash -LiteralPath $statePath -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath (Join-Path $folder "$Name.meta.txt") -Encoding UTF8 -Value (
    "verified_rom_sha256=$hash`nmesen_product_version=$version`nsavestate=$Savestate`nsavestate_sha256=$stateHash`nframes=$($Frames -join ',')")
Write-Output "$Name dumped: $($Frames.Count) frames in $folder"
