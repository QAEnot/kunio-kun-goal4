# E7.b notes

## Files
- `src/Game.Content/Packs/ContentPack.cs`: `ContentPack.Load(path)` (folder or `.kpack`), `ContentPack.Resolve(base, mods)`,
  `ContentPack.LoadSet(basePath, modPaths...)`, §6 hashes; `ResolvedContent` (sparse `Rom`, `PresentationChr`,
  `SystemPalette`, `GameplayHash`, `PresentationHash`, `PackList`, `Warnings`).
- `src/Game.Content/Packs/PackManifest.cs`: strict manifest parser; `PackVersion` (semver + comparator ranges).
- `src/Game.Content/Packs/PackFiles.cs`: folder and zip access with the §1 path rules and limits.
- `src/Game.Content/Packs/PackValidationException.cs`: `PackError` codes (§8), `PackWarning`.
- `src/Game.Content/Game.Content.csproj`: `netstandard2.1` → `net8.0` (+ nullable).
- `tests/Game.Content.Tests/Packs/ContentPackTests.cs`: 8 tests on synthetic packs.
- `docs/CONTENT_PACKS.md`: gameplay hash over maximal runs; `KindNotSupported`; the developer's decision that
  gameplay mods are allowed in netplay (§10).

## Decisions
- **Game.Content on net8.0.** System.Text.Json and zip are inbox there; every consumer (Godot client, server,
  tests) is net8.0; `netstandard2.1` was only needed for the removed Unity client. Core/Presentation stay
  netstandard2.1 (engine-independent). The Godot client still builds (0 warnings, 0 errors).
- **Gameplay hash over maximal runs of present bytes**, not the index entries: the same content split differently
  gets the same hash (tested). Spec updated.
- **Reserved kinds fail with `KindNotSupported`** (new code) instead of being ignored: silently ignoring a team mod
  would make two peers believe they play the same content.
- **Override conflicts only between mods** (the base is not an "owner"); one warning per pair of packs with the
  byte count.
- Everything is validated before anything is applied; `Resolve` builds new arrays and never mutates a loaded pack.

## Verification
- Content tests 31 passed (23 before + 8): valid base → sparse ROM (present bytes, missing byte throws, CHR, palette,
  hashes); folder = zip = split ranges hashes; mods in order + conflict warning + palette-only mod keeps the
  gameplay hash; wrong hash / missing file / wrong size / no pack; unsupported format, unknown field, `..` path,
  bad version, ROM mismatch, reserved kind; overlapping / unsorted / past-end / gap ranges; missing requirement,
  wrong version range, wrong order, duplicate id, base missing, several bases, patch outside base; zip slip and
  non-zip file.
- Whole solution: Core 417/5 skipped, Presentation 48, Oracle 82/1, Content 31. Godot client build clean.

## Open questions
- Card step "applies mods in order" for typed kinds waits for E7.c–f.
- Folder form does not check symlinks inside the pack folder (path rules forbid `..`, but a symlinked file is read).
  Low risk for local packs; revisit if packs are downloaded automatically.

## Handoff
- E8.c: write a pack this loader accepts (`rom/prg.bin` + `rom/prg.index.json`, `rom/chr.bin`, optional
  `palette/nes.pal`, manifest with `source.romSha256`), then `ContentPack.LoadSet(out)` and compare match hashes with
  the full ROM (as `SparseRomTests`).
- E8.d: `ContentPack.LoadSet` in the client; show `PackValidationException.Message` and warnings.
- E5.a: `ResolvedContent.GameplayHash` in the handshake.
