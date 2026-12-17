# E30.k NOTES: the closing smoke of E30 (updates and spectators)

## Files
- New `tests/Game.Net.Tests/Update/UpdateSmokeTests.cs` (2 facts, filter `UpdateSmoke`).
- `tests/Game.Net.Tests/Game.Net.Tests.csproj`: references Game.Update and Game.Server (+ the `Microsoft.AspNetCore.App` framework
  reference Game.Server needs), so the smoke runs the dedicated server's real update-folder path and the client's downloader.
- No production code changed: no bug found.

## What the smoke runs
Server of version B = `ServerCoreTests.Version` (0.9.0) over the in-memory network, its packages loaded exactly as `Game.Server`
does: `HostOptions.TryParse(["--update", <release>])` → `UpdateRelease.Load` (manifests read, files checked and deflated into a cache
folder) → `ServerOptions.Updates` / `UpdateRate`. The release is an unpacked Build-Release layout in a temp folder: `game/` with
`manifest.json` (client: exe, pck, updater, a dll in `data_…/`) and `manifest.editor.json` (the editor's exe = the client's bytes),
`server/manifest.server-windows-x64.json`. Bots of version A = 0.8.0 (a test-only game version passed to `ClientHandshake`), one
kind also with `SimulationVersion.Current + 1` (test-only), all on `windows-x64`.

1. `UpdateSmoke_OldBotsDeclineAndWatchWhileAnotherStagesAndInstallsTheServersVersionDuringAMatch` (a match running, FakeMatch):
   - "watcher" (0.8.0, same protocol/simulation/content, wish Watch) joins mid-match → spectator; UpdateOffer `CanWatchFully`,
     server's version 0.9.0; UpdateChoice 0 → "keeps its role"; gets Start, one State, Confirmed; Players flags it a spectator.
   - "info" (0.8.0, other simulation) → floor-only; offer client, editor, server-windows-x64 (all 0.9.0), `CanWatchFully` false;
     UpdateChoice 0 → "stays floor-only"; RoomInfo: room "test", phase Match, game version 0.9.0, teams 3/5, spectators 3, a/b on
     sides 0/1, the watcher at 254; it hears only frozen-floor messages and stays connected.
   - "taker" (0.8.0, other simulation) → floor-only; ticks client + editor (not the server package) as `UpdateFlow.Accept` does
     (UpdateChoice mask, `PackageDownloader` over PackageRequest/PackageChunk); staged into `<temp>/versions/0.9.0/.staging/game/`:
     every file's size and SHA-256 equal the release manifest's, the staged manifests byte-identical, `.complete-client` /
     `.complete-editor` hold the manifests' SHA-256, no `server/`, no `.parts/` left, the editor's exe never travelled, no chunk of
     the server package. Then `UpdateInstaller.Install` (Kunio.Updater's step) moves both into `versions/0.9.0/game/`, which verifies
     and `InstallLayout.Find` finds by the offer's manifest SHA-256 (not staged).
   - During the match the transfer keeps to a quarter of the default 4 MB/s: 517 667 deflated bytes took 500 ms of virtual time
     (at the full rate it would be ≈ 130 ms; the assertion would fail).
   - The watcher then moves to the list during the match (LobbyRequest 12): no longer a spectator, at the end of the draft list,
     Players flag cleared (the game version differs, which is allowed, 2026-12-17).
2. `UpdateSmoke_ASpectatorMovesToTheListOnlyWhenItCouldPlay` (the Room phase, same `--update` server):
   - "same" (0.8.0, the room's pack hash): declines, ToList accepted (last in the list, Players flag cleared).
   - "other" (0.8.0, another pack hash): declines, ToList refused "different game data", stays a spectator.
   - "floor" (0.8.0, other simulation): its LobbyRequest is not a floor message and is ignored: still floor-only, never listed,
     only floor messages; a RoomInfo a second later shows phase Room and spectators 2.

## Confirmed (tests)
- The whole E30 path holds end to end in process: `--update` folder → offer by platform → decline (full or info spectator) / accept →
  download, verification, staging, markers → side-by-side install; spectator ↔ list rules by content and simulation.
- No bug found; nothing in `src/` changed.

## Not verified (hypotheses / not done here)
- Real UDP (LiteNetLib channel 2) and real builds of two game versions: all our builds are 0.1.1 / protocol 8 / simulation 1, so the
  Godot dialog, the Watch overlay, «Перезапустить в версии X» and the `--join` restart are still not run against a real server of
  another version (E30.h, E30.i, E30.j hypotheses stand). E30.i's manual release smoke (copy `game/` as `versions/<newer>/game/`,
  boot redirect log `KUNIO VERSIONS start`) not done: it needs an exported release.
- E30.l's extra smoke items are Godot netplay smoke changes (`godot/Scripts/Net/NetSmoke.cs`, outside this card's scope): a held
  break with a dropped human (`BreakScreen.Wait` / `Vote`), a room with a mod the client lacks (`net.mods.downloading` with
  progress), screenshots of the Watch overlay and the update dialog. Not done.
- A peer with another protocol (9) was not part of this smoke (UpdateTransferTests covers its floor-only welcome); the path after
  Welcome is the same as another simulation.

## Tests
- `python scripts/task.py test Game.Net.Tests "UpdateSmoke"`: 2/2 (≈ 1.3 s).
- `Game.Net.Tests "UpdateSmoke|UpdateTransfer|SpectatorTests|RoomInfo|HandshakeTests"`: 44/44.

## Handoff
- E30 is complete with this leaf (all leaves a-l done). `GROUP.md` has no completion marker convention; the coordinator may note E30
  as closed in `tasks/NOW.md`'s focus line (it still says "E30 starts with the design E30.a").
- Proposed follow-up card (godot scope): extend `--smoke-netplay` with a held break with a dropped human and a room mod the client
  lacks; screenshot the Watch overlay with a floor-only client (a test-only `--smoke-simulation <n>` or protocol override).
