---
id: E18.j
title: Locker room as T358 02/84
status: done
estimate: 60m
depends: E18.f
scope: godot/Scripts/Ui/Screens/LockerRoomScreen.cs; godot/Scripts/Ui/Screens/LockerRoomView.cs; tasks/E18-t358-screens/j-locker-room/; src/Game.Content/Packs/T358Font.cs (the ♪ glyph); data/text/ru.json; data/text/en.json; research/notes/T358-SPRITES.md; godot/Scripts/Ui/UiCanvas.cs (board colour); godot/Scripts/Ui/UiScreenView.cs; godot/Scripts/Boot/RomPicker.cs (smoke)
owner:
assignee: claude
needs: rom
---

# E18.j Locker room as T358 02/84

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The locker room matches 02/84: "1й тайм" centred above the board, the board with frame, centre circle and legs, the coach and captain of the side whose turn it is (type 5, E18.d), menu items white when enabled and teal when disabled, "Музыка ♪", no team name line.

## Context
E18.c NOTES "Locker room 02/84". The Information item is enabled by E18.k.

## Read first
- `tasks/E18-t358-screens/c-survey/NOTES.md`, the section of this screen and "Common to every menu screen".
- The pair `artifacts/e18c/locker.png` (top: T358, bottom: client) and the T358 TXT files in `artifacts/t358/screens/`.

## Steps
1. Board and header positions.
2. Figures: side 0 frames D1/D2 (`locker-00`), side 1 the other coach (`locker-54`), via `MenuSprites`.
3. Item colours by enabled state; marker of the side.

## Do not
- Do not edit files outside `scope:`.
- Do not commit anything read from a ROM (E8 rule): hack graphics and texts come from the local pack.

## Verify
```
. ./scripts/Use-Godot.ps1; dotnet build godot/Kunio.Client.csproj
./scripts/Test-GodotClient.ps1 -Shots artifacts/client/screens
```
Then compare the new `flow-*` shot of the screen with the T358 capture (or rebuild the pair in `artifacts/e18c/`, E18.c NOTES).
Expected: flow ok; the screen's shot matches the E18.c table (positions within 1-2 px).

## Done when
- [x] Goal works; `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E18.j: …`.
