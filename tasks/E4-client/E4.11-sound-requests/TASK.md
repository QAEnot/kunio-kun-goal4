---
id: E4.11
title: Sound requests' APU writes reach the synth (stuck notes on pause and screen changes); audio latency 40 ms
status: done
estimate: 60m
depends: E4.9
scope: src/Game.Core/ClassicSoundEffects.cs; src/Game.Core/Sound/ClassicNmi.cs; src/Game.Core/Start/ClassicPowerOn.cs; src/Game.Core/ClassicScreenLoad.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/Screens/HalfTime/; src/Game.Presentation/ClassicPresentation.cs; src/Game.Audio/AudioPacer.cs; godot/Scripts/Audio/ApuPlayer.cs; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Video/PpuFrameSource.cs; tests/Game.Core.Tests/Start/; tests/Game.Audio.Tests/AudioPacerTests.cs; tests/Nes.Oracle/SubroutineRunner.cs; research/RESEARCH_LOG.md; tasks/E4-client/E4.11-sound-requests/; tasks/E4-client/E4.12-demo-start-terrain/
owner:
assignee: claude
needs: rom
---

# E4.11 Sound requests reach the synth; audio latency

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The developer's check after E4.9 (2026-11-25) reported three things:
- the music is much smoother;
- the sound still "hangs" on screen changes and on pause;
- the controls feel slightly less responsive.

Find the causes with evidence and fix them.

## Context
E4.9 made the audio output continuous. What remained comes from Core and from the buffer target.

## Read first
- `tasks/E4-client/E4.9-audio-smooth/NOTES.md`.
- `src/Game.Core/ClassicSoundEffects.cs` (07:C2E4), `src/Game.Core/Sound/ClassicSoundDriver.cs` (00:8006, 8166, 809E).

## Steps
1. Measure the client in real time: long host frames, the audio fill, pause spam.
2. Offline: render the APU writes of a match with pause presses through `ApuSynth` and look at the level per frame.
3. Compare every step's main-code APU writes with the ROM: menus, match, pauses.
4. Lower the audio target and drain a start-up excess faster.

## Done when
- [x] `NOTES.md` lists files, evidence, tests with numbers, handoff.
