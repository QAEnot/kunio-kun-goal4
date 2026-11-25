# E8.e notes

## Files
- `src/Game.Content/Packs/ClassicDmcSamples.cs` (new): finds the DMC samples by running the ported sound driver:
  each sound id $01..$50 is requested on a cleared driver and updated 3600 frames; every `$4012/$4013` pair written
  before a `$4015` write with bit 4 is collected. `PrgRanges` maps samples to PRG offsets (fixed bank) and merges them;
  a sample that would wrap past $FFFF is rejected.
- `src/Game.Content/Packs/ClassicPackBuilder.cs`: writes `audio/dmc.bin` + `audio/dmc.index.json` (kinds
  `dmc-samples`, `dmc-index`, same index format as `rom/prg.index.json`); shared `Ranges` helper.
- `src/Game.Content/Packs/PackManifest.cs`: the two kinds are valid; `dmc-samples` needs `index`.
- `src/Game.Content/Packs/ContentPack.cs`: loads them (base only, one file), `ContentPack.DmcSamples`,
  `ResolvedContent.DmcSamples` / `TryReadSample(prgOffset)`; the presentation hash appends
  `dmc-samples <start> <length>` + bytes after the CHR; the gameplay hash and the sparse ROM are unchanged.
- `docs/CONTENT_PACKS.md`: kind table, manifest example, new §3.9, presentation hash order.
- `godot/Scripts/Audio/ApuPlayer.cs`, `godot/Scripts/Loop/MatchRunner.cs`: DMC fetches read the pack samples first
  (`Init(prg, content, ...)`). Scope extended for these and the doc.
- Tests: `tests/Game.Content.Tests/Packs/DmcSamplesTests.cs` (new, 3), `ContentPackTests.DmcSamplesStayOutOfTheGameplayHash`,
  `PackBuilderTests.BuiltPackPlaysLikeTheFullRom` (DMC bytes equal to the ROM).

## Confirmed
- Sound pointer table 00:89FD: ids $01..$50 point into $8AAC..$AB4F (min $8AAC = id $20, the first stream);
  from id $51 ($8A9D) the bytes are `4F 04 AB 8A 05 AB 8A 06 AB 8A ...` (id $51 would point to RAM $044F): not
  pointers. Ids $58..$7F, run anyway during exploration, left the modelled driver (reads of $2xxx-$5xxx).
- All 80 sounds run 3600 frames without leaving the modelled driver. Samples: `$4012=F9 $4013=08` ($FE40, 129 bytes;
  sounds 01-05, 07) and `$4012=FB $4013=10` ($FEC0, 257 bytes; sounds 01-07, 0B-0E): PRG 0x1FE40 + 385 (they overlap by
  one byte). Part of it ($FF01..$FFC0) is also read by Core (`ClassicBallCollision`) and was already in the PRG ranges.
- Rebuilt pack (`artifacts/packs/classic`, the previous one kept as `classic-pre-e8e`): `audio/dmc.bin` 385 B,
  gameplay hash unchanged `176169a5…`.
- `Test-GodotClient.ps1 -Capture a5-field-a`: with the pack `dmc_missing=0`, `peak=0.333` (same as ROM mode; before:
  811 missing, peak 0.205), exit 0.
- Full solution: Core 417/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Hypotheses / not verified
- That the game only requests ids $01..$50 (from the table's shape; the request sites were not all enumerated).
- 3600 frames per sound cover every stream branch (streams loop; no evidence of state-dependent branches that pick
  another sample). Not listened to with the pack.
- Bytes 0x8A9D..0x8AAB (after the table) are some other data, not identified.

## Handoff
Packs built before E8.e have no `audio/` files: they still load, DMC reads fall back to the PRG ranges (silent drums).
Rebuild with `tools/Kunio.PackBuilder`.
