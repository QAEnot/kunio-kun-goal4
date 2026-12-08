---
id: E20.d
title: Client: kit choice in the locker room before the match; the match draws the match kits
status: done
estimate: 60m
depends: E20.b, E20.c
scope: godot/Scripts/Ui/Screens/; godot/Scenes/Ui/Kit.tscn; godot/Scripts/Debug/FlowPilot.cs; godot/Scripts/Boot/; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Video/PpuFrameSource.cs; data/text/; scripts/Test-GodotClient.ps1; tasks/E20-kit-colours/d-client-kit-choice/
owner:
assignee: claude
needs: rom
---

# E20.d Client: kit choice in the locker room before the match; the match draws the match kits

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Human captains choose their team's kit in the locker room before the first half; AI sides get the default; the match draws `MatchKits` after the clash rule.

## Context
E20.a NOTES §4 (developer: the captain chooses, before the match only, the guest side changes on a clash).

## Read first
- `tasks/E20-kit-colours/a-design/NOTES.md` §4.
- `godot/Scripts/Ui/Screens/LockerRoomView.cs` and its sub-screens (E14.h).
- `MatchRunner` and `PpuFrameSource.UseKits`.

## Steps
1. A "Kit" item in the locker room when `Half == 1`: the team's kit names (E20.b) with a shirt and shorts swatch; RU/EN texts.
2. `KunioSession.MatchKits` built at match start from the choices (AI: default), `KitClash.Resolve` applied; `PpuFrameSource` calls `SetMatchKits`.
3. Smoke: the locker room choice, and a same-team match (`allowSameTeam`) with different side colours; screenshots of a clash case for the developer.

## Do not
- Do not edit files outside `scope:`.
- Do not put kits into the gameplay hash or into `MatchConfig`.

## Verify
```
./scripts/Test-GodotClient.ps1 -Flow
```
Expected: `KUNIO SMOKE OK`; the flow reaches the results; screenshots made.

## Done when
- [x] Human captains choose their team's kit in the locker room before the first half; AI sides get the default; the match draws `MatchKits` after the clash rule.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E20.d: …`.
