---
id: E14.d
title: Match settings screen: half time, bot speed, start humidity
status: done
estimate: 60m
depends: E14.c
scope: godot/Scripts/Ui/MatchSettings.cs; godot/Scenes/Ui/MatchSettings.tscn; E14-new-ui/d-match-settings/
owner:
assignee: claude
needs: 
---

# E14.d Match settings screen: half time, bot speed, start humidity

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
As on `mUqfcNAjMt`: half time 2/3/4 min and a custom value (default 2 min), bot speed Normal/Fast/Turbo, field humidity 0-100 % in steps of 20.

## Context
Developer (2026-12-01): bot speed = difficulty. Normal = the original bots; Fast = decide and act faster, sometimes run, move slightly faster; Turbo = the same, faster still.

Fills `MatchConfig` (E13.a).

## Read first
- Screenshot `mUqfcNAjMt`.

## Steps
1. Screen and binding; the custom time editor (the underlined digit on the screenshot).

## Do not
- —

## Verify
`./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay` passes.

## Done when
- [x] Settings applied to the config.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E14.d: …`.
