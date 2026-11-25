# E3.6 notes

## Files
- `tests/Game.Presentation.Tests/PpuOracle.cs` (new): one logic step in the ROM oracle and through
  `ClassicPresentation` from the same RAM; the ROM's PPU/mapper writes replayed into a second `PpuBus`. After every
  step: name tables, palette, CHR R0..R5, PPUCTRL, PPUMASK, CHR mode, mirroring (each once the ROM has written it), the
  OAM buffer $0200-$02FF and the RAM outside the interrupt domain and the presentation-owned bytes. R0/R1 and PPUCTRL
  are skipped after a step with the HUD split IRQ (the oracle runs no IRQs).
- `StartPpuOracleTests.cs`: now uses `PpuOracle` (same three routes).
- `EventPpuOracleTests.cs` (new): 11 private event captures (half-time enter/break/leave, the six half-time menu
  choices, match end enter/leave) from their entry RAM; step boundaries = C478 executions in the capture, pads = the
  first value read per port in each step (`.input.csv`).
- `MesenStartScreensTests.cs` (new): Mesen's screen against the native route, exported Mesen palette
  (`artifacts/palette/mesen.pal`, also found in the main checkout from a worktree).
- `research/mesen/start_capture.lua`, `scripts/Invoke-StartCapture.ps1`: `-Screens n` writes
  `<scenario><suffix>.screens.txt` (Mesen's picture at the end of every n-th PPU frame, plus the frame of the first
  C478); `-Rom` may be absolute.
- `tests/Nes.Oracle/SubroutineRunner.cs`: `NmiAtCode` / `BankedWaits`: a wait in a switchable bank (02:AE41,
  05:930D, 05:ACFC) raises the NMI only when its code is mapped. Used by `PpuOracle` and `MainLoopOracle`.
- `src/Game.Core/Start/ClassicPowerOn.cs`: `Run(ram, rom, sink)` reports the power-on NMIs to a frame sink (RAM
  result unchanged, no sound driver as before). `src/Game.Presentation/ClassicPresentation.cs`: `PowerOn`.

## Confirmed
- ROM vs presentation, every step: start routes default 900 / two-humans 900 / rain 246 steps; event captures
  half-enter 18, half-break 81, half-leave 20, half-menu c0 84 (menu 7), c1 81 ($0D), c3 75 (8), c4 69 ($0F), c5 88
  ($0A), c6 76 ($0B), end-enter 18, end-leave 50 (results 03/00, 03/01). 0 differences.
- Mesen pixel for pixel, sprites included (captures at every 8th frame, 2026-11-25, Mesen 2.1.1+137ae7ce):
  default 54/54, two-humans 62/62, rain 53/53 frames. The `.start.txt` of these runs have the same SHA-256 as the E3.4
  captures (199f3802…, bdb7febd…, ce19e725…): the screen dumps do not change the run.
- Sensitivity: with the EE9A handling of the presentation switched off, only 21/54, 25/62 and 22/53 frames match.
- Oracle artefact found and fixed: `NmiAt` matched PCs in any bank, so bank 06 code at $AE41 (bytes 0D 05 10) got a
  spurious NMI in the match end capture.
- Fixed by the power-on sink: the first frames of the title were grey (palette RAM still zero) instead of black.

## Findings / hypotheses
- Frame offset native → Mesen grows along a route (default 2 → 11, two-humans 2 → 19): Mesen has lag frames (screen
  loads with rendering off take several frames), Core runs `$05E6` frames per step. Known Core limitation (no CPU
  cycle count); the picture of each frame is equal, only the number of frames differs.
- NMI order inside a step (match end, b5-end-enter): on the console the first NMI of a step ($51 = 0) comes during
  the main code; in Core all NMIs of a step come after it. The status bar's attribute row (07:E1F8..E20D) is drawn in
  step 4 natively and in step 5 on the console (frames 31691 vs 31694 in the capture). One observed case; a general
  model would need the main code's cycle count.

## Not verified
- Mesen pixels on the half-time menus and the results screens (only the ROM PPU-state check there).
- Match frames against Mesen beyond the start route (MesenFrameTests covers 34 match frames).

## Handoff
- New captures: `scripts/Invoke-StartCapture.ps1 -Mesen <Mesen.exe> -Scenario <name> -Suffix -screens -Screens 8`.
