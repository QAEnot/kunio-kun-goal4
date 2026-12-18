# E34.b Mednafen improvements

## Changes

- Game.Net transport, ServerCore, MatchClient and NetClient. Relay protocol v2 isolates the new
  stream from preview 1, with the same Mednafen-Server protocol 3. Reliable ordered delivery
  allows a single confirmed step and removes the 25 ms datagram retries on the network.
  One AES-GCM stream per admitted roster, with a P-256 ECDSA signature on each packet.
  Per-connection encrypted messages distribute the stream key and verification key.
  A roster change rotates both keys before the next confirmation. The room secret still
  needs to be strong and supplied only to trusted players. No independent security review.
- Godot NetSession and NetMatchRunner plus data/text locales. The existing status line shows
  relay echo (command 0x94, upstream 0.5.2 mednafen-server.cpp lines 841–850), game RTT,
  local rollbacks and late inputs across the match. The window title retains the full counters.
- Game.Server HostOptions and HostCommand add a standalone outbound authority without a local
  player. The existing lobby passes control to a remaining participant. Admission by IP is
  unavailable. Remote administration is disabled because live key rotation would also change
  the relay room. No update or mod transfers. See docs/MEDNAFEN.ru.md for setup and limitations.
- Tests in Game.Net.Tests/Transport/MednafenTests.cs and Game.Server.Tests/MednafenHostTests.cs.
  New card created in its own worktree for the developer's direct request.

## Verification

Same loopback build of Mednafen-Server 0.5.2 as E34.a. A counting TCP proxy measured application
bytes including Mednafen framing, excluding IP/TCP headers. Samples cover 0.84 seconds immediately
before the spectator connected and roughly 3.3 seconds after the initial state transfer.

| Scenario | v1 guest RX B/s | v2 guest RX B/s | v1 host TX B/s | v2 host TX B/s |
| --- | ---: | ---: | ---: | ---: |
| 6v6 | 99,836 | 19,723 | 74,669 | 4,699 |
| 6v6 plus spectator | 106,411 | 20,253 | see E34.a baseline run | 5,115 |

With a median added delay of 20.8 ms in each direction per connection, the lobby guest RTT
inferred from 25 ping pairs was 114.8 ms median. The 6v6 test also passed with that delay,
including spectator join, hashes through step 139, no resync and a fresh token on reconnect.
These are short local measurements. Real Internet congestion and server throttling remain untested.

The dedicated host test uses the real HostCommand, a local pack and two clients. Both pilots wait
for the second captain assignment before readying, since readiness sent during assignment can race
the draft revision. A dropped first player returns to slot 1 while the second retains host controls
and the same running match. The Windows executable joined a password-protected test server,
logged neither secret and exited with code 1 on loss of the relay. The Windows client pack smoke
passed. Godot UDP netplay smoke matched 113 hashes including the half break.

## Handoff

Player departure on a dedicated host is covered. A listen host losing its process still ends
the session. Client rollback state lacks the authority's session reservations, private tokens,
pending commands, deadlines and health votes. For transparent process migration, first define
an authenticated standby and a recoverable checkpoint with new per-player recovery credentials.
Never send a copy of the live session-token table to guests. Test abrupt loss around a goal,
a held break, and a pending reconnect.
