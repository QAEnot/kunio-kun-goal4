---
id: E19.j
title: Client: the fill view's decorative frame made of the characters' sprites
status: done
estimate: 60m
depends: E19.h
scope: godot/Scripts/Video/FillFrame.cs; godot/Scripts/Video/SpriteFrameArt.cs; godot/Assets/Frame/; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Settings/VideoApplier.cs; tasks/E19-fill-view/j-sprite-frame/
owner:
assignee: claude
needs: rom
---

# E19.j Client: the fill view's decorative frame made of the characters' sprites

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The frame past the 640x256 cap (E19.h, today a brick placeholder) is a pattern of the game's character sprites,
built at run time from the loaded content pack; nothing derived from the ROM is committed.

## Context
Developer, 2026-12-09, answer to the open question of E19.h: "the frame is made of the characters' sprites".
E19.h made `FillFrame` (a tiled `TextureRect` behind the picture, scaled by k, tile from `res://Assets/Frame/frame.png`
or a code placeholder). The sprites come from the classic pack (built locally from the ROM, E8) or T358 sheets
(E12.f, E18.d), so the tile must be composed in memory when the pack loads, never saved into the repo.

## Read first
- `tasks/E19-fill-view/h-decorative-frame/NOTES.md` (FillFrame, LoadTile, Preview).
- How the menus draw T358/pack sprites (E18.d NOTES, `research/notes/T358-SPRITES.md`).

## Steps
1. Choose the sprites: players of the 14 teams (standing/running poses), in their team colours, on a dark background;
   a tile of a few figures in a row with an offset, so the tiling does not show a grid. Show the developer 2-3
   variants (screenshots) if the choice is not obvious.
2. `FillFrame.LoadTile()` composes the tile from the pack's sprites; the placeholder stays as the fallback when the
   pack has no sprites.
3. Screenshots for the developer: 5120x1440, 1024x768, 800x600.

## Do not
- Do not edit files outside `scope:`.
- Do not commit ROM-derived graphics or the composed tile.

## Verify
```
./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay -Screen fill
```
Expected: `KUNIO SMOKE OK`, `VIDEO ok`; screenshots show the sprite frame; the developer accepts the look.

## Done when
- [x] The frame past the 640x256 cap is a pattern of the game's character sprites, built at run time from the loaded content pack; nothing derived from the ROM is committed.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E19.j: …`.
