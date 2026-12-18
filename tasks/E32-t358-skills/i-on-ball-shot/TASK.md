---
id: E32.i
title: Hack - A/B on the ball shoot without the jump
status: done
estimate: 60m
depends: E32.h
scope: src/Game.Core/Flow/T358Skills.cs; src/Game.Core/ClassicPadRouter.cs; src/Game.Core/Flow/SimulationVersion.cs; tests/Game.Core.Tests/; docs/SKILLS.ru.md; docs/DECISIONS.md; research/notes/T358-SKILLS.md; tasks/E32-t358-skills/i-on-ball-shot/
owner:
needs:
---

# E32.i Hack - A/B on the ball shoot without the jump

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Developer's decision (2026-12-18), Hack skills only: a player on the ball, both just landed on it (airborne pickup) and standing or
moving on it for a while, presses and/or holds A = pass / pass-shot, B = shot, the held direction as for the ordinary ones; no jump
(A+B) first. The A+B jump on the ball stays. Original stays ROM-exact.

## Context
E32.h confirmed the jump with the ball ($30, state $C0: B $37, forward+B $38, A $39, A held + direction ball $85) against T358.

## Steps
1. Find the "on the ball" states and how A/B are routed there now.
2. Hack: an A or B edge (A held for the pass-shot) there starts the same action as the follow-up after the jump.
3. SimulationVersion 3 (v0.3.1 published with 2), golden hash; tests; docs/DECISIONS.md, docs/SKILLS.ru.md.

## Do not
- Do not change Original skills.

## Verify
`python scripts/task.py test Game.Core.Tests "BallShotFromTheBallTests|BallShotAssistTests|T358SkillsTests|T358PassesTests|SimulationVersionTests|ClassicPadInputRomTests"`
