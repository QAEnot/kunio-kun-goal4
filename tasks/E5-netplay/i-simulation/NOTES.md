# E5.i notes: end-to-end netplay simulation

## Files
- `src/Game.Net/Client/MatchClient.cs` (new, beyond the card's scope): the client's match loop on top of `RollbackSession`,
  `ClientStepClock` and `ClientTiming` (start at T0 − offset − lead, Ping every 250 ms, pad per step, Input after each step,
  Confirmed and Ping replies, d follows `ClientTiming.InputDelay` by ±1, held steps counted). Written as production code so E5.m
  (Godot) drives the same loop the acceptance test proves.
- `tests/Game.Net.Tests/Simulation/NetplaySimulationTests.cs`: real handshake and lobby (numbers, team select, tactics, start), then
  `MatchClient` per peer over `MemoryNetwork`; 1 ms virtual ticks; human-like seeded pads (held 3-30 steps, no Start/Select).
- `docs/NETPLAY.md` §6 "Match client".

## Results (2000 steps, ROM; every client's hash = the server's at all 100-101 hash steps, no Desync)
| Scenario | late inputs (server) | rollbacks per client | held steps per client | d / lead |
|---|---|---|---|---|
| 2 humans, 30 ms | 0 | 111-126 | 0 | 0 / 1 |
| 4 humans, 30/46/63/80 ms, 2 % loss | 71 | 328-345 | 0-3 | 0-1 / 1-2 |
| 4 humans + 8 spectators, 80 ms + 15 ms jitter, 5 % loss | 359 | 330-428 | 2-10 (≤ 0.5 %) | 1 / 2 |
| 12 humans (6 v 6, extended), same link | 1009 | 932-974 | 0-8 (≤ 0.4 %) | 1 / 2 |
Whole run of the four: about 7 s.

## Decisions
- Bug found and fixed in the new code before merging: the ping timer started at `long.MinValue`, `now − last` overflowed and no
  Ping was ever sent (RTT stayed 0, lead 0, thousands of late inputs). Now it starts at −250 ms.
- The client starts its step clock its target lead ahead of T0, so its first inputs are already on time (no 2 % ramp from lead 0).

## Open questions / handoff
- Rollbacks are frequent with 12 humans (about every other step, ~2 steps re-simulated): fine for cost (the run is fast), but
  E5.n must keep audio stable under them.
- Resync (E5.j) is not exercised: 8-step redundancy covered every loss at 5 %.
