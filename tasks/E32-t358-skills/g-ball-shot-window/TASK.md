---
id: E32.g
title: Input assist for the shot from the ball (wider A+B window, follow-up buffer) in Hack
status: done
estimate: 60m
depends: E32.f
scope: src/Game.Core/ClassicPadInput.cs; src/Game.Core/ClassicPadRouter.cs; src/Game.Core/Flow/T358Skills.cs; src/Game.Core/ClassicMatch.cs; tests/Game.Core.Tests/Flow/; tests/Game.Core.Tests/ClassicPadInputTests.cs; research/notes/T358-SKILLS.md; docs/DECISIONS.md; docs/SKILLS.ru.md; tasks/E32-t358-skills/g-ball-shot-window/
owner:
assignee: claude
needs:
---

# E32.g Input assist for the shot from the ball

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
In `SkillRule.Hack` (default) the shot from the ball (stand on the ball, A+B, then at once B or A) is easy to perform:
the A+B pair window is 4 frames and a follow-up B/A pressed too early is buffered and applied on the first frame it is valid.
Original and the classic flow stay ROM-exact.

## Context
Developer, 2026-12-18: "Не получается исполнить удар с мяча. Нужно увеличить окно кадров для выполнения нажатий,
чтобы можно было уверенно выполнять". Pad gestures `ClassicPadGestures` (07:FAEE), pair window ROM byte 07:FBA9 = 2.
Probe (research/notes/T358-SKILLS.md, "The shot from the ball"): standing holder A+B = rule $0E, then B/A = $07/$0D;
airborne pickup (movement $30): B = $37, A = $39.

## Read first
- `src/Game.Core/ClassicPadInput.cs`, `src/Game.Core/ClassicPadRouter.cs` (gate $0479, airborne B5B5 -> $45).
- `research/notes/T358-SKILLS.md` lines 35-37, 116-119.
- `src/Game.Core/Flow/T358Skills.cs` and how its bytes enter the snapshot in `ClassicMatch.cs`.

## Steps
1. Measure with a Core test, frame by frame: which window blocks the move (pair window, follow-up timing, early B).
2. Hack-only assist inside Core: pair window 4 frames; follow-up buffer (~8 frames, from the measurements); snapshot bytes.
3. Tests: A/B 3 frames apart give A+B in Hack, not Original; the shot with B early (buffered) and a few frames late.
4. One line in `docs/DECISIONS.md`; one sentence in `docs/SKILLS.ru.md`.

## Do not
- Do not change Original or the classic flow (no rules) behaviour.
- Do not change the ROM-exact ports' default paths.

## Verify
```
python scripts/task.py test Game.Core.Tests "ClassicPadInputRomTests|ClassicReplayTests|MesenMatchStepTests|T358SkillsTests|T358PassesTests|T358SupersTests|BallShotAssist"
python scripts/task.py test Game.Net.Tests "MessageCodecTests|ResyncTests"
```

## Done when
- [x] Measurements and numbers in `NOTES.md`.
- [x] Assist implemented, tests green.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E32.g: …`.
