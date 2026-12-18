---
id: E32.b
title: Core - T358 skill rules
status: todo
estimate: 120m
depends: E32.a
scope: src/Game.Core/; tests/Game.Core.Tests/; tasks/E32-t358-skills/b-core-skills/
owner:
assignee:
needs:
---

# E32.b Core: T358 skill rules

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
In matches with `MatchRules` the skills behave as in T358 (E32.a model): the skill check (06:A03F port
`ClassicAirMovement.Skill`), the flags, the $31 hook, the $5B handler, the keeper's Spinner counter. The classic flow keeps
the original's (confirm with the developer first, GROUP.md).

## Read first
- `research/notes/T358-SKILLS.md`, E32.a `NOTES.md`.
- `src/Game.Core/ClassicAirMovement.cs` (`Skill`, `Handler5C41`, case $5B), `T358Bots` as the pattern of a T358 rule in Core.

## Steps
1. A `T358Skills` rule switched by `MatchRules`, literal ports of the patched code.
2. Tests per skill: bit set and clear, the T358-only conditions.
3. Check that the shot from the ball works as in T358 (developer: it should, once the skills match); if not, write it down for
   the developer.

## Done when
- [ ] Tests green (`python scripts/task.py test Game.Core.Tests "<filter>"`), match replay unchanged for the classic flow.
- [ ] `NOTES.md`; committed `E32.b: …`.
