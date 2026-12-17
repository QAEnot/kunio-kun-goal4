# E30.f notes: release manifests

## Files
- `src/Game.Update/` (new, net8.0, engine-free, `Kunio.Game.Update`): `PackageManifest.cs` with `PackageManifest`,
  `PackageFile`, `PackageCheck`, `PackagePaths`.
- `tests/Game.Update.Tests/` (new): `PackageManifestTests.cs`.
- `tools/Kunio.ReleaseManifest/` (new release tool, not in Kunio.sln like Kunio.PackBuilder): `versions`, `write`, `verify`.
- `Kunio.sln`: Game.Update and Game.Update.Tests added (src / tests folders).
- `scripts/Build-Release.ps1`: step 3b writes the four manifests; `-ManifestsOnly <release folder>`; BUILD-INFO.txt gets a
  `versions` line.
- `docs/BUILD.md` (manifests, where the versions come from, `-ManifestsOnly`, `verify`), `docs/UPDATES.md` §3 (file names,
  path rule details, strictness).
- Card scope extended: `tools/Kunio.ReleaseManifest/`, `Kunio.sln`, `docs/UPDATES.md`. `Export-Client.ps1` unchanged.

## Confirmed
- Manifest names: `game/manifest.json` (client), `game/manifest.editor.json`, `server/manifest.server-windows-x64.json`,
  `server/manifest.server-linux-x64.json`. Two components share each folder (the editor's exe sits next to the client's;
  both servers share `run-server.*`, `server.conf`, `DEPLOY.md` in `server/`), so one `manifest.json` per folder was not possible.
  Paths are relative to the manifest's folder.
- Versions come from the constants (`Hello.CurrentGameVersion` 0.1.1, `Hello.CurrentProtocol` 8, `SimulationVersion.Current` 1)
  compiled into the tool from the same commit: no parsing of sources, no change to the server exe. PowerShell 5.1 cannot load the
  netstandard2.1/net8 assemblies, so a tool is the simplest robust way; it also writes the JSON with the same code that reads it.
- On a copy of release 20261216-9c345a6 (`-ManifestsOnly`): client 195 files 182.3 MB, editor 2 files (KunioTeamEditor.exe has
  the same SHA-256 as Kunio.exe, 16e0ec3c…; its .pck equals Kunio.pck), server-windows-x64 4 files 45.5 MB, server-linux-x64 4
  files 46.1 MB. `verify` → complete; after changing DEPLOY.md → "differs DEPLOY.md", exit 1. Re-running gives the same client
  manifest hash (d531c1ccc90a…): output is byte-deterministic ('\n' line ends, no BOM, files sorted ordinally).
- Release file names fit the path rule (ASCII letters both cases, digits, `.`, `_`, `-`); mods' rule is lower case only, so the
  package rule keeps case and instead rejects case-insensitive duplicates and file/folder clashes.

## Hypotheses / open
- The editor package is only its exe + pck: it runs only beside a client of the same version (shared
  `data_Kunio.Client_windows_x86_64/`). E30.h should offer the editor together with (or after) the matching client.
- `-ManifestsOnly` stamps this checkout's versions (warns when BUILD-INFO.txt names another commit); old releases get no exact
  versions that way.
- Full Build-Release (Godot export) not run: step 3b calls the same `Write-Manifests` as `-ManifestsOnly`, which was run.
- The Linux exe's executable bit is not in the manifest (`run-server.sh` does `chmod +x`); a downloader on Linux must set it.

## Tests
- `python scripts/task.py test Game.Update.Tests "PackageManifest"`: 30 total, 30 passed (round trip byte-for-byte and hash,
  design shape, 15 bad paths, 5 accepted paths, clashes, strict-parse cases, file names, verify a temp folder, built-manifest rules).

## Handoff
- E30.g (server `--update <dir>`): load the four manifests with `PackageManifest.Load(Path.Combine(dir, PackageManifest.FileName(c)))`
  from `game/` and `server/`; UpdateOffer's H32 is `manifest.Sha256`; file index n = `Files[n-1]`.
- E30.h (client): verify staging with `manifest.Verify(dir)`; take files by size+SHA-256 from local installs.
- Godot client does not reference Game.Update yet (add `ProjectReference` in godot/Kunio.Client.csproj in E30.h).
