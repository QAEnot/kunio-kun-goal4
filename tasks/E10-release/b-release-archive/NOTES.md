# E10.b notes

## Files
- `scripts/Build-Release.ps1` (new): the pack rebuilt from both ROMs and compared with `artifacts/packs/classic` (replaced only when
  it differs, the old one kept), `Export-Client.ps1 -NoZip` (game + team editor), `dotnet publish` of the server for win-x64 and
  linux-x64 (single files, no .pdb), layout `game/` + `server/`, README from `deploy/release/README.ru.txt`, `BUILD-INFO.txt`, one zip
  (`ZipFile.CreateFromDirectory`: forward slashes, unpacks on Linux). Main-checkout inputs (Godot, templates, ROMs, pack) from a worktree too.
- `scripts/Export-Client.ps1`: `-NoZip`; templates from the main checkout in a worktree; absolute `-Out`.
- `deploy/release/README.ru.txt`, `run-server.cmd`, `run-server.sh` (key.txt made on the first run).
- `docs/BUILD.md` (Russian, the developer's guide); `docs/DECISIONS.md` (the rule).

## Checked
- `./scripts/Build-Release.ps1` from the worktree: pack rebuilt, same as the current one (hash e65c4519...); zip 164.4 MB
  (`artifacts/release/kunio-20261210-48e5bda.zip`, 359 MB unpacked).
- Unzipped into a temp folder: `game/Kunio.exe --headless -- --smoke-pack packs/classic`: KUNIO SMOKE OK, TEAM EDITOR ok, BOOT ok.
- `server/Kunio.Game.Server.exe host --config server.conf`: listening, protocol 5, pack hash e65c4519...; `probe` with the
  archive's pack: welcomed, the hash is the server's.
- Not run: the Linux binary (no Linux here); `KunioTeamEditor.exe` by its own name (same build; its scene passed the smoke).
