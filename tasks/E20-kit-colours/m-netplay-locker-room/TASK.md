---
id: E20.m
title: "Netplay Tactics phase on the game's locker room with the Kit menu; В игру refused on a clash"
status: done
estimate: 60m
depends: E20.l
scope: godot/Scripts/Net/; godot/Scripts/Ui/Screens/; godot/Scripts/Boot/; godot/Scenes/; data/text/; tasks/E20-kit-colours/m-netplay-locker-room/
owner:
assignee: claude
needs: rom
---

# E20.m Netplay locker room with the Kit menu

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
In the Tactics phase each captain gets the locker room (`LockerRoomScreen`) with "Форма" (`KitScreen`, E20.j): changes
go out as MenuEdit 3 and are saved per team; "В игру" sets ready, refused with the red line and the cursor on "Форма"
while LobbyState reports a clash (E20.g's behaviour).

## Context
Developer, 2026-12-09: netplay follows the local flow. Tactics (line-up) is already a lobby phase (MenuEdit 5).

## Read first
- `LockerRoomScreen.cs`, `LockerRoomView.cs`, `KitScreen.cs`, `KitView.cs`; `godot/Scripts/Net/LobbyScreen.cs`;
  E20.k, E20.l NOTES.

## Steps
1. Locker room as the Tactics screen of a net captain (Тактика → MenuEdit 5, Форма → MenuEdit 3, В игру → ready).
2. The clash refusal from LobbyState; the host's start after everyone is ready.
3. `--smoke-netplay` passes; screenshot.

## Do not
- Do not edit files outside `scope:`. Do not change the protocol (E20.k).

## Verify
```
godot headless: --smoke-pack artifacts/packs/classic --smoke-netplay  (as E5.m NOTES)
```

## Done when
- [x] A net captain changes the kit in the locker room as offline; a clash refuses В игру.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E20.m: …`.
