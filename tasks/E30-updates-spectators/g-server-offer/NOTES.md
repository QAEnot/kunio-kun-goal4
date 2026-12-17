# E30.g NOTES

## Files
- New `src/Game.Net/Update/UpdateStore.cs` (`UpdateSource`, `UpdateSourceFile`, `UpdatePackage`, `UpdateStore`): packages from
  manifest data, each file checked (size, SHA-256) and deflated once, equal files stored once, in memory or a cache folder.
- New `src/Game.Net/Update/UpdateTransfer.cs`: per-peer request queues, one token bucket, round robin, end chunk past the end.
- `src/Game.Net/Auth/ServerHandshake.cs`: `FloorOnlyRoom` (another protocol ≥ 8 or simulation → authenticated, welcomed
  floor-only, else Reject(Full)); `AuthenticatedPeer.FloorOnly/Platform/Protocol/SimulationVersion`. `ClientHandshake`: optional
  `platform` and `protocol` (E30.h sends the platform).
- `src/Game.Net/Server/ServerCore.cs`: floor-only peers apart from the lobby (`_floor`), UpdateOffer after Welcome, UpdateChoice,
  PackageRequest, transfer pumped each Tick (quarter rate while `Match != null`), Notice/Close reach floor peers, floor peers
  count as spectators. `ServerOptions.Updates`, `UpdateRate`, `DefaultUpdateRate` 4 MB/s, `ListenUpdateRate` 1 MB/s.
- Transport: `Channels.Bulk` = 2 (LiteNetLib ReliableUnordered), `Message.Channel` 2 for PackageRequest/PackageChunk.
- `src/Game.Server`: `UpdateRelease` (reads `game/manifest.json`, `game/manifest.editor.json`, `server/manifest.server-*.json` with
  `PackageManifest`), `--update <dir>`, `--update-rate <MB/s>` (HostOptions, usage text), HostCommand loads once per run;
  csproj references Game.Update (no cycle: Game.Net does not reference it, it is net8.0 and Game.Net netstandard2.1).
- Tests: `tests/Game.Net.Tests/Update/UpdateTransferTests.cs` (12), `tests/Game.Server.Tests/UpdateReleaseTests.cs` (2);
  MessageCodecTests channel expectation; ServerCoreTests constants internal.
- Docs: NETPLAY.md §2 (channel 2), §4 step 2, §11 options; UPDATES.md §4 "Server side as built"; deploy/README.md, server.conf.

## Confirmed (tests)
- simulation 2 or protocol 9 → Welcome, floor-only, not in the lobby; UpdateOffer: client, editor, the server for the Hello's
  platform; size = sum of deflated lengths (manifest included); SHA = manifest bytes' SHA-256; can watch 0. Protocol 7 → Reject.
- A floor-only peer receives only floor types during lobby traffic, a notice, a download and shutdown (Leave).
- Downloads of file 0 and every file inflate to the manifest's / files' SHA-256; the editor's exe served from the client's blob;
  chunks come on channel 2.
- Rate 100 KB/s: 90-108 KB in the first second; 128 queued requests all answered; the 129th refused. Match: 400 KB/s → ≈ 100 KB/s,
  two peers equal shares within a chunk.
- UpdateChoice 0: floor-only stays connected (3 s); same-protocol other game version stays a player and may still download.
- Floor-only peers fill the spectator slots (MaxSpectators 1 → the second gets Reject(Full)).
- `--update` folder: bad manifest skipped and logged, changed file → package left out, cache folder deleted on dispose.

## Decisions taken here (documented in UPDATES.md §4)
- File 0 travels deflated like the others; a request at/past the end gets the end chunk (clients pipeline without per-file lengths).
- A floor-only client always gets an UpdateOffer, empty without packages (tells it the server's version).
- Decline changes nothing for a same-protocol client (it keeps its role: play is allowed across game versions, 2026-12-17).
- UpdateChoice is logged, not required before PackageRequest.

## Hypotheses / open
- Channel 2 = ReliableUnordered was not measured on real UDP (LiteNetTransportTests not extended); LiteNetLib keeps a separate
  window per delivery method, so no head-of-line blocking with channel 0 is expected.
- Startup cost of deflating a full release (≈ 135 MB deflated, CompressionLevel.Optimal) not measured on a real release; done
  synchronously before the room opens.
- LobbyAction 11 (to spectators) does not count floor-only peers against MaxSpectators (only the handshake does).
- The offer goes to another game version whatever the packages' version is (also when the client is newer than the release).

## Tests
- `python scripts/task.py test Game.Net.Tests "UpdateTransfer"`: 12/12.
- `Game.Net.Tests "UpdateTransfer|SpectatorTests|HandshakeTests|ServerCoreTests|MessageCodec|FrozenFloor|Transport|Mod"`: 135/135.
- `Game.Server.Tests "UpdateRelease|Options|Host"`: 9/9.

## Handoff
- E30.h (client): send `platform` in `ClientHandshake`; on UpdateOffer show the components; PackageRequest (channel 2) from offset
  0, next offset after each chunk, up to 64 in flight; length 0 = end; inflate (DeflateStream), check file 0 against the offer's
  SHA-256 and files against the manifest. Listen server: build an `UpdateStore` from the install's `manifest.json` /
  `manifest.editor.json` (copy `UpdateRelease.Sources` logic; add Game.Update to the Godot csproj) and set
  `ServerOptions.Updates`, `UpdateRate = ServerOptions.ListenUpdateRate` in `NetSession`.
- E30.j (info spectator): floor-only peers are `ServerCore._floor` (peer → AuthenticatedPeer); send RoomInfo to them on change
  (≤ 1/s), from Tick; everything else must stay off them.
