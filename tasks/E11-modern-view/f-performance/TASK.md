---
id: E11.f
title: No frame drops: frame-time budget under the heaviest scenes
status: done
estimate: 60m
depends: E11.e
scope: godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Video/PpuFrameSource.cs; scripts/Test-GodotClient.ps1; E11-modern-view/f-performance/
owner:
assignee: claude
needs: rom
---

# E11.f No frame drops: frame-time budget under the heaviest scenes

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The client keeps every host frame under 8 ms in the heaviest scenes (screen loads, crowded play, weather) on the developer's PC. The `--audio-log` HITCH report shows none.

## Context
E4.11 measured 23-34 ms host frames at screen loads (10-30 NMI frames rendered at once). The developer's point 2: no frame drops at all.

## Read first
- `tasks/E4-client/E4.11-sound-requests/NOTES.md` (Handoff).

## Steps
1. Render lazily: keep each queued frame's layer inputs and draw on take, or step on a worker thread with streaming frames. Choose with measurements.
2. Smoke option `-Perf`: a 60 s power-on autoplay run fails when a host frame exceeds 8 ms of work after the first second.

## Do not
- Do not drop or merge console frames.

## Verify
`./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay` passes. `-Perf` reports max work ≤ 8 ms.

## Done when
- [x] No HITCH lines in a 60 s run through screen changes (after the first 0.31 s).
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E11.f: …`.
