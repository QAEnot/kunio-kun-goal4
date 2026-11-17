---
id: E2.1.a
title: Capture plan for modes, weather and teams
status: todo
estimate: 45m
depends: E3.1.b
scope: scripts/Invoke-B6ModeCapture.ps1; research/mesen/b6_*.lua; tasks/E2-coverage/E2.1-mode-captures/a-plan/
owner:
needs: rom, mesen
---

# E2.1.a Capture plan and scripts

## Goal
Scripts that record match windows for configurations not covered yet: `$57` mode bits (vs CPU,
2 humans, the bit-5 series, bit 6, bit 7), rain/wind (`$0494`), ground/wetness (`$05FB`), at least
6 different team pairs. Use the option map from E3.1.b.

## Context
Existing tooling to copy: `scripts/Invoke-B5EventCapture.ps1`, `research/mesen/b5_scout.lua`,
`research/mesen/b5_capture.lua`, notes in `research/notes/MATCH_EVENTS.md` (how savestates and
the seeded pad generator work). Mesen 2.1.1 (`Mesen2/`), `--testRunner` mode. Configurations are
chosen by driving the menus with scripted pads from power-on, or by poking option bytes in a
savestate before the match starts (document which; prefer menus).

## Done when
The scripts run headless and produce at least one capture per configuration (files stay
private in `research/traces/`); `NOTES.md` lists the configurations and frame windows.
