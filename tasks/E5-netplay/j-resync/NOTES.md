# E5.j notes: desync detection and resync

## Files
- `src/Game.Net/Resync/ResyncLimiter.cs` (new): at most 3 resyncs in any 60 s per client.
- `src/Game.Net/Client/Rollback/RollbackSession.cs`: `Resync(step, snapshot)`, `Resyncs`, `Stuck`, `GapSteps`; a 64-step ring of
  confirmed steps behind the edge (`_past`) so a State older than the edge can be replayed.
- `src/Game.Net/Client/MatchClient.cs` (outside the card's scope, needed: the client loop sends the request and takes State):
  ResyncRequest on `Desync` or `Stuck`, one at a time; State → `Session.Resync`; `Log`, `ResyncRequests`.
- `src/Game.Net/Server/ServerCore.cs`: ResyncRequest → State(NextStep, SaveState) or, the 4th in 60 s, Leave(Desync) + drop;
  `Resyncs`; logs with both steps and the server hash when it is the step asked about.
- `tests/Game.Net.Tests/Resync/ResyncTests.cs` (new, 8 tests); `tests/Game.Net.Tests/Simulation/NetplaySimulationTests.cs`: the
  harness (`Run`, `Peer`, `StartMatch`) made internal for reuse, `Run.Wrap`, `Peer.LastStateStep/Left/Log` (outside scope, test only).
- `docs/NETPLAY.md` §9: implementation paragraph.

## Decisions
- **State = the snapshot before step s** (s = the server's `NextStep`): every step before s is confirmed on the server, so the
  client's edge becomes s with no gap. The client replays its predicted steps from s (or jumps when s is ahead of its present).
- **Leave(Desync), not Reject(Desync)** as the card says: Reject is a handshake message (S→C before Welcome); a running match
  closes with Leave, as kick does. The client is dropped like a disconnect (`Remove`: health Drop, Lobby.Leave), so E5.k's
  5-minute slot applies to it too.
- **The 4th request in 60 s disconnects** ("more than 3 resyncs"): the first three are answered.
- **Stuck edge also resyncs.** Found while writing the session part: Confirmed is lossy with 8 steps of redundancy, so losing
  8+ consecutive Confirmed messages (≈ 400 ms) left the session holding forever. Now the client asks for a resync once a step newer
  by 16 has arrived. Such a request counts against the same 3-in-60-s limit (the request has no reason field). Open question below.
- **Steps re-announced.** `StepConfirmed` fires again for the steps a resync re-simulates; the newest hash per step is the valid one.
- Test corruption: the low bit of the left score `$052E` (BCD; research/notes/MATCH_EVENTS.md), flipped after given steps every
  time they are simulated (rollbacks too), so it persists until the resync. Corrupted steps are hashed ones (k + 1 ≡ 0 mod 20).

## Verification
- `FullyQualifiedName~Resync`: 8/8 (ROM present).
  - One corruption after step 399 (2 humans, 30 ms): desync at 399, State before step 401 loaded **2 steps** after the corruption;
    30 later hashes equal the server's; the other client saw no desync.
  - Corruption after 199, 259, 319, 379: three States (before 201, 261, 321), the 4th request → Leave(Desync); the match goes on to
    600 steps, the other client's hashes all equal.
  - ROM-free: resync behind the edge (kept steps replayed), between edge and present, ahead (jump); a State older than the kept
    history refused; a lost confirmed step → `Stuck` after 16 newer steps, resync clears it; limiter windows.
- Whole `Game.Net.Tests`: 126/126, about 5 s (the E5.i simulations included, unchanged results).

## Open questions
- Should a stuck-edge resync (lost Confirmed, not a desync) count against the 3-in-60-s desync limit? Now it does. A reason byte
  in ResyncRequest would separate them (protocol change).

## Handoff
- E5.k (reconnect) can reuse `RollbackSession.Resync`/State for a returning client: the same "load the server's state before s".
- E5.m: show `MatchClient.Log` lines in the client log; a Leave(Desync) should end the match screen with a message.
