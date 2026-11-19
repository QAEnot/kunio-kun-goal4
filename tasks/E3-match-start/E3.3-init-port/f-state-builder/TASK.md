---
id: E3.3.f
title: Build a match state from verified startup components
status: todo
estimate: 60m
depends: E3.2, E3.3.a, E3.3.c, E3.3.d, E3.3.e, E3.3.e.1, E3.3.e.2, E3.3.g
scope: src/Game.Core/ClassicMatch.cs; src/Game.Core/Start/ClassicStartStateBuilder.cs; tests/Game.Core.Tests/Start/ClassicStartStateBuilderTests.cs; tasks/E3-match-start/E3.3-init-port/f-state-builder/
owner:
needs: rom
---

# E3.3.f

Read `research/notes/MATCH_START.md` and `MATCH_OPTIONS.md`, this group's GROUP.md,
root AGENTS.md and tasks/README.md before claiming. Addresses are source banks.

## Goal and acceptance

Compose the resolved initialization profile and routine ports into a deterministic first-kickoff-entry state. Wire ClassicMatch.NewMatch after the E3.2 API exists. Support only profiles/modes whose ordering and inherited state have evidence; reject other branches clearly. Do not use captured RAM as production input or hard-code private snapshot bytes. Preserve the distinction between options-selected and random environment, supply explicit RNG seed semantics and ensure screen0/sub0 is before kickoff setup. Compare byte by byte with menu-only E3.4 reference snapshots with a justified interrupt mask; full matches are not required to validate this boundary. If E3.3.e exposes unresolved profile leaves, add them to depends before implementation; do not silently replace missing data with zeros.

## Finish

Record evidence, changed files, supported and unsupported paths, test commands/results
and follow-ups in NOTES.md. Run `python scripts/tasks.py --check` and `git diff --check`.
Only commit after the relevant checks pass. Keep private ROM/snapshots/traces ignored.
