# E3.3.e.1.b notes

## Files
- `src/Game.Core/Start/ClassicTitleSetup.cs` (new): `Step` (02:AA6B dispatcher for $59 = 0, 1, 2, 3, $0B; other
  sub-screens throw), `Sub0` (AA88), `Sub1` (AAD9), `Sub2` (AB78), `Sub3` (ABDE), `SubB` (ABCE); helpers
  `ClearMemory` (AE49), `WaitFrames` (AE3D), `BallAnimation` (AE01), `Kicker` (B033), `Leave` (AE65),
  `PromptInput` (AE7C), `FadeOutToEnd` (07:D062), `Brighten` (07:D036), `Nmi` (FBDF RAM effects).
- `tests/Game.Core.Tests/Start/TitleSetupTests.cs` (new, 2 tests).
- `tests/Nes.Oracle/SubroutineRunner.cs` (scope extended): `InitialPpuControl` — PPUCTRL written to the PPU model
  before the call; the title waits (AE3D) without writing $2000, so the fresh model had NMIs off.

## Confirmed (ROM)
- Far $18 = bank 02 offset $00 → 02:8000 `JMP AA6B`; AA6B dispatches $59 through 07:EC8F with table 02:AA70
  (subs 0..B: AA88, AAD9, AB78, ABDE, ABFE, AC43, ACA9, ACBD, AC43, ACA9, ACBD, ABCE). EC8F leaves the handler
  address in $0C/$0D.
- Fixed-bank vector table 07:C002.. (`JMP` entries; the listing labels `0x01Cxxx` are file offsets = CPU + $10):
  C002 C2E4, C00B EE9A, C044 D047, C047 D036, C04A D062, C050 C344, C053 EC8F, C059 D04F, C05C D073, C062 EF54,
  C065 EB8C, C068 E828, C06E D0D5, C077 EF0A (full table in the task log).
- AE49: EF0A from $61, $5C := 0, then ($2C) = $0600, Y = $8E..1 and pages 5, 4, 3 whole: clears $0601..$068E and
  $0300..$05FF, leaves $2C = 0, $2D = 2.
- AE01 runs EB8C and far $14 for X = $0C, except after AE65's fade path, where AE3D has counted X down to 0: then
  they run for object 0.
- B033 uses the unindexed $94 (object 0's frame) at B039..B041 and B057 next to the indexed $94,X.
- Title NMIs are the FBDF variant ($4F = $80 from AA8A): EFAD flush, $4C scroll bits from $ED/$EF, C308 sound,
  `INC $51`. `ClassicNmi.Frame/FlushFrame` do not apply the scroll bits nor $51; `ClassicTitleSetup.Nmi` adds them.

## Tests
- `SubScreensMatchRom`: 2000 ROM calls per sub-screen (10 000), far $18 through C344, NMIs at ECBF (ECA9),
  AE41, D191, D1A2, D068 (82 450 NMIs), RAM compared except the stack page (with $0130..$013C). Branch set asserted
  (20 paths: sub 1's fade/early/palette/attributes/brighten, the ball's AE65 with $58 = 1 and 3, sub 3's
  Start/timer/wait, sub B done/running, the kicker's five B033 paths).
- Constraints (documented in the test): $58 = 1 (or 3 for AE65), $4F = $80, NMI on, VRAM queues idle, sound driver
  silenced or playing the title music, $F4 < $10; palette numbers $05AC..$05B1 from Core running the previous
  sub-screen (random ones index 07:D2FB out of the table and make the ROM read PPU space).
- `OtherSubScreensAreRejected`. Full solution: Core 423/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Hypotheses / not verified
- Test-side wrapper effects: $F6 (far id byte, nested far $14 overrides), $4E = 6 and $F7 restored by C362; these
  belong to the far-call wrapper, which the integration leaf (E3.3.e.1.o) applies.
- Sub-screens 4..A belong to E3.3.e.1.c/d/e.

## Handoff
- `ClassicNmi.Frame/FlushFrame` model neither `INC $51` nor the $4C scroll bits of the FBDF/FC3D NMIs; the title
  needs both (AE3D waits on $51). A later change could move `ClassicTitleSetup.Nmi`'s additions into `ClassicNmi`
  (check the Mesen comparisons and the step-end frame count that reads $51 when doing so).
- `Brighten` exists three times now (results screen, power-on, title) with different NMI models.
