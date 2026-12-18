---
id: E32.h
title: Shot from the ball does not lift the ball in Hack (fix against the T358 machine)
status: todo
estimate: 90m
depends: E32.g
scope: src/Game.Core/ClassicPadInput.cs; src/Game.Core/ClassicPadRouter.cs; src/Game.Core/Flow/T358Skills.cs; src/Game.Core/ClassicMatch.cs; src/Game.Core/; godot/Scripts/; tests/Game.Core.Tests/; tests/Nes.Oracle.Tests/; research/notes/T358-SKILLS.md; docs/SKILLS.ru.md; tasks/E32-t358-skills/h-ball-shot-fix/
owner:
assignee: claude
needs:
---

# E32.h Shot from the ball does not lift the ball in Hack

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
In `SkillRule.Hack` standing on the ball and pressing A+B lifts the ball as in the T358 hack, then B kicks / A passes /
A held pass-shots with the foot, and with forward held the header variants run, frame-matched to the T358 machine
(plus the E32.g assist: wider pair window, follow-up buffer; the assist never stops the lift).

## Context
Developer, 2026-12-18, after E32.g: "Сейчас при выполнении мяч не поднимается, как следствие не происходит удар/пас/пас-удар.
Когда находишься на мяче, при выполнении этого навыка мяч должен подниматься и выполняться удар/пас/пас-удар с ноги; если при
этом ещё нажать вперёд, то удар/пас/пас-удар выполняется с головы."

## Read first
- `research/notes/T358-SKILLS.md` lines 35-37, 110-125; `tasks/E32-t358-skills/g-ball-shot-window/NOTES.md`.
- `src/Game.Core/ClassicPadRouter.cs`, `src/Game.Core/Flow/T358Skills.cs`.
- `tests/Nes.Oracle.Tests/T358SkillProbe.cs`, `tests/Nes.Oracle/T358/T358Machine.cs`.

## Steps
1. Reproduce through the client path (MatchConfig defaults -> Hack rules, human pads): loose ball and holding, A+B with 0-3 frame
   offsets, then B / A tap / A held, and with forward.
2. Run the same pad streams on the T358 machine; compare frame by frame.
3. Fix Core (or the client input path) so Hack matches T358 plus the assist; Original unchanged.
4. Tests pinning lift + follow-ups vs the T358 machine.
5. Update T358-SKILLS.md "shot from the ball" and docs/SKILLS.ru.md.

## Do not
- Do not bump `SimulationVersion` (2, not released).

## Verify
`python scripts/task.py test Game.Core.Tests "ClassicPadInputRomTests|ClassicReplayTests|MesenMatchStepTests|T358SkillsTests|BallShotAssistTests|T358PassesTests|T358SupersTests|SimulationVersionTests"`,
Game.Net.Tests "MessageCodecTests|ResyncTests".

## Done when
- [ ] Lift and follow-ups match the T358 machine in Hack; Original unchanged.
- [ ] `NOTES.md` written.
- [ ] `status: done`, owner cleared, committed with `E32.h: …`.
