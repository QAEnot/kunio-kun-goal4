# E8.b notes

## Files
- `src/Game.Core/ClassicPrgRom.cs`: `FromRanges(IEnumerable<(int Kind, int Start, byte[] Bytes)>)`, `RangePrg`,
  `RangeChr`, `IsSparse`; presence bitmaps (`ulong[]`, one bit per byte) checked on every read path; `Bytes` and
  `Chr` throw `NotSupportedException` in sparse mode (no game code uses them, E8.a).
- `src/Game.Core/ClassicDataMissingException.cs`: kind (`prg`/`chr`) and offset. Deliberately not a
  `NotSupportedException`, which marks unported routines and is tolerated by frontier-aware loops.
- `tests/Game.Core.Tests/SparseRomTests.cs`: 10 fresh-seed matches in lockstep on full and sparse ROM; missing
  bytes and range validation; opt-in speed comparison (`KUNIO_RUN_FULL=1`); `KUNIO_SPARSE_SEEDS=first,count` for
  wider sweeps.
- Inventory changes (E8.a files, policy change found by this task): `research/tools/rom_inventory.py`,
  `data/rom-ranges.json`, `research/notes/ROM_DATA.md`, `tests/Game.Core.Tests/RomReadInventoryTests.cs`.

## Decisions
- **Verification on seeds never used for collecting.** The first version used the E8.a seeds and the default
  seeds; the start captures turned out to share one first logic-step state, so those were 3 distinct matches,
  all of them inside the collected set. Fresh seeds (100..109) failed at once, which is the point of this test.
- **Inventory keeps all listing data** (was: only touched tables). Failure 1: 00:9DB7, a pointer-linked sound
  subroutine script no collected run reached. All listing data is 65 924 bytes; the pack grows from 43 KB to 73 KB
  (56% of PRG), which is irrelevant next to robustness.
- **Listing row length = distance to the next row.** Failure 2: `DA .byte con_se_cb_DA, $04` shows one hex byte
  but covers two (00:9DB9 missing).
- **Indexed-reach rule** for the half-time menu cursor tables. Failure 3: 05:ACE7..ACEE (code) read by
  `ClassicHalfTimeMenu.Cursor` (05:822A) through `$2C` + (`$05CA` << 1 & $FF) when `$05CA` = `$C0..$C3` (menu $0D;
  seeds 106 and 2120). The pointees of the four 05:8205 pointer tables are kept 256 bytes long (835 bytes).
- **Inventory matches now 200 distinct seeds** (100..299, one capture) instead of 30 runs over identical states.

## Verification
- `SparseRomPlaysTheSameMatches` (seeds 1000..1009): 10 matches, 10 distinct final states, 9 to the end of
  results, 1 at the Core frontier `$C87B` on both ROMs with the same message; 100 237 steps, 997 checkpoints equal.
- Sweeps after the fixes: seeds 2000..2199: 200 matches, 197 to results, 2 243 279 steps, 22 341 checkpoints
  equal; seeds 3000..3299: 300 matches, 291 to results, 3 317 647 steps, 33 026 checkpoints equal. No missing byte.
- `MissingBytesThrowWithTheirOffset`: present bytes, `ReadWord`/`Slice`/`ReadChr`, missing PRG/CHR offsets in the
  exception, whole spans refused, conflicting overlap / out-of-range / unknown kind rejected.
- Performance (Release, `HeadlessFullMatchPerformanceTests`, 60 complete matches, full ROM): before 87 599
  steps/s, after 84 974 steps/s (−3.0%, limit 5%). Sparse vs full on one match (alternating, best of 3 × 3):
  full 92 020 / 91 210, sparse 81 910 / 82 098 steps/s (≈10% slower; the game needs ~20 steps/s).
- Inventory re-collection (`KUNIO_ROM_INVENTORY=1`): Core 417 passed, Presentation 48 passed.

## Open questions
- Code read as data on glitch paths no run reached would still throw `ClassicDataMissingException` (500 fresh
  matches found exactly one such path, now covered by a rule). The client must report it clearly (E8.d).
- The sparse-ROM bit check costs ≈10%; a dense copy with absent bytes marked elsewhere is possible if ever needed.

## Handoff
- E8.c: build the pack from `data/rom-ranges.json` (PRG/CHR ranges) and load it with `ClassicPrgRom.FromRanges`.
- E8.d: catch `ClassicDataMissingException` in the client and show kind + offset (ask the player to report it).
- After new Core ports: re-run the inventory (ROM_DATA.md) and a sweep (`KUNIO_SPARSE_SEEDS=2000,200`).
