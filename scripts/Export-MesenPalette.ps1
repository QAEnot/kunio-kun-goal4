param(
    [Parameter(Mandatory=$true)][string]$Mesen,
    [string]$Savestate = 'research/traces/events/scout-10108.mss',
    [string]$Rom = 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes'
)
# Measures Mesen's display colour of every NES colour index (research/mesen/palette_dump.lua) and writes
# artifacts/palette/mesen.pal (192 bytes, 64 x RGB) for the classic pack (Kunio.PackBuilder --palette).
# The output is private (artifacts/ is git-ignored).
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$mesenPath = (Resolve-Path -LiteralPath $Mesen).Path
$version = (Get-Item -LiteralPath $mesenPath).VersionInfo.ProductVersion
if ($version -ne '2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1') { throw "Unsupported Mesen build $version." }
$romPath = (Resolve-Path -LiteralPath $Rom).Path
$statePath = (Resolve-Path -LiteralPath $Savestate).Path
$work = Join-Path $root 'artifacts/palette'
New-Item -ItemType Directory -Force $work | Out-Null
$text = Join-Path $work 'mesen-palette.txt'
Remove-Item -LiteralPath $text -ErrorAction SilentlyContinue
function LuaString([string]$Value) { return '[==[' + $Value.Replace('\','/') + ']==]' }
$wrapper = Join-Path $work 'palette.lua'
$script = 'KUNIO_PAL = {savestate=' + (LuaString $statePath) + ', output=' + (LuaString $text) + "}`n" +
    'dofile(' + (LuaString (Join-Path $root 'research/mesen/palette_dump.lua')) + ")`n"
[System.IO.File]::WriteAllText($wrapper, $script, [System.Text.UTF8Encoding]::new($false))
$log = Join-Path $work 'palette.log'
$arguments = @('--testRunner','--doNotSaveSettings','--timeout=120',
    '--debug.scriptWindow.allowIoOsAccess=true', ('"' + $wrapper + '"'), ('"' + $romPath + '"'))
$process = Start-Process -FilePath $mesenPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait `
    -RedirectStandardOutput $log -RedirectStandardError ($log + '.stderr')
if (!(Test-Path -LiteralPath $text)) { throw "No palette written (exit $($process.ExitCode)). Inspect $log" }
$lines = Get-Content -LiteralPath $text
if ($lines.Count -ne 64) { throw "Expected 64 colours, got $($lines.Count)." }
$bytes = New-Object byte[] 192
for ($i = 0; $i -lt 64; $i++) {
    $f = $lines[$i] -split ' '
    if ([Convert]::ToInt32($f[0], 16) -ne $i) { throw "Line $i is for index $($f[0])." }
    if ([int]$f[2] -ne 61440) { throw "Index $($f[0]) covered $($f[2]) of 61440 pixels; the measurement is not clean." }
    $rgb = [Convert]::ToInt32($f[1], 16)
    $bytes[3*$i] = ($rgb -shr 16) -band 255; $bytes[3*$i+1] = ($rgb -shr 8) -band 255; $bytes[3*$i+2] = $rgb -band 255
}
$pal = Join-Path $work 'mesen.pal'
[System.IO.File]::WriteAllBytes($pal, $bytes)
$hash = (Get-FileHash -LiteralPath $pal -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Output "Mesen palette written to $pal (sha256 $hash)"
