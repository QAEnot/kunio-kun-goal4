# E8.a notes

## Files
- `src/Game.Core/ClassicPrgRom.cs`: internal `ReadObserver` (kinds `ReadPrg`, `ReadChrByte`, `ReadWholePrg`,
  `ReadWholeChr`) called on every read path; null in the game.
- `src/Game.Core/AssemblyInfo.cs`: `InternalsVisibleTo("Kunio.Game.Presentation.Tests")` (the collector sets the
  observer there too).
- `tests/Game.Core.Tests/RomReadCollector.cs` (linked into `tests/Game.Presentation.Tests` by its csproj): opt-in
  (`KUNIO_ROM_INVENTORY=1`) whole-process collector, writes `artifacts/rom-reads.<assembly>.json`.
- `tests/Game.Core.Tests/RomReadInventoryTests.cs`: always-on check of the observer (every path, zero behaviour
  change over 600 match steps); opt-in inventory scenarios (30 matches, sounds $01..$50, 37 screens).
- `research/tools/rom_inventory.py`: merge of the logs, widening to listing tables, static literal check,
  `data/rom-ranges.json` and `artifacts/rom-inventory.summary.md`.
- `data/rom-ranges.json` (offsets/lengths/readers only), `research/notes/ROM_DATA.md`.

## Decisions
- **Whole test process instead of re-implementing setups.** The existing ROM differential tests already drive
  every ported routine with broad RAM states (menus, results, kickoff, sound...). Collecting during the whole
  suite covers card step 2(b) and more, without copying their generators. The card's scenarios (a) and (c) and a
  screen-table scenario are added explicitly.
- **Listing tables kept whole.** Random states and 30 matches do not hit every index of every table; a table
  touched once is kept entirely (34 233 → 42 973 bytes). Reads outside listing data stay byte-exact.
- **Bytes first seen from tests are kept** (reader `tests only`, 896 bytes): the collector caps stack re-checks
  per byte (200) for speed, so a later game-code reader may be hidden. Safer for E8.b; costs < 1 KiB.
- **Inventory matches tolerate the Core frontier**: 3 of 30 runs stop at the unported routine `$C87B`; their
  reads count, at least half must finish (27 did).
- **Static check per file, not per call site.** Reads go through per-class helpers with computed addresses, so
  the tool takes hex literals on ROM-reading lines and maps them with the banks the file uses. 29 leftovers were
  reviewed by hand (ROM_DATA.md, "Static check results"): none is a missed table.

## Findings
- Whole-span accessors `Bytes` and `Chr` have **no caller in `src/`** (only `ClassicRomImageTests` reads `Bytes`;
  `RomPicker` copies CHR through `ReadChr`). E8.b can make them full-ROM-only.
- All 37 screen-loader records stream from CHR (07:E8E6); the PRG path 07:E8BA is not used by the table.
- 07:D891 (weather 2, Presentation) reads 256 bytes of its own code (07:D891-07:D990) as data.

## Verification
- `KUNIO_ROM_INVENTORY=1`: Core 415 passed / 4 skipped (the always-on observer test skips itself in this mode),
  Presentation 37 passed. 30 matches: 27 to the end of results, 3 at `$C87B`.
- Inventory: PRG 42 973 bytes in 1 304 ranges, CHR 10 945 bytes, no whole-span reads.
- `data/rom-ranges.json` checked to hold only `kind/start/cpu/length/readers/source` fields.
- Normal run: see the commit (whole solution).

## Open questions
- Readers are first-reader hints, not complete lists (attribution varies a little between runs).
- Byte-exact reads (code as data, CHR streams) are as complete as the tests; E8.b's sparse-ROM match comparison
  is the proof.

## Handoff
- E8.b: build the sparse ROM from `data/rom-ranges.json`; `Bytes`/`Chr` can be full-ROM-only (no callers).
- Every newly ported routine (E3, E4.3) should re-run the inventory (commands in ROM_DATA.md) before E8.c packs.
