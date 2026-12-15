---
id: E25.f
title: The presentation's vehicle crosses the whole window
status: todo
estimate: 30m
depends: E25.e
scope: godot/Scripts/Ui/VersusArt.cs; tasks/E25-review-fixes/f-vehicle-edge/
owner:
assignee: claude
needs: 
---

# E25.f The presentation's vehicle crosses the whole window

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
On a window wider than 256 px the vehicle (after team select and weather) enters at the window's right edge and
leaves at its left edge (developer 2026-12-15: it started inside the window and showed a piece on the far side, the
256-px screen's byte wrap). Speed and frames as before (E18.o).

## Verify
Client build and the client smoke (`task.py finish`).

## Done when
- [ ] Smoke passes; `NOTES.md` written; `status: done`, owner cleared, committed with `E25.f: …`.
