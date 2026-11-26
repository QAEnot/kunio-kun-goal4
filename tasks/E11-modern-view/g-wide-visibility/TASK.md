---
id: E11.g
title: Wide visibility rule in Core: objects in the 16:9 view count as visible
status: todo
estimate: 60m
depends: E11.a
scope: src/Game.Core/Modern/WideView.cs; src/Game.Core/ClassicSpriteVisibility.cs; src/Game.Core/ClassicMarkers.cs; src/Game.Core/ClassicMatch.cs; tests/Game.Core.Tests/Modern/WideVisibilityTests.cs; E11-modern-view/g-wide-visibility/
owner:
assignee: claude
needs: rom
---

# E11.g Wide visibility rule in Core: objects in the 16:9 view count as visible

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A match rule `ViewRule` (Classic | Wide). Under `Wide` every object inside the 16:9 view gets all the traits of a visible
object, exactly as an object inside the original 256 px window does. Under `Classic` Core stays byte-equal to the ROM.

## Context
Developer's decision (2026-11-26): "if an object is in the visible zone, it inherits every trait of a visible object;
the same for the rain". E11.a (`research/notes/MODERN_VIEW.md` §3) found that the visibility flags `$D9..$EB` set by
far $14 (04:B204, `ClassicSpriteVisibility`) are simulation state. They are read by:
- player contact 06:B3AA (`ClassicBallCollision`);
- surface lookups 06:977B, 06:A02A (`ClassicTerrain`);
- the AI 03:B043 (`ClassicAiTeam`);
- the markers 07:CC3C (`ClassicMarkers`, which also measures X against the camera copy `$F0`);
- the pass target (`ClassicBallPass`);
- footprints 07:D7FA;
- the sprite list 07:EB8C (in a match it lists only visible objects).

So the wide view is a **gameplay rule**, not only a picture:
- `Wide` matches differ from the ROM; the ROM/Mesen oracle tests keep running under `Classic`.
- In netplay the rule is part of the match settings and of the gameplay hash: one rule per match for all peers
  (E13.a, E5). A 4:3 client in a `Wide` match shows the centre of the view.

## Read first
- `research/notes/MODERN_VIEW.md` §2-3; `src/Game.Core/ClassicSpriteVisibility.cs`; the readers listed above.

## Steps
1. `WideView` (Core, shared with the presentation, E11.d): width 416, `Left(cameraX) = clamp(cameraX − 80, 0, 608)`,
   from the camera copy `$F0/$F1` that B26E uses.
2. `ClassicSpriteVisibility` under `Wide`: an entry is on screen when its X is in `[Left, Left + 416)`; the vertical test
   is the original's. The 8-bit `$03AF` keeps the original value (renderer only). Under `Classic` the code path is
   unchanged.
3. Audit every reader of the camera or screen X in Core (`ClassicMarkers` 07:CC3C, `ClassicBallBounds` 338, `ClassicStorm`)
   and decide per reader whether "on screen" means the wide view. Record each decision with its ROM address in
   `NOTES.md`.
4. Footprints: under `Wide` a footprint in the margins must be recorded with its full field column (the name table is
   only 32 columns wide, so the PPU address is ambiguous). Add the column to the match state outside the 2 KiB RAM
   and include it in `SaveState`/`Hash`; E11.b draws it.
5. The rule lives in the match (`ClassicMatch`), is saved with the snapshot and is included in the hash.
6. Tests:
   - all existing oracle tests pass unchanged under `Classic`;
   - under `Wide`, a player placed 40 px outside the original window but inside the view has `$D9 = 1` and behaves as
     visible: leaves footprints on mud, makes contact, is seen by the AI;
   - determinism: the same inputs under `Wide` give the same hashes twice and after save/load.

## Do not
- Do not change any behaviour under `Classic`.
- Do not change the vertical visibility test or the camera.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```
Expected: the existing oracle tests unchanged; `WideVisibilityTests` pass.

## Done when
- [ ] `Wide` rule in Core with tests; `Classic` byte-equal to the ROM.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E11.g: …`.
