---
id: E19.b
title: Core: the Fill view rule (640 x 256 area), visibility, markers and snapshot flag
status: done
estimate: 60m
depends: 
scope: src/Game.Core/Modern/; tests/Game.Core.Tests/Modern/WideVisibilityTests.cs; src/Game.Core/ClassicSpriteVisibility.cs; src/Game.Core/ClassicMarkers.cs; src/Game.Core/ClassicMatch.cs; tests/Game.Core.Tests/Modern/FillVisibilityTests.cs; tasks/E19-fill-view/b-core-fill-rule/
owner:
assignee: claude
needs: rom
---

# E19.b Core: the Fill view rule (640 x 256 area), visibility, markers and snapshot flag

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`ClassicViewRule.Fill` exists in Core with the rule area R (`FillView`, 640 × 256) as designed in E19.a; far $14 and 07:CC4A follow it; snapshots and hashes carry it.

## Context
E19.a NOTES §1 (the design and its numbers). Wide (E11.g) is the model: `WideView`, `ClassicSpriteVisibility.Update(ram, rule)`, `ClassicMarkers` 07:CC4A, `ClassicMatch` flags.

## Read first
- `tasks/E19-fill-view/a-design/NOTES.md` §1.
- `src/Game.Core/Modern/WideView.cs`, `ClassicSpriteVisibility.cs`, `ClassicMarkers.cs` (CC4A), `ClassicMatch.cs` (`Flags`, `ViewRule`, hash).
- `tasks/E11-modern-view/g-wide-visibility/NOTES.md`, `tests/Game.Core.Tests/Modern/WideVisibilityTests.cs`.

## Steps
1. Add `Fill = 2` to `ClassicViewRule` and `public static class FillView` (Width 640, Height 256, `Left(cameraX) = clamp(cameraX − 192, 0, 384)`, `Top(cameraY) = clamp(cameraY − 36, 0, 112)`, `Contains(cameraX, x)`).
2. Far $14 under Fill: horizontal = X inside `FillView`; vertical = `(Y − Z)` in `[FillView.Top(camY), camY + 256)` (camera copy `$F0..$F3`). Keep the `$03AF`/`$03D5` byte writes as under Wide.
3. 07:CC4A under Fill: horizontal inside `FillView`; vertical window top moved up by `camY − Top` (bottom unchanged).
4. `ClassicMatch`: accept Fill; snapshot flag bit 3; bits 1 and 3 together rejected; the hash covers the flags.
5. Tests `FillVisibilityTests`: geometry at the clamps; Fill ⊇ Wide visibility over a random-pad match (count margin-visible objects, footprints in the margins, Fill vs Wide); save/load mid-match gives the same hash after 2000 steps; Classic and Wide results unchanged.

## Do not
- Do not edit files outside `scope:`.
- Do not change Classic or Wide behaviour or the camera.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~VisibilityTests|FullyQualifiedName~ClassicMatchTests"
```
Expected: all pass; Wide tests unchanged.

## Done when
- [x] `ClassicViewRule.Fill` exists in Core with the rule area R (`FillView`, 640 × 256) as designed in E19.a.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E19.b: …`.
