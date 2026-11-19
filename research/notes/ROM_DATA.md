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
   - 30 headless matches (first three start captures × 10 seeds, pads 1 and 2): 27 reached the end of the
     results screen, 3 stopped at the Core frontier (routine `$C87B` not ported; their reads up to there count);
   - every sound id `$01..$50` with 600 driver frames;
   - every record of the screen loader table 07:EA1A (37 screens; all stream from CHR).
   Per byte the collector keeps the first reading class (a game-code reader replaces a test reader).
2. **Listing tables.** `research/tools/rom_inventory.py` widens every dynamic read inside a data table of the
   annotated listing (`.byte`/`.word`/`.dbyt` rows between labels) to the whole table, so indices that no test
   hit are still kept. Reads outside listing data (code bytes read as data) are kept byte-exact.
3. **Static check.** The same tool maps every hex literal `$8000-$FFFF` on a ROM-reading line of `src/` to PRG
   offsets (with the source banks the file uses) and adds the listing tables that dynamic reads missed.

Regenerate:
```
KUNIO_ROM_INVENTORY=1 dotnet test tests/Game.Core.Tests -c Release
KUNIO_ROM_INVENTORY=1 dotnet test tests/Game.Presentation.Tests -c Release
python research/tools/rom_inventory.py data/rom-ranges.json artifacts/rom-reads.*.json
```

## Totals

| | Kept | Of 128 KiB | Notes |
|---|---:|---:|---|
| PRG | 42 973 bytes | 32.8% | 34 233 read dynamically, the rest are unread entries of touched listing tables |
| CHR (through `ClassicPrgRom`) | 10 945 bytes | 8.4% | compressed screen streams (screen loader 07:E8E6) and menu 8 |
| Whole-span reads | none | | `Bytes`/`Chr` have no caller in `src/` (only `ClassicRomImageTests` reads `Bytes`) |

The CHR pattern data itself (tiles) is read by the software PPU (`PpuState`, Presentation) from a CHR array, not
through `ClassicPrgRom`: the pack must ship CHR graphics as tile data anyway (E8.c), so it is not listed here.

## PRG by source bank

| Source bank | PRG bytes kept | of 16 KiB |
|---|---:|---:|
| 00 | 10546 | 64.4% |
| 01 | 2467 | 15.1% |
| 02 | 11489 | 70.1% |
| 03 | 4376 | 26.7% |
| 04 | 1447 | 8.8% |
| 05 | 3729 | 22.8% |
| 06 | 4650 | 28.4% |
| 07 | 4269 | 26.1% |

Largest readers per bank (bytes kept, first reader per byte; the content of each table is documented with its
reader class and in the listing):

| Bank | Readers (bytes) |
|---|---|
| 00 | ClassicSoundDriver 7544, ClassicTextWriter 2446, ClassicKickoffSetup 321, ClassicHalfTimeCondition 115, ClassicMatchStep 62 |
| 01 | ClassicGroundMovement 1121, ClassicTeamStats 396, ClassicStorm 320, ClassicTerrain 180, ClassicBallPass 179 |
| 02 | ClassicGroundMovement 3843, ClassicTerrain 3489, ClassicBallPass 2067, ClassicAnimationScript 601, ClassicResultsScreen 369 |
| 03 | ClassicAiOrders 2465, ClassicAiTeam 1586, ClassicMatchStep 106, tests only 91, ClassicAi 88 |
| 04 | ClassicBallCarry 392, ClassicAnimationScript 322, ClassicShot 263, ClassicPadRouter 240, ClassicWind 100 |
| 05 | ClassicHalfTimeMenu 1325, ClassicMenuScreen0D 799, ClassicMenuScreen0A 340, ClassicKickoffSetup 318, ClassicMenuScreen7 280 |
| 06 | ClassicAnimationScript 1092, ClassicBallCollision 840, tests only 575, ClassicActionTransition 369, ClassicBallPass 349 |
| 07 | ClassicSpritePalette 902, ClassicAiTeam 441, ClassicFade 365, ClassicBallPass 347, ClassicWeatherA 313 |

Notes: bank 00 is mostly sound data (`ClassicSoundDriver`) and text (`ClassicTextWriter`); bank 02 holds the
tables read by movement, terrain and pass code; 07:D891 (`ClassicWeatherA`) reads 256 bytes of its own code
as random data.

## PRG and CHR by reader

Bytes of a range read by several classes are split evenly between them. `tests only`: bytes seen only from
test code (kept for safety, see "Open questions").

| Reader | Kind | Bytes (shared ranges split evenly) | Ranges | Banks |
|---|---|---:|---:|---|
| ClassicScreenLoad | chr | 10091 | 1 |  |
| ClassicSoundDriver | prg | 7545 | 81 | 00, 07 |
| ClassicGroundMovement | prg | 4997 | 234 | 01, 02, 06 |
| ClassicTerrain | prg | 3675 | 189 | 01, 02, 07 |
| ClassicBallPass | prg | 2944 | 353 | 01, 02, 06, 07 |
| ClassicAiOrders | prg | 2526 | 52 | 03, 07 |
| ClassicTextWriter | prg | 2448 | 18 | 00, 07 |
| ClassicAnimationScript | prg | 2105 | 37 | 02, 04, 05, 06 |
| ClassicAiTeam | prg | 2028 | 64 | 03, 07 |
| ClassicHalfTimeMenu | prg | 1362 | 82 | 05, 07 |
| ClassicBallCollision | prg | 1079 | 40 | 06, 07 |
| ClassicMenuScreen0D | prg | 1042 | 33 | 05, 07 |
| ClassicSpritePalette | prg | 902 | 18 | 07 |
| ClassicMenuScreen8 | chr | 854 | 1 |  |
| tests only | prg | 835 | 45 | 02, 03, 04, 05, 06, 07 |
| ClassicKickoffSetup | prg | 640 | 16 | 00, 05, 07 |
| ClassicBallCarry | prg | 576 | 30 | 02, 04, 06, 07 |
| ClassicMatchStep | prg | 526 | 33 | 00, 01, 02, 03, 04, 06, 07 |
| ClassicResultsScreen | prg | 455 | 31 | 02, 07 |
| ClassicTeamStats | prg | 396 | 9 | 01, 07 |
| ClassicMenuScreen0A | prg | 388 | 7 | 05, 07 |
| ClassicActionTransition | prg | 369 | 7 | 06 |
| ClassicFade | prg | 365 | 12 | 07 |
| ClassicBallRoll | prg | 361 | 15 | 01, 02, 06 |
| ClassicStorm | prg | 347 | 10 | 01, 05, 07 |
| ClassicShot | prg | 346 | 18 | 01, 02, 04, 06, 07 |
| ClassicScoreScreenMotion | prg | 335 | 21 | 02, 07 |
| ClassicWeatherA | prg | 313 | 4 | 07 |
| ClassicMenuScreen7 | prg | 313 | 31 | 05, 07 |
| ClassicMenuScreen8 | prg | 312 | 32 | 00, 01, 02, 04, 05, 07 |
| ClassicFieldMotion | prg | 293 | 13 | 06, 07 |
| ClassicVictoryMotion | prg | 269 | 6 | 02 |
| ClassicHalfTimeCondition | prg | 256 | 6 | 00, 07 |
| ClassicVerticalMotion | prg | 256 | 4 | 06 |
| ClassicPadRouter | prg | 240 | 14 | 04, 07 |
| unknown | prg | 234 | 38 | 03, 07 |
| ClassicPlanarMotion | prg | 175 | 6 | 06 |
| ClassicStartEnvironment | prg | 172 | 5 | 05, 07 |
| ClassicTargetGeometry | prg | 131 | 1 | 07 |
| ClassicScreenLoad | prg | 124 | 6 | 07 |
| ClassicSecondHalfSetup | prg | 110 | 7 | 05, 07 |
| ClassicPlayerHandlers | prg | 105 | 14 | 02, 06 |
| ClassicWind | prg | 100 | 1 | 04 |
| ClassicCrowdSetup | prg | 98 | 5 | 01 |
| ClassicPassSetup | prg | 98 | 6 | 06 |
| ClassicPlayerAnimation | prg | 95 | 11 | 06, 07 |
| ClassicAi | prg | 88 | 2 | 03 |
| ClassicBallContact | prg | 74 | 3 | 06 |
| ClassicAirMovement | prg | 74 | 10 | 06 |
| ClassicBallBounds | prg | 60 | 5 | 06 |
| ClassicMarkers | prg | 58 | 38 | 07 |
| ClassicScoreScreenInput | prg | 43 | 3 | 04, 07 |
| ClassicFieldEvents | prg | 40 | 5 | 01, 07 |
| Ball926B | prg | 35 | 2 | 06 |
| ClassicBallMotion | prg | 35 | 6 | 06 |
| Movement8225 | prg | 19 | 1 | 06 |
| Movement896C | prg | 19 | 1 | 06 |
| ClassicMatchFlow | prg | 18 | 1 | 01 |
| Movement8571 | prg | 16 | 1 | 06 |
| ClassicPlayerContact | prg | 14 | 2 | 06 |
| ClassicMenuScreen0B | prg | 13 | 2 | 05 |
| ClassicSpriteBanks | prg | 11 | 2 | 03 |
| ClassicSpriteOrder | prg | 10 | 10 | 07 |
| ClassicStartReset | prg | 10 | 1 | 05 |
| ClassicPadGestures | prg | 9 | 1 | 07 |
| ClassicPadInput | prg | 9 | 1 | 07 |
| ClassicStartDefaults | prg | 8 | 1 | 05 |
| ClassicMatchClock | prg | 5 | 2 | 03, 07 |
| Movement869A | prg | 5 | 1 | 06 |
| Ball9226 | prg | 5 | 1 | 06 |
| ClassicKickoffInput | prg | 3 | 1 | 04 |
| ClassicPlayerBallAction | prg | 2 | 1 | 06 |
| Movement80F9 | prg | 2 | 1 | 06 |
| ClassicInputDispatcher | prg | 1 | 1 | 04 |
| ClassicStartMenuTail | prg | 1 | 1 | 07 |
| ClassicCpuSpace | prg | 0 | 1 | 07 |

## Static check results

`rom_inventory.py` reports 29 literals that hit neither a listing table nor a dynamic read; all were checked by
hand:

- 13 are range bounds (`address >= 0x8000` in the CPU-space helpers).
- 13 are step-host leaf addresses in `ClassicMatchStep` (`host.Leaf(0xD073, ...)`; `$AAC8`, `$AB0B`, `$AA19`
  show up with ambiguous banks).
- 1 is a `case 0xBA05` label in `ClassicStorm` (dispatch on a routine address).
- 2 (`$800F`/`$8010` in `ClassicScreenLoad.FromPrg`, 07:E8BA) are the stream pointer read from the operand of the
  `JMP` at `$800F` of PRG bank `$1F`. No record of the screen table uses this path (all 37 stream from CHR) and
  no test reaches it; menu 0A sets `$1F`/`$34`/`$35` itself (covered by its ROM test). If a pack ever needs it,
  E8.b's sparse ROM throws with the offset.

Two tables came from the static check only: 03:9372 (4 bytes, `ClassicAiOrders`, ball-zone orders) and 06:94BF
(1 byte, `ClassicBallMotion`).

## Open questions

- **Rare indices outside listing tables.** Byte-exact reads outside listing data (code read as data, CHR streams)
  are as complete as the tests that drove them. E8.b proves the list by running headless matches on a ROM built
  from these ranges only; any miss throws with its offset.
- **Attribution.** The collector records only the first reader per byte and re-checks a byte first seen from a
  test at most 200 times, so `readers` is a hint, not a complete list, and 896 bytes are labelled `tests only`.
- **Core frontier.** Code paths that Core does not port yet (e.g. `$C87B`) read nothing here; every newly ported
  routine must re-run the inventory (`E8` handoff).
