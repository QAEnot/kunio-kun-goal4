# E4.6.a notes

## Files
- `src/Game.Audio/Game.Audio.csproj` (netstandard2.1, no BannedApiAnalyzers, internals visible to the tests).
- `src/Game.Audio/ApuSynth.cs`: public `ApuSynth(int sampleRate)`, `Write(address, value)` for $4000-$4017,
  `Render(Span<float>)`. Frame counter (NTSC CPU-cycle steps 7457/14913/22371/29829, period 29830; 5-step
  37281/37282; $4017 bit 7 clocks quarter+half at once), pulse mixer table.
- `src/Game.Audio/ApuPulse.cs`: duty sequencer (counts down, reset by $4003/$4007), 11-bit timer clocked every
  second CPU cycle, length counter, sweep (pulse 1 ones' complement, pulse 2 two's complement, mute when period < 8
  or target > $7FF regardless of enable).
- `src/Game.Audio/ApuEnvelope.cs`, `src/Game.Audio/ApuTables.cs` (length table, duty table, CPU clock 1 789 773).
- `tests/Game.Audio.Tests/` (`ApuPulseTests.cs`, 21 tests); both projects added to `Kunio.sln`.

## Verified (tests, values from the NESdev wiki in comments)
- Length table lookups for 7 indices on both channels; no load while disabled.
- Pulse frequency fCPU / (16 (t+1)) for t = $07F, $0FD, $1AB, $400 on both channels: rising edges in 1 s at 48 kHz
  within ±1 Hz.
- Sweep mute for period 7 and for target $900 with the sweep disabled; negate difference ($100 shift 1: $7F vs $80)
  and the period update on a half-frame clock.
- Envelope: 15 after start, 1 after 14 more clocks, 0 after 15, stays 0; with loop wraps to 15.
- Frame counter: 4 quarter / 2 half clocks per 29830-cycle 4-step sequence; 5-step 37282 with immediate clock.
- Length expiry silences; $4015 = 0 zeroes length and silences; mixer peak 95.88 / (8128/30 + 100) = 0.2584.

## Simplifications (documented in `ApuSynth`)
- A write takes effect at the cycle the synth has reached; the caller applies a frame's writes and then renders
  the frame, so writes land at the start of the frame (the driver runs within a few hundred cycles after NMI).
- $4017 reset delay (3-4 cycles) and the frame IRQ are not modelled (the game writes $40, IRQ inhibited).
- Samples are a box average of the per-cycle mix; no high/low-pass filters yet (output has a DC offset).

## Not verified
- Not compared with an emulator's audio output; not listened to (no output path until E4.6.c).
- Triangle, noise, DMC: E4.6.b.

## Handoff
E4.6.b adds triangle/noise/DMC to `ApuSynth` and the full TND mixer; E4.6.c feeds `ClassicApu.Write` into it
from Godot.
