# E8.d notes

## Files
- `godot/Scripts/Boot/KunioSession.cs`: game data source `Prg` (pack sparse ROM or full ROM), `Content` (pack),
  `Rom`/`RomPath` (developer option), `SourceName`; `UsePack` / `UseRom`.
- `godot/Scripts/Boot/RomPicker.cs`: boot loads the pack first (settings `[pack] path`, then `packs/classic` next to the
  executable, then in the editor `../artifacts/packs/classic`); clear error when missing; the ROM row is hidden behind
  "Developer: use a ROM instead…" (debug builds only); smoke `--smoke-pack <dir>` (and still `--smoke-rom`), both with
  `--smoke-capture`.
- `godot/Scenes/Boot.tscn`: title/hint for the pack, `UseRom` button, `Row` unique name.
- `godot/Scripts/Loop/MatchRunner.cs`: runs on `KunioSession.Prg` (added to the scope).
- Cards: E8.d depends on E4.7.a instead of E4.7.c (only the settings file is needed for the pack path); E4.7.c now
  depends on E8.d (both edit the boot screen).

## Verification (headless, Godot 4.7.2)
- `--smoke-pack artifacts/packs/classic`: `KUNIO SMOKE OK: pack classic@1.0.0 gameplay hash 176169a5…a63cb1, frame
  61440 pixels`, exit 0.
- `--smoke-pack … --smoke-capture a5-field-a… --smoke-input`: the match runs from the pack (sparse ROM, no ROM file):
  60 steps, 20.0/s, input moves pad 0's player x 500 → 630 (same as with the full ROM), exit 0.
- `--smoke-rom … --smoke-capture …`: developer path unchanged, exit 0.
- `--smoke-pack E:/nowhere`: `ManifestMissing`, exit 1.
- Not verified: the interactive boot screen (no display): automatic pack discovery in the editor and in an export,
  the developer button.

## Handoff
- `scripts/Test-GodotClient.ps1`: add `-Pack <dir>` (passes `--smoke-pack`) and prefer it over `-Rom` when given; also
  fall back to the main checkout's `Godot4/` in worktrees (E4.4.b note).
- Export (E10): copy the pack into `packs/classic` next to the executable at packaging time, never into the repo.
