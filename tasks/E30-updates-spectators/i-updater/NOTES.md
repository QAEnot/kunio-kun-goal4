# E30.i NOTES: Kunio.Updater, side-by-side install, restart with --join, newest installed start

## Files
- New `src/Kunio.Updater/` (`Kunio.Updater.csproj`, `Program.cs`: `UpdaterProgram.Run(args, IUpdaterHost)`, exit codes 0/1/2/3/4,
  log `versions/<v>/updater.log`): net8.0 WinExe (no console window), references only Game.Update; with `-r win-x64` one
  self-contained trimmed single file (10.7 MB). Added to `Kunio.sln` (src folder).
- New in `src/Game.Update/`: `UpdateInstaller.cs` (staging → `versions/<v>/`, packs/mods copy), `VersionStart.cs` (installed
  clients, version compare, start choice `versions/start.txt`, redirect with loop guard, start args, `--join` parsing),
  `UpdaterCommand.cs` (the updater's command line, written by the client and parsed by the updater).
- New `godot/Scripts/Boot/VersionLauncher.cs` (+ `.cs.uid`): boot redirect, direct version start, updater start, `--join` once.
- `godot/Scripts/Boot/RomPicker.cs`: redirect once per run at `_Ready`; after the pack loads, `--join` opens the join screen; the
  options smoke opens and leaves Settings → Версии.
- `godot/Scripts/Net/UpdateFlow.cs`: `UpdateLauncher` implemented (Available = release install with the updater; staged →
  updater, installed → direct start; both quit). LobbyScreen untouched: its existing `UpdateLauncher.Available` branch now shows
  «Перезапустить в версии X» / «Запустить версию X» as actions.
- `godot/Scripts/Net/JoinScreen.cs` (`Prefill`: address + port filled, key empty and being typed, Играть, Enter joins),
  `godot/Scripts/Ui/Screens/JoinMenuScreen.cs` (`Fill`, `Edit`).
- `godot/Scripts/Ui/Screens/SettingsMenuScreen.cs` (page `Versions`: При запуске, a row per version Запустить / Эта, Назад; a note
  outside a release), `godot/Scripts/Settings/OptionsScreen.cs` (fills it from the install, saves the choice, starts a version).
- `data/text/ru.json`, `en.json`: `settings.versions*` (6), `net.join_key`; `net.update.later` now says "release build only".
- `scripts/Build-Release.ps1` step 2b: publishes the updater into `game/` before the manifests (so it is in `game/manifest.json`).
- `docs/BUILD.md` (step 3, section "Версии рядом и Kunio.Updater"), `docs/UPDATES.md` §7 "As built".
- Tests: new `tests/Game.Update.Tests/UpdaterTests.cs` (8); the test project references Kunio.Updater. Card scope extended.

## Confirmed (tests)
- Only packages marked complete (marker = manifest SHA-256) and still verifying are moved; an unmarked editor, a tampered file, a
  marker of another manifest stay in staging with `.parts/`; moved ones verify in place, markers removed; the old `game/` untouched;
  an emptied staging folder (with leftover parts) is removed.
- packs/ and mods/ copied from the running game folder, files already in the new version kept.
- Version listing: root first, then versions newest first; staged not listed; `0.1.10 > 0.1.9`, `0.2 > 0.1.99`, `0.1 < 0.1.0`.
- Redirect: only from `<root>/game/`; none when the root is the newest (or tied), with `--no-redirect`, with `KUNIO_REDIRECTED=1`,
  from `versions/<v>/game/`, when the target exe is missing; the choice wins, `game` = stay, an unknown choice falls back to the newest.
- Command line round trip; no key argument exists (`--key` rejected).
- Updater run with a fake host: no move while the pid runs (exit 3); then install and start `<target>/game/Kunio.exe -- --no-redirect
  --join 192.168.1.2:7777`; bad args → 1; missing exe → 4.
- Smoke of the real exe (build output, and once with the published single file via `KUNIO_UPDATER_EXE`): it waited for a ~2 s
  process, installed, and started the fake client (`Kunio.cmd`) which recorded `1 -- --no-redirect --join 127.0.0.1:7777`.

## Hypotheses / not verified
- Not tried end to end in an exported release (needs a server of another game version with `--update`): the redirect, the restart
  dialog actions and the `--join` join screen are built (0 errors) but not screenshotted. Godot is assumed to give the arguments after
  `--` to `OS.GetCmdlineUserArgs()`; the client reads both lists anyway.
- The team editor never redirects (its exe sits in `<root>/game/` too); starting the newest editor is not done.
- A brief window flash before a redirect (the boot scene starts, then quits).
- A listen-server host that restarts closes its room (the others are disconnected).
- Linux: the updater is published for win-x64 only; a Linux client would need `linux-x64` and the executable bit.

## Tests
- `python scripts/task.py test Game.Update.Tests "Updater"`: 8/8. `"Updater|PackageDownloader|PackageManifest"`: 47/47.
- `Game.Content.Tests "Text|Strings"`: 9/9. `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors.
- `dotnet publish src/Kunio.Updater -c Release -r win-x64`: one file, 10.7 MB, no trim warnings shown.

## Handoff
- **E30.k (smoke):** in an unpacked release, put a copy of `game/` as `versions/<newer>/game/` with a higher version in its
  `manifest.json` (re-written by `tools/Kunio.ReleaseManifest write`): `game\Kunio.exe` must start it (log `KUNIO VERSIONS start`);
  `-- --no-redirect` stays. For the restart: a server with `--update <release of another version>`, download, «Перезапустить в
  версии X» → `versions/<v>/updater.log`, the new client opens the join screen with the address filled in. Settings → Версии lists both.
