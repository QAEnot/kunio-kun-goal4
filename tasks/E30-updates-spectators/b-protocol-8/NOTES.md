# E30.b NOTES

## Files
- New: `src/Game.Net/Messages/MessageTail.cs` (`MessageTail`, `FrozenMessage`), `src/Game.Net/Messages/UpdateMessages.cs`
  (`PackageOffer`, `UpdateOffer` 0x50, `UpdateChoice` 0x51, `PackageRequest` 0x52, `PackageChunk` 0x53, `RoomInfo` 0x54),
  `src/Game.Core/SimulationVersion.cs` (1), `tests/Game.Net.Tests/Messages/FrozenFloorTests.cs`,
  `tests/Game.Core.Tests/SimulationVersionTests.cs`.
- Changed: `HandshakeMessages.cs` (protocol 8, `FloorProtocol`; Hello tail fields 1 simulation, 2 role (`HelloRole`), 3 platform;
  Challenge/Auth/Welcome/Reject frozen with tails; `Welcome.MaxPlayerId` 64 ids, new `Welcome.MaxPlayers` 32 for the list and
  positions), `MatchMessages.cs` (Leave, ServerNotice frozen), `MessageType.cs` (0x50-0x54, LobbyAction 11 ToSpectators, 12 ToList),
  `LobbyMessages.cs` (Players count ≤ 64, flag bit 4 `SpectatorFlag`, `MaxFlags` 31; draft list stays ≤ 32),
  `MessageCodec.cs`; count limits moved to `MaxPlayers` in `ServerHandshake`, `ServerOptions`, `HostOptions`, `LiveConfig`;
  `ClientHandshake` sends the simulation version.
- Docs: NETPLAY.md §3 (rows, frozen floor paragraph, actions 11/12), §4 step 2, §10 spectators; UPDATES.md §1 (developer
  2026-12-17: play with another game version when protocol, simulation and content match), §3, §4 (chunk 4096, 64 in flight);
  DECISIONS.md E30 line; card E30.c step 1, E30.h window.

## Confirmed
- An empty tail writes nothing: protocol-7 bytes of every frozen message read as protocol 8 and write back the same (test).
- A frozen message cut at a tail field boundary is a valid message with fewer fields; every accepted cut round-trips exactly
  (MalformedIsRejected now checks that for frozen types, exact lengths for the rest).
- Golden match: options (0, 11, 0x20, 1, 0x2525, ground 0), 6000 steps of `Random(0x5130)` pads 0/1 → hash 0xA5F09BEA7FFD1D24
  for simulation version 1 (ROM needed; skipped without it).

## Hypotheses / for later leaves
- PackageChunk kept at 4096 bytes (MessageCodec.MaxSize 8 KiB, stackalloc in ToBytes): 64 requests in flight give ≈ 5 MB/s at
  50 ms RTT; raise MaxSize in E30.g if measured transfers are slower.
- All package messages are on channel 0 (reliable ordered); E30.g may move them to their own channel.
- The server still rejects a different game version (ServerHandshake): E30.c changes that (card step 1).

## Tests
- Game.Net.Tests "FrozenFloor|MessageCodec": 75/75; "Handshake|Lobby|Notice": 37/37.
- Game.Core.Tests "SimulationVersion": 1/1.

## Handoff
E30.c (server spectator role) uses `HelloRole`, `PlayerEntry.SpectatorFlag`, `LobbyAction.ToSpectators/ToList`, ids above
`Welcome.MaxPlayers`; E30.g uses UpdateOffer/PackageRequest/PackageChunk; E30.j fills RoomInfo fields.
