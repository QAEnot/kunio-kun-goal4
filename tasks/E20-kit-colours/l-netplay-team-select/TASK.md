---
id: E20.l
title: "Netplay team select on the game's team select screen, kits dressed as offline"
status: done
estimate: 90m
depends: E20.k
scope: godot/Scripts/Net/; godot/Scripts/Ui/Screens/; godot/Scripts/Boot/; godot/Scenes/; data/text/; tasks/E20-kit-colours/l-netplay-team-select/
owner:
assignee: claude
needs: rom
---

# E20.l Netplay team select on the game's screen

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
In the lobby's Team select phase each client shows `TeamSelectScreen` (E20.i) driven by LobbyState: the side's
captain picks the team (MenuEdit 2) and dresses the field player then the keeper with the same keys (Left/Right shirt,
Up/Down shorts, A next, B back), each change sent as MenuEdit 3; the other side's picks and kits appear live; the red
clash line; the captain's saved kit for the team is the start; the AI side's kit comes from the server.

## Context
Developer, 2026-12-09: netplay follows the local flow. Today the lobby shows plain Godot buttons (`LobbyScreen.cs`).

## Read first
- `godot/Scripts/Ui/Screens/TeamSelectScreen.cs`, `TeamSelectView.cs`; `godot/Scripts/Net/LobbyScreen.cs`,
  `NetSession.cs`; E20.k NOTES.

## Steps
1. A net driver for `TeamSelectScreen` (local edits → MenuEdits; LobbyState → the screen's picks, stages and kits;
   only the own side's captain steers, others watch).
2. Ready when the side is dressed; B before ready steps back.
3. `--smoke-netplay` passes; screenshot of the net team select.

## Do not
- Do not edit files outside `scope:`. Do not change the protocol (E20.k).

## Verify
```
godot headless: --smoke-pack artifacts/packs/classic --smoke-netplay  (as E5.m NOTES)
```

## Done when
- [x] A net captain picks the team and kit on the game's screen as offline; both clients see the same.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E20.l: …`.
