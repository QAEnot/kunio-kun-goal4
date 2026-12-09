# E5.m notes: Godot host, join, lobby and network match

## Files
- Game.Net: `Client/NetClient.cs` (a room client: handshake, PeerInfo, LobbyState/Players, requests, edits, commands, lobby Ping,
  `MatchClient` from Start, Reconnect token, Quit), `Client/LobbyPilot.cs` (walks a client to a match: tests and smoke),
  `Server/ServerThread.cs` (in-client host: `ServerCore` on UDP ticked every 1 ms on a background thread),
  `Simulation/ClassicNetMatch.PadHumans`.
- Game.Core: `ClassicMatch.LoadSnapshot(state, ram, stepState)` (static; `LoadState` uses it), so the picture can load a snapshot.
- Godot: `Scripts/Net/` `NetSession` (the run's client, host, smoke extras), `TappedNetMatch`, `NetMatchRunner`, `JoinScreen`,
  `LobbyScreen`, `NetSmoke`; `Scenes/Join.tscn`, `Lobby.tscn`, `NetMatch.tscn`; `PpuFrameSource.LoadSnapshot`; boot button
  "Network game…" and `--smoke-netplay` in `RomPicker`; `Kunio.Client.csproj` references Game.Net.
- `data/text/en.json`, `ru.json`: `boot.network`, `net.*` (RU/EN).
- Tests: `tests/Game.Net.Tests/Client/NetClientTests.cs` (4). Docs: NETPLAY §7.2 rendering, §11 in-client host.

## Decisions (with reasons)
- Protocol logic stays in Game.Net (card: "Do not put protocol logic into the client scripts"): `NetClient` is what the E5.i test
  peer did, engine free and tested ROM-free; the Godot scripts only show it and call it.
- Picture: the session's match is tapped (state before each step + inputs); for each new step the client's `PpuFrameSource` loads
  that state and runs the step through the presentation. Reason: the presentation (VRAM, banks, NMI frames) cannot be snapshotted
  cheaply, and loading the RAM/step state before every drawn step keeps the picture on the session's newest predicted step (§7.2)
  with a rollback corrected from the next drawn step. Cost: one presentation step per session step (as offline).
- In-client host on its own thread at 1 ms: the frame loop (16 ms) is too coarse for the 50 ms step deadline.
- The lobby is plain Godot controls for now (12 numbers, ready, team pick, start, next game / end series, players with health and
  "another pack"). Driving the NES-style E14/E18 screens by LobbyState is a follow-up (NETPLAY §12 lists it for E5.m; too big for
  one leaf). Line-up editing (Tactics, MenuEdit 5) is not offered yet: the default line-ups are used.
- Held break: a panel with "Ready (captain)" (CommandRequest EndBreak) and the E5.q vote ("play on" / "wait").
- Reconnect: the last room and token are kept (in memory) after a drop; the Join screen offers "Reconnect to address:port". Quitting
  (Leave room, Esc in the match) frees the slot and forgets it.
- The Join screen remembers address, port, key and name in `user://netplay.cfg` (the player's own machine).
- The network button is enabled only with a content pack (the gameplay hash is the pack's; the developer ROM mode has none).
- The picture does not set the T358 sound image: the session's match (as the server's) runs without it, music choice is E5.n's.

## Verification
- `NetClientTests` 4/4: two pilots over the in-memory network reach a match, confirm the same 40 step hashes; wrong key → Closed,
  BadKey; another gameplay hash → stays in the lobby without a number; Quit frees the number.
- Godot headless smoke (`--smoke-pack artifacts/packs/classic --smoke-netplay`), LiteNetLib over loopback, real pack:
  - 10 s: `KUNIO SMOKE NETPLAY hashes-equal checked=7 last=139 present=142 rollbacks=18 held=0 rtt=27 delay=0 frames=424`, exit 0.
  - 14 s with `KUNIO_SCREENSHOTS`: `checked=11 last=219 present=222 rollbacks=28 held=0`; the saved frame shows the match (players,
    ball, status bar) drawn correctly.
- Core: PauseFlow, T358Passes, HumanControl, HeldBreak tests 23/23 after the `LoadSnapshot` refactor; Content TextTests 6/6.
- Game.Net suite and the client smoke: see the finish output.

## Not verified / open
- Two machines on a LAN: not available here. Procedure: on PC A "Network game…" → Host (port 7777, open UDP 7777 in the
  firewall); on PC B → address of A, the same key → Join; both take a number (odd = side 1, even = side 2), Ready, captains pick
  teams and Ready, Ready in tactics, the host starts. Watch the status line (RTT, delay, rollbacks).
- RTT on loopback reads ~27 ms: the client is ticked once per host frame (60 Hz), so a Ping reply waits up to a frame. A client
  tick on a thread or more often would lower it; harmless for d (threshold 80 ms).
- The picture after a rollback keeps the presentation's VRAM of the mispredicted step (field columns are uploaded again as the
  camera moves); not seen in the smoke picture, to be watched in real play.
- Away button (§10 "away" is server-detected after 60 s without buttons; no client message exists) and showing who waits in a held
  break (the server does not send the votes yet, E5.q) are not done.
- Follow-ups: NES-style lobby screens driven by LobbyState; line-up editing in Tactics and the held break; local multi-pad humans
  (one human per client now); audio under rollback (E5.n).
