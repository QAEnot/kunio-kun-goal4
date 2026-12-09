# E5.k notes: leave, disconnect and reconnect

## Files
- `src/Game.Net/Server/Sessions/PlayerSessions.cs` (new): a session per authenticated player (id, name, token); a dropped one with
  a number in Match/Result is kept 5 min (`KeptMs`); `ByToken` (constant time), `Reserved`, `Expire`.
- `src/Game.Net/Server/ServerCore.cs`: sessions on join/drop/quit/kick; `OnReconnect` (Reclaim, fresh health, Start + State);
  expiry each tick; Players lists kept players (health 3) and sets bit 3 (waiting to join); captain replacement
  (`Replace`, `Manager`); `Sessions`; resync reason Stuck answered, not counted.
- Outside the card's scope, needed:
  - `Messages`: `PlayerEntry.WaitingFlag` (bit 3, `MaxFlags` 15); `ResyncRequest` reason byte (`ResyncReason`), 6 bytes.
  - `Auth/ServerHandshake.cs`: `Reserved` (kept ids are not handed out).
  - `Lobby/Lobby.cs`: `Reclaim(player, number)`.
  - `Client/MatchClient.cs`: reason in requests; a State that jumps the present re-bases the clock (run the lead at once); held
    break not counted as a hold.
  - **Bug fix, E5.g** `Client/Rollback/RollbackSession.cs`: the client predicted past a held half break and `ClassicMatch.Step`
    threw (the earlier runs were shorter than a half). Now no predicted step runs while `HeldBreak`; a rollback that reaches the
    break cuts the present there (`InHeldBreak`).
  - **Bug fix, E5.p** `Server/Health/PlayerHealth.cs`: a Ping before step 0 was due moved "last progress" back before the start,
    so every human became Stalled ~1 s into the start delay and lost the position to the AI for good (a give-back needs a pause).
    In the E5.i 6 v 6 run all 12 positions were the AI's; that test did not look. Progress never moves before the start now, and
    the simulation test asserts every human still has a position.
- Tests: `tests/Game.Net.Tests/Reconnect/ReconnectTests.cs` (6, ROM), `ResyncTests.StuckRequestsAreNotCounted`, simulation harness
  (drop, reconnect token, held pad, early State, Players/Reject seen; a seeded `Random` instead of a byte counter, whose 16-byte
  tokens repeated every 256 bytes and made players 3 and 11 share a token).
- Docs: NETPLAY §9 (reason, held break), §10 (implementation, replacement), message table; DECISIONS (stuck not counted).

## Decisions
- **New connection, new id.** The reconnecting client gets a new player id and token from the handshake; Reconnect moves the kept
  number to it. The old id stays reserved (listed disabled) until then, so ids never collide in Players.
- **Wrong token → Reject(NotAllowed), connection kept** (it may watch). Reject after Welcome is a plain message, not the handshake's.
- **Token of a connected player** (the old connection not timed out yet): the old connection is dropped first, then the number
  moves. Covers a client that reconnects faster than the 5-s disconnect.
- **"Captain cannot"** = the captain is not active; the stand-in is the lowest-numbered active human of the team (spec: "still
  present"; active is the practical reading: a stalled captain cannot press buttons either).
- **Classic line-up** (four pads): no controller commands, so a returning human plays at once (neutral input stops).
- Kept sessions end after 5 min, or all at once when the room leaves Match/Result ("next game" with an empty number goes to the Room).

## Verification
- `FullyQualifiedName~Reconnect`: 6/6 (ROM):
  - 2 humans, drop at step ~300, back after 10 s: same number, new id (old one listed disabled meanwhile, gone after), State before
    step 504 loaded, 31 hashes equal afterwards, late inputs 1, held 0.
  - wrong token → Reject(NotAllowed), the slot stays kept; 5 min → freed, listed no more, token refused (a held half break on the
    way: the remaining client waited in it); quit → freed at once, token refused.
  - 6 v 6: human 3 back → "ready to join" (bit 3), takes object 10 back in human 1's pause, 27 hashes equal.
  - 6 v 6: captain puts human 5 on 3's position in a pause (a non-captain's request refused); 3 returns as a reserve, the captain
    puts it on 5's old position.
- Whole `Game.Net.Tests`: 133/133, about 6 s.

## Open questions
- None new. E5.q (break vote, everybody gone) builds on `PlayerSessions` (`Dropped`, `KeptMs`).

## Handoff
- E5.m (Godot): keep the Welcome token; on a lost connection reconnect, send PeerInfo then Reconnect; a State can arrive right
  after Start, before the match client exists (keep it and hand it over, as the test harness does). Show Players bit 3 and health 3.
