---
id: E19.i
title: Frame-time check of the fill views, as E11.f
status: done
estimate: 60m
depends: E19.e, E19.g
scope: scripts/Test-GodotClient.ps1; godot/Scripts/Loop/MatchRunner.cs; src/Game.Presentation/Modern/; tasks/E19-fill-view/i-fill-performance/
owner:
assignee: claude
needs: rom
---

# E19.i Frame-time check of the fill views, as E11.f

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Measured frame time of Fill (640 × 256 rendered) against 16:9, and fixes if a play frame's work exceeds the E11.f numbers.

## Context
E11.f: 16:9 field view 0.51 ms, console frame 0.87 ms per frame; Fill renders 2.14× the field pixels.

## Read first
- `tasks/E11-modern-view/f-performance/NOTES.md`.

## Steps
1. `-Perf -Screen fill` (60 s) at 1920×1080 and 5120×1440 windows; compare mean, max, frames > 8 ms with `-Screen wide`.
2. If Fill is slower by more than the field share, profile `FieldLayer.Render`/`SpriteLayer` and fix.

## Do not
- Do not edit files outside `scope:`.
- Do not change gameplay.

## Verify
```
pwsh ./scripts/Test-GodotClient.ps1 -Play -Perf -Autoplay -Screen fill
```
Expected: numbers recorded; no regression of 16:9.

## Done when
- [ ] Measured frame time of Fill (640 × 256 rendered) against 16:9, and fixes if a play frame's work exceeds the E11.f numbers.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E19.i: …`.
