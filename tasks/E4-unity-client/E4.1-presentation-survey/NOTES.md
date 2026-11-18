# E4.1 Notes

## Files
- `research/notes/PRESENTATION.md` — the survey (NMI paths, IRQ HUD split, VRAM uploads per frame,
  weather particles, presentation leaves with sizes, per-frame vs per-step, proposed architecture).
- `tasks/E4-unity-client/E4.3-presentation-port/` — placeholder replaced by leaves E4.3.a..n.
- `tasks/E4-unity-client/E4.2-software-ppu/d-hud-split/` — new leaf for the mid-frame split;
  E4.2.a card amended (mirroring, scanline-range rendering).

## Confirmed (static)
- The full NMI (07:FC3D, `$4F` = `$C0`) arms an MMC3 IRQ at latch `$B8`; 07:FCD9 switches scroll,
  PPUCTRL, v (`$2AE0` / `$2A00`) and CHR R0/R1 for the status bar.
- `EFAD` does different work in each of the three frames of a match step (by `$51`).
- The game never tests sprite-0 hit or sprite overflow (only the reset vblank waits read `$2002` bits).
- Weather values `$8x` in `$0466` are "initialise" requests cleared to `$0x` by the NMI; Core never
  clears bit 7, but every Core read drops it (no simulation impact; RAM-image deviation).

## Hypotheses
- Split scanline and the partially drawn line: E4.2.d.
- Whether weather particles write OAM.

## Tests
- `python scripts/tasks.py --check`: no errors or warnings.
