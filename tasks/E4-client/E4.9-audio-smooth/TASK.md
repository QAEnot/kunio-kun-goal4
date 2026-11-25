---
id: E4.9
title: Smooth real-time audio output (choppy sound, freeze when pausing repeatedly)
status: done
estimate: 60m
depends: E4.6.c, E4.8
scope: godot/Kunio.Client.csproj; src/Game.Audio/AudioPacer.cs; tasks/E4-client/E4.10-pad3-freeze/; godot/Scripts/Audio/ApuPlayer.cs; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Loop/NesClock.cs; scripts/Test-GodotClient.ps1; tests/Game.Audio.Tests/; research/RESEARCH_LOG.md; tasks/E4-client/E4.9-audio-smooth/
owner:
assignee: claude
needs: rom
---

# E4.9 Smooth real-time audio output

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
In a real-time run (F5, Play) music and effects play without gaps or clicks, and pressing Start repeatedly in a match
does not leave a frozen (stuck) sound unless the original game does the same in Mesen.

## Context
Developer's manual check after E4.8 (2026-11-25):
1. "The sound is almost always choppy."
2. "Pressing pause often during a match can catch a sound freeze."

`ApuPlayer` (E4.6.c) pushes one console frame (798/799 samples) per NES frame into an `AudioStreamGenerator`
(0.1 s) and keeps the fill inside a hard window. When the fill drops below one frame, it pushes 1600 samples of
silence first. When a frame would go past 60 ms, the frame is dropped.

E4.6.c notes measured only Movie Maker runs, which use fixed 1/60 s steps. Even there, 25 s of play had 3 refills,
4 drops and 8 generator skips. Real time was never measured.

Hypotheses, none checked:
- **H1.** In real time the fill crosses both edges of the window often, so each crossing is an audible cut. The
  causes would be:
  - frames are produced in bursts by `_Process` (`NesClock`: 0, 1 or 2 frames per Godot frame);
  - the mix thread pulls in large chunks;
  - the NES clock (60.0988 Hz) and the audio device clock drift apart.

  The status line already shows `audio drops <dropped>/<underruns>`, so H1 can be confirmed there first.
- **H2.** The pause freeze is the game's own behaviour. When the sound driver stops updating, the APU keeps the
  last note. The client would then be correct, and only Mesen can tell.
- **H3.** The pause freeze comes from the client: a drop or refill burst lands exactly on the pause toggle.

## Read first
- `godot/Scripts/Audio/ApuPlayer.cs`: `PushFrame`, the window logic.
- `tasks/E4-client/E4.6-audio/c-godot-output/NOTES.md`: Movie Maker measurements.
- `godot/Scripts/Loop/MatchRunner.cs` `_Process` and `NesClock.cs`: how many frames come per Godot frame.
- `src/Game.Core/ClassicMatchStep.cs` `Pause` (07:CB5F): what the game does with sound when paused.

## Steps
1. Measure in real time. Add an optional fill log to `ApuPlayer`, printed every second: min/max fill, refills,
   drops and skips. Play 60 s with and without pause spam, then record the numbers.
2. Replace the hard drop and silence with rate control:
   - aim for a target fill of about 50-70 ms;
   - resample each frame by a small factor (±0.5 %) that follows the fill error;
   - keep a silence prefill only for a real stall (window hidden, debugger, load);
   - remove frame dropping, except for a fill far above the target.
3. Pause freeze: record in Mesen the APU writes ($4000-$4017) around Start presses in a match, using a capture plus
   input like `research/mesen/start_capture.lua`, and compare with the client's writes for the same inputs:
   - if the writes match, H2 holds: document it and close as "original behaviour";
   - otherwise find which side differs: Core's sound driver or the client queue (`PpuFrameSource` writes per frame).
4. Unit test for the rate controller: a simulated consumer with jitter and a 0.2 % clock offset gives no drops and
   no refills over 10 min.

## Do not
- Do not change `ApuSynth` output (its tests compare with the APU reference).
- Do not change Core's sound driver to "fix" a behaviour the ROM has.

## Verify
- Smoke: `./scripts/Test-GodotClient.ps1 -Play -Autoplay` gives `KUNIO SMOKE AUDIO END ... dropped=0 refills<=1`.
- Real-time 60 s: fill log within the target ±20 ms, 0 drops, 0 skips after the start.
- Developer listens: no choppiness; pause spam gives no stuck sound, or one identical to Mesen.

## Done when
- [x] Real-time numbers before and after are in `NOTES.md`.
- [x] Pause-freeze cause is documented, with Mesen evidence.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E4.9: …`.
