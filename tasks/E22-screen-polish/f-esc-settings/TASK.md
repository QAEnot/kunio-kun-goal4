---
id: E22.f
title: Esc opens the settings anywhere: offline match pauses, netplay keeps running, leave-room item
status: todo
estimate: 45m
depends: E22.e
scope: godot/Scripts/; data/text/; tasks/E22-screen-polish/f-esc-settings/
owner:
assignee: claude
needs: 
---

# E22.f Esc opens the settings anywhere: offline match pauses, netplay keeps running, leave-room item

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
Esc opens the settings screen over any screen; closing it returns where the player was. Decision 2026-12-09: an offline match pauses meanwhile; a network match keeps running (the own pad sends nothing) and "leave the room" is an item of the screen.

## Context
Today Esc leaves the network match at once (E5.m) and the settings are reachable only from the boot screen.

## Read first
- `godot/Scripts/Loop/MatchRunner.cs`, `godot/Scripts/Net/NetMatchRunner.cs`; E22.e.

## Steps
1. An overlay host for the settings screen (input goes to it while open).
2. Offline pause; netplay: no pause, neutral pad, leave item.
3. Smoke: open and close over a menu and a match.

## Do not
- Do not edit files outside `scope:`.
- Do not pause or desync a network match.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke and `--smoke-netplay` pass.

## Done when
- [ ] Esc opens the settings everywhere with the agreed match behaviour.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.f: …`.
