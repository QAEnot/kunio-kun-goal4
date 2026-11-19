---
id: E4.6.b
title: APU synthesis II: triangle, noise, DMC and the mixer
status: done
estimate: 60m
depends: E4.6.a
scope: src/Game.Audio/ApuTriangle.cs; src/Game.Audio/ApuNoise.cs; src/Game.Audio/ApuDmc.cs; src/Game.Audio/ApuMixer.cs; src/Game.Audio/ApuSynth.cs; tests/Game.Audio.Tests/ApuRestTests.cs; tests/Game.Audio.Tests/ApuPulseTests.cs; tasks/E4-client/E4.6-audio/b-apu-rest/
owner:
assignee: claude
needs: rom
---

# E4.6.b APU synthesis II: triangle, noise, DMC and the mixer

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and
`godot/README.md`.

## Goal
`ApuSynth` produces all five channels: triangle (linear counter), noise (15-bit LFSR, both modes, period table), DMC (sample playback from memory, `$4010-$4013`) and the full NESdev mixer, plus the NES output filters.

## Context
The driver writes `$4012/$4013` (DMC sample address/length): see `ClassicSoundDriver.cs` near `Apu(0x4013`. DMC samples are read from CPU memory `$C000 + $4012*64`: that is the fixed bank (PRG offset `0x1C000 + addr - 0xC000`). `ApuSynth` gets a `Func<int, byte> readMemory` for this (the client passes a reader over `ClassicPrgRom`).

## Read first
- NESdev wiki pages (public hardware documentation): "APU", "APU Frame Counter", "APU Length Counter", "APU Envelope",
  "APU Sweep", "APU Pulse", "APU Triangle", "APU Noise", "APU DMC", "APU Mixer".
- `src/Game.Core/Sound/ClassicSoundDriver.cs` (`ClassicApu`: the writes the driver makes, per frame).

## Steps
1. Classes per channel as listed in the scope; `ApuSynth` composes them (edit only what is needed to add them).
2. Mixer: NESdev lookup-table formulas for pulse and TND groups (`pulse_out`, `tnd_out`); filters: high-pass 90 Hz,
   high-pass 440 Hz, low-pass 14 kHz (first order, as NESdev "APU Mixer" describes).
3. Tests: triangle frequency 1_789_773 / (32 × (P+1)); noise period table values; DMC rate table; DMC reads the expected
   addresses (fake memory) and stops/loops per `$4010` bit 6; mixer output 0 for silence and the documented maximum.

## Do not
- Do not reference Godot. Do not change files outside the scope.

## Verify
```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Audio.Tests -c Release --logger "console;verbosity=detailed"
python scripts/tasks.py --check
```
Expected: all tests pass.

## Done when
- [x] `NOTES.md` lists files, what was verified and how (numbers), what was NOT verified (e.g. not clicked through), handoff.
- [x] `python scripts/tasks.py --check` shows no new warning.
- [x] `status: done`, `owner:` empty, committed as `E4.6.b: <summary>`.
