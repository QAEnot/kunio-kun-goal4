---
id: E32.m
title: Trigger the jumping knee with A during an elbow strike or slide in Hack
status: done
estimate: 45m
depends: E32.l
scope: src/Game.Core/; tests/Game.Core.Tests/; docs/SKILLS.ru.md; docs/DECISIONS.md; tasks/E32-t358-skills/m-knee-input/
owner:
assignee: codex
needs:
---

# E32.m Timed knee follow-up

## Goal
Replace the Hack human knee input with a fresh A press during an elbow or slide, optionally aimed.

## Context
The developer wants timing tied to the active move and asks how this compares to the landing input.

## Read first
- ClassicPadRouter, ClassicAirMovement, T358Skills, E32.b notes and T358SkillsTests.

## Steps
1. Measure the input windows and trace the normal actions.
2. Route the follow-up to the existing knee. Keep Original and bot behaviour.
3. Test edge timing, direction, roster eligibility and replay. Document and bump simulation version.

## Do not
Alter the ROM, knee physics or custom ability data.

## Verify
- `python scripts/task.py test Game.Core.Tests "KneeTests|T358SkillsTests|ClassicPadInputRomTests|HumanControlTests|HumanWindowTests|CustomSkillTests|SimulationVersionTests|ReceptionTests|BallShot"`
- `python scripts/task.py test Game.Net.Tests "MessageCodecTests|ResyncTests|RollbackSessionTests"`
- Godot smoke via task runner.

## Done when
- [ ] Both attacks chain on fresh A during the active movement.
- [ ] Negative tests, the timing comparison and verification are recorded.
