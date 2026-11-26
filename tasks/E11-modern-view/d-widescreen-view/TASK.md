---
id: E11.d
title: Widescreen view: 16:9 canvas, field on top, HUD area at the bottom
status: todo
estimate: 60m
depends: E11.b, E11.c, E11.h
scope: src/Game.Presentation/Modern/ModernView.cs; tests/Game.Presentation.Tests/ModernViewTests.cs; E11-modern-view/d-widescreen-view/
owner:
assignee: claude
needs: rom
---

# E11.d Widescreen view: 16:9 canvas, field on top, HUD area at the bottom

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`ModernView` composes `FieldLayer` and `SpriteLayer` into a 16:9 canvas at NES pixel scale: the field on top, wider than 256 pixels and centred on the game's camera, with a reserved bottom HUD strip (E14.f).

## Context
Developer's decisions:
- 16:9 shows more of the game, and the players' sprites keep their size;
- the HUD is a panel at the bottom, as on the T358 screenshot;
- canvas proposal from E11.a (`MODERN_VIEW.md` §2): **416 × 234** (16:9), the field area 416 × 184 (the original's
  field lines 0-183 above the HUD split) and a 50-line HUD panel;
- the view X = camera X + 128 − 208, clamped to 0..608, so the view stays inside the 1024 px field data.

Beyond the field edges the view shows what the field data has, or a neutral border.

## Read first
- `research/notes/MODERN_VIEW.md`; `godot/Scripts/Settings/VideoApplier.cs` (how the canvas is scaled).

## Steps
1. Choose the canvas (width, height, HUD height) and document it.
2. View X = `WideView.Left` from Core (E11.g), the same window that decides visibility; the same Y as the classic view.
3. 4:3 mode: the same layers with a 256-pixel window (used by E11.f).
4. Tests: the 256-pixel centre of the 16:9 view equals the 4:3 view; the extra margins show the field and the objects that are there.

## Do not
- Do not move the camera logic into Core; the camera stays the game's.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [ ] 16:9 canvas defined and tested; sprites unscaled.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E11.d: …`.
