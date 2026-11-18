# E1.8.b notes

Files: `ClassicMatchStep.Run(ram, rom, host, apu)` runs the driver `host.Frames(ram)` times after the step;
`IClassicStepHost.Frames` (default interface method) = max($05E6, 1); `ClassicMatch.Apu` exposes the APU
registers; replay hosts return 0 (they adopt the recorded NMI effects); new
`tests/.../Sound/SoundDriverTraceTests.cs`.

Confirmed:
- Main loop 07:C478..C4D8: `fps_delay` ($51) := 0 at the step start, the NMI increments it; after the step the
  loop waits for at least one more NMI and until $51 ≥ $05E6; $52 keeps the maximum. Both NMI paths
  (07:FC37, 07:FCBE) call 07:C308 → 00:8183, so the driver runs once per frame.
- Recorded frames per step: mostly 3 ($05E6 = 3 in a match), 4 when the step overran (lag), 1 and 11 seen
  around screen changes.
- The driver follows the real captures: in 46 finished captures, 2,340 NMI updates and 134 requests applied
  in trace order keep $0700..$07E6 equal to Mesen before every update (one NMI arrived inside a request;
  8183 returns at once there because 8006 clears $07E5 bit 7 first).

Modelled deviation (hypothesis about its impact): Core does not count CPU cycles, so lag frames are not
reproduced; per step the driver runs $05E6 times. Music therefore runs slightly slower relative to the game
than on hardware when the original lags. Deterministic, and the only game-logic reader of the driver RAM is
the results screen ($07E5 bit 1).
