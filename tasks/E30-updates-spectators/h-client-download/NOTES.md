# E30.h NOTES: the client's offer dialog, download, verification, staging

## Files
- New `src/Game.Update/PackageDownloader.cs` (`OfferedPackage`, `DownloadState`, `PackageDownloader`): engine and transport free
  (the caller sends PackageRequest and hands PackageChunk to `OnChunk`). Game.Update still references nothing (no cycle; Game.Net does
  not reference it either).
- New `src/Game.Update/InstallLayout.cs` (`InstallLayout`, `InstalledPackage`): `<root>/game/`, `versions/<v>/{game,server}/`,
  `versions/<v>/.staging/` with `.parts/` and `.complete-<component>` markers; `FromGameFolder(exe dir)` (null without `manifest.json`),
  `Installed()`, `Find(component, version, sha, protocol, simulation)`.
- New `godot/Scripts/Net/UpdateFlow.cs` (`UpdateFlow`: ticks, Accept → UpdateChoice(mask) + downloader, Decline → UpdateChoice(0),
  steps Offered/Downloading/Staged/Declined/Failed, `Hidden`; `UpdateLauncher` stub for E30.i), `godot/Scripts/Net/OwnInstall.cs`
  (the listen server's UpdateStore from `manifest.json` / `manifest.editor.json` next to the exe), their `.cs.uid`.
- `godot/Scripts/Net/NetSession.cs`: `Platform` (sent in Hello), `OwnLayout`, `Update` (made on UpdateOffer to the own client, fed
  PackageChunk, disposed on Leave), `PrepareOwnUpdates` (background store), `ServerOptions.Updates/UpdateRate` for the listen server,
  `JoinedAddress`.
- `godot/Scripts/Net/LobbyScreen.cs`: overlays `Update` (the dialog in RoomInfoScreen: `*`/`·` ticked component with its MiB, Скачать
  выбранное, Играть / Смотреть без обновления, Продолжить) and `Download` (`WaitingView` with `Progress` and «Загрузка версии X», a
  Скрыть button); the info screen's «Обновление до X» brings a hidden dialog back; a floor-only client's info line «Комната на версии
  X: вы её зритель». `UpdateDialog(u, text)` is static (lines, actions).
- `godot/Scripts/Net/JoinScreen.cs`: calls `PrepareOwnUpdates`. `godot/Kunio.Client.csproj`: references Game.Update.
- `src/Game.Net/Client/NetClient.cs`: optional `platform` (to `ClientHandshake`).
- `src/Game.Net/Server/ServerCore.cs`: `_playersChanged = true` after a successful LobbyRequest 11 / 12 (E30.d's finding).
- `data/text/ru.json`, `en.json`: `net.update.*` (26 keys), `wait.locker`, `wait.progress` (E30.e's handoff 1).
- Tests: new `tests/Game.Update.Tests/PackageDownloaderTests.cs` (9); `Game.Update.Tests.csproj` references Game.Net (the integration
  test); `tests/Game.Net.Tests/Server/SpectatorTests.cs` +1.
- `docs/UPDATES.md` §4 "Client side as built". Card scope extended for all of the above.

## Confirmed (tests)
- Client + editor packages staged and verified, markers written, `.parts` removed; the window reached 64 and never more; the editor's
  exe (= the client's) is never requested; received bytes = the deflated bytes of what travelled; requests past a file's end stay
  ≤ 5 per file (158 requests for 125 chunks of 8 files in the test).
- Files taken by size + SHA-256 from `<root>/game/` and `versions/0.1.5/` (another component's file too): only the manifest and the one
  changed file are requested; `Reused` = the rest; progress total = only what travels.
- Resume after an interruption: the second run requests no manifest, `Resumed > 0`, the bytes downloaded twice are < half of the first
  run's; a third run is staged at `Start` without a request.
- A deflated length of exactly two chunks: the empty answer at 8192 ends it.
- A file with other bytes → Failed, its part dropped, nothing marked; a manifest not the offered one → Failed before any file request;
  stray chunks are ignored.
- Against E30.g's real `UpdateStore` + `UpdateTransfer` (2 MB/s) with every message through `MessageCodec`: staged, the rate holds.
  Found there: an empty file deflates to **zero bytes** (DeflateStream with no write emits nothing), so its first answer is the end
  chunk: handled (an empty part).
- Layout: the root from `game/` and from `versions/<v>/game/`; a staged package counts only with its marker; Find by SHA, else by
  version + protocol + simulation.
- Players is resent after 11 and after 12 with the spectator flag on both clients.

## Hypotheses / not verified
- The dialog and the download view are not screenshotted or tried against a real server of another version (all our builds are
  protocol 8 / simulation 1 / 0.1.1: an offer needs a server with another game version and `--update`). Layout limits: RoomInfoScreen
  wraps lines at 30 characters and cuts actions at 29 («* Редактор команд 0.0 МБ» fits).
- `*` and `·` as the tick marks: `·` is in `data/font/extra.json`, `*` too; `[x]` was avoided (brackets not checked in the ROM font).
- Big files are inflated, hashed and copied on the main thread (the 109 MB exe: about a second of a frozen frame when it completes or
  is copied from another install). A background worker would remove it.
- A request the server refuses (never with ≤ 64 in flight) is never answered: the download would wait; there is no timeout.
- The listen server deflates its install (≈ 190 MB, CompressionLevel.Optimal) in the background when the netplay menu opens, once per
  run, also for a player who only joins; time not measured on a release.
- The Linux server's executable bit is not set after a download (E30.f's note); only Windows is served now.

## Tests
- `python scripts/task.py test Game.Update.Tests "PackageDownloader"`: 9/9. Whole `Game.Update.Tests`: 39/39.
- `Game.Net.Tests "Spectator|UpdateTransfer"` (with `NetClient|Handshake`): 38/38. `Game.Content.Tests "Text|Strings"`: 9/9.
- `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors. Godot `--headless --import` in the worktree: the two `.cs.uid`.

## Handoff
- **E30.i (updater):** move `versions/<v>/.staging/game/` → `versions/<v>/game/` (and `server/`) only for packages whose
  `.staging/.complete-<component>` holds their manifest's SHA-256 (`InstallLayout.IsComplete`); leave `.parts/` (a resume) alone or
  delete it. Replace `UpdateLauncher.Available` / `Restart(target, address)` (godot/Scripts/Net/UpdateFlow.cs): `target.EntryPath` is
  the exe (in `.staging/` for a staged one), `NetSession.JoinedAddress` the `--join`; the dialog then shows «Перезапустить в версии X» /
  «Запустить версию X» as actions. `InstallLayout.Installed()` lists the versions for Settings → «Версии».
- **E30.j (info spectator):** a floor-only client that declined has `NetSession.Update { Optional: false, Now: Declined }` and no
  LobbyState; the info screen shows `net.update.watching`: RoomInfo can fill that screen.
- **E30.l:** `wait.locker` / `wait.progress` are in data/text now.
