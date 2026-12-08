---
id: E19.d
title: Presentation: field view and sprites of the rule area at any size (Fill 640 x 256)
status: done
estimate: 60m
depends: E19.b
scope: src/Game.Presentation/ClassicPresentation.cs; src/Game.Presentation/Modern/FieldLayer.cs; src/Game.Presentation/Modern/SpriteLayer.cs; src/Game.Presentation/Modern/T358Players.cs; tests/Game.Presentation.Tests/Modern/FillViewTests.cs; tasks/E19-fill-view/d-presentation-fill-view/
owner:
assignee: claude
needs: rom
---

# E19.d Presentation: field view and sprites of the rule area at any size (Fill 640 x 256)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Under Fill the presentation renders the whole rule area R (640 × 256 at `FillView.Left/Top`) with sprites; Classic and Wide stay pixel-equal.

## Context
E19.a NOTES §4: the presentation renders R; the composer (E19.f) crops what a window shows. Today `FieldLines = 184` is a constant and the top is `camY`.

## Read first
- `src/Game.Presentation/ClassicPresentation.cs` `RenderField`, `FieldViewWidth`, `FieldLines` users (grep).
- `Modern/SpriteLayer.cs` (drops parts below line 184), `Modern/FieldLayer.cs` `Render`, `EnterView`.

## Steps
1. Replace the constant height by `FieldViewHeight` (184 for Classic and Wide, 256 for Fill) and `FieldViewWidth` (640 for Fill); the view top is `FillView.Top` under Fill. Keep `FieldLines` for the HUD split.
2. Sprite parts are clipped to the view rectangle (top and height), not to line 184.
3. Test `FillViewTests`: a Fill match, 2500 steps: every frame's view equals the field layer at R plus the sprites; every object Core marks visible and inside R is drawn; Classic/Wide tests still pass.

## Do not
- Do not edit files outside `scope:`.
- Do not compose the canvas (E19.f) or the weather (E19.e).

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~Modern"
```
Expected: all pass; existing Modern tests unchanged.

## Done when
- [x] Under Fill the presentation renders the whole rule area R (640 × 256 at `FillView.Left/Top`) with sprites.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E19.d: …`.
