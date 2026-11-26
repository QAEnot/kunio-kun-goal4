# Modern view: background, sprites and camera (E11.a)

This note gives the ROM evidence for E11.b-d: a 16:9 view of the field without the 64/8 sprite limits or flicker.
It describes what the original builds and keeps; nothing here changes Core.

## 1. Field background

**Map format** (07:E3D9 full upload, port `Port/ClassicFieldNameTables.cs`; 07:DE47 scroll columns, port
`Port/ClassicGraphicsStream.cs`):
- **Bank.** The field data lies in PRG bank `$5F3` (mapped by EED3 at $8000/$A000); the field variant is `$5E5`.
- **Page table.**
  - Tiles: word at `$8014 + 2·$5E5`. Attributes: word at `$801C + 2·$5E5` (same layout).
  - The table holds 8 page pointers, then 8 more for the puddle variants (+$10 bytes).
  - Page `p` takes its puddle variant when bit `p` of `$5F1` is set (07:E15B).
- **Pages.** A page is 32 tiles (256 px) wide. It is a list of row pointers (2 bytes each); a row is 32 tile
  indices.
  - Pages 0-3: the upper part of the field, 30 rows, name table $2000.
  - Pages 4-7: the lower part, 16 rows used, name table $2800.
  - The full upload uses page `$ED` and `$ED + 1` for the top and `$ED + 4`, `$ED + 5` for the bottom (E405, E418).
- **Checked in the ROM** (field `$5F3 = 2`, `$5E5 = 0`, the only one in the captures):
  - page table $8024;
  - pages at $8064, $80A0, … each $3C bytes = 30 row pointers;
  - puddle pages at $8244…;
  - rows are shared (e.g. $8424, plain grass, repeats).

  Other grounds and weather variants use other `$5F3`/`$5E5`; E11.b must read the table for each.
- **Field size.** 4 pages × 256 = **1024 px wide**; 30 + 16 rows = 46 rows = **368 px high**.
- **Name tables.** Horizontal mirroring, so each name table is only **32 tiles (256 px) wide**.
  - Scrolling right/left, 07:DE47 builds the column that enters the view into the buffers $0142 (26 tiles, $2000)
    and $015C (16 tiles, $2800).
  - The NMI uploads them (07:F0CE..F165, `Port/ClassicFieldColumns.cs`) with the attribute bytes when `$05AB`
    bit 6 is set.
  - Only the visible 256 px (+1 column) exist in VRAM at any time.
- **HUD.** It lives at $2A00 (rows 16-29 of the $2800 table). Its tiles come from 07:E610 and its attributes from
  07:E608 (07:E5A1). The new HUD (E14.f) replaces it.

**Dynamic writes into the name tables**, all ported in `Port/`:
- the scroll columns (above);
- footprints in mud/snow (`ClassicFootprints`, 07:D7FA, queue $05E8/$05EC);
- the VRAM upload queue (`ClassicVramUpload`/`ClassicVramDispatch`): goal display, score board, setup text;
- the status bar (`ClassicStatusBar`), in the HUD area.

They address the 32-column name table, i.e. the field column modulo 32 inside the current window.

**For E11.b:**
- Build `FieldLayer` from the map (pages × rows × puddle bits and attributes); no ported code needs to run.
- Changes in the field (footprints, goal display) are mirrored from the name-table writes. Name-table column `c` is
  the field column `≡ c (mod 32)` inside the window [`$EC`/8, `$EC`/8 + 32].
- The scroll stream itself need not be mirrored: it rewrites map tiles.
- Footprints are erased by the stream when their column re-enters the window, as in the original. In the wide view
  they stay visible in the margins until then.
- Refresh `FieldLayer` from the map at every full upload (E3D9: kickoff setup, ground or puddle change: `$5F1`).

## 2. Camera and vertical extent

07:BD56..BE5C (`Core/ClassicCamera.cs`, far $1B); applied at 07:CAEE.
- **Camera.** `$EC/$ED` = X, `$EE/$EF` = Y (the copy `$F0..$F3` is the next step's value). The ball or holder is
  followed with a lead `$5F6` of ±$30..$D0.
- **Clamps in play.**
  - X `$0040..$02C0`: a 256 px view covers $40..$3C0, with 64 px of field never shown at each end.
  - Y `$0000..$00AF`.
- **Score sub-screens** (`$59` = 5 or ≥ 8): X `$0030..$01D0`, Y = 0.
- **Visible field height.** The HUD split IRQ (07:FCD9, MMC3 counter at **line 184**; `Port/ClassicHudSplit.cs`)
  starts the HUD, so the field shows lines 0-183. At the lowest camera the field is visible to y = $AF + 184 = 359
  of 368.
- **Sprite limit line.** The field setup before each kickoff (07:CF93, `ClassicMatchStep.FieldSetup`) sets
  `$56 = $B1`: sprite parts whose top is at line ≥ $B1 are not drawn. Menus, results and power-on use `$F0`.

**For E11.d** (proposal; the developer chose a bottom HUD panel):
- Canvas **416 × 234** (exactly 16:9): field area 416 × 184 (the original's field height) and a HUD panel of 50
  lines. 4:3 stays 256 wide (classic view).
- View X = camera X + 128 − 208, **clamped to 0..1024 − 416 = 608**, so the view never leaves the field data. At the
  camera clamps the unclamped view would run 16 px past each end.
- Vertical: as the original (camera Y, 184 lines).

## 3. Sprites

The chain per step (Core main code, then the presentation):
1. **07:EB8C** (`Core/ClassicSpriteOrder.Append`), after each object in the object step, appends the object to the
   list `$A1..` (count `$F4`), but in a match only if it is visible:
   - airborne: `X | $40` (wide shadow) first;
   - visible: `X | $1D` (ball: `$80` via EBED);
   - else, a player state with bit 7: `X | $20` (shadow kept while on the page).
2. **far $14 = 04:B204** (`Core/ClassicSpriteVisibility`):
   - computes the 8-bit screen X `$3AF+o`, Y `$3D5+o` and Y − Z `$3C2+o` relative to the camera copy;
   - removes entries with X outside 8..$FF or off the 256-line page;
   - sets the **visibility flags `$D9+o`**;
   - sorts by depth (descending Y − camera Y, B20D).
3. **far $11 = 03:BF23** (`Port/ClassicSpriteFlicker`): **the flicker.** On even frames ($300 bit 0 clear):
   - if ≥ 8 list entries are players (< 12), the list is reversed;
   - else a group of ≥ 4 players within $18 lines vertically is rotated.

   This alternates priority so that the PPU's 8-per-line limit drops different sprites on alternate frames.
4. **far $01 = 04:8031** (`Port/ClassicSpriteOam`): builds OAM $0200..$02FF from the list.
   - Per object: animation `$74+o`, metasprite set `$61+o` (tables 04:83D8, 04:83BC palette, 04:82C6 tiles for
     sizes < 6), palette `$55C+o`.
   - Per sprite part:
     - dropped when its Y offset reaches the limit `$1F`, which 8089..8098 compute from the object's Y and Y − Z
       (only when Z lifts it), or when its line is ≥ `$56` (HUD line);
     - X is dropped when it wraps across the 0/255 edge relative to the object's X;
     - **at most 64 sprites** (index wraps at $FC → stop).
   - Shadows: entry types $20 (one sprite, tile $A1) and $40 (two sprites, tile $B7); type 3 is a single sprite.
   - With weather (`$466 ≠ 0`) OAM $00..$2F (12 sprites) is kept for the weather drawn by the NMI (rain, lightning;
     `Core/Weather`), in 256 px screen coordinates.

**The visibility flags `$D9..$EB` are simulation state.** Player contact (06:B3AA), surface lookups (06:977B,
06:A02A), the AI (03:B043), markers (07:CC3C) and footprints (07:D7FA) read them. So an object outside the original
256 px window behaves as "not visible", for example it leaves no footprints.

**Decision (developer, 2026-11-26):** an object inside the 16:9 view must behave as visible, and the weather must
cover the whole view. This becomes a Core match rule `ViewRule.Wide` (E11.g, E11.h); `Classic` stays equal to the
ROM. The "ignoring visibility" plan below is replaced: under `Wide` Core's own list already holds every object in
the view.

**For E11.c**, re-running the classic builder with a wider camera is not enough:
- its screen X is 8-bit and it cuts at the 0/255 edge;
- the list is already culled to the window by step 2, and in a match EB8C adds only visible objects.

Plan instead:
- Refactor `ClassicSpriteOam` into a per-object emitter. It takes the object's entry type, a 16-bit screen X/Y and
  writes sprite parts to a sink. The classic path keeps its 8-bit tests and 64 limit through the same code, and
  the classic tests must stay pixel-equal.
- The modern layer:
  - makes an entry for every active object with EB8C's type rules, ignoring visibility;
  - computes 16-bit screen positions against the wide view;
  - orders them by the B20D depth key (stable, **no BF23 flicker**);
  - emits without the 64 limit;
  - renders without the 8-per-line limit (E4.7.b) and drops parts below line 184 (the field area).
- Weather sprites must cover the wide view: generate the same effect across the extra width (cosmetic; the RAM
  weather state is unchanged).

## E11.b findings (field layer)

- The stream column starts at row 4 (`$058D = $80 + column`, 26 tiles): rows 0-3 of the top table are never
  rewritten after E3D9, so the console repeats the kickoff window's rows 0-3 every 32 columns. The layer shows the
  map there (an original limit removed; developer to confirm).
- `$05F1` (puddle bits) changes in a match without a full upload; new columns come from the current variant.
- The 33rd column and the ninth attribute block alias the first ones in the 32-column name table; after a score
  sub-screen stale tiles stay until the stream rewrites them.
- Footprint tiles ($FF) are written by a later NMI than the step that queued them.

## Open questions

- Grounds and weather variants other than `$5F3 = 2`, `$5E5 = 0`: page tables are read from the ROM per field, not
  checked here.
- Score sub-screens (camera Y = 0, X clamp $30..$1D0): whether the wide view looks right there, or whether they stay
  4:3 inside the 16:9 canvas. Decide in E11.d with screenshots.
- Exactly which objects count as "active" for the modern list (players 0-11, ball 12, others up to $12 such as
  referee or markers): from EB8C's callers (06:BD6A object step, 06:BECC markers).
