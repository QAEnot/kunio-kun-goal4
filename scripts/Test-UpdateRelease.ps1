# E30.p: the release check of an update over real UDP (docs/UPDATES.md sections 4 and 7). Builds two releases that differ in game
# version (A: this checkout's Hello.CurrentGameVersion; B: a temporary detached worktree of HEAD with the version patched, never
# committed), starts B's dedicated server with --update <B> on localhost and drives A's exported client headless with the test-only
# smoke of godot/Scripts/Net/UpdateReleaseSmoke.cs (KUNIO_SMOKE_UPDATE):
#   1. a declining A client (joins as a spectator, UpdateChoice 0) keeps watching the room;
#   2. an accepting A client downloads every offered package on channel 2, the script checks the staging folder (files = B's
#      manifests, .complete-* markers), the client restarts through Kunio.Updater into versions/<B>/, the updater starts B's client with
#      --no-redirect --join, whose join screen types the key and joins B's room without an offer;
#   3. A's root game\Kunio.exe started plainly redirects to versions\<B>\game\Kunio.exe (the newest installed client).
#   ./scripts/Test-UpdateRelease.ps1 [-Work <dir>] [-Port 7791] [-NewVersion 0.1.2] [-Rate <MB/s>] [-Reuse]
# Everything goes to -Work (default %TEMP%\kunio-e30p): the builds, the clients' user folders (APPDATA is redirected there, so the
# developer's settings and logs are untouched), logs and screenshots. -Reuse keeps the two builds of an earlier run. The clients the
# updater and the redirect start are not headless (only the engine's own arguments could make them so): two windows open briefly.
# Prints "UPDATE RELEASE ok" with the numbers; any failed check throws.
param(
    [string]$Work = (Join-Path ([System.IO.Path]::GetTempPath()) 'kunio-e30p'),
    [int]$Port = 7791,
    [string]$NewVersion = '',
    [double]$Rate = 0,
    [int]$TimeoutSeconds = 240,
    [switch]$Reuse
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'Use-LocalDotnet.ps1')
$shell = (Get-Process -Id $PID).Path
New-Item -ItemType Directory -Force -Path $Work | Out-Null
$Work = (Resolve-Path -LiteralPath $Work).Path
$sha = [System.Security.Cryptography.SHA256]::Create()
function Hex([byte[]]$bytes) { ($sha.ComputeHash($bytes) | ForEach-Object { $_.ToString('x2') }) -join '' }
function Step([string]$text) { Write-Output "== $text" }
function Fail([string]$text) { throw "UPDATE RELEASE failed: $text" }
# git writes progress to stderr: Windows PowerShell turns that into an error under 'Stop'.
function Invoke-RepoGit { $e = $ErrorActionPreference; $ErrorActionPreference = 'Continue'; & git.exe -C $repo @args 2>&1 | Out-Null; $code = $LASTEXITCODE; $ErrorActionPreference = $e; return $code }

# The version of this checkout and B's.
$verA = (Select-String -LiteralPath (Join-Path $repo 'src/Game.Net/Messages/HandshakeMessages.cs') -Pattern 'CurrentGameVersion = "([^"]+)"').Matches[0].Groups[1].Value
if ($NewVersion -eq '') { $parts = $verA.Split('.'); $parts[-1] = [string]([int]$parts[-1] + 1); $NewVersion = $parts -join '.' }
$verB = $NewVersion
$rootA = Join-Path $Work "build-a\kunio-e30p-a"
$rootB = Join-Path $Work "build-b\kunio-e30p-b"

# 1. The two builds (Build-Release.ps1 with the current pack; the zips are removed, the folders are the unpacked releases).
function Build([string]$scripts, [string]$out, [string]$label) {
    $t = [System.Diagnostics.Stopwatch]::StartNew()
    $sign = @()
    if ($label -eq 'e30p-b') { $sign = @('-SigningKey', $fixtureKey) }
    & $shell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $scripts 'Build-Release.ps1') -Version $label -Out $out -KeepPack @sign | Select-Object -Last 1
    if ($LASTEXITCODE -ne 0) { Fail "Build-Release.ps1 ($label) exited $LASTEXITCODE" }
    Remove-Item -LiteralPath (Join-Path $out "kunio-$label.zip") -ErrorAction SilentlyContinue
    Write-Output "   built $label in $([int]$t.Elapsed.TotalSeconds) s"
}
if (-not ($Reuse -and (Test-Path -LiteralPath (Join-Path $rootA 'game/manifest.json')))) {
    Step "build A ($verA) from $repo"
    Build (Join-Path $repo 'scripts') (Join-Path $Work 'build-a') 'e30p-a'
}
if (-not ($Reuse -and (Test-Path -LiteralPath (Join-Path $rootB 'game/manifest.json')))) {
    Step "build B ($verB) from a temporary worktree of HEAD"
    $src = Join-Path $Work 'src-b'
    if (Test-Path -LiteralPath $src) { Invoke-RepoGit worktree remove --force $src | Out-Null; if (Test-Path -LiteralPath $src) { Remove-Item -LiteralPath $src -Recurse -Force } }
    if ((Invoke-RepoGit worktree add --force --detach $src HEAD) -ne 0) { Fail 'git worktree add failed' }
    try {
        $file = Join-Path $src 'src/Game.Net/Messages/HandshakeMessages.cs'
        $text = [System.IO.File]::ReadAllText($file)
        $patched = $text.Replace("CurrentGameVersion = `"$verA`"", "CurrentGameVersion = `"$verB`"")
        if ($patched -eq $text) { Fail "CurrentGameVersion `"$verA`" not found in the worktree" }
        [System.IO.File]::WriteAllText($file, $patched, (New-Object System.Text.UTF8Encoding $false))
        # Disposable publisher for this isolated release pair. Never bundle the private key.
        $openssl = Get-Command openssl.exe -ErrorAction SilentlyContinue
        if ($openssl) { $openssl = $openssl.Source }
        else { $openssl = Join-Path $env:ProgramFiles 'Git\usr\bin\openssl.exe' }
        $fixtureKey = Join-Path $Work ("smoke-" + [Guid]::NewGuid().ToString('N') + ".pem")
        try {
            & $openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:prime256v1 -out $fixtureKey
            if ($LASTEXITCODE -ne 0) { Fail 'test publisher generation' }
            Build (Join-Path $src 'scripts') (Join-Path $Work 'build-b') 'e30p-b'
            & dotnet run --project (Join-Path $repo 'tools/Kunio.ReleaseManifest') -c Release -- publisher $fixtureKey (Join-Path $rootA 'trusted-publishers')
            if ($LASTEXITCODE -ne 0) { Fail 'test publisher export' }
        }
        finally { if (Test-Path -LiteralPath $fixtureKey) { Remove-Item -LiteralPath $fixtureKey } }
    }
    finally {
        Invoke-RepoGit worktree remove --force $src | Out-Null
        if (Test-Path -LiteralPath $src) { Remove-Item -LiteralPath $src -Recurse -Force -ErrorAction SilentlyContinue }
    }
}
$manA = Get-Content -LiteralPath (Join-Path $rootA 'game/manifest.json') -Raw | ConvertFrom-Json
$manB = Get-Content -LiteralPath (Join-Path $rootB 'game/manifest.json') -Raw | ConvertFrom-Json
if ($manA.version -ne $verA -or $manB.version -ne $verB) { Fail "manifest versions A $($manA.version), B $($manB.version) (expected $verA, $verB)" }
Write-Output "   A $verA ($rootA), B $verB ($rootB); protocol $($manB.protocol), simulation $($manB.simulation)"

# A fresh run: no installed or staged versions in A, empty user folders, no reports.
foreach ($d in @((Join-Path $rootA 'versions'), (Join-Path $Work 'run'))) { if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force } }
$run = Join-Path $Work 'run'
$shots = Join-Path $run 'shots'
New-Item -ItemType Directory -Force -Path $shots | Out-Null
$key = 'e30p-' + [guid]::NewGuid().ToString('N').Substring(0, 12)
[System.IO.File]::WriteAllText((Join-Path $run 'key.txt'), "$key`n")

# The files of a manifest against a folder: missing or different files (SHA-256 and size).
function Test-Manifest([string]$dir, [string]$manifest) {
    $m = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
    $bad = @()
    foreach ($f in $m.files) {
        $p = Join-Path $dir $f.path
        if (-not (Test-Path -LiteralPath $p)) { $bad += "missing $($f.path)"; continue }
        if ((Get-Item -LiteralPath $p).Length -ne $f.size -or (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant() -ne $f.sha256) { $bad += "differs $($f.path)" }
    }
    if ($bad.Count -gt 0) { Fail "$dir against $manifest`: $($bad -join ', ')" }
    return $m.files.Count
}
function Wait-Until([scriptblock]$check, [int]$seconds, [string]$what) {
    $t = [System.Diagnostics.Stopwatch]::StartNew()
    while (-not (& $check)) {
        if ($t.Elapsed.TotalSeconds -gt $seconds) { Fail "timed out after $seconds s waiting for $what" }
        Start-Sleep -Milliseconds 250
    }
    return $t.Elapsed.TotalSeconds
}
function Reports([string]$name) {
    $dir = Join-Path $run "out-$name"
    if (-not (Test-Path -LiteralPath $dir)) { return @() }
    return @(Get-ChildItem -LiteralPath $dir -Filter 'smoke-*.txt' | ForEach-Object { Get-Content -LiteralPath $_.FullName })
}
# The server names its peers by number: the last one that joined as <name> (and how), and that the server logged <what> of it.
function Test-ServerLog([string]$name, [string]$joined, [string]$what) {
    $hit = Select-String -LiteralPath $serverLog -Pattern "player (\d+) \($name\) $joined" | Select-Object -Last 1
    if (-not $hit) { return $false }
    $number = $hit.Matches[0].Groups[1].Value
    return $null -ne (Get-Content -LiteralPath $serverLog | Select-Object -Skip $hit.LineNumber | Where-Object { $_ -match "player $number $what" } | Select-Object -First 1)
}
function Line([string]$name, [string]$pattern) { Reports $name | Where-Object { $_ -match $pattern } | Select-Object -Last 1 }

# 2. B's dedicated server with --update <B> (its packages checked and deflated once at start).
Step "server B on UDP $Port with --update"
$serverLog = Join-Path $run 'server.log'
$serverArgs = @('host', '--port', "$Port", '--key-file', "`"$(Join-Path $run 'key.txt')`"", '--pack', "`"$(Join-Path $rootB 'server/packs/classic')`"",
    '--update', "`"$rootB`"", '--name', 'e30p', '--log', "`"$serverLog`"")
if ($Rate -gt 0) { $serverArgs += @('--update-rate', $Rate.ToString([System.Globalization.CultureInfo]::InvariantCulture)) }
$server = Start-Process -FilePath (Join-Path $rootB 'server/Kunio.Game.Server.exe') -ArgumentList $serverArgs -WindowStyle Hidden -PassThru `
    -RedirectStandardOutput (Join-Path $run 'server.out') -RedirectStandardError (Join-Path $run 'server.err')
$clients = @()
try {
    $ready = Wait-Until { (Test-Path -LiteralPath $serverLog) -and (Select-String -LiteralPath $serverLog -Pattern 'listening on UDP' -Quiet) -or $server.HasExited } 300 'the server'
    if ($server.HasExited) { Get-Content (Join-Path $run 'server.err') | Write-Output; Fail "the server exited $($server.ExitCode)" }
    Select-String -LiteralPath $serverLog -Pattern 'update|listening' | ForEach-Object { "   server: " + ($_.Line -replace '^\S+\s+', '') } | Write-Output
    Write-Output "   server ready in $([math]::Round($ready, 1)) s (packages read, checked and deflated)"

    # A's client, headless, joining with --join (the smoke types the key); APPDATA points at its own user folder.
    function Start-Client([string]$name, [string]$mode, [string[]]$extra) {
        $user = Join-Path $run "user-$name"
        $cfgDir = Join-Path $user 'Godot\app_userdata\Kunio Soccer'
        New-Item -ItemType Directory -Force -Path $cfgDir | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $cfgDir 'netplay.cfg'),
            "[net]`n`naddress=`"127.0.0.1`"`nport=$Port`nkey=`"`"`nname=`"e30p-$name`"`nwatch=false`n", (New-Object System.Text.UTF8Encoding $false))
        $saved = @{}
        $set = @{ APPDATA = $user; KUNIO_SMOKE_UPDATE = $mode; KUNIO_SMOKE_UPDATE_KEY = $key; KUNIO_SMOKE_UPDATE_OUT = (Join-Path $run "out-$name") }
        foreach ($k in $set.Keys) { $saved[$k] = [System.Environment]::GetEnvironmentVariable($k); [System.Environment]::SetEnvironmentVariable($k, $set[$k]) }
        try {
            $a = @('--headless', '--log-file', "`"$(Join-Path $run "$name.log")`"") + $extra
            return Start-Process -FilePath (Join-Path $rootA 'game\Kunio.exe') -ArgumentList $a -WindowStyle Hidden -PassThru `
                -RedirectStandardOutput (Join-Path $run "$name.out") -RedirectStandardError (Join-Path $run "$name.err")
        }
        finally { foreach ($k in $saved.Keys) { [System.Environment]::SetEnvironmentVariable($k, $saved[$k]) } }
    }
    $join = @('--', '--no-redirect', '--join', "127.0.0.1:$Port")

    # 3. Decline and watch.
    Step 'A client declines and watches'
    $decline = Start-Client 'decline' 'decline' $join
    $clients += $decline
    Wait-Until { $decline.HasExited } 120 'the declining client' | Out-Null
    Reports 'decline' | ForEach-Object { "   decline: $_" } | Write-Output
    if (-not (Line 'decline' "offer $([regex]::Escape($verB)) ")) { Fail 'the declining client got no offer of B' }
    if (-not (Line 'decline' 'done declined, watching 5 s: stage=Lobby spectator=True')) { Fail 'the declining client did not keep watching as a spectator' }
    if (-not (Test-ServerLog 'e30p-decline' 'joined as a spectator, game version' 'declines the update: keeps its role$')) { Fail 'the server did not log the spectator''s decline' }

    # 4. Accept: download, staging, restart through the updater, the new version joins.
    Step 'A client takes the update'
    $accept = Start-Client 'accept' 'accept' $join
    $clients += $accept
    Wait-Until { (Line 'accept' "^\S+ $([regex]::Escape($verA)) screenshot e30p-staged.png") -or (Line 'accept' 'FAILED') -or $accept.HasExited } $TimeoutSeconds 'the staged download' | Out-Null
    Reports 'accept' | ForEach-Object { "   accept: $_" } | Write-Output
    if (-not (Line 'accept' 'staged ')) { Fail 'the download did not stage' }
    $staging = Join-Path $rootA "versions\$verB\.staging"
    $folders = @(@('game', 'manifest.json', 'client'), @('game', 'manifest.editor.json', 'editor'), @('server', 'manifest.server-windows-x64.json', 'server-windows-x64'))
    $counts = @()
    foreach ($f in $folders) {
        $staged = Join-Path $staging "$($f[0])\$($f[1])"
        $release = Join-Path $rootB "$($f[0])\$($f[1])"
        if (-not (Test-Path -LiteralPath $staged)) { Fail "no staged $($f[0])/$($f[1])" }
        $hex = Hex ([System.IO.File]::ReadAllBytes($release))
        if ((Hex ([System.IO.File]::ReadAllBytes($staged))) -ne $hex) { Fail "staged $($f[1]) differs from B's" }
        $marker = Join-Path $staging ".complete-$($f[2])"
        if (-not (Test-Path -LiteralPath $marker) -or (Get-Content -LiteralPath $marker -Raw).Trim() -ne $hex) { Fail "marker .complete-$($f[2]) missing or not the manifest's SHA-256" }
        $counts += "$($f[2]) $(Test-Manifest (Join-Path $staging $f[0]) $release) files"
    }
    if (Test-Path -LiteralPath (Join-Path $staging '.parts')) {
        $left = @(Get-ChildItem -LiteralPath (Join-Path $staging '.parts') -File)
        if ($left.Count -gt 0) { Fail "parts left in staging: $($left.Count)" }
    }
    Write-Output "   staging verified against B's manifests: $($counts -join ', '); markers hold the manifests' SHA-256"
    if (-not (Test-ServerLog 'e30p-accept' 'joined, game version' 'takes the update: client, editor, server-windows-x64$')) { Fail 'the server did not log the choice of all three packages' }
    [System.IO.File]::WriteAllText((Join-Path $run 'out-accept\restart.go'), 'go')
    Wait-Until { $accept.HasExited } 60 'the old client to quit for the updater' | Out-Null
    $updaterLog = Join-Path $rootA "versions\$verB\updater.log"
    Wait-Until { Line 'accept' "^\S+ $([regex]::Escape($verB)) (done|FAILED)" } 120 "B's client started by the updater to join" | Out-Null
    Reports 'accept' | Where-Object { $_ -match "^\S+ $([regex]::Escape($verB)) " } | ForEach-Object { "   restarted: $_" } | Write-Output
    if (Test-Path -LiteralPath $updaterLog) { Get-Content -LiteralPath $updaterLog | ForEach-Object { "   updater: $_" } | Write-Output } else { Fail 'no updater.log' }
    $shown = Line 'accept' "^\S+ $([regex]::Escape($verB)) join screen "
    $exeB = Join-Path $rootA "versions\$verB\game\Kunio.exe"
    if (-not $shown -or ($shown -replace '\\', '/') -notmatch [regex]::Escape("exe=$($exeB -replace '\\', '/')") -or $shown -notmatch 'redirected=1' -or
        $shown -notmatch '--no-redirect' -or $shown -notmatch [regex]::Escape("--join 127.0.0.1:$Port")) { Fail "B's client was not started from versions\$verB with --no-redirect --join: $shown" }
    if (-not (Line 'accept' "^\S+ $([regex]::Escape($verB)) done joined without an offer: stage=Lobby")) { Fail "B's client did not join the room" }
    if (Test-Path -LiteralPath $staging) { Fail 'the staging folder is still there after the updater' }
    $installed = @()
    foreach ($f in $folders) { $installed += "$($f[2]) $(Test-Manifest (Join-Path $rootA "versions\$verB\$($f[0])") (Join-Path $rootB "$($f[0])\$($f[1])")) files" }
    if (-not (Test-Path -LiteralPath (Join-Path $rootA "versions\$verB\game\packs\classic\manifest.json"))) { Fail 'packs/classic not copied into the new version' }
    Write-Output "   versions\$verB verified after the updater: $($installed -join ', '); packs copied"

    # 5. The root's start goes to the newest installed version.
    Step 'A root start redirects to the newest version'
    $root = Start-Client 'root' 'boot' @()
    $clients += $root
    Wait-Until { $root.HasExited } 60 'the root client' | Out-Null
    $redirect = Select-String -LiteralPath (Join-Path $run 'root.log') -Pattern 'KUNIO VERSIONS start (\S+)' | Select-Object -Last 1
    if (-not $redirect -or $redirect.Matches[0].Groups[1].Value -ne $verB) { Fail "the root start did not redirect to $verB" }
    Write-Output "   root: $($redirect.Line)"
    Wait-Until { Line 'root' "^\S+ $([regex]::Escape($verB)) boot " } 60 "B's client started by the redirect" | Out-Null
    $boot = Line 'root' "^\S+ $([regex]::Escape($verB)) boot "
    if (($boot -replace '\\', '/') -notmatch [regex]::Escape("exe=$($exeB -replace '\\', '/')")) { Fail "the redirect started another exe: $boot" }
    Write-Output "   redirected: $boot"
}
finally {
    foreach ($c in $clients) { if ($c -and -not $c.HasExited) { Stop-Process -Id $c.Id -Force -ErrorAction SilentlyContinue } }
    Get-Process -Name 'Kunio' -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$rootA*" } | Stop-Process -Force -ErrorAction SilentlyContinue
    if ($server -and -not $server.HasExited) { Stop-Process -Id $server.Id -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 500 }
    if ($server) { Remove-Item -LiteralPath (Join-Path ([System.IO.Path]::GetTempPath()) "kunio-update-$($server.Id)") -Recurse -Force -ErrorAction SilentlyContinue }
}

# 6. The numbers and the pictures.
Get-ChildItem -LiteralPath $run -Directory -Filter 'out-*' | ForEach-Object { Get-ChildItem -LiteralPath $_.FullName -Filter '*.png' } | Copy-Item -Destination $shots
$staged = Line 'accept' 'staged '
$null = $staged -match 'received (\d+) deflated bytes, reused (\d+) bytes.*last chunk (\d+) ms, staged (\d+) ms'
$mb = [double]$Matches[1] / 1MB; $reused = [double]$Matches[2] / 1MB; $last = [double]$Matches[3] / 1000; $done = [double]$Matches[4] / 1000
$rateText = if ($last -gt 0) { [math]::Round($mb / $last, 2) } else { 0 }
Write-Output ("UPDATE RELEASE ok: {0} -> {1} over UDP {2}: {3:0.0} MiB deflated downloaded in {4:0.0} s ({5} MiB/s), {6:0.0} MiB taken from disk, staged {7:0.0} s after the download was chosen; server ready in {8:0.0} s; screenshots {9}" -f
    $verA, $verB, $Port, $mb, $last, $rateText, $reused, $done, $ready, $shots)
