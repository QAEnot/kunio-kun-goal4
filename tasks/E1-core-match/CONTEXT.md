# E1 shared context (read-only for tasks)

## How Core is organised

- `src/Game.Core` (netstandard2.1, **C# 8**: no `or`/`not` patterns, no records). Literal ports of
  ROM routines operate on a 2 KiB RAM span (`Span<byte> ram`) and read ROM through `ClassicPrgRom`
  (`rom.ReadByte(ClassicRomAddress.Source(bank, address))`, `ClassicCpuSpace.Read(ram, rom, address,
  bank)` for pointer reads that may land in RAM or the fixed bank).
- `ClassicMatchStep.Run` is one logic step (main loop 07:C478). It owns the schedule and calls
  `host.Leaf(routine, x, isPorted)` at every routine boundary that the recordings treat as a leaf;
  ported leaves run Core code, unported ones go to `host.Execute` (recorded effects in replay tests,
  `NotSupportedException` in `ClassicHeadlessHost`).
- Player movement dispatch: `06:802D` jumps through the table `06:803F` (2 bytes per movement
  number `$0459+X & $7F`; bit 7 set = "already initialised"). Ball: `06:8C9D` through `06:8CAF`.
  `python research/tools/asm.py word 06 803F+2*m` gives the handler of movement m.
- AI: far $02 (`ClassicAi.PlayerCue`) and the order tables in `ClassicAiOrders*.cs`.

## ROM routine → Core method (bank 06 unless noted)

| ROM | Core | Note |
| --- | --- | --- |
| 9927 | `ClassicActionTransition.InitializeMovement(ram, x, a)` | A \| $80 → $0459, clears $87/$94/$046C; leaves A = 0 |
| 9B34 | `ClassicVerticalMotion.Stop` | |
| 9B60 (A) | `ClassicVerticalMotion.Launch(ram, x, a, rom)` | sets Y = A·2 for a following A1F7 |
| 9CC9 | `ClassicBallMotion.Stop` | used for players too |
| 9CE4 | `ClassicPlanarMotion.UpdateFacing` | |
| 9D19 | `ClassicPlanarMotion.UpdateAngle` | |
| 99EB (A) | `ClassicPlanarMotion.SetProfileVelocity` | |
| 9A7A (A) | `ClassicPlanarMotion.ApplyFriction` | |
| 9B95 | `ClassicMotionIntegrator.Integrate` | |
| A021 | `ClassicTerrain.UpdateSurface` | |
| 07:CDDB | `ClassicFieldMotion.PrepareHeight` | |
| 9F9B | `ClassicFieldMotion.AttachHeight` | |
| 07:CD3F | `ClassicTerrain.Land` | |
| B7BA / B8AC | `ClassicFieldMotion.FindBounds` / `ApplyBounds` | |
| 9D65 | `ClassicPlayerContact.Collide` | |
| A5A7 | `ClassicPlayerAnimation.AdvanceAny` | animation script 07:CEBD |
| 9D29 | `ClassicFieldMotion.FlipAnimation` | |
| A1F7 (A, Y) | `ClassicPlayerAnimation.SelectSubtype(ram, x, variant, y, rom)` | Y = dispatch Y (movement·2) unless set |
| A00C / 8C47 | `ClassicPlayerBallAction.SetTeamFacing` / `SetCommandFacing` | |
| 9FDA | `if ((ram[0x486+x] & 0x40) != 0) ClassicBallCarry.Release(ram)` | |
| A03F (Y) | `ClassicAirMovement.Skill` (private today) | may replace the movement and abort (PLA PLA) |
| 8C8B | `ClassicAirMovement.Grounded` (private) | state bit 0 → movement $43, abort |
| A133 | `ClassicAirMovement.AngleBoost` | |
| 8C32 / 8C3C | halve X and Y velocity / Y only (`Halve`, `HalveVerticalVelocity`, private) | ASL/ROR/ROR |
| 8B6C | `ClassicPlayerAnimation.EndMovement` | next movement 06:8BD5/8BCD |
| 9B49 | no planar velocity → `EndMovement` and abort the handler | |
| A187 | `ClassicShot.ClampSpeed` | |
| 9856 / 9642 / 949C / 98D3 / 9475 | `ClassicBallMotion.ResetPower / AnimateRoll / SetVerticalProfile / PredictFlightTimer / DecayPower` | |
| B1D3 | `ClassicBallCollision.FindContact` | |
| 977B / 8F97 | `ClassicBallPass.UpdateSurface` / `Land` | |
| 97C6 (A) | `ClassicBallCarry.FollowCarrier` | |
| 04:AF94 / 04:AF8D | `ClassicBallCarry.AttachToOwner` (far $0C) / `AttachFixed` (far $0D) | |
| 07:C2E4 (A) | `ClassicSoundEffects.Request` | sound ids ≤ $50, $80..$FA |
| 07:EE35 | `NesRandom.Next` | |
| 07:EB8C | `ClassicSpriteOrder.Append` | |
| 07:EC8F | jump table: leaves the handler address in $0C/$0D | reproduce when the caller's RAM is compared |
| far call 07:C344 | `ClassicCpuSpace.FarCallEffects(ram, rom, id)` | $F6 = target low byte, $4E = 6 |

Shared tails: `810F` = `ClassicPlayerHandlers.Tail(friction)`; `8409` = `ClassicGroundMovement`
tail; `8521` = `ClassicAirMovement.Tail8521`; `8748` = SelectSubtype(0, dispatch Y) + AngleBoost +
Flight; `8750` = `Flight`; `8A1F` = `Tail8A1F`.

## Verification recipe for a ported routine

1. **ROM differential test** (`tests/Nes.Oracle` `SubroutineRunner`): run the original on generated
   RAM and compare all RAM with the Core port (`ClassicActionMotionTests.AssertRam`). Player and ball
   handlers use the generic tests `ClassicGroundMovementTests.IdleAndMoveMatchCompleteRomCallsOnBoundedMatchStates`
   and `ClassicBallRollTests.ContactAndRollingHandlersMatchRom` (12,000 cases). Bound the generator
   only to states the game can produce (e.g. valid animation subtypes: a random subtype can send the
   animation script into an endless loop — check the script with `asm.py list 06 <script> --data`).
   Acceptance: < 5 % rejected/hardware cases.
2. **Recorded replay**: `MesenMatchStepTests` (filter `MesenMatchStepTests`) must stay green
   (275/275 event steps, all A5 steps).
3. **Headless run**: `MesenMatchStepTests.HeadlessRunReachesTheResultsScreen` shows the next missing
   piece (`Routine $802D (X=.., movement $..) is not ported`).

Oracle extras: `SubroutineRunner { Ppu = true, NmiOnWaitLoop = true }` models PPU register access
(CHR reads through MMC3) and raises the NMI on a wait loop (07:ECA9). `LastUnknownSources` tells why
a call read unknown hardware.

## Pitfalls seen so far

- Far-call wrapper effects: apply `FarCallEffects` before the body when nested far calls follow
  (they set $F6 themselves), after the body when the target ends with 07:EE9A ($4E = 5).
- `PLA PLA` aborts return from the *handler*, not only the helper.
- Scratch $1C..$3B is compared too in replays: reproduce scratch writes literally.
- `ClassicMatch` rolls RAM back when a step throws; print diagnostics from the exception message.
