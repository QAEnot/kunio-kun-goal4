# E8.c notes

## Files
- `src/Game.Content/Packs/ClassicPackBuilder.cs`: `ReadPrgRanges(json)` (PRG ranges of `data/rom-ranges.json`, sorted,
  adjacent/overlapping merged) and `Build(rom, json, outDir)`: `rom/prg.bin`, `rom/prg.index.json`, `rom/chr.bin`,
  `LICENSE.txt`, `manifest.json` (format 1, `source.romSha256`, sizes, SHA-256).
- `tools/Kunio.PackBuilder/` (`Program.cs`, csproj): thin CLI, not in `Kunio.sln`; verifies the ROM
  (`ClassicRomImage`), refuses an output inside a git repository unless under its `artifacts/`, builds, loads the
  pack back (`ContentPack.LoadSet`) and prints the gameplay hash.
- `tests/Game.Content.Tests/PackBuilderTests.cs`.
- Card: dependency on E4.6.a replaced by E7.b, `Kunio.sln` removed from the scope (coordinator decision below).

## Decisions
- **No `Kunio.sln` change, logic in Game.Content.** The card's dependency on E4.6.a (Codex's audio) existed only to
  avoid two leaves editing `Kunio.sln`. With the logic in `src/Game.Content` (already in the solution, tested from
  `Game.Content.Tests`) and the CLI outside the solution, E8.c no longer waits for audio. E4.6.a is unaffected.
- **No system palette yet**: `palette/nes.pal` is optional in the spec and comes from the Mesen export (E4.4.e).
- **No music**: the classic sound comes from Core's sound driver; NSF files are E7.e.
- Output folder must be new or empty (a rebuild never mixes old files).

## Verification
- `BuiltPackPlaysLikeTheFullRom`: pack built from the ROM into a temp folder, loaded through E7.b, sparse ROM; 3
  matches (seeds 1000..1002, pads 1+2 like `SeededPads`) of 6000 steps each with equal hashes every 100 steps on the
  full ROM and the pack. Pack: prg.bin 73 231 B, prg.index.json 26 448 B, chr.bin 131 072 B; gameplay hash
  `176169a5…a63cb1`.
- `BuilderRefusesANonEmptyFolder`, `RangesAreMerged`.
- CLI: `dotnet run --project tools/Kunio.PackBuilder -c Release -- <rom> E:/kunio-kun/artifacts/packs/classic` wrote
  and reloaded the pack (exit 0); with `E:/kunio-kun/data/evil-pack` it refused (exit 2, nothing written).
- Whole solution: see commit.

## Open questions
- First test version used random pad bytes including Start/Select: every match stopped after ~20 steps at the
  unported routine `$CB5F` (pause path). Not a pack issue; recorded for E3.

## Handoff
- E8.d: load `packs/classic/` (or a configured path) with `ContentPack.LoadSet` in the client.
- The developer's local pack is in `artifacts/packs/classic/` (git-ignored); rebuild after a new inventory.
