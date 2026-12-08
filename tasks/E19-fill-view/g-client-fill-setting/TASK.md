---
id: E19.g
title: Client: the fill screen setting, scale rule and a canvas that follows the window
status: todo
estimate: 60m
depends: E19.c, E19.f
scope: godot/Scripts/Settings/; godot/Scripts/Video/PpuFrameSource.cs; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Boot/; godot/Scenes/Options.tscn; scripts/Test-GodotClient.ps1; tasks/E19-fill-view/g-client-fill-setting/
owner:
assignee: claude
needs: rom
---

# E19.g Client: the fill screen setting, scale rule and a canvas that follows the window

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The Screen option has a third value "fill"; a fill match uses `ClassicViewRule.Fill`, and the picture fills the window with the integer scale rule; resizing the window changes the canvas at once.

## Context
E19.a NOTES §2 (k rule, canvas, fractional fit below 416 × 234). E11.e added `ScreenFormat`, `VideoApplier.Picture/Layout` and the rule at match start.

## Read first
- `tasks/E11-modern-view/e-client-toggle/NOTES.md`.
- `godot/Scripts/Settings/VideoApplier.cs`, `ClientSettings.cs`, `SettingsStore.cs`, `OptionsScreen.cs`; `PpuFrameSource.cs`; `MatchRunner.cs`.

## Steps
1. `ScreenFormat.Fill`, stored as `fill`, the Options row text (RU/EN through the localisation tables).
2. `VideoApplier.FillScale(W, H)` → (k, cw, ch, offset); smoke cases for the E19.a §3 table.
3. Canvas texture resized on `SizeChanged`; `ModernView.Compose` with (cw, ch); frame pixels black until E19.h.
4. Rule Fill in the match config at match start; `--smoke-screen fill`; `Test-GodotClient.ps1 -Screen fill`.

## Do not
- Do not edit files outside `scope:`.
- Do not draw the decorative frame (E19.h).

## Verify
```
./Godot4/Godot_v4.7.2-stable_mono_win64_console.exe --headless --path godot -- --smoke-pack "E:/kunio-kun/artifacts/packs/classic"
```
Expected: `KUNIO SMOKE OK`, `KUNIO SMOKE VIDEO ok`; `-Screen fill` run reports the canvas size.

## Done when
- [ ] The Screen option has a third value "fill".
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E19.g: …`.
