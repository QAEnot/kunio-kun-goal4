# E29 context (read-only for every leaf)

- Server entry: `src/Game.Server/Program.cs` → `HostCommand.Execute` (loop: `core.Tick()` every 1 ms, `HostSignals`, allowlist
  reload, a fresh room after `RoomClosed`). Options: `HostOptions` (`name value` config lines, command line wins).
- Room: `src/Game.Net/Server/ServerCore.cs` (Lobby, Match, Sessions, `HealthOf`, `Schedule(Command)`, `Shutdown`, `Log` event,
  `LateInputs`, `Resyncs`). Lobby rules: `src/Game.Net/Lobby/Lobby.cs` (`Host`, `Apply(LobbyRequest)`, `Edit(MenuEdit)`, `Kicked`).
- Protocol: `src/Game.Net/Messages/*` (`Hello.CurrentProtocol` = 6, `CloseReason`, `LobbyAction`, `MenuEditKind`, `CommandId`).
  Spec: `docs/NETPLAY.md` §3 messages, §5 lobby, §8 commands, §10 leave/health, §11 server modes.
- Transport: `ITransport` (`Address(peer)`; RTT is not exposed yet), `LiteNetTransport`, `MemoryTransport` (tests).
- Tests: `tests/Game.Net.Tests` (in-memory server + clients: `Server/`, `Lobby/`, `Reconnect/`); there is no Game.Server test
  project yet (E29.e creates `tests/Game.Server.Tests` and adds it to `Kunio.sln`).
- Rules: ServerCore is not thread-safe; nothing outside the host loop thread touches it. The admin port binds loopback only. The
  room key and the admin token are never logged or returned by the API. Player IPs are shown only through the admin API.
- Docs of the epic: `docs/ADMIN.md` (E29.a). Deploy docs: `deploy/README.md`, `deploy/server.conf`, `deploy/Dockerfile`,
  `deploy/kunio-server.service`.
