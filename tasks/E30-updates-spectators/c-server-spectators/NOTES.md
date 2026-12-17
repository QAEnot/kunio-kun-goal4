# E30.c NOTES

## Files
- `src/Game.Net/Auth/ServerHandshake.cs`: another game version admitted (developer 2026-12-17); a different protocol or simulation
  version → Reject(VersionMismatch, "server <v> p<protocol> s<simulation>"); `AssignRole` (wish → granted role or null = Full);
  with it, ids go up to 64; `AuthenticatedPeer.Role`, `.GameVersion`.
- `src/Game.Net/Auth/ClientHandshake.cs`: optional role wish and simulation version (E30.d passes the join screen's choice).
- `src/Game.Net/Lobby/Lobby.cs`: `Join(id, name, spectator)`, `IsSpectator`, `PlayerCount`, `SpectatorCount`, `MaxPlayers`,
  `MaxSpectators` (16), actions 11 ToSpectators / 12 ToList (checks and effects), the host prefers players, Reclaim clears the role.
- `src/Game.Net/Server/ServerCore.cs`: role assignment (kept slots count as players), Players bit 4, Start + State once to a
  spectator in a running match (after its PeerInfo with the room's hash), admin MaxPlayers range fixed to 1..32 (E30.b left it
  at 64) and applied to the lobby too. `ServerOptions.MaxSpectators`.
- `src/Game.Server/HostOptions.cs`, `HostCommand.cs`: `--max-spectators 0..32`.
- `src/Game.Net/Messages/HandshakeMessages.cs`: CurrentGameVersion comment (informational now).
- Tests: `tests/Game.Net.Tests/Server/SpectatorTests.cs` (7), HandshakeTests (other simulation rejected, other game version
  welcomed with the wish), ServerCoreTests harness (role), AdminRoomActionTests (a full room makes the next one a spectator).
- docs/NETPLAY.md §4 step 2, §10 spectators.

## Confirmed
- Wish Watch → spectator, not in the draft list, Players bit 4; first spectator is host only until a player joins.
- 11/12 round trip; 12 refused with another gameplay hash or full players; 11 refused for a player of a running match.
- Players full → the next joiner watches; both full → Reject(Full). Spectator ids go above MaxPlayers.
- A spectator joining at step > 0 gets one Start and one State; a repeated PeerInfo does not resend; its Input/commands refused.

## Hypotheses / open
- A list player (not a spectator) joining a running match still gets no Start (as before E30.c); only spectators are sent it,
  because a reconnecting client also sends PeerInfo before Reconnect (Start would go twice).
- A different protocol ≥ 8 or simulation is still rejected; E30.g/j turn it into an offer / info spectator.
- The listen server (client host) uses the defaults (32 / 16); E30.d may expose them.

## Tests
- Game.Net.Tests "SpectatorTests|HandshakeTests|ServerCoreTests|BreakVote|Lobby|Session|Reconnect|Admin|FrozenFloor": 112/112
  (after the admin test update). Game.Server.Tests "Options|Host": 7/7.

## Handoff
E30.d: `ClientHandshake(..., role)`, `PlayerEntry.Spectator`, LobbyRequest 11/12 (refusal reasons are logged server-side only);
E30.g: `ServerHandshake` VersionMismatch branch is where the offer goes.
