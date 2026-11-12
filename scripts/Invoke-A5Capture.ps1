param(
    [Parameter(Mandatory=$true)][string]$Mesen,
    [Parameter(Mandatory=$true)][string]$Savestate,
    [string]$Rom = 'research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes',
    [string[]]$Scenarios = @(),
    [ValidateRange(8,120)][int]$Frames = 32,
    [ValidatePattern('^[a-z0-9-]+$')][string]$CapturePrefix = 'a5',
    [switch]$AllowKickoff
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$mesenPath = (Resolve-Path -LiteralPath $Mesen).Path
$romPath = (Resolve-Path -LiteralPath $Rom).Path
$statePath = (Resolve-Path -LiteralPath $Savestate).Path
$version = (Get-Item -LiteralPath $mesenPath).VersionInfo.ProductVersion
if ($version -ne '2.1.1+137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1') {
    throw "Unsupported Mesen build $version; input workaround is version-specific."
}
$hash = (Get-FileHash -LiteralPath $romPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($hash -ne '39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661') { throw 'Unsupported ROM hash.' }
$stateHash = (Get-FileHash -LiteralPath $statePath -Algorithm SHA256).Hash.ToLowerInvariant()
$outputFolder = Join-Path $root 'research/traces'
$work = Join-Path $root 'artifacts/a5'
New-Item -ItemType Directory -Force $work, $outputFolder | Out-Null
function LuaString([string]$Value) {
    if ($Value.Contains(']==]')) { throw 'Unsupported Lua string delimiter in path.' }
    return '[==[' + $Value.Replace('\','/') + ']==]'
}
if ($Scenarios.Count -eq 0) {
    $Scenarios = foreach ($role in @('field','keeper')) {
        foreach ($gesture in @('idle','right','up-right','up','up-left','left','down-left','down','down-right','a','b','ab','right-twice')) {
            "$role-$gesture"
        }
    }
}
foreach ($scenario in $Scenarios) {
    if ($scenario -notmatch '^(field|keeper)-(idle|right|up-right|up|up-left|left|down-left|down|down-right|a|b|ab|right-twice|right-release|up-right-release)$') {
        throw "Unknown scenario: $scenario"
    }
    $stem = $CapturePrefix + '-' + $scenario + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8)
    $wrapper = Join-Path $work ($stem + '.lua')
    $script = 'KUNIO_A5 = {savestate=' + (LuaString $statePath) + ', scenario=' + (LuaString $scenario) +
        ', stem=' + (LuaString $stem) + ', outputFolder=' + (LuaString ($outputFolder + '/')) +
        ', frames=' + $Frames + ', allowKickoff=' + $AllowKickoff.IsPresent.ToString().ToLowerInvariant() +
        ', recorder=' + (LuaString (Join-Path $root 'research/mesen/capture.lua')) + "}`n" +
        'dofile(' + (LuaString (Join-Path $root 'research/mesen/a5_scenarios.lua')) + ")`n"
    [System.IO.File]::WriteAllText($wrapper, $script, [System.Text.UTF8Encoding]::new($false))
    $log = Join-Path $work ($stem + '.log')
    $arguments = @('--testRunner','--doNotSaveSettings','--timeout=600',
        '--debug.scriptWindow.allowIoOsAccess=true', ('"' + $wrapper + '"'), ('"' + $romPath + '"'))
    $process = Start-Process -FilePath $mesenPath -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait `
        -RedirectStandardOutput $log -RedirectStandardError ($log + '.stderr')
    $exitCode = $process.ExitCode
    $csv = Join-Path $outputFolder ($stem + '.csv')
    $meta = $csv + '.meta.txt'
    if ($exitCode -ne 0 -or !(Test-Path -LiteralPath $meta) -or
        !(Select-String -LiteralPath $meta -Pattern '^stop_reason=frame_window_limit$' -Quiet)) {
        throw "Capture $scenario failed (exit $exitCode). Inspect $log"
    }
    Add-Content -LiteralPath $meta -Encoding UTF8 -Value "verified_rom_sha256=$hash`nmesen_product_version=$version`nsavestate_sha256=$stateHash`ninput_method=setInput_pinned_build_workaround"
    Write-Output "$scenario captured: $csv"
}
