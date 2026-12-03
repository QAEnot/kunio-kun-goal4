---
id: E8.g
title: The sparse-ROM stop (05:8DBB) and the endless locker room: no step after a match with rules is over
status: done
estimate: 120m
depends: E8.b
scope: src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicPrgRom.cs; data/rom-ranges.json; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Debug/FlowPilot.cs; godot/Scripts/Ui/Screens/LockerRoomView.cs; tests/Game.Presentation.Tests/; E8-rom-free-data/g-pack-gap-and-over/
owner:
assignee: claude
needs: rom
---

# E8.g The sparse-ROM stop (05:8DBB) and the endless locker room

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
No "Classic PRG byte ... is not in the content pack (sparse ROM)" stop and no endless locker room in the new modes.

## Context
Seen in the flow smokes of E17.c and E14.q (Korea vs Senegal): "Classic PRG byte 0x14D.. is not in the content pack", and a flow that
went MatchRunner > LockerRoom 15 times ("the locker room before half 2" again and again).

## Steps
1. Probes: parallel matches through the presentation on the full ROM with every ROM read recorded, compared with the pack
   (`SparseRomProbe`); parallel Godot flow runs with the locker room's path logged.
2. Fix the cause; add the missing byte to the inventory.

## Verify
`dotnet test tests/Game.Presentation.Tests --filter MatchOverTests`; the probe with `KUNIO_SPARSE_PROBE=<pack>`; flow runs.

## Done when
- [x] Fixed, test, `NOTES.md`, `status: done`.
