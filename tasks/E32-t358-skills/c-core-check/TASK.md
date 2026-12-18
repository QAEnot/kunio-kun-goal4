---
id: E32.c
title: Core - T358 skill check (A03F) and its flags
status: done
estimate: 60m
depends: E32.b
scope: src/Game.Core/; tests/Game.Core.Tests/; tasks/E32-t358-skills/c-core-check/
owner:
assignee:
needs:
---

# E32.c Core - T358 skill check (A03F) and its flags

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
`ClassicAirMovement.Skill` follows T358 under `MatchRules`: no wind grant, `$0740`, the reduced $08 table, the $02 conditions, `$0785`; with the flag writers.

## Context
E32 (GROUP.md): the developer wants the skills as in T358. Registry: `research/notes/T358-SKILLS.md`. Pattern of a T358 rule in Core: `T358Bots`. Switched by a Core option like `T358Supers` (the setting comes in E32.f); classic flow keeps the original (GROUP.md).

## Read first
- `src/Game.Core/ClassicAirMovement.cs` (`Skill`).
- E32.a/b `NOTES.md`.

## Steps
1. A `T358Skills` switch (pattern `src/Game.Core/Flow/T358Supers.cs`, its snapshot bytes in `ClassicMatch`), default on in `MatchRules` matches.
2. Literal ports of A03F and the flag writers.
3. Tests per bit, set and clear, and per T358-only condition.

## Do not
- Do not change the movement handlers (E32.d).

## Verify
`python scripts/task.py test Game.Core.Tests "T358Skills|ClassicAirMovement"`; classic replay test unchanged.

## Done when
- [ ] Tests green.
- [ ] `NOTES.md` written; committed `E32.c: …`.
