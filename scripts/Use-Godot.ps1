# Dot-source from the repository root: . ./scripts/Use-Godot.ps1
# Sets $KunioGodot (console build of the Godot 4.7.2 .NET editor in Godot4/, git-ignored; in a worktree the
# main checkout's Godot4/) and makes
# Godot use the workspace .NET 8 SDK/runtime (.tools/dotnet), the same runtime as tests and server.
$repo = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'Use-LocalDotnet.ps1')
$KunioGodot = Join-Path $repo 'Godot4/Godot_v4.7.2-stable_mono_win64_console.exe'
if (-not (Test-Path -LiteralPath $KunioGodot)) {
    # Inside a worktree: Godot4/ (git-ignored) lives in the main checkout; the project stays this checkout's godot/.
    . (Join-Path $PSScriptRoot 'Get-MainCheckout.ps1')
    $KunioGodot = Join-Path $KunioMainCheckout 'Godot4/Godot_v4.7.2-stable_mono_win64_console.exe'
}
if (-not (Test-Path -LiteralPath $KunioGodot)) {
    throw 'Godot 4.7.2 .NET not found: unpack Godot_v4.7.2-stable_mono_win64.zip into Godot4/.'
}
$KunioGodotProject = Join-Path $repo 'godot'
