# E7.m notes

## Files
- `src/Game.Net/Lobby/Lobby.cs`: `TeamLooks` (registry number → look, default the 14 classic teams), `ModTeam(side)` (valid while
  the side's pick, or without one its config team, is the mod team's look), TeamPick by registry number; the state carries both.
- `src/Game.Net/Messages/LobbyMessages.cs`: LobbyState + 2 B mod teams + B team count; Start + 2 B mod teams; protocol 4
  (`HandshakeMessages.cs`).
- `src/Game.Net/Server/ServerOptions.cs`, `ServerCore.cs`: `TeamLooks`, `TeamMatchFactory` (config, seed, mod0, mod1); Start's mod
  teams.
- `src/Game.Net/Simulation/ClassicNetMatch.cs`: `Create(rom, config, seed, records)`.
- `src/Game.Content/Teams/TeamRegistry.cs`: `Looks()`, `MatchRecords(config, rom, mod0, mod1)` (left = host's team, copies).
- `src/Game.Server/HostCommand.cs` (dedicated) and `godot/Scripts/Net/NetSession.cs` (listen server, client factory from Start).
- `docs/NETPLAY.md` §3, §5.
- Tests: `LobbyTests.ModTeamsArePickedByRegistryNumber`, `MessageCodecTests` (round trip, bad mod number, sizes 218-250 / ≤ 384),
  `TeamRegistryTests.NetworkMatchRecordsComeFromTheRegistryByNumber`.

## Results
- Game.Net.Tests "MessageCodec|Lobby|ServerCore|NetClient|Reconnect": 94/94. Game.Content.Tests "NetworkMatchRecords": 1/1.

## Decisions
- Registry numbers on the wire (not stable ids): a client with the server's gameplay hash has the same registry in the same order
  (the hash covers the mod teams' stable ids and records in order).
- Series rules (bans, same team) go by looks: two mod teams from one template cannot meet unless the room allows the same team.
  The developer's mirror matches are later.

## Open
- A client without the server's mods cannot take a number (different hash): E7.w transfers them. The network team select lists
  only classic teams until E7.x.
