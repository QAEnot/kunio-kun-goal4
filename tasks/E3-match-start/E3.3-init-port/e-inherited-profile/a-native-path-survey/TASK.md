---
id: E3.3.e.1
title: Inventory and split the native menu path from power-on to the first kickoff
status: todo
estimate: 60m
depends: 
scope: tasks/E3-match-start/E3.3-init-port/e-inherited-profile/a-native-path-survey/
owner: 
assignee: claude
needs: rom, mesen
---

# E3.3.e.1 Inventory and split the native menu path from power-on to the first kickoff

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`research/notes/MATCH_START.md`, `research/notes/MATCH_OPTIONS.md`, `tasks/E3-match-start/GROUP.md` and the
`NOTES.md` of every finished E3 leaf you depend on. Addresses are source banks (`05:929B` = bank 05).

## Goal
A complete inventory of the routines on the way from RESET through the title screen and the menus to the first kickoff entry that Core does not port yet, and new port leaves (≤ 60 min each, disjoint scopes, card format) that together make that path native.

## Context
E3.3.e found that the default start profile includes title/attract memory clears (02:AE49, 02:AC4B), 607 main-loop iterations and 616 RNG calls before the first kickoff, and that Core delegates the title screen (07:C25D) and the menus before confirmation (outside sub-screen 4) to unported leaves. The inherited RAM can only be derived honestly by running those menus natively. **These menus are also the game's real menus in the Godot client** (plan: docs/EXECUTION_PLAN.md), so the inventory must cover every screen reachable with any pad input, not only the default route; mark which routines the default route needs first.

## Read first
- `tasks/E3-match-start/E3.3-init-port/e-inherited-profile/NOTES.md` and `TASK.md` (why this split exists)
- `research/notes/MATCH_START.md` (route, probes of E3.1.a), `tasks/E3-match-start/E3.1-survey/a-init-chain/NOTES.md`
- `src/Game.Core/ClassicMatchStep.cs` (how screens `$58`/`$59` dispatch; which leaves go to the host)
- `src/Game.Core/Start/*.cs` (already ported start pieces), `src/Game.Core/ClassicHalfTimeMenu.cs` (a ported menu: the model to follow)
- `python research/tools/asm.py reach <bank> <address>` for each routine you inventory

## Steps
1. Reproduce the E3.1.a route (its NOTES.md tells which private probes/captures were used) and list, in order, every
   screen `$58`/sub-screen `$59` the game passes from RESET (07:FD8F) to the first `$58 = 0, $59 = 0` step: title 07:C25D,
   screen 2 sub-screens 0..3, 02:AE49/AC4B clears, 05:8640/86B3 defaults, 05:B3D8/BB47 initial reset, opponent
   confirmation, final menu entry. Then add every other sub-screen reachable from these menus with other inputs.
2. For each routine not ported in Core: ROM range, callers, inputs (pads, RNG, RAM), RAM written (including scratch),
   PPU/NMI waits it contains, the complete-call oracle boundary (entry and the instruction where a ROM test stops), size
   (`asm.py reach`), and which existing Core ports it can reuse.
3. Write the inventory as a table in `NOTES.md` of this folder, with the dependency graph between routines.
4. Create the port leaves as sub-folders of this folder (`a-<name>/TASK.md`, `b-<name>/TASK.md`, …, ids
   `E3.3.e.1.a`, `E3.3.e.1.b`, …) in the card format of tasks/README.md, using `tasks/TEMPLATE.md`. Each leaf: one new file
   `src/Game.Core/Start/Classic<Name>.cs` and one `tests/Game.Core.Tests/Start/<Name>Tests.cs` (ROM differential test of
   the complete call, all non-stack RAM compared), ≤ 60 minutes, dependencies between them explicit.
5. Edit `../b-profile-acceptance/TASK.md` (E3.3.e.2): add every new leaf id to its `depends:`.
6. Run `python scripts/tasks.py --check`: no errors, no new warnings.

## Do not
- Do not write port code in this task (only the inventory and the cards).
- Do not substitute an interpreter, a snapshot template or unexplained zero RAM for native startup semantics.
- Do not edit files outside this folder except `../b-profile-acceptance/TASK.md` (`depends:` line only).

## Verify
```
python scripts/tasks.py --check
python scripts/tasks.py --ready      # the new leaves without dependencies appear here
git diff --check
```

## Done when
- [ ] Inventory table and dependency graph in `NOTES.md`, every routine with its evidence anchor (ROM address).
- [ ] All new leaves in card format, ≤ 60 min, disjoint scopes; E3.3.e.2 depends on all of them.
- [ ] `NOTES.md`: evidence (ROM addresses, capture names), changed files, supported and unsupported paths, test
      commands with results (numbers), follow-ups.
- [ ] Private ROM, snapshots and traces stay git-ignored; nothing from them is committed.
- [ ] `status: done`, `owner:` empty, committed as `E3.3.e.1: <summary>` after the checks pass.
