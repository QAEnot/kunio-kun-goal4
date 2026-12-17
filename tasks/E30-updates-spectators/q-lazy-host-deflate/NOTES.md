# E30.q NOTES: the listen server deflates its install only when hosting, a late store is offered

## Files
- `src/Game.Net/Server/ServerCore.cs`: `_updates` (the options' store or a late one) replaces the reads of `_options.Updates`;
  `_transfer` no longer readonly; `SetUpdates(UpdateStore)` (server thread, once; an empty store is logged and ignored, a real one
  may follow): offers every floor-only peer that sent no UpdateChoice and every player of another game version (kept in
  `_notOffered` at its handshake when there was no store), logs «update: N packages ready: offered to M waiting peers»; `_chose`
  (peers that answered an offer); both cleaned on disconnect.
- `src/Game.Net/Server/ServerThread.cs`: `SetUpdates(store, lines)` (any thread: lines to the log queue, the store to a queue drained
  on the server thread before each tick of the main loop; never applied after Dispose), `Note(line)`.
- `src/Game.Net/Server/ServerOptions.cs`: `Updates` doc (dedicated before the room opens; listen server through `SetUpdates`).
- `godot/Scripts/Net/NetSession.cs`: `StartHost` no longer sets `Updates`; after the host starts, `PrepareOwnUpdates(host)` runs
  `OwnInstall.Store` on a pool task (release installs only) into `%TEMP%/kunio-update-<pid>-<n>`; its continuation calls
  `host.SetUpdates(store, lines)` (or `host.Note` for a failure / no manifests). `StopHost` → `DisposeOwnUpdates` after the host's
  thread stopped (a running deflate is disposed when it ends). ProcessExit disposes the current store (hooked once). The public
  `PrepareOwnUpdates()` JoinScreen calls is a no-op now (see Handoff). `OwnUpdates()` removed.
- `godot/Scripts/Net/OwnInstall.cs`: the static `Lines` replaced by a caller's `List<string>` (two hosted rooms in a row may
  deflate at once); the ready line adds the MB listed in the manifests.
- `docs/UPDATES.md` §4: the listen-server bullet of "Server side as built" and the last bullet of "Client side as built".
- New `tests/Game.Net.Tests/Server/LateUpdateStoreTests.cs` (4 tests).

## Confirmed (tests)
- Without a store: a floor-only peer gets the empty offer, a same-protocol player of another version none, a PackageRequest is not
  answered. After `SetUpdates`: the floor peer gets a second offer (client, editor; CanWatchFully false; the store's manifest
  SHA-256), the other-version player its first (CanWatchFully true), a same-version player nothing; chunks are served from the late
  store on both; a later peer is offered once at its handshake; a second `SetUpdates` throws.
- A floor peer that sent UpdateChoice(0) to the empty offer is not offered again; one that did not is; a player that left before the
  store came is not offered (log «offered to 1 waiting peers»).
- An empty late store changes nothing and a real one may still follow.
- Over loopback UDP with a real `ServerThread`: `SetUpdates` from another thread reaches a floor-only client as the second offer; the
  given lines come before the core's «offered to 1 waiting peers» in `TryTakeLog`.
- Deflate cost (scratch tool: `UpdateStore` over the 2026-12-16 release `game/` with the client/editor split of Build-Release.ps1,
  SHA-256 computed outside the timer as a manifest gives it): 197 files, 300.7 MB listed (the editor's 109 MB exe = the client's,
  stored once), 111.9 MB deflated as offered (sum of both packages), **8.2 s and 9.3 s** on a Xeon E5-2660 v3 (one core). The host
  logs its own time once per hosted room.

## Hypotheses / not verified
- Not run in a real release with manifests (the local releases predate E30.f's manifests): the Godot path (task continuation →
  `ServerThread.SetUpdates`) is covered only by the UDP test of `ServerThread`, not by a hosted room in the client.
- The client replaces its UpdateFlow on the second offer (`NetSession`, E30.h): a player who had the empty offer's dialog open or
  hidden now sees the package dialog; not screenshotted.
- A room hosted and stopped many times deflates each time (≈ 9 s of one core each); a deflate cut by StopHost is not cancelled
  (UpdateStore has no token) and finishes before it is disposed. A process killed mid-deflate leaves its `%TEMP%` folder.
- Players of another game version who joined before the store are kept by peer; one who reconnects gets a new handshake (offered
  then if the store is there).

## Tests
- `python scripts/task.py test Game.Net.Tests "LateUpdateStore"`: 4/4.
- `python scripts/task.py test Game.Net.Tests "LateUpdateStore|UpdateTransfer|UpdateSmoke|SpectatorTests"`: 29/29 (25 of them
  E30.g/h/k's, unchanged).
- `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors.

## Done when
- [x] Joining players do not deflate; a late store is offered.
- [x] `NOTES.md` written.
- [x] `status: done`, owner cleared, committed with `E30.q: …`.

## Handoff
- E31.a / E31.b (they own `godot/Scripts/Net/JoinScreen.cs`): drop the line `NetSession.PrepareOwnUpdates();` in `CreateScreen`
  (a no-op since E30.q), then delete the public no-op `NetSession.PrepareOwnUpdates()`.
