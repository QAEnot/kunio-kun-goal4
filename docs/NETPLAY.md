# Netplay (protocol 19)

This specification covers match flow, inputs, rollback and the [12-player mode](../research/notes/TWELVE_PLAYERS.md).
Words *must*, *should* as in RFC 2119. All integers little-endian; sizes in bytes.

## 1. Model

- **Star.** Every client talks only to the server: the dedicated server (`Kunio.Game.Server`) or a host inside a Godot client. Both
  run the same engine-free code (`Kunio.Game.Net.ServerCore`).
- **Every peer simulates the whole match** (developer, 2026-11-27): the input of all 12 humans is needed every step. The server
  never waits for a late input: it repeats that human's last confirmed input.
- **Steps, not frames.** The game polls the pads once per logic step (`ClassicMatch.Step(pads)`); a step lasts `max($05E6, 1)` NES
  frames. The game speed selectors offer 20 or 30 steps per second (3 or 2 NTSC frames at 60.0988 Hz).
  The default is 20. Legacy and test sessions can still use 60 steps per second (one NTSC frame).
  Each step advances the complete simulation, so 30 and 60 speed up movement, ball physics and the game clock by
  1.5× and 3×. Weather keeps three simulation updates per step. Audio plays at the original rate.
  Step numbers count from 0 at each match's start.
- **Server = input arbiter and authority.** It runs the simulation, fixes every step's inputs and commands, broadcasts them and
  publishes the state hash every 20 confirmed steps. Its state is the truth on desync.
- **Clients = rollback.** A client applies its own input at once (after the input delay), predicts the others (repeat the last
  known input) and rolls back when confirmed inputs differ.
- **Humans, not pads.** A human is identified by its **human number 1-12** (`TeamLineup.HumanNumber`: odd numbers team 0, even
  numbers team 1). The lobby gives each player placed in a team one human number (the captains' draft, §5); every step carries 12 input bytes, one per human
  number (0 for a number nobody holds). The *mode adapter* (§7.1) turns them into Core input.
- **Content.** Every peer must have the same gameplay hash (`docs/CONTENT_PACKS.md` §6). Gameplay mods are allowed (developer,
  2026-11-19); presentation differences (language, graphics, palettes, view of the HUD) are allowed.

## 2. Transport

E37 requires DTLS 1.2 for direct UDP, including local hosts, the dedicated probe and file transfers.
Update both sides manually when moving from pre-DTLS versions. The game never falls back to cleartext.
Mednafen uses its separate transport. DTLS protects records in transit. The endpoint still sees the remote IP.

BouncyCastle.Cryptography 2.7.0 (MIT-style licence) runs below LiteNetLib via PacketLayerBase.
It verifies a stateless address cookie before starting a server handshake. The suite is
TLS_ECDHE_PSK_WITH_CHACHA20_POLY1305_SHA256 with the room key bytes of §4 as PSK.
Use an independent high-entropy secret for every room. Every holder of the secret can host a room
using it. Publisher trust is independent. A rotated key applies to new handshakes.
The layer reserves 32 bytes of MTU and limits handshakes to 5 seconds and 16 concurrent workers.
The application handshake and its timeout start after DTLS and LiteNetLib connection establishment.

UDP through LiteNetLib 2.x (MIT; pinned 2.1.5 since E5.c), wrapped by `ITransport` (E5.b) so tests run on an in-memory transport with simulated latency, jitter
and loss. Channels:

| Channel | Delivery | Messages |
|---|---|---|
| 0 | `ReliableOrdered` | handshake, lobby, menu, start, commands requests, resync, leave |
| 1 | `Unreliable` | input, confirmed steps, ping/pong |
| 2 | `ReliableUnordered` | E30.g: PackageRequest, PackageChunk (update downloads, docs/UPDATES.md §4) |

Channel 2 is LiteNetLib's `ReliableUnordered` on the same channel number, so its queue is apart from channel 0 (a download never
holds back the lobby) and the endpoints' channel count is unchanged; a client built before E30.g gets it as channel 1 (message
types, not channels, decide what a packet is). E30.s: between two builds that have them it uses 8 LiteNetLib channels in turn
(docs/UPDATES.md §4), since one carries only 64 packets per round trip; channels 0 and 1 of the match are untouched.

Unreliable messages are made robust by redundancy instead of retransmission: each input packet repeats every unacknowledged input,
each confirmed packet repeats the last 8 confirmed steps. The newest Input and the newest Confirmed are sent once more half a step (25 ms) later
when nothing newer went out meanwhile (E25.o): a lost packet costs half a step instead of a whole one (at RTT 117 and 0-10 % loss,
late inputs 211 → 18 in 100 s). LiteNetLib's own connection key is empty. After DTLS,
the connection request is accepted (after the allowlist check) and the application handshake (§4) authenticates. A connection that
has not completed authentication after 5 s is dropped.

## 3. Messages

Every message starts with a 1-byte type. "B" = byte, "U16/U32/I32/U64" = integers, "S" = string (U8 length + UTF-8, ≤ 32 bytes for
names), "H32" = 32 bytes (SHA-256/HMAC), "Cfg" = `MatchConfig` binary form (`MatchConfig.Size` bytes, version 8 by default or 9 with positional AI overrides, flags bit 6 disables goal replays. After both lineups come two bytes for replay seconds (0 for Last shot or 2–5) and slowdown (1–4), one byte for the Minibattle win target (1–99, default 5), one byte of simulation FPS (20, 30 or 60), then the view rule, 0 Classic, 1 Wide, 2 Fill (E19.c), the super shot rule, 0 Original, 1 Hack (E23), and last the skill rule, 0 Original, 1 Hack (E32.f)), "Ser" = `Series`
binary form (`Series.Size` bytes, version 2). "Cmd" = a command (§8): B id (1..4), B length (0..61), argument bytes.

The serializer is `Kunio.Game.Net.Messages.MessageCodec` (E5.c). A message is exactly its layout: trailing bytes, a truncated
message, an unknown type, a field out of range, a string over 32 bytes, invalid UTF-8 or deflate are rejected (`FormatException`).

| Type | Name | Dir | Ch | Layout (after type) | Size |
|---|---|---|---|---|---|
| 0x01 | Hello | C→S | 0 | U16 protocol (`Hello.CurrentProtocol`: 24 from E48.a, floor 8 from E30.b), S game version, S player name, tail { 1 U16 simulation version, 2 B role wish (0 play, 1 watch), 3 platform (UTF-8 ≤ 32), 4 B optional match reports (1 for v1) } | ≤ 70 + tail |
| 0x02 | Challenge | S→C | 0 | 16 B server nonce, U32 room id | 21 |
| 0x03 | Auth | C→S | 0 | 16 B client nonce, H32 proof | 49 |
| 0x04 | Welcome | S→C | 0 | B player id (1..64, E30.b), H32 server proof, 16 B reconnect token | 50 |
| 0x05 | Reject | S→C | 0 | B reason (§10), S text | ≤ 35 |
| 0x10 | LobbyState | S→C | 0 | U16 revision, 12 × (B player id or 0, B flags: bit0 ready, bit1 captain), B host player id (0: none yet), H32 gameplay hash, Cfg, Ser, Kits (E20.e), Picks (E20.k), B host interval (0..99), B flags (bit0 kit clash, bit1 restart data, bit2 retry), B phase (§5), except in Room with zero games B requesting captain id (0 none) followed if nonzero by B action (0 return, 3 restart, 4 end series), in Result B ended early (0/1), in Match U64 eligible spectators, B invited guest, optional B position and status, if bit1 is set B separate config (0/1), optional Cfg, B opening tune, S opening track, S room name, Draft (E24, protocol 3), 2 × B mod team (E7.m, protocol 4: config team 0/1, registry number 14-254, 255 none), B team count (14-255), 2 × B tune (E25.s, 0 none), optional 3 × S local music keys (E39.a) followed by optional career state (E36.f, §5) | ≤ 8192 |
| 0x11 | LobbyRequest | C→S | 0 | B action, B argument 1, B argument 2 (protocol 3, E24; actions and arguments below) | 4 |
| 0x12 | PeerInfo | C→S | 0 | H32 gameplay hash, S pack list | ≤ 66 |
| 0x13 | MenuEdit | C→S | 0 | B kind (§5, 1..11), U16 base revision, length (U16 for kind 8, B otherwise), bytes | ≤ 6407 |
| 0x14 | Start | S→C | 0 | Cfg, Ser, Kits (E20.e), Picks (E20.k), U16 seed, U64 start state hash, U32 server time of step 0 (ms), 2 × B mod team (E7.m), optional 20-byte Japan squad | 223-275 |
| 0x15 | Players | S→C | 0 | B count (0..64, E30.b), count × (B player id, B flags: bit0 same gameplay hash, bits 1-2 health (§10: 0 active, 1 stalled, 2 away, 3 disconnected), bit 3 waiting to join (§10), bit 4 spectator (E30.b), S name), ids ascending (E5.f, developer 2026-12-09) | ≤ 2241 |
| 0x16 | ModList | S→C | 0 | B count (0..16), count × (S id, S version, B file count (1..255), files × (B path length, path: lower-case a-z 0-9 . _ - segments joined by /, no . or .., ≤ 96; U32 size ≤ 4 MiB; H32 SHA-256)); manifest.json among each mod's files (E7.w, protocol 5) | ≤ 8192 |
| 0x17 | ModRequest | C→S | 0 | B mod, B file (indices into ModList), U32 offset (E7.w) | 7 |
| 0x18 | ModChunk | S→C | 0 | B mod, B file, U32 offset, U16 length (0..4096), the bytes (E7.w) | ≤ 4105 |
| 0x19 | ReportChunk | S→C | 0 | U32 offset, U32 total (1..131072), U16 length (1..4096), gzip JSON bytes in order, only for clients advertising reports v1 (E33.a) | ≤ 4107 |
| 0x1A | RoomChat | both | 0 | S sender (server assigned), U16 length, UTF-8 bytes | ≤ 516 |
| 0x1B | LockerPreview | both | 0 | B page, fixed page data (§5) | ≤ 22 |
| 0x20 | Input | C→S | 1 | B human number (1..12), I32 first step, B count n (1..16), n × B pad byte, I32 last confirmed step seen (-1: none) | 11 + n |
| 0x21 | Confirmed | S→C | 1 | I32 first step, B count n (1..8), n × (12 B inputs, B command count (0..12), commands as Cmd), B has hash (0/1), [I32 step, U64 hash] | 7 + 13n (+12) (+ commands) |
| 0x22 | Ping | either | 1 | U32 sender time (ms), U32 reported RTT + 1 on request (0 unavailable) or echoed send time on reply, I32 sender current step | 13 |
| 0x23 | CommandRequest | C→S | 0 | Cmd | ≤ 64 |
| 0x24 | PlayerPings | S→C | 1 | U32 server time (ms), B highest included player ID (0..64), one U16 per ID from 1 to that ID (RTT + 1, 0 unavailable) | ≤ 133 |
| 0x30 | ResyncRequest | C→S | 0 | I32 step of the mismatch, B reason (0 desync, 1 stuck: §9) | 6 |
| 0x31 | State | S→C | 0 | I32 step, U16 length, snapshot (deflate, RFC 1951) (§7.3); inflated: `SnapshotSize` or `ExtendedSnapshotSize` bytes | ≈ 900 (E5.c: 815-882 over 90 s of play) |
| 0x40 | Leave | either | 0 | B reason (§10; 0 = quit) | 2 |
| 0x41 | Reconnect | C→S | 0 | 16 B token, I32 last confirmed step (-1: none) | 21 |
| 0x42 | ServerNotice | S→C | 0 | B kind (0 info, 1 shutdown, 2 restart, 3 cancelled), U16 seconds, B length + UTF-8 text (≤ 128; empty for 1-3) (E29.i, protocol 7) | ≤ 133 |
| 0x50 | UpdateOffer | S→C | 0 | S game version, U16 protocol, U16 simulation version, B count (0..8), count × (S name, S version, S platform, U64 deflated size, H32 manifest SHA-256), B can watch (0 info only, 1 full) (E30.b) | ≤ 1150 |
| 0x51 | UpdateChoice | C→S | 0 | B package mask (bit i = package i; 0 declines: watch) | 2 |
| 0x52 | PackageRequest | C→S | 0 | B package (0..7), U16 file (0 the manifest, 1..n its files), U32 offset into the deflated file | 8 |
| 0x53 | PackageChunk | S→C | 0 | B package, U16 file, U32 offset, U16 length (0..4096; 0 = end of file), the bytes | ≤ 4106 |
| 0x54 | RoomInfo | S→C | 0 | U16 record version (1), then the tail only (fields: docs/UPDATES.md §5) | small |

**Frozen floor** (E30.b, protocol 8, docs/UPDATES.md §2): Hello, Challenge, Auth, Welcome, Reject, Leave, ServerNotice and 0x50-0x54
keep their layout forever and their type bytes are never reused. Each ends with an **extension tail**: `(B field id 1..255, U16
length, bytes)*` to the end of the message, ids strictly ascending; unknown ids are kept and ignored, a known id with a wrong length
or value is malformed. An empty tail writes nothing, so the protocol-7 bytes of these messages are valid protocol-8 messages; the
sizes above are without tail fields. Every other message keeps an exact length. A protocol-7 peer drops a Hello with a tail as
malformed (the client times out after 5 s). Implementation: `MessageTail`, `FrozenMessage`; `Kunio.Game.Core.SimulationVersion`
(12 in v0.7.1, 11 in v0.7.0, 9 in v0.5.2, v0.5.3 and v0.6.0, 6 in v0.5.0 and v0.5.1) with its golden test.
Direct connections in v0.6.0 require DTLS before Hello. Upgrade both ends manually when moving from v0.5.x.

Kits (E20.e, `MatchKits` wire form): 4 kits (screen side 0 field players,
side 0 keeper, side 1 field players, side 1 keeper) × 8 roles × 4 bytes (kind 0 default / 1 NES / 2 RGB, then NES index, 0, 0 /
r, g, b / 0, 0, 0) = 128 bytes, then per side B name length (0-16) and the name (`a-z 0-9 -`): 130-162 bytes. Screen side 0 is
config team `HostTeam`. Anything `MatchKits.Write` cannot produce is a malformed message. Presentation only: not in the gameplay
hash, the start state hash or `MatchConfig`. E20.k: the server fills Kits from the picks with T358's kit table (`KitPick.ToMatchKits`),
else sends the original kits.

Picks (E20.k, protocol 2, developer 2026-12-09: netplay follows the local kit flow): 2 × (B field kit, B keeper kit) by config team,
T358 kit bytes (low nibble shirt, high nibble shorts, 16 colours of T358's table, `KitPick`). A client with T358's image draws the
match from the picks (as offline); one without uses Kits.

Draft (E24, protocol 3; the Room phase's captains' draft, §5): B list count n (0..32), n × B player id (the common list, in
join order), 2 sides × 6 × B player id or 0 (side 0's positions 0-5, then side 1's; position 5 is the keeper; 0 = empty, the AI),
2 × B captain player id (0: none), B turn (0 or 1: the side whose captain picks next from the list), 2 × B owed picks (0..12), 2 ×
B selected player id (0: none; each captain's selection, shown to everybody), B draft flags (bit0 side 0's captain ready, bit1 side
1's captain ready, bits 2-3 reset asked: 0 none, 1 by side 0's captain, 2 by side 1's captain): 1 + n + 12 + 2 + 1 + 2 + 2 + 1 = 21 + n bytes
(21-53). Every authenticated player is in exactly one place: the list or a position. Sent in every phase (the teams stay for the
next draft).

LobbyRequest actions (protocol 3; argument bytes a, b; unused ones 0):

| Action | Name | Who, phase | Arguments |
|---|---|---|---|
| 1 | Select | a captain, Room | a player id (in the list or in the own team; 0 clears the selection) |
| 2 | Place | a captain, Room | a side (own), b position (0-5): the selected player goes there (rules §5) |
| 3 | Ready | everybody; in the Room only a captain (draft ready) | - |
| 4 | Not ready | as 3 | - |
| 5 | Give captaincy | the captain (any phase but Match), or the host for a side without a captain | a player id (§5) |
| 6 | Kick | the host | a player id |
| 7 | Start the match | the host, phase 2 | - |
| 8 | Return | a captain, Room | a player id of the own team (not the captain): back to the list |
| 9 | Reset ask | a captain, Room | - |
| 10 | Reset answer | the other captain, Room, while asked | a 1 yes / 0 no |
| 11 | To spectators | a player (not on a position in Match/Result) (E30.b/c) | - |
| 12 | To the list | a spectator that could play (docs/UPDATES.md §1) (E30.b/c) | - |

The old actions "take / leave a human number" are gone: a human's number follows from the draft (§5).

Bandwidth at 12 players: input ≈ 16 B × 20/s up per client; confirmed ≈ 120 B × 20/s down per client ⇒ server ≈ 29 KB/s up for 12
clients; the half-step resends (E25.o) double both. Resync ≈ 2.3 KiB.

### Address visibility and player names

Direct UDP exposes a participant's connection address to the host. A dedicated operator can inspect it
through the authenticated admin API. When a player hosts directly, guests also know the host address.
With Mednafen the relay operator sees the connections and the game host receives relay identifiers.
These limits apply to automatic network metadata. A person may still disclose information in a name.

Players and full spectators see IDs, flags and names in Players. Info spectators see side, flags and names
in the RoomInfo roster. Both omit endpoint addresses. Hello names are limited to 32 UTF-8 bytes at encoding
and decoding. Invalid UTF-8 is refused. See PlayerPrivacyTests for the public and administrative contracts.

## 4. Handshake and authentication

1. The server checks the source IP against the allowlist (dedicated server; the in-client host may run without a list) before
   accepting the LiteNetLib connection.
2. Client → Hello. E30.c (developer 2026-12-17): the server rejects a different protocol or simulation version
   (`VersionMismatch`, text "server <version> p<protocol> s<simulation>"); another game version is admitted. The Hello role wish
   (play / watch) decides the role at Auth: the wished one, else the other, else `Reject(Full)`. E30.g: a client of another
   protocol ≥ 8 (`Hello.FloorProtocol`) or simulation version is authenticated as usual and welcomed **floor-only** (counted with
   the spectators, `Reject(Full)` when they are full; a protocol below 8 is still rejected): it is not in the lobby and is sent only
   frozen-floor messages (Welcome, UpdateOffer, PackageChunk, ServerNotice, Leave; RoomInfo with E30.j), never LobbyState, Players
   or Confirmed. Right after Welcome it gets **UpdateOffer** (can watch 0), empty when the server holds no packages (it still names
   the server's version). A client of the same protocol and simulation but another game version plays as usual and gets an
   UpdateOffer (can watch 1) when the server holds packages. UpdateChoice 0 (decline) changes nothing: the peer keeps its role (a
   floor-only one stays floor-only). Packages, PackageRequest/PackageChunk and the rate limit: docs/UPDATES.md §4.
3. Server → Challenge with a fresh random 16-byte nonce (`RandomNumberGenerator`).
4. Client → Auth: `proof = HMAC-SHA256(key, "KNNP1-C" ‖ serverNonce ‖ clientNonce ‖ UTF-8(name))`. The room key is entered by the user
   (any string; the key bytes are `SHA-256(UTF-8(key))`) and never sent.
5. Server verifies (constant-time compare). Bad proof → `Reject(BadKey)` and the IP is rate-limited (3 tries per minute).
6. Server → Welcome: `serverProof = HMAC-SHA256(key, "KNNP1-S" ‖ clientNonce ‖ serverNonce)`; the client verifies it (mutual
   authentication). The reconnect token is random.
7. Client → PeerInfo; a different gameplay hash puts the client in the lobby as `mismatched` (cannot be placed in the draft, E24).

Implementation (E5.d): `Kunio.Game.Net.Authentication` — `RoomKey`, `ServerHandshake`, `ClientHandshake`, `AttemptLimiter`. The
server answers a wrong version, a bad or rate-limited proof, or a full room (32 player ids) with Reject and drops the peer 1 s later
(so the reliable Reject arrives first); a message out of order or malformed is dropped at once. The rate limit counts bad proofs per
address (`ITransport.Address`): after 3 in a minute, further Auths are rejected without checking. Both sides give up after 5 s.

No encryption in protocol 1 (inputs are not secret). A later protocol may add AEAD with a key derived from both nonces.

## 5. Lobby, menus and series

### Online career (E36.f, protocol 13)

The host configures the fixture settings, opens Online career with Select and chooses Play as Japan.
Six people can play Japan against the AI. A new teammate gets a free position. The keeper is sixth.
The first position carries the captaincy. Additional eligible players can propose an exchange from the list.
The captain may exchange with a teammate, keeping the first position occupied.
Up and down cycle through the pitch and its buttons. A chooses a free spot or proposes an exchange.
The other player accepts with A. Either participant can cancel with B. An offer expires after 30 seconds.

Everyone readies individually. A change to the squad, positions, opponent or locker state clears readiness.
Team opens a personal menu for the twelve players, talks, gifts, choosing a reserve for your position,
the team's eight latest actions and fixture history. The captain can call contacts, substitute players,
set tactics and choose the next available opponent under Season. A substitution changes the character and
keeps the controller on its position. After everyone agrees the captain selects the kit, music and Play.
An agreed exchange during a held break uses a confirmed SwapPositions command. Human numbers stay fixed
until the next draft. The existing reconnect, temporary captain and absence vote rules apply.

Qualification requires 16 wins and 70 points. Ties go directly to penalties. Only the server records the
final score and frame. Cup entry is automatic and the draw fixes each opponent. At Result the captain sends
MenuEdit 6 to return to the pitch (0) or leave career (1). After the season ends only exit is offered.

#### Checkpoints

The server keeps the active season in `network-career.bin` under the listen host's Godot user directory
or the dedicated configuration directory. Relay hosts keep it in memory. An invalid file stays untouched.
Version 1 score records are still read. Version 2 includes the season ID, creation time, revision, opponent,
formation, plan, RNG state, roster, conditions and completed match records. Each record includes six
participant rows with names (up to 20 UTF-8 bytes), goals, shots and assists. Counters require an active
referee. Empty rows represent bots. Draft seats and unfinished fixtures are transient.

In regular play every seated participant, including the captain, keeps a copy and one previous version per
season in `user://network-careers/`. From Saves the captain can start a new season or load one before the
first fixture of a session. The server validates the roster, locked gear and results, replays standings and
distributes the accepted checkpoint. Local saves are editable user content. Historical results and personal
statistics are unsuitable for competitive rankings.

#### Wire format

MenuEdit 8 takes one action byte followed by the following arguments. Indices are zero based.

| Action | Arguments |
|---|---|
| 0 enter, 1 leave, 2 previous, 3 next | none |
| 4 position | position 0–5 |
| 5 accept, 6 decline or cancel | none |
| 7 talk, 8 give | character 0–11, then item 0–11 for give |
| 9 call | contact 0–3 |
| 10 swap, 11 tactics | two roster positions, or formation and plan |
| 12 new, 13 load | none for new, up to 6400 checkpoint bytes for load |
| 14 favorite | reserve position 6–11 |

LobbyState carries the three music strings followed by the career fields from protocol 12 (wins, points,
round plus one, end, rival, meetings, award, flags, count, four bytes per result). Four more bytes give
requester, recipient, requested position and held break. A U16 size precedes the checkpoint, followed by
a byte count and up to eight events (actor ID, name string, action, two arguments, question and reply).
Start appends six roster IDs, twelve condition bytes, plan and cup round plus one. Both peers use those
values for Japan's setup and apply career conditions in both halves.

### Standard lobby

After a decisive Minibattle win the server returns both NextGame options to the draft with a fresh series. Draws, penalty modes and cooperative fixtures do not trigger this limit.

The server owns the `MatchConfig` and the `Series`; clients show them with the E14/E18 screens and send edits. Phases (LobbyState B
phase):

| Phase | Who edits (MenuEdit kind) | Content |
|---|---|---|
| 0 Room | host: 1 settings (Cfg fields of the main menu, match settings and weather); captains: the draft (LobbyRequest 1, 2, 5, 8-10) | the captains draft the players into the two teams' positions (E24, below); empty positions are the AI; the rest watch |
| 1 Team select | home captain: 1 match conditions before picking, captains: 2 team pick, 3 colours, 4 autoban (series start only, `Series`) | as the T358 team select (developer 2026-12-01: captain 1 picks team, field colours, keeper colours, ready; then captain 2) |
| 2 Tactics | captains: 5 line-up (formation, characters to positions, humans to positions), 10 per-position bot levels | `TeamLineup`; moving a human without consent follows Cfg flag bit 5 |
| 3 Match | captains and invited spectators use 11 for substitutions. Captains use 9 for team selection, restart or early finish in Minibattle. See commands in §8 | steps until both captains agree |
| 4 Result | host: 6 next game / end series, captains: 9 early finish | `Series` updated by the server from the result |

- The **host** is the in-client host's player or, on the dedicated server, the first player or a player assigned by the operator. The **captain** of a team
  is one human of it (`TeamLineup.Captain`); the role can be handed over (LobbyRequest 5, or by the captain in Tactics). A team
  without humans has no captain and the default line-up.
- In Minibattle the room owner chooses how many completed matches each team plays on the left (default 2, range 1..99).
  Zero disables rotation and leaves match settings with the owner. The interval stays fixed after the first result.
  Before each pick, the captain of the team on the left can set the match conditions, including weather and bots.
  The owner acts for a computer team. This turn gives no control over the series rules, team numbers or room administration.
  Next game assigns `HostTeam = (Series.Games / interval) & 1` for a positive interval. Draws count, abandoned games do not.
  A new series starts with team 0 on the left. The result screen retains the previous side assignment.
  Team 0 keeps odd controller numbers, team 1 keeps even numbers. The server and connections stay in place.
- **Individual bot levels (E47.r)** use MenuEdit 10 in Minibattle tactics before ready. The captain sends a logical
  team and six bytes in lineup order (keeper last). Zero inherits the home captain's default. Values 1 through 5 mean
  Normal, Medium, Hard, Prime and R5. The lobby retains these choices across changes of sides. A human takes precedence.
  Config v9 stores each code in the high nibble of its corresponding controller. Config v8 is canonical without overrides.
- **Spectator substitution (E47.t)** uses MenuEdit 11. The captain offers a vacant bot position on their team
  with bytes 0, player ID, position (0..5). Only the recipient can accept (1). Either party can cancel (2).
  An unanswered offer expires after 20 seconds. There is one pending offer per room. On acceptance the server
  waits for a pause or the step ending a held break, checks the live and reserved positions again and confirms
  SetController. A live match already has twelve controller records. The new human receives the next
  odd or even number of that team. An existing player keeps their number and any disconnected seat stays reserved.
  In the client the captain opens Settings with F1, chooses Invite spectator, selects a player and a position,
  then sends the invitation. The viewer replies via F1. Decline is initially selected.
  After the captain request fields, Match-phase LobbyState sends a U64 invitation eligibility mask indexed by
  player ID minus one, then the recipient ID (0 for none). A nonzero ID is followed by 2 * position + team,
  with the high bit for accepted. Watch-only tickets, guests with different gameplay and floor-only peers cannot play.
- **Early finish (E47.u)** uses MenuEdit 9 action 4 in Minibattle team selection, tactics, play, a held break
  or an interim result. A reopened draft also allows it after at least one game. Press F1 (also Esc on the pitch) and choose End Minibattle. On an interim result
  the action is also available directly, with B in local play. The default choice continues the series.
  In a room either captain can propose ending the series. The other answers via F1 under the same rules as
  cancellation. A phase change invalidates a proposal, including when a match finishes while awaiting a reply.
  While a result vote is pending, the host waits for a decision before advancing.
  With no completed games the players return to setup. Otherwise the server broadcasts Result with the
  early flag. The win totals decide the series, including a tie. Advancing starts a fresh draft.
  An abandoned fixture contributes no game, win, use mark, report or highlight. Before broadcasting the result
  the host can send missing finished reports from this series to reconnected players and late spectators.
  This needs an enabled referee archive. Missing or ambiguous entries are skipped.
- **Restart (E47.s)** uses MenuEdit 9 action 3, with the same captain agreement and expiry as cancellation.
  The server sends an intermediate Tactics state
  to retire the previous match, then starts the original fixture with a fresh seed. The series stays unchanged.
  Protocol 24 keeps the original Start for the simulation hash and snapshot restore. In Match, a Minibattle
  LobbyState carries the restart choices for a successor host. The roster includes admitted spectators and
  captain succession. Later locker edits apply to the live game only. A zero separate-config byte reuses
  the live config, otherwise a full Cfg follows. The opening tune and track always follow that choice.
- **Return to teams (E47.q)** uses MenuEdit 9 with a single byte. Either Minibattle captain can request (0).
  The other captain can accept (1) or decline (2). The game continues while the request is pending.
  The server expires it at 20 seconds of real time, including in a held break, or if a captain leaves or changes.
  The room owner has no additional vote. A side configured with zero humans requires no reply.
  A disconnected human captain does not count as a computer side.
- Acceptance stops observation as aborted and returns all players to Team select. No win, use mark, game count,
  ban redraw, host change, report or goal highlights are added for this attempt. Cursors start on the previous teams,
  with picks and ready flags cleared. The home captain can correct the conditions. With rotation off the owner can
  correct them. An empty last number becomes AI. If a number in the middle is
  missing, the draft opens first because the next line-up needs consecutive numbers on each team.
  The retry flag follows the same series through Room, Team select and Tactics until kickoff. Even with
  zero completed games, the draw, same-team rule and rotation interval stay fixed. Game conditions remain editable.
- Every MenuEdit carries the LobbyState revision it was made on; the server applies edits in arrival order, rejects stale or
  unauthorised ones, validates the result (`MatchConfig`, `TeamLineup.Check`, `Series`) and broadcasts a new LobbyState.
- **Start**: when the host asks in phase 2 and every human of the line-ups is ready. The server draws a 16-bit seed, builds the match
  (`MatchStarter.Start(config, rom, seed)`, plus `MatchRules(config)` with held breaks), and sends Start with `Cfg`, `Ser`, seed and
  the start state hash; each client builds the same match and must get the same hash (else `Reject(StartMismatch)`).
- Minibattle uses the room's win target (1–99, default 5). A draw adds a game and no wins. The target must exceed
  both win counts when editing an ongoing series. Bans stay fixed after the first game, including a draw.
  Changing mode starts a fresh series. Once either side reaches the target, either next-game command opens the Room
  with a fresh series. The result can carry the full series leaders for players who joined late.
- PK tournament and PK training ignore the win target. Career progression follows the season.

**Lobby rules** (E5.e, `Kunio.Game.Net.Lobbies.Lobby`):
- Human numbers are dense per team (team t holds 2i + 1 + t for i below its human count, as `MatchConfig` line-ups expect) and
  follow from the draft: the k-th occupied position of side t, by position index, holds number 2k + 1 + t, and that number is the
  controller of the position in the side's line-up (`TeamLineup` controllers; the captain's number is `TeamLineup.Captain`).
  `MatchConfig` humans are the occupied positions per side. The numbers are recomputed after every draft change.
- Phase changes: Room → Team select when both captains are draft-ready (a side without a captain: only the other one) (a new `Series` starts with the settings); Team select →
  Tactics when every taken number is ready and both sides picked and the kits do not clash (E20.k) (the picks become the `MatchConfig` teams); Tactics → Match by
  LobbyRequest 7 from the host when every taken number is ready; Match → Result when the server ends the match; Result → Team
  select (MenuEdit 6, 0) or Room (MenuEdit 6, 1: new series). Ready flags are cleared at each change.
- **Captains' music** (E25.s, developer 2026-12-15; protocol 6). The locker room's Музыка sends MenuEdit 7 (B config team, B tune
  1-127) in Tactics or a held break, by that side's captain; LobbyState includes the two tunes (B, B; 0 none). The server decides
  the match's tune (`Lobby.TakeMusic`) when the match starts and when a break ends, only if a captain chose since the last time:
  both chose → one of the two (the server's random), one chose → that one, none → nothing (the field's default at the start, the
  tune playing after a break). The result goes into the confirmed history as command 6 Music before step 0 or before EndBreak
  (§8). Entering Tactics clears the choices.
- **Local NSF music** (E39.a, protocol 11). A captain can append a 28-byte ASCII key to MenuEdit 7 with tune 4.
  The key consists of the first 24 uppercase hex digits of the source SHA-256, a hyphen and the three-digit
  one-based track number (001–255). If any key is present LobbyState appends three strings in order, team 0,
  team 1 and the chosen track. Empty means stock audio. The server chooses a single side for the tune and key
  and retains the key through a break with no new choices. Only the fallback byte enters the simulation and
  recorded commands. Clients without the file hear tune 4. No files are sent.
- **Captains' draft** (E24, developer 2026-12-09; the Room phase, replaces the human numbers taken by the players):
  - *Places.* The common list in the middle (players in join order) and per side six positions: 0-4 field players and 5 the
    keeper (developer: the keeper is drafted too, up to 6 v 6). An empty position is played by the AI. Every player is in the list
    or at one position.
  - *Captains.* The first two players to join become the captains of side 0 and side 1, each at position 0 of the own side; the
    others go to the end of the list as they join. With one player, side 1 has no captain (the AI side; the host decides its team
    in Team select). A captain gives the captaincy (action 5; the client asks for a confirmation first) to a player of the own
    team (the captaincy moves, nobody moves) or of the list (they swap: the new captain takes the old one's position, the old one
    goes to the end of the list; developer 2026-12-09). Not to the other team's players.
  - *Selection.* A captain selects a player (action 1): one in the list, or one of the own team; the selection is shown to
    everybody ("the name changes state"). A new selection replaces it; 0 clears it.
  - *Placing.* Action 2 with an own position: a player selected in the list moves to that position if it is empty (an occupied
    one is refused); a player selected in the own team moves there, and the player already there (if any) takes the selected
    one's old position (a swap). The selection clears.
  - *Turns.* Side 0's captain picks from the list first (developer 2026-12-09); a placement from the list ends the turn, and the
    turn goes to the other side unless that side is full or has no captain. Moves inside the own team need no turn and can be
    made at any time. Returning a player of the own team to the list (action 8) gives that captain one owed pick (developer
    2026-12-09): a captain with owed picks may place from the list at any time, each such placement uses one owed pick and does
    not move the turn; a placement on the own turn uses the turn first only when no pick is owed.
  - *Ready.* A captain may be draft-ready (action 3) when the list holds no player who may play (all placed, or only players with
    a different gameplay hash left) or the own team is full; any later change of the own team (place, move, return, a leave or a
    captaincy change) clears it, and action 4 takes it back. Players left in the list when the draft ends watch the match as
    spectators (§10; developer 2026-12-09) and are in the list of the next draft.
  - *Reset.* A captain asks (action 9); the other captain answers (action 10: yes / no; the client shows the question). Yes: every
    player but the captains goes back to the list (in join order), the captains stay at position 0 of their sides, the turn goes
    to side 0, owed picks, selections and ready flags clear. No, or any draft change before the answer, cancels the request. A
    side without a captain: the asking captain's reset happens at once.
  - *Joins and leaves.* A player who joins goes to the end of the list. A player who leaves frees the own position (the AI) or
    list place; a selection of that player clears. A captain who leaves is replaced by the next player of the own team in join
    order, else by the first player of the list (who takes the captain's position), else the side has no captain.
  - *Gameplay hash.* A player whose PeerInfo hash differs from the server's stays in the list and cannot be placed (a later
    different hash sends the player back to the list). E25.v: such a player sees it on the draft ("you watch: other game pack"
    with the own and the room's hash, 8 hex digits each), a captain's cursor on that grey player says why it cannot be picked,
    the room info screen shows both hashes (16 digits) and the server logs the PeerInfo with both hashes and the pack list. A
    client booted from the ROM (no pack, no gameplay hash) cannot join or host.
  - *After the draft.* Team select (E20.l) and Tactics (E20.m) follow unchanged; in Tactics a captain may still rearrange the own
    humans (MenuEdit 5). Result → Room (MenuEdit 6, 1) keeps the teams for the next draft, ready flags clear; the host's settings
    stay in the Room as before (the host drafts only as a captain).
- Room chat (E42.ae) runs throughout every phase, including held breaks. The physical backquote key opens or hides
  the panel, Enter sends and Esc closes. The server relays plain single lines of up to 160 UTF-16 code units to every
  lobby member including list players, full spectators and the sender. Sender names come from the roster. The limit
  is five lines per peer in three seconds. The client keeps the latest 100 lines for this visit. A new connection
  receives no backlog. Floor-only peers are outside the lobby.
- Seated players follow team selection and their captain's locker read-only. Only the captain publishes LockerPreview
  in Tactics or a held break, only to the same side. These pictures never apply settings or commands. The client
  sends changes at up to 20 Hz and refreshes once per second. Page 0 is the menu (cursor, refused), 1 tactics
  (stage, yes, formation, assignment position, card, plan row, plan, edited rows, six current and six original
  characters), 2 kit (item, field, keeper), 3 music (U16 group, U16 row). Fields are bytes unless specified.
  Local albums and favourites may differ. The normal vote takes precedence during a break.
- Team select order: side 0's captain picks, then readies (a captain cannot ready without a pick); then side 1's captain picks.
  A side without humans is decided by the host.
- A player who leaves in Team select or Tactics sends the lobby back to the Room; in Match and Result the number of one who drops
  stays reserved, empty, for a reconnect within 5 minutes, and the number of one who quits is freed (§10, E5.k); "next game" with an empty number goes to the Room. A captain who leaves or drops in Match or
  Result is replaced by the lowest-numbered human of the team still present (developer 2026-12-09; in the Room the team's default
  line-up does the same). E25.v: when the last player leaves at the Result the room goes back to the Room with a new series (as
  the host's "end the series"), with no captains until players come.
- The server sends Players (0x15) whenever a player joins, leaves or sends PeerInfo, so clients show the names.
- MenuEdit payloads: 1 Settings = a whole `MatchConfig` and an optional interval byte (omission keeps the current interval). Humans, teams and line-ups stay the lobby's.
  2 Team pick = B side, B team (E7.m: a registry number 0..team count-1, CONTENT_PACKS.md §3.19: 0-13 the classic teams, then the
  mod teams in load order; the config and the series hold its look, the classic team it was made from, so the series' bans and the
  same-team rule go by looks; the server and every client build a mod team's record from their registry, which the gameplay hash
  makes equal); 3 Kit (E20.k) = B config team, B field kit, B keeper kit (a pick), in Team select once that side
  picked its team and in Tactics, from that side's captain only (the client sends the team's saved kit after the pick, then the
  captain's changes). The picks reset to the sides' defaults (`KitPick.Default`: `$00`/`$3A`) when the lobby enters Team select and
  back in the Room, and stay for the whole match. With T358's kit table (`ServerOptions.KitTable`, `KitTable.From` with the packs'
  sprite image; the dedicated server logs whether it has one): a side without humans draws a random pick that does not clash
  (`KitPick.RandomAgainst`, the server's random source) once its team is picked, and again whenever a captain's pick comes to clash
  with it; two humans' clashing picks (both teams picked) set the clash flag of LobbyState: Team select does not move to Tactics and
  Start is refused ("kits clash") until a captain changes; no automatic change of either side (developer 2026-12-09). Without the
  table the picks go out as chosen and no clash is checked; 4 Autoban = empty (the server already drew the bans on transition from Room, repeated requests from the host or a captain keep those bans until the first game); 5 Line-up = B side, B formation, 6 B characters, 6 B controllers, B captain (that side's
  captain, or the host for a side without humans; without Cfg flag bit 5 it may move only itself, and handing over the captaincy
  is allowed); 6 Next game = B 0 next game / 1 end the series (host). Every edit must carry the current revision.

### Mods (E7.w, protocol 5)

A server whose content has mods (the dedicated server's `--mods`, a listen server's mods folder) sends **ModList** right after
Welcome: its mods in load order, never the base pack (built from each player's own ROM). A client whose own mods (ids and versions in
order) differ asks for every file it lacks with **ModRequest** and gets one **ModChunk** (≤ 4096 bytes) per request; files go to
`<user data>/net-mods/<id>-<version>-<12 hex of the manifest's SHA-256>/`, each checked against its SHA-256 (a file already there
with that hash is not fetched again). Then the client loads its base pack with exactly those mods, in the server's order, and sends
PeerInfo with its new gameplay hash; equal to the room's, it takes a human number (§3: the same hash means the same team registry).
Leaving the room restores the client's own content. Limits: 16 mods, 255 files a mod, 4 MiB a file, 64 MiB in all.
Names (E25.w): a mod id and file paths are lower-case ASCII segments (`a-z 0-9 . _ -`, no `.`/`..`); a version is one plain ASCII
segment (`A-Z a-z 0-9 . _ + -`, 1-32 characters, not `.`/`..`); a ModList that breaks either rule does not decode. The client also
checks that every resolved path stays inside `net-mods/`, so no server can write outside the cache.

## 6. Timing

The host's saved speed initializes a listen server. A client preference of 60 falls back to 20 for new matches.
The player menus and web panel offer ×1 and ×1.5. Editing another setting in a room already at 60 keeps its speed.
Dedicated server automation still accepts `--simulation-fps 20|30|60`, `simulation-fps` in server.conf and the
integer field `simulationFps` in the admin API. All players and spectators receive the same rate through LobbyState and Start.

**Server clock.** Step k is due at `T0 + Σ_{j<k} frames(j) · 16 639.27 µs`, where `frames(j) = max($05E6, 1)` read from the server's
state after step j (exact integer clock as `NesClock`, 10¹⁰ / 600 988 µs per frame).

**Deadline.** The server confirms step k at `due(k) + D`, D = 3 NTSC frames (49.92 ms) grace. Inputs for k that arrive later are dropped; the
human gets its prediction (its last confirmed byte) for k. The server then sends Confirmed(k) (with the 7 previous) and simulates k.
**Early confirmation** (E25.m). Step k is confirmed before its deadline as soon as every active human holding a number has sent its
input for k, at most 3 steps (`ServerCore.EarlySteps`) ahead of the deadline: each step of waiting was one more mispredicted step on
every client (rollback depth at RTT 40: 2.5 → 1.4 steps). Ping reports the
deadline's step (`ServerCore.DeadlineStep`: the next step to confirm less the steps confirmed early whose deadline has not come), so
the clients' lead below follows the deadline and does not chase the early confirmations.

**Displayed ping (E42.af).** Clients report their latest median RTT to the room server in the unused request echo
field. This includes the relay path. Each authenticated client controls only its own display value (0–10000 ms).
The server sends a complete PlayerPings snapshot once a second to reporting peers. Older clients send zero and
receive the usual replies. Older servers ignore the request field. Reports and snapshots expire after three seconds.
Clients discard out-of-order snapshots and use local timing for their own row. These values never drive simulation,
health, matchmaking or clock sync. The draft and waiting lists show milliseconds. Hold Tab for the roster in a match.

**Client clock sync.** Ping every 250 ms carries times both ways; RTT = median of the last 9 samples; server time = local time +
offset (offset from the sample with the smallest RTT).

**Lead.** The client runs its step counter ahead of the server so its input for step s arrives before the deadline: target lead
`L = ceil((RTT/2 + jitter) / step duration)` steps, jitter = (max − min of the last 9 RTTs) / 2. Adjusted by stretching the step clock by
±2 % (never jumps).

**Input delay.** The local input sampled at local step s is used for step `s + d`. `d = 0` when RTT ≤ 80 ms and jitter ≤ 15 ms, else
`d = 1` (players in Europe, ping usually up to 100 ms: developer 2026-11-27). Hysteresis: change only after 2 s past the threshold,
by 1, between steps.

**Client timing** (E5.h, `Kunio.Game.Net.Client.Timing`). `ClientTiming.OnPong` takes each Ping reply (our echoed time, the
server's time and next step, our arrival time and present step). Jitter is half the range of the last 9 RTTs **without the highest
and the lowest** (one late reply is not jitter; the plain range kept d = 1 for 2.25 s after a single spike). The lead error is the
input step (present + d) minus the server's step now (its next step at the reply, plus half a step for the unknown phase, plus the
time since the reply) minus L, averaged over the last 4 replies; the step period is stretched by error / 5 per 10 000 (a whole step
of error = the full 2 %), so the whole-step lead stays at L or above (in the tests below L in under 5 % of the time). d changes after
the other value has been wanted for 2 s; `RollbackSession.SetDelay` changes it by 1: raising it gives the skipped step the next
sample too, lowering it drops the sample that would land on a step that has one. `ClientStepClock` runs the steps in the server's
time units stretched by the scale; when it lags more than 24 frames (a held break, a stalled loop, a rollback hold) it re-bases to
now instead of running a burst, and the lead control converges again (no separate re-base message after a held break).

**Match client** (E5.i, `Kunio.Game.Net.Client.MatchClient`): from Start on, the client's whole match loop, engine free (E5.m drives
it from Godot): the clock starts at T0 (server time through the offset) minus the target lead, Ping every 250 ms, own pad sampled
per step, Input after every step, Confirmed and Ping replies taken, d kept in step with `ClientTiming`. Acceptance (E5.i,
`NetplaySimulationTests`, real ROM): 2, 4, 4 + 8 spectators and 12 humans (6 v 6) over 30-80 ms, jitter 15 ms, loss 2-5 %:
every client's hash equals the server's at every 20th of 2000 steps; at most 0.5 % of steps held.

**Rollback window.** A client never predicts more than `W = 4` steps past its last confirmed step plus `d`. If it would (loss, server
stall), it holds its step clock until confirmations arrive.

**Server core** (E5.f, `Kunio.Game.Net.Server.ServerCore`, `StepClock`): D = 3 frames (49.92 ms). Step k is confirmed in the
first `Tick` at or after due(k) + D: each human's byte for k if it arrived, else that human's last confirmed byte (0 before the
first; 0 for a number nobody holds); then the pending commands (re-checked against the state, at most 12; the rest wait), the step,
Confirmed(k) with steps max(0, k − 7)..k to every authenticated peer (spectators too). The hash of the state **after** step k is
taken for k = 19, 39, 59, ... and rides in every Confirmed that still carries step k. Inputs are kept up to 64 steps ahead; an
input for a confirmed step is dropped.

**Held break.** At a half break with `MatchRules.HoldsBreaks` (`ClassicMatch.HalfBreak`) the server stops issuing steps; the
captains edit their line-ups (phase 2 screens) and the server confirms the next step with an `EndBreak` command (§8). The step clock
of every peer restarts from that step's due time (`T0` is re-based). E5.f: while the break is held the lobby accepts MenuEdit 5
(line-up) from the captains (LobbyState revision changes as usual); a captain signals ready with CommandRequest EndBreak (any valid
arguments: the server sends its own); when every captain still present is ready (no time limit by default: the break waits as long
as the players need, developer 2026-12-09; `BreakLimitMs` > 0 sets one), the server makes the next step due at that moment and sends EndBreak with the lobby's line-ups.

## 7. Client simulation

### 7.1 Mode adapter (12 input bytes → `ClassicMatch.Step`)
Simulation **32** uses `MatchStarter.StartPlayable` for every room and `MatchRules.ForNetplay` for the
server, the client and the picture. The packet and configuration layouts are unchanged. Clients and
servers must agree on the simulation version. The four-pad adapter remains available for CPU fixtures.

After applying commands the server borrows free controller records for the current step. Real players
keep their positions. All five levels send ordinary input bytes in the same 12-byte array. Their
coach state lives on the host. Prediction, rollback, spectators and playback consume the inputs
without running coaches. The same temporary mapping is used on every peer and released at the step
boundary. Input history stays in the snapshot. A borrowed controller never gains replay skip rights
or a human marker. For a shootout, a human side retains its existing kick order and keeper assignment.

In open play the human carrier
uses the possession controls even if a team request target remains from before the pickup. Gaining possession ends a call
already in progress. Off-ball requests remain available. This applies to Original and Hack from simulation version 9.

### 7.2 Rollback
State kept by the client: the snapshot after the last confirmed step c, a ring of the last W + 1 predicted snapshots, the inputs
and commands per step (confirmed or predicted; commands are never predicted).

Per local step:
1. Sample the local pad (`PadReader.Read`), store it for step `s + d`, send Input with all unconfirmed own inputs.
2. Apply received Confirmed messages in order. For each newly confirmed step k: if inputs equal the ones used and k has no
   command, mark k confirmed; else load the snapshot before the first differing step and re-simulate to the present (rollback).
3. Every 20 steps compare the server's hash for step k with the hash of the confirmed state at k (§9).
4. Simulate the current step with confirmed inputs where known, predictions elsewhere; snapshot; render it.

Implementation (E5.g, `Kunio.Game.Net.Client.Rollback.RollbackSession` over `INetMatch`): the prediction of another human is the byte of
the newest confirmed step received (0 before any); the own human uses its own input for the step, else that prediction. A snapshot
(`SaveState`) is taken before every simulated step from the confirmed edge on. A confirmed step differs when it carries any command or
other inputs than were used; then the state before the first such step is loaded and every step to the present runs again. A step
whose confirmation arrived before it ran is simulated with it (and its commands) and never rolled back. The session holds while
`present − confirmed ≥ W + d`, unless the present step is already confirmed. The confirmed state's hash (after step k) is compared
with the server's for the same k whichever arrives first; a mismatch raises `Desync` (resync: §9). Own inputs are resent from
the newest confirmed step received + 1 (at most 16).

**Rendering.** The newest predicted state is shown; a rollback changes at most the last W steps.
Implementation (E5.m, `godot/Scripts/Net/NetMatchRunner.cs`, `TappedNetMatch`): the session's match is wrapped in a tap that
records every step it runs (first or again) with the state before it and its 12 input bytes. For each step not drawn yet (at
most 4 per host frame, the newest) the client's `PpuFrameSource` loads that state (`ClassicMatch.LoadSnapshot` into its RAM and
step state) and runs the step through the presentation, which queues its console frames; one is shown per console frame, and a
queue over 6 frames drops its oldest down to 3 (sound writes kept; E25.n, it was dropped whole). The presentation's own state (VRAM, banks) is not rolled back: a mispredicted
step shows as drawn, and the next drawn step starts from the corrected state. E25.u: every other step the session ran since the
last frame (a rollback's re-simulations, new steps past the 4) runs through the picture first, in the session's order, without
pixels, frames or sound (`ClassicPresentation.Quiet`, `PpuFrameSource.StepQuietly`), so VRAM and the field layer follow the session's
run. Before, a skipped step with the field's full upload after a goal (07:E3D9) left the stadium screen's tiles on the field.

**Visual corrections.** With smooth motion enabled, the client compares the previous
queued step's end against the corrected start of the next step. It distributes a
horizontal or ground-depth correction of at most 24 pixels over four console frames.
Further corrections start from the remaining offset. Larger changes, local control,
scene cuts, pauses, shootouts, gaps and server loads bypass the filter. A free ball
uses its own offset. A held ball shares its carrier's offset, including zero for
the local human. This applies to the field sprites and labels after saving the
unmodified picture for replay. Confirmed state, camera, inputs and HUD map are unchanged.
See [E26.a](../tasks/E26-net-smoothing/a-remote-correction-smoothing/NOTES.md).

**Audio.** The picture queues audio when it draws a new step. Rollback replays run quietly.
`TappedNetMatch` restores the APU shadow with each local snapshot. Before the next drawn step,
`AudioRollback` writes differing registers with $4015 first. This cannot retract an effect already
played. Newly skipped steps can carry persistent music requests into the next frame. The mixer
can also replace the combined APU signal with separate music and effect voices.

With separate voices, register corrections alone cannot reach the effects driver.
`RollbackEffects` tracks unconfirmed steps with queued frames and no driver requests.
It also remembers requests on the first frame of the preceding step and the quiet steps
immediately before them. If a rollback starts there, an exact match in IDs, order
and count preserves the eligibility of later quiet steps. The preceding requests
themselves are never sent to the device again.

One new effect can also arrive on the immediately preceding quiet step or
alongside a single unchanged request. The client checks the configured number
of console frames per step (three at 20 Hz, two at 30 Hz, one at 60 Hz).
Only the first frame may carry the request. The local queue records the exact
gap of zero to three frames. Delivery waits for confirmation through the
original request. The mixer checks the ID, age and every intervening frame
against its own history, restores the pre-request state and silently advances
both requests in confirmed order using the recorded sample counts. This also
preserves the synthesizer tail after the last driver channel stops. Missing
history, a partial step or an intervening request cancels the correction.
See the [multi-frame comparisons](../tasks/E48-network-maintenance/k-effect-reconciliation/NOTES.md).
See the [request boundary tests](../tasks/E48-network-maintenance/j-request-boundaries/NOTES.md).

A separate rule handles a time shift. A single earlier effect must disappear
on its original step. Exactly two different requests must appear together on one
later, previously quiet step in that prediction, with one matching the earlier ID.
The interval must have one console frame per step. The scheduler removes the one
matching occurrence and queues only the other effect after confirmation. A matching
ID suggests a shift. The driver supplies no unique identifier for a game event.
The mixer requires an active checkpoint and asks the loaded driver which channels
the new effect starts in isolation. If any are occupied, it leaves playback alone.
See the [shifted effect comparisons](../tasks/E48-network-maintenance/i-shifted-effects/NOTES.md).

If resimulation introduces distinct effects on eligible steps, the client waits until the server confirms
the last affected step. Further rollbacks can replace the unconfirmed part of the sequence.
The next eligible frame carries one local command per effect in order. Each records the number
of console frames since its step began. The mixer advances a single effects driver and synth
silently through that interval, applying requests at their original offsets. The driver resolves
channel conflicts. A new effect in the delivery frame follows the correction. The combined
APU path ignores recovery commands. No extra input, snapshot field or packet is sent.

The separate effects mixer saves its driver RAM, register shadow, synth and actual sample
count before each eligible render. The local ring covers the base prediction window
(`Window × FramesPerStep`, currently 12 console frames). This bounds the main-thread cost
of restoring a playing voice. A correction starts from the oldest affected frame and
continues the current signal with the corrected state. Only future samples go to the device.

Repeated IDs, a music change, a driver control, pause, replay, skipped steps or a server
state can cancel recovery. Multiple console frames folded into one render break the
mapping between frame ages and sample counts. Without a usable checkpoint a busy voice
continues unchanged. An idle driver can still use the nominal frame lengths for the
original isolated recovery. Expired sequences are discarded. See the [kickoff experiment](../tasks/E48-network-maintenance/e-rollback-effects/NOTES.md),
[overlapping requests](../tasks/E48-network-maintenance/f-overlapping-effects/NOTES.md)
and [active voice tests and cost](../tasks/E48-network-maintenance/g-effect-snapshots/NOTES.md).

The [local network smoke](DEVELOPMENT.md#refactoring-checks) compares three observations.

- `audio_differ` compares the first and final simulated register writes for each confirmed step.
  `audio_triggers_differ` compares the subset that can trigger channels. These count steps.
- `AudioOutputProbe` checks the order of queued words after frame compaction at `ApuPlayer.PushFrame`.
  It compares confirmed steps behind the last consumed step, including skipped steps.
  Of `audio_changed`, `audio_sent_first` and `audio_sent_final` count exact register matches.
  Corrective writes can make both comparisons fail. `audio_changed_combined` counts changed steps with
  register writes on a frame using the combined APU path.
- `audio_request_mismatch` compares driver requests by sound ID and music flag with the final simulation.
  `audio_request_predicted` counts mismatches that followed the initial prediction.
  `audio_undrawn_mismatch` counts mismatches on steps without a consumed frame.
  `audio_effect_extra` and `audio_effect_missing` count occurrences per step.
  `audio_missing_undrawn` and `audio_missing_predicted` identify the missing effects on
  undrawn steps and on rendered steps that followed the first prediction. The corresponding
  `net` counts balance each ID across the entire compared window, so a timing shift can cancel.
  Music counts refer to driver requests, independent of custom track selection.
- `audio_effect_schedule` traces the first eight missing requests on rendered predictions.
  Each entry is `source-step/hex-ID/decision/decision-step[/blocking-hex-ID]`.
  `waiting` can still change while another member awaits confirmation. `queued` gives
  the delivery step to look up in `audio_resume_decisions`. For an isolated pair,
  `shifted` gives the earlier step of the sound kept in place. Only the other
  ID has a delivery command. A `request` identifies the
  first ordinary effect on a frame that excluded the interval. A rollback can revisit
  that frame and exclude later steps too. A matching ID on a different step can be a
  timing shift. Check the per-ID balance before treating it as a lost sound.
  Other boundaries include `same-id`, `repeated-id`, `music`, `control`, `corrected-control`,
  `pause`, `replay`, `gap`, `reset`, `previous-recovery` and `too-old` (age over 255).
  `no-history` means the step was ineligible without a recorded cause. `unobserved`
  means no scheduling decision was seen for the missing request.
- `audio_first_missing_prediction` identifies the first observed missing effect on a rendered
  prediction by step, hexadecimal sound ID and mixer path. `audio_resume_commands` counts
  local recovery commands consumed by the mixer. `audio_effect_resumed` counts the separate
  voices actually restored. A sequence of several requests can restore one voice.
  `audio_resume_decisions` lists the first eight consumed commands as
  `delivery-step/hex-ID/elapsed-frames/result`. The result applies to the whole sequence
  (`restored` from a checkpoint, `resumed` from an idle start, `busy`, `paused`, `combined`
  or `expired`). For a shifted pair, `no-active-history` indicates an absent or idle
  checkpoint and `channel-conflict` means the driver did not identify free channels
  for the extra request. A recovered voice may contain only the higher-priority sound. The original
  request counters remain unchanged by recovery.
  Set `KUNIO_SMOKE_SPLIT_EFFECTS=1` for a network smoke with music at zero and effects
  at normal level. The smoke keeps the developer's saved preferences intact.

Headless smoke runs the mixer without a physical output device. These counters cannot establish
perceived loudness, audibility or whether two requests for the same ID represent the same event.

### 7.3 Snapshot and hash
- The snapshot is `ClassicMatch.SaveState()`: the 2 KiB RAM, the step-state flags, pause, penalty kick and the pass, super shot, goal replay and skill states
  (`ClassicMatch.SnapshotSize`), plus `HumanControl` in extended matches (E6.b). Settings (`MatchRules`, view rule, sound image)
  are not in it: every peer derives them from `Cfg`.
- The hash is `ClassicMatch.Hash()`. Each Core extension that adds state must add it to both.

### 7.4 Goal replay

The room host controls goal replays under Conditions. The default is five seconds through
the goal at quarter speed. A fixed window contains the last 2–5 seconds of available play.
Last shot (`replaySeconds = 0`) starts one second of play before the scoring kick, or at the
first available field frame if less than a second has elapsed. It includes the full flight
and celebration until field fade-out starts. The host chooses how many times to show each
console frame (1–4) in either mode. The game freezes after the goal board for playback.

Simulation 21 keeps the frame cursor, elapsed replay frames, scorer input slot and phase
in six bytes. Each peer restores those fields under the original match configuration.
The server applies the same A/Start edges as the clients. In version 32 the scorer owns a human
number. A bot goal gives no skip rights to the borrowed controller.

Clients retain 300 rendered field frames for fixed windows. Last shot stores compressed
pictures and retains 60 preceding console frames on each kick. Only confirmed frames
can release older pictures, so a corrected kick can restore the previous flight.
Resimulation replaces predicted pictures in either mode. A late viewer can see the
scoreboard for missing frames. Everyone resumes on the same step. No video travels over
the network. The optional Minibattle series montage keeps its own five-second window
ending at the goal and plays at half speed.

## 8. Commands

Commands change the match outside the pads. A client asks with CommandRequest; the server checks the sender's right and the phase,
picks the next unconfirmed step k and sends the command inside Confirmed(k); every peer applies it **before** simulating k (a
rollback re-applies it). Commands are part of the confirmed history and of replays.

| Id | Command | Who may ask | When | Core |
|---|---|---|---|---|
| 1 | ReleasePause | server only | the pause owner left; captains may resume (developer 2026-12-01) | `ClassicMatch.ReleasePause` |
| 2 | EndBreak | server, when both captains are ready or after a time limit | held half break | `ClassicMatch.EndBreak(settings)` with the captains' line-ups (`MatchRules.WriteLineup`) |
| 3 | SetController | server (health, §10), the human itself (SELECT held 10 s in pause: to the AI), the captain (a present human of its team to a position the AI plays, §10) | any time; the captain: pause or held break | E6.g |
| 4 | SwapPositions / Formation | captain | pause or held break | E6.g |
| 5 | BreakVote (request only, never confirmed) | a present human of a team with absent humans | held break | — (server, §10) |
| 6 | Music (E25.s) | server only (the captains' choice, §5) | before step 0, or the step that ends a break | `$055A` (written through the snapshot: `ClassicNetMatch`) |

Arguments (E5.f, `Kunio.Game.Net.Simulation.MatchCommands`; sides are engine sides, 0 = left = `HostTeam`): 1 none;
2 for side 0 then 1: B formation, 6 B characters (14 bytes; `MatchRules.WriteLineup`, controllers and captain stay); 3 B side,
B position, B human (0 = AI); 4 B side, B position a, B position b. Commands 3 and 4 need an extended match (E6). In E5.f clients may
ask only for 2 (a captain in a held break: "ready") and 4 (a captain, for their side, in a pause or a break); the rest is the
server's.

E25.q: a captain's EndBreak request sets its slot's Ready flag in LobbyState while the break is open (opening and closing the break
clear the flags), so every client sees who is ready; there is no way back. The client shows the held break on the game's locker room
(`NetLockerView` before the half `$0559` + 1: Тактика sends MenuEdit 5, В игру sends EndBreak; the others watch).

Pause and resume themselves are pad input (Start; `PauseFlow`): no command is needed, the owner is the human whose input paused.

## 9. Desync and resync

- Every 20 confirmed steps the server sends `(step, Hash())` in Confirmed. A client whose hash differs sends ResyncRequest; the server
  answers with State (its snapshot at the latest confirmed step) and the client continues from it. Logged on both sides with the step
  and both hashes.
- More than 3 resyncs in 60 s for one client: the server disconnects it (`Desync`).
- Implementation (E5.j). State carries the step s and the server's snapshot **before** step s (`NextStep`: every earlier step
  confirmed). The client (`MatchClient`, `RollbackSession.Resync`) loads it as the confirmed edge and simulates every step up to
  its present again (confirmed inputs where known, predictions elsewhere), or jumps its present to s when s lies ahead. Steps from
  s on are announced again with the new hashes. A State older than the kept confirmed history (64 steps) is refused; the next
  mismatch asks again. One request at a time: the next goes out only after the State arrived.
- The client also asks when its confirmed edge cannot move by itself: a confirmed step is missing while one 16 steps (twice the
  Confirmed redundancy) newer has arrived, or a confirmed step came more than 64 steps ahead (`RollbackSession.Stuck`). Such a
  request carries reason 1 (stuck) and does not count against the limit (developer 2026-12-09; E5.k).
- A client never predicts past a held half break: the step after it runs only with its confirmation (the server's EndBreak); a
  rollback whose corrected past reaches the break cuts the present there (E5.k, found with the 5-minute test).
- The server answers the 4th request inside 60 s (`ResyncLimiter`) with Leave(`Desync`) instead of State and drops the client as a
  disconnect (§10). Leave, not Reject: Reject belongs to the handshake.

## 10. Leave, reconnect, spectators, errors

- **Health** (developer 2026-12-09). The match never waits for one human: a missing input repeats the last one (§6). The server
  keeps a state per human from what it already receives (Input every step, Ping every 250 ms with the client's step) and sends it
  in Players (bits 1-2):
  - *active*;
  - *stalled*: packets arrive (Ping) but no Input or no step progress for 1 s (a frozen game loop, a dragged window): the AI takes
    the position (SetController(AI) at the next unconfirmed step) and gives it back by itself when inputs resume;
  - *away*: inputs arrive but no button changes for 60 s of play (not in a pause or break), or the player says so: the AI plays,
    any button gives the position back;
  - *disconnected*: no packet for 5 s or the connection drops: the AI plays and the slot (human number and position) is kept
    for 5 minutes.

  E5.p (`Kunio.Game.Net.Server.Health.PlayerHealth`, `ServerCore.HealthOf`): progress is a newer Input step or a higher client step
  in Ping; nothing counts as stalled while the server holds a break (Pings keep coming) or before step 0 is due. A human who leaves
  *active* stops contributing inputs. The server confirms SetController(AI) at the next step.
  The free input record can carry a bot command immediately. On return to *active* the player
  regains the position with SetController(human) when the match is `Changeable` (pause or break),
  provided a bot still drives it. A player can also request "Away" by sending CommandRequest
  SetController for their own position with human number 0.

  **Waiting to join** (developer 2026-12-09): a human active again while the AI still plays its position *waits*; Players sets
  its flag bit 3 so every client shows "ready to join"; any player may pause (Start), and the position returns in that pause. A
  dropped player stays in Players (shown disabled, health 3) while its slot is kept (E5.k).
- **Leave** (either side) is reliable. A human who quits on purpose frees its slot at once: the AI plays its position and a
  captain is succeeded as in §5. A pause it owns can be released by the captains (command 1).
- **Reconnect** within 5 minutes with the token: the server sends State at its latest confirmed step and the commands/inputs since;
  the player gets its human number and its position back with SetController(human) at the next step, unless the captain has put
  another human there meanwhile: then it returns as a reserve of its team and the captain may put it on any position the AI plays.
  After 5 minutes the slot is freed.
- **Implementation** (E5.k, `Kunio.Game.Net.Server.Sessions.PlayerSessions`). Every authenticated player has a session with its
  token. A transport disconnect (or a desync disconnect) of a human holding a number in Match or Result keeps the session 5 minutes:
  Players lists its old id with health 3, and the handshake does not hand that id out. The reconnecting client authenticates as a
  new player (new id and token), sends PeerInfo, then Reconnect with the old token: the server moves the kept number to the new id
  (`Lobby.Reclaim`), forgets the old session, starts a fresh health record and, in a match, sends Start (the match's) and State
  before `NextStep`; the client builds the match from Start and loads the State (`RollbackSession.Resync` jumps its present; the
  step clock is re-based to run the lead at once). A token of a still-connected player closes that connection first. An unknown
  token gets Reject(NotAllowed) and the connection stays (as a spectator). Leave (quit) and kick forget the session at once; leaving
  Match and Result forgets every kept one. The waiting-to-join flag is set while a human is active and the server still holds its
  taken position for a give-back.
- **Replacement.** The captain (or, if the captain cannot, the lowest-numbered human of the team still present, §5) may put a
  present human of its team on a position the AI plays, in a pause or a held break (CommandRequest SetController). E5.k: "cannot"
  = the captain is not active (stalled, away, disconnected); the stand-in is the lowest-numbered active human of the team. The
  placed human leaves its own position to the AI (E6.g).
- **Waiting in a held break.** If a team has a stalled, away or disconnected human, the present humans of the team vote "wait" or
  "go on" (CommandRequest 5 BreakVote, B 1 wait / 0 go on; not part of the confirmed history). A majority of the present humans
  decides; no majority means wait. While a team waits, the break time limit does not end the break; a disconnected slot still ends
  after 5 minutes, which bounds the wait.
- **Everybody gone.** If no human of the match is connected, the server keeps the match state for 5 minutes, ends the match (no
  result) and closes the room if nobody returned.
- **Implementation** (E5.q, `ServerCore`). Absent = stalled, away, or disconnected with the slot kept (a quit or freed slot is not
  waited for); present = holding its number and active. A team waits while it has an absent human and fewer than a strict majority
  of its present humans voted "go on" (`TeamWaits`); votes are reset when a break begins and can be changed. The break ends when
  the captains are ready (or the limit passed) and no team waits. Everybody gone: no steps are confirmed (the match is held, not
  played by the AI); a human's return re-bases the step clock; after 5 minutes `Lobby.AbandonMatch` (phase Room, series
  unchanged), Leave(ServerShutdown) to everyone still connected, `Closed` and `RoomClosed` for the host; later joiners get the same
  Leave. The votes are not sent to clients. E25.r: the client's waiting screen (`BreakWait`, on the room's info screen in the UI kit) shows
  the captains' break readiness, the absent humans (Players health), the rule and the own vote, and offers the vote and Выйти из
  комнаты; a ready captain sees it after В игру, every other human for the whole break.
- **Spectators** are authenticated clients without a human number: they receive Confirmed only and render the confirmed state.
  E30 (protocol 8, docs/UPDATES.md §5): a spectator is a role apart from the draft list (Players bit 4, ids up to 64, 16 by
  default), chosen by the Hello role wish or LobbyRequest 11/12; a client of another protocol or simulation is an info spectator
  (RoomInfo only).
  Implementation (E30.c, `Lobby`, `ServerCore`): `Lobby.Join(id, name, spectator)`; a spectator is in neither the list nor a
  team and becomes the host only when nobody else is there (the first player to join takes it). Limits: `--max-players` (list and
  teams, kept slots counted, default 32) and `--max-spectators` (default 16) apart; ids up to 64. Action 11 is refused for a human
  holding a number in Match/Result, 12 without the room's gameplay hash or with the players full. A spectator joining (or
  sending its PeerInfo in) a running match gets the match's Start and State once, then Confirmed. It holds no number, so its
  Input and commands are refused and it counts for no health, pause or vote.
- Reject reasons: 1 VersionMismatch, 2 BadKey, 3 NotAllowed (IP), 4 Full, 5 StartMismatch, 6 Desync, 7 Kicked, 8 ServerShutdown,
  9 PackMismatch, 10 Banned, 11 Locked (E29.i, protocol 7; docs/ADMIN.md §6). ServerNotice goes to every authenticated peer
  (players, list, spectators); the client shows it as a banner (info 8 s, a countdown until it ends, cancelled 3 s).

## 11. Server modes

**Local Mednafen regression.** Start a test relay restricted to loopback. Set
`KUNIO_MEDNAFEN_TEST_PORT` to its TCP port in the test shell and run
`python scripts/task.py test Game.Net.Tests "Mednafen"` and
`python scripts/task.py test Game.Server.Tests "MednafenHostTests"`.
The automatic handover test seats an invited keeper on a pause, disconnects the original
host, checks the restored state, then verifies captain succession, the keeper's control and
matching hashes after a rematch. The relay is a separate process. The clients share one
test process and use separate connections. See [E48.c](../tasks/E48-network-maintenance/c-verification/NOTES.md).

Keep the relay's output flowing throughout the tests. On the Windows loopback build of
0.5.2, a full stdout pipe can block the server while clients are connecting. When launching
it from Python, use `stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT` if no log is
needed. To retain logs, drain the pipe on a separate thread from startup through shutdown.
Waiting until the test process exits to read the pipe can stall the entire run.

The xUnit output for relay connections includes a `WAIT` line. `ms` measures the test wait,
`polls` counts test ticks, and `gap` and `tick` give the longest time outside and inside a tick
in milliseconds. The remaining times start with the current TCP connection attempt.
`tcp` marks observed connect completion, `login` the local socket accepting the entire login,
`rx` the first byte received and `roster` the end of the player list. A value of `-1` means
the client has yet to observe that event. If `login` is set and `rx=-1`, check the relay and
its output reader before changing the time limit. See the [local experiment](../tasks/E48-network-maintenance/d-relay-timeouts/NOTES.md).

**Dedicated** (`Kunio.Game.Server`, .NET 8). Developer 2026-11-27: easy to deploy on any VDS or other hosting, near the players —
one self-contained executable (Linux x64 and Windows x64) or a Docker image, minimal settings:
```
Kunio.Game.Server host --port 7777 --key-file key.txt [--allow allow.txt] --pack packs/classic [--mods a,b] [--log <file>]
```
`allow.txt`: one IPv4/IPv6 address or CIDR per line, `#` comments; reloaded on SIGHUP (Linux) or file change. The server builds the
content pack's gameplay data itself and refuses clients with another hash. Docker image and a systemd unit (E5.l).

Implementation (E5.l, `src/Game.Server`: `HostCommand`, `HostOptions`, `Allowlist`, `ProbeCommand`; `deploy/`): defaults port 7777,
`key.txt` (its first line is the key), `packs/classic`; `--config <file>` reads `name value` lines (the command line wins);
`--name` sets the room name, `--shots hack|original` the super shot rule of the room's matches (E23, default hack; an in-client host uses its own setting), `--skills hack|original` their character skill rule (E32.f, the same way), `--max-players` (1..32) caps the player ids (`ServerHandshake.MaxPlayers`, then `Reject(Full)`),
Assign a host by player ID through the [admin API](ADMIN.md). E30.g: `--update <dir>` (an unpacked
release with its manifests: `UpdateRelease` → `ServerOptions.Updates`) offers its packages to clients of another version, at
`--update-rate <MB/s>` (default 4, a quarter of it during a match; `ServerOptions.UpdateRate`; docs/UPDATES.md §4). The game version of Hello is
`Hello.CurrentGameVersion` for both server and client. The loop ticks `ServerCore` every 1 ms (Windows: `timeBeginPeriod(1)`).
SIGTERM/SIGINT call `ServerCore.Shutdown` (the match ends without a result, Leave(ServerShutdown) to every player) and exit 0
after the linger; `RoomClosed` (everybody gone, E5.q) opens a fresh room (next room id) on the same port. An allowlist that does
not parse on reload keeps the previous one. `probe` is a client-side deploy check (handshake, first LobbyState, optional pack hash
compare). Exit codes 0 / 1 cannot start / 2 bad arguments. Deploy guide: `deploy/README.md`. Administration (E29: web panel, CLI,
admin API on loopback through an SSH tunnel): [ADMIN.md](ADMIN.md).

**In-client host:** the Godot client starts `ServerCore` on a local port in-process and joins it as a normal client over loopback
(same code path). Its RTT is ~0, so `d = 0`.

Implementation (E5.m): `Kunio.Game.Net.Server.ServerThread` ticks a `ServerCore` on `LiteNetTransport` every 1 ms on a background
thread; `Kunio.Game.Net.Client.NetClient` is one client (handshake, PeerInfo, LobbyState/Players, lobby requests and edits, Ping in
the lobby, `MatchClient` from Start, Reconnect with a token); `LobbyPilot` walks a client to a match without a person (tests,
smoke). Godot: boot screen "Network game…" → `Join.tscn` (address, port, key, name; Host / Join / Reconnect) → `Lobby.tscn` (plain
controls: 12 numbers, ready, team pick, start, next game; players with health) → `NetMatch.tscn`. Smoke `--smoke-netplay`
(with `--smoke-pack`): host + two clients over loopback, 10 s of match, hashes compared with the host's.

## 12. Implementation leaves

| Leaf | Content | Changed by this revision |
|---|---|---|
| E5.b | transport wrapper, in-memory transport | — |
| E5.c | messages and serializer | new layouts: LobbyState, MenuEdit, Start, Confirmed with commands, CommandRequest |
| E5.d | handshake | — |
| E5.e | lobby state machine | human numbers, phases, captains, MenuEdit validation, series |
| E5.f | server core | commands in Confirmed, held breaks, `MatchStarter` start |
| E5.g | client rollback | full snapshot, commands, mode adapter |
| E5.h | timing | step clock re-based after a held break |
| E5.i | 12-client simulation | extended line-ups (needs E6.d) |
| E5.j | desync and resync | snapshot instead of RAM |
| E5.p | health states (active, stalled, away, disconnected), AI take-over and give-back | new (developer 2026-12-09) |
| E5.k | leave, reconnect within 5 min, replacement by the captain |
| E5.q | break vote for absent players, everybody gone | new (developer 2026-12-09) | SetController commands (needs E6.g) |
| E5.l | dedicated server CLI, Docker, systemd | Windows build too |
| E5.m | Godot host/join and the menu phases over the network | the E14/E18 screens driven by LobbyState |
| E5.r | the network match under the room's `MatchConfig.ViewRule` (Wide by default, as offline; server and clients alike) | game version 0.1.1 |
| E5.s | the host's match settings in the Room (Настройки матча over the draft: mode, half time, bots, humidity, view, super shots, skills (E32.f); MenuEdit Settings, resent until the room has it); the others see them read-only | client only |
| E5.n | audio under rollback | — |

## 13. Open questions

- The time limit for the team select before the server decides
  for a silent captain.
- Whether a client that joins during a match may take a free human number (now: only spectate until the next game).
- The pause owner is a pad 1-4 in `PauseFlow`; in extended matches it must become a human number (E6.c/E6.g).
- NAT: no relay is planned (IP + key is the requirement).
