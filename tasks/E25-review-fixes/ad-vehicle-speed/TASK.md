---
id: E25.ad
title: "The presentation's vehicle moves faster on a wider window (as far across it as on 4:3)"
status: done
estimate: 15m
depends: E25.ac
scope: godot/Scripts/Ui/VersusArt.cs; tasks/E25-review-fixes/ad-vehicle-speed/
owner:
assignee: claude
needs:
---

# E25.ad The presentation's vehicle moves faster on a wider window

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Developer 2026-12-17: on 4:3 (256 px) the vehicle keeps the original's speed; on 16:9 (416 px) or another width it is faster, so that
it gets as far across the window as on 4:3 before the versus screen ends.

## Context
E25.ac: the vehicle enters with its front at the window's right edge and moves at the original's speed (E18.o: ship ¼, jeep ⅜,
plane ½ px a frame); the versus screen lasts 922 steps (E14.m), so on a 416-px window it covers only 256/416 of the way it does on 4:3.

## Read first
- `godot/Scripts/Ui/VersusArt.cs` (`Vehicle`).

## Steps
1. The distance after t frames: (t + offset) × speed × width / (8 × 256), integer; equal to the original's at width 256.

## Do not
- Do not change the frames, the 256-px picture or the 4:3 motion.

## Verify
Client build and the client smoke (`task.py finish`).

## Done when
- [ ] Smoke passes; `NOTES.md` written; `status: done`, owner cleared, committed with `E25.ad: …`.
