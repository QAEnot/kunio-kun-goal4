---
id: E14.e
title: Weather screen: rain, wind, ground, lightning, tornado
status: todo
estimate: 60m
depends: E14.d
scope: godot/Scripts/Ui/WeatherSettings.cs; godot/Scenes/Ui/WeatherSettings.tscn; E14-new-ui/e-weather/
owner:
assignee: claude
needs: 
---

# E14.e Weather screen: rain, wind, ground, lightning, tornado

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
As on `NamXgpiFwh`: Rain none/light/medium/strong/downpour, Wind none/light/medium/strong/storm, Ground grass/earth/sand, Lightning none/rare/medium/often, Tornado none/rare/medium/often. Then the match starts (`MatchStarter`).

## Context
Developer's answers of 2026-12-01 (`docs/EXECUTION_PLAN.md`) override the text below where they differ: rain and wind: 5 levels from off to maximum; lightning and tornado: off, rare, medium, often; default off; surface grass / ground / sand, default ground.

Values map to the engine's weather bytes (E12.b, E13.b).

## Read first
- Screenshot `NamXgpiFwh`; E12.b table.

## Steps
1. Screen, binding, start the match through `MatchStarter`.

## Do not
- —

## Verify
`./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay` passes.

## Done when
- [ ] A match starts with the chosen weather.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E14.e: …`.
