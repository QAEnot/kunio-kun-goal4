# ROM data the game code reads (E8.a)

Inventory of every PRG and CHR byte that Core and Presentation read through `ClassicPrgRom`, the base of the
ROM-free classic content pack (epic E8). The machine-readable list is `data/rom-ranges.json` (offsets and lengths
only, no ROM bytes; PRG offset = iNES file offset − `0x10`, CHR offset = offset inside the 128 KiB CHR ROM).

## How it was built

1. **Dynamic.** `ClassicPrgRom.ReadObserver` (internal, null in the game) reports every read path: `ReadByte`,
   `ReadWord` (two bytes), `Slice` (each byte), `ReadChr`, and the whole-span accessors `Bytes`/`Chr`.
   `RomReadCollector` (tests, opt-in `KUNIO_ROM_INVENTORY=1`) observes a whole test process and writes
   `artifacts/rom-reads.<test assembly>.json`. Inputs of the run of 2026-11-19:
   - the whole Core test suite (415 tests: every ROM differential test of the ported routines, menus,
     results, kickoff, sound, crowd, weather...) and the whole Presentation test suite (37 tests);
   - 200 headless matches (first start capture, seeds 100..299, pads 1 and 2; the start captures share their
     first logic-step state, so the seed makes the match): 197 reached the end of the results screen, 3 stopped at
     the Core frontier (routine `$C87B` not ported; their reads up to there count);
   - every sound id `$01..$50` with 600 driver frames;
   - every record of the screen loader table 07:EA1A (37 screens; all stream from CHR).
   Per byte the collector keeps the first reading class (a game-code reader replaces a test reader).
2. **All listing data.** `research/tools/rom_inventory.py` keeps **every** data table of the annotated listing
   (`.byte`/`.word`/`.dbyt` rows between labels; a row's length is the distance to the next row). E8.b showed why
   keeping only the tables a read touched is not enough: on fresh seeds the game read sound subroutine scripts
   (e.g. 00:9DB7) that are linked by pointers and that no collected run reached. Tables no read touched are listed
   with `"source": "listing"` and no readers. Reads outside listing data (code bytes read as data) are kept
   byte-exact.
3. **Indexed reach.** Pointees of the half-time menu pointer tables read by 05:8205 (`ClassicHalfTimeMenu.Tables`:
   05:90CA, 05:9B20, 05:A673, 05:ABF1) are kept 256 bytes long, because 05:822A (`Cursor`) reads them with
   `$05CA << 1`, an 8-bit index that a glitch state (`$05CA` = `$C0..$C3` in menu `$0D`) pushes past the table into
   code (05:ACE7-ACEE: found by the sparse-ROM check on seeds 106 and 2120). Rule list: `INDEXED_REACH` in the tool.
   **Reads past a table's end** (E8.h) join that table: 05:8D4A (`ClassicMenuScreen5`) prints the text 05:8DA9 (19 bytes)
   through 05:8DBB, an `RTS` (E8.g: the client stepped into the original's menu 02/05). List: `READ_PAST` in the tool.
   The listing flags 60 more instructions right after a table "C D" (run and read as data, 131 bytes); none is a
   confirmed read, so they are not kept (hypothesis: reads past a table in states no run reached).
4. **Static check.** The same tool maps every hex literal `$8000-$FFFF` on a ROM-reading line of `src/` to PRG
   offsets (with the source banks the file uses) and adds the listing tables that dynamic reads missed.
5. **Proof (E8.b).** `SparseRomTests` builds `ClassicPrgRom.FromRanges` from this list and plays matches on seeds
   that were not used for collecting (1000..1009 always; 2000..2199 and 3000..3299 swept once) in lockstep with
   the full ROM; RAM hashes must agree every 100 steps.

Regenerate:
```
KUNIO_ROM_INVENTORY=1 dotnet test tests/Game.Core.Tests -c Release
KUNIO_ROM_INVENTORY=1 dotnet test tests/Game.Presentation.Tests -c Release
python research/tools/rom_inventory.py data/rom-ranges.json artifacts/rom-reads.*.json
```

## Totals

| | Kept | Of 128 KiB | Notes |
|---|---:|---:|---|
| PRG | 73 231 bytes | 55.9% | 37 271 read dynamically; all 65 924 bytes of listing data; 835 bytes of indexed reach; code read as data |
| CHR (through `ClassicPrgRom`) | 10 947 bytes | 8.4% | compressed screen streams (screen loader 07:E8E6) and menu 8 |
| Whole-span reads | none in game code | | `Bytes`/`Chr` have no caller in `src/`; only tests (`ClassicRomImageTests`, `SparseRomTests` checking that a sparse ROM refuses them) |

The CHR pattern data itself (tiles) is read by the software PPU (`PpuState`, Presentation) from a CHR array, not
through `ClassicPrgRom`: the pack must ship CHR graphics as tile data anyway (E8.c), so it is not listed here.

## PRG by source bank

| Source bank | PRG bytes kept | of 16 KiB |
|---|---:|---:|
| 00 | 12607 | 76.9% |
| 01 | 14592 | 89.1% |
| 02 | 12591 | 76.8% |
| 03 | 4604 | 28.1% |
| 04 | 13074 | 79.8% |
| 05 | 5820 | 35.5% |
| 06 | 4927 | 30.1% |
| 07 | 5016 | 30.6% |

Largest readers per bank (bytes kept, first reader per byte, `(listing only)` = tables no read touched; the content of each table is documented with its
reader class and in the listing):

| Bank | Readers (bytes) |
|---|---|
| 00 | ClassicSoundDriver 7901, ClassicTextWriter 2446, (listing only) 1526, ClassicKickoffSetup 321, ClassicMatchStep 120 |
| 01 | (listing only) 12125, ClassicTerrain 1402, ClassicTeamStats 396, ClassicStorm 295, ClassicBallPass 168 |
| 02 | ClassicTerrain 7600, ClassicBallPass 2146, (listing only) 899, ClassicResultsScreen 620, ClassicAnimationScript 601 |
| 03 | ClassicAiOrders 2590, ClassicAiTeam 1567, (listing only) 120, tests only 93, ClassicAi 88 |
| 04 | (listing only) 11502, ClassicAnimationScript 447, ClassicBallCarry 392, ClassicShot 263, ClassicPadRouter 240 |
| 05 | (listing only) 2027, ClassicHalfTimeMenu 1083, ClassicMenuScreen0D 828, ClassicMenuScreen0F 375, ClassicMenuScreen0A 340 |
| 06 | ClassicAnimationScript 1129, ClassicBallCollision 831, ClassicBallPass 609, tests only 583, ClassicActionTransition 354 |
| 07 | ClassicSpritePalette 854, (listing only) 603, ClassicAiTeam 446, ClassicBallPass 353, ClassicFade 351 |

Banks 01 and 04 hold about 23.6 KB of listing data that no run read (`(listing only)`). Hypothesis, not checked:
tables of screens Core does not port yet (title, team selection, the E3 menus) or unused data; E3 work will show
it. Notes: bank 00 is mostly sound data (`ClassicSoundDriver`) and text (`ClassicTextWriter`); bank 02 holds the
tables read by movement, terrain and pass code; 07:D891 (`ClassicWeatherA`) reads 256 bytes of its own code
as random data.

## PRG and CHR by reader

Bytes of a range read by several classes are split evenly between them. `tests only`: bytes seen only from
test code (kept for safety, see "Open questions").

| Reader | Kind | Bytes (shared ranges split evenly) | Ranges | Banks |
|---|---|---:|---:|---|
| ClassicScreenLoad | chr | 10091 | 1 |  |
| ClassicTerrain | prg | 9008 | 200 | 01, 02, 07 |
| ClassicSoundDriver | prg | 7901 | 39 | 00, 07 |
| ClassicBallPass | prg | 3279 | 232 | 01, 02, 06, 07 |
| ClassicAiOrders | prg | 2651 | 46 | 03, 07 |
| ClassicTextWriter | prg | 2448 | 18 | 00, 07 |
| ClassicAnimationScript | prg | 2267 | 29 | 02, 04, 05, 06 |
| ClassicAiTeam | prg | 2013 | 64 | 03, 07 |
| ClassicHalfTimeMenu | prg | 1137 | 77 | 05, 07 |
| ClassicBallCollision | prg | 1108 | 33 | 06, 07 |
| tests only | prg | 1047 | 78 | 00, 01, 02, 03, 04, 05, 06, 07 |
| ClassicMenuScreen0D | prg | 863 | 32 | 05, 07 |
| ClassicMenuScreen8 | chr | 854 | 1 |  |
| ClassicSpritePalette | prg | 854 | 16 | 07 |
| ClassicResultsScreen | prg | 701 | 24 | 02, 07 |
| ClassicKickoffSetup | prg | 626 | 17 | 00, 05, 07 |
| ClassicMatchStep | prg | 594 | 27 | 00, 01, 02, 03, 04, 06, 07 |
| ClassicMenuScreen0A | prg | 567 | 10 | 05, 07 |
| ClassicBallCarry | prg | 510 | 26 | 04, 06, 07 |
| ClassicMenuScreen0F | prg | 417 | 4 | 05, 07 |
| ClassicTeamStats | prg | 396 | 9 | 01, 07 |
| ClassicMenuScreen8 | prg | 383 | 14 | 00, 01, 02, 04, 05 |
| ClassicActionTransition | prg | 354 | 8 | 06 |
| ClassicFade | prg | 351 | 8 | 07 |
| ClassicStorm | prg | 327 | 30 | 01, 05, 07 |
| ClassicWeatherA | prg | 313 | 4 | 07 |
| ClassicShot | prg | 298 | 12 | 04, 06, 07 |
| ClassicFieldMotion | prg | 293 | 13 | 06, 07 |
| ClassicHalfTimeCondition | prg | 256 | 7 | 00, 07 |
| ClassicVerticalMotion | prg | 256 | 4 | 06 |
| unknown | prg | 253 | 37 | 03, 07 |
| ClassicPadRouter | prg | 240 | 14 | 04, 07 |
| ClassicPlayerHandlers | prg | 209 | 17 | 02, 06 |
| ClassicScoreScreenMotion | prg | 201 | 16 | 02, 06, 07 |
| ClassicVictoryMotion | prg | 196 | 6 | 02 |
| ClassicStartEnvironment | prg | 172 | 5 | 05, 07 |
| ClassicScreenLoad | prg | 133 | 6 | 07 |
| ClassicTargetGeometry | prg | 131 | 1 | 07 |
| ClassicMenuScreen9 | prg | 101 | 4 | 05, 07 |
| ClassicCrowdSetup | prg | 98 | 5 | 01 |
| ClassicPassSetup | prg | 98 | 6 | 06 |
| ClassicPlayerAnimation | prg | 91 | 11 | 06, 07 |
| ClassicAi | prg | 88 | 2 | 03 |
| ClassicMenuScreen7 | prg | 88 | 17 | 05, 07 |
| ClassicAirMovement | prg | 87 | 13 | 06 |
| ClassicWind | prg | 84 | 4 | 04 |
| ClassicFieldEvents | prg | 82 | 5 | 01, 07 |
| ClassicBallContact | prg | 61 | 4 | 06 |
| ClassicSecondHalfSetup | prg | 61 | 8 | 05, 07 |
| ClassicPlanarMotion | prg | 60 | 6 | 06 |
| ClassicBallBounds | prg | 60 | 5 | 06 |
| ClassicSoundEffects | prg | 58 | 1 | 00 |
| ClassicMarkers | prg | 58 | 38 | 07 |
| ClassicWeatherD | prg | 48 | 1 | 07 |
| ClassicStartTransition | prg | 43 | 3 | 05 |
| ClassicBallMotion | prg | 36 | 6 | 06 |
| ClassicGroundMovement | prg | 36 | 3 | 06 |
| ClassicScoreScreenInput | prg | 35 | 4 | 04, 07 |
| ClassicBallRoll | prg | 31 | 2 | 06 |
| ClassicMenuScreen0B | prg | 31 | 3 | 05 |
| Ball926B | prg | 26 | 2 | 06 |
| Movement8225 | prg | 19 | 1 | 06 |
| Movement896C | prg | 19 | 1 | 06 |
| ClassicMatchFlow | prg | 18 | 1 | 01 |
| ClassicPlayerContact | prg | 18 | 3 | 06 |
| Movement8571 | prg | 16 | 1 | 06 |
| ClassicWeatherB | prg | 12 | 1 | 07 |
| ClassicMatchClock | prg | 11 | 2 | 03, 07 |
| ClassicSpriteBanks | prg | 11 | 2 | 03 |
| ClassicSpriteOrder | prg | 10 | 10 | 07 |
| ClassicStartReset | prg | 10 | 1 | 05 |
| ClassicPlayerBallAction | prg | 10 | 2 | 06 |
| ClassicPadGestures | prg | 9 | 1 | 07 |
| ClassicPadInput | prg | 9 | 1 | 07 |
| ClassicStartDefaults | prg | 8 | 1 | 05 |
| ClassicCpuSpace | prg | 7 | 2 | 07 |
| Movement869A | prg | 5 | 1 | 06 |
| ClassicKickoffInput | prg | 4 | 2 | 04 |
| test:SparseRomTests | chr | 2 | 1 |  |
| Movement80F9 | prg | 2 | 1 | 06 |

## Static check results

`rom_inventory.py` reports 26 literals that hit neither a listing table nor a dynamic read; all were checked by
hand:

- 13 are range bounds (`address >= 0x8000` in the CPU-space helpers).
- 10 are step-host leaf addresses in `ClassicMatchStep` (`host.Leaf(0xD073, ...)`).
- 1 is a `case 0xBA05` label in `ClassicStorm` (dispatch on a routine address).
- 2 (`$800F`/`$8010` in `ClassicScreenLoad.FromPrg`, 07:E8BA) are the stream pointer read from the operand of the
  `JMP` at `$800F` of PRG bank `$1F`. No record of the screen table uses this path (all 37 stream from CHR) and
  no test reaches it; menu 0A sets `$1F`/`$34`/`$35` itself (covered by its ROM test). If a pack ever needs it,
  the sparse ROM throws with the offset.

One table came from the static check only: 03:9372 (4 bytes, `ClassicAiOrders`).

## Open questions

- **Code read as data.** Bytes outside listing data are kept only when a run read them (D891's own code, the
  cursor glitch). Another rare glitch path could read code no run reached; the sparse ROM then throws
  `ClassicDataMissingException` with the offset (never silently wrong). The client (E8.d) must report it, and the
  offset goes into `INDEXED_REACH` or a new rule after analysis. 500 fresh matches found exactly one such path.
- **Attribution.** The collector records only the first reader per byte and re-checks a byte first seen from a
  test at most 200 times, so `readers` is a hint, not a complete list (1 059 bytes are labelled `tests only`).
- **Core frontier.** Code paths that Core does not port yet (e.g. `$C87B`) read nothing here; every newly ported
  routine must re-run the inventory (commands above) and the sparse-ROM check.
