# E10.c: publishes a release on GitHub (QAEnot/kunio-kun-goal4): the tag on the current commit, the tag's CHANGELOG.md
# section as the notes and the release zip from scripts/Build-Release.ps1 attached (docs/BUILD.md, the publishing section).
#   ./scripts/Publish-Release.ps1 -Tag v0.1.0 -Zip artifacts/release/kunio-20261216-abc1234.zip [-Repo owner/name] [-Draft]
# The commit must already be on origin (push the branch first). The tag is created here (annotated) when missing and pushed
# alone. The token comes from Git Credential Manager (github.com) and is never printed. Run again to replace the asset or
# refresh the notes.
param(
    [Parameter(Mandatory)] [string]$Tag,
    [Parameter(Mandatory)] [string]$Zip,
    [string]$Repo = 'QAEnot/kunio-kun-goal4',
    [switch]$Draft
)
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$repoRoot = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
$zipPath = if ([System.IO.Path]::IsPathRooted($Zip)) { $Zip } else { Join-Path $KunioMainCheckout $Zip }
if (-not (Test-Path -LiteralPath $zipPath)) { throw "No zip at $zipPath." }

& python (Join-Path $repoRoot 'scripts/check_release.py') $zipPath ($Tag -replace '^v', '')
if ($LASTEXITCODE -ne 0) { throw 'Release archive verification failed.' }

# Notes: the "## <tag>" section of CHANGELOG.md, up to the next "## ".
$lines = Get-Content -LiteralPath (Join-Path $repoRoot 'CHANGELOG.md') -Encoding UTF8
$start = -1
for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i] -match "^## $([regex]::Escape($Tag))(\s|$)") { $start = $i; break } }
if ($start -lt 0) { throw "CHANGELOG.md has no '## $Tag' section." }
$end = $lines.Count
for ($i = $start + 1; $i -lt $lines.Count; $i++) { if ($lines[$i] -match '^## ') { $end = $i; break } }
$title = ($lines[$start] -replace '^## ', '').Trim()
$notes = (($lines[($start + 1)..($end - 1)]) -join "`n").Trim()

# The tag, on a commit origin already has.
$commit = (& git -C $repoRoot rev-parse HEAD).Trim()
$internalFiles = & git -C $repoRoot ls-tree -r --name-only $commit -- tasks AGENTS.md TASKS.md scripts/public_snapshot.py
if ($LASTEXITCODE -ne 0 -or $internalFiles) { throw 'Publish from a clean public snapshot only.' }

& git -C $repoRoot fetch -q origin
$onOrigin = & git -C $repoRoot branch -r --contains $commit
if (-not $onOrigin) { throw "Commit $commit is not on origin yet: push the branch first." }
$tagged = & git -C $repoRoot rev-parse -q --verify "refs/tags/$Tag^{commit}" 2>$null
if ($tagged -and $tagged -ne $commit) { throw "Tag $Tag already identifies another commit." }
if (-not $tagged) { & git -C $repoRoot tag -a $Tag -m $title; $tagged = $commit }
& git -C $repoRoot push -q origin "refs/tags/$Tag"
if ($LASTEXITCODE -ne 0) { throw "Pushing tag $Tag failed." }

# The token from Git Credential Manager.
$cred = "protocol=https`nhost=github.com`n`n" | & git credential fill 2>$null
$token = ($cred | Where-Object { $_ -like 'password=*' } | Select-Object -First 1) -replace '^password=', ''
if (-not $token) { throw 'No github.com credential in Git Credential Manager (push once to sign in).' }
$headers = @{ Authorization = "Bearer $token"; Accept = 'application/vnd.github+json'; 'X-GitHub-Api-Version' = '2022-11-28' }
$api = "https://api.github.com/repos/$Repo"
function Send-Json($method, $uri, $body) {
    $bytes = [System.Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Depth 4))
    Invoke-RestMethod -Method $method -Uri $uri -Headers $headers -Body $bytes -ContentType 'application/json; charset=utf-8'
}

# Create the release, or refresh the one the tag already has.
$release = $null
try { $release = Invoke-RestMethod -Uri "$api/releases/tags/$Tag" -Headers $headers } catch { if ($_.Exception.Response.StatusCode.value__ -ne 404) { throw } }
$fields = @{ tag_name = $Tag; name = $title; body = $notes; draft = [bool]$Draft; prerelease = $false }
if ($release) { $release = Send-Json 'PATCH' "$api/releases/$($release.id)" $fields; Write-Output "Release: updated $($release.html_url)" }
else {
    # Never advertise a new release while its only downloadable asset is still in flight.
    $fields.draft = $true
    $release = Send-Json 'POST' "$api/releases" $fields
    Write-Output "Draft: $($release.html_url)"
}

# The asset (an old one of the same name is replaced).
$name = Split-Path $zipPath -Leaf
foreach ($a in @($release.assets)) { if ($a -and $a.name -eq $name) { Invoke-RestMethod -Method Delete -Uri "$api/releases/assets/$($a.id)" -Headers $headers | Out-Null } }
$size = (Get-Item -LiteralPath $zipPath).Length
Write-Output ("Uploading {0} ({1:N0} MB)..." -f $name, ($size / 1MB))
$upload = "https://uploads.github.com/repos/$Repo/releases/$($release.id)/assets?name=$([uri]::EscapeDataString($name))"
$asset = Invoke-RestMethod -Method Post -Uri $upload -Headers $headers -InFile $zipPath -ContentType 'application/zip' -TimeoutSec 7200
if ($asset.state -ne 'uploaded' -or $asset.size -ne $size) { throw 'Incomplete release asset.' }
$expected = 'sha256:' + (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
if ($asset.digest -ne $expected) { throw "GitHub digest does not match local ZIP: $($asset.digest)" }
if ($release.draft -and -not $Draft) {
    $release = Send-Json 'PATCH' "$api/releases/$($release.id)" @{ draft = $false }
    Write-Output "Published: $($release.html_url)"
}
Write-Output "Asset: $($asset.browser_download_url)"
