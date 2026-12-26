# Versions, updates through the server, spectators (E30)

Design: E30.a (2026-12-17), from the developer's answers of 2026-12-16 (`tasks/E30-updates-spectators/GROUP.md`, full text in
`tasks/E30-updates-spectators/a-design/NOTES.md`). The wire details are written into `docs/NETPLAY.md` by E30.b; this document is
the reason and the whole path.

## 1. Three layers of "version"

| Layer | What | Where | Must match to |
|---|---|---|---|
| Game version | the build (`Hello.CurrentGameVersion`, `0.7.1` now) | Hello | optional for direct play after a successful DTLS connection |
| Protocol | message layouts (`Hello.CurrentProtocol`: **16** from E44.a; the floor is 8, E30.b) | Hello | play or watch fully (anything above the floor, §2) |
| Simulation version | deterministic results of Game.Core (`Kunio.Game.Core.SimulationVersion`, 18) | Hello tail (§2) | play or watch fully |
| Content | the gameplay hash (pack + mods, E7.w) | PeerInfo | play; already handled (mods come from the server, the base pack never) |

The simulation version is bumped whenever a gameplay change alters a result. A golden test fixes the hash of a reference match
(a recorded input stream through `ClassicMatch`) together with `SimulationVersion`: a core change that moves the hash fails the
test until the constant is bumped and the golden hash renewed (E30.b).

Direct connections require DTLS starting in v0.6.0. Install the first DTLS build manually on both ends.
Older clients cannot reach the update offer through this transport even with protocol 9 and simulation 9.
Executable updates require a trusted publisher signature (§8). [Mednafen rooms](MEDNAFEN.ru.md) require a matching build and mods installed in advance.

Who can do what in a room (the server decides after Auth):

| Client vs room | Role |
|---|---|
| same protocol, simulation and content (developer 2026-12-17: the game version may differ) | player (list, draft) or spectator, by choice; another game version is offered the update |
| same protocol and simulation, other content | **full spectator** (Confirmed, renders the match); offered the mods (E7.w) |
| other protocol or simulation, both ≥ 8 | **info spectator** (RoomInfo only, §5); offered the update |
| either side < 8 | Reject(VersionMismatch) with the server's version in the text, as today |

## 2. Frozen handshake floor (protocol 8 and later)

From protocol 8 on these messages keep their layout forever, so any client ≥ 8 can always authenticate, be told the server's
version, download it and watch the room's info: **Hello, Challenge, Auth, Welcome, Reject, Leave, ServerNotice, UpdateOffer,
UpdateChoice, PackageRequest, PackageChunk, RoomInfo**. Their type bytes never change and never get reused.

Each frozen message is a fixed prefix (decoded strictly, as today) followed by an **extension tail**: `(B field id, U16 length,
bytes)*` up to the end of the message, ids ascending and unique. Unknown ids are skipped; a known id with a wrong length is
malformed. New information is added as new ids, never by changing the prefix. RoomInfo is only a tail (§5).

Hello in protocol 8: U16 protocol, S game version, S player name, tail { 1: U16 simulation version, 2: B role wish (0 play,
1 watch), 3: S platform (`windows-x64`, `linux-x64`) }. A protocol-7 server drops it as malformed (trailing bytes): the client
reports "сервер не ответил или старее 0.2" after its 5 s timeout.

Order: Hello → Challenge → Auth → Welcome, then, if the client cannot play, **UpdateOffer** (S→C). The offer comes after the room
key is proven, so a private room gives neither its packages nor its info to strangers.

## 3. Packages

Components are separate packages (developer: «предлагать обновить всё, но игрок должен иметь возможность обновить то что
посчитает нужным»): `client` (the game), `editor` (the team editor), `server-windows-x64`, `server-linux-x64`. The offer lists the
ones the server holds; the player ticks what to take. Playing needs a client of the room's protocol and simulation version
(§1; another game version is fine); without one the player watches.

**Manifest** (written by `scripts/Build-Release.ps1` into every component's folder, E30.f): `manifest.json` for the client, and
`manifest.<component>.json` for the others, since two components share a folder (`game/manifest.editor.json`,
`server/manifest.server-windows-x64.json`, `server/manifest.server-linux-x64.json`; `PackageManifest.FileName`). Paths are relative
to that folder; `packs/`, `mods/` and `key.txt` are never in a package. Reader/writer: `Kunio.Game.Update.PackageManifest`
(strict: no unknown, missing or duplicate properties, integers only, lower-case hex, UTF-8 without a BOM).

```json
{
  "format": 1,
  "component": "client",
  "version": "0.2.0",
  "protocol": 8,
  "simulation": 1,
  "platform": "windows-x64",
  "entry": "Kunio.exe",
  "files": [ { "path": "Kunio.exe", "size": 109510656, "sha256": "…" } ],
  "signatures": []
}
```

Paths: relative, `/`-separated, no `.`/`..`, every resolved path inside the target folder (as net-mods, E25.w; release files keep
their case: segments of ASCII letters, digits, `.`, `_`, `-`, `+`, none ending in `.`, no Windows device names, at most 240
characters, no two paths equal ignoring case, no path another's folder). The manifest's
identity is the SHA-256 of its bytes (sent in UpdateOffer). Every file is checked against its SHA-256 on arrival; a package is
complete only when every file matches. `signatures` is checked by the client for executable updates (§8).

**Files by hash.** Files are addressed by SHA-256: the client takes every file it already has (its own install, any
`versions/*/`, matched by size and SHA-256) from disk and downloads only the rest. The editor's exe is the client's exe (same
bytes): it is not sent twice.

**Measured (2026-12-17, release zips 20261215-a127777 → 20261216-47bddd0):**

| Package | Raw | Deflated |
|---|---|---|
| client (game/ without the editor) | ≈ 192 MB, 212 files | ≈ 74 MB |
| editor beyond the client | 0.04 MB (its .pck; the exe is the client's) | 0.04 MB |
| server-windows-x64 (single file) | 35.6 MB | 30.2 MB |
| a day's change of the client | 8 files, 1.6 MB (`Kunio.Client.dll`, `Kunio.Game.*.dll`, the .pck) | 0.6 MB |

Files travel deflated (RFC 1951, as State); the server compresses each file once at start. At 1-5 MB/s: a usual update
(≈ 0.6 MB) < 1 s; a full client 15-74 s; a server 6-30 s.

## 4. Transfer

The server's packages: `--update <dir>` on the dedicated server (an unpacked release: `game/`, `server/`, their manifests); a
listen server offers the client and the editor it runs from (its own install, nothing to set up). No `--update`: no offer, the
Reject / info text names the server's version.

- **UpdateOffer** (S→C): S game version, U16 protocol, U16 simulation version, B component count (0..8), components × (S name,
  S version, S platform, U64 deflated size, H32 manifest SHA-256), B can watch (0 info only, 1 full), tail.
- **UpdateChoice** (C→S): B component mask (0 = decline: watch), tail. The client may also leave (Leave 0).
- **PackageRequest** (C→S): B component (index in the offer), U16 file (0 = the manifest, 1..n its files), U32 offset (into the
  deflated stream).
- **PackageChunk** (S→C): B component, U16 file, U32 offset, U16 length (0..4096, as ModChunk, inside the codec's 8 KiB), bytes.
  Length 0 at an offset = end of file.

The client keeps up to 128 requests in flight (512 KiB; how many follows the link, E30.s below) on its own channel (not the match's:
channel 2, LiteNetLib's ReliableUnordered, NETPLAY.md §2). The server limits the sum of all transfers: `--update-rate` (default 4 MB/s;
1 MB/s in a listen server) and a quarter of it while a match is played, so a host's upload never starves the match (≈ 30 KB/s
at 12 players).

Server side as built (E30.g, `Kunio.Game.Net.Update`):
- `UpdateStore`: each listed file is read once at start, checked against the manifest's size and SHA-256 and deflated once
  (RFC 1951, `CompressionLevel.Optimal`); equal files (SHA-256 and size) are stored once (the editor's exe is the client's). A
  package with a missing or different file is left out and logged. The dedicated server keeps the deflated files in a cache
  folder under the temp folder (`kunio-update-<pid>`, deleted on stop); tests keep them in memory.
- **Every file travels deflated, file 0 (the manifest's bytes as on disk) too**; the offer's size is the sum of the deflated
  lengths, the manifest's included. The client inflates and checks file 0 against the offer's SHA-256, then each file against its
  manifest entry.
- A request at or past the end of a file's deflated stream is answered with the end chunk (length 0) at that offset, so a client
  may pipeline requests without knowing each file's deflated length.
- `UpdateTransfer`: one token bucket for all peers (the rate, bursts up to 50 ms of it, at least one chunk; a chunk costs its data
  + 10 bytes), peers served in turn a chunk each; a request over the budget waits in its peer's queue (at most 256 waiting a peer,
  more are refused and logged once), nothing is dropped. A peer that leaves loses its queue.
- The offer per client: `client` and `editor` always (windows-x64 today), a `server-*` package only for the Hello's platform.
  Offered: every floor-only client (empty without packages: it still names the server's version); a client of the same protocol
  and simulation with another game version, when the server holds packages. PackageRequest may ask for any package of the offer
  (UpdateChoice is logged, not required).
- Listen server: `UpdateRate = ServerOptions.ListenUpdateRate` (1 MB/s); `ServerOptions.Updates` stays null and the store, built
  by the client after the room opened (E30.h, E30.q, below), comes through `ServerCore.SetUpdates(store)` on the server thread
  (`ServerThread.SetUpdates` queues it from any thread, applied before the next tick). Once per core. Then every connected peer
  that would have been offered at its handshake and has not answered an offer (no UpdateChoice) gets the UpdateOffer: floor-only
  peers (their handshake's offer was empty) and players of another game version; peers that chose (also UpdateChoice 0 to the
  empty offer) are left alone; new peers are offered at the handshake as with `--update`. The dedicated server is unchanged
  (`--update` is read before the room opens).

Client side as built (E30.h, `Kunio.Game.Update.PackageDownloader`, `InstallLayout`; Godot `UpdateFlow`):
- Hello carries the platform (`windows-x64`, `linux-x64` on x64). The offer opens a dialog over the room (each component with its
  share of what will travel, all ticked but what is already on disk, the server too: developer, 2026-12-17; Скачать выбранное;
  Играть / Смотреть без обновления = UpdateChoice 0). A
  version already installed (`<root>/game/`, `versions/*/game/`, by manifest SHA-256, else version + protocol + simulation) or staged
  is shown as «Запустить версию X» / «Перезапустить в версии X», disabled until the updater (E30.i).
- File 0 first (inflated, checked against the offer's SHA-256, component and version), then every file from the staging folder, a
  local install (by size + SHA-256, copied and checked again), another file of the same download (the editor's exe), else the server.
- Speed (E30.s). LiteNetLib keeps at most 64 packets of about 1 KB unacknowledged per channel and sends on a 15 ms tick: one channel
  carried 2.7 MiB/s on localhost and 0.8 MiB/s at a 50 ms round trip, whatever the client's window. Bulk messages go in turn over 8
  LiteNetLib channels (`LiteNetTransport.BulkChannels`), each with its own window. The client names its count in the connection
  request, after the empty key (an older server does not read it); the client learns the server's from the channels it receives on;
  with an older peer all stays on channel 0. No message changed. `DownloadWindow`: 16 requests at first; once per round (a whole
  window answered) it doubles, after the first shrink it grows by 8, and it shrinks by a quarter when more than a quarter of the
  round's answers waited over 75 ms longer than the fastest answer so far (8 at least, 128 at most): on a narrow link more requests
  bring no speed, only lost packets. A slow frame of the client does not count as waiting.
- Once a manifest is here, the files no disk has (by the installed manifests and file lengths) are asked for at once; the copies
  of the others, with their SHA-256, run meanwhile, and a local file that turns out wrong is downloaded after all (E30.s).
- Requests in flight are 4096 bytes apart along each file's deflated stream; without per-file deflated lengths a file is
  requested ahead up to its raw size × the offer's overall ratio (+5 %, + a chunk), then 8 chunks (or a sixteenth of what came)
  past the last full one; a short or empty answer ends it. Deflated bytes are appended in order to `versions/<v>/.staging/.parts/<sha256>-<size>` (out-of-order chunks
  wait in memory): an interrupted download resumes from each part's length.
- A finished file is inflated (never past its size), checked (size, SHA-256) and moved to `.staging/game/` (or `server/`); a mismatch
  fails the download and drops the part. At the end each package is verified again and marked `.staging/.complete-<component>`
  (its manifest SHA-256): the updater (E30.i) moves only marked packages.
- Size before the choice (E30.r, `DownloadEstimate`): when the offer arrives the client fetches only the manifests (file 0; nothing is
  written to disk) and leaves out every file an install, another version or the staging folder has (by the manifests there and the
  length; the download itself checks the hash). A missing file counts as its raw size × its package's deflate ratio, less its part
  from an interrupted download; a file two ticked packages share counts once. The offer carries no deflated size per file, so the
  dialog says «около». The total follows the ticks; until the manifests are here the dialog shows no sizes.
- Progress (the waiting screen's ball loader): deflated bytes as they travel, the dialog's measure (a file's real length replaces the
  expected one when its end is known); files taken from disk are not counted.
- Timeout (E30.m): `Tick()` with an injectable clock. A request unanswered for 5 s is re-sent only when the server has already
  answered a later one (a slow but live server, such as a listen host's quarter rate shared by 11 clients, would otherwise get the
  whole window twice and fill its request queue, 256 since E30.s, 128 before); while the server answers nothing, the oldest request is re-sent once every
  5 s as a probe. 30 s without any chunk: the download fails with "the server stopped answering" (`Stalled`), the parts are kept,
  the dialog shows `net.update.stalled` and the action reads «Продолжить загрузку» (`net.update.retry`): a new download resumes
  from the parts. A late duplicate chunk is ignored (`Duplicates`).
- Background finish (E30.m): manifest planning (hashing and copying local files), inflate, SHA-256, placing and the final check run
  on one worker chain; `Tick()` applies the results on the caller's thread, and the package is staged only after the final check.
  `Dispose` cancels and waits for the worker; half-written `.raw` / `.copy` files are deleted. The Godot client turns this mode on
  (`UpdateFlow` ticks on `process_frame`); the default is inline (tests and E30.k's smoke drive it without `Tick`).
- The listen server offers the client and the editor it runs from (`manifest.json`, `manifest.editor.json` next to the exe), E30.q:
  checked and deflated on a background thread only when this client hosts (`NetSession.StartHost`; a player who only joins never
  deflates), into `%TEMP%/kunio-update-<pid>-<n>` (one folder per hosted room); the host offers it when ready, also to the clients
  already waiting (above). The store goes with the host (`StopHost`, after its thread stopped; a deflate still running is disposed
  when it ends) or with the process. The time is logged once per hosted room («N packages ready in X s (M MB in the manifests,
  checked and deflated)»). Measured on the 2026-12-16 release (197 files, 300.7 MB listed of which ≈ 109 MB is the editor's exe =
  the client's, stored once; 111.9 MB deflated as offered) on a Xeon E5-2660 v3: 8.2 s and 9.3 s, one core.

## 5. Spectators

**Role** (developer: 16 spectators by default; a spectator may move into the draft list when versions and gameplay hash match):

- Join screen: «Играть» / «Смотреть» (Hello role wish). In the lobby: «В зрители» / «В список» (LobbyRequest actions 11 and 12).
  «В список» is refused unless the client could play (§1). A player on a position cannot become a spectator during a match
  (Leave does it).
- Spectators are not in the draft list and cannot be drafted; Players lists them with flag bit 4; ids 1..64 (Players count up to
  64), `--max-players` (list and positions, default 32) and `--max-spectators` (default 16) are separate; Reject(Full) when
  the wished role is full and the other is too.
- Joining during a match: Start (the match's) and State, then Confirmed (as a reconnect, E5.k). A spectator sends no Input and no
  commands, cannot pause, does not vote in breaks and is not counted as "present".
- The client shows a «Зритель» badge and the spectator count in the lobby.

**Info spectator** (developer: «достаточно, но заложиться под возможные изменения»): the server sends **RoomInfo** on change,
at most once a second. RoomInfo is only an extension tail (`U16 record version` first, then fields), so later builds add fields:
1 S room name, 2 B phase, 3 S server game version, 4 2 × S team names, 5 2 × B score, 6 U16 match clock (s), 7 B half, 8 B count ×
(B side 0/1, 255 list, 254 spectator; B flags; S name), 9 B spectator count, 10 B waiting reason (0 none, 1 team select, 2 locker
room, 3 break, 4 start). The client draws it on the waiting screen (§6) with the score and the names.

As built (E30.j): `RoomInfoRecord` (Game.Net, Messages) types the fields; ids it does not know stay in `Unknown` and are ignored
(the record round-trips), a known id with a wrong length or a body that does not parse exactly is malformed (the RoomInfo message
itself stays valid: a client logs it and keeps the last record). Values: 2 phase = `LobbyPhase` (0 room/draft, 1 team select,
2 tactics, 3 match, 4 result); 4, 5, 8 by config team (0, 1); 6 the half's time left; 7 the half 1-4 (3, 4 overtime); 8 flags bit 0
captain, 1 host, 2 dropped (slot kept), 3 holds a human number; 9 the lobby's spectators plus the floor-only peers. **11 (new):
2 × B team registry number (255 none)**, so a client names a classic team (0-13) in its own language; 4 carries the host's name
(`ServerOptions.TeamName`, a mod team's) or the classic English name of the team's look. Teams (4, 11) are sent from the locker
room on; 5, 6, 7 while a match runs and reports `INetMatch.Clock` (a match without it leaves them out), 5 alone in the result.
The server (`RoomInfoFeed`) sends a newcomer the record at once, then checks each peer at most once a second and sends only a
changed record. LobbyRequest 11 counts the floor-only peers against `--max-spectators` too.

## 6. Waiting screen

Developer 2026-12-16: the locker room's figures (`LockerRoomScreen.Figures`: coach D0/D1, captain D2/D3, E18.j) on the left and
mirrored on the right; in the middle a ball spinning in place (`BallSprite` frames: the loader); above the ball, centred, the text
«Команды в раздевалках делают что то важное» (EN: "The teams are doing something important in the locker rooms"), laid out so it
overlaps no sprite. The same ball is the loader of downloads (mods, updates) with a progress line under it («Загрузка 12.4 / 74.0
МБ»). Spectators and unassigned clients wait here during team selection, the locker and breaks. Seated players
follow their captain (E42.ae, NETPLAY.md §5). Downloads and info spectators (with RoomInfo) retain the waiting screen.

## 7. Installing side by side

Layout of an install (the release zip unpacked): `<root>/game/` (the first version), `<root>/versions/<v>/game/` (the others).
Each has its `manifest.json`, so a client knows its version and finds the others. User data (`user://`: settings, replays, teams)
is shared by all versions. `packs/` and `mods/` next to the exe are copied from the running version; if the new version cannot
load the pack, it rebuilds it from the ROM path in the settings (E8).

- Older versions too (developer): a newer client in an older room is offered the server's (older) version. A version already in
  `versions/` is started without a download.
- A running game cannot replace itself: **`Kunio.Updater`** (part of the release, E30.i) waits for the game's process to exit,
  moves `.staging` to `versions/<v>/`, copies `packs/` and `mods/`, starts the new exe with `--join <address>` (the key is asked
  again, never stored). Nothing is deleted: the old version stays (rollback = start it). Settings → «Версии» lists the installed
  ones; the game started from `<root>/game/` starts the newest installed one unless the player chose another there.
- The server components are only downloaded (into `versions/<v>/server/`); a server operator starts them by hand.
  Their manifests list `server.default.conf`, never `server.conf` (E30.v): the operator edits `server.conf` (also to switch
  `update ..` on), which would leave the package out, and it is theirs, never sent. `run-server.cmd/.sh` create `server.conf`
  from `server.default.conf` when there is none.

As built (E30.i, `src/Kunio.Updater`, `Kunio.Game.Update.UpdateInstaller`, `VersionStart`, `UpdaterCommand`; Godot
`Boot/VersionLauncher`):
- `Kunio.Updater --pid <n> --staging <versions/v/.staging> --target <versions/v> --exe game/Kunio.exe [--from <running game/>]
  [--join <host:port>]`: waits up to 60 s for the pid, then every staged package whose `.complete-<component>` holds its manifest's
  SHA-256 and whose files still verify is moved file by file into `versions/<v>/<folder>/`, verified there, its marker removed; an
  unmarked or changed package stays (its `.parts/` too); an emptied staging folder is removed. Missing files of `packs/` and `mods/`
  are copied from `--from` (existing ones kept). Then `<exe> -- --no-redirect [--join <address>]` with `KUNIO_REDIRECTED=1`. Log:
  `versions/<v>/updater.log`. One self-contained trimmed file (≈ 10 MB, WinExe: no console), in the client's manifest.
- The client: «Перезапустить в версии X» (staged) starts the updater and quits; «Запустить версию X» (installed) starts that exe
  directly with the same arguments and quits. `--join <host:port>` at boot (after the pack loads) opens the join screen with the
  address and port filled in, the key field being typed into, Играть; Enter joins.
- Start redirect: only a client started from `<root>/game/` (not the team editor) starts the chosen version (`versions/start.txt`, an
  id `game` or `versions/<v>`, Settings → «Версии») or else the newest installed client (versions compared part by part, numbers by
  value; the root's own wins a tie); never itself, never with `--no-redirect` or `KUNIO_REDIRECTED=1`, never an exe that is missing.
- Settings → «Версии»: При запуске (Новейшая or a version), one row per installed client (Запустить, the running one «Эта»), Назад.

## 8. Publisher trust

E37 supersedes the signing deferral in E30. Players choose community publishers independently of the server.
Obtain the public PEM and its SHA-256 fingerprint through independent trusted channels. Verify the fingerprint
of the DER SubjectPublicKeyInfo and put only the public key in `<root>/trusted-publishers/<lowercase fingerprint>.pem`.
A fork can have its own key. Add the next verified key before rotation, remove a retired key to revoke local trust.
There is no online revocation service or threshold requirement.

Publishers keep the private P-256 PEM outside the source tree, pack, mods and release. Pass its path to
`scripts/Build-Release.ps1 -SigningKey <private.pem>` to sign all components. Without it the archive remains
suitable for manual distribution. Export only the public PEM and show the fingerprint with
`dotnet run --project tools/Kunio.ReleaseManifest -- publisher <private.pem> <public-output-dir>`.
Keep backups and access controls on the private key.

One signature object carries `key` (fingerprint), `alg` (`ecdsa-p256`) and `sig` (base64 of IEEE P1363 r||s).
The signed payload is the parsed manifest re-encoded by `PackageManifest.ToBytes()` with an empty signatures array.
It binds all component metadata, paths, sizes and SHA-256 digests. The offer still hashes the entire transmitted
manifest. Consent and data-only mod restrictions remain independent of publisher trust.

Unsigned archives remain playable as a manually installed root. Old unsigned side-by-side versions are excluded
from automatic and in-game selection. Obtain a signed build or keep them as separate manual installations.
After consent the downloader verifies each manifest before fetching component files. Refusing or cancelling
leaves the running game available. Installation rechecks the local trust directory and all file digests.
The launcher checks the installed client files before starting another version.

## 9. Leaves

E30.b protocol 8 (frozen floor, tails, Hello extension, new messages, Players bit 4, ids 1..64, `SimulationVersion` + golden
test, NETPLAY.md) → E30.c server spectator role → E30.d client spectator flow; E30.e waiting screen; E30.f manifests in the release;
E30.g server offer and transfer → E30.h client offer, download, staging → E30.i updater and side-by-side start; E30.j info
spectator; E30.k smoke.
