---
id: E25.ac
title: "The presentation's vehicle is drawn whole and enters from the window's right edge"
status: done
estimate: 30m
depends: E25.ab
scope: godot/Scripts/Ui/VersusArt.cs; tasks/E25-review-fixes/ac-vehicle-whole/
owner:
assignee: claude
needs:
---

# E25.ac The presentation's vehicle is drawn whole and enters from the window's right edge

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Developer 2026-12-17 (after E25.f): the vehicle's upper tiles are not drawn, and it still does not start at the edge. The whole vehicle
is drawn; at t = 1 its front (left) edge is at the window's right edge; it wraps once it has left past the left edge. Speed and frames
as E18.o.

## Context
E25.f draws the vehicle into a band from y 184 (VehicleY − 16) and starts its anchor at width − 2. The records (frames $0C-$14, mirrored
placing x − Dx − 8) reach 48 px above the anchor (y 153) and 56-72 px left of it, 24-32 px right: the band clips the top and the vehicle
starts 56-72 px inside the window.

## Read first
- `godot/Scripts/Ui/VersusArt.cs` (`Vehicle`), `godot/Scripts/Ui/MenuSprites.cs` (placing), `T358SpriteImage.ObjectFrame`.

## Steps
1. In `Create`, measure the vehicle's three frames (left, right, top of the pieces).
2. The band starts at the top piece's row; the anchor starts at width − left; the wrap span is width + the vehicle's width.

## Do not
- Do not change the speeds, frames or the 256-px picture.

## Verify
Client build and the client smoke (`task.py finish`).

## Done when
- [ ] Smoke passes; `NOTES.md` written; `status: done`, owner cleared, committed with `E25.ac: …`.
