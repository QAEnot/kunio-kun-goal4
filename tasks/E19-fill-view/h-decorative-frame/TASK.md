---
id: E19.h
title: Client: decorative frame around the fill canvas (placeholder until the art is given)
status: todo
estimate: 60m
depends: E19.g
scope: godot/Scripts/Video/; godot/Assets/Frame/; tasks/E19-fill-view/h-decorative-frame/
owner:
assignee: claude
needs: user
---

# E19.h Client: decorative frame around the fill canvas (placeholder until the art is given)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The frame area of the fill canvas is drawn with a tiled decorative pattern; the art comes from the developer (a placeholder of our own until then, no ROM graphics).

## Context
Developer, 2026-12-08: past the cap a decorative frame (pattern or texture). E19.f marks frame pixels.

## Read first
- `tasks/E19-fill-view/a-design/NOTES.md` §2.
- E19.f/E19.g NOTES (frame index, canvas).

## Steps
1. Ask the developer for the art (tile size, palette, whether it follows the team colours or the stadium).
2. Draw the frame under the canvas in Godot (a tiled `TextureRect` behind, frame pixels transparent) or into the canvas; choose by cost.
3. Screenshots for the developer: 5120×1440, 1024×768, 800×600.

## Do not
- Do not edit files outside `scope:`.
- Do not commit ROM-derived graphics.

## Verify
```
./Godot4/Godot_v4.7.2-stable_mono_win64_console.exe --headless --path godot -- --smoke-pack "E:/kunio-kun/artifacts/packs/classic"
```
Expected: `KUNIO SMOKE OK`; the developer accepts the look.

## Done when
- [ ] The frame area of the fill canvas is drawn with a tiled decorative pattern.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E19.h: …`.
