# E4.6.b notes

## Files
- `src/Game.Audio/ApuTriangle.cs`: 32-step sequencer, timer on every CPU cycle, linear counter (reload flag,
  control flag), length counter; keeps its last level when halted.
- `src/Game.Audio/ApuNoise.cs`: 15-bit LFSR (seed 1, feedback bit 1 or bit 6), NTSC period table in CPU cycles,
  envelope, length counter.
- `src/Game.Audio/ApuDmc.cs`: rate table (CPU cycles), $4011 direct load, address $C000 + A*64, length L*16+1,
  memory reader with $FFFF -> $8000 wrap, loop/stop, 1-byte sample buffer, output unit ±2 (0..127).
- `src/Game.Audio/ApuMixer.cs`: NESdev lookup tables pulse_table (95.52, 8128) and tnd_table (163.67, 24329);
  first-order high-pass 90 Hz, high-pass 440 Hz, low-pass 14 kHz at the output rate.
- `src/Game.Audio/ApuSynth.cs`: composes all channels; new constructor argument `Func<int, byte>? readMemory`
  (CPU address for DMC fetches; the client passes a reader over the fixed bank, PRG `0x1C000 + addr - 0xC000`);
  `OutputFilters` (default true).
- `tests/Game.Audio.Tests/ApuRestTests.cs` (23 tests). `ApuPulseTests.cs` adapted (scope extended): raw output
  without filters, silence = constant level, mixer formula switched to the lookup table (95.52 instead of 95.88).

## Verified (values from the NESdev wiki in comments)
- Triangle f = fCPU / (32 (t+1)) for t = $07E, $0D5, $2F9 within ±1 Hz over 1 s (after the first quarter frame,
  which loads the linear counter); sequencer stops when the linear counter reaches 0.
- Noise period table (6 entries) and one shift per period; LFSR repeats after 32767 (long) and 93 (short) shifts.
- DMC rate table (5 entries); fetch order $C140.. for 17 bytes; stop without loop, restart with loop; address wrap
  $FFFF -> $8000; $4015 bit 4 clear stops fetches; level saturates at 126 with all-ones data.
- Mixer: 0 for silence, maximum pulse_table[30] + tnd_table[202] = 1.0000; triangle 15 alone = tnd_table[45].
- Filters: 0 stays 0; DC 0.5 decays to |x| < 1e-4 within 0.5 s; the power-up triangle offset is removed.
- Full solution builds with 0 warnings; Game.Audio tests 44/44.

## Simplifications / not modelled
- Writes land at the start of the frame (E4.6.a); the DMC fetch on $4015 enable happens immediately (hardware: a
  few cycles later); DMC CPU stall, DMC IRQ and frame IRQ lines are not modelled.
- Ultrasonic triangle periods (t < 2) are played as written (no special muting).

## Not verified
- Not compared with an emulator's audio and not listened to (output arrives in E4.6.c).
- The real game's DMC samples were not read from the ROM here (`needs: rom` is for E4.6.c's reader).

## Handoff
E4.6.c: create `ApuSynth(48000, addr => rom[0x1C000 + addr - 0xC000])` for addresses >= $C000, set
`ClassicApu.Write = (a, v) => synth.Write(a, v)`, render one frame's samples after each frame.
