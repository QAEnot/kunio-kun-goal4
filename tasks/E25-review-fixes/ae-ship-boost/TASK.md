---
id: E25.ae
title: "The presentation's ship gets a speed factor of its own, reaching the window's left edge"
status: todo
estimate: 15m
depends: E25.ad
scope: godot/Scripts/Ui/VersusArt.cs; tasks/E25-review-fixes/ae-ship-boost/
owner:
assignee: claude
needs:
---

# E25.ae The presentation's ship gets a speed factor of its own

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Developer 2026-12-17: the ship (the slowest vehicle) reaches the window's left edge before the versus screen ends, on every width.

## Context
E25.ad: the speed is the original's × width / 256. The ship (¼ px a frame on 256) stops 26 px short of the left edge on 4:3, 42 px on
16:9. The screen is lit until about frame 896 ($05D2 = $38 counted every 16 frames, E14.m), then fades out (922 steps in all).

## Read first
- `godot/Scripts/Ui/VersusArt.cs` (`Motion`, `Vehicle`).

## Steps
1. A factor per vehicle in `Motion`: the ship 6/5 (its front at the left edge at frame about 853), the jeep and the plane 1.

## Do not
- Do not change the jeep's and the plane's motion.

## Verify
Client build and the client smoke (`task.py finish`).

## Done when
- [ ] Smoke passes; `NOTES.md` written; `status: done`, owner cleared, committed with `E25.ae: …`.
