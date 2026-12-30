# Windows headless release checks. No external peers or changes to the player's profile.
# Run scripts/Test-GodotClient.ps1 first to build and import this checkout.
[CmdletBinding()]
param(
    [ValidateRange(1,600)][int]$Seconds = 30,
    [switch]$TwoProcessors,
    [ValidateSet('All','Flow','Network','Local')][string]$Suite = 'All'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Use-Godot.ps1')
. (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
$pack = Join-Path $KunioMainCheckout 'artifacts/packs/classic'
$engine = $KunioGodot -replace '_console\.exe$', '.exe'
if (-not (Test-Path -LiteralPath (Join-Path $pack 'manifest.json'))) { throw 'Local classic pack required.' }
if (-not (Test-Path -LiteralPath $engine)) { throw 'Local Godot editor required.' }
$directory = Join-Path ([IO.Path]::GetTempPath()) ('kunio-stability-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $directory
Write-Output "Run directory $directory"

function Assert-KunioStabilityLog {
    param([string]$Name, [string]$Log, [string[]]$Lines, [int]$ExitCode, [string]$Stdout, [string]$Stderr, [switch]$Flow)
    $errors = @($lines + ($Stdout -split '\r?\n') + ($Stderr -split '\r?\n') | Where-Object {
        $_ -match '^\s*(ERROR:|SCRIPT ERROR:|FATAL:|Unhandled exception|Unhandled managed exception)|KUNIO SMOKE .*FAILED'
    })
    if ($ExitCode -ne 0 -or $errors.Count -gt 0) {
        $errors | Select-Object -First 4 | Write-Output
        throw "Failure in $Name (exit $ExitCode). Check $log"
    }
    $required = @('^KUNIO SMOKE OK', '^KUNIO SMOKE SETTINGS ok')
    if ($Flow) {
        $required += @('^KUNIO SMOKE FLOW ok', '^KUNIO SMOKE TRANSITIONS .*cleared=True')
        if ($Name -eq 'restart') { $required += '^KUNIO SMOKE MATCH RETURN restart 2 ok' }
        if ($Name -eq 'cancel') { $required += '^KUNIO SMOKE MATCH RETURN 2 ok' }
        if ($Name -eq 'menus') { $required += 'resets=menu,match', 'esc=menu,match', '^KUNIO SMOKE REPLAY highlights: .*controls ok' }
        if ($Name -eq 'finish') { $required += '^KUNIO SMOKE END SERIES local games=1 ok=True', '^KUNIO SMOKE MATCH ARCHIVE ok' }
    } elseif ($Name -eq 'network') {
        $required += @('^KUNIO SMOKE MOTION online smooth=True', '^KUNIO FRAME online fps=20 ', '^KUNIO STEP TRACE online fps=20 ')
        $required += @('^KUNIO SMOKE NETPLAY hashes-equal', '^KUNIO SMOKE MATCH RETURN network ok restart=True', '^KUNIO SMOKE MATCH RETURN invited .*ok=True')
        foreach ($frames in 1,2,3) { $required += "^KUNIO SMOKE SFX separate frames=$frames commands=2 wrong=0 " }
    } else {
        $required += @('^KUNIO SMOKE MOTION offline smooth=True buffered=True', '^KUNIO SMOKE PPU nonblack=[1-9]')
        $required += @('^KUNIO SMOKE MATCH steps=[1-9]\d* .* dropped=0 ', '^KUNIO SMOKE AUDIO END .* dropped=0 .*underruns=0 dmc_missing=0')
        $required += @("^KUNIO FRAME offline fps=$Name ", "^KUNIO STEP TRACE offline fps=$Name .* gaps=0 ")
    }
    foreach ($marker in $required) {
        if (-not ($lines -match $marker)) { throw "$Name missing $marker in $log" }
    }
}

function Invoke-KunioStabilityCase {
    param([string]$Name, [string[]]$Options, [hashtable]$Settings, [switch]$Flow)
    $log = Join-Path $directory "$Name.log"
    $caseDirectory = Join-Path $directory $Name
    $null = New-Item -ItemType Directory -Path $caseDirectory
    $start = [Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $engine
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.WorkingDirectory = $KunioGodotProject
    $arguments = @('--headless', '--log-file', $log, '--path', $KunioGodotProject)
    if ($Flow) { $arguments += @('--fixed-fps', '15') }
    $arguments += @('--', '--smoke-pack', $pack) + $Options
    if ($Name -eq 'network') {
        $mods = Join-Path $caseDirectory 'test-mods'
        $null = New-Item -ItemType Directory -Path $mods
        $arguments += @('--mods', $mods)
    }
    # All arguments are fixed switches, validated integers or Windows file paths.
    $start.Arguments = ($arguments | ForEach-Object { '"' + $_ + '"' }) -join ' '
    foreach ($key in @($start.EnvironmentVariables.Keys)) {
        if ($key -like 'KUNIO_*') { $start.EnvironmentVariables.Remove($key) }
    }
    $start.EnvironmentVariables['APPDATA'] = $caseDirectory
    if ($Name -eq 'finish') { $start.EnvironmentVariables['KUNIO_SCREENSHOTS'] = Join-Path $caseDirectory 'checks' }
    foreach ($key in $Settings.Keys) { $start.EnvironmentVariables[$key] = $Settings[$key] }

    Write-Output "Starting $Name"
    $process = [Diagnostics.Process]::Start($start)
    try {
        # Drain both pipes while the child runs. Print only the summaries from its log.
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if ($TwoProcessors) {
            # Select the first two available logical processors of this child only.
            $mask = $process.ProcessorAffinity.ToInt64()
            $one = $mask -band (-$mask)
            $rest = $mask -bxor $one
            if ($rest -eq 0) { throw 'Fewer than two logical processors available.' }
            $process.ProcessorAffinity = [IntPtr]($one -bor ($rest -band (-$rest)))
        }
        $affinity = $process.ProcessorAffinity.ToInt64()
        $timer = [Diagnostics.Stopwatch]::StartNew()
        $peak = 0L
        $privatePeak = 0L
        $limit = if ($Flow) { 960 } elseif ($Name -eq 'network') { 420 } else { $Seconds + 180 }
        while (-not $process.WaitForExit(200)) {
            if ($timer.Elapsed.TotalSeconds -gt $limit) { throw "Timeout for $Name. Check $log" }
            $process.Refresh()
            if ($process.HasExited) { break }
            $peak = [Math]::Max($peak, $process.PeakWorkingSet64)
            $privatePeak = [Math]::Max($privatePeak, $process.PrivateMemorySize64)
        }
        $out = $stdout.GetAwaiter().GetResult()
        $err = $stderr.GetAwaiter().GetResult()
        if (-not (Test-Path -LiteralPath $log)) {
            [IO.File]::WriteAllText("$log.stdout", $out)
            [IO.File]::WriteAllText("$log.stderr", $err)
            throw "Godot did not create $log (exit $($process.ExitCode)). See stdout and stderr."
        }
        if ($err) { [IO.File]::WriteAllText("$log.stderr", $err) }
        $lines = @(Get-Content -LiteralPath $log -Encoding utf8)
        Assert-KunioStabilityLog -Name $Name -Log $log -Lines $lines -ExitCode $process.ExitCode -Stdout $out -Stderr $err -Flow:$Flow
        Write-Output ("{0} exit=0 affinity=0x{1:X} peakWorkingSetMiB={2:N1} sampledPrivateMiB={3:N1}" -f $Name,$affinity,($peak/1MB),($privatePeak/1MB))
        $lines | Where-Object { $_ -match '^KUNIO (FRAME |STEP TRACE |SMOKE (FLOW ok|MATCH steps=|AUDIO END |MATCH RETURN |NETPLAY hashes-equal|SFX separate frames=|END SERIES |REPLAY highlights in final results))|^WARNING:' }
    }
    finally {
        if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
}

if ($Suite -in 'All','Flow') {
    Invoke-KunioStabilityCase 'menus' @('--smoke-flow','--smoke-reset','--smoke-esc') @{ KUNIO_REPLAY_TEST='1' } -Flow
    Invoke-KunioStabilityCase 'cancel' @('--smoke-flow') @{ KUNIO_SMOKE_RETURN='1' } -Flow
    Invoke-KunioStabilityCase 'restart' @('--smoke-flow') @{ KUNIO_SMOKE_REMATCH='1' } -Flow
    Invoke-KunioStabilityCase 'finish' @('--smoke-flow') @{ KUNIO_SMOKE_END_SERIES='1' } -Flow
}
if ($Suite -in 'All','Network') {
    Invoke-KunioStabilityCase 'network' @('--smoke-netplay') @{
        KUNIO_SMOKE_MATCH_FPS='20'
        KUNIO_SMOKE_SMOOTH_MOTION='1'
        KUNIO_SMOKE_SPLIT_EFFECTS='1'
        KUNIO_SMOKE_INVITE='1'
        KUNIO_SMOKE_REMATCH='1'
        KUNIO_FRAME_PROFILE='1'
        KUNIO_STEP_TRACE='1'
    }
}
if ($Suite -in 'All','Local') {
    foreach ($rate in '20','30') {
        $view = if ($rate -eq '20') { 'wide' } else { 'fill' }
        $options = @('--smoke-play','--smoke-same-team','--smoke-skip','200','--smoke-seconds',"$Seconds",'--smoke-screen',$view)
        Invoke-KunioStabilityCase $rate $options @{
            KUNIO_SMOKE_MATCH_FPS=$rate
            KUNIO_SMOKE_SMOOTH_MOTION='1'
            KUNIO_FRAME_PROFILE='1'
            KUNIO_STEP_TRACE='1'
        }
    }
}
