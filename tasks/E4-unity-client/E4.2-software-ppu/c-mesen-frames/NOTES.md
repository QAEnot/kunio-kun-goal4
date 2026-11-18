# E4.2.c Notes

## Files
- `research/mesen/ppu_dump.lua` — read-only Mesen script. For each chosen frame n after a savestate
  it writes:
  - the PPU state at the end of frame n-1: name tables, palette, OAM, PPUCTRL/PPUMASK rebuilt from
    Mesen's decoded fields, loopy v/t/x/w, MMC3 bank select, CHR R0..R5, mirroring;
  - `$58`, `$59` and the CPU I flag;
  - every access to `$2000-$3FFF`, `$4014` (with its page) and `$8000-$FFFF` up to the end of frame n,
    with scanline and dot;
  - the RGB screen.
- `scripts/Invoke-PpuDump.ps1` — runs it headless and writes `research/traces/ppu/` (private, git-ignored).
  It checks the Mesen build and the ROM hash, and records the savestate hash.
- `tests/Game.Presentation.Tests/MesenFrameTests.cs` — replays a dump through `PpuBus` and the
  `ScanlineRenderer`, then requires every pixel to match Mesen.
  - Mesen's palette is learned as the most frequent RGB per colour index over all dumps.
  - `KUNIO_PPU_DIFF=<file>` lists the differing pixels of one dump.
- `src/Game.Presentation/Ppu/SpriteRenderer.cs` — split into `Evaluate` (previous line, dot 257) and
  `Compose`/`Pixel`, for the dot-timed renderer.

## Mesen details found
- `emu.loadSavestate` takes the savestate contents, not a path.
- Mesen's memory callback reports both the `$4014` write and the 256 `$2004` writes of the DMA. The
  test applies the page once and skips those 256 writes.
- An access reported at dot d takes effect from dot d + 1 (`MesenFrameTests.DotOffset`).

## Tests
- 34 frames from 6 savestates (match sub-screens 2 and 5, frames 2..900 after loading): all
  pixel-identical. Mutation check: without sprites the test fails (hundreds of pixels per frame).
