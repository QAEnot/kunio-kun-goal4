---
id: E4.6.a
title: APU synthesis I: project, frame counter, pulse channels
status: done
estimate: 60m
depends: 
scope: src/Game.Audio/; tests/Game.Audio.Tests/; Kunio.sln; tasks/E4-client/E4.6-audio/a-apu-pulse/
owner:
assignee: claude
needs: 
---

# E4.6.a APU synthesis I: project, frame counter, pulse channels

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and
`godot/README.md`.

## Goal
A new engine-independent project `src/Game.Audio` with `ApuSynth`: it accepts APU register writes and produces PCM samples; this leaf implements the frame counter and both pulse channels (duty, envelope, sweep, length counter).

## Context
The sound driver is already ported (`ClassicSoundDriver`, epic E1). Each frame it writes APU registers through `ClassicApu.Write`. The NES then synthesises the sound; we do it in `ApuSynth`. Sound output is not part of the simulation, so **this project may use floating point** (it does not reference the banned-API analyzer). Writes are applied at the start of the frame in which they happen (the driver runs within a few hundred CPU cycles of the NMI); document this simplification.

## Read first
- NESdev wiki pages (public hardware documentation): "APU", "APU Frame Counter", "APU Length Counter", "APU Envelope",
  "APU Sweep", "APU Pulse", "APU Triangle", "APU Noise", "APU DMC", "APU Mixer".
- `src/Game.Core/Sound/ClassicSoundDriver.cs` (`ClassicApu`: the writes the driver makes, per frame).
- `src/Game.Presentation/Game.Presentation.csproj` and `tests/Game.Presentation.Tests/*.csproj` as project templates.

## Steps
1. Create `src/Game.Audio/Game.Audio.csproj` (netstandard2.1, `RootNamespace`/`AssemblyName` `Kunio.Game.Audio`,
   **no** BannedApiAnalyzers) and `tests/Game.Audio.Tests/Game.Audio.Tests.csproj` (net8.0, xunit like the other test
   projects, references Game.Audio). Add both to `Kunio.sln` with `dotnet sln add --solution-folder src|tests`.
2. `ApuSynth` (public sealed class): `ApuSynth(int sampleRate)`, `void Write(int address, byte value)` for $4000-$4017,
   `int Render(Span<float> output)` that advances the APU by `output.Length` samples (CPU clock 1_789_773 Hz,
   sample rate e.g. 48000; keep a fractional accumulator) and returns the count.
3. Implement exactly as NESdev describes: frame counter (4-step and 5-step, `$4017` write, quarter/half-frame clocks; the
   game writes `$40` at reset), length counter table (32 entries), envelope, sweep (pulse 1 ones' complement, pulse 2 two's
   complement negate), pulse timer and the 4 duty sequences, `$4015` enable bits.
4. Output for now: pulse mix by the NESdev nonlinear formula `95.88 / (8128 / (p1 + p2) + 100)` (0 when p1+p2 = 0).
5. Tests (`ApuPulseTests.cs`), each with the NESdev value written in a comment: length table lookups; a pulse with period
   P outputs frequency 1_789_773 / (16 × (P+1)) (count zero crossings over 1 s, ±1 Hz); sweep mute when period < 8 or target
   > $7FF; envelope decay reaches 0 after 15 steps; `$4015` = 0 silences.

## Do not
- Do not reference Godot. Do not change `src/Game.Core`.
- Do not copy code from emulators with incompatible licences; write it from the documentation.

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
- [x] `status: done`, `owner:` empty, committed as `E4.6.a: <summary>`.
