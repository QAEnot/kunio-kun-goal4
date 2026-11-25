# E4.12 notes

## Files
- `src/Game.Core/ClassicTerrain.cs`: a terrain read of a write-only PPU register ($2000/1/3/5/6 and mirrors) returns
  the PPU open bus, modelled as `$4C` (`PpuOpenBus`). Other I/O still throws, now with the address.
- `tests/Nes.Oracle/NesBus.cs`:
  - `PpuOpenBus` is the last value written to a PPU register; reads of write-only registers return it;
  - `LastUnknownPpuAddress`.
- `tests/Nes.Oracle/SubroutineRunner.cs`:
  - `InitialPpuControl` also sets the open bus;
  - `InitialPpuOpenBus`;
  - `LastUnknownPpuAddress`.
- `tests/Game.Core.Tests/Start/MainLoopOracle.cs`: the unknown-read message names the PPU address.
- `tests/Game.Core.Tests/ClassicShotTests.cs`, `ClassicBallRollTests.cs`: the ROM gets Core's open-bus model
  (`InitialPpuOpenBus = $4C`). The random states that read a write-only register are now compared instead of
  rejected.
- `tests/Game.Core.Tests/Start/DemoStartTests.cs` (new); `tests/Game.Presentation.Tests/FourPadRandomTests.cs`
  (Start allowed again).
- `research/mesen/demo_start.lua` (new). Private output: `research/traces/demo/demo-start.demo.txt`, recorded with
  Mesen 2.1.1 / 137ae7ce `--testRunner`; the wrapper is in `artifacts/demo/`.

## Confirmed
- **Path.** Power-on, autoplay pads (seed 12345) and Start in the demo's play at step 1625 lead to
  00/02 → 01/08 → 01/09 → 01/0A@1637. Mesen takes the same path.
- **The read.** At step 1694 the terrain sample's final tile read `07:E77E LDA ($2C),Y` reads `$2CB6` (a mirror of
  $2006). It is the only PPU read of the step before the main code's `$2002` reads (EFFE, F03B).
- **The value.** Mesen returns `$88`, equal to the last PPU write (`$2000 = $88`) and to `$4C = $88`.
- **Why `$4C`.** The full NMI's last PPU access is `FC34`/`FC9D STA $2000` with the `$4C` shadow; after it only the
  sound driver (APU) runs. The wait kind writes `$4C & $7F` at FBD1 and keeps it in `$4C`.
- **ROM oracle with the open bus:** Core equals the ROM for all 2601 steps (to step 2600 on 01/0A).
- **Mesen:** the RAM after step 1694 equals Mesen's dump outside the interrupt domain.
- **Random input:** 4-pad bytes with every bit (Start included) run 2000 steps without a Core stop or hang.

## Hypotheses
- The model is `$4C` only when no `$2001` write (`$4D`) and no HUD split IRQ write lies between the NMI and the read,
  and without latch decay. All terrain I/O reads seen so far satisfy this; another case would differ silently.
  A Mesen capture of such a read would settle it.
- `$2002`, `$2004` and `$2007` terrain reads still throw (no evidence yet).

## Tests
- `DemoStartTests`: 2 passed (2601 oracle steps; Mesen RAM comparison).
- Shot and BallRoll ROM tests: passed, with the formerly rejected open-bus cases compared.
- Full Release solution:
  | Project | Passed | Skipped |
  |---|---|---|
  | Core | 504 | 5 |
  | Presentation | 136 | 5 |
  | Oracle | 82 | 1 |
  | Content | 39 | 0 |
  | Audio | 51 | 0 |
- Client smoke (default, Play + autoplay, capture + input): passed.

## Handoff
- None for E4. The open-bus model is documented in `ClassicTerrain.PpuOpenBus`; E9 (typed state) keeps it.
