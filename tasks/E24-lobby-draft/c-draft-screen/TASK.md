---
id: E24.c
title: "Client: the draft screen (common list in the middle, two teams' positions, cursor, Ready, Reset)"
status: done
estimate: 60m
depends: E24.b
scope: godot/Scripts/Net/; godot/Scripts/Ui/; godot/Scenes/; data/text/; src/Game.Net/Lobby/Lobby.cs; tests/Game.Net.Tests/Lobby/; tasks/E24-lobby-draft/c-draft-screen/
owner:
assignee: claude
needs: rom
---

# E24.c Client: the draft screen

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E24-lobby-draft/GROUP.md`.

## Goal
The lobby's Room phase shows the draft in the game's style: the common list in the middle, side 0's six positions on the
left, side 1's on the right, a cursor moved with the pad. A captain: A on a name selects it (the name changes state), A on
an own position places it (or swaps, or returns it with the list), A on another name with nobody selected offers
"Передать капитанство?" Yes / No; items "Готово" and "Сброс" (the other captain gets "Сбросить составы?" Yes / No).
Others watch: turn, selections, ready marks. RU/EN texts.

## Context
E24.b runs the rules on the server. The game's UI kit is used from the start, so E22.l does not redo this screen.

## Read first
- E24.a and E24.b NOTES; docs/NETPLAY.md §5.
- `godot/Scripts/Net/LobbyScreen.cs`, `NetSession.cs`; the UI kit and a menu screen built with it (e.g.
  `godot/Scripts/Ui/Screens/LockerRoomScreen.cs`).

## Steps
1. `DraftScreen` (pure drawing and cursor, events for the requests) and its net driver in `LobbyScreen`/`NetSession`.
2. The host's settings item stays reachable in the Room.
3. Texts in `data/text/` (RU and EN).
4. Screenshot with three or more players; `--smoke-netplay` still passes (E24.d extends it).

## Do not
- Do not edit files outside `scope:`. Do not change the protocol (E24.b).

## Verify
```
python scripts/task.py test Game.Presentation.Tests "Draft"
```
Expected: pass; Godot smoke and `--smoke-netplay` pass.

## Done when
- [x] A captain drafts with the pad alone; the others see the same state.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E24.c: …`.
