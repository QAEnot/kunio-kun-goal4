# E4.3.m Notes

## Design (differs from the card: an interface with three events instead of one delegate)
`IClassicFrameSink` (`src/Game.Core/Sound/ClassicNmi.cs`), passed through the new overload
`ClassicMatchStep.Run(ram, rom, host, apu, sink)` into the `ClassicNmi` scope. All calls receive the RAM **before** the
RAM effects of the corresponding code:
- `Nmi(ram)`: one full NMI: each of the `$05E6` frames after a step (07:C4C3, `ClassicNmi.StepFrames`) and each full-NMI
  wait inside a step (`ClassicNmi.Frame` / `FlushWait` / `FlushFrame`).
- `WaitNmi(ram)`: the wait-kind NMI of 07:ECA9 (it sets `$4F` = 0, the handler exits at 07:FBCB without PPU/OAM/sound work):
  a frame passes. Found by the ROM comparison below (sub-screens 4/8 of the results screen load a screen with E828).
- `VramUpload(ram)`: 07:EFAD called directly by main code via 07:C06B (VRAM writes, no frame).

## Classification of the former `ClassicVramFlush.Run` call sites (ROM evidence)
- Direct `JSR C06B` (listing `bank_05.asm`, 16 sites, label `sub_0x01C07B`): the 14 Core sites in the half-time sub-menus
  0A (A398, A438), 0D (A811, A837), 0F (B650, B692, B6A5, B740), 7, 8, 9 → unchanged `ClassicVramFlush.Run` = `VramUpload`.
- NMI waits that Core modelled as the flush: 05:930D (`ClassicHalfTimeMenu`) and 05:ACFC (`ClassicMenuScreen0D`) →
  `ClassicNmi.FlushWait` (sink `Nmi`, then the flush effects; still **no sound frame**, existing behaviour).
- 07:D187 (`ClassicResultsScreen.Brighten`): flush + sound frame for one NMI → `ClassicNmi.FlushFrame` (one `Nmi`).

## Tests (`tests/Game.Core.Tests/FrameHookTests.cs`)
- `SinkObservesWithoutChangingTheMatch`: a full headless match (first start capture, seed 12345, pads 1-2) to the results
  idle sub-screen, run in lockstep with and without a recording sink: RAM identical after all 11 999 steps; 34 702 NMIs
  reported; 7 direct uploads; all 4 649 play steps report exactly max(`$05E6`, 1) NMIs; 14 steps have NMI waits inside.
- `ResultsScreenNmiCountMatchesRom`: far `$2F`, same generator as `ClassicResultsScreenTests`: for all 5 266 compared calls
  (1 084 with NMIs) the sink's `Nmi + WaitNmi` count equals the oracle's `LastNmiCount` (NMIs taken in wait loops).
- `SinkSeesTheQueuesBeforeTheFlush`: direct upload and flush-wait report pending queues before the heads become `$FF`.
- Whole solution: Core 414 passed / 3 skipped, Oracle 82/1, Presentation 34, Content 23.

## Findings and handoff
- The NMI waits 05:930D and 05:ACFC do not run the sound driver in Core although the console runs a full NMI there
  (sound frame). No effect on the simulation (sound RAM only) and the event replays adopt NMI effects, but headless sound
  timing differs by one frame per wait. Follow-up for Core (proposal): call `ClassicNmi.FlushFrame` there and re-run the
  half-time menu ROM checks.
- The same ROM NMI-count comparison could be added to `MenuScreenRomCheck` (half-time menus); not done (outside scope).
