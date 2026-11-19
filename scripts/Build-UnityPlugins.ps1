param([string]$Configuration = 'Release')
# Builds the engine-independent assemblies (netstandard2.1) and copies them into the Unity project:
# unity/Assets/Plugins/Kunio/. Unity consumes only these build outputs, never copied sources.
# The folder is git-ignored; run this after every change to src/Game.*.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'Use-LocalDotnet.ps1')
$target = Join-Path $root 'unity/Assets/Plugins/Kunio'
New-Item -ItemType Directory -Force $target | Out-Null
$projects = @('Game.Core', 'Game.Content', 'Game.Presentation')
foreach ($p in $projects) {
    & dotnet build (Join-Path $root "src/$p/$p.csproj") -c $Configuration --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "Build of $p failed." }
}
$copied = @()
foreach ($p in $projects) {
    $bin = Join-Path $root "src/$p/bin/$Configuration/netstandard2.1"
    foreach ($ext in 'dll', 'pdb', 'xml') {
        $file = Join-Path $bin "Kunio.$p.$ext"
        if (Test-Path -LiteralPath $file) { Copy-Item -LiteralPath $file -Destination $target -Force; $copied += "Kunio.$p.$ext" }
    }
}
Write-Output ("Unity plugins updated: " + ($copied -join ', '))
