---
id: E32.l
title: Complete human shots, passes and pass-shots during running reception in Hack
status: done
estimate: 45m
depends: E32.k
scope: src/Game.Core/; tests/Game.Core.Tests/; docs/SKILLS.ru.md; docs/DECISIONS.md; tasks/E32-t358-skills/l-juggle-release/
owner:
assignee: codex
needs:
---

# E32.l Keep the juggle, remove empty swings

## Goal
A human in Hack can shoot, pass or shoot a pass during running reception without losing the ball to the juggle timer.

## Context
The developer accepts the E32.k recommendation for all three actions. Preserve normal steals and ordinary running reception.

## Read first
- E32.k NOTES.md, ClassicBallCarry, ClassicPadRouter, T358Skills and T358Passes.

## Steps
1. Measure the failing inputs. Add coverage for shots and both pass types.
2. Keep the receiver's ordinary control during the affected actions and verify interruptions, replay and Original.
3. Bump the simulation version and document the rule.

## Do not
Change Original, pack data, net protocol or unrelated controls.

## Verify
- `python scripts/task.py test Game.Core.Tests "ReceptionTests|BallShot|T358SkillsTests|T358PassesTests|SimulationVersionTests|ClassicPadInputRomTests|HumanControlTests|HumanWindowTests|ClassicBallContact|ClassicBallRollTests"`
- `python scripts/task.py test Game.Net.Tests "MessageCodecTests|ResyncTests|RollbackSessionTests"`
- Client build and smoke via task.py finish.

## Done when
- [ ] Covered all three actions, ordinary juggle and loss of possession.
- [ ] Tests pass and notes include the results.
