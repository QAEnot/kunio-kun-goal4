# Netplay (protocol 1)

Status: specification (task E5.a, 2026-11-19), milestone M2. Implemented by the E5 leaves (`tasks/E5-netplay/`).
Architecture decided in `tasks/E5-netplay/GROUP.md` and `docs/EXECUTION_PLAN.md` ("Roadmap 2026-11"). Words *must*,
*should* as in RFC 2119. All integers little-endian; sizes in bytes.

## 1. Model

- **Star.** Every client talks only to the server: the dedicated server (`Kunio.Game.Server`, Linux) or a host inside a
  Godot client. Both run the same code (`Kunio.Game.Net.ServerCore`, engine-free).
- **Steps, not frames.** The game polls the pads once per logic step (`ClassicMatch.Step(pads)`); a step lasts
  `max($05E6, 1)` NES frames (3 in a match = 49.92 ms at 60.0988 Hz). The netcode numbers steps from 0 at match start.
- **Server = input arbiter and authority.** The server runs the simulation itself, fixes every step's inputs (a missing
  input is replaced by its prediction at a deadline, so nobody stalls the others), broadcasts them, and publishes the
  state hash every 20 confirmed steps. Its state is the truth on desync.
- **Clients = rollback.** A client applies its own input at once (after the input delay), predicts the others (repeat
  the last known input of that slot), and rolls back and re-simulates when the confirmed inputs differ. A snapshot is
  the 2 KiB RAM (`SaveState`/`LoadState`), so a rollback of 4 steps costs 4 snapshots + 4 steps (≈ 0.1 ms).
- **Slots.** A match has 12 slots (1..6 team A, 7..12 team B). The wire format always carries 12 slot bytes per step.
  A *mode adapter* maps slot bytes to Core input: the classic mode (this milestone) uses 4 NES pads, each assigned to
  one slot in the lobby (`PadOfSlot`), others are spectators of the match; the 12-player mode is E6 (one human per
  player) and changes only the adapter.
- **Content.** Every peer must have the same gameplay hash (`docs/CONTENT_PACKS.md` §6). Gameplay mods are allowed
  (developer, 2026-11-19); presentation differences are allowed.

## 2. Transport

UDP through LiteNetLib (MIT), wrapped by `ITransport` (E5.b) so tests run on an in-memory transport with simulated
latency, jitter and loss. Channels:

| Channel | Delivery | Messages |
|---|---|---|
| 0 | `ReliableOrdered` | handshake, lobby, start, resync, leave |
| 1 | `Unreliable` | input, confirmed steps, ping/pong |

Unreliable messages are made robust by redundancy instead of retransmission: each input packet repeats every
unacknowledged input, each confirmed packet repeats the last 8 confirmed steps. LiteNetLib's built-in connection key
is **not** used (it is sent in clear); the connection request is accepted (after the allowlist check) and the
application handshake (§3) authenticates. A connection that has not completed authentication after 5 s is dropped.

## 3. Messages

Every message starts with a 1-byte type. "B" = byte, "U16/U32/I32/U64" = integers, "S" = string (U8 length + UTF-8,
≤ 32 bytes for names), "H32" = 32 bytes (SHA-256/HMAC).

| Type | Name | Dir | Ch | Layout (after type) | Size |
|---|---|---|---|---|---|
| 0x01 | Hello | C→S | 0 | U16 protocol (=1), S game version, S player name | ≤ 70 |
| 0x02 | Challenge | S→C | 0 | 16 B server nonce, U32 room id | 21 |
| 0x03 | Auth | C→S | 0 | 16 B client nonce, H32 proof | 49 |
| 0x04 | Welcome | S→C | 0 | B player id (1..32), H32 server proof, 16 B reconnect token | 50 |
| 0x05 | Reject | S→C | 0 | B reason (§9), S text | ≤ 35 |
| 0x10 | LobbyState | S→C | 0 | U16 revision, 12 × slot (B player id or 0, B flags: bit0 ready, bit1 AI), 4 × B `SlotOfPad` (0 = none), H32 gameplay hash, S host name | 64 + name |
| 0x11 | LobbyRequest | C→S | 0 | B action (1 take slot, 2 leave slot, 3 ready, 4 not ready, 5 assign pad [host]), B slot, B pad | 4 |
| 0x12 | PeerInfo | C→S | 0 | H32 gameplay hash, S pack list | ≤ 66 |
| 0x13 | Start | S→C | 0 | U64 start state hash, U32 options length, options bytes (`ClassicMatchOptions`), I32 first step, U32 server time of step 0 (ms) | ~50 |
| 0x20 | Input | C→S | 1 | B slot, I32 first step, B count n (1..16), n × B pad byte (steps first..first+n−1), I32 last confirmed step seen | 11 + n |
| 0x21 | Confirmed | S→C | 1 | I32 first step, B count n (1..8), n × 12 B slot bytes, B has hash, [I32 step, U64 hash] | 7 + 12n (+12) |
| 0x22 | Ping | either | 1 | U32 sender time (ms), U32 echo time, I32 sender current step | 13 |
| 0x30 | ResyncRequest | C→S | 0 | I32 step of the mismatch | 5 |
| 0x31 | State | S→C | 0 | I32 step, 2048 B RAM (deflate-compressed: U16 length + data), then confirmed inputs follow on channel 1 | ≤ 2060 |
| 0x40 | Leave | either | 0 | B reason | 2 |
| 0x41 | Reconnect | C→S | 0 | 16 B token, I32 last confirmed step | 21 |

Bandwidth at 12 players: input ≈ 16 B × 20/s up per client; confirmed ≈ 110 B × 20/s down per client ⇒ server
≈ 26 KB/s up for 12 clients. Resync 2 KiB.

## 4. Handshake and authentication

1. The server checks the source IP against the allowlist (dedicated server; the in-client host may run without a list)
   before accepting the LiteNetLib connection.
2. Client → Hello. The server rejects a different protocol or game version (`VersionMismatch`).
3. Server → Challenge with a fresh random 16-byte nonce (`RandomNumberGenerator`).
4. Client → Auth: `proof = HMAC-SHA256(key, "KNNP1-C" ‖ serverNonce ‖ clientNonce ‖ UTF-8(name))`. The room key is
   entered by the user (any string; the key bytes are `SHA-256(UTF-8(key))`, so length does not matter) and never sent.
5. Server verifies (constant-time compare). Bad proof → `Reject(BadKey)` and the IP is rate-limited (3 tries per minute).
6. Server → Welcome: `serverProof = HMAC-SHA256(key, "KNNP1-S" ‖ clientNonce ‖ serverNonce)`; the client verifies it
   (mutual authentication: a fake server without the key is detected). The reconnect token is random.
7. Client → PeerInfo; a different gameplay hash puts the client in the lobby as `mismatched` (cannot take a slot).

No encryption in protocol 1 (inputs are not secret); integrity relies on UDP checksums. A later protocol may add
AEAD with a key derived from both nonces.

## 5. Lobby and start

- The first authenticated client of an in-client host is the host; on the dedicated server the host is the first
  player or the one named by `--admin`.
- Players take free slots 1..12; the host assigns the 4 NES pads to slots (classic mode). Empty slots are AI (the
  original's own AI for the classic mode: those players are simply not pad-controlled).
- Start when the host asks and every player who holds a pad slot is ready. The server creates the match
  (`ClassicMatch.NewMatch(rom, options)`, E3), sends Start with the start state hash; each client creates the same
  match and must get the same hash (else `Reject(StartMismatch)`).

## 6. Timing

**Server clock.** Step k is due at `T0 + Σ_{j<k} frames(j) · 16 639.27 µs`, where `frames(j) = max($05E6, 1)` read from
the server's state after step j (exact integer clock as `NesClock`, 10¹⁰ / 600 988 µs per frame).

**Deadline.** The server confirms step k at `due(k) + D`, D = 1 step (50 ms) grace. Inputs for k that arrive later are
dropped; the slot gets its prediction (last confirmed byte of that slot) for k. The server then sends Confirmed(k)
(with the 7 previous) and simulates k.

**Client clock sync.** Ping every 250 ms carries times both ways; the client keeps RTT as the median of the last 9
samples and estimates server time = local time + offset (offset from the sample with the smallest RTT).

**Lead.** The client runs its local step counter ahead of the server so its input for step s arrives before the
deadline: target lead `L = ceil((RTT/2 + jitter) / 50 ms)` steps, where jitter = max − min of the last 9 RTTs / 2.
The client adjusts by stretching its step clock by ±2 % (never jumps), so the picture stays smooth.

**Input delay.** The local input sampled at local step s is used for step `s + d`. `d = 0` when RTT ≤ 80 ms and
jitter ≤ 15 ms, else `d = 1` (European players measured 30–80 ms in the plan's research). Hysteresis: change only
after 2 s above/below the threshold, and only between steps (d changes by 1, the input of the skipped/doubled step is
the current pad byte).

**Rollback window.** A client never predicts more than `W = 4` steps past its last confirmed step plus `d`. If it would
(packet loss, server stall), it holds its step clock (the game pauses visibly for that client) until confirmations
arrive. A confirmed step older than the client's oldest snapshot cannot happen while this rule holds.

## 7. Client simulation and rollback

State kept by the client: `confirmed` (snapshot after the last confirmed step c), the ring of the last W + 1
predicted snapshots, the inputs per slot and step (confirmed or predicted).

Per local step:
1. Sample the local pad (`PadReader.Read`), store it for step `s + d`, send Input with all unconfirmed own inputs.
2. Apply received Confirmed messages in order. For each newly confirmed step k: if the inputs equal what was used for
   k, mark k confirmed; else load the snapshot before the first differing step and re-simulate up to the current step
   with the corrected inputs (rollback). Advance `confirmed`.
3. Every 20 steps the server's hash for step k is compared with the client's hash of its confirmed state at k
   (desync check, §8).
4. Simulate the current step with confirmed inputs where known, predictions elsewhere; snapshot; render it.

**Rendering.** The client always shows the newest predicted state (lowest latency for its own actions); a rollback
changes at most the last W steps, which shows as small corrections of other players' positions.

**Audio.** Generated from the predicted steps as they are first simulated (own kicks sound at once). Re-simulated
steps produce no APU writes to the synthesizer; after a rollback the synthesizer's register state is set from the APU
register shadow of the re-simulated present (so channels are not left in a stale state). Justification: confirmed-only
audio would add the full input delay + RTT/2 (≈ 50–100 ms) to every sound, which players notice more than a rare
doubled or missing sound effect within a 200 ms window. To be measured in E5.m.

## 8. Desync and resync

- Every 20 confirmed steps the server sends `(step, Hash())` in Confirmed. A client whose confirmed-state hash differs
  sends ResyncRequest; the server answers with State (its RAM at the latest confirmed step) and the client continues
  from it (re-simulating its predicted steps). The event is logged on both sides with the step and both hashes.
- More than 3 resyncs in 60 s for one client: the server disconnects it (`Desync`), because its build or content
  differs.

## 9. Leave, reconnect, spectators, errors

- Leave (either side) is reliable; the slot becomes AI/neutral input from the next unconfirmed step.
- **Disconnect** without Leave: the slot's prediction repeats the last input for 1 s, then neutral (0) input, so a
  dropped player does not keep running into a wall.
- **Reconnect** within 60 s with the token: the server sends State at its latest confirmed step and the inputs since;
  the client gets its slot back from the next step.
- **Spectators** are authenticated clients without a slot: they receive Confirmed only and render the confirmed state
  (no prediction), 1–2 steps behind.
- Reject reasons: 1 VersionMismatch, 2 BadKey, 3 NotAllowed (IP), 4 Full, 5 StartMismatch, 6 Desync, 7 Kicked,
  8 ServerShutdown, 9 PackMismatch.

## 10. Server modes

**Dedicated** (`Kunio.Game.Server`, .NET 8, Linux):
```
Kunio.Game.Server host --port 7777 --key-file /etc/kunio/key.txt --allow /etc/kunio/allow.txt \
    --max-players 12 --pack /srv/kunio/packs/classic [--mods a,b] [--admin <name>] [--log <file>]
```
`allow.txt`: one IPv4/IPv6 address or CIDR per line, `#` comments; reloaded on SIGHUP. Docker image and a systemd unit
(E5.k). The server loads the content pack itself (`ContentPack.LoadSet`) and refuses clients with another hash.

**In-client host:** the Godot client starts `ServerCore` on a local port in-process and joins it as a normal client
over loopback (same code path, so host and dedicated behave the same). The host's own game uses the same rollback
client; its RTT is ~0, so `d = 0`.

## 11. Open questions

- Exact `ClassicMatchOptions` wire format depends on E3 (menus); until then Start may carry a capture start state
  (development only, like E4.4.b).
- The 12-player mode (E6) changes the mode adapter and AI hand-over; protocol 1 already carries 12 slot bytes.
- Whether the in-client host should prefer a relay for players behind NAT (not planned: IP + key is the requirement).
