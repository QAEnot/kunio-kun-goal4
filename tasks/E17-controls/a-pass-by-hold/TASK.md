---
id: E17.a
title: Passes by press length: short to a teammate in the direction, lofted, strong; curl
status: done
estimate: 60m
depends: E13.d
scope: src/Game.Core/Flow/HeldPasses.cs; src/Game.Core/ClassicPadRouter.cs; src/Game.Core/ClassicPassSetup.cs; src/Game.Core/ClassicShot.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicMatch.cs; src/Game.Core/ClassicPadPoll.cs; tests/Game.Core.Tests/Flow/; E17-controls/a-pass-by-hold/
owner:
assignee: claude
needs: rom
---

# E17.a Passes by press length: short to a teammate in the direction, lofted, strong; curl

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A quick press with a direction: a short pass to the nearest teammate in that direction (8 directions), or a short pass in that direction when there is none; held 1-2 s (exact frames to decide): a lofted pass towards the teammate; held over 2 s: a strong high pass, not longer than a strong shot; every pass can be curled as shots are.

## Context
Developer, 2026-12-02: "4. Доработать логику паса. Нужно сделать так: быстрое нажатие плюс направление = короткий пас в сторону ближайшего сокомандника (в нажатом направлении, если сокомандника в выбранном направлении нет = просто короткий пас в направлении. направление учитывает диагонали), пас с зажатием от 1с (или точное количество кадров) и до 2с (или точное количество кадров) = средний пас в направлении сокомандника (пас не по земле), зажатие более 2с сильный пас, но не дальше сильного удара (по верху) любой пас можно закручивать (механика та же что и закручивание при ударе)". Survey first: the original's pass (button, target choice, ball movements) and curl on shots.

## Read first
- The developer's message of 2026-12-02 (review after E14.g), quoted in Context.

## Steps
1. Survey the original's pass and shot curl code; write the design with frame numbers; confirm with the developer.
2. Implement as a match rule (new modes only); tests per pass kind.

## Do not
- Do not change the original's behaviour in Core without a rule or setting that keeps the original's path.

## Verify
Filtered tests of the touched classes and `./scripts/Test-GodotClient.ps1` (developer, 2026-12-02: short runs).

## Done when
- [x] Goal works; `NOTES.md` written; `status: done`.
