---
id: E25.ab
title: "Locker room figures wear the match's chosen kit"
status: todo
estimate: 30m
depends: E25.aa
scope: godot/Scripts/Ui/Screens/LockerRoomScreen.cs; godot/Scripts/Ui/Screens/LockerRoomView.cs; godot/Scripts/Ui/Screens/KitView.cs; godot/Scripts/Net/NetLockerView.cs; tasks/E25-review-fixes/ab-locker-kit/
owner:
assignee: claude
needs:
---

# E25.ab Locker room figures wear the match's chosen kit

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Developer 2026-12-17: the locker room shows a kit other than the chosen one. The coach and the captain (E18.j) wear the side's match
pick (field kit for the coach, keeper kit for the captain) offline and in netplay, and the Kit menu's change shows when it returns.

## Context
`LockerRoomScreen.Figures` draws both with `T358SpriteImage.MenuKits[side]` (the hack's boot kits), whatever team select or the Kit
menu picked (`MatchKitChoice.Picks`, offline; `LobbyState.Pick(team)`, netplay). Offline `LockerFigures.Side` is also the config team,
not the host-relative side. `KitView` stores its pick with the image team, which `MatchKitChoice.PicksFor`/`Clash` do not accept for a
mod team (they compare with `config.Team`).

## Read first
- `godot/Scripts/Ui/Screens/LockerRoomScreen.cs` (`Figures`, `LockerFigures`), `LockerRoomView.cs`, `KitView.cs`,
  `godot/Scripts/Net/NetLockerView.cs`, `godot/Scripts/Boot/MatchKitChoice.cs` (`Picks`, `PicksFor`).

## Steps
1. `LockerFigures(int Team, KitPick Kit, int Coach, int Captain)`; `Figures` draws `Kit.Field` / `Kit.Keeper`.
2. `LockerRoomView`: the side's pick from `MatchKitChoice` (filled by `PicksFor` when missing, as `KitView`), else `KitPick.Default`.
3. `NetLockerView`: `lobby.Pick(side)`.
4. `KitView`: keep the pick under `config.Team(Team)`.

## Do not
- Do not change the kit rules or the match's kits.

## Verify
Client build and the client smoke (`task.py finish`).

## Done when
- [ ] Smoke passes; `NOTES.md` written; `status: done`, owner cleared, committed with `E25.ab: …`.
