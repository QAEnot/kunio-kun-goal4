---
id: E23.b
title: Core: ShotRule Original / Hack and the T358 super shots
status: done
estimate: 120m
depends: E23.a
scope: src/Game.Core/ClassicShot.cs; src/Game.Core/Flow/T358Supers.cs; src/Game.Core/Flow/MatchConfig.cs; src/Game.Core/Flow/MatchRules.cs; src/Game.Core/ClassicPadPoll.cs; src/Game.Core/ClassicMatch.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicBallMotion.cs; src/Game.Core/ClassicActionTransition.cs; tests/Game.Core.Tests/Flow/; tasks/E23-super-rules/b-core-shot-rule/
owner:
assignee: claude
needs: rom
---

# E23.b Core: ShotRule Original / Hack and the T358 super shots

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A match with rules has `ShotRule` (Original, Hack; default Hack). With Hack the super shots follow T358 (GROUP.md points as
confirmed by E23.a); with Original, and in every match without rules, the code path and results are the original's, bit for bit.

## Context
Pattern: `Flow/T358Passes.cs` (E17.c) reached through `ClassicStepState`. `ShotRule` is a match setting: `MatchConfig` version 3 with
one more byte (Read rejects unknown values), carried by `MatchRules`, constant during the match. State the hack keeps between frames
(`$0725/$0726`, `$0776`) goes into the snapshot like T358Passes.

## Read first
- `research/notes/T358-SUPERS.md` (E23.a); `src/Game.Core/ClassicShot.cs`; `src/Game.Core/Flow/T358Passes.cs`.

## Steps
1. `ShotRule` enum, `MatchConfig` v3 (+ tests of Write/Read, version 2 rejected or migrated: decide by the netplay version rule).
2. `Flow/T358Supers.cs`: zones, thresholds, per-character table, no-super window, forced facing, chain/physics/timer tables
   including the new supers and subtype $0A. Hack data that is not a small table comes from the pack (no ROM bytes in git).
3. Hooks in `ClassicShot` (ChooseSuper, SuperPhysics, NextSuper) and the step (window timer).
4. Tests: each difference, and Original unchanged (existing ClassicShot ROM tests pass).

## Do not
- Do not change the T358 passes or the classic game's path.

## Verify
`python scripts/task.py test Game.Core.Tests "ClassicShot|T358Supers|MatchConfig"`

## Done when
- [ ] Hack and Original covered by tests; existing shot tests green.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E23.b: …`.
