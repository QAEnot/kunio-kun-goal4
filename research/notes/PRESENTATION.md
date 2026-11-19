# Presentation: how a frame is produced

Survey for E4 (task E4.1). Sources: the annotated listing (`Kunio-kun_source/`, private) and the
ROM (`research/tools/asm.py`); fixed-bank reachability from the interrupt roots computed with a
throw-away closure walker (JSR/JMP/branches inside `$C000-$FFFF`). Static analysis only unless
marked otherwise; timing claims are hypotheses until E4.2.c compares frames with Mesen.

## Interrupt entry (07:FBBB)

`BIT $4F` selects the NMI variant:

| `$4F` bits 7/6 | Path | Use |
|---|---|---|
| 0 / 0 | `FBCB` | "wait" NMI: clears PPUCTRL bit 7 (`$4C`), reads `$2002`, drops the interrupt frame and returns to the caller of the wait (stack unwinding, `$4F` := pulled byte). No PPU work. |
| 1 / 0 or 0 / 1 | `FBDF` | short frame (screens without the HUD split) |
| 1 / 1 | `FC3D` | full frame (match field) |

Confirmed (static): both `FBDF` and `FC3D` run, in order:

1. `EE5A` — OAM DMA: `$2003` := 0, `$4014` := 2 (OAM from RAM `$0200-$02FF`).
2. `EFAD` — VRAM uploads (below).
3. MMC3 CHR R0/R1 (2 KiB background banks at PPU `$0000/$0800`) := `$05BC/$05BD`.
   `FC3D` also sets R5 (1 KiB at PPU `$1C00`) := `$05BB`. Bank select is written with bit 7 = 0
   (no CHR A12 inversion).
4. Scroll: `$2002` read, `$2005` := `$EC` (camera X lo), `$2005` := `$EE` (camera Y lo);
   PPUCTRL `$4C` bits 0/1 := camera X hi bit 0 / camera Y hi bit 0, written to `$2000`.
5. `FC3D` only: `$55` := 0, MMC3 IRQ latch `$C000` := `$B8`, reload `$C001`, enable `$E001`;
   then the weather routines `D993`, `D891`, `DB78`, `DA81`, `DCB1`.
6. `C308` — sound driver 00:8183 (ported, `ClassicSoundDriver.Update`).
7. `$51` += 1 (frame counter of the main loop), restore `$0C/$0D`, PRG bank, `$4E`, registers; `RTI`.

No PPUMASK (`$2001`) write occurs in the NMI; `$2001` is written by the main-loop code
(`ECCB`, from the shadow `$4D`).

## IRQ: the HUD split (07:FCD9)

Confirmed (static): the full NMI arms the MMC3 scanline counter with `$B8` (184). The IRQ handler
acknowledges (`$E000/$E001`), runs a one-iteration delay loop (`LDX #0; DEX; BPL` falls through at
once), then switches the lower part of the screen to the status bar:

- `$2005` := 0, `$2005` := 0;
- `$59 = 1`, or `$59 = 3` with (`$5C & 3) | $0559 | $055B` ≠ 0 (`FD0F`): `$4C` := (`$4C` & `$FC`) | 2,
  `$2000`, `$2006` := `$2A`, `$E0` (v = `$2AE0`: name table 2, coarse Y 23, fine Y 2), CHR R0 := 0,
  R1 := `$10`;
- otherwise (`FD4C`): `$4C` &= `$FC`, `$2000`, `$2006` := `$2A`, `$00` (v = `$2A00`: name table 2,
  coarse Y 16, fine Y 2), R0 := 4 (6 when `$052D` bit 6 is set), R1 := 2;
- `$E000` disables further IRQs this frame; `$55` += 1.

The IRQ only fires while the CPU's interrupt-disable flag is clear. Confirmed (static): `CLI` at
07:C469 (in the post-reset path `C3D4`, after `$58` := 1, `$59` := 0, `$E000`) and 07:D01D (end of
`CF93`, a setup ending with `$05F8` := `$80`, `$05E6` := 3); `SEI` at 07:C73F (after `INC $59`,
sub-screen transition) and at reset. Confirmed (Mesen PPU dumps, E4.2.c/d): during play
(`$58` = 0, `$59` = 2, I clear) the IRQ is taken every frame on line 184 and the status bar is
drawn from v = `$2A00`; on `$59` = 5 (`scout-10108`, I set) the IRQ is armed but never taken and the
frame has one scroll. The flag is CPU state, not RAM, so the presentation must derive it (from the
`CLI`/`SEI` sites in the ported flow) to know whether the split happens.

Measured split timing (Mesen 2.1.1, dots of the CPU accesses): `$E000/$E001` at line 184 dots 4-18,
`$2005` x2 at dots ~190-245 (fine X changes immediately, so the rest of line 184 is shifted),
`$2000` ~240-290, `$2006` x2 ~270-335 (the t→v copy lands about 3 dots later; when it falls inside
the prefetch at dots 321-336 the first tiles of line 185 mix old and new v), CHR R0 at line 184 dot
~339 or line 185 dot ~17 and R1 on line 185 before dot ~55 (inside the first fetch groups of line 185).
The software PPU reproduces all of this dot by dot (`ScanlineRenderer`); 34 dumped frames are
pixel-identical with Mesen.

Consequence for the renderer when the IRQ is taken: one mid-frame change of v, PPUCTRL and CHR R0/R1 at about scanline
185. The exact scanline and the dot of the `$2006` write decide which line shows the switch.
That is the hypothesis E4.2.d settles against Mesen screens. Without the full NMI
(`FBDF`), no IRQ is armed and the frame has a single scroll.

The mirroring register `$A000` is written by the reset code (`0`, vertical) and by the screen
loader (`E828`, `E941`); the PPU model needs both modes.

## VRAM uploads (07:EFAD)

`EFAD` dispatches on screen `$58` / sub-screen `$59` and, during the match, on the frame
counter `$51`:

- `$58 ≠ 0`, or `$59 = 0`, or `$59 ∈ {7, 9, $0B..}` (`EFE5`): the generic queues. For each of
  the attribute (`$0693`), graphics (`$06B6`) and palette (`$06D9`) buffers whose address-high byte
  is not negative: PPUCTRL increment bit := `$0690/$0691/$0692`, `$2006` := hi, lo; length
  (`$0695/$06B8/$06DB`) bytes from the buffer data to `$2007` (length ≥ `$21` loops forever);
  head := `$FF`. Core already ports the RAM side as `ClassicVramFlush`.
- `$59 ∈ {5, 8, $0A}` with `$05E8 ≠ 0`: far `$04` (01:B0B9, 159 instructions; footprints/menu
  graphics).
- `$59 ∈ {1..4, 6}` (match), by `$51`:
  - `$51 = 0` → `F0B4`:
    - `$05AB` bit 7 set → `F0CE..F160`: two field tile columns from `$0142..`/`$015C..` to `$20xx`/`$28xx`, and,
      with bit 6, attribute bytes from `$058F/$059A` and `$0596/$05A1`;
    - else goal flag `$05F5 ≠ $FF` → `F166` (goal display, branches to F17A/F2AC/F2EA);
    - else `$05F8` (status-bar kind) negative → `E170` (status bar, 72 instructions).
    - Corrected 2026-11-19: an earlier version of this note called F166 the tile refresh.
  - `$51 = 1` → `D61A`: HUD attribute row `D6CF` for `$59 = 2/6`.
  - `$51 ≥ 2` → `F340`:
    - the generic queues if any is pending;
    - else, for `$59 = 2/6` equal to its copy `$5A`, six HUD tiles `$05A5..` to `$2A2D`;
    - then `$05F0` footprints: address `$05E8,X/$05EC,X`, tile `$FF`.

The three frames of a logic step thus do different upload work. The presentation port must run
the NMI once per frame with the `$51` of that frame, not once per step.

## Weather particles in the NMI

`D993` (`$0466` = `$81/$01`), `D891` (`$82/$02`), `DB78` (`$83/$03`), `DA81` (`$84/$04`),
`DCB1` (`$05/$06`). About 580 instructions. Confirmed (static):

- the `$8x` value means "initialise": the routine seeds the particle table `$0100..$0124/$0140`
  from the RNG bytes `$45/$46` (read only) and stores `$0x` into `$0466`;
- the `$0x` value means "animate".

Particles reach the screen through the OAM buffer (to verify in the port).

Finding about Core (no current impact, deviation from the hardware): Core never runs these
routines, so after a weather change `$0466` keeps bit 7 set. Every Core read of `$0466` drops bit 7
(`& $7F`, `<< 1`), so the simulation is unaffected. But the RAM image differs from the console's
in `$0466`, `$0100..$0140` and the other NMI-owned bytes. This matters for RAM hashes between
processes that do and do not run the presentation (netplay). See "Ownership" below.

## Presentation leaves called from the logic step

The headless host skips these (`ClassicHeadlessHost.IsPresentation`). They run inside the step
at fixed points of the schedule, on the live RAM:

| Leaf | Size (instructions, reachable) | Output |
|---|---|---|
| far `$01` → 04:8031 | 323 | OAM buffer `$0200` from objects; empties the sprite list (`$F4` := 0, already applied by the host) |
| far `$11` → 03:BF23 | 97 | sprite flicker / order |
| far `$03` → 03:A995 | 199 | name-table text of the field setup (queues) |
| 07:DE0B | 26 | background CHR bank (`$05BC/$05BD`) |
| 07:DE47 (+E15B) | ~400 | graphics streaming into the queues |
| 07:F3A5 | 35 | HUD buffer |
| 07:E3D9 (+E481..E5A1) | ~270 | field name tables after a screen change: direct `$2006/$2007` writes with rendering off |
| 07:E828 screen loader | ~300 incl. E8E6 decompression | name tables from CHR-stored data, `$A000` mirroring, `$2001` |

`E3D9` and `E828` write the PPU directly (rendering off), not through the queues. Their port needs
the same PPU write interface as the NMI.

## Per frame vs per step

- Per frame (60.0988 Hz): the NMI. That covers OAM DMA, `EFAD` with that frame's `$51`, CHR R0/R1/R5,
  scroll and PPUCTRL, the IRQ split, weather particles, sound and `$51++`.
- Per logic step (every `$05E6` frames, normally 3): the presentation leaves above, at their places
  in the schedule.
- Inside a step: Core models each full-NMI wait (fades, menus, results screen; 22 call sites in
  the half-time menus and the results screen) as `ClassicVramFlush.Run` and/or `ClassicNmi.Frame`.
  These are real frames on the console, and the renderer must see them.

## Proposed architecture

- `PpuState` (E4.2.a): VRAM, mirroring, palette, OAM, the CHR source through MMC3 R0..R5,
  PPUCTRL, PPUMASK, the loopy v/t/x/w.
- `PpuBus` (E4.3.a): a CPU-side register interface (`$2000-$2007`, `$4014`, MMC3 `$8000/$8001`/
  `$A000`, IRQ latch). The port of the original code writes to it exactly as the ROM does.
- A per-frame raster event list records a register change at a scanline. The IRQ handler's
  writes go there with the scanline from E4.2.d.
- `ClassicPresentation` (E4.3): a decorator over `IClassicStepHost`. In `Execute` it runs the
  ported presentation leaves on the live RAM. Per frame it runs the NMI port. In-step waits are
  reached through a Core frame hook.
- Ownership (decision for netplay, later): the presentation writes RAM bytes the simulation never
  reads (OAM buffer, queues, particles, `$0466` bit 7, `$51`/`$55`, scratch). Either every process
  runs the RAM side of the presentation, or the authoritative hash excludes those bytes. For the
  offline MVP the presentation runs on the match RAM, as on the console.

## Open questions

- How the IRQ timing (line 184, dots of the handler's writes) is produced without an emulator: the
  presentation port must schedule the handler's writes at the measured dots (E4.3.b).
- Whether the weather routines also write OAM, or only `$0100..`, and how `$0100..` reaches OAM.
- Sprite-0 hit and sprite overflow: not used. Static search of all banks: the only `$2002` tests are the
  vblank waits of the reset code (`BIT $2002` at 07:FDA4/FDA9); every other `$2002` read is a latch reset
  (no AND/branch on the value follows). The renderer needs neither flag, but the 8-sprites-per-line
  limit stays (the picture depends on it).
- Lag frames: a step that overruns its frames repeats the previous OAM and scroll on hardware. Core
  does not model lag, so the presentation will not show it either.
