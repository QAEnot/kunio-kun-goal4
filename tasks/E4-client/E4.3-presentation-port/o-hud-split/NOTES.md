# E4.3.o notes

## Files
- `src/Game.Presentation/Port/ClassicHudSplit.cs`: `RasterWrite`, `ClassicHudSplit.Run(ram, interruptedSourceBank)`
  (median latency) and `Run(ram, interruptedSourceBank, latencyDots)`; `EntryDot` = 7.
- `tests/Game.Presentation.Tests/Port/HudSplitTests.cs`.

## Decisions
- **Dots from a cycle model anchored at the median**, not one median per access. Evidence: inside every dumped
  frame each access lands exactly on the 6502 cycle count (3 dots per cycle, access on the last cycle of its
  instruction, taken branches across a page +1 cycle); frames differ only by the IRQ entry latency (−4..+7 dots).
  The model reproduces the medians of both paths (table in the class remarks) and also gives the routes that the
  dumps do not contain. A per-access median would mix latencies and could not cover the unrecorded routes.
- **Optional latency parameter** so tests (and a future cycle-exact caller) can place one frame's schedule exactly.
- `$E000/$E001` values: the handler writes A (= interrupted Y, then the last value of the `$59` check); the mapper
  ignores them. The port reports 0 for the first two (CPU state it does not have) and the real A for the third.

## Confirmed findings
- ROM: RAM effects `$4C` (FD0F: `& $FC | 2`; FD4C: `& $FC`), `$55`++, `$4E` 7 → 6 → restored to its value on entry;
  `$0C/$0D` pushed and restored unchanged. Exit 07:FCC3 maps the interrupted bank back through EED3 (id read from
  `$BFFF`), then `$8000` := saved `$4E`.
- Routes (cycles from the `$E001` write to the second `$E000` write): `$59 = 1` → FD0F 38; `$59 ∉ {1,3}` → FD4C 42;
  `$59 = 3` and mask ≠ 0 → FD0F 56; `$59 = 3` and mask = 0 → FD4C 58. FD0F's `ORA #2` adds 2 cycles before `$2000`;
  `$052D` bit 6 (BVC not taken + `LDA #6`) adds 1 cycle before R0.
- Mesen: 18 split frames (17 FD4C, 1 FD0F via `$59 = 3`); 340 of 342 accesses on the model's dot; the other 2 (one
  frame) are 4 cycles late — hypothesis: DMC sample DMA steals the cycles (the port cannot know them).
- With each frame's own latency, all 18 frames are pixel-identical (indices) with the original accesses. With the
  median schedule (latency 0) 15/18 are identical; 3 differ by 3..5 pixels, all on line 184 (where the `$2005`
  writes change fine X). The test bounds this jitter at 8 pixels on line 184.

## Hypotheses
- The `$59 = 1` route, the `$59 = 3` fall-through to FD4C and `$052D` bit 6 timing come from the cycle model only (no
  dump has them); the model is exact on every recorded access, so the risk is low.
- The real latency depends on the instruction the CPU is executing at the IRQ (up to 7 cycles); it cannot be known
  without a cycle-exact CPU, so the game uses the median. Visible effect: at most a few pixels of line 184.

## Verification
- `RamAndWritesMatchRom`: 2400 ROM calls (StopAt FCD8), RAM and write order equal; 6 paths (FD0F via `$59` = 1 / 3,
  FD4C, FD4C via `$59` = 3, each FD4C with R0 = 4 / 6).
- `MedianScheduleOfFd4c`: the median schedule's 19 dots.
- `ScheduleReproducesMesenFrames`: 18 frames (numbers above).
- Whole Presentation project: 61 passed.

## Handoff
- E4.3.n: when the IRQ is taken (I flag clear, full NMI armed the counter), apply `ClassicHudSplit.Run(ram, bank)` in
  the frame's `DotHook` (each `RasterWrite` at its line/dot + `MesenFrameTests.DotOffset` = 1; `$2002` entries are
  reads). The interrupted bank is the source bank mapped at `$8000` while the main code runs (6 during the match).
