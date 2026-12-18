---
id: E32.b
title: T358 skills on the machine - probe of the seven skills
status: todo
estimate: 60m
depends: E32.a
scope: tests/Nes.Oracle.Tests/; research/notes/T358-SKILLS.md; tasks/E32-t358-skills/b-probe/
owner:
assignee:
needs:
---

# E32.b T358 skills on the machine - probe of the seven skills

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
The E32.a model confirmed on `T358Machine` for every skill and the shot from the ball.

## Context
E32 (GROUP.md): the developer wants the skills as in T358. Registry: `research/notes/T358-SKILLS.md`. T358SuperProbe already drives matches with scripted pads and hooks.

## Read first
- `tests/Nes.Oracle.Tests/T358SuperProbe.cs`.
- E32.a `NOTES.md`.

## Steps
1. A skipped-by-default probe: set a roster bit, script the pads for the base move, log movements (`$0459`) and the flags.
2. One scenario per skill; one for the shot from the ball (stand on the ball, A+B, B / A).
3. Write the chains into the registry.

## Do not
- Do not change Core.

## Verify
`python scripts/task.py test Nes.Oracle.Tests "T358SkillProbe"` with the probe enabled locally; skipped by default.

## Done when
- [ ] Each skill confirmed or its difference written down.
- [ ] `NOTES.md` written; committed `E32.b: …`.
