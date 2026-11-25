# E3.3.e.1.a notes

## Files
- `src/Game.Core/Start/ClassicPowerOn.cs` (new): `Run` = `Reset` (07:FD8F..FE0D) + `RuntimeSetup` (07:C3D4..C477);
  internal helpers `ScreenOff` (EF64 = ECC1, EF27/ECEB/EF3E, EF14, ECA9, EE5A), `ClearZeroPage` (EF0A),
  `FillPages` (ED39), `Brighten` (D036 → D0D5, D187). EE71, EF54, EED3, C2E4 are inline (one or two RAM writes,
  C2E4 = existing `ClassicSoundEffects.Request`). Original addresses as comments.
- `tests/Game.Core.Tests/Start/PowerOnTests.cs` (new, 4 tests).
- `tests/Nes.Oracle/SubroutineRunner.cs` (scope extended): optional `NmiAt` — raise an NMI when the PC reaches one
  of the given addresses with NMI enabled, once per arrival (not right after the handler's RTI). Needed for D187's
  waits D191/D1A2 (`CMP/BEQ` loops, not branches to themselves, so `NmiOnWaitLoop` never fires; the results-screen
  test skips such cases for that reason). Existing behaviour unchanged (property null by default).

## Confirmed (ROM)
- Seed FDED..FE0B: Y := $0102; per byte, Y moves to the next non-zero `$0100,Y` (falls back to `$0215` when none
  before Y = $FF), then `$45+X := $0070,Y | $25`, Y++.
- The scan reads the stack after the reset's calls; the residue at $01F7..$01FF is fixed: NMI frame of ECA9
  (P = $25, PC = $ECBF), ECA9's PHA of $4F (power-on value), EED3's PHA X ($00), PHA A ($06), PHP ($35), and the
  return address $FDE1 (FDDF JSR EED3). Because $01FF = $FD is always non-zero, the $0215 fallback is unreachable.
- NMI exits: ECA9's NMI (with $4F = 0) is the FBCB variant (PLP, drop PC, PLA → $4F, PLA → A, RTS), so it leaves
  no further stack bytes; D187's waits are full NMIs ($4F = $C0 from C404).
- ED39 (A=0, X=2, Y=7) clears pages $07 down to $02 and $0100..$017F, leaving $0C = 0, $0D = 1; $0588 is kept by
  C3E4/C3F2. EF0A clears $57..$F8.
- Zero power-on RAM gives seed $2525 (matches the Mesen AllZeros observation of E3.3.e).

## Tests (ROM differential, PPU model, NMIs at ECBF and D191/D1A2)
- `ResetMatchesRom`: 2000 power-on images (one third fully random, the rest zero with up to 40 random bytes; $0102
  steered), entry FDB1 → stop C3D4, **all 2 KiB compared including the stack**; seed paths covered: power-on byte,
  stack residue, wrap to $0100.
- `RuntimeSetupMatchesRom`: 2000 random images, C3D4 → C478, 6000 NMIs (3 per call), RAM compared except the stack
  residue $0180..$01FF.
- `PowerOnToMainLoopMatchesRom`: 2000 images FDB1 → C478, 4 NMIs each, same comparison; 509 distinct seeds.
- `ZeroPowerOnGivesSeed2525`.
- No unknown reads in any call. Full solution: Core 421/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Hypotheses / limits
- The oracle enters at FDB1 (the PPU model returns 0 for $2002, so FDA4's vblank waits would never end); the skipped
  FD91..FD9D shadow stores are applied to the ROM side. The harness's return address occupies $0100/$0101 ($FF) on
  both sides, so images with zero bytes there are not covered by the ROM comparison.
- V = 0 in the NMI's pushed P assumes sprite-0 hit is clear at power-on (rendering off).
- NMIs are assumed only inside the waits (ECA9, D187): between C410 (NMI on) and D036 a real console may take an NMI
  earlier; the full NMI's RAM effects on the cleared state are those of `ClassicNmi.FlushFrame/Frame`.
- Stack residue after C3D4 is not modelled (not compared above $017F).

## Handoff
- `Brighten` duplicates `ClassicResultsScreen.Brighten` (private there): a later cleanup can share one D036.
- E3.3.e.1.b (title) starts from the state `ClassicPowerOn.Run` leaves at C478 ($58 = 1, $59 = 0).
