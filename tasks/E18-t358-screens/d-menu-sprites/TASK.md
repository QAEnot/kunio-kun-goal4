---
id: E18.d
title: Pack: the hack's menu objects of types 5 and 7 (markers, coach, captain, cheerleader)
status: in-progress
estimate: 60m
depends: E18.c
scope: src/Game.Core/Sprites/T358SpriteImage.cs; tests/Nes.Oracle.Tests/T358SpriteImageTests.cs; research/T358Sprites/; research/notes/T358-SPRITES.md; tasks/E18-t358-screens/d-menu-sprites/
owner: claude
assignee: claude
needs: rom
---

# E18.d Pack: the hack's menu objects of types 5 and 7 (markers, coach, captain, cheerleader)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The sprite image carries the type-5 menu records (bank `$29`) and the type-7 records (banks `$2A-$2D`) with their tiles, and `T358SpriteImage` draws any such frame into an RGB buffer, as the hack shows it.

## Context
E18.c found that the menu screens draw these objects: the cursor markers "1"/"2" (type 5, frame 0 and the next), the locker room coach and captain (type 5, frames D1, D2, D3), the music screen cheerleader (type 7, frame 2). The image (E16.c, E14.q) has only players, ball and emblems. Was E14.s "characters on the menus"; the screen leaves E18.f-E18.p draw them.

## Read first
- `research/notes/T358-SPRITES.md`, "Objects and records" and "Presentation screen 02/83" (how type 6 was traced).
- `src/Game.Core/Sprites/T358SpriteImage.cs` (`Emblem`, `PrgBanks`, `OptionalPrgBanks`).
- TXT objects of `artifacts/t358/screens/locker/locker-00-0284-start.txt`, `locker-54-0284-p1-turn.txt`, `locker-47-028B-row6.txt`, `menus/menus-03-0281-next.txt`.

## Steps
1. Trace the tile upload of types 5 and 7 (20:$9000 path: mapper nibble, R registers per frame), as was done for type 6 (`research/tools/t358_dis.py`).
2. Add banks `$29`, `$2A-$2D` (optional, like `$28`) and the CHR units these frames use to `Build`.
3. Add `bool MenuObject(int type, int frame, Span<byte> rgb, out int width, out int height, out int originX, out int originY)` (or a small record), palette rows from the TXT files.
4. Tests: the coach, the captain, the marker and the cheerleader drawn from the ROM equal the pixels of the E18.a captures at their OAM positions.
5. Write the findings into `T358-SPRITES.md`.

## Do not
- Do not edit files outside `scope:`.
- Do not commit anything read from a ROM (E8 rule): hack graphics and texts come from the local pack.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Nes.Oracle.Tests -c Release --filter "FullyQualifiedName~T358SpriteImageTests"
```
Expected: all pass, 0 skipped when the T358 ROM is present.

## Done when
- [ ] Goal works; `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E18.d: …`.
