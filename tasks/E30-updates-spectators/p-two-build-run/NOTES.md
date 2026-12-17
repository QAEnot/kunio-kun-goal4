# E30.p NOTES: two release builds of different versions over real UDP

## Files
- New `scripts/Test-UpdateRelease.ps1`: builds A (this checkout) and B (a temporary detached worktree of HEAD in `-Work`, its
  `Hello.CurrentGameVersion` patched to the next number, removed afterwards), runs B's dedicated server with `--update <B>`, drives A's
  exported client, checks everything below, prints `UPDATE RELEASE ok` with the numbers. Everything is in `-Work` (default
  `%TEMP%\kunio-e30p`, about 1 GB, kept); the clients' `APPDATA` points there, so the developer's settings and logs are not touched.
  `-Reuse` keeps the builds, `-Rate` sets the server's `--update-rate`.
- **Scope extended** (no flag existed to answer the offer of an exported client headless):
  - new `godot/Scripts/Net/UpdateReleaseSmoke.cs` (+ `.uid`): the test-only driver, off unless the environment variable
    `KUNIO_SMOKE_UPDATE` (`accept`, `decline`, `boot`) is set; an environment variable because the updater and the redirect pass only
    `--no-redirect --join` on. It is compiled into release builds but does nothing there.
  - one call each in `LobbyScreen.cs` and `RomPicker.cs`, a few lines in `JoinScreen.cs` (types the key on a `--join` screen).

## Confirmed (four full passes; the last one with two fresh builds of the merged state, phase-0-foundation d05bbbc included)
- A 0.1.1 → B 0.1.2, both protocol 8, simulation 1. The server reads, checks and deflates its 4 packages in 13-14 s before it listens.
- Decline: an A client that joins as a spectator gets the offer (client, editor, server-windows-x64, all ticked), sends UpdateChoice 0,
  is still a spectator in the lobby 5 s later; the server logs «declines the update: keeps its role».
- Accept: all three packages on channel 2; the staged manifests equal B's, every staged file's size and SHA-256 match (197 + 2 + 4
  files), each `.complete-*` marker holds its manifest's SHA-256, no parts left. No request re-sent, no duplicate.
- `Kunio.Updater` waited for the game, moved the 3 packages into `versions/0.1.2/{game,server}/` (verified again against B), copied
  16 files of `packs/`, removed `.staging` and started B's client with `-- --no-redirect --join 127.0.0.1:7791`.
- B's client showed the join screen with address and port filled and the key empty; with the key it joined as a player, no offer.
- A's root `game\Kunio.exe` started plainly handed over to `versions\0.1.2\game\Kunio.exe`.

## Numbers (localhost, 203 files, 7 travel)
| Run | Deflated | Last chunk | Average | Staged |
|---|---|---|---|---|
| default 4 MB/s | 46.5 MiB | 18.4 s | 2.53 MiB/s | 21.0 s |
| default 4 MB/s, fresh builds | 46.4 MiB | 18.6 s | 2.49 MiB/s | 21.3 s |
| `-Rate 100` | 46.4 MiB | 18.6 s | 2.49 MiB/s | 21.3 s |
| default, merged with d05bbbc, fresh builds | 46.4 MiB | 23.7 s | 1.96 MiB/s | 26.3 s |

- **The card's 4 MB/s is not reached**, and the server's limit is not what holds it: 100 MB/s gives the same time. By second the
  download runs at ≈ 3.2 MiB/s or at about half of that; ≈ 1 s at the start goes into hashing the local files. Times are counted from
  the choice, seen once a client frame.
- 179.7 MiB came from disk. What travels (raw): `Kunio.Game.Server.exe` 45.6 MiB, `Kunio.Updater.exe` 10.2 MiB, four dlls 1.6 MiB, the
  .pck 0.04 MiB. So most of a player's download is the dedicated server, ticked by default.

## Screenshots (looked at all seven; in `-Work\run\shots`, not committed: they show pack graphics)
- `e30p-offer`: «Сервер: 0.1.2, у вас: 0.1.1», three ticked components with sizes, Скачать выбранное, Играть без обновления.
- `e30p-download`: the ball and «Загрузка N / 57.4 МБ» progress. `e30p-staged`: «Версия 0.1.2 скачана и проверена»,
  Перезапустить в версии 0.1.2, Продолжить.
- `e30p-join-0.1.2`: address, port, empty key, «Версия 0.1.2. Комната 127.0.0.1:7791: введите ключ и нажмите ENTER».
- `e30p-room-0.1.2`: the draft with the player in it. `e30p-declined`: the draft with «Вы зритель», «Зрители 1/16».

## Bugs
- No bug found in the product's update path. Fixed in the new script: a `Git` function that called itself, git's stderr under `Stop`,
  a log pattern (the server names peers by number).
- `Build-Release.ps1` can sit up to 15 minutes after a finished Godot export: the console wrapper seems to wait for the MSBuild nodes and
  compiler server the export started (seen: log `DONE`, the editor gone, only the wrapper left). With `MSBUILDDISABLENODEREUSE=1` and
  `UseSharedCompilation=false` (set in this script only) a build takes ≈ 110 s.

## Hypotheses / not verified
- What limits the rate: the client's window (64 requests of 4 KiB) over a round trip stretched by client frames and timer steps of
  both ends would fit (256 KiB / 80 ms = 3.2 MiB/s); not measured. Over the internet it should then be slower still.
- `Kunio.Updater.exe`, `Kunio.Game.Core.dll` and `Kunio.Game.Content.dll` differ although only the version string in Game.Net changed:
  probably the build path (B is built in another folder). Not checked.
- The smoke calls the dialog's actions and types the key through the menu: real keys, pads and mouse were not used. The old client ran
  headless; the two that the updater and the redirect start ran in normal windows, only their rendered UI images were saved.
- Not run: another protocol or simulation (floor-only) on real builds, a download during a match or interrupted on real UDP, a real
  network, a listen server's offer, Linux.

## Tests
- `scripts/Test-UpdateRelease.ps1`: `UPDATE RELEASE ok: 0.1.1 -> 0.1.2 …`, exit 0. No unit tests added.
- `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors (before the last merge; the release exports built after it).

## Handoff
- Download speed: measure window against frame and tick time; a larger window is the first thing to try (docs/UPDATES.md §4 says ≈ 5 MB/s
  at 50 ms RTT).
- Offer dialog: for the developer to decide whether `server-*` should be ticked by default for a player. The sizes shown are whole
  packages (152.7 MB here), not what will travel (46.4 MB).
- `Build-Release.ps1` / `Export-Client.ps1`: set the two variables above there too.
- `JoinScreen.OfferPaste` logs an engine error when headless (no clipboard); harmless.
