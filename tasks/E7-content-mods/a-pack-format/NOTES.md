# E7.a notes

## Files
- `docs/CONTENT_PACKS.md` (new): format 1 of content packs.

## Decisions
- **PRG as one blob + index** (`rom/prg.bin`, `rom/prg.index.json`) instead of one file per range: the classic
  inventory has ~1 300 ranges (E8.b); one file per range would hit the file-count limit and slow hashing.
- **CHR shipped whole** in the base pack: the renderer needs every tile, and the screen streams Core reads are
  inside it (E8.a: 10 947 CHR bytes read through `ClassicPrgRom`).
- **Mods never add readable bytes** (`PatchOutsideBase`): every write must fall inside the base ranges, so the
  sparse-ROM guarantees of E8.b (verified on 510 fresh matches) stay valid for modded games.
- **Two hashes over resolved content**: gameplay (PRG ranges + gameplay CHR; lobby must match) and presentation
  (palette, presentation CHR, music; may differ). Music and graphics do not change the simulation, so a player
  with another soundtrack can still join. Hashing resolved content makes folder/zip and file naming irrelevant.
- **Later wins, conflicts are warnings**: layering mods deliberately must stay possible; the loader still lists
  every byte written twice.
- **Typed kinds are placeholders with fixed rules** (1:1 mapping to classic bytes, no clamping; shots only if
  bit-exact; graphics never touch gameplay CHR): E7.c/E7.d/E7.f fill the schemas without changing the loader
  contract.
- **Unknown manifest fields are errors**: typos fail loudly; new fields come with a new `format`.
- **Field layout is gameplay data** (PRG terrain maps), field tiles are graphics.

## Verification
- Self-review against requirement 6 of the plan: field graphics (§3.7, graphics + field layout note), team
  graphics (§3.7 + palettes in §3.5), music `.nsf` (§3.8), team and player JSON (§3.5), special-shot JSON (§3.6),
  plus PRG/CHR ranges (§3.1–3.2), palettes (§3.3), sound effects (§3.8): all covered.
- Cross-check with consumer cards: E7.b (loader: §2, §4, §7, §8 error codes for its test list: wrong hash,
  missing file, unknown format, overlapping ranges, missing base requirement), E8.c (builder: §3.1–3.3, `source`),
  E8.d (client: run-time `ClassicDataMissingException`, §8).
- `python scripts/tasks.py --check`, `git diff --check`: clean (see commit).

## Open questions
Listed in `docs/CONTENT_PACKS.md` §10 (for E7.c, E7.d, E7.e, E7.f, E5 and the developer). For the developer:
whether netplay lobbies allow gameplay mods in M2 (the spec supports both).

## Handoff
- E7.b implements §1, §2, §4–§8 (typed kinds: accept the placeholders' `slot` field only and reject the kinds
  until E7.c/E7.d land, with `InvalidValue`/a clear "kind not supported yet" error).
- E8.c writes `rom/prg.bin` + `rom/prg.index.json` from `data/rom-ranges.json` (merge adjacent ranges), `rom/chr.bin`,
  `palette/nes.pal` (once E4.4.e exports the Mesen palette; until then the client default), and the manifest.
- E5.a: put the gameplay hash in the handshake (§6).
