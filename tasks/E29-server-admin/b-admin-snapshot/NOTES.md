# E29.b notes

## Done
- `src/Game.Net/Server/Admin/RoomSnapshot.cs`: `RoomSnapshot` (taken-at, room id/name, phase, revision, host, max players,
  `MatchConfig`, two `TeamSnapshot` (team, captain, draft ready, kit pick), series games/wins, players, match),
  `PlayerSnapshot` (id, name, address, joined-at, number, side/position, captain, host, role, health, waiting-to-join, RTT,
  pack match, kept-until), `MatchSnapshot` (step, paused, break held, team waits, clock, late inputs, resyncs), `PlayerRole`.
- `ServerCore.AdminSnapshot()` builds it on the loop thread (all arrays copied). Join time kept in `_joinedAt` (by player id,
  removed when the player leaves). Kept slots come from `Sessions` (address null, health Disconnected, kept-until =
  DroppedAt + KeptMs).
- Role: number → Player; in the draft list and phase Room → List; else Spectator (outside the Room the draft list holds the
  watchers too).
- `ITransport.RoundTripMs(peer)` (default −1): LiteNet `NetPeer.RoundTripTime`; MemoryTransport the two links' latency (no jitter).
- `INetMatch.Clock` (default null), `MatchClock` (half, seconds left, score by config team).

## RAM addresses (all already used in the code)
- Half `$0559` (+1): Game.Presentation `Modern/Hud.cs` (half box), `MatchRules.HalfContinues`.
- Clock `$05C1` minutes, `$05C0` tens, `$05BF` seconds: `ClassicMatchClock` (07:D6E7), `BotTactics` line 41, Hud.
- Score `$052E` left / `$052F` right, BCD; left = host team: `ClassicNetMatch.Winner`, `ClassicAiTeam.ScoreLead`, Hud.

## Times
`JoinedAtMs`, `KeptUntilMs`, `TakenAtMs` are on `ServerOptions.Clock` (monotonic ms). E29.e converts them to UTC with the
process start time.

## Not done here
- `locked` (E29.d), ban/allowlist counts and server block (E29.e, E29.f) are not in the snapshot.
- Team names: E29.e looks them up in the pack (the snapshot has team numbers).

## Tests
`Game.Net.Tests RoomSnapshot` 2/2 (ROM needed: a Classic room); `ServerCore|Lobby|Reconnect|Transport` 59/59.
