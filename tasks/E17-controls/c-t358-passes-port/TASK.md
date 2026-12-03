---
id: E17.c
title: The T358 passes in the new modes (replaces E17.a's hold rule)
status: done
estimate: 120m
depends: E17.b
scope: src/Game.Core/Flow/T358Passes.cs; src/Game.Core/ClassicPadRouter.cs; src/Game.Core/ClassicPassSetup.cs; src/Game.Core/ClassicBallPass.cs; src/Game.Core/ClassicShot.cs; src/Game.Core/ClassicBallMotion.cs; src/Game.Core/ClassicActionTransition.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicMatch.cs; src/Game.Core/ClassicPadPoll.cs; tests/Game.Core.Tests/Flow/; research/notes/T358-PASSES.md; research/T358Sprites/; E17-controls/c-t358-passes-port/
owner:
assignee: claude
needs: rom
---

# E17.c The T358 passes in the new modes (replaces E17.a's hold rule)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
In a match with rules the passes work as in the T358 hack: kicked on the press; ground or lofted by the teammate's distance (the hack's
tables); lead to a near teammate; A held through the kick plus a direction turns the pass into a shot that the held direction curls.

## Context
Developer, 2026-12-03, after E17.b: "Давай пока сделаем точно как в Т358, но возможно вернёмся к этому позже." E17.a's rule (height by the
press length, curl on every pass) is removed.

## Steps
1. Finish the reading of the hack: when 16:8937 runs, the lead 16:8B05, the shot's curl 16:8400, `$078F` in the shot handler (3D:7000),
   the press counter 12:969D, the timers 12:86B0; correct `research/notes/T358-PASSES.md`.
2. `Flow/T358Passes.cs` (state in the snapshot, 11 bytes) and hooks: objects (timers), pass setup (direction, target, profile), ball
   movement 4 (after the setup), shot (curl, flight), power reset.
3. Tests `tests/Game.Core.Tests/Flow/T358PassesTests.cs`.

## Verify
```
dotnet test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~Game.Core.Tests.Flow"
dotnet run --project research/T358Sprites -c Release -- <t358.nes> artifacts/t358/e17c passes calls 90 40
```

## Done when
- [x] `T358Passes`, hooks, tests; note corrected; `NOTES.md`; `status: done`.
