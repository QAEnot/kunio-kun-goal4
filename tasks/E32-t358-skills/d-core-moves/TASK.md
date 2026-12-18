---
id: E32.d
title: Core - T358 skill moves (Drill hook, Krutyshka handler) and the shot from the ball
status: done
estimate: 60m
depends: E32.c
scope: src/Game.Core/; tests/Game.Core.Tests/; tasks/E32-t358-skills/d-core-moves/
owner:
assignee:
needs:
---

# E32.d Core - T358 skill moves (Drill hook, Krutyshka handler) and the shot from the ball

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
The $31 hook (Drill), the $5B handler with `$9EBF` and no team facing, the Spinner counter, as in T358; the shot from the ball checked.

## Context
E32 (GROUP.md): the developer wants the skills as in T358. Registry: `research/notes/T358-SKILLS.md`. The developer expects the shot from the ball to work once the skills match T358.

## Read first
- E32.a/b `NOTES.md`; `src/Game.Core/ClassicAirMovement.cs` case $5B, `ClassicPadRouter`.

## Steps
1. Port the patched code under `T358Skills`.
2. Tests against the probe chains of E32.b.
3. Play the shot from the ball in the client; if it differs from E32.b, write it down for the developer.

## Do not
- Do not touch supers (E23).

## Verify
`python scripts/task.py test Game.Core.Tests "T358Skills"`; client smoke by `task.py finish`.

## Done when
- [ ] Tests green; shot from the ball checked.
- [ ] `NOTES.md` written; committed `E32.d: …`.
