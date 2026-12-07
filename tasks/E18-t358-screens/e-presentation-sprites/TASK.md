---
id: E18.e
title: Pack: the hack's type-6 flags, VS logo and ship, type-9 monk
status: in-progress
estimate: 60m
depends: E18.d
scope: src/Game.Core/Sprites/T358SpriteImage.cs; tests/Nes.Oracle.Tests/T358SpriteImageTests.cs; research/T358Sprites/; research/notes/T358-SPRITES.md; tasks/E18-t358-screens/e-presentation-sprites/; godot/Scripts/Ui/MenuSprites.cs; godot/Scripts/Ui/UiCanvas.cs
owner: claude
assignee: claude
needs: rom
---

# E18.e Pack: the hack's type-6 flags, VS logo and ship, type-9 monk

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The sprite image also carries the presentation screen's flags (type 6 frames 0-7), the VS logo and the ship (type 6 from `$0C`) and the intro's monk (type 9, bank `$28` `$89D0`), drawn by the same call as E18.d.

## Context
Needed by E18.o (presentation) and E18.q (intro 01/03). E14.q left the flags and the ship out (T358-SPRITES.md, "Open").

## Read first
- E18.d NOTES and the type-6 section of `research/notes/T358-SPRITES.md`.
- `artifacts/t358/screens/menus/menus-39..58-0283-*.txt` (the ship moving), `menus-01-0103-title.txt` (the monk).

## Steps
1. Flags: R4 = `$70` + team / 4, frame (team & 3) + 4 × side; vehicle: R0 = `$44` + 2 × frame; find the VS logo object (or bg) in the TXT.
2. Type 9: trace its tile upload like type 5.
3. Tests against the captures (flags of Japan and Italy, one ship frame, the monk).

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
- [ ] `status: done`, owner cleared, committed with `E18.e: …`.
