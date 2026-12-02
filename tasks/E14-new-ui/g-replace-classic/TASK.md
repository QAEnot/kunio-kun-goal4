---
id: E14.g
title: Replace the original menus in the client; keep them in Core for tests
status: done
estimate: 60m
depends: E14.e, E14.f, E14.h, E13.e
scope: godot/Scripts/Boot/; godot/Scenes/Boot.tscn; godot/Scenes/Ui/Results.tscn; godot/Scripts/Ui/Screens/Results*.cs; godot/Scripts/Debug/FlowPilot.cs; godot/Scripts/Loop/MatchRunner.cs; data/text/; scripts/Test-GodotClient.ps1; E14-new-ui/g-replace-classic/
owner:
assignee: claude
needs: rom
---

# E14.g Replace the original menus in the client; keep them in Core for tests

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The client goes boot → main menu → team select → settings → weather → match → results → next game of the series, with no original menu or title screen. The developer's capture start and the classic start stay as developer/test options only.

## Context
Developer, 2026-11-25: replace completely. Core's original menu code and its ROM/Mesen tests stay.

## Read first
- E4.8 notes (Play from power-on).

## Steps
1. Wire the flow; a results screen between games (series score, next pick).
2. Smoke: a CPU vs CPU minibattle runs end to end with synthetic input.

## Do not
- Do not delete the classic Core code or its tests.

## Verify
`./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay` passes. A new smoke `-Flow` plays a CPU vs CPU minibattle to its end.

## Done when
- [x] Whole new flow works end to end.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E14.g: …`.
