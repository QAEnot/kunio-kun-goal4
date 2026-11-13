# Logic step schedule, NMI and RNG — 2026-11-12 (stage B4)

## Main loop: one iteration is one logic step

`07:C478` is the main loop. Each iteration:

1. `$51 = 0` (NMI frame counter for this step), far `$16` (`03:800F` → `03:BED4`:
   ball sprite CHR bank `$05BB`; corrected 2026-11-13 — the wind/tornado
   displacement is far `$15`, `04` entry `0x01001F`, called in sub-screen 2), `CEA0`
   (debug freeze while pad 3 Select is held; waits for NMI).
2. `$5A = $59`, `INC $0300`, far `$01`, **one RNG call** `07:EE35` from `C48C`.
3. `EDCD`: pads read via `EE06` until two reads agree, then press/hold edges
   (`$08..$0B` press, `$04..$07` hold). **Input is sampled once per step.**
4. `JMP ($2C)` through `tbl_C4A3[$58]`; screen 0 → `C506` → `JMP ($2C)` through
   `tbl_C51F[$59]` (match sub-screens).
5. Wait until the NMI has incremented `$51` to at least `$05E6`; `$52` records
   the largest count. With `$05E6 = 3` a step lasts at least three frames
   (≤ 20 steps/s on NTSC); when the work takes longer the step takes four.

Consequences, confirmed in all 32 usable captures (230 complete steps):

- 1 pad poll per step; 3–4 NMIs per step (A5 captures: always 4, i.e. lag).
- `$0300` (`ram_frm_cnt`, used by dribble lead, power duel parity, HUD blink)
  counts **steps**, not frames.
- Actions are routed from buttons (far `$17` = `04:B4B2`) at the **end** of the
  step and applied by `AA19` at the start of the next object step.

## Match sub-screens covered

| `$59` | Routine | Schedule |
| --- | --- | --- |
| 1 | `07:C57D` wait for kickoff | far `$00`, objects `BD6A`, `BECC`, `F3A5`, far `$14`, `D073`; if `$05B2` bit 7: status-bar flags, far `$17`, kickoff checks (`$5C` bit 5 → `C87B`, ball state bit 6) and the switch to play (`$59++`, buffers) |
| 2 | `07:C615` play | Start toggles pause (`$5C` bit 7, sounds 0/$2D or music); paused: `DE47`, `CAEE`, `CB5F`; else `DE0B`, `D6E7`, `DE47`, `CAEE`, far `$1E`, far `$17`, far `$00`, objects `BD6A`, far `$15`, far `$1B`, `C89C`, `BECC`, far `$14`, far `$11`, `D073` |

Other sub-screens (initial setup `C539`, goal/half-time/end states) do not
occur in the captures and are rejected by Core.

## Object step `06:BD6A`

`ABB3`; players 0..11 (`$57` bit 5 instead runs `ABB3` again and only the two
players selected by `$05CC`): `AA19`, far `$02` (bank-03 AI for X), `802D`
handler, `B2A4`, `EB8C`. Then `AAC8` for 0..11. Then the ball (X=12): `AB0B`,
`8C9D` handler, `9609`, `B8C5`, `B217` only when ball state bit 6 is set and
movement is 03/09/14, `AB52`, `EB8C`, `D5EF`, `B2A4`, `ABDE`.

## NMI/IRQ effects on RAM (`research/tools/nmi_writes.py`)

Interrupts end at `RTI` or at the `RTS` of the stack-unwinding NMI variant
(`07:FBDE`). Writes inside them, over B3 A/B and an A5 capture: sound driver
scratch `$00..$03` and `$0700..$07FF`, `$0C/$0D` (saved and restored), `$4C`,
`$4E`, `$51`, `$55`, OAM buffer `$0200..`, PPU queues (`$05AB`, `$05F8/9`,
`$0691..$06D9`), the stack page — and **gameplay**: `D891` in the NMI path
turns weather effect `$0466` from `$82` into `$02` and fills particle data in
`$0100..$0124`/`$0140`. The NMI also selects different PPU work by `$51`.

In the hybrid replay no interrupt-written byte outside the stack page had to be
adopted except sound, PPU, OAM and timing bytes; `$0466` never differed.

## RNG `07:EE35` call sites

Main loop `07:C48C` (once per step); bank-03 AI `86D1`, `86D8`, `8D30`, `A4BD`
(via vector `C015`); `07:D71A`; `06:AED8` (keeper save in `AD41`, ported);
`06:BEC1`. Across 44 traces, 714 RNG calls occur and none inside an interrupt handler.

## Core: `ClassicMatchStep`

`ClassicMatchStep.Run` implements the main loop iteration, `C506` for
sub-screens 1/2, `C57D`, `C615` and `BD6A` literally, including the scratch
writes of the indirect jumps (`$2C/$2D`). Every schedule leaf is reported to an
`IClassicStepHost`; Core executes the ported ones (RNG, far `$17` input
routing, `AA19`, `AAC8`, `AB0B`, `AB52`, `B217`, player handlers 01/20/09/0A,
ball handlers 01/03/04/05/06/07, sound IDs 1..$50, AI far `$00`/`$02`, and since
2026-11-13 the object-step leaves `ABB3`/`ABDE` (players linked by movement $14),
`9609` (electric-ball timer), `EB8C` (sprite priority list), `D5EF`/`D0D5` (sprite
palette), far `$16` (ball sprite bank), `B8C5` (ball against field edge and
goal frame, goal and score, `ClassicBallBounds`) and `B2A4` (weather contact)). `D5EF` returns the X register: when it
rebuilds the palette, `D0D5` leaves X = 16/32 and `B2A4` runs with that X, as in
the ROM. The object step `BD6A` is complete in Core except player/ball handlers not
yet ported (`802D`). Weather is in Core since 2026-11-13: wind and tornado pull
far `$15` (`ClassicWind`, `04:B316`), lightning and tornado far `$1E` (`ClassicStorm`,
`01:B9C0`, with nested far `$06` integrator and far `$1A` team palettes). The rest is
delegated (`host.Execute`): far `$01`, far `$11`, HUD/PPU, camera far `$1B`, other player/ball handlers
and the pad read `EDCD`, which is the natural input boundary for a server.

## Verification (`MesenMatchStepTests`)

Hybrid replay over all captures with start snapshots: **230 complete steps**,
**23,146 leaves** called by Core in the recorded order and with the recorded
object index, **21,148** executed by Core (8,721 before AI and the 2026-11-13
leaves), **23,376** boundaries where all RAM
outside the stack page (surface bytes included) equals Mesen. Core RAM carries
over from step to step; unported leaves get the recorded effects only when Core
asks for the same routine at the same position. Bytes written by an interrupt
since the previous boundary are adopted from Mesen; the test fails if such a
byte is outside the sound/PPU/OAM/timing/stack domain.

## Limits and hypotheses

- Only sub-screens 1 and 2 are evidenced; goal, half-time, set pieces and the end
  of the match need captures.
- A step that sets `$0466 = $82` and reads it again later in the same step could
  observe the NMI transition at a timing-dependent point (hypothesis; not seen).
- Lag changes wall-clock duration only; no gameplay byte depends on the frame
  count inside a step in the captures. The NMI's `$51`-dependent PPU work is
  presentation.
- Server tick = one main-loop iteration; input = the four pad bytes consumed by `EDCD`.

## Presentation leaves far $01 and far $11 (2026-11-13, static reading)

- far $01 = `04:800F`-table entry → `04:8031`: builds the OAM buffer from the sprite
  priority list `$A1+Y` (`$F4` entries; written by `07:EB8C`), sets sprite counter
  `$05E3 = $40`; skipped while `$5C` bit 7 (pause) is set.
- far $11 = `03:BF23`: on even step counts rotates the `$A1` list when 8+ entries are
  players/ball (sprite flicker) and otherwise reorders entries near the ball by Y.
- Static readers: the `$A1` list is read only by these two routines; `$05E3` only by
  `07:D947`/`07:DB28` (sprite output). Both are presentation for the simulation.
- Scratch check (`MesenMatchStepTests.CoreStepDoesNotDependOnPresentationScratch`, removed 2026-11-13: superseded by the headless run below):
  in 230 recorded steps the 6,953 writes of far $01/$11/$14 to scratch `$1C..$3B`
  were withheld and scratch was neither compared nor resynced; all other RAM
  still matched at every boundary. Confirmed within the captures: no routine run
  by Core consumes their scratch. Re-run 2026-11-13 after all recorded `802D` handlers
  moved to Core: still no dependency. Limits: remaining unported leaves (HUD/PPU,
  camera far `$1B`, `C89C`, `BECC`, ...) still receive recorded effects, and states outside the
  captures are not covered. Their non-scratch outputs (OAM `$0200..`, `$A1` list,
  `$F4`, `$05E3`) are presentation state and stay with the renderer.

## Remaining host leaves (2026-11-13, superseded below)

`SurveyDependenciesOnRemainingHostLeaves` (removed 2026-11-13, superseded by the headless run) drops one leaf at a time (all recorded
writes withheld, its written addresses excluded from comparison). Before porting,
`D6E7` (match clock; RNG consumer) and `D01F` (background palette) were the only
leaves whose absence changed other RAM. Ported since: `D6E7` with `D7A4/D74A/D77E`
and far $13 = `03:BAF9` (weather choice), `D01F`, camera far $1B = `03:BCF1` and
`CAEE` (read by simulation code statically, though not in the captures), field
events `C89C` with far $29 = `01:BE88` and far $2A = `06:9FDA` (empty in the captures).
Left to the host after that stage: far $01/$11/$14, `BECC`, `D073`, `DE0B`, `DE47`,
`F3A5`, `CEA0`, `EDCD`.

## Pad poll, visibility and the headless step (2026-11-13)

- `EDCD` and `CEA0` are ported (`ClassicPadPoll`); the host supplies the raw pad bytes
  through `IClassicStepHost.ReadPads` (one call per poll; `CEA0` polls once per frozen
  frame while pad 3 Select is pressed again). Verified by the 230 recorded polls.
- **Correction:** far $14 = `04:B204` is not presentation only. `B26E` clears and sets the
  visibility flags `$D9..$EB` for every sprite-list entry on screen; those flags are read
  by player contact `06:B3AA` (no contact unless both are visible), the surface lookups
  `06:977B`/`06:A02A`, the AI `03:B043`, the markers `07:CC3C` and footprints `07:D7FA`.
  Ported as `ClassicSpriteVisibility` with the depth sort `B20D` (24,000 ROM calls).
  Its screen positions `$03AF/$03C2/$03D5` are read only by far $01 and far $14.
- The sort keys `$C1+i` run up to `$C1 + count - 1`; with 25 or more entries they would
  overwrite `$D9..` after `B26E` set them (literal behaviour, not seen in the captures).
  Because the list includes the markers, `BECC` (objects `$0E..$12`, `07:CBD6`: follow
  the controlled player $20 above, or overview position camera + ($60, $CD) + target/16)
  is ported too (`ClassicMarkers`, 21,728 ROM calls).
- far $01 (`04:8031`) always ends with `$F4 = 0` except the paused early return; that
  is its only output read outside the renderer (by `EB8C`).
- `ClassicHeadlessHost` runs the step with pads only: it skips far $01/$11, `D073`,
  `DE0B`, `DE47`, `F3A5` (applying `$F4 = 0` for far $01) and throws for any other
  unported leaf. `MesenMatchStepTests.CoreRunsRecordedStepsWithPadsOnly`: all 230
  recorded steps from the capture starts, no recorded effects and no interrupt bytes
  adopted; all RAM outside the stack page, the presentation-written addresses and the
  interrupt-written addresses matches at all 23,376 boundaries. Excluded outside
  scratch/interrupt domain: `$44`, sprite-list entries rotated by far $11
  (`$A3 $A5 $A6 $A8`), `$F4`, `$F6/$F7`, palette buffers `$058D..$05AA`, `$05BC`,
  `$05E3`, HUD `$05F7/$05FA` (written by `C594` in Core, read only by `F3A5`).
- Confirmed within the captures: the simulation does not read NMI/IRQ-written bytes.
  Limits: the sound driver, goals, half time, set pieces and `802D`/`8C9D` handlers
  outside the captures; any of these throws in the headless host.
