---
id: E12.d
title: T358 overtime, pause owner and countdown, HUD data (minimap, weather meters)
status: done
estimate: 60m
depends: E12.b
scope: research/notes/T358-MATCH.md; E12-t358-research/d-overtime-pause-hud/
owner:
assignee: claude
needs: rom
---

# E12.d T358 overtime, pause owner and countdown, HUD data (minimap, weather meters)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Documented: overtime (2 halves, length 30 s-2 min), the pause label with the player who paused and the 5-second countdown after resume, and the data behind the HUD: time, half 1-4, match and series score, minimap (human numbers, bot dots, ball), wind direction and the weather meters.

## Context
E13.d/f and E14.f port these. The screenshot `gbCl9D9pjH` shows the HUD.

## Read first
- `research/notes/T358.md`.

## Steps
1. Ask the developer the concrete questions of this card (list them in `NOTES.md` with the answers); for what they answer, use the answer plus the original ROM and skip the hack.
2. Trace a tied match into overtime; a pause by pad 2; a minute of play with weather.
3. Locate the HUD drawing code and its RAM inputs; the minimap scale.

## Do not
- Do not port yet.

## Verify
Note complete.

## Done when
- [x] Overtime, pause and HUD inputs documented (minimap scale not found, see NOTES.md).
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E12.d: …`.
