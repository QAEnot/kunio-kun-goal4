---
id: E19.f
title: Presentation: fill canvas composition (drawn area, HUD band, frame mask, pillarbox)
status: todo
estimate: 60m
depends: E19.d
scope: src/Game.Presentation/Modern/ModernView.cs; src/Game.Presentation/Modern/Hud.cs; tests/Game.Presentation.Tests/Modern/FillCanvasTests.cs; tasks/E19-fill-view/f-fill-canvas/
owner:
assignee: claude
needs: rom
---

# E19.f Presentation: fill canvas composition (drawn area, HUD band, frame mask, pillarbox)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`ModernView` composes a canvas of any size ≥ 416 × 234 for any rule: the drawn area cropped from the rule area, the HUD band under it, the frame area marked, and screens without a field pillarboxed.

## Context
E19.a NOTES §2: `dw = min(cw, Rw)`, `dh = min(ch − 50, Rh)`, drawn left/top centred on `(camX + 128, camY + 92)`, clamped into the field; the field+HUD column centred in the canvas.

## Read first
- `src/Game.Presentation/Modern/ModernView.cs` (`Compose`), `Hud.cs` (`Width = 416`).
- `tasks/E11-modern-view/d-widescreen-view/NOTES.md`.

## Steps
1. `ModernView.Fill(cw, ch, rule)` → layout (field rect in the canvas, drawn field rect, HUD band rect); `Compose(presentation, frame, canvas, cw, ch)` writes field and HUD; frame pixels get a reserved index (e.g. 0xFF) for the client.
2. HUD band `dw × 50`: the HUD panel centred, the sides in its background.
3. Tests: the §3 table of E19.a (13 windows, layout numbers); the drawn area always lies in R; Wide canvas 416 × 234 equals today's compose pixel for pixel.

## Do not
- Do not edit files outside `scope:`.
- Do not change the 4:3 and 16:9 frames.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~Modern"
```
Expected: all pass.

## Done when
- [ ] `ModernView` composes a canvas of any size ≥ 416 × 234 for any rule: the drawn area cropped from the rule area, the HUD band under it, the frame area marked, and screens without a field pillarboxed.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E19.f: …`.
