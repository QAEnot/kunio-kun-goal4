---
id: E22.p
title: Stadium screens: steady side bars, no victory figures
status: done
estimate: 30m
depends: E22.d
scope: godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Net/NetMatchRunner.cs; godot/Scripts/Video/Backdrop.cs; src/Game.Presentation/; tests/Game.Presentation.Tests/; tasks/E22-screen-polish/p-stadium-steady/; research/notes/T358-MATCH.md
owner:
assignee: claude
needs: rom
---

# E22.p Stadium screens: steady side bars, no victory figures

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
On the T358 stadium screens (00/05, 00/08, 00/0A) the bars beside the picture keep one colour, and the victory screen 00/0A
draws no figures.

## Context
Developer 2026-12-10, after E22.d: the crowd looks right, but while it pans the bars at the window's edges flicker in the crowd's
colours (the client takes the most frequent colour of the picture's outer columns every frame, `Backdrop.EdgeColour`); keep them
in one colour. On 00/0A draw no figures for now (the hack drew none in T358Machine runs; who the winners are is unknown).

## Read first
- `godot/Scripts/Loop/MatchRunner.cs` and `godot/Scripts/Net/NetMatchRunner.cs`: `_backdrop.Color` for `TakenStadium`.
- `src/Game.Presentation/ClassicPresentation.cs`: E22.d's stadium figures.

## Steps
1. Stadium screens: the bars black (no per-frame edge colour).
2. 00/0A with the T358 stadium art: no sprites (neither T358 figures nor the original's); 00/05 and 00/08 unchanged.
3. Tests and the client flow smoke with screenshots.

## Do not
- Do not edit files outside `scope:`.
- Do not change Core's match simulation or its hash.

## Verify
```
python scripts/task.py test Game.Presentation.Tests "T358Stadium"
```
Expected: pass; the client smoke passes.

## Done when
- [x] The stadium bars keep one colour; 00/0A shows no figures.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E22.p: …`.
