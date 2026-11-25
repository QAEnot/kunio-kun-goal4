---
id: E4.8
title: Play from power-on in the client (title, menus, match) and the two Core gaps it hit
status: done
estimate: 45m
depends: E4.7.c, E3.6
scope: godot/Scenes/Boot.tscn; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Boot/KunioSession.cs; godot/Scripts/Video/PpuFrameSource.cs; godot/Scripts/Loop/MatchRunner.cs; scripts/Test-GodotClient.ps1; src/Game.Core/ClassicMatchStep.cs; tests/Game.Core.Tests/ClassicPauseTests.cs; tests/Game.Presentation.Tests/PackStartTests.cs; research/RESEARCH_LOG.md; tasks/E4-client/E4.8-play/
owner:
assignee: claude
needs: rom
---

# E4.8 Play from power-on in the client

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A "Play" button on the boot screen starts the game as the console does: power-on, title, attract demo, menus, matches.
Until now the client could start a match only from a Mesen capture (developer button). Found while preparing the
developer's manual check of E4.7 (2026-11-25).

## Steps
1. `PpuFrameSource.PowerOn` (power-on through `ClassicPresentation.PowerOn`), `KunioSession.PowerOn`, `MatchRunner`.
2. Boot screen "Play"; smoke `--smoke-play` / `Test-GodotClient.ps1 -Play`.
3. The pack's sparse ROM must carry everything the start path and the presentation read (`PackStartTests`).
4. Core gaps a human player reaches: the pause tail 07:CB5F (Start in a match) and the kickoff delay 07:C87B.

## Done when
- [x] `NOTES.md` lists files, what was verified and how (numbers), what was NOT verified, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning.
- [x] `status: done`, `owner:` empty, committed as `E4.8: <summary>`.
