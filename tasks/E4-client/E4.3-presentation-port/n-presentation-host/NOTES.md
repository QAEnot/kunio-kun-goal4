# E4.3.n notes

## Files
- `src/Game.Presentation/ClassicPresentation.cs` — step host + frame sink: runs Core steps, the presentation
  leaves, the NMI (07:FBBB) and the HUD split IRQ, and renders one `PpuFrame` per NMI.
- `tests/Game.Presentation.Tests/ClassicPresentationTests.cs`.
- New follow-up card `tasks/E1-core-match/E1.9-nmi-weather/` (Core gap found here).

## How it works
- `Execute`: far $01 → `ClassicSpriteOam`, far $11 → `ClassicSpriteFlicker`, far $03 → `ClassicSetupText`
  (each then `FarCallEffects`), DE0B, DE47, F3A5, E3D9 → their ports; any other leaf goes to
  `ClassicHeadlessHost.Execute`, which throws for unported routines.
- `Nmi`: `ClassicNmiFrame.Run(ram, rom, bus, null, 6)`; the sound RAM `$0700-$07FF` is saved before and restored
  after, because Core runs the driver for the same NMI right after the sink (so it advances once). Then, if the
  frame was FC3D and the I flag is clear, `ClassicHudSplit.Run(ram, 6)` gives the raster writes, applied through the
  renderer's dot hook at dot + 1 (the calibration of MesenFrameTests).
- `WaitNmi`: FBCB's `$2000` := `$4C` & $7F and the `$2002` read, then a frame from the current PPU state.
- `VramUpload`: `ClassicVramDispatch.Run`.
- Before each frame `$2001` := `$4D`. Confirmed (static): the only writes to `$4D` are 07:C415, ECC5, EF5E, FD9D,
  each followed by `STA $2001` with the same value (C417, ECC7, EF60, FD9A), so PPUMASK always equals `$4D`.
- Mirroring (not reported by Core): `$A000` := 1 at 07:CFC2 inside the field setup (written when Core reports
  EE7D after C326), `$A000` := 0 at 07:CA4B inside CA1F (written when Core reports CA58, its next leaf).
- I flag: CLI at 07:D01D (end of CF93, whose only caller is C541; Core reports DE0B next), SEI at 07:C73F (two
  instructions after the only `JSR D04F`, C73A). For a saved state, `InterruptsFromState` guesses it.

## Confirmed (tests)
- `KeepsTheSimulationAndRendersEveryNmi`: first start capture, seeds 12345, 1, 42, 3000 steps each:
  9012 / 9004 / 9010 frames, 7452 / 8484 / 7188 split IRQs, 0 unexpected wait NMIs; screens 0/0..0/6.
  After every step the RAM equals a headless `ClassicMatch` in every byte except `PresentationOwned`
  (list in the class) and the known Core gap `$0466`.
- **Core gap (new finding):** the weather routines of the full NMI clear bit 7 of `$0466` on initialisation
  (82→02, 84→04 seen). The simulation reads `$0466` (06:B2C4 ball collision, 06:B396 tornado pull compares with 3),
  so headless Core differs from the console there. Follow-up E1.9.a.
- `UnportedLeavesThrow`: a non-presentation leaf throws `NotSupportedException` as with the headless host.
- Full `tests/Game.Presentation.Tests`: 108 passed.

## Hypotheses
- `InterruptsFromState`: I clear on `$58` = 0 with `$59` ∈ 1..4, 6, set otherwise. Derived from the CLI/SEI sites,
  not measured for every sub-screen.
- Several `PresentationOwned` bytes are read by Core (`$05F8`, `$05F0`, `$05E8`, `$05AB`, ...); in these runs no
  simulation byte diverged because of them, but this is measured, not proven.

## Not done (card step 3b)
The Mesen PPU dumps (`research/traces/ppu/*-f*.txt`) hold VRAM, palette, OAM and registers but no CPU RAM, and no
RAM capture is taken at a dumped frame, so a presented frame cannot yet be compared with a dump. Proposal: a Mesen
capture that saves RAM and the PPU state at the same frame (a new E4.2 leaf).

## Handoff
- Full-screen loads (07:E828: half-time menus, results, crowd setup) run inside Core without a host call, so their
  PPU output is missing: those screens render wrong until Core reports them (e.g. a leaf call or a sink event).
- For the Godot client: `ClassicPresentation.Step(ram, rom, pads, frame)` replaces `ClassicMatch.Step` for display;
  the `PpuFrame` passed to the callback is reused, copy it.
