---
id: E19.a
title: Design: fill view sizes, cap and frame, and its relation to the match's view rule
status: done
estimate: 60m
depends: 
scope: tasks/E19-fill-view/
owner:
assignee: claude
needs: user
---

# E19.a Design: fill view sizes, cap and frame, and its relation to the match's view rule

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A design in `NOTES.md`, agreed with the developer, for the "fill" screen setting, and the leaves that implement it
(at most 60 minutes each, disjoint scopes, `assignee: claude`).

## Context
E19 `GROUP.md` (the developer's decisions). Today: `ClassicViewRule { Classic, Wide }` in Core
(`src/Game.Core/Modern/WideView.cs`, fixed 416 px wide), part of `MatchConfig` and its flags byte
(`src/Game.Core/Flow/MatchConfig.cs`); `ModernView` and `SpriteLayer` in `src/Game.Presentation/Modern/`;
`ScreenFormat { Classic, Wide }` and the layout in `godot/Scripts/Settings/` (`ClientSettings`, `VideoApplier`);
`PpuFrameSource`; HUD band (E11.d, E14.f).

## Read first
- `research/notes/MODERN_VIEW.md` (all), E11.a/d/e/f/g/h `NOTES.md`.
- `src/Game.Core/Modern/WideView.cs`, `ClassicSpriteVisibility.cs`, `MatchConfig.cs`.
- `godot/Scripts/Settings/VideoApplier.cs`, `ClientSettings.cs`; `godot/Scripts/Video/PpuFrameSource.cs`.
- `docs/` netplay spec of E5.a (how match settings and the hash are shared).

## Steps
1. Answer, with numbers: the picture size for a window W × H (pixel scale rule: integer or fractional, minimum
   height); the cap (aspect ratio and the largest field area); what fills the window past the cap (frame); the
   vertical extent available in the field data and the camera's vertical limits.
2. Compatibility: the window must not change the simulation. Compare (a) one match rule = the capped area (clients
   with smaller windows draw a part of it), (b) the rule stays `Wide` and the extra area is picture only (objects
   outside it behave as off-screen), (c) a new rule value. Check what (b) shows for objects outside the rule in the
   original's off-screen behaviour. Recommend one.
3. Ask the developer the open questions (cap value, frame look) and record the answers.
4. Create the leaves (likely: Core/Presentation view of variable size; client setting, layout and frame; HUD band in
   the new layout; frame-time check as E11.f) and run `python scripts/tasks.py --check`.

## Do not
- Do not change code. Do not change `Classic` or `Wide` behaviour.

## Verify
`python scripts/tasks.py --check` passes; the developer agreed with the design.

## Done when
- [x] Design with numbers and the compatibility choice in `NOTES.md`; developer's answers recorded; leaves created.
- [x] `status: done`, owner cleared, committed with `E19.a: …`.
