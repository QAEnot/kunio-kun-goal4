# E5.d notes: handshake (HMAC challenge/response, mutual proof, rate limit)

## Files
- `src/Game.Net/Auth/RoomKey.cs`: key bytes SHA-256(UTF-8(text)); `ClientProof` = HMAC-SHA256(key, "KNNP1-C" ‖ serverNonce ‖
  clientNonce ‖ UTF-8(name)), `ServerProof` = HMAC-SHA256(key, "KNNP1-S" ‖ clientNonce ‖ serverNonce); `Same` uses
  `CryptographicOperations.FixedTimeEquals`.
- `src/Game.Net/Auth/AttemptLimiter.cs`: bad proofs per address in a sliding window (3 per 60 s); empty entries are forgotten.
- `src/Game.Net/Auth/ServerHandshake.cs`: per peer AwaitHello → AwaitAuth → (Welcome | Reject + linger); `Authenticated`
  (`AuthenticatedPeer`: peer, player id 1..32, name, 16-byte reconnect token), `Failed` (peer, reason for logs), `Peers`, `Tick`.
- `src/Game.Net/Auth/ClientHandshake.cs`: Idle → AwaitChallenge → AwaitWelcome → Welcomed | Failed; checks the server proof;
  `PlayerId`, `RoomId`, `ReconnectToken`, `RejectReason`, `Failure`, `Finished`.
- `src/Game.Net/Transport/ITransport.cs` + both transports: `string? Address(int peer)` (IP without port; the memory transport has a
  settable `LocalAddress`, default 10.0.0.n). Needed for the per-IP limit; scope widened for it.
- `tests/Game.Net.Tests/Auth/HandshakeTests.cs` (9 tests); `LiteNetTransportTests`: the loopback peer's address is 127.0.0.1.
- `docs/NETPLAY.md` §4: an implementation paragraph (Reject then drop after 1 s, limit semantics, 5 s on both sides).

## Decisions
- **Namespace `Kunio.Game.Net.Authentication`** (folder `Auth/` as the card says): a namespace `...Auth` hides the message class
  `Messages.Auth` in every sibling namespace (CS0118 in the E5.c tests).
- **The handshake does not subscribe to the transport:** the owner (E5.f server core, the client) forwards Connected/Received/
  Disconnected and calls `Tick`; `OnReceived` returns false for peers past the handshake, so the owner routes the rest. Time is an
  injected `Func<long>` (ms), randomness an optional `Action<byte[]>` (default `RandomNumberGenerator`): tests are deterministic.
- **Reject then linger 1 s:** the server sends Reject on the reliable channel and disconnects 1 s later (or when the client leaves
  first, which it does on Reject). LiteNetLib's immediate `DisconnectPeer` may drop queued reliable packets.
- **Malformed or out-of-order messages** (e.g. Auth before Hello): dropped at once, no Reject (no reason code fits; a correct client
  never does it).
- **Rate limit:** only bad proofs count. With 3 failures in the last 60 s from an address, Auth is answered `Reject(BadKey)` without
  checking the proof (the card's rule), so a right key is refused too until the window passes. Hello is still answered (the
  attacker learns nothing from a nonce).
- **Player ids:** the lowest free id 1..32 among welcomed peers, freed on disconnect; no free id → `Reject(Full)`. E5.e/E5.f may take
  over allocation (reconnect keeps an id: E5.k).
- The name in the proof is the Hello's name as the server received it, so a name changed in transit fails the proof.

## Verification
- `dotnet test tests/Game.Net.Tests -c Release --filter "Auth|Transport|Messages"`: 58/58 (9 new auth tests, 8 transport, 41 messages).
  - `RightKeyIsWelcomed`: two clients (30 ± 10 ms links) welcomed with ids 1 and 2, different 16-byte tokens, room id 0xC0FFEE;
    still welcomed after 6 s (no timeout after Welcome).
  - `WrongKeyIsRejected` (a trailing space in the key → BadKey), `OtherVersionIsRejected` (VersionMismatch).
  - `KeyBytesNeverOnTheWire`: all 8 packets of a right and a wrong client contain neither the key text nor any 8-byte window of
    its SHA-256.
  - `FakeServerIsDetected`: a server answering with a proof by another key → client `Failed`, "the server does not know the room key".
  - `RateLimit`: 3 bad keys from 192.0.2.5 → the 4th try with the right key is refused ("too many tries"), 192.0.2.6 is welcomed;
    60 s later 192.0.2.5 is welcomed.
  - `TimeoutDrops`: a silent peer is kept 4.8 s and dropped by 5.2 s; a client whose server is mute fails with "timeout".
  - `ProtocolViolationsDrop`: Auth before Hello and a truncated Hello are dropped.
  - `ProofsFollowTheSpec`: both proofs equal an independent `HMACSHA256.HashData` of the §4 strings.
- `LiteNetLoopback`: `Address` of the loopback client is "127.0.0.1", unknown peer null.
- `dotnet build Kunio.sln -c Release`: 0 warnings, 0 errors.

## Open questions
- Reconnect (0x41) is sent instead of Hello? NETPLAY §10 does not say whether a reconnecting client proves the key again. Proposal
  for E5.k: Hello → Challenge → Auth as usual, then Reconnect with the token on the authenticated connection.
- The limiter is in memory per server process and keyed by the exact address string; IPv6 clients could rotate addresses in a /64.
  Fine for an IP-allowlisted dedicated server; revisit if public rooms appear.

## Handoff
E5.f: create one `ServerHandshake` per room, forward transport events, call `Tick` each server loop; on `Authenticated` hand the peer
to the lobby (E5.e); route `OnReceived == false` packets to the lobby/match. Client (E5.m): `ClientHandshake` after `Connected`,
`Begin()`, wait for `Finished`.
