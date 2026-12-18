---
id: E32.j
title: Hack - kick and pass while standing on the ball
status: done
estimate: 60m
depends: E32.i
scope: src/Game.Core/; tests/Game.Core.Tests/; docs/SKILLS.ru.md; docs/DECISIONS.md; research/notes/T358-SKILLS.md; tasks/E32-t358-skills/j-standing-on-ball/
owner:
assignee: codex
needs:
---

# E32.j Hack - kick and pass while standing on the ball

## Goal
The developer requests a short hop from a real ball stand. B kicks, any direction with B heads, A passes and holding A shoots a pass with normal aiming.

## Context
E32.i tested possession at the feet. Landing from above on a rolling ball sets the extra player state bit $10.

## Read first
- E32.i NOTES.md and E32 GROUP.md
- ClassicBallContact, ClassicFieldMotion, T358Skills, T358Passes and BallShotFromTheBallTests

## Steps
1. Reproduce the landing, stand and movement from kickoff.
2. Route the actions in Hack. Preserve manual jumps and synchronized play.
3. Test the moves and direction, update the simulation version and instructions.

## Do not
- Do not change Original or commit private data.

## Verify
Run `python scripts/task.py test Game.Core.Tests "BallShot|T358SkillsTests|T358PassesTests|SimulationVersionTests|ClassicPadInputRomTests|HumanControlTests"` and the client smoke. Expect all to pass.

## Done when
- [ ] Standing actions and controls verified.
- [ ] NOTES.md records findings and checks.
- [ ] Commit and merge through task.py finish.
