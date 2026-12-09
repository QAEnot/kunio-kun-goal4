# E5.p notes: player health states and AI take-over

## Files
- `src/Game.Net/Server/Health/PlayerHealth.cs`: `HealthState` (Active, Stalled, Away, Disconnected), `PlayerHealth` (OnPacket,
  OnInput(step, pad), OnClientStep, RequestAway, Drop, Update(now, running, inPlay)); thresholds 1 s / 60 s / 5 s.
- `src/Game.Net/Server/ServerCore.cs`: a tracker per held human number from step 0's due time; fed by every packet, Input steps,
  Ping steps; `UpdateHealth` each tick: take-over (SetController AI) and give-back (SetController human when `Changeable` and the
  AI still drives the object); neutral input for a non-active human; Players flags bits 1-2; `HealthOf(number)`; CommandRequest
  SetController of one's own position to the AI = away. Held break without a time limit by default.
- `src/Game.Net/Server/ServerOptions.cs`: `BreakLimitMs` default 0 = none (developer 2026-12-09).
- `src/Game.Net/Simulation/INetMatch.cs`: `PositionOf(human)`, `HumanAt(obj)` (default −1: no controller commands);
  `ClassicNetMatch` implements them from `ClassicMatch.Humans`.
- `src/Game.Net/Messages/LobbyMessages.cs`: `PlayerEntry.HealthShift`, `Health`, flags up to 7.
- Tests: `tests/Game.Net.Tests/Server/Health/PlayerHealthTests.cs` (4), `ServerCoreTests` Health* (3) and
  `HeldBreakWaitsWithoutALimitByDefault`; codec test for the flags. `ConfirmedCarriesRedundantSteps` now keeps sending inputs
  (it sent 30 at once and then went silent, which is now a stall).
- Docs: NETPLAY §6 (break), §10 (E5.p paragraph), §13; DECISIONS (no break limit).

## Decisions
- Neutral input (0) instead of the last byte once a human is not active: a stalled player's last direction would otherwise run on.
  Within the first second the last byte is still repeated (§6).
- Nothing counts as stalled while the server holds a break (clients hold their step clocks too) or before step 0 is due.
- A disconnect keeps Lobby.Leave of E5.f (the number stays reserved in Match); the Players list therefore no longer shows the
  dropped player: E5.k keeps the entry for the 5 minutes.
- Give-back follows the 2026-11-27 rule (a human takes a position only in a pause or a break, enforced by
  `HumanCommands.SetController`): an instant return during play needs a Core change and the developer's word.

## Verification
- `FullyQualifiedName~Health`: 7/7 (+ the held-break test). All of Game.Net.Tests: 114/114 (ROM tests included).

## Open questions / handoff
- Instant give-back during play (see Decisions).
- E5.k: keep the dropped player's entry and slot 5 minutes, reconnect, captain replacement; E5.m: the "away" button and the
  status icons.
