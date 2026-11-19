# Dot-source: sets $KunioMainCheckout to the main checkout of this repository (the first entry of
# `git worktree list`). Inside a worktree (.worktrees/<task>) the git-ignored tools (.tools/dotnet, Godot4/)
# exist only in the main checkout, so the helper scripts look for them there.
$KunioMainCheckout = Split-Path $PSScriptRoot -Parent
try {
    $first = (& git -C $KunioMainCheckout worktree list --porcelain 2>$null | Select-Object -First 1)
    if ($first -match '^worktree (.+)$') { $KunioMainCheckout = $Matches[1] }
} catch { }
