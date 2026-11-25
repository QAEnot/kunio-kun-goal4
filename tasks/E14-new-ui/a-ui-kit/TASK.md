---
id: E14.a
title: UI kit: pixel text (RU/EN), option rows, pad navigation, NES-style screens
status: todo
estimate: 60m
depends: E15.a
scope: godot/Scripts/Ui/; godot/Scenes/Ui/; E14-new-ui/a-ui-kit/
owner:
assignee: claude
needs: 
---

# E14.a UI kit: pixel text (RU/EN), option rows, pad navigation, NES-style screens

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A small UI kit for all new screens: pixel text in the pack font, a row of options with the selected one highlighted (white vs teal as on the screenshots), section headers with an icon, pad and keyboard navigation (general screens follow player 1, a team's own screen follows that team's captain: 1© team 1, 2© team 2), and a screen base class.

## Context
Every new screen (E14.b-f) uses it. Text comes from the string tables (E15.a).

## Read first
- Screenshots `0EiToiAia7`, `mUqfcNAjMt`, `NamXgpiFwh`; `godot/Scripts/Input/PadReader.cs`.

## Steps
1. Text renderer for the pack font at NES pixel scale; `OptionRow`, `Header`, `Screen` base.
2. Navigation: up/down rows, left/right values, A confirm, B back; any pad.
3. Smoke: a test screen renders and navigates with synthetic input.

## Do not
- Do not use Godot's default theme fonts in game screens.

## Verify
`./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay` passes.

## Done when
- [ ] Kit used by a test screen; smoke passes.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E14.a: …`.
