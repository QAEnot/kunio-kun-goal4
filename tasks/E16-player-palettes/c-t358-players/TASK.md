---
id: E16.c
title: Players in the match drawn with T358's graphics (heads per character, bodies, colours)
status: done
estimate: 120m
depends: E12.f
scope: src/Game.Core/Sprites/; src/Game.Core/Flow/Teams.cs; src/Game.Presentation/; src/Game.Content/Packs/; godot/Scripts/; tests/Nes.Oracle.Tests/T358SpriteImageTests.cs; tests/Nes.Oracle/T358/; research/T358Sprites/; research/notes/T358-SPRITES.md; docs/CONTENT_PACKS.md; E16-player-palettes/c-t358-players/
owner:
assignee: claude
needs: rom
---

# E16.c Players in the match drawn with T358's graphics (heads per character, bodies, colours)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
In the new modes the players on the field look as in T358: every character has its own head, the bodies and kit colours
are T358's. Korea no longer looks like Japan.

## Context
Developer, 2026-12-02 (review item 7): "Выбрал Корею ... спрайты первой команды идентичны сборной Япония 2". Steps: 1P vs CPU,
Korea against Senegal, defaults. Cause (confirmed): Korea is the original's team 1, and the original's sprite bank table
05:BDF6 gives team 1 the same banks as Japan (`20 14`); palettes 05:BDD6 differ only slightly (`04 08` / `04 09`). The roster
is right. T358 gave every character its own head graphics (research/notes/T358-SPRITES.md, E12.f). The client draws with the
original's CHR, so it shows the original's look. Developer, 2026-12-02: do this task next.

## Read first
- `research/notes/T358-SPRITES.md` (records, tile banks, heads per character, colours).
- `tests/Nes.Oracle/T358/T358SpriteData.cs` (static model), `research/T358Sprites/`.
- `src/Game.Presentation/Modern/SpriteLayer.cs` (the original's parts, 04:8031).
- `docs/CONTENT_PACKS.md` (how hack data reaches the client: the `sound-image` kind of E14.h.5).

## Steps
1. Find how T358 picks a player's frame id (`$7A20`) from the original's object state (`$61` set, `$74` animation) and whether
   the goalkeepers and the ball follow the same rule.
2. Bring T358's player graphics (records, tiles, character colours) into the content pack, built locally from the developer's
   T358 ROM.
3. A sprite layer for the modern view that draws a player from T358's record and colours; the original's layer stays for the
   classic game.
4. Tests against `T358Machine` where possible; the smoke with screenshots: Korea vs Senegal.

## Do not
- Do not commit ROM-derived data. Do not change the original or the hack's ROM, or D:\NST.
- Do not change the classic game's look.

## Verify
Filtered tests of the touched classes and `./scripts/Test-GodotClient.ps1` (developer, 2026-12-02: short runs).

## Done when
- [x] Korea vs Senegal shows T358's characters; `NOTES.md` written; `status: done`.
