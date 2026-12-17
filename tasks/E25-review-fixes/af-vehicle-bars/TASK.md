---
id: E25.af
title: "The presentation's vehicle is drawn over the bars outside the 4:3 picture; the vehicle decisions in DECISIONS.md"
status: done
estimate: 20m
depends: E25.ae
scope: godot/Scripts/Ui/VersusArt.cs; godot/Scripts/Loop/MatchRunner.cs; docs/DECISIONS.md; tasks/E25-review-fixes/af-vehicle-bars/
owner:
assignee: claude
needs:
---

# E25.af The vehicle is drawn over the bars outside the 4:3 picture

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Developer 2026-12-17: in the game the vehicle is not drawn outside the 4:3 area. It is drawn over the whole window, the bars too. The
developer's vehicle decisions (E25.f, E25.ac-ae) are lines in `docs/DECISIONS.md`.

## Context
`MatchRunner` draws `VersusArt.Draw` (picture and vehicle) and then `Backdrop.FillPillarbox`, which paints the bars beside the 256-px
picture in its edge colour, over the vehicle. The weather smoke's shot does not fill the bars, so it showed the vehicle.

## Read first
- `godot/Scripts/Ui/VersusArt.cs`, `godot/Scripts/Loop/MatchRunner.cs` (the frame's drawing), `godot/Scripts/Video/Backdrop.cs`.

## Steps
1. `VersusArt.Draw(..., bool vehicle = true)`; `VersusArt.DrawVehicle(rgb, width, height)` draws the vehicle of the last `Draw`.
2. `MatchRunner`: `Draw(..., vehicle: false)`, then after the bars `DrawVehicle`.
3. `docs/DECISIONS.md` (section "Game flow, modes, UI"): one line.

## Do not
- Do not change the bars' colour rule.

## Verify
Client build and the client smoke (`task.py finish`).

## Done when
- [ ] Smoke passes; `NOTES.md` written; `status: done`, owner cleared, committed with `E25.af: …`.
